using System;

namespace NatureCalls.Core
{
    [Serializable]
    public sealed class PrisonBody
    {
        public float Crawl, Endurance, Imbalance, Dig, Load, Push;
        public int Capacity;
        public PrisonBody(float crawl, int capacity, float endurance, float imbalance, float dig, float load, float push)
        {
            Crawl = crawl; Capacity = capacity; Endurance = endurance;
            Imbalance = imbalance; Dig = dig; Load = load; Push = push;
        }
    }

    [Serializable]
    public sealed class PrisonSettings
    {
        public float WalkSpeedScale = 1.2f;
        public int Duration = RoundClock.MapSeconds, Interval = 70, Grace = 10, Limit = 100;
        public int Absent = 20, CellMess = 5, Poster = 25, Backflow = 10, PublicMess = 3;
        public int Wall = 40, Main = 30, RubbleEvery = 5, Dirty = 8;
        public float Hit = 1.2f, Brush = 6, Mop = 2, StoneLoad = 30, StoolLoad = 25;
        public float BowelSeconds = 30, LooseBonus = .4f;
        public float Wet = 1.5f, Cart = 1.5f, Impact = 32, PushDistance = .25f, PushCooldown = .4f;
        public float Reach = 1.35f, LineRadius = .56f, DrainRadius = .45f, Kick = .45f;
        public PrisonBody Swift = new(1.4f,2,1,1,.8f,1,.7f);
        public PrisonBody Balanced = new(1,3,1.5f,.8f,1,1,1);
        public PrisonBody Tall = new(.7f,5,1,1,1.5f,1.3f,1.5f);
        public PrisonBody Body(PlayerBodyType type) => type switch
        {
            PlayerBodyType.Swift => Swift, PlayerBodyType.Tall => Tall, _ => Balanced
        };
    }

    public enum Escape { Waiting, Playing, Won, Partial, Failed }

    public sealed class PrisonState
    {
        readonly PrisonSettings settings;
        public PrisonState(PrisonSettings settings) { this.settings = settings; Next = settings.Interval; }
        public Escape Result;
        private double elapsed;
        public float Elapsed { get => (float)elapsed; set => elapsed = value; }
        public float Next;
        public void Advance(float seconds)
        {
            if (Result == Escape.Playing && seconds > 0 && !float.IsInfinity(seconds))
                elapsed = Math.Min(settings.Duration, elapsed + seconds);
        }
        public int Alert, Dirt;
        public bool Calling => Result == Escape.Playing && Elapsed >= Next;
        public bool Due => Calling && Elapsed >= Next + settings.Grace;
        public void Inspect(int absent, int cellMess, int posters, int backflow, int outside)
        {
            Alert = Math.Min(settings.Limit, Alert + absent * settings.Absent + cellMess * settings.CellMess
                + posters * settings.Poster + backflow * settings.Backflow + outside * settings.PublicMess);
            Next += settings.Interval;
            if (Alert >= settings.Limit) Result = Escape.Failed;
        }
        public Escape Evaluate(int escaped, int present)
        {
            if (Result != Escape.Playing) return Result;
            if (escaped == present && present > 0) Result = Escape.Won;
            else if (elapsed >= settings.Duration) Result = escaped > 0 ? Escape.Partial : Escape.Failed;
            return Result;
        }
        public bool Clean(bool cart)
        {
            if (!cart) return true;
            if (Dirt >= settings.Dirty) return false;
            Dirt++;
            return true;
        }
    }

    public sealed class Pocket
    {
        public int Count;
        public bool Take(int capacity)
        {
            if (Count >= capacity) return false;
            Count++;
            return true;
        }
        public int Drop(bool yard, bool fall)
        {
            int removed = fall ? Count : Math.Min(Count, 1);
            Count -= removed;
            return yard && !fall ? 0 : removed;
        }
    }

    public sealed class Progress
    {
        public int Hits;
        public bool Strike(int limit, int every)
        {
            if (Hits >= limit) return false;
            Hits++;
            return every > 0 && Hits % every == 0;
        }
    }
}
