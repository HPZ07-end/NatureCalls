using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Connects one <see cref="PrisonDay"/> to the players, the doors and the deposits on the floor.</summary>
    [DefaultExecutionOrder(10), RequireComponent(typeof(Playground))]
    public sealed partial class Prison : MonoBehaviour, ISharedState, ISharedStateAuthority
    {
        public static Prison Current { get; private set; }
        public MapRules Rules;
        public Mesh[] Meshes;
        public Material[] Uniforms;
        public PrisonSettings Config => Rules.PrisonSettings;
        public PrisonDay Day { get; private set; }
        public bool Ended { get; private set; }
        public int Total => prisoners.Count(p => p.Player);

        public sealed class Prisoner
        {
            public Movement Player;
            public int Slot;
            internal float Sat, OffSeat, BannedUntil, TreadUntil, NextPush, MovedUntil;
            internal bool Treading;
            internal Vector3 Last;
            public Inmate Inmate => Current.Day.Inmates[Slot];
            public Rank Rank => Inmate.Rank;
            public PrisonBody Body => Current.Config.Body(Player.GetComponent<PlayerAppearance>().BodyType);
        }

        readonly Prisoner[] prisoners = new Prisoner[PrisonDay.Places];
        public Prisoner At(int slot) => prisoners[slot];
        public Prisoner Find(Movement player) => player ? System.Array.Find(prisoners, p => p.Player == player) : null;

        Playground world;
        bool authority;
        public void SetAuthority(bool value) => authority = value;
        Transform[] lines, homes, beds;
        BoxCollider[] cells;
        BoxCollider[] hall, latrine, tunnel, laundry;
        Transform post;
        public Transform Post => post;
        public Transform Line(int cell) => lines[cell];
        Transform shower;
        public Toilet[] Pits { get; private set; }
        public ChamberPot Pot { get; private set; }
        public Mop Mop { get; private set; }
        readonly bool[] done = new bool[2];
        public PrisonGate[] Doors { get; private set; }
        public PrisonGate LatrineGate { get; private set; }
        ProgressPoint[] mouths;
        public ProgressPoint TunnelMouth => mouths[0];

        void Awake()
        {
            if (!MapRules.Current.Prison) { enabled = false; return; }
            Current = this;
            world = GetComponent<Playground>();
            authority = Match.Mode != MatchMode.Networked;
            Day = new PrisonDay(Config);
            for (int i = 0; i < prisoners.Length; i++) prisoners[i] = new Prisoner { Slot = i };
            var roots = gameObject.scene.GetRootGameObjects();
            Transform Root(string key) => roots.First(g => g.name == key).transform;
            BoxCollider[] Region(string key) => Root(key).Find("Bounds").GetComponents<BoxCollider>();
            int n = PrisonDay.Places;
            lines = new Transform[n];
            homes = new Transform[n];
            beds = new Transform[n];
            cells = new BoxCollider[n];
            Doors = new PrisonGate[n];
            for (int i = 0; i < n; i++)
            {
                var cell = Root("Cell_" + (i + 1));
                lines[i] = cell.Find("RollCallLine");
                beds[i] = cell.Find("Mattress");
                homes[i] = Root("Spawn_" + (i + 1));
                cells[i] = cell.Find("Bounds").GetComponent<BoxCollider>();
                Doors[i] = cell.Find("Door").GetComponent<PrisonGate>();
            }
            hall = Region("Corridor");
            latrine = Region("Latrine");
            laundry = Region("Laundry");
            tunnel = Region("Chase");
            post = Root("GuardBooth").Find("Post");
            shower = Root("Latrine").Find("Shower");
            LatrineGate = Root("Latrine").Find("Gate").GetComponent<PrisonGate>();
            mouths = new[] { Root("Cell_4").Find("DigWall"), Root("Latrine").Find("Hole") }.Select(t =>
            {
                var p = t.GetComponent<ProgressPoint>();
                p.Refresh(false);
                return p;
            }).ToArray();
            Pits = new[] { "Squat_1", "Squat_2" }.Select(key => Root("Latrine").Find(key).GetComponent<Toilet>()).ToArray();
            Pot = roots.SelectMany(r => r.GetComponentsInChildren<ChamberPot>()).First();
            Mop = roots.SelectMany(r => r.GetComponentsInChildren<Mop>()).First();
            if (!RuntimeMode.Dedicated) gameObject.AddComponent<PrisonView>();
        }
        void OnDestroy() { if (Current == this) Current = null; }

        public void Register(Movement player, int slot)
        {
            var prisoner = prisoners[slot];
            prisoner.Player = player;
            prisoner.Last = player.transform.position;
            Gait.Ensure(player.gameObject);
            if (!RuntimeMode.Dedicated) player.gameObject.AddComponent<Uniform>().Bind(this, slot);
        }

        public void ReleaseOwner(ulong clientId)
        {
            foreach (var p in prisoners)
            {
                if (!p.Player || !p.Player.TryGetComponent<PrisonSync>(out var sync) || sync.OwnerClientId != clientId) continue;
                p.Player = null;
                if (!Day.Running) continue;
                Day.Leave(p.Slot);
            }
        }

        /// <summary>Tests fix the ranks: Detained, Lifers and the Condemned in this order.</summary>
        internal static int[] DealForTests;

        internal void Begin()
        {
            if (!authority) return;
            if (world.OfflinePlayer) Register(world.OfflinePlayer, 0);
            var order = prisoners.Where(p => p.Player).Select(p => p.Slot).OrderBy(_ => Random.value).ToArray();
            if (DealForTests != null) order = DealForTests.Where(order.Contains).ToArray();
            if (order.Length == 0) return;
            Day.Begin(order);
            foreach (int slot in order) Archive.ArchiveTracker.Report(prisoners[slot].Player, "rank:" + prisoners[slot].Rank);
            foreach (int slot in order) SendHome(prisoners[slot]);
            Say(Notice.Segment);
            MatchContext.Phase = MatchPhase.Playing;
        }

        /// <summary>Alone and offline there is nobody to change places with, so the rank can simply be picked.</summary>
        public bool Practising => authority && world.OfflinePlayer && Day.Running && !Ended && Total == 1;

        public void Practise(Rank rank)
        {
            var me = Find(world.OfflinePlayer);
            if (!Practising || me == null || me.Rank == rank) return;
            if (Pot.PickedUpBy) PutDown(Pot);
            var inmate = me.Inmate;
            inmate.Rank = rank;
            Archive.ArchiveTracker.Report(me.Player, "rank:" + rank);
            inmate.Cell = rank == Rank.Condemned ? PrisonDay.DeathCell : 0;
            inmate.LockedUntil = inmate.GateAt = 0;
            SendHome(me);
        }

        // ---------- places ----------

        internal static bool Within(BoxCollider[] region, Vector3 at)
        {
            at.y += .1f;
            foreach (var box in region) if (box.bounds.Contains(at)) return true;
            return false;
        }
        public bool InLatrine(Vector3 at) => Within(latrine, at);
        public bool InTunnel(Vector3 at) => Within(tunnel, at);
        public bool InCell(int cell, Vector3 at) => cells[cell].bounds.Contains(at + Vector3.up * .1f);
        /// <summary>The floors the Detained answers for.</summary>
        public bool Public(Vector3 at) => Within(hall, at) || Within(laundry, at) || Within(latrine, at);
        static float Distance(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        public bool OnPost(int slot)
        {
            var p = prisoners[slot];
            if (!p.Player) return false;
            var at = p.Player.transform.position;
            return p.Rank == Rank.Detained ? Distance(at, post.position) <= Config.PostRadius || Within(laundry, at)
                : Distance(at, lines[p.Inmate.Cell].position) <= Config.LineRadius;
        }

        // ---------- moving people ----------

        internal void Move(Prisoner p, Vector3 at, float yaw)
        {
            var player = p.Player;
            Interrupt(player);
            if (player.TryGetComponent<PrisonSync>(out var sync) && sync.IsSpawned) sync.PlaceRpc(at, yaw);
            else player.Place(at, yaw);
            p.MovedUntil = Time.time + 1;
            p.Last = at;
        }

        void Interrupt(Movement player)
        {
            foreach (var pit in Pits) pit.Eject(player);
            if (player.TryGetComponent<ToiletingSync>(out var sync) && sync.IsSpawned) sync.Interrupt();
            else player.GetComponent<Input.PlayerInput>().AbortSquat();
        }

        void SendHome(Prisoner p)
        {
            var home = homes[p.Inmate.Cell];
            Move(p, home.position, home.eulerAngles.y);
        }

        void Front(Prisoner p, int cell)
        {
            var line = lines[cell].position;
            Move(p, new Vector3(0, .025f, line.z), 0);
        }

        void Escort(int slot, bool caught)
        {
            Archive.ArchiveTracker.Report(prisoners[slot].Player, "lock");
            Say(caught ? Notice.Caught : Notice.Absent, slot);
            SendHome(prisoners[slot]);
        }

        // ---------- the round ----------

        public void Advance(float seconds)
        {
            if (!authority || Ended || !Day.Running) return;
            float left = seconds;
            while (left > 0)
                switch (Day.Advance(ref left))
                {
                    case Moment.Segment: Turn(); break;
                    case Moment.Check: Check(); break;
                    case Moment.LightsOut: LightsOut(); return;
                }
            if (Day.Informer >= 0 && Day.Elapsed >= Day.NameBy) NameAnyone();
            for (int i = 0; i < Pits.Length; i++) WatchPit(i, seconds);
            foreach (var p in prisoners)
            {
                if (!p.Player) continue;
                var at = p.Player.transform.position;
                var delta = at - p.Last;
                if (Time.time > p.MovedUntil && delta.sqrMagnitude is > .00001f and < 1)
                    foreach (var other in prisoners)
                        if (other.Player && other != p) Push(p, other, delta);
                p.Last = at;
                Tread(p, at);
            }
            if (Pot.PickedUpBy && Find(Pot.PickedUpBy)?.Rank != Rank.Condemned) PutDown(Pot);
            MatchContext.Elapsed = Day.Elapsed;
        }

        void Turn()
        {
            Say(Notice.Segment);
            if (Day.Now.Kind != Segment.Labor) return;
            foreach (var p in prisoners)
                if (p.Player && p.Rank != Rank.Detained && InLatrine(p.Player.transform.position))
                    Move(p, new Vector3((p.Slot - 1.5f) * .3f, .025f, 10.9f - (p.Slot & 1) * .7f), 180);
        }

        void Check()
        {
            var seen = new Sighting[PrisonDay.Places];
            for (int i = 0; i < seen.Length; i++)
            {
                var p = prisoners[i];
                if (!p.Player) continue;
                seen[i].OnPost = OnPost(i);
                seen[i].InTunnel = InTunnel(p.Player.transform.position);
                seen[i].Public = PublicArea(i);
                seen[i].OthersWet = world.Messes.Any(m => m && m.Portion.Present && !m.Dry && Public(m.transform.position) &&
                    !m.Portion.Author.Equals(StoolOutput.AuthorOf(p.Player)));
            }
            var verdict = Day.Inspect(seen);
            foreach (var p in prisoners)
                if (p.Player) Archive.ArchiveTracker.Report(p.Player, verdict.Escorted.Contains(p.Slot) ? "!查人 · 押回" : "!查人 · 未押回");
            Say(Notice.Check);
            if (verdict.Swap.HasValue) Swapped(verdict.Swap.Value);
            foreach (int slot in verdict.Escorted) Escort(slot, false);
            if (verdict.TunnelFound) Say(Notice.TunnelFound, Day.Informer);
        }

        /// <summary>m² of wet deposits and fresh mop marks somebody has on the public floors.</summary>
        public float PublicArea(int slot)
        {
            if (!prisoners[slot].Player) return 0;
            var author = StoolOutput.AuthorOf(prisoners[slot].Player);
            float area = 0;
            foreach (var mess in world.Messes)
                if (mess && mess.Portion.Present && mess.Portion.Author.Equals(author) && (!mess.Dry || Fresh(mess)) &&
                    Public(mess.transform.position)) area += mess.Portion.Area;
            return area;
        }
        public static bool Fresh(Mess mess) => mess.Portion.Trace == Trace.Scrubbed && Mess.Now < mess.DroppedAt + 2 * Portion.DrySeconds;

        void Swapped(Swap swap)
        {
            Say((Notice)((int)Notice.SwapDirt + (int)swap.Reason), swap.First, swap.Second);
            foreach (int slot in new[] { swap.First, swap.Second })
            {
                var p = prisoners[slot];
                Archive.ArchiveTracker.Report(p.Player, "rank:" + p.Rank);
                Archive.ArchiveTracker.Report(p.Player, "!换级 · " + swap.Reason);
                if (p.Rank == Rank.Condemned && p.Player && !InCell(PrisonDay.DeathCell, p.Player.transform.position)) SendHome(p);
            }
            // Whoever lost the death cell must not stay behind its locked door.
            foreach (var p in prisoners)
                if (p.Player && p.Rank != Rank.Condemned && Day.CellLocked(PrisonDay.DeathCell) &&
                    InCell(PrisonDay.DeathCell, p.Player.transform.position)) Front(p, PrisonDay.DeathCell);
        }

        void LightsOut()
        {
            foreach (var p in prisoners)
            {
                if (!p.Player) continue;
                Interrupt(p.Player);
                var needs = p.Player.GetComponent<PlayerNeeds>();
                needs.CancelRelease();
                needs.Toileting = false;
                if (!needs.CanRelease || !needs.Reserve()) continue;
                var kind = needs.NextStoolKind;
                if (!needs.Settle(true)) continue;
                var bed = beds[p.Inmate.Cell].position + Vector3.up * .1f;
                world.AddPortion(kind == StoolKind.Loose ? MessKind.LooseStool : MessKind.Dropping, bed, -1, p.Player,
                    StoolOutput.Released(p.Player, kind));
            }
            Say(Notice.LightsOut);
            Ended = true;
            MatchContext.Elapsed = Day.Elapsed;
            MatchContext.Phase = MatchPhase.Ended;
        }

        // ---------- bodies ----------

        public float Imbalance(Movement player)
        {
            var p = Find(player);
            if (p == null) return 1;
            var at = player.transform.position;
            bool wet = Distance(at, shower.position) < 1 || world.Messes.Any(m => m &&
                m.Kind is MessKind.Puddle or MessKind.Backflow or MessKind.LooseStool && !m.Dry && Distance(at, m.transform.position) < .55f);
            return p.Body.Imbalance * (wet ? Config.Wet : 1);
        }

        // Remote avatars have disabled CharacterControllers. Prevent crossing on the moving owner,
        // then let the server apply the actual impact and owner displacement.
        internal Vector3 Block(Movement player, Vector3 motion)
        {
            foreach (var p in prisoners)
            {
                if (!p.Player || p.Player == player) continue;
                var offset = p.Player.transform.position - player.transform.position;
                if (Mathf.Abs(offset.y) > 1) continue;
                offset.y = 0;
                float approach = Vector3.Dot(motion, offset.normalized);
                float gap = Mathf.Max(0, offset.magnitude - .56f);
                if (approach > gap) motion -= offset.normalized * (approach - gap);
            }
            return motion;
        }

        public void Push(Prisoner from, Prisoner to, Vector3 delta)
        {
            if (!authority || !Rules.PlayerPush || Time.time < to.NextPush || to.Player.IsCrawling || from.Player.IsCrawling) return;
            Vector3 offset = to.Player.transform.position - from.Player.transform.position;
            if (offset.magnitude > .74f || Vector3.Dot(delta, offset) <= 0) return;
            var gait = to.Player.GetComponent<Gait>();
            if (!gait.Eligible) return;
            to.NextPush = Time.time + Config.PushCooldown;
            float force = from.Body.Push / to.Body.Push;
            gait.State.Impact(Config.Impact * force * Imbalance(to.Player));
            gait.Apply(gait.State.Balance, gait.State.FallSeconds, gait.State.FallSide);
            var move = Vector3.ProjectOnPlane(offset, Vector3.up).normalized * (Config.PushDistance * force + Mathf.Max(0, .55f - offset.magnitude));
            var sync = to.Player.GetComponent<PrisonSync>();
            if (sync.IsSpawned) sync.PushRpc(move);
            else to.Player.GetComponent<CharacterController>().Move(move);
        }

        void Update()
        {
            if (!authority && Day.Running) Day.Show(Day.Elapsed + Time.deltaTime, true, false);
            foreach (var point in mouths) point.Refresh(Day.TunnelOpen);
            for (int i = 0; i < Doors.Length; i++) Doors[i].Set(!Day.CellLocked(i));
            var mine = world.Camera ? Find(world.Camera.Target) : null;
            LatrineGate.Show(mine == null || Day.LatrineOpen(mine.Slot));
            // Everybody drives their own body, so the gate only has to stop the right people here.
            // It never locks anybody in, including those who came through the tunnel.
            foreach (var p in prisoners)
                if (p.Player && p.Player.TryGetComponent<CharacterController>(out var body) && body.enabled)
                    Physics.IgnoreCollision(body, LatrineGate.Solid, Day.LatrineOpen(p.Slot) || p.Player.transform.position.z > 11.68f);
        }
    }
}
