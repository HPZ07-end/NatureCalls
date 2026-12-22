using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    [DefaultExecutionOrder(10), RequireComponent(typeof(Playground))]
    public sealed partial class Prison : MonoBehaviour, ISharedState, ISharedStateAuthority
    {
        public static Prison Current { get; private set; }
        public MapRules Rules;
        public Mesh[] Meshes;
        public Material[] Uniforms;
        public PrisonSettings Config => Rules.PrisonSettings;
        public PrisonState State { get; private set; }
        public bool Ended => State.Result is Escape.Won or Escape.Failed or Escape.Partial;
        public int Escaped => cells.Count(c => c.Player && c.Escaped);
        public int Total => cells.Count(c => c.Player);
        public ProgressPoint Main { get; private set; }
        public sealed class Cell
        {
            public Movement Player;
            public Transform Line, Mattress, Poster;
            public BoxCollider Bounds;
            public Toilet Toilet;
            public ProgressPoint Wall;
            public readonly Pocket Pocket = new();
            public bool Exposed, Spoon, Escaped;
            internal float HeldUntil, Work, NextPush;
            internal Component Target;
            internal Vector3 Last;
            internal int Steps;
            public PrisonBody Body => Current.Config.Body(Player.GetComponent<PlayerAppearance>().BodyType);
        }
        readonly Cell[] cells = new Cell[4];
        public Cell At(int slot) => cells[slot];
        public Cell Find(Movement player) => player ? System.Array.Find(cells, c => c.Player == player) : null;
        public int Slot(Movement player) => System.Array.FindIndex(cells, c => c.Player == player);
        Playground world;
        Transform cart, shower;
        Collider yard, exit;
        internal Transform ExitPoint => exit ? exit.transform : null;
        Collider[] hidden;
        Toilet[] toilets;
        Drain[] drains;
        bool authority;
        int driver = -1;
        public bool Driving(Movement player) => driver >= 0 && cells[driver].Player == player;
        public void SetAuthority(bool value) => authority = value;
        public void ReleaseOwner(ulong clientId)
        {
            for (int i = 0; i < cells.Length; i++)
                if (cells[i].Player && cells[i].Player.GetComponent<PrisonSync>().OwnerClientId == clientId)
                {
                    if (driver == i) driver = -1;
                    cells[i].Player = null;
                }
        }
        void Awake()
        {
            if (!MapRules.Current.Prison) { enabled = false; return; }
            Current = this;
            world = GetComponent<Playground>();
            authority = Match.Mode != MatchMode.Networked;
            State = new PrisonState(Config);
            var roots = gameObject.scene.GetRootGameObjects();
            Transform Root(string key) => roots.First(g => g.name == key).transform;
            ProgressPoint Point(Transform t, int limit)
            {
                var p = t.gameObject.AddComponent<ProgressPoint>();
                p.Limit = limit;
                return p;
            }
            for (int i = 0; i < cells.Length; i++)
            {
                var t = Root("Cell_" + (i+1));
                cells[i] = new Cell {
                    Line = t.Find("RollCallLine"), Mattress = t.Find("Mattress"), Poster = t.Find("Poster"),
                    Wall = Point(t.Find("DigWall"), Config.Wall), Toilet = t.Find("Toilet").GetComponent<Toilet>(),
                    Bounds = t.Find("Bounds").GetComponent<BoxCollider>()
                };
            }
            Main = Point(Root("Sewer").Find("BreakWall"), Config.Main);
            exit = Root("Sewer").Find("Exit").GetComponent<Collider>();
            yard = Root("Yard").Find("Bounds").GetComponent<Collider>();
            hidden = Root("Chase").Find("Bounds").GetComponents<Collider>()
                .Append(Root("Sewer").Find("Bounds").GetComponent<Collider>()).ToArray();
            cart = Root("Laundry").Find("MopCart");
            cart.GetComponent<BoxCollider>().isTrigger = true;
            shower = Root("Latrine").Find("Shower");
            drains = roots.SelectMany(r => r.GetComponentsInChildren<Drain>()).ToArray();
            toilets = roots.SelectMany(r => r.GetComponentsInChildren<Toilet>()).ToArray();
            if (!RuntimeMode.Dedicated) gameObject.AddComponent<PrisonView>();
        }
        void OnDestroy() { if (Current == this) Current = null; }
        public void Register(Movement player, int slot)
        {
            var cell = cells[slot];
            cell.Player = player;
            cell.Last = player.transform.position;
            cell.Steps = Gait.Ensure(player.gameObject).Steps;
            if (!RuntimeMode.Dedicated) player.gameObject.AddComponent<Uniform>().Bind(this, slot);
        }
        internal void Begin()
        {
            if (!authority) return;
            if (world.OfflinePlayer) Register(world.OfflinePlayer, 0);
            State.Result = Escape.Playing;
            MatchContext.Phase = MatchPhase.Playing;
        }
        static float Distance(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a-b, Vector3.up).magnitude;
        void Inspect()
        {
            int absent = 0, inside = 0, outside = 0;
            foreach (var c in cells)
                if (c.Player && (c.Escaped || Distance(c.Player.transform.position,c.Line.position) > Config.LineRadius)) absent++;
            foreach (var mess in world.Messes)
            {
                if (!mess) continue;
                var pos = mess.transform.position;
                if (hidden.Any(h => h.bounds.Contains(pos))) continue;
                if (cells.Any(c => c.Bounds.bounds.Contains(pos))) inside++;
                else if (!yard.bounds.Contains(pos)) outside++;
            }
            State.Inspect(absent, inside, cells.Count(c => c.Exposed), cells.Count(c => c.Toilet.IsBackflow), outside);
        }
        public void Advance(float seconds)
        {
            if (!authority || State.Result != Escape.Playing) return;
            State.Advance(seconds);
            foreach (var c in cells)
            {
                if (!c.Player || c.Escaped) continue;
                var player = c.Player;
                var pos = player.transform.position;
                if (State.Elapsed < Config.Duration && Main.Open && player.IsCrawling && exit.bounds.Contains(pos + Vector3.up * .25f))
                {
                    c.Escaped = true;
                    if (Driving(player)) driver = -1;
                    Retire(player);
                    continue;
                }
                if (Driving(player)) cart.position = pos + player.transform.forward * .65f;
                var gait = player.GetComponent<Gait>();
                var delta = pos - c.Last;
                if (delta.sqrMagnitude < 1 && delta.sqrMagnitude > .00001f)
                {
                    Kick(c, pos, delta);
                    foreach (var other in cells)
                        if (other.Player && !other.Escaped && other != c) Push(c,other,delta);
                }
                c.Last = pos;
                if (gait.Falling || c.Steps != gait.Steps)
                {
                    int count = c.Pocket.Drop(yard.bounds.Contains(pos + Vector3.up*.1f), gait.Falling);
                    for (int i=0;i<count;i++) world.AddMess(MessKind.Rubble,pos-player.transform.forward*.42f+player.transform.right*(i*.12f));
                    c.Steps = gait.Steps;
                }
                if (Time.time <= c.HeldUntil && c.HeldUntil > 0 && CanAct(c)) Work(c,seconds);
                else { c.Target = null; c.Work = 0; }
            }
            while (State.Due && Config.Interval > 0) Inspect();
            State.Evaluate(Escaped, Total);
            MatchContext.Elapsed = State.Elapsed;
            if (Ended) MatchContext.Phase = MatchPhase.Ended;
        }
        static void Retire(Movement player)
        {
            player.GetComponent<PlayerNeeds>().StopRound();
            player.GetComponent<Input.PlayerInput>().enabled = false;
            player.SetControl(false);
            foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }
        public float Imbalance(Movement player)
        {
            var c = Find(player);
            if (c == null) return 1;
            var pos = player.transform.position;
            bool wet = Distance(pos,shower.position)<1 || world.Messes.Any(m => m &&
                m.Kind is MessKind.Puddle or MessKind.Backflow or MessKind.LooseStool && Distance(pos,m.transform.position)<.55f);
            return c.Body.Imbalance * (wet ? Config.Wet : 1) * (Driving(player) ? Config.Cart : 1);
        }
        // Remote avatars have disabled CharacterControllers. Prevent crossing on the moving owner,
        // then let the server apply the actual impact and owner displacement.
        internal Vector3 Block(Movement player, Vector3 motion)
        {
            foreach (var c in cells)
            {
                if (!c.Player || c.Player == player || c.Escaped) continue;
                var offset = c.Player.transform.position - player.transform.position;
                if (Mathf.Abs(offset.y) > 1) continue;
                offset.y = 0;
                float approach = Vector3.Dot(motion,offset.normalized);
                float gap = Mathf.Max(0,offset.magnitude - .56f);
                if (approach > gap) motion -= offset.normalized * (approach-gap);
            }
            return motion;
        }
        public void Push(Cell from, Cell to, Vector3 delta)
        {
            if (!authority || !Rules.PlayerPush || Time.time < to.NextPush || to.Player.IsCrawling || from.Player.IsCrawling) return;
            Vector3 offset = to.Player.transform.position - from.Player.transform.position;
            if (offset.magnitude > .74f || Vector3.Dot(delta,offset) <= 0) return;
            var gait = to.Player.GetComponent<Gait>();
            if (!gait.Eligible) return;
            to.NextPush = Time.time + Config.PushCooldown;
            float force = from.Body.Push / to.Body.Push;
            gait.State.Impact(Config.Impact * force * Imbalance(to.Player));
            gait.Apply(gait.State.Balance,gait.State.FallSeconds,gait.State.FallSide);
            var move = Vector3.ProjectOnPlane(offset,Vector3.up).normalized * (Config.PushDistance * force + Mathf.Max(0,.55f-offset.magnitude));
            var sync = to.Player.GetComponent<PrisonSync>();
            if (sync.IsSpawned) sync.PushRpc(move);
            else to.Player.GetComponent<CharacterController>().Move(move);
        }
    }
}
