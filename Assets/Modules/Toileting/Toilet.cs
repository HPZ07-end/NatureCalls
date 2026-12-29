using System.Linq;
using UnityEngine;
using NatureCalls.Player;

namespace NatureCalls.Facility
{
    /// <summary>
    /// A toilet a player can sit on. One player at a time: the seat is occupied until that player stands up.
    /// Which toilet a player uses is decided by the stall they stand in (<see cref="StallDoor.Containing"/>).
    /// </summary>
    public sealed partial class Toilet : InteractableComponent, ISharedState, IWaterFixture, IInteractableProvider, IHoldInteractable, ISharedStateAuthority
    {
        public Transform Anchor;
        public Transform Interior;
        [Tooltip("Optional standing area for a map toilet without a stall door.")]
        public BoxCollider OpenUseArea;
        public Movement Occupant { get; private set; }
        public bool IsOccupied => Occupant != null;
        [SerializeField] private Pipe pipe;
        [SerializeField] private Transform flushTarget;
        public Pipe ConnectedPipe => pipe;
        public void SetPipe(Pipe value) => pipe = value;
        public void SetFlushTarget(Transform value) => flushTarget = value;
        public bool IsBackflow { get; private set; }
        private readonly Core.Bowl bowl = new();
        public bool Clogged { get; private set; }
        public string Status => $"马桶 · {BowlStools} 份{(IsBackflow ? " · 倒灌" : "")}{(Blocked ? " · 堵塞" : "")}";
        public bool Blocked => Clogged || Water.Blocked;
        /// <summary>Versus: broken by the saboteur until repaired (owned by the saboteur-actions work).</summary>
        public bool IsBroken { get; set; }
        /// <summary>Versus: a toilet a player losing control can run to.</summary>
        public bool IsAvailable => !IsOccupied && !IsBackflow && !IsBroken;
        public float HoldSeconds => RoleRegistry.IsSaboteur(Occupant) ? 0f : 2f;
        public System.Collections.Generic.IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override int Priority => 100;
        public override float Distance => Interaction.ReachDistance;
        public override Transform Target => transform;
        public override Vector3 AimPoint => transform.position + transform.up * .55f - transform.forward * .12f;
        public override bool CanInteract(InteractionContext context) => (Map.MapRules.Current.Network ? !context.Busy && Interaction.InReach(context.Player, Target) && !IsOccupied && (Item.FindCarriedBy(context.Player) is Bucket || Item.FindCarriedBy(context.Player) is Plunger && Blocked) : Interaction.InReach(context, Target) &&
            ((Item.FindCarriedBy(context.Player) is Plunger && Blocked && !IsOccupied) ||
             (RoleRegistry.IsSaboteur(context.Player) && Item.FindCarriedBy(context.Player) is PaperRoll && !IsBroken && Cooldown.Ready(context.Player, this))));
        public override string Prompt(InteractionContext context) => Map.MapRules.Current.Network ? Item.FindCarriedBy(context.Player) is Bucket ? LidOpen?"按住补水":"短点打开水箱盖" : "上下压拔疏通" : "E  疏通";
        public override bool Perform(InteractionContext context)
        {
            if (Map.MapRules.Current.Network) { if (!CanInteract(context)) return false; if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this); if (Item.FindCarriedBy(context.Player) is Bucket) { LidOpen = !LidOpen; return true; } return Plunge(context.Player); }
            if (RoleRegistry.IsSaboteur(context.Player) && Item.FindCarriedBy(context.Player) is PaperRoll paper)
            {
                if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
                if (!Cooldown.Claim(context.Player, this, 20f)) return false;
                AddBlockage(40); paper.gameObject.SetActive(false); return true;
            }
            if (Blocked && Item.FindCarriedBy(context.Player) is Plunger && CanInteract(context))
            {
                if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
                Unclog();
                return true;
            }
            return false;
        }
        public void Backflow() { IsBackflow = true; var sink = MessSinkRegistry.Current; sink?.AddMess(Core.MessKind.Backflow, TargetCenter, sink.ToiletIndex(this)); }
        public void ClearBackflow() => IsBackflow = false;
        public void SetBackflowShared(bool value) => IsBackflow = value;
        public int SharedEntryCount => 10;
        public SharedFacilityValue ReadShared(int index)
        {
            if (index == 9) return new SharedFacilityValue(seatState);
            if (index >= 2) return WaterShared(index);
            var owner = Occupant != null ? Occupant.GetComponentsInParent<MonoBehaviour>(true).OfType<IClientOwner>().FirstOrDefault() : null;
            return index == 1 ? new SharedFacilityValue((ushort)BowlPaper, bowlColors) : new SharedFacilityValue(BowlState, owner != null ? owner.ClientId + 1 : 0);
        }
        public void ApplyShared(int index, SharedFacilityValue value)
        {
            if (index == 9) { ApplySeatState(value.State); return; }
            if (index >= 2) { ApplyWaterShared(index, value.State); return; }
            if (index == 1)
            {
                BowlPaper = value.State;
                bowlColors = value.Owner;
                RefreshBowl();
                return;
            }
            var next = FindMovement(value.Owner);
            if (Occupant != next && Seated) ReleaseSeat();
            Occupant = next;
            SetBowlState(value.State);
        }
        public int BowlPaper { get; private set; }
        public void AddBowlPaper() { BowlPaper = Mathf.Min(ushort.MaxValue, BowlPaper + 1); RefreshBowl(); }

        // ---- What is in the bowl until it is flushed (shared with everyone through the occupancy entry). ----
        public const int MaxBowlStools = 7;
        // Entry 1 carries one palette index + 1 per visible deposit, oldest in the low byte.
        // Zero keeps the original clay material when no color was published.
        private ulong bowlColors;
        private readonly Color[] localColors = new Color[MaxBowlStools];
        /// <summary>Number of deposits. Only the visible props are capped.</summary>
        public int BowlStools { get; private set; }
        /// <summary>Counts flushes (wraps at 16) so every peer can play the flush when it changes.</summary>
        public int FlushCount { get; private set; }
        private ushort BowlState => (ushort)(Mathf.Clamp(BowlStools, 0, 2047) | (Clogged ? 2048 : 0) | ((FlushCount & 15) << 12));
        private void SetBowlState(ushort state)
        {
            int flushes = state >> 12;
            if (flushes != FlushCount) { FlushCount = flushes; PlayFlush(); }
            BowlStools = state & 2047; Clogged = (state & 2048) != 0; RefreshBowl();
        }
        /// <summary>A working flush: the water swirls, whatever is in the bowl goes down, and the bowl is empty.</summary>
        public void Flush()
        {
            if (!waterAuthority || Blocked) return;
            Discharge();
            FlushCount = (FlushCount + 1) & 15;
            PlayFlush();
            ClearBowl();
        }

        public void AddBlockage(float amount)
        {
            if (waterAuthority && amount > 0 && float.IsFinite(amount))
                Water.Load = Mathf.Min(100, Water.Load + amount);
        }

        internal bool ClearBlockage()
        {
            if (!waterAuthority || !Blocked) return false;
            Unclog();
            return true;
        }

        private void Unclog()
        {
            Water.Load = 0;
            bowl.Unblock();
            Clogged = false;
        }

        private void Discharge()
        {
            var returned = bowl.Flush();
            Clogged = bowl.Blocked;
            Spray(returned);
        }

        /// <summary>Prison: the rope blocks the pipe without touching what is in the bowl.</summary>
        internal void Clog()
        {
            if (!waterAuthority) return;
            bowl.Block();
            Clogged = true;
        }

        /// <summary>Prison: a whole bucket at once.</summary>
        internal void PourIn(System.Collections.Generic.IReadOnlyList<Core.Portion> portions)
        {
            if (!waterAuthority) return;
            foreach (var portion in portions) Take(portion);
            BurstIfFull();
        }

        private void BurstIfFull()
        {
            if (!Map.MapRules.Current.Prison || bowl.Count < Map.MapRules.Current.PrisonSettings.Burst) return;
            var all = bowl.Burst();
            ClearBowl();
            Clogged = true;
            Spray(all);
            Map.Prison.Current?.Say(Map.Notice.ToiletBurst, System.Array.IndexOf(Map.Prison.Current.Pits, this));
        }

        private void Spray(Core.Portion[] returned)
        {
            var sink = MessSinkRegistry.Current;
            if (sink == null || returned.Length == 0) return;
            // In Prison the spray is ordinary floor dirt and the toilet stays usable.
            int index = Map.MapRules.Current.Prison ? -1 : sink.ToiletIndex(this);
            Vector3 front = Anchor ? Anchor.position : transform.position + transform.forward * .5f;
            for (int i = 0; i < returned.Length; i++)
            {
                float angle = i * 2.4f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * .25f;
                sink.AddPortion(Core.MessKind.Backflow, front + offset, index, null, returned[i]);
            }
        }

        internal void PlayFlush()
        {
            if (Core.RuntimeMode.Dedicated) return;
            MessFx.Splash(TargetCenter + Vector3.up * .02f, new Color(.72f, .88f, 1f, .9f), 22);
            var going = bowlLook; bowlLook = null; // let the current contents swirl away instead of vanishing
            var swirl = new GameObject("Flush swirl").AddComponent<FlushSwirl>();
            swirl.Begin(going, TargetCenter, MessArt.Current);
        }
        public void AddBowlStool() => AddBowlStool(new Core.Portion(default, Core.StoolKind.Soft, 1));
        public void AddBowlStool(Core.Portion portion)
        {
            if (!waterAuthority) return;
            Take(portion);
            BurstIfFull();
            if (Map.MapRules.Current.Prison) Map.Prison.Current?.Deposited(this);
        }
        private void Take(Core.Portion portion)
        {
            bowl.Deposit(portion);
            BowlStools = bowl.Count;
            if (BowlStools == 1) bowlColors = 0;
            if (BowlStools <= MaxBowlStools)
            {
                int slot = BowlStools - 1;
                localColors[slot] = LobbyPalette.ForAuthor(portion.Author);
                bowlColors |= (ulong)(LobbyPalette.IndexFor(portion.Author) + 1) << (slot * 8);
            }
            if (Map.MapRules.Current.Network) Water.Pollution = Mathf.Min(300, Water.Pollution + 100);
            RefreshBowl();
        }

        /// <summary>Flushing empties the bowl.</summary>
        public void ClearBowl() { bowl.Clear(); bowlColors = 0; Water.Pollution = 0; BowlStools = 0; BowlPaper = 0; RefreshBowl(); }

        private GameObject bowlLook;
        private Material paperMaterial;
        private void RefreshBowl()
        {
            if (Core.RuntimeMode.Dedicated) return;
            var art = MessArt.Current;
            if (art == null) return;
            if (bowlLook != null) Destroy(bowlLook);
            if (BowlStools == 0 && BowlPaper == 0) return;
            bowlLook = new GameObject("Bowl contents");
            bowlLook.transform.SetParent(transform, true);
            var water = TargetCenter;
            for (int i = 0; i < Mathf.Min(4, BowlPaper); i++)
            {
                var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                paper.name = "Used paper"; Destroy(paper.GetComponent<Collider>());
                paper.transform.SetParent(bowlLook.transform, true);
                paper.transform.SetPositionAndRotation(water + new Vector3((i % 2 == 0 ? -1 : 1) * .07f, .008f, .025f * i), Quaternion.Euler(0, 27 * i, 0));
                paper.transform.localScale = new Vector3(.07f, .008f, .05f);
                if (paperMaterial == null) { paperMaterial = new Material(art.Urine); paperMaterial.color = new Color(.86f, .84f, .74f); }
                paper.GetComponent<Renderer>().sharedMaterial = paperMaterial;
            }
            for (int i = 0; i < Mathf.Min(MaxBowlStools, BowlStools) && art.SoftSwirl != null; i++)
            {
                var piece = new GameObject("Bowl stool", typeof(MeshFilter), typeof(MeshRenderer));
                piece.transform.SetParent(bowlLook.transform, false);
                float angle = i * 2.4f, radius = i == 0 ? 0f : .05f + .012f * i;
                piece.transform.SetPositionAndRotation(water + new Vector3(Mathf.Cos(angle) * radius, -.01f, Mathf.Sin(angle) * radius), Quaternion.Euler(0, i * 67f, 0));
                piece.transform.localScale = Vector3.one * .28f;
                piece.GetComponent<MeshFilter>().sharedMesh = art.SoftSwirl;
                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = art.Stool;
                int code = (byte)(bowlColors >> (8 * i));
                if (code > 0 && code <= LobbyPalette.Count)
                    MessLook.Paint(renderer, waterAuthority ? localColors[i] : LobbyPalette.ColorOf(code - 1));
            }
        }
        private void OnDestroy() { if(Seated)ReleaseSeat(); if (bowlLook != null) Destroy(bowlLook); if (paperMaterial != null) Destroy(paperMaterial); }
        public void ReleaseOwner(ulong clientId) { if (OwnerId() == clientId + 1) { if(Seated)ReleaseSeat(); else Occupant = null; } }

        public bool CanSeat(Movement player) => Anchor != null && player != null && (Occupant == null || Occupant == player);
        public bool Contains(Movement player)
        {
            if (player == null) return false;
            var stall = GetComponentInParent<StallDoor>();
            if (stall != null) return stall.Contains(player);
            if (OpenUseArea == null || !OpenUseArea.enabled) return false;
            var feet = OpenUseArea.transform.InverseTransformPoint(player.transform.position);
            var delta = feet - OpenUseArea.center;
            var half = OpenUseArea.size * .5f;
            return Mathf.Abs(delta.x) <= half.x && Mathf.Abs(delta.y) <= half.y && Mathf.Abs(delta.z) <= half.z;
        }

        public static Toilet AtPlayer(Movement player)
        {
            var stall = StallDoor.Containing(player);
            if (stall != null && stall.Toilet != null) return stall.Toilet;
            return FindObjectsByType<Toilet>(FindObjectsSortMode.None)
                .FirstOrDefault(candidate => candidate.OpenUseArea != null && candidate.Contains(player));
        }

        public Vector3 TargetCenter => Interior != null && Interior != transform ? Interior.position : EstimatedBowl();

        // Some imported toilets (Map3) point Interior at the toilet root on the floor. Then estimate the water in the
        // bowl from the model: between the middle of the toilet and its front (the Anchor side), about 40% up.
        private Vector3? estimatedBowl;
        private Vector3 EstimatedBowl()
        {
            if (estimatedBowl.HasValue) return estimatedBowl.Value;
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0 || Anchor == null) return Anchor != null ? Anchor.position : transform.position;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) if (renderer is not LineRenderer) bounds.Encapsulate(renderer.bounds);
            var middle = new Vector3(bounds.center.x, 0, bounds.center.z);
            var front = new Vector3(Anchor.position.x, 0, Anchor.position.z);
            var flat = Vector3.Lerp(middle, front, .35f);
            estimatedBowl = new Vector3(flat.x, bounds.min.y + bounds.size.y * .4f, flat.z);
            return estimatedBowl.Value;
        }
        public float TargetRadius => Core.NeedsRules.TargetRadius;

        public bool Seat(Movement player)
        {
            if (!CanSeat(player)) return false;
            Occupant = player;
            player.Enter(Anchor);
            if(Map.Match.Mode!=Map.MatchMode.Networked)Map.PalaceRound.Current?.RecordUse(this);
            return true;
        }

        public void Release(Movement player)
        {
            if (Occupant == player) Occupant = null;
        }

        /// <summary>The host decides who sits here; peers only record it.</summary>
        public void ApplySharedOccupant(Movement player) => Occupant = player;

        private ulong OwnerId() => ReadShared(0).Owner;
        private static Movement FindMovement(ulong owner)
        {
            if (owner == 0) return null;
            foreach (var player in FindObjectsByType<Movement>(FindObjectsSortMode.None))
            {
                var identity = player.GetComponentsInParent<MonoBehaviour>(true).OfType<IClientOwner>().FirstOrDefault();
                if (identity != null && identity.ClientId + 1 == owner) return player;
            }
            return null;
        }

        public static Toilet SeatedOn(Movement player)
        {
            if (player == null || player.Seat == null) return null;
            return player.Seat.GetComponentInParent<Toilet>();
        }
    }

    /// <summary>The visible flush: a spinning water ring in the bowl, and the contents circling down and shrinking.</summary>
    public sealed class FlushSwirl : MonoBehaviour
    {
        public const float Seconds = 1.4f;
        private GameObject contents, ring;
        private Vector3 centre;
        private float age;

        public void Begin(GameObject going, Vector3 water, MessArt art)
        {
            contents = going; centre = water;
            if (contents != null) contents.transform.SetParent(transform, true);
            if (art != null && art.UrinePuddle != null)
            {
                ring = new GameObject("Swirl water", typeof(MeshFilter), typeof(MeshRenderer));
                ring.transform.SetParent(transform, false);
                ring.transform.SetPositionAndRotation(water + Vector3.up * .006f, Quaternion.identity);
                ring.GetComponent<MeshFilter>().sharedMesh = art.UrinePuddle;
                var renderer = ring.GetComponent<MeshRenderer>(); renderer.sharedMaterial = art.Splash != null ? art.Splash : art.Urine;
            }
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / Seconds);
            if (ring != null)
            {
                ring.transform.rotation = Quaternion.Euler(0, age * 720f, 0);
                ring.transform.localScale = new Vector3(.36f, .2f, .36f) * (1f - .6f * t);
            }
            if (contents != null)
                foreach (Transform piece in contents.transform)
                {
                    var offset = Vector3.ProjectOnPlane(piece.position - centre, Vector3.up);
                    offset = Quaternion.Euler(0, 540f * Time.deltaTime, 0) * offset * (1f - 1.2f * Time.deltaTime);
                    piece.position = centre + offset + Vector3.down * (.12f * t);
                    piece.localScale *= 1f - .9f * Time.deltaTime;
                }
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
