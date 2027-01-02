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
    public enum CrosshairTargetType { None, Pickable, PlaceableSurface, Both }
    public enum HandSlotState { Empty, Holding }

    [RequireComponent(typeof(Movement), typeof(Posture))]
    public sealed partial class PlayerInput : MonoBehaviour
    {
        private ActiveHandController activeHandController;
        private InteractionController interactionController;
        private BodyController bodyController;
        private WaterController waterController;
        private ToiletingController toiletingController;
        private InputReader reader;
        internal SpacePracticeNeeds SpacePractice { get; set; }
        private float spaceThrowHeld;
        private Item spaceThrowItem;
        private readonly GaitControls controls = new();
        private Gait gait;
        private readonly float[] pickupPendingUntil = new float[2];
        [Header("Active hand interaction")]
        [Min(.05f)] public float ThrowAimHoldSeconds = .35f;
        [Min(1f)] public float HandReach = 2.5f;
        public bool HoldingBowel { get; private set; }
        private Movement movement;
        private Posture posture;
        private DoorSync facilities;
        private PlayerNeeds needs;
        public enum Stage { None, Squatting, Aiming, Cleaning }
        public Stage Phase { get; private set; }
        /// <summary>Squat ↔ aim follows the head: bowed past <see cref="ToiletGaze.AimPitch"/> aims, looking back up leaves it.</summary>
        public void RefreshAimPhase()
        {
            if (Map.MapRules.Current.Full) return;
            if (Phase == Stage.Squatting && movement.Pitch >= ToiletGaze.AimPitch) { Phase = Stage.Aiming; if (needs != null) needs.Aiming = true; }
            else if (Phase == Stage.Aiming && movement.Pitch < ToiletGaze.AimPitch - 15f) { Phase = Stage.Squatting; if (needs != null) needs.Aiming = false; }
        }
        /// <summary>WASD moves the player except while aiming (squat look-down); squatting still shuffles.</summary>
        public bool AcceptsWalking => Phase != Stage.Aiming;
        /// <summary>Whether a stool leaving the buttocks right now drops into the bowl.</summary>
        public bool ButtOverBowl => toilet != null;
        /// <summary>The toilet being used (seat, or the bowl aimed at while peeing), or null.</summary>
        public Toilet CurrentToilet => toilet;
        public bool IsToileting => Phase == Stage.Squatting || Phase == Stage.Aiming;
        public bool Unwiped => needs != null && needs.Unwiped;
        public Item HeldItem => UsesMapControls
            ? Item.FindInSlot(movement, ActiveHand) : Item.FindCarriedBy(movement);
        public HandSide ActiveHand => movement.ActiveHand;
        public HandSlotState HandState(bool left) => ItemInHand(left) != null ? HandSlotState.Holding : HandSlotState.Empty;
        public Item ItemInHand(bool left) => Item.FindInSlot(movement, left ? HandSide.Left : HandSide.Right);
        public bool AimingThrow => activeHandController != null && activeHandController.AimingThrow;
        public HandSide ThrowHand => activeHandController != null ? activeHandController.ThrowHand : HandSide.Right;
        public CrosshairTargetType CrosshairTarget => activeHandController != null ? activeHandController.TargetType : CrosshairTargetType.None;
        public bool CrosshairHighlight => activeHandController != null && activeHandController.Highlight;
        internal Item SelectedItem => activeHandController?.SelectedItem ?? Focus as Item;
        /// <summary>What the crosshair is on, whether or not E or F can act on it now.</summary>
        internal IInteractable AimTarget => SelectedItem is { } item ? item : Focus ?? EmptyHandTarget;
        /// <summary>A task fixture under the crosshair that would respond if the active hand were empty.</summary>
        internal Tasks.PalaceTaskObject EmptyHandTarget { get; private set; }

        private bool OwnsTask(Item furniture) => EmptyHandTarget != null && furniture != null && EmptyHandTarget.Source == furniture.transform;

        private Tasks.PalaceTaskObject FindEmptyHandTarget(InteractionContext context, Ray ray)
        {
            if (!MapRules.Current.Palace || Item.FindInSlot(movement, ActiveHand) == null) return null;
            var waiting = InteractionRegistry.All.OfType<Tasks.PalaceTaskObject>().Where(f => f.WantsEmptyHand(context)).ToList();
            if (waiting.Count == 0) return null;
            var hits = Physics.RaycastAll(ray, waiting.Max(f => f.Distance), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            // The task area can lie just inside the furniture it belongs to, but never behind a wall.
            float limit = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.distance > limit) break;
                if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<Item>() is { IsPickedUp: true }) continue;
                var found = waiting.FirstOrDefault(f => f.Owns(hit.collider.transform));
                if (found) return found;
                if (!hit.collider.isTrigger) limit = Mathf.Min(limit, hit.distance + .35f);
            }
            return null;
        }
        internal bool AimUsable => AimTarget switch
        {
            null => false,
            Item => (CrosshairHighlight || SpacePractice != null || MapRules.Current.Space) &&
                (ItemInHand(true) == null || ItemInHand(false) == null),
            SpaceWallRepair wall => wall.PlateAligned ? wall.Hammer && HeldItem == wall.Hammer : wall.CarryingPlate(movement),
            Tasks.PalaceTaskObject fixture => fixture.ReadyFor(HeldItem),
            _ => true
        };
        /// <summary>How far the E press has come towards a throw, 0 to 1.</summary>
        internal float ThrowHold => SpacePractice != null || MapRules.Current.Space
            ? spaceThrowItem != null ? Mathf.Clamp01(spaceThrowHeld / .25f) : 0 : activeHandController?.ThrowHold ?? 0;
        /// <summary>Unscaled time of the last refused hand action. The hand bar shakes on it.</summary>
        internal float RejectedAt { get; private set; } = float.NegativeInfinity;
        internal UI.LobbyController MapChooser { get; set; }
        public string HandHint => activeHandController != null ? activeHandController.Hint : "";
        public int HeldItemId(bool left) => activeHandController != null ? activeHandController.HeldItemId(ItemInHand(left)) : 0;
        internal bool HandGestureHeld => activeHandController != null && activeHandController.GestureHeld;
        public int PaperRemainingUses => HeldItem is PaperRoll roll ? roll.RemainingUses : 0;
        public IInteractable Focus { get; private set; }
        /// <summary>The long-press target currently being held, or null; the lobby draws its progress bar from this.</summary>
        public IHoldInteractable HoldTarget => heldInteract;
        public float HoldProgress => heldInteract == null ? 0 : Mathf.Clamp01(heldInteractSeconds / Mathf.Max(.0001f, heldInteract.HoldSeconds));
        public bool HoldCompleted => heldInteract != null && heldInteractDone;
        public string FocusPrompt { get; private set; } = "";
        public string FPrompt => MapRules.Current.Palace || MapRules.Current.Full && Unwiped && HeldItem is PaperRoll ? "" : DressingRoomStool.CarriedBy(movement) != null || HeldItem is StepStool ? "F  放下凳子" :
            Unwiped ? (HeldItem is PaperRoll ? "F  擦拭" : "F  用手擦拭") :
            Mop.IsMop(HeldItem) ? "F  清理" : "";
        public Vector3 TargetCenter => toilet != null ? toilet.TargetCenter : CurrentLanding;
        public float TargetRadius => NeedsRules.TargetRadius;
        public (Vector3 x, Vector3 y) TargetAxes => (Vector3.right, Vector3.forward);
        public Vector3 CurrentLanding { get; private set; }
        public float Elapsed => Phase == Stage.Cleaning ? cleanElapsed : Releasing ? ReleaseDuration - releaseRemaining : accuracy?.Elapsed ?? 0;
        public float Duration => Phase == Stage.Cleaning ? cleaning?.CleaningSeconds ?? NeedsRules.CleaningSeconds : Releasing ? ReleaseDuration : accuracy?.Duration ?? 0;
        public float CurrentAccuracy => accuracy?.Value ?? 0;
        public float CleaningProgress => Phase == Stage.Cleaning ? Mathf.Clamp01(cleanElapsed / (cleaning?.CleaningSeconds ?? NeedsRules.CleaningSeconds)) : 0;
        private Toilet toilet;
        private Accuracy accuracy;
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
        private float heldToolSeconds;
        private Mess cleaning;
        private float sweepUntil;
        private bool Online => facilities != null && facilities.IsSpawned;
        public bool CaptureMouse = true;
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;
        private void Awake()
        {
            movement = GetComponent<Movement>();
            gait = Gait.Ensure(gameObject);
            posture = GetComponent<Posture>();
            facilities = GetComponent<DoorSync>();
            needs = GetComponent<PlayerNeeds>();
            ToiletingView.Attach(gameObject); // look-down, falling stool, comfort sparkles

            activeHandController = new ActiveHandController(this);
            interactionController = new InteractionController(this);
            bodyController = new BodyController(this);
            waterController = new WaterController(this);
            toiletingController = new ToiletingController(this);
            reader = new InputReader();
        }
        private void OnEnable() => reader?.Enable();
        public bool ShowingControls { get; private set; }
        private bool sprayed;

        private void OnDisable()
        {
            ShowingControls = false;
            if (SpacePowerConsole.Current && SpacePowerConsole.Current.IsOpenFor(movement)) SpacePowerConsole.Current.Close();
            Rescue?.Close();
            Rescue = null;
            reader?.Disable();
            CancelInput();
            CancelCleaning();
            Unlock();
        }
        private void OnDestroy()
        {
            reader?.Dispose();
            activeHandController?.Dispose();
        }
        internal void AbortSquat()
        {
            if (!IsToileting || Releasing) return;
            ResetSquat();
        }
        public static void Unlock() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        private void OnApplicationFocus(bool focused) { if (!focused) { CancelInput(); Unlock(); } }
        private bool readingLastFrame;
        private void Update()
        {
            if (Archive.ArchiveController.Reading)
            {
                reader.Read();
                if (!readingLastFrame) CancelInput();
                readingLastFrame = true;
                return;
            }
            readingLastFrame = false;
            var intent = reader.Read();
            var console = SpacePowerConsole.Current;
            if (console && console.IsOpenFor(movement) && intent.Release)
            {
                console.Close();
                return;
            }
            if (Archive.TutorialJourney.Playing && intent.Release && Rescue==null) return;
            bool leavingMap = MapChooser != null && intent.Move.sqrMagnitude >= .01f;
            if (MapChooser != null)
            {
                // Only the pointer belongs to the map. Walking away immediately restores normal input.
                if (intent.Move.sqrMagnitude < .01f && !intent.Interact && !intent.Release) return;
                MapChooser.BackFromMap();
                if (!leavingMap) return;
                intent.Interact = intent.Release = false;
            }
            if (Rescue != null)
            {
                if (Rescue.Tick(intent.Release))
                {
                    if (Archive.TutorialJourney.Playing) Archive.TutorialDirector.ClosedPanel();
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
            if (NatureCalls.Map.Match.Frozen) { ShowingControls = false; CancelInput(); return; }
            // The guide and the Esc menu do not hold the spray back.
            var spray = GetComponent<Spray>();
            bool spraying = spray != null && spray.OutOfHands && movement.Controlled;
            if (spraying && ShowingControls && GetComponent<Network.Avatar>()?.IsStunned != true) spray.Drive(Vector2.zero, 0, Time.deltaTime);
            if (ShowingControls)
            {
                if (intent.Release || !movement.Controlled)
                {
                    ShowingControls = false;
                    if (CaptureMouse && Application.isFocused && movement.Controlled)
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                }
                return;
            }
            if (GetComponent<Network.Avatar>()?.IsStunned == true)
            {
                CancelInput();
                movement.Move(Vector2.zero, Time.deltaTime);
                return;
            }
            if (spraying)
            {
                if (!sprayed) AbortSquat();
                sprayed = true;
                CancelInput();
                // Somebody lying on the floor gets up as usual; online CancelInput has already reported it.
                if (gait.Falling && !Online) gait.Tick(0, false, true, Time.deltaTime);
                if (intent.Release) { ShowingControls = true; Unlock(); return; }
                bool steers = !CaptureMouse || Application.isFocused && Captured;
                spray.Drive(steers ? intent.Look : Vector2.zero, steers ? intent.Move.x : 0, Time.deltaTime);
                return;
            }
            sprayed = false;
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
            // Esc cancels throw aim first; otherwise it closes the toilet sheet, cancels toileting aim or frees the mouse.
            if (intent.Release)
            {
                if (spaceThrowItem != null) { CancelSpaceThrow(); return; }
                else if (AimingThrow) activeHandController.CancelThrowAim();
                else if (GetComponent<UI.ToiletDetails>() is { Selected: not null } sheet) sheet.Close();
                else if (IsToileting) CancelAim();
                else if (gameObject.scene.path != Match.DressingRoomScenePath &&
                         UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != Match.DressingRoomScenePath)
                {
                    CancelInput();
                    ShowingControls = true;
                    Unlock();
                    return;
                }
                else Unlock();
            }

            // Keyboard movement can resume before Unity acknowledges the cursor lock.
            bool lobbyWalk = intent.Move.sqrMagnitude >= .01f && movement.Controlled &&
                (leavingMap || gameObject.scene.path == Match.DressingRoomScenePath ||
                 UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == Match.DressingRoomScenePath);
            bool wasCaptured = Captured;
            if (lobbyWalk && CaptureMouse && !wasCaptured && Application.isFocused)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (CaptureMouse && Application.isFocused && intent.Pointer && intent.Left.Pressed &&
                !IsPointerOverUi())
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            bool accept = !CaptureMouse || (Application.isFocused && (Captured || lobbyWalk));
            if (SpacePractice != null || MapRules.Current.Space)
            {
                bodyController.TickFlight(intent, accept, wasCaptured);
                return;
            }
            if (!Unwiped) wipesNeeded = 0;
            var keys = Vector2.zero;
            if (accept)
            {
                var delta = intent.Look;
                // Cursor locking can emit a synthetic delta. Start observing on the next captured frame.
                if (CaptureMouse && !wasCaptured) delta = Vector2.zero;
                if (Map.MapRules.Current.Gait)
                {
                    bool mopping = intent.HoldUse && Mop.IsMop(HeldItem) && !IsToileting && !AimingThrow;
                    if (mopping && delta.sqrMagnitude >= 1f) sweepUntil = Time.time + .18f;
                    if (!mopping) sweepUntil = 0;
                    if (!bodyController.Tick(intent, AimingThrow || mopping ? Vector2.zero : delta)) return;
                    activeHandController.Tick(intent, delta);
                    var facilityIntent = FacilityIntent(intent);
                    if (MapRules.Current.Full && !IsToileting)
                    {
                        // F alone does the whole job: it takes the paper, then keeps wiping while held.
                        if (Unwiped && intent.Use && HeldItem is not PaperRoll && (HeldItem == null || GetComponent<FurniturePose>()?.Toilet != null) &&
                            WipePaper() != null && TryTakePaper(GetComponent<FurniturePose>()?.Toilet))
                            facilityIntent.Use = facilityIntent.HoldUse = false;
                        else if (HeldItem is PaperRoll paper && HandlePaper(
                            paper.HeldSide == HandSide.Left ? controls.Left : controls.Right, intent.HoldUse, paper))
                            facilityIntent.Use = facilityIntent.HoldUse = false;
                        else if (autoWipeLatched) CancelWipe();
                        if (intent.Interact && GetComponent<FurniturePose>() is { Settled: true, Toilet: { } seat })
                        {
                            if (!Unwiped || HeldItem is PaperRoll || !TryTakePaper(seat))
                            {
                                if (Online) facilities.GetComponent<ToiletingSync>().RequestSit(seat, true);
                                else seat.Stand(movement);
                            }
                            facilityIntent.Interact = false;
                        }
                    }
                    if (!IsToileting)
                    {
                        RefreshFocus();
                        interactionController.Tick(facilityIntent);
                        if (Phase == Stage.Cleaning)
                        {
                            ContinueCleaning(facilityIntent.HoldUse, Time.deltaTime);
                            return;
                        }
                    }
                    return;
                }
                // compat: Classic bindings for older configurations. All shipped maps use Gait.
                keys = intent.Move;
                RefreshFocus();
                if (!IsToileting) { if (!AimingThrow) movement.Look(delta); }
                else
                {
                    // Toileting: the mouse always moves the first-person view (squatting or seated bodies ignore
                    // Movement.Look). Looking down far enough is the squat aim.
                    movement.transform.Rotate(Vector3.up, delta.x * movement.Sensitivity, Space.World);
                    movement.SetPitch(movement.Pitch - delta.y * movement.Sensitivity);
                }
                if (intent.Jump && !IsToileting) movement.Jump();
                if (intent.Toilet) TryToilet();
                activeHandController.Tick(intent, delta);
                interactionController.Tick(FacilityIntent(intent));
            }
            else
            {
                CancelInput();
                if (Map.MapRules.Current.Gait) movement.SetCrouching(false);
            }
            if (IsToileting)
            {
                // The landing follows the body during the release.
                if (accept) Shuffle(keys, Time.deltaTime);
                TickLanding(Time.deltaTime);
            }
            if (Phase == Stage.Cleaning) ContinueCleaning(accept && intent.HoldUse, Time.deltaTime);
            // While toileting the body is placed by Shuffle (it may straddle the toilet); a zero Move would still let
            // the CharacterController push it back out of the toilet's collider, which felt like WASD being stuck.
            if (!IsToileting) movement.Move(AcceptsWalking ? keys : Vector2.zero, Time.deltaTime);
        }

        private void CancelInput()
        {
            activeHandController?.Cancel();
            spaceThrowItem = null;
            spaceThrowHeld = 0f;
            TickHeldInteraction(null, false, 0f);
            waterController.Cancel();
            CancelWipe();
            if (Map.MapRules.Current.Full && IsToileting) CancelFullToileting();
            if (Map.MapRules.Current.Gait) CancelCleaning();
            HoldingBowel = false;
            controls.Cancel();
            if (gait != null && !gait.Falling) gait.State.Suspend();
            if (Online && Map.MapRules.Current.Gait) facilities.GetComponent<GaitSync>().ReportGait(0, false, true);
            if (Map.MapRules.Current.Gait && movement.Controlled) controls.RelaxHands(movement);
        }

        private Intent FacilityIntent(Intent intent)
        {
            if (activeHandController != null)
            {
                if (activeHandController.OwnsInteract) { intent.Interact = false; intent.HoldInteraction = false; }
                if (activeHandController.ReplayFacility) intent.Interact = true;
                if (activeHandController.OwnsThrow) intent.Throw = false;
                if (activeHandController.OwnsUse) intent.Use = intent.HoldUse = false;
            }
            return intent;
        }

        public bool TryGetHand(bool left, out Vector3 point, out bool ready, out bool gripping)
        {
            var hand = left ? controls.Left : controls.Right;
            point = hand.Point;
            ready = hand.Target != null || hand.CleanTarget != null || hand.PourPoint.HasValue || hand.Rail != null;
            gripping = hand.Grip != null || ItemInHand(left) != null;
            return Map.MapRules.Current.Gait && enabled && movement.Controlled && (Captured || !CaptureMouse) && hand.Visible;
        }

        internal bool TryGetHandPose(bool left, out Vector3 point)
        {
            point = default;
            return false; // Mouse hand posing was removed; the animator owns the arms.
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
            left = item != null && item.HeldSide == HandSide.Left;
            if (item == null || item.PickedUpBy != movement) return false;
            return false;
        }

        public string HandPrompt(bool left)
        {
            var hand = left ? controls.Left : controls.Right;
            if(ItemInHand(left) is PaperRoll heldPaper && (Unwiped || autoWipeLatched) && (hand.Target == null || hand.Target is PaperRoll))
            {
                if(!Unwiped)return "已擦净 · 松开后恢复放下/投掷";
                if(IsToileting)return "等待排便结束后按住擦拭";
                return $"按住{(left?"左":"右")}键自动擦拭 · {WipeProgress:P0} · 尚需 {needs.PaperRequired} 次 · 厕纸 {heldPaper.RemainingUses} 份";
            }
            if (hand.WaterTarget is ToiletFlushButton charging)
            {
                float held=Time.time-hand.WaterSince;int tier=FlushState.Tier(held);
                return (tier==0?"轻冲":tier==1?"正常冲":"强冲")+$" · {held:0.00} 秒";
            }
            if (hand.Grip != null) return "松开扶手";
            if (hand.CleanTarget != null) return Phase == Stage.Cleaning ? $"清洁 {CleaningProgress:P0}" : hand.CleanTarget.CleaningPrompt(movement);
            if (hand.PourPoint.HasValue && ItemInHand(left) is Bucket bucket) return bucket.WaterLitres >= 1 ? $"短点倒水 · {bucket.WaterLitres:0.0}/3 L" : $"水量不足 · {bucket.WaterLitres:0.0}/3 L · 短点放置";
            if (hand.Rail != null) return "短点扶住";
            if (hand.Target == null)
            {
                var heldHere = ItemInHand(left);
                if (heldHere != null) return heldHere is PlaceableItem { FloorOnly: true } or StepStool ? "短点放置" : "短点放下 · 挥手松开投掷";
                return posture.IsResting ? GetComponent<FurniturePose>()?.ExitPrompt ?? "短点起身" : "";
            }
            string prompt = hand.Target.Prompt(Context()).Trim();
            if (prompt.StartsWith("E ")) prompt = prompt.Substring(1).TrimStart();
            if (hand.Target is FurnitureSeat seat && seat.Occupant==movement)return prompt;
            if (hand.Target is ToiletFlushButton || hand.Target is Sink && ItemInHand(left) is Bucket || hand.Target is Toilet && ItemInHand(left) is Bucket or Plunger) return prompt;
            if (hand.Target is RepairPoint repair && (repair.State == RepairState.Repairing || !repair.Config.Accepts(ItemInHand(left)))) return prompt;
            if (hand.Target is IHoldInteractable) return "按住 " + prompt;
            return "短点 " + prompt;
        }

        public IInteractable HandTarget(bool left) => (left ? controls.Left : controls.Right).Target;

        public bool SetActiveHand(HandSide hand)
        {
            if (AimingThrow || spaceThrowItem != null) return false;
            movement.ActiveHand = hand;
            var avatar = GetComponent<NatureCalls.Network.Avatar>();
            if (avatar != null) avatar.PublishActiveHand(hand);
            return true;
        }

        public bool ToggleActiveHand() => !AimingThrow && SetActiveHand(movement.ActiveHand == HandSide.Left ? HandSide.Right : HandSide.Left);

        internal bool TryGetActiveHandPoint(out Vector3 point)
        {
            bool left = movement.ActiveHand == HandSide.Left;
            var bone = GetComponent<PlayerAppearance>()?.GetHandBone(left);
            if (bone != null) { point = bone.position; return true; }
            point = movement.ViewOrigin + movement.ViewRotation * new Vector3(left ? -.25f : .25f, -.16f, .55f);
            return true;
        }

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
            EmptyHandTarget = null;
            if (movement == null || movement.IsTraversing) { Focus = null; FocusPrompt = ""; return; }
            var context = Context();
            var rest=movement.GetComponent<FurniturePose>();
            if(rest!=null && rest.Seat!=null){Focus=rest.Seat;FocusPrompt=rest.Seat.Prompt(context);return;}
            // First person: the crosshair (view ray). Seated, squatting, crawling or aiming: nearest by proximity.
            Ray? view = (posture.State == PostureState.Standing || movement.IsCrouching || IsToileting) && !movement.IsCrawling
                ? movement.ViewRay : null;
            if ((MapRules.Current.Space && Online || SpacePractice && Archive.TutorialJourney.Playing) && view.HasValue)
            {
                RescueTarget = SpacePracticeNeeds.RescueTarget(movement);
                if (RescueTarget)
                {
                    Focus = null;
                    FocusPrompt = "";
                    return;
                }
            }
            bool space = SpacePractice != null || MapRules.Current.Space;
            if (space && Item.FindInSlot(movement, ActiveHand))
                context = Context(ActiveHand == HandSide.Right ? HandSide.Left : HandSide.Right);
            Focus = InteractionRegistry.Resolve(context, view);
            // A task prop can cover the same sink's live valve and inlet. Keep a
            // usable task step first, otherwise let the wrench reach the plumbing.
            if (view.HasValue && HeldItem is Wrench wrench && Focus is Tasks.PalaceTaskObject fixture &&
                fixture.ObjectId is "ba05_valve" or "ba05_faucet" or "ki01_sink" && !fixture.ReadyFor(wrench))
            {
                var behind = InteractionRegistry.Resolve(context, view, value => value is Tasks.PalaceTaskObject);
                if (behind is PipeControl port && port.Pipe.Sink && port.Pipe.InletFault ||
                    behind is RepairPoint repair && repair.AffectedSink && repair.Config.Accepts(wrench))
                    Focus = behind;
            }
            if (space && view.HasValue && Focus == null && Item.CountCarriedBy(movement) >= Item.CarryCapacityPerPlayer)
            {
                HandPlacement.Trace(movement, view.Value, HandPlacement.MaxDistance, out var extra, out _);
                if (extra is SpaceRepairItem or SpaceAED) Focus = extra;
            }
            if (Focus == null && posture.IsSquatting && movement.Seat != null)
                Focus = InteractionRegistry.All.Where(item => item is not ToiletFlushButton && item.CanInteract(context))
                    .OrderBy(item => Vector3.Distance(item.AimPoint, movement.transform.position)).FirstOrDefault();
            if (Focus == null && view.HasValue)
                Focus = FindObjectsByType<Toolbox>(FindObjectsSortMode.None)
                    .Where(toolbox => toolbox.CanInteract(context) && toolbox.IsTargetedBy(movement))
                    .OrderBy(toolbox => Vector3.Distance(toolbox.AimPoint, view.Value.origin))
                    .FirstOrDefault();
            if (MapRules.Current.Space && Focus is not SpaceHandrail && Focus is not CabinDoorTransit &&
                Focus is not SpaceAED && Focus is not SpaceRepairItem && Focus is not SpaceWallRepair && Focus is not SpaceOxygenStation && Focus is not SpacePowerConsole && Focus is not SpacePowerSwitch &&
                !(Focus is HingedContainer cabinet && Facilities.Current &&
                    (cabinet == Facilities.Current.Vacuum?.PickupContainer || cabinet == Facilities.Current.AED?.PickupContainer)) &&
                !(Focus is Door door && (SpacePracticeNeeds.IsCapsuleDoor(door) || Facilities.Current && door == Facilities.Current.ShelterDoor)))
                Focus = null;
            if (space && Focus is Item && Item.FindInSlot(movement, context.Hand))
            {
                FocusPrompt = "双手已满 · 请先放下一件工具";
                return;
            }
            if (view.HasValue && (Focus == null || Focus is PlaceableItem))
            {
                EmptyHandTarget = FindEmptyHandTarget(context, view.Value);
                // The step on a table comes before carrying the table away.
                if (Focus is PlaceableItem furniture)
                {
                    if (OwnsTask(furniture)) Focus = null;
                    else EmptyHandTarget = null;
                }
            }
            FocusPrompt = Focus == null || (MapRules.Current.Palace && Focus is Item) ? "" : Focus.Prompt(context);
        }

        private bool TryTakePaper(Toilet seat)
        {
            var other = ActiveHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            if (Item.FindInSlot(movement, other) is PaperRoll) return SetActiveHand(other);
            bool swap = HeldItem != null;
            if (swap && !ToggleActiveHand()) return false;
            var context = Context();
            var roll = WipePaper(seat);
            if (roll && roll.Perform(context)) return true;
            if (swap) ToggleActiveHand();
            return false;
        }

        public bool TryToilet() => toiletingController.TryToilet();

        public bool BeginCleaning(Mess mess)
        {
            if (Phase != Stage.None || mess == null || !mess.CanClean(movement)) return false;
            cleaning = mess; cleanElapsed = 0; Phase = Stage.Cleaning;
            if (Online) facilities.GetComponent<CleaningSync>().RequestClean(mess.Index, true, sweepUntil > Time.time);
            nextCleanReport = Time.time + .1f;
            return true;
        }
        public void ContinueCleaning(bool held, float seconds)
        {
            if (Phase != Stage.Cleaning) return;
            if (!held || cleaning == null || !cleaning.gameObject.activeSelf || !cleaning.CanClean(movement)) { CancelCleaning(); return; }
            bool sweeping = sweepUntil > Time.time;
            cleanElapsed = Mathf.Min(cleaning.CleaningSeconds, cleanElapsed + Mathf.Max(0, seconds) * (sweeping ? Mop.SweepSpeed : 1f) * (needs != null ? needs.CleaningSpeedMultiplier : 1f));
            if (Online)
            {
                if (Time.time >= nextCleanReport) { facilities.GetComponent<CleaningSync>().RequestClean(cleaning.Index, true, sweepUntil > Time.time); nextCleanReport = Time.time + .1f; }
                return; // Server removes the object; clients never award cleaning themselves.
            }
            if (cleanElapsed + .001f < cleaning.CleaningSeconds) return;
            var map = FindFirstObjectByType<Playground>();
            if (!map || !Mop.Finish(map, cleaning, movement, sweeping)) { CancelCleaning(); return; }
            needs?.AddDisgust(NeedsRules.CleaningDisgust);
            CancelCleaning();
        }
        public void CancelCleaning()
        {
            if (Phase != Stage.Cleaning) return;
            if (Online) facilities.GetComponent<CleaningSync>().RequestClean(-1, false);
            cleaning = null; cleanElapsed = sweepUntil = 0; Phase = Stage.None;
        }

        internal InteractionContext AimContext => Context();
        private InteractionContext Context(HandSide? hand = null) =>
            new InteractionContext(movement, Online ? facilities.OwnerClientId : 0, Online, facilities, Phase != Stage.None || posture.IsResting, hand ?? ActiveHand);

        /// <summary>E performs the facility selected by the crosshair (first person) or by proximity (seated, squatting, crawling, aiming).</summary>
        public bool TryInteract()
        {
            if (GetComponent<Network.Avatar>()?.IsStunned == true) return false;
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
            if ((SpacePractice != null || MapRules.Current.Space) && Focus is Item tool && Item.FindInSlot(movement, ActiveHand))
            {
                var other = ActiveHand == HandSide.Left ? HandSide.Right : HandSide.Left;
                if (Item.FindInSlot(movement, other) || !tool.Perform(Context(other))) return false;
                SetActiveHand(other);
            }
            else if (!Focus.Perform(Context())) return false;
            PlayFacilityReach();
            return true;
        }

        /// <summary>What a short press reaches when a task covers a piece of furniture. Long presses stay long presses.</summary>
        internal bool UseBehindTask()
        {
            var behind = InteractionRegistry.Resolve(Context(), movement.ViewRay, value => value is Tasks.PalaceTaskObject or IHoldInteractable);
            if (behind == null) return false;
            Focus = behind;
            if (!behind.Perform(Context())) return false;
            PlayFacilityReach();
            return true;
        }

        private void PlayFacilityReach()
        {
            var animation = Focus is Door || Focus is HingedContainer ? HandAnimation.Open : HandAnimation.Reach;
            GetComponent<PlayerAppearance>()?.PlayGesture(animation, ActiveHand);
            var avatar = GetComponent<Network.Avatar>();
            if (avatar != null && avatar.IsSpawned && avatar.IsOwner) avatar.PlayHandAnimationRpc(animation, ActiveHand);
        }

        public bool TryAction()
        {
            if(NatureCalls.Map.Match.Frozen)return false;
            if (needs != null && needs.Vomiting) return false;
            if (Mop.IsCleaner(HeldItem)) return TryMop();
            if (HeldItem is ChamberPot pot) return pot.Perform(Context());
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
            return false;
        }

        /// <summary>F cleans: a mop or a scraper, or in Prison the brush of the labor duty when the hand is empty.</summary>
        internal bool HoldsCleaner => Mop.IsCleaner(HeldItem) || MapRules.Current.Prison && HeldItem == null && !Unwiped && CanCleanHere;

        internal bool TryMop()
        {
            if (Phase != Stage.None || !HoldsCleaner || Match.Frozen || needs != null && needs.Vomiting) return false;
            var ray = movement.ViewRay;
            var nearest = FindObjectsByType<Mess>(FindObjectsSortMode.None).Where(m => m.CanClean(movement))
                .OrderBy(m => Vector3.Cross(ray.direction, m.transform.position - ray.origin).sqrMagnitude).FirstOrDefault();
            return nearest != null && BeginCleaning(nearest);
        }

        /// <summary>Something here can be cleaned with what the active hand holds.</summary>
        internal bool CanCleanHere => MessSinkRegistry.Current is Playground world && world.Messes.Any(m => m && m.CanClean(movement));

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
            var carried = HeldItem;
            if (Online && MapRules.Current.Space && carried is SpaceAED)
            {
                GetComponent<ItemSync>().ReleaseSpaceTool(carried, 0);
                return true;
            }
            if ((carried is SpaceRepairItem || carried is SpaceAED) && SpacePractice != null && !Online)
            {
                var heldVisual = carried.GetComponent<HeldItemVisual>();
                var position = movement.ViewOrigin + movement.ViewRotation * new Vector3(carried.HeldSide == HandSide.Left ? -.3f : .3f, -.3f, .65f);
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
                    FindFirstObjectByType<SpacePracticeRound>()?.Released(carried);
                    SpacePlacements++;
                }
                return released;
            }
            if (carried is IPlaceableItem placeable) return Online ? facilities.GetComponent<ItemSync>().RequestPlaceItem(carried) : placeable.Place(movement);
            bool thrown = carried != null && (facilities != null && facilities.IsSpawned
                ? facilities.GetComponent<ItemSync>().RequestThrow(carried, movement.transform.forward) : carried.Throw(movement, movement.transform.forward));
            if (thrown)
            {
                GetComponent<PlayerAppearance>()?.PlayGesture(HandAnimation.Throw, ActiveHand);
                var avatar = GetComponent<Network.Avatar>();
                if (avatar != null && avatar.IsSpawned && avatar.IsOwner) avatar.PlayHandAnimationRpc(HandAnimation.Throw, ActiveHand);
            }
            return thrown;
        }
    }
}
