using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;

namespace NatureCalls.Input
{
    [RequireComponent(typeof(Movement), typeof(Posture))]
    public sealed partial class PlayerInput : MonoBehaviour
    {
        private HandsController handsController;
        private InteractionController interactionController;
        private BodyController bodyController;
        private WaterController waterController;
        private ToiletingController toiletingController;
        private InputReader reader;
        internal SpacePracticeNeeds SpacePractice { get; set; }
        private float spaceThrowHeld;
        private SpaceRepairItem spaceThrowItem;
        private readonly GaitControls controls = new();
        private Gait gait;
        private GaitControls.Hand carryingHand;
        private Item trialItem;
        private float pickupPendingUntil;
        public bool HoldingUrine { get; private set; }
        public bool HoldingBowel { get; private set; }
        private Movement movement;
        private Posture posture;
        private DoorSync facilities;
        private NeedsSync needsSync;
        private PlayerNeeds needs;
        public enum Stage { None, Squatting, Aiming, Urinating, Cleaning }
        public Stage Phase { get; private set; }
        /// <summary>Squat ↔ aim follows the head: bowed past <see cref="ToiletGaze.AimPitch"/> aims, looking back up leaves it.</summary>
        public void RefreshAimPhase()
        {
            if (Map.MapRules.Current.Full) return;
            if (Phase == Stage.Squatting && movement.Pitch >= ToiletGaze.AimPitch) { Phase = Stage.Aiming; if (needs != null) needs.Aiming = true; }
            else if (Phase == Stage.Aiming && movement.Pitch < ToiletGaze.AimPitch - 15f) { Phase = Stage.Squatting; if (needs != null) needs.Aiming = false; }
        }
        /// <summary>WASD moves the player except while aiming (squat look-down or urination); squatting still shuffles.</summary>
        public bool AcceptsWalking => Phase != Stage.Aiming && Phase != Stage.Urinating;
        /// <summary>V aims first; the stream starts only after C confirms.</summary>
        public bool UrineFlowing { get; private set; }
        /// <summary>Whether a stool leaving the buttocks right now drops into the bowl.</summary>
        public bool ButtOverBowl => toilet != null && Vector3.Distance(Vector3.ProjectOnPlane(ButtLanding() + new Vector3(correction.x, 0, correction.y), Vector3.up), Vector3.ProjectOnPlane(TargetCenter, Vector3.up)) <= TargetRadius;
        /// <summary>The toilet being used (seat, or the bowl aimed at while peeing), or null.</summary>
        public Toilet CurrentToilet => toilet;
        public bool IsToileting => Phase == Stage.Squatting || Phase == Stage.Aiming || Phase == Stage.Urinating;
        public bool Unwiped => needs != null && needs.Unwiped;
        public Item HeldItem => Item.FindCarriedBy(movement);
        public int PaperRemainingUses => HeldItem is PaperRoll roll ? roll.RemainingUses : 0;
        public IInteractable Focus { get; private set; }
        /// <summary>The long-press target currently being held, or null; the lobby draws its progress bar from this.</summary>
        public IHoldInteractable HoldTarget => heldInteract;
        public float HoldProgress => heldInteract == null ? 0 : Mathf.Clamp01(heldInteractSeconds / Mathf.Max(.0001f, heldInteract.HoldSeconds));
        public bool HoldCompleted => heldInteract != null && heldInteractDone;
        public string FocusPrompt { get; private set; } = "";
        public string FPrompt => MapRules.Current.Palace || MapRules.Current.Full && Unwiped && HeldItem is PaperRoll ? "" : DressingRoomStool.CarriedBy(movement) != null || HeldItem is StepStool ? "F  放下凳子" :
            Unwiped ? (HeldItem is PaperRoll ? "F  擦拭" : "F  用手擦拭") :
            HeldItem is Mop ? "F  长按清理" : "";
        public Vector3 TargetCenter => toilet != null ? toilet.TargetCenter : urinal != null ? urinal.TargetCenter : CurrentLanding;
        public float TargetRadius => NeedsRules.TargetRadius;
        /// <summary>The two axes the target circle lies in: the floor for a toilet, the wall for a urinal.</summary>
        public (Vector3 x, Vector3 y) TargetAxes
        {
            get
            {
                if (urinal == null) return (Vector3.right, Vector3.forward);
                var facing = Vector3.ProjectOnPlane(urinal.TargetCenter - urinal.FrontPosition, Vector3.up).normalized;
                return (Vector3.Cross(Vector3.up, facing), Vector3.up);
            }
        }
        public Vector3 CurrentLanding { get; private set; }
        public float Elapsed => Phase == Stage.Cleaning ? cleanElapsed : accuracy?.Elapsed ?? 0;
        public float Duration => Phase == Stage.Cleaning ? cleaning?.CleaningSeconds ?? NeedsRules.CleaningSeconds : accuracy?.Duration ?? 0;
        public float CurrentAccuracy => accuracy?.Value ?? 0;
        public float CleaningProgress => Phase == Stage.Cleaning ? Mathf.Clamp01(cleanElapsed / (cleaning?.CleaningSeconds ?? NeedsRules.CleaningSeconds)) : 0;
        private Toilet toilet;
        private Urinal urinal;
        private Accuracy accuracy;
        private Vector2 correction;
        private Vector2 noiseSeed;
        private Vector3 initialLanding;
        private float requested = -1, cleanElapsed, nextCleanReport;
        private IHoldInteractable heldInteract;
        public float SpaceRepairProgress => MapRules.Current.Space && Focus is SpaceWallRepair target
            ? target.Progress : heldInteract is SpaceWallRepair wall && wall.HoldSeconds > 0 ? Mathf.Clamp01(heldInteractSeconds / wall.HoldSeconds) : 0f;
        internal int SpacePlacements { get; set; }
        internal int SpaceTransits { get; set; }
        public bool SpaceThrowCharging => spaceThrowItem != null && spaceThrowHeld >= .25f;
        public float SpaceThrowCharge => Mathf.Clamp01((spaceThrowHeld - .25f) / 1.25f);
        private float heldInteractSeconds;
        private bool heldInteractDone;
        private bool urineMode, seatedUrine;
        private float heldToolSeconds;
        private Mess cleaning;
        private bool Online => facilities != null && facilities.IsSpawned;
        public bool CaptureMouse = true;
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;
        private void Awake()
        {
            movement = GetComponent<Movement>();
            gait = Gait.Ensure(gameObject);
            posture = GetComponent<Posture>();
            facilities = GetComponent<DoorSync>();
            needsSync = GetComponent<NeedsSync>();
            needs = GetComponent<PlayerNeeds>();
            if (needs != null) needs.AutoToiletRequested += AutoToilet;
            ToiletingView.Attach(gameObject); // look-down, falling stool, urine arc, comfort sparkles

            handsController = new HandsController(this);
            interactionController = new InteractionController(this);
            bodyController = new BodyController(this);
            waterController = new WaterController(this);
            toiletingController = new ToiletingController(this);
            reader = new InputReader();
        }
        private void OnEnable() => reader?.Enable();
        private void OnDisable()
        {
            Rescue?.Close();
            Rescue = null;
            reader?.Disable();
            CancelInput();
            CancelCleaning();
            Unlock();
        }
        private void OnDestroy() { if (needs != null) needs.AutoToiletRequested -= AutoToilet; reader?.Dispose(); }
        private void AutoToilet(Toilet target)
        {
            if (target == null || Phase != Stage.None || !BeginGranted(target, null)) return;
            // Loss-of-control uses the same authority path but confirms immediately.
            Phase = Stage.Aiming; if (needs != null) needs.Aiming = true; FinishToileting();
        }
        public static void Unlock() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        private void OnApplicationFocus(bool focused) { if (!focused) { CancelInput(); Unlock(); } }
        private void Update()
        {
            var intent = reader.Read();
            if (Rescue != null)
            {
                if (Rescue.Tick(intent.Release))
                {
                    Rescue.Close();
                    Rescue = null;
                    RescueTarget = null;
                    if (Application.isFocused && CaptureMouse && movement.Controlled)
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                }
                return;
            }
            if (NatureCalls.Map.Match.Frozen) { CancelInput(); return; }
            if (requested >= 0 && Time.time > requested + 2) requested = -1;
            RefreshAimPhase();
            if (Map.MapRules.Current.Gait && gait.Falling)
            {
                CancelInput();
                if (Online) facilities.GetComponent<GaitSync>().ReportGait(0, false, true);
                else gait.Tick(0, false, true, Time.deltaTime);
                movement.Move(Vector2.zero, Time.deltaTime);
                return;
            }
            if (!movement.Controlled)
            {
                CancelInput();
                // Connection-toilet water view: the player is parked and the cursor is free, so E presses the
                // flush button under the mouse pointer (the crosshair path below only runs while controlled).
                if (Application.isFocused && intent.Interact) TryFlushLobbyFromPointer();
                return;
            }
            // Esc leaves a toileting aim that has not started; once started it does nothing. Otherwise it frees the mouse.
            if (intent.Release) { GetComponent<NatureCalls.UI.ToiletDetails>()?.Close(); if (!IsToileting) Unlock(); else CancelAim(); }

            bool wasCaptured = Captured;
            if (CaptureMouse && Application.isFocused && intent.Pointer && intent.Left.Pressed &&
                !IsPointerOverUi())
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            bool accept = !CaptureMouse || (Application.isFocused && Captured);
            if (SpacePractice != null || MapRules.Current.Space)
            {
                bodyController.TickFlight(intent, accept, wasCaptured);
                return;
            }
            var keys = Vector2.zero;
            if (accept)
            {
                var delta = intent.Look;
                // Cursor locking can emit a synthetic delta. Start observing on the next captured frame.
                if (CaptureMouse && !wasCaptured) delta = Vector2.zero;
                if (Map.MapRules.Current.Gait)
                {
                    if (!bodyController.Tick(intent, delta)) return;
                    if (MapRules.Current.Prison && !IsToileting)
                    {
                        interactionController.Tick(intent);
                        if (Prison.Current.Driving(movement)) return;
                    }
                    if (MapRules.Current.Versus && !IsToileting)
                    {
                        RefreshFocus();
                        interactionController.Tick(intent);
                        if (Phase == Stage.Cleaning && intent.HoldUse)
                        {
                            ContinueCleaning(true, Time.deltaTime);
                            return;
                        }
                    }
                    if (intent.Pointer && (wasCaptured || !CaptureMouse) && !movement.IsTraversing)
                        handsController.Tick(intent, delta);
                    return;
                }
                // compat: Classic bindings for older configurations. All shipped maps use Gait.
                keys = intent.Move;
                RefreshFocus();
                if (!IsToileting) movement.Look(delta);
                else
                {
                    // Toileting: the mouse always moves the first-person view (squatting or seated bodies ignore
                    // Movement.Look). Looking down far enough is the squat aim; the urine stream goes where you look.
                    movement.transform.Rotate(Vector3.up, delta.x * movement.Sensitivity, Space.World);
                    movement.SetPitch(movement.Pitch - delta.y * movement.Sensitivity);
                }
                if (intent.Jump && !IsToileting) movement.Jump();
                if (intent.Toilet) TryToilet();
                if (intent.Urinate) TryUrinate();
                interactionController.Tick(intent);
            }
            else
            {
                CancelInput();
                if (Map.MapRules.Current.Gait) movement.SetCrouching(false);
            }
            if (IsToileting)
            {
                // WASD shifts the body a little (posture): the squat landing follows the buttocks, and the
                // stream is aimed from the new spot along the view.
                if (accept) Shuffle(keys, Time.deltaTime);
                TickAim(Time.deltaTime, Vector2.zero);
            }
            if (Phase == Stage.Cleaning) ContinueCleaning(accept && intent.HoldUse, Time.deltaTime);
            // While toileting the body is placed by Shuffle (it may straddle the toilet); a zero Move would still let
            // the CharacterController push it back out of the toilet's collider, which felt like WASD being stuck.
            if (!IsToileting) movement.Move(AcceptsWalking ? keys : Vector2.zero, Time.deltaTime);
        }

        private void CancelInput()
        {
            spaceThrowItem = null;
            spaceThrowHeld = 0f;
            TickHeldInteraction(null, false, 0f);
            waterController.Cancel();
            CancelWipe();
            RestoreToiletCollision();
            if (Map.MapRules.Current.Full && urinal == null && IsToileting) CancelFullToileting();
            if (Map.MapRules.Current.Gait) CancelCleaning();
            if (HoldingUrine || HoldingBowel) SetHolding(0);
            HoldingUrine = HoldingBowel = false;
            controls.Cancel();
            if (gait != null && !gait.Falling) gait.State.Suspend();
            if (Online && Map.MapRules.Current.Gait) facilities.GetComponent<GaitSync>().ReportGait(0, false, true);
            if (Map.MapRules.Current.Gait && movement.Controlled) controls.RelaxHands(movement);
        }

        private void SetHolding(byte holding)
        {
            if (needs != null) needs.Holding = holding;
            if (needsSync != null) needsSync.SetHolding(holding);
        }

        public bool TryGetHand(bool left, out Vector3 point, out bool ready, out bool gripping)
        {
            var hand = left ? controls.Left : controls.Right;
            point = hand.Point;
            ready = hand.Target != null || hand.CleanTarget != null || hand.PourPoint.HasValue || hand.Rail != null;
            gripping = hand.Grip != null || (hand == carryingHand && trialItem != null && trialItem.PickedUpBy == movement);
            return Map.MapRules.Current.Gait && enabled && movement.Controlled && (Captured || !CaptureMouse) && hand.Visible;
        }

        internal bool TryGetHandPose(bool left, out Vector3 point)
        {
            var hand = left ? controls.Left : controls.Right;
            point = hand.Point;
            return Map.MapRules.Current.Gait && movement.Controlled && hand.Initialized;
        }

        public bool Reversing => controls.Reversing;

        internal bool TryGetFoot(out int foot, out Vector3 reach, out float lift, out bool planted)
        {
            foot = controls.Foot;
            reach = controls.StepDirection * controls.FootReach;
            lift = controls.FootLift;
            planted = controls.FootPlanted;
            return Map.MapRules.Current.Gait && movement.Controlled && foot != 0;
        }

        public bool TryGetHeldItem(Item item, out Vector3 point, out bool left)
        {
            point = default;
            left = false;
            if (carryingHand == null || trialItem != item) return false;
            left = carryingHand == controls.Left;
            point = carryingHand.Point;
            return Map.MapRules.Current.Gait && movement.Controlled && carryingHand.Initialized;
        }

        public string HandPrompt(bool left)
        {
            var hand = left ? controls.Left : controls.Right;
            if(hand==carryingHand && HeldItem is PaperRoll heldPaper && (Unwiped || autoWipeLatched) && (hand.Target == null || hand.Target is PaperRoll))
            {
                if(!Unwiped)return "已擦净 · 松开后恢复放下/投掷";
                if(IsToileting)return "等待排便结束后按住擦拭";
                if(GetComponent<PlayerAppearance>().PantsAmount<.95f)return "完全脱裤后按住擦拭";
                return $"按住{(left?"左":"右")}键自动擦拭 · {WipeProgress:P0} · 尚需 {needs.PaperRequired} 次 · 厕纸 {heldPaper.RemainingUses} 份";
            }
            if (hand.WaterTarget is ToiletFlushButton charging)
            {
                float held=Time.time-hand.WaterSince;int tier=FlushState.Tier(held);
                return (tier==0?"轻冲":tier==1?"正常冲":"强冲")+$" · {held:0.00} 秒";
            }
            if (hand.Grip != null) return "松开扶手";
            if (hand.CleanTarget is { Kind: MessKind.Backflow, Rinsed: false }) return "先用水桶冲洗，再用拖把清理";
            if (hand.CleanTarget != null) return Phase == Stage.Cleaning ? $"清洁 {CleaningProgress:P0}" : "按住清洁";
            if (hand.PourPoint.HasValue && trialItem is Bucket bucket) return bucket.WaterLitres >= 1 ? $"短点倒水 · {bucket.WaterLitres:0.0}/3 L" : $"水量不足 · {bucket.WaterLitres:0.0}/3 L · 短点放置";
            if (hand.Rail != null) return "短点扶住";
            if (hand.Target == null) return hand == carryingHand && trialItem != null && trialItem.PickedUpBy == movement
                ? trialItem is PlaceableItem { FloorOnly: true } or StepStool ? "短点放置" : "短点放下 · 挥手松开投掷" : posture.IsResting ? GetComponent<FurniturePose>()?.ExitPrompt ?? "短点起身" : "";
            string prompt = hand.Target.Prompt(Context()).Trim();
            if (prompt.StartsWith("E ")) prompt = prompt.Substring(1).TrimStart();
            if (hand.Target is FurnitureSeat seat && seat.Occupant==movement)return prompt;
            if (hand.Target is ToiletFlushButton || hand.Target is Sink && HeldItem is Bucket || hand.Target is Toilet && HeldItem is Bucket or Plunger) return prompt;
            if (hand.Target is RepairPoint repair && (repair.State == RepairState.Repairing || !repair.Config.Accepts(HeldItem))) return prompt;
            if (hand.Target is IHoldInteractable) return "按住 " + prompt;
            return "短点 " + prompt;
        }

        public IInteractable HandTarget(bool left) => (left ? controls.Left : controls.Right).Target;

        private NatureCalls.UI.ToiletLobby toiletLobby;
        private bool toiletLobbySearched;
        /// <summary>E in the connection-toilet water view: flush the button under the mouse pointer.</summary>
        public bool TryFlushLobbyFromPointer()
        {
            if (!toiletLobbySearched) { toiletLobby = FindFirstObjectByType<NatureCalls.UI.ToiletLobby>(); toiletLobbySearched = true; }
            return toiletLobby != null && toiletLobby.Focused && toiletLobby.World.OfflinePlayer == movement && toiletLobby.TryFlushFromPointer();
        }

        private static bool IsPointerOverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>Re-resolves the crosshair (or proximity) focus now; Update does this every frame.</summary>
        internal SpaceRescuePanel Rescue { get; private set; }
        internal SpacePracticeNeeds RescueTarget { get; private set; }
        internal string RescueHint => HeldItem is SpaceAED ? "E  使用 AED 救援" : "队友需要救援  ·  请去 B 舱拿 AED";

        public void RefreshFocus()
        {
            RescueTarget = null;
            if (movement == null || movement.IsTraversing) { Focus = null; FocusPrompt = ""; return; }
            var context = Context();
            var rest=movement.GetComponent<FurniturePose>();
            if(rest!=null && rest.Seat!=null){Focus=rest.Seat;FocusPrompt=rest.Seat.Prompt(context);return;}
            // First person: the crosshair (view ray). Seated, squatting, crawling or aiming: nearest by proximity.
            Ray? view = (posture.State == PostureState.Standing || IsToileting) && !movement.IsCrawling
                ? movement.ViewRay : null;
            if (MapRules.Current.Space && Online && view.HasValue)
            {
                RescueTarget = SpacePracticeNeeds.RescueTarget(movement);
                if (RescueTarget)
                {
                    Focus = null;
                    FocusPrompt = "";
                    return;
                }
            }
            Focus = InteractionRegistry.Resolve(context, view);
            if (Focus == null && posture.IsSquatting && movement.Seat != null)
                Focus = InteractionRegistry.All.Where(item => item is not ToiletFlushButton && item.CanInteract(context))
                    .OrderBy(item => Vector3.Distance(item.AimPoint, movement.transform.position)).FirstOrDefault();
            if (Focus == null && view.HasValue)
                Focus = FindObjectsByType<Toolbox>(FindObjectsSortMode.None)
                    .Where(toolbox => toolbox.CanInteract(context) && toolbox.IsTargetedBy(movement))
                    .OrderBy(toolbox => Vector3.Distance(toolbox.AimPoint, view.Value.origin))
                    .FirstOrDefault();
            if (MapRules.Current.Space && Focus is not SpaceHandrail && Focus is not CabinDoorTransit &&
                Focus is not SpaceAED && Focus is not SpaceRepairItem && Focus is not SpaceWallRepair && Focus is not SpaceOxygenStation &&
                !(Focus is HingedContainer cabinet && Facilities.Current &&
                    (cabinet == Facilities.Current.Vacuum?.PickupContainer || cabinet == Facilities.Current.AED?.PickupContainer)) &&
                !(Focus is Door door && (SpacePracticeNeeds.IsCapsuleDoor(door) || Facilities.Current && door == Facilities.Current.ShelterDoor)))
                Focus = null;
            FocusPrompt = Focus == null || (MapRules.Current.Palace && Focus is Item) ? "" : Focus.Prompt(context);
        }

        public bool TryToilet() => toiletingController.TryToilet();
        public bool TryUrinate() => toiletingController.TryUrinate();

        public bool BeginCleaning(Mess mess)
        {
            if (IsToileting || mess == null || !mess.CanClean(movement)) return false;
            cleaning = mess; cleanElapsed = 0; Phase = Stage.Cleaning;
            if (Online) facilities.GetComponent<CleaningSync>().RequestClean(mess.Index, true);
            nextCleanReport = Time.time + .1f;
            return true;
        }
        public void ContinueCleaning(bool held, float seconds)
        {
            if (Phase != Stage.Cleaning) return;
            if (!held || cleaning == null || !cleaning.gameObject.activeSelf || !cleaning.CanClean(movement)) { CancelCleaning(); return; }
            cleanElapsed = Mathf.Min(cleaning.CleaningSeconds, cleanElapsed + Mathf.Max(0, seconds) * (needs != null ? needs.CleaningSpeedMultiplier : 1f));
            if (Online)
            {
                if (Time.time >= nextCleanReport) { facilities.GetComponent<CleaningSync>().RequestClean(cleaning.Index, true); nextCleanReport = Time.time + .1f; }
                return; // Server removes the object; clients never award cleaning themselves.
            }
            if (cleanElapsed + .001f < cleaning.CleaningSeconds) return;
            var map = FindFirstObjectByType<Playground>();
            if (map != null) foreach (var index in map.PuddleTrail(cleaning.Index)) map.RemoveMess(index); // a urine trail goes in one wipe
            needs?.AddDisgust(NeedsRules.CleaningDisgust);
            CancelCleaning();
        }
        public void CancelCleaning()
        {
            if (Phase != Stage.Cleaning) return;
            if (Online) facilities.GetComponent<CleaningSync>().RequestClean(-1, false);
            cleaning = null; cleanElapsed = 0; Phase = Stage.None;
        }

        private InteractionContext Context() => new InteractionContext(movement, Online ? facilities.OwnerClientId : 0, Online, facilities, Phase != Stage.None || posture.IsResting);

        /// <summary>E performs the facility selected by the crosshair (first person) or by proximity (seated, squatting, crawling, aiming).</summary>
        public bool TryInteract()
        {
            if (SpacePractice != null && SpacePractice.Incapacitated) return false;
            if(NatureCalls.Map.Match.Frozen)return false;
            if (movement.IsTraversing) return false;
            var resting=movement.GetComponent<FurniturePose>();
            if(resting!=null && resting.Seat!=null)return resting.Seat.Perform(Context());
            RefreshFocus();
            if (RescueTarget)
            {
                if (HeldItem is not SpaceAED)
                {
                    GetComponent<SpacePracticeNeeds>().Notify(RescueHint);
                    return false;
                }
                if (!RescueTarget.InRescueRange(movement)) return false;
                Rescue = new SpaceRescuePanel(movement, RescueTarget);
                Unlock();
                return true;
            }
            if (Focus == null) return false;
            if (needs != null && needs.Vomiting && Focus is not StallDoor && Focus is not Door && Focus is not Toilet) return false;
            if (!Focus.Perform(Context())) return false;
            PlayFacilityReach();
            return true;
        }

        private void PlayFacilityReach()
        {
            GetComponent<PlayerAppearance>()?.PlayReach();
            var avatar = GetComponent<Network.Avatar>();
            if (avatar != null && avatar.IsSpawned && avatar.IsOwner) avatar.PlayReachRpc();
        }

        public bool TryAction()
        {
            if(NatureCalls.Map.Match.Frozen)return false;
            if (needs != null && needs.Vomiting) return false;
            var stool = DressingRoomStool.CarriedBy(movement);
            if (stool != null) return stool.Place(movement);
            if (HeldItem is Bucket { HasWater: true } filled) return Online ? facilities.GetComponent<WaterSync>().RequestPourBucket(filled) : filled.Pour(movement);
            if (HeldItem is Item item && item is IPlaceableItem placeable)
                return Online ? facilities.GetComponent<ItemSync>().RequestPlaceItem(item) : placeable.Place(movement);
            if (Unwiped)
            {
                var paper = HeldItem as PaperRoll;
                return (!Map.MapRules.Current.Full || paper == null) && TryWipe(paper);
            }
            if (HeldItem is Mop && Phase != Stage.Cleaning)
            {
                var ray = movement.ViewRay;
                var nearest = FindObjectsByType<Mess>(FindObjectsSortMode.None).Where(m => m.CanClean(movement))
                    .OrderBy(m => Vector3.Cross(ray.direction, m.transform.position - ray.origin).sqrMagnitude).FirstOrDefault();
                if (nearest != null) return BeginCleaning(nearest);
            }
            return false;
        }

        private bool TryWipe(PaperRoll paper)
        {
            if (!Unwiped) return false;
            if (Online) return facilities.GetComponent<ToiletingSync>().RequestWipe(requirePaper: paper != null);
            if (paper == null) { needs.WipeByHand(); return true; }
            int amount = Mathf.Min(needs.PaperRequired, Map.MapRules.Current.Full ? Mathf.Min(1, paper.RemainingUses) : paper.RemainingUses);
            if (amount <= 0 || !paper.Use(amount)) return false;
            if (Map.MapRules.Current.Full) needs.ConsumePaper(); else needs.ConsumePaper(amount);
            return true;
        }

        private void ContinueToolAction(bool held)
        {
            if (!held || Focus == null) { heldToolSeconds = 0; return; }
            float duration = HeldItem is Wrench ? 3f : 4f; // 暂定
            heldToolSeconds += Time.deltaTime * ToolSpeed.Multiplier(movement);
            if (heldToolSeconds < duration) return;
            bool done;
            if (Online && Focus is Breakable || Online && Focus is Toilet) done = facilities.RequestInteract(Focus);
            else done = Focus is Breakable broken ? RepairTools.Repair(movement, broken) : Focus is Toilet toilet ? RepairTools.Clear(movement, toilet) : false;
            if (done) heldToolSeconds = 0;
        }

        private bool TryThrowCarriedItem()
        {
            if (needs != null && needs.Vomiting) return false;
            var carried = Item.FindCarriedBy(movement);
            if (Online && MapRules.Current.Space && carried is SpaceAED)
            {
                GetComponent<ItemSync>().ReleaseSpaceTool(carried, 0);
                return true;
            }
            if ((carried is SpaceRepairItem || carried is SpaceAED) && SpacePractice != null && !Online)
            {
                var heldVisual = carried.GetComponent<HeldItemVisual>();
                var position = movement.ViewOrigin + movement.ViewRotation * new Vector3(.3f, -.3f, .65f);
                var rotation = carried.transform.rotation;
                if (heldVisual != null && heldVisual.TryGetSpaceDropPose(out var visualPosition, out var visualRotation)) { position = visualPosition; rotation = visualRotation; }
                if (carried is SpaceRepairItem spaceTool && !spaceTool.CanRestAt(position, rotation)) { SpacePractice.Notify("这里放不下工具，请调整位置"); return false; }
                carried.transform.rotation = rotation;
                var released = carried.Drop(movement, position);
                // Kinematic rest prevents overlap with the player or a wall from ejecting an item
                // when it is released in zero gravity. Later throws can explicitly re-enable physics.
                if (released)
                {
                    carried.ApplySharedRest(carried.transform.position, carried.transform.rotation);
                    SpacePlacements++;
                }
                return released;
            }
            if (carried is IPlaceableItem placeable) return Online ? facilities.GetComponent<ItemSync>().RequestPlaceItem(carried) : placeable.Place(movement);
            return carried != null && (facilities != null && facilities.IsSpawned
                ? facilities.GetComponent<ItemSync>().RequestThrow(carried, movement.transform.forward) : carried.Throw(movement, movement.transform.forward));
        }
    }
}
