using System;
using System.Collections.Generic;
using System.Linq;

namespace NatureCalls.Core
{
    [Serializable]
    public sealed class PrisonBody
    {
        public float Crawl, Imbalance, Push;
        public PrisonBody(float crawl, float imbalance, float push)
        {
            Crawl = crawl;
            Imbalance = imbalance;
            Push = push;
        }
    }

    [Serializable]
    public sealed class PrisonSettings
    {
        // Seconds of the timetable. A check time counts from the start of its own segment.
        public float RollCall = 30, Relief = 120, Labor = 50;
        public float RollCheck = 19.5f, LaborCheck = 47, LastCheck = 54;
        public int Duration = 490;
        public float Lock = 15, Grace = 8, QueueGap = 3.5f, Naming = 10;
        /// <summary>m² of wet poop and fresh mop marks on public floors that takes the Detained's place.</summary>
        public float PublicLimit = 1;
        public float Whistle = 15, WhistleBan = 10;
        public float Dig = 20, DigStroke = 2;
        /// <summary>The deposit that blows up a toilet or the bucket.</summary>
        public int Burst = 4;
        /// <summary>Amount of the footprints a Lifer leaves behind, 0.3 m².</summary>
        public int Footprint = 10;
        public float Reach = 1.35f, LineRadius = .56f, PostRadius = 1.3f, BucketRadius = .7f, BeamRadius = 1.1f;
        public float WalkSpeedScale = 1;
        public float Wet = 1.5f, Impact = 32, PushDistance = .25f, PushCooldown = .4f;
        public PrisonBody Swift = new(1.4f, 1, .7f);
        public PrisonBody Balanced = new(1, .8f, 1);
        public PrisonBody Tall = new(.7f, 1, 1.5f);
        public PrisonBody Body(PlayerBodyType type) => type switch
        {
            PlayerBodyType.Swift => Swift, PlayerBodyType.Tall => Tall, _ => Balanced
        };
    }

    /// <summary>拘役、终身监禁、死刑犯.</summary>
    public enum Rank : byte { Detained, Lifer, Condemned }

    /// <summary>点名、放茅、劳务.</summary>
    public enum Segment : byte { RollCall, Relief, Labor }

    public enum Moment : byte { None, Segment, Check, LightsOut }

    public enum SwapReason : byte { Dirt, Merit, Rope, Named }

    public sealed class Inmate
    {
        public bool Present;
        public Rank Rank;
        public int Cell;
        public float LockedUntil;
        /// <summary>When the latrine lets this inmate in during the current relief.</summary>
        public float GateAt;
        /// <summary>Escorted since the last relief began, so last in the next queue.</summary>
        public bool Late;
        /// <summary>Order in which the labor duty was finished, zero when it was not.</summary>
        public int Served;
        /// <summary>The Detained has mopped something since the last labor check.</summary>
        public bool Mopped;
        internal int AppointedIn = -1;
    }

    /// <summary>What the guard sees of one inmate during a check.</summary>
    public struct Sighting
    {
        public bool OnPost, InTunnel;
        /// <summary>m² of this inmate's wet poop and fresh marks in the corridor and the latrine.</summary>
        public float Public;
        /// <summary>Somebody else's wet poop still lies on a public floor.</summary>
        public bool OthersWet;
    }

    public readonly struct Swap
    {
        public readonly int First, Second;
        public readonly SwapReason Reason;
        public Swap(int first, int second, SwapReason reason)
        {
            First = first;
            Second = second;
            Reason = reason;
        }
    }

    public sealed class Verdict
    {
        public readonly List<int> Escorted = new();
        public Swap? Swap;
        public bool TunnelFound;
    }

    /// <summary>One day of the prison. The timetable is the round; ranks decide who may use the latrine.</summary>
    public sealed class PrisonDay
    {
        public readonly struct Period
        {
            public readonly Segment Kind;
            public readonly float Start, Length, Check;
            public float End => Start + Length;
            public bool Checked => Check >= 0;
            public Period(Segment kind, float start, float length, float check)
            {
                Kind = kind;
                Start = start;
                Length = length;
                Check = check < 0 ? -1 : start + check;
            }
        }

        public const int Places = 4;
        /// <summary>Home of the Condemned. The others are ordinary cells.</summary>
        public const int DeathCell = 3;
        private readonly PrisonSettings settings;
        public readonly Period[] Timetable;
        public readonly Inmate[] Inmates = new Inmate[Places];
        private double elapsed;
        private bool inspected;
        public float Elapsed => (float)elapsed;
        public int Index { get; private set; }
        public bool Running { get; private set; }
        public bool Ended { get; private set; }
        public Period Now => Timetable[Index];
        public bool Last => Index == Timetable.Length - 1;
        public float Left => Math.Max(0, Now.End - Elapsed);
        /// <summary>Seconds to this segment's check, or -1 when none is left in it.</summary>
        public float CheckIn => Now.Checked && !inspected ? Math.Max(0, Now.Check - Elapsed) : -1;

        public float Tunnel { get; private set; }
        public bool TunnelOpen => Tunnel >= settings.Dig;
        /// <summary>The Condemned whose tunnel was found and who still has to name a Lifer, or -1.</summary>
        public int Informer { get; private set; } = -1;
        public float NameBy { get; private set; }

        public PrisonDay(PrisonSettings settings)
        {
            this.settings = settings;
            float at = 0;
            Period Next(Segment kind, float length, float check)
            {
                var period = new Period(kind, at, length, check);
                at += length;
                return period;
            }
            Timetable = new[]
            {
                Next(Segment.RollCall, settings.RollCall, settings.RollCheck),
                Next(Segment.Relief, settings.Relief, -1),
                Next(Segment.Labor, settings.Labor, settings.LaborCheck),
                Next(Segment.Relief, settings.Relief, -1),
                Next(Segment.Labor, settings.Labor, settings.LaborCheck),
                Next(Segment.Relief, settings.Relief, settings.LastCheck)
            };
            for (int i = 0; i < Places; i++) Inmates[i] = new Inmate { Cell = i, Rank = Rank.Lifer };
        }

        /// <summary>Deals the ranks: one Detained, one Condemned, everybody else a Lifer.</summary>
        public void Begin(IReadOnlyList<int> order)
        {
            var ranks = order.Count switch
            {
                1 => new[] { Rank.Lifer },
                2 => new[] { Rank.Lifer, Rank.Condemned },
                3 => new[] { Rank.Detained, Rank.Lifer, Rank.Condemned },
                _ => new[] { Rank.Detained, Rank.Lifer, Rank.Lifer, Rank.Condemned }
            };
            int cell = 0;
            for (int i = 0; i < order.Count; i++)
            {
                var inmate = Inmates[order[i]];
                inmate.Present = true;
                inmate.Rank = ranks[i];
                inmate.Cell = ranks[i] == Rank.Condemned ? DeathCell : cell++;
            }
            Running = true;
        }

        public void Leave(int who)
        {
            Inmates[who].Present = false;
            if (Informer == who) Informer = -1;
        }

        /// <summary>Runs up to the next moment that needs a reaction and takes the time it used off the budget.</summary>
        public Moment Advance(ref float seconds)
        {
            if (!Running || Ended || !(seconds > 0) || float.IsInfinity(seconds)) { seconds = 0; return Moment.None; }
            double target = Now.Checked && !inspected ? Now.Check : Now.End;
            if (elapsed + seconds < target)
            {
                elapsed += seconds;
                seconds = 0;
                return Moment.None;
            }
            seconds = (float)Math.Max(0, elapsed + seconds - target);
            elapsed = target;
            if (Now.Checked && !inspected) { inspected = true; return Moment.Check; }
            if (Last)
            {
                Ended = true;
                Running = false;
                seconds = 0;
                return Moment.LightsOut;
            }
            Index++;
            inspected = false;
            if (Now.Kind == Segment.Relief) Queue();
            return Moment.Segment;
        }

        // First to finish the labor goes first. Whoever was escorted comes last.
        private void Queue()
        {
            bool labor = Timetable[Index - 1].Kind == Segment.Labor;
            var line = Inmates.Where(i => i.Present && i.Rank != Rank.Detained)
                .OrderBy(i => i.Late).ThenBy(i => i.Served == 0).ThenBy(i => i.Served).ToList();
            for (int i = 0; i < line.Count; i++)
                line[i].GateAt = Now.Start + (labor || line[i].Late ? i * settings.QueueGap : 0);
            foreach (var inmate in Inmates)
            {
                inmate.Late = false;
                inmate.Served = 0;
            }
        }

        public bool Locked(int who)
        {
            var inmate = Inmates[who];
            return Running && inmate.Present && (Elapsed < inmate.LockedUntil ||
                inmate.Rank == Rank.Condemned && Now.Kind == Segment.RollCall);
        }

        public bool CellLocked(int cell)
        {
            for (int i = 0; i < Places; i++) if (Inmates[i].Cell == cell && Locked(i)) return true;
            return false;
        }

        public bool LatrineOpen(int who)
        {
            var inmate = Inmates[who];
            if (inmate.Rank == Rank.Detained) return true;
            return Now.Kind != Segment.Labor && Elapsed >= inmate.GateAt;
        }

        /// <summary>Whether the coming check wants this inmate somewhere.</summary>
        public bool Wanted(int who)
        {
            var inmate = Inmates[who];
            if (!Running || !inmate.Present || CheckIn < 0 || Locked(who)) return false;
            return Now.Kind switch
            {
                Segment.RollCall => inmate.Rank != Rank.Condemned,
                Segment.Relief => inmate.Rank == Rank.Detained,
                _ => false
            };
        }

        /// <summary>Lifers owe one scrape during each labor.</summary>
        public bool Owes(int who) => Running && Now.Kind == Segment.Labor && !inspected && Inmates[who].Present &&
            Inmates[who].Rank == Rank.Lifer && Inmates[who].Served == 0;

        public bool MayScrape(int who) => Running && Now.Kind == Segment.Labor && !inspected && Inmates[who].Present &&
            Inmates[who].Rank != Rank.Detained && Inmates[who].Served == 0;

        public bool Serve(int who)
        {
            if (!MayScrape(who)) return false;
            Inmates[who].Served = 1 + Inmates.Max(i => i.Served);
            return true;
        }

        public void Mopped(int who) => Inmates[who].Mopped = true;

        public void Escort(int who)
        {
            Inmates[who].LockedUntil = Elapsed + settings.Lock;
            Inmates[who].Late = true;
        }

        public Verdict Inspect(IReadOnlyList<Sighting> seen)
        {
            var verdict = new Verdict();
            bool labor = Now.Kind == Segment.Labor;
            for (int i = 0; i < Places; i++)
            {
                var inmate = Inmates[i];
                if (!inmate.Present) continue;
                bool absent = !labor && (Now.Kind == Segment.RollCall ? inmate.Rank != Rank.Condemned : inmate.Rank == Rank.Detained) &&
                    !seen[i].OnPost && Elapsed >= inmate.LockedUntil + (inmate.LockedUntil > 0 ? settings.Grace : 0);
                if (!absent && !seen[i].InTunnel) continue;
                Escort(i);
                verdict.Escorted.Add(i);
            }
            int detained = Find(Rank.Detained);
            if (detained >= 0)
            {
                int worst = -1;
                for (int i = 0; i < Places; i++)
                    if (i != detained && Inmates[i].Present && seen[i].Public >= settings.PublicLimit - .0001f &&
                        (worst < 0 || seen[i].Public > seen[worst].Public)) worst = i;
                int first = -1;
                for (int i = 0; i < Places; i++)
                    if (Inmates[i].Present && Inmates[i].Rank == Rank.Lifer && Inmates[i].Served > 0 &&
                        (first < 0 || Inmates[i].Served < Inmates[first].Served)) first = i;
                var holder = Inmates[detained];
                if (worst >= 0) verdict.Swap = Exchange(detained, worst, SwapReason.Dirt);
                else if (labor && first >= 0 && !holder.Mopped && seen[detained].OthersWet && holder.AppointedIn != Index)
                    verdict.Swap = Exchange(detained, first, SwapReason.Merit);
            }
            if (labor) foreach (var inmate in Inmates) inmate.Mopped = false;
            if (TunnelOpen)
            {
                verdict.TunnelFound = true;
                Tunnel = 0;
                Informer = Find(Rank.Condemned);
                NameBy = Elapsed + settings.Naming;
                if (Informer >= 0 && Find(Rank.Lifer) < 0) Informer = -1;
            }
            return verdict;
        }

        public int Find(Rank rank)
        {
            for (int i = 0; i < Places; i++) if (Inmates[i].Present && Inmates[i].Rank == rank) return i;
            return -1;
        }

        /// <summary>Ranks and cells change hands. The people stay where they are.</summary>
        public Swap Exchange(int first, int second, SwapReason reason)
        {
            var a = Inmates[first];
            var b = Inmates[second];
            (a.Rank, b.Rank) = (b.Rank, a.Rank);
            (a.Cell, b.Cell) = (b.Cell, a.Cell);
            foreach (var inmate in new[] { a, b })
            {
                inmate.Mopped = false;
                if (inmate.Rank == Rank.Detained) inmate.AppointedIn = Index;
            }
            return new Swap(first, second, reason);
        }

        /// <summary>The rope hangs in the death cell. It works while the door is locked and during labor.</summary>
        public bool MayPull(int who) => Running && Inmates[who].Present && Inmates[who].Rank == Rank.Condemned &&
            (Locked(who) || Now.Kind == Segment.Labor);

        public bool MayDig(int who) => Running && Inmates[who].Present && Inmates[who].Rank == Rank.Condemned &&
            !TunnelOpen && Informer < 0;

        /// <summary>True when this stroke breaks through.</summary>
        public bool Strike(int who)
        {
            if (!MayDig(who)) return false;
            Tunnel = Math.Min(settings.Dig, Tunnel + settings.DigStroke);
            return TunnelOpen;
        }

        public bool MayName(int who, int other) => Running && who >= 0 && who == Informer && other >= 0 &&
            Inmates[other].Present && Inmates[other].Rank == Rank.Lifer;

        public Swap? Name(int who, int other)
        {
            if (!MayName(who, other)) return null;
            Informer = -1;
            return Exchange(who, other, SwapReason.Named);
        }

        /// <summary>Client side: the published clock. The segment follows from the time.</summary>
        public void Show(float time, bool running, bool ended)
        {
            elapsed = time;
            Running = running;
            Ended = ended;
            Index = 0;
            while (Index < Timetable.Length - 1 && time >= Timetable[Index].End) Index++;
            inspected = Now.Checked && time >= Now.Check;
        }

        public void ShowTunnel(float progress, int informer, float nameBy)
        {
            Tunnel = progress;
            Informer = informer;
            NameBy = nameBy;
        }
    }

    /// <summary>What cleaning leaves behind in the prison.</summary>
    public static class PrisonWaste
    {
        /// <summary>Nobody cleans up properly for somebody else: half stays, or null when nothing is left.</summary>
        public static Portion? Half(Portion portion, Trace trace) =>
            portion.Amount < 2 ? null : new Portion(portion.Author, portion.Kind, portion.Amount / 2, trace);

        /// <summary>m² taken off the cleaner's own dried deposits for removing this much of somebody else's.</summary>
        public static float Credit(Portion before, Portion? after) => (before.Area - (after?.Area ?? 0)) / 2;

        /// <summary>Pays a debt off one dried deposit. Returns what remains of it and lowers the credit.</summary>
        public static Portion? Pay(Portion debt, ref float credit)
        {
            float unit = debt.Area / debt.Amount;
            int units = Math.Min(debt.Amount, (int)Math.Floor(credit / unit + .001f));
            credit -= units * unit;
            return units == debt.Amount ? null : new Portion(debt.Author, debt.Kind, debt.Amount - units, debt.Trace);
        }
    }
}
