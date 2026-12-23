using System;
using System.Collections.Generic;

namespace NatureCalls.Core
{
    /// <summary>Round participant identity. Client zero is a valid author.</summary>
    public readonly struct Author : IEquatable<Author>
    {
        public readonly ulong Id;
        public Author(ulong id) => Id = id;
        public bool Equals(Author other) => Id == other.Id;
        public override bool Equals(object obj) => obj is Author other && Equals(other);
        public override int GetHashCode() => Id.GetHashCode();
    }

    /// <summary>Prison only: how a deposit came to lie there when nobody simply dropped it.</summary>
    public enum Trace : byte
    {
        None,
        /// <summary>What a mop left behind. Dry at once, but still a fresh mark on a public floor.</summary>
        Scrubbed,
        /// <summary>Trodden off somebody else's deposit. Blocks nobody.</summary>
        Footprint
    }

    /// <summary>One release, regardless of how many segments coalesced at the outlet.</summary>
    public readonly struct Portion : IEquatable<Portion>
    {
        public readonly Author Author;
        public readonly StoolKind Kind;
        public readonly byte Amount;
        public readonly Trace Trace;
        public Portion(Author author, StoolKind kind, int amount, Trace trace = Trace.None)
        {
            if (amount < 1 || amount > Bowel.Capacity) throw new ArgumentOutOfRangeException(nameof(amount));
            if ((byte)kind > (byte)StoolKind.Loose) throw new ArgumentOutOfRangeException(nameof(kind));
            Author = author;
            Kind = kind;
            Amount = (byte)amount;
            Trace = trace;
        }
        public bool Present => Amount != 0;
        /// <summary>One step of a sprayed trail. An ordinary release is never this small and loose.</summary>
        public const int TrailAmount = 4;
        public bool Trail => Kind == StoolKind.Loose && Amount == TrailAmount;
        public float Area => Amount * (Kind == StoolKind.Loose ? .048f : .03f);
        public const float DrySeconds = 90;
        public float CleaningTime(float age) => age >= DrySeconds ? float.PositiveInfinity :
            (Kind == StoolKind.Loose ? 1.2f : 2f) * (1 + 3 * Math.Max(0, age) / DrySeconds);
        public bool Equals(Portion other) => Amount == other.Amount && Kind == other.Kind && Trace == other.Trace && Author.Equals(other.Author);
        public override bool Equals(object obj) => obj is Portion other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Author, Kind, Amount, Trace);
    }

    public sealed class Bowl
    {
        private readonly List<Portion> deposits = new();
        public int Count => deposits.Count;
        public bool Blocked { get; private set; }
        public void Deposit(Portion portion)
        {
            if (!portion.Present) throw new ArgumentException("Empty deposit", nameof(portion));
            deposits.Add(portion);
        }

        // Two facing stacks reverse twice. The last deposit drains first, all others return oldest first.
        public Portion[] Flush()
        {
            if (Blocked || Count == 0) return Array.Empty<Portion>();
            Blocked = Count >= 3;
            deposits.RemoveAt(Count - 1);
            var returned = deposits.ToArray();
            deposits.Clear();
            return returned;
        }

        /// <summary>Everything comes out at once, oldest first, and the toilet is blocked.</summary>
        public Portion[] Burst()
        {
            var all = deposits.ToArray();
            deposits.Clear();
            Blocked = true;
            return all;
        }
        public void Block() => Blocked = true;
        public void Unblock() => Blocked = false;
        public void Clear() => deposits.Clear();
    }
}
