using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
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
        private InputAction move, look, jump, toggle, urinate, interact, action, throwRoll, release;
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
        public string FocusPrompt { get; private set; } = "";
        public string FPrompt => Map.MapRules.Current.Gait ? "" : DressingRoomStool.CarriedBy(movement) != null || HeldItem is StepStool ? "F  放下凳子" :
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

            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            toggle = new InputAction("Posture", InputActionType.Button, "<Keyboard>/c");
            urinate = new InputAction("Urinate", InputActionType.Button, "<Keyboard>/v");
            interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            action = new InputAction("Action", InputActionType.Button, "<Keyboard>/f");
            throwRoll = new InputAction("Throw Paper Roll", InputActionType.Button, "<Keyboard>/r");
            release = new InputAction("Release", InputActionType.Button, "<Keyboard>/escape");
        }
        private void OnEnable() { move?.Enable(); look?.Enable(); jump?.Enable(); toggle?.Enable(); urinate?.Enable(); interact?.Enable(); action?.Enable(); throwRoll?.Enable(); release?.Enable(); }
        private void OnDisable()
        {
            move?.Disable(); look?.Disable(); jump?.Disable(); toggle?.Disable(); urinate?.Disable(); interact?.Disable(); action?.Disable(); throwRoll?.Disable(); release?.Disable();
            CancelInput();
            CancelCleaning();
            Unlock();
        }
        private void OnDestroy() { if (needs != null) needs.AutoToiletRequested -= AutoToilet; move?.Dispose(); look?.Dispose(); jump?.Dispose(); toggle?.Dispose(); urinate?.Dispose(); interact?.Dispose(); action?.Dispose(); throwRoll?.Dispose(); release?.Dispose(); }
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
            if (PalaceRound.Current?.Ended == true) { CancelInput(); return; }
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
                if (Application.isFocused && interact.WasPressedThisFrame()) TryFlushLobbyFromPointer();
                return;
            }
            // Esc leaves a toileting aim that has not started; once started it does nothing. Otherwise it frees the mouse.
            if (release.WasPressedThisFrame()) { GetComponent<NatureCalls.UI.ToiletDetails>()?.Close(); if (!IsToileting) Unlock(); else CancelAim(); }
            var mouse = Mouse.current;
            bool wasCaptured = Captured;
            if (CaptureMouse && Application.isFocused && mouse != null && mouse.leftButton.wasPressedThisFrame &&
                !IsPointerOverUi())
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            bool accept = !CaptureMouse || (Application.isFocused && Captured);
            var keys = Vector2.zero;
            if (accept)
            {
                var delta = look.ReadValue<Vector2>();
                // Cursor locking can emit a synthetic delta. Start observing on the next captured frame.
                if (CaptureMouse && !wasCaptured) delta = Vector2.zero;
                if (Map.MapRules.Current.Gait)
                {
                    var keyboard = Keyboard.current;
                    bool crouch = keyboard?.leftCtrlKey.isPressed == true;
                    if (!IsToileting && controls.Foot == 0) movement.SetCrouching(crouch);
                    UpdateToiletCollision();
                    bool canStayStepping = !movement.IsTraversing && !movement.Immobile && !movement.Airborne &&
                        (posture.State == PostureState.Standing || posture.IsCrawling || posture.IsSquatting && movement.Seat==null || IsToileting);
                    if (!canStayStepping) controls.CancelStep();
                    HoldingUrine = jump.IsPressed() && !(IsToileting && urineMode);
                    HoldingBowel = keyboard?.leftShiftKey.isPressed == true && !(IsToileting && !urineMode);
                    SetHolding((byte)((HoldingUrine ? 1 : 0) | (HoldingBowel ? 2 : 0)));
                    bool usingHands = mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed ||
                        mouse.leftButton.wasReleasedThisFrame || mouse.rightButton.wasReleasedThisFrame);
                    Focus = null;
                    FocusPrompt = "";
                    if (!usingHands)
                    {
                        if (IsToileting && !posture.IsResting) { movement.transform.Rotate(Vector3.up, delta.x * movement.Sensitivity, Space.World); movement.SetPitch(movement.Pitch - delta.y * movement.Sensitivity); }
                        else movement.Look(delta);
                    }
                    if (toggle.WasPressedThisFrame()) TryToilet();
                    if (urinate.WasPressedThisFrame()) TryUrinate();
                    var displacement = controls.Step(keyboard, movement.transform.forward, Time.timeAsDouble, canStayStepping);
                    if (IsToileting)
                    {
                        if (!posture.IsResting)
                            Shuffle(new Vector2(Vector3.Dot(displacement, movement.transform.right),
                                Vector3.Dot(displacement, movement.transform.forward)), 1);
                        if (Map.MapRules.Current.Full && urinal == null) TickFullToileting(Time.deltaTime);
                        else TickAim(Time.deltaTime, Vector2.zero);
                    }
                    else movement.MoveStep(displacement, Time.deltaTime);
                    gait.PlayStepSound(controls.GaitSample);
                    bool releasedFeet = keyboard?.aKey.isPressed != true && keyboard?.dKey.isPressed != true;
                    if (Online) facilities.GetComponent<GaitSync>().ReportGait(controls.GaitSample, gait.Eligible, releasedFeet);
                    else gait.Tick(controls.GaitSample, gait.Eligible, releasedFeet, Time.deltaTime);
                    if (gait.Falling) { CancelInput(); return; }
                    if (mouse != null && (wasCaptured || !CaptureMouse) && !movement.IsTraversing)
                        UpdateHands(mouse, delta);
                    return;
                }
                keys = move.ReadValue<Vector2>();
                RefreshFocus();
                if (!IsToileting) movement.Look(delta);
                else
                {
                    // Toileting: the mouse always moves the first-person view (squatting or seated bodies ignore
                    // Movement.Look). Looking down far enough is the squat aim; the urine stream goes where you look.
                    movement.transform.Rotate(Vector3.up, delta.x * movement.Sensitivity, Space.World);
                    movement.SetPitch(movement.Pitch - delta.y * movement.Sensitivity);
                }
                if (jump.WasPressedThisFrame() && !IsToileting) movement.Jump();
                if (toggle.WasPressedThisFrame()) TryToilet();
                if (urinate.WasPressedThisFrame()) TryUrinate();
                if (interact.WasPressedThisFrame())
                {
                    RefreshFocus();
                    if (Focus is not IHoldInteractable) TryInteract();
                }
                var hold = Focus as IHoldInteractable;
                if (interact.IsPressed() && hold != null)
                {
                    if (heldInteract != hold) { heldInteract = hold; heldInteractSeconds = 0; heldInteractDone = false; }
                    if (!heldInteractDone) { heldInteractSeconds += Time.deltaTime; if (heldInteractSeconds >= hold.HoldSeconds) { heldInteractDone = Focus.Perform(Context()); } }
                }
                else { heldInteract = null; heldInteractSeconds = 0; heldInteractDone = false; }
                if (action.WasPressedThisFrame()) { RefreshFocus(); if (!(HeldItem is Wrench || HeldItem is Plunger)) TryAction(); }
                ContinueToolAction(action.IsPressed() && (HeldItem is Wrench || HeldItem is Plunger));
                if (throwRoll.WasPressedThisFrame()) TryThrowCarriedItem();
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
            if (Phase == Stage.Cleaning) ContinueCleaning(accept && action.IsPressed(), Time.deltaTime);
            // While toileting the body is placed by Shuffle (it may straddle the toilet); a zero Move would still let
            // the CharacterController push it back out of the toilet's collider, which felt like WASD being stuck.
            if (!IsToileting) movement.Move(AcceptsWalking ? keys : Vector2.zero, Time.deltaTime);
        }

        private void CancelInput()
        {
            CancelWater();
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
            if(hand==carryingHand && HeldItem is PaperRoll heldPaper && (Unwiped || autoWipeLatched))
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
                ? trialItem is PlaceableItem { FloorOnly: true } ? "短点放置" : "短点放下 · 挥手松开投掷" : posture.IsResting ? GetComponent<FurniturePose>()?.ExitPrompt ?? "短点起身" : "";
            string prompt = hand.Target.Prompt(Context()).Trim();
            if (prompt.StartsWith("E ")) prompt = prompt.Substring(1).TrimStart();
            if (hand.Target is FurnitureSeat seat && seat.Occupant==movement)return prompt;
            if (hand.Target is ToiletFlushButton || hand.Target is Sink && HeldItem is Bucket || hand.Target is Toilet && HeldItem is Bucket or Plunger) return prompt;
            if (hand.Target is RepairPoint repair && (repair.State == RepairState.Repairing || !repair.Config.Accepts(HeldItem))) return prompt;
            if (hand.Target is IHoldInteractable) return "按住 " + prompt;
            return "短点 " + prompt;
        }

        public IInteractable HandTarget(bool left) => (left ? controls.Left : controls.Right).Target;

        private void UpdateHands(Mouse mouse, Vector2 delta)
        {
            if (Map.MapRules.Current.Clothing && controls.PantsGesture(mouse.leftButton.isPressed, mouse.rightButton.isPressed, delta, out int pantsDirection))
            {
                CancelCleaning();
                CancelWater();
                CancelWipe();
                if (pantsDirection != 0 && !IsToileting)
                {
                    bool lowered = pantsDirection > 0;
                    if(!lowered && GetComponent<FurniturePose>()?.Toilet!=null)return;
                    GetComponent<PlayerAppearance>()?.SetPants(lowered);
                    GetComponent<AvatarAppearance>()?.PublishPants(lowered);
                }
                return;
            }
            var held = HeldItem;
            if(autoWipePaper!=null && held!=autoWipePaper)CancelWipe();
            if (held != null && held != trialItem)
            {
                trialItem = held;
                carryingHand = controls.Right;
            }
            UpdateHand(controls.Left, mouse.leftButton, delta, held);
            UpdateHand(controls.Right, mouse.rightButton, delta, HeldItem);
        }

        private void UpdateHand(GaitControls.Hand hand, ButtonControl button, Vector2 delta, Item held)
        {
            var heldHere = hand == carryingHand ? held : null;
            bool active = needs == null || !needs.Vomiting;
            var context = Context();
            bool tap = controls.UpdateHand(hand, button, delta, context, heldHere,
                active && held == null && Time.unscaledTime >= pickupPendingUntil, out var throwVelocity);
            if(Map.MapRules.Current.InteractionChoices && hand.Target is PipeControl)
            {
                var choices=GetComponent<NatureCalls.UI.InteractionChoices>()??gameObject.AddComponent<NatureCalls.UI.InteractionChoices>();
                hand.Target=choices.Resolve(hand.Target,context,Mouse.current!=null?Mouse.current.scroll.ReadValue().y:0);
            }
            if(Map.MapRules.Current.Full && heldHere is PaperRoll paper && HandlePaper(hand,button,paper))return;
            if (HandleWater(hand, delta, context)) return;
            if (heldHere != null)
            {
                if (!active) { CancelCleaning(); return; }
                if (heldHere is Mop)
                {
                    bool cleanHeld = hand.Pressed && !hand.Dragged && hand.CleanTarget != null && hand.CleanTarget.CanClean(movement);
                    if (Phase == Stage.Cleaning && (cleaning != hand.CleanTarget || !cleanHeld)) CancelCleaning();
                    if (cleanHeld && Phase != Stage.Cleaning) { BeginCleaning(hand.CleanTarget); PlayFacilityReach(); }
                    ContinueCleaning(cleanHeld, Time.deltaTime);
                    if (hand.CleanTarget != null || Phase == Stage.Cleaning) return;
                }
                if (throwVelocity == Vector3.zero && hand.Target != null)
                {
                    PerformTarget(hand, context, tap);
                    return;
                }
                if (tap && heldHere is Bucket { HasWater: true } bucket && hand.PourPoint.HasValue)
                {
                    bool poured = Online ? facilities.GetComponent<WaterSync>().RequestPourBucket(bucket, hand.PourPoint.Value) : bucket.PourAt(movement, hand.PourPoint.Value);
                    if (poured) PlayFacilityReach();
                    return;
                }
                if (hand.Contact == heldHere || (!tap && throwVelocity == Vector3.zero)) return;
                if (heldHere is IPlaceableItem placeable && (throwVelocity == Vector3.zero || heldHere is PlaceableItem { FloorOnly: true }))
                {
                    if (Online) facilities.GetComponent<ItemSync>().RequestPlaceItem(heldHere);
                    else placeable.Place(movement);
                }
                else if (Online) facilities.GetComponent<ItemSync>().RequestDrop(heldHere, hand.Point, throwVelocity);
                else heldHere.Drop(movement, hand.Point, throwVelocity);
                return;
            }
            if (hand.Grip != null) { if (tap) hand.Grip = null; return; }
            if (tap && hand.Rail != null)
            {
                hand.Grip = hand.Rail;
                hand.GripPoint = hand.Grip.transform.InverseTransformPoint(hand.Point);
                hand.Rail = null;
                hand.Target = null;
                return;
            }

            if (hand.Target == null && tap && posture.IsResting)
            {
                var pose=GetComponent<FurniturePose>();
                if(pose?.Toilet is {} toiletSeat)
                {
                    if(!IsToileting){if(Online)facilities.GetComponent<ToiletingSync>().RequestSit(toiletSeat,true);else toiletSeat.Stand(movement);}
                    return;
                }
                hand.Target=pose?.Seat;
            }
            PerformTarget(hand, context, tap);
        }

        private void PerformTarget(GaitControls.Hand hand, InteractionContext context, bool tap)
        {
            var target = hand.Target;
            if (target == null || hand.Contact != null) { hand.ContactSeconds = 0; return; }
            bool touching = hand.Pressed && !hand.Dragged;
            bool activate = tap;
            if (target is IHoldInteractable hold && !(Map.MapRules.Current.Gait && target is Toilet && HeldItem is Bucket))
            {
                if (hand.HoldTarget != target) { hand.HoldTarget = target; hand.ContactSeconds = 0; }
                hand.ContactSeconds = touching ? hand.ContactSeconds + Time.deltaTime : 0;
                activate = hand.ContactSeconds >= hold.HoldSeconds;
            }
            var heldBefore = HeldItem;
            if (!activate || !target.Perform(context)) return;
            hand.Contact = target;
            PlayFacilityReach();
            var item = target as Item ?? (heldBefore == null ? HeldItem : null);
            if (item == null) return;
            carryingHand = hand;
            trialItem = item;
            pickupPendingUntil = Time.unscaledTime + .5f;
            hand.Target = null;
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
        public void RefreshFocus()
        {
            if (movement == null || movement.IsTraversing) { Focus = null; FocusPrompt = ""; return; }
            var context = Context();
            var rest=movement.GetComponent<FurniturePose>();
            if(rest!=null && rest.Seat!=null){Focus=rest.Seat;FocusPrompt=rest.Seat.Prompt(context);return;}
            // First person: the crosshair (view ray). Seated, squatting, crawling or aiming: nearest by proximity.
            Ray? view = (posture.State == PostureState.Standing || IsToileting) && !movement.IsCrawling
                ? movement.ViewRay : null;
            Focus = InteractionRegistry.Resolve(context, view);
            if (Focus == null && posture.IsSquatting && movement.Seat != null)
                Focus = InteractionRegistry.All.Where(item => item is not ToiletFlushButton && item.CanInteract(context))
                    .OrderBy(item => Vector3.Distance(item.AimPoint, movement.transform.position)).FirstOrDefault();
            if (Focus == null && view.HasValue)
                Focus = FindObjectsByType<Toolbox>(FindObjectsSortMode.None)
                    .Where(toolbox => toolbox.CanInteract(context) && toolbox.IsTargetedBy(movement))
                    .OrderBy(toolbox => Vector3.Distance(toolbox.AimPoint, view.Value.origin))
                    .FirstOrDefault();
            FocusPrompt = Focus == null || (Map.MapRules.Current.Gait && Focus is Item) ? "" : Focus.Prompt(context);
        }

        private Vector3 ButtLanding()
        {
            var point = movement.transform.position - movement.transform.forward * NeedsRules.ButtOffset;
            point.y = toilet != null ? toilet.TargetCenter.y : movement.transform.position.y;
            return point;
        }
        public bool TryToilet()
        {
            if (movement.GaitFalling) return false;
            if (Map.MapRules.Current.Full) return TryStartToileting(false);
            if (needs != null && needs.Vomiting) return false;
            // Second C: the stool comes out now (looking down first is optional, it only shows the bowl).
            if (Phase == Stage.Squatting || Phase == Stage.Aiming) { if (Releasing) return false; BeginRelease(); return true; }
            if (Phase == Stage.Urinating) return false; // no pooping while peeing
            movement.RefreshVentPosture();
            if (IsToileting || movement.IsTraversing || posture.State != PostureState.Standing || requested >= 0 || Phase == Stage.Cleaning) return false;
            var fixture = Toilet.AtPlayer(movement);
            if (fixture != null)
            {
                toilet = fixture; urinal = null; requested = Time.time;
                bool started = Online ? facilities.GetComponent<ToiletingSync>().RequestSeat(toilet) : BeginGranted(toilet, null);
                if (!started) requested = -1;
                return started;
            }
            toilet = null; urinal = null;
            foreach (var candidate in FindObjectsByType<Urinal>(FindObjectsSortMode.None))
                if (candidate.Contains(movement) && (urinal == null || Vector3.Distance(candidate.FrontPosition, transform.position) < Vector3.Distance(urinal.FrontPosition, transform.position))) urinal = candidate;
            if (urinal != null) return false; // urinals only accept V
            urineMode = false; requested = Time.time;
            bool startedOutside = Online ? facilities.GetComponent<ToiletingSync>().RequestOutside(false) : BeginGranted(null, null);
            if (!startedOutside) requested = -1;
            return startedOutside;
        }
        public bool TryUrinate()
        {
            if (movement.GaitFalling) return false;
            if (Map.MapRules.Current.Full && Map.MapRules.Current.Clothing && GetComponent<PlayerAppearance>().PantsAmount < .95f) return false;
            if (Map.MapRules.Current.Full && urinal == null && !FindObjectsByType<Urinal>(FindObjectsSortMode.None).Any(u => u.Contains(movement)))
                return TryStartToileting(true);
            if(posture.IsResting)return false;
            if (needs != null && needs.Vomiting) return false;
            // Second V: the stream starts and must run to the end.
            if (Phase == Stage.Urinating) { if (UrineFlowing) return false; UrineFlowing = true; wetCount = 0; return true; }
            // Second V while the server is still granting the first: start the stream as soon as it is granted.
            if (requested >= 0 && urineMode && Phase == Stage.None) { flowOnGrant = true; return true; }
            if (Releasing) return false;
            // Peeing while squatting (on a toilet or on the floor) starts at once; afterwards the squat continues.
            if (Phase == Stage.Squatting || Phase == Stage.Aiming)
            {
                urineMode = true; seatedUrine = true; Phase = Stage.Urinating; UrineFlowing = true; wetCount = 0;
                accuracy = new Accuracy(NeedsRules.UrinatingSeconds); correction = Vector2.zero;
                if (needs != null) needs.Aiming = true;
                return true;
            }
            if (IsToileting || movement.IsTraversing || posture.State != PostureState.Standing || requested >= 0 || Phase == Stage.Cleaning) return false;
            toilet = Toilet.AtPlayer(movement); urinal = null;
            if (toilet == null)
                foreach (var candidate in FindObjectsByType<Urinal>(FindObjectsSortMode.None)) if (candidate.Contains(movement)) { urinal = candidate; break; }
            requested = Time.time; urineMode = true;
            bool started = Online ? (toilet != null ? facilities.GetComponent<ToiletingSync>().RequestUrination(toilet) : urinal != null ? facilities.GetComponent<ToiletingSync>().RequestUrinal(urinal) : facilities.GetComponent<ToiletingSync>().RequestOutside(true)) : BeginGranted(toilet, urinal);
            if (!started) requested = -1;
            return started;
        }
        public bool BeginGranted(Toilet targetToilet, Urinal targetUrinal)
        {
            if (Map.MapRules.Current.Full && targetUrinal == null) return BeginToileting(targetToilet, urineMode, Random.value < ToiletingFx.ButtSplashChance);
            if (posture.IsCrawling) return false;
            toilet = targetToilet; urinal = targetUrinal; requested = -1; UrineFlowing = false; wetCount = 0;
            if (toilet != null && !toilet.Seat(movement)) return false;
            if (urinal != null && !urinal.Occupy(movement)) return false;
            Phase = (urineMode || targetUrinal != null) ? Stage.Urinating : Stage.Squatting;
            movement.Aiming = Phase == Stage.Urinating;
            movement.Immobile = false;
            if (Phase == Stage.Squatting) posture.Set(PostureState.Squatting);
            if (!Online && needs != null) needs.Toileting = true;
            accuracy = new Accuracy(Phase == Stage.Urinating ? NeedsRules.UrinatingSeconds : 9999f);
            initialLanding = urinal != null ? urinal.TargetCenter : ButtLanding();
            shuffleOrigin = movement.transform.position;
            CurrentLanding = initialLanding; correction = Vector2.zero;
            noiseSeed = new Vector2(Random.Range(0f, 100f), Random.Range(0f, 100f));
            if (needs != null) needs.Aiming = Phase == Stage.Urinating || Phase == Stage.Aiming;
            if (flowOnGrant && Phase == Stage.Urinating) UrineFlowing = true;
            flowOnGrant = false;
            return true;
        }
        public void TickAim(float seconds, Vector2 adjustment)
        {
            if (!IsToileting) return;
            correction += adjustment;
            float t = accuracy.Elapsed * 2;
            var appearance = GetComponent<PlayerAppearance>();
            var profile = CharacterProfile.For(appearance != null ? appearance.BodyType : LocalProfile.BodyType);
            var drift = new Vector2(Mathf.PerlinNoise(noiseSeed.x, t) * 2 - 1, Mathf.PerlinNoise(noiseSeed.y, t) * 2 - 1) * NeedsRules.DriftAmplitude(needs != null ? needs.Urgency : 0) * (1f + (needs != null ? needs.AimJitterIntensity : 0)) * (GetComponent<ToiletGaze>()?.DriftScale ?? 1f) / Mathf.Max(.01f, profile.AimSteadiness);
            var offset = correction + drift;
            if (Phase == Stage.Urinating)
            {
                var ray = movement.ViewRay;
                var spread = new Vector3(drift.x, 0, drift.y) * .5f;
                bool hasTarget = toilet != null || urinal != null;
                float reach = Mathf.Max(NeedsRules.TargetRadius, .25f) * 1.2f;
                if (seatedUrine && toilet != null)
                {
                    // Sitting on the toilet: it goes into the bowl.
                    CurrentLanding = TargetCenter + spread * .3f; urineInside = true;
                }
                else
                {
                    // In the target when the crosshair points at the opening: the view ray passes close to it. Colliders
                    // are ignored here — a toilet's box usually covers the lid and tank above the water.
                    float along = Vector3.Dot(TargetCenter - ray.origin, ray.direction);
                    var closest = ray.origin + ray.direction * Mathf.Max(0f, along);
                    bool onTarget = hasTarget && along > 0f && along < 3f && Vector3.Distance(closest, TargetCenter) <= reach;
                    if (onTarget)
                    {
                        // Aimed means in: the jitter only wobbles the stream inside the opening.
                        var at = toilet != null ? new Vector3(closest.x, TargetCenter.y, closest.z) : closest;
                        CurrentLanding = TargetCenter + Vector3.ClampMagnitude(at + spread - TargetCenter, NeedsRules.TargetRadius * .6f);
                        urineInside = true;
                    }
                    else
                    {
                        // Elsewhere: the first solid surface on the view ray (not your own body), but a stream only
                        // carries about StreamReach metres: aiming farther lands it on the floor at that distance.
                        var mask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer) & ~(1 << NatureCalls.Camera.CameraController.LocalBodyLayer);
                        bool struck = Physics.Raycast(ray, out var hit, 3f, mask, QueryTriggerInteraction.Ignore);
                        var body = movement.transform.position;
                        var point = struck ? hit.point : ray.GetPoint(3f);
                        var flat = Vector3.ProjectOnPlane(point - body, Vector3.up);
                        if (!struck || flat.magnitude > StreamReach)
                            point = FloorUnder(body + (flat.sqrMagnitude > .0001f ? flat.normalized : movement.transform.forward) * Mathf.Min(StreamReach, Mathf.Max(.3f, flat.magnitude)));
                        CurrentLanding = point + spread;
                        urineInside = false;
                    }
                }
            }
            else CurrentLanding = ButtLanding() + new Vector3(offset.x, 0, offset.y); // follows the shuffled body
            if (Phase == Stage.Urinating && !UrineFlowing) return; // still aiming: nothing comes out yet
            accuracy.Sample(seconds, Phase == Stage.Urinating ? urineInside : Vector3.Distance(CurrentLanding, TargetCenter) <= TargetRadius);
            if (Phase == Stage.Urinating && UrineFlowing && !urineInside) MaybeWet(FloorUnder(CurrentLanding));
            if (accuracy.Complete && !Releasing && (!Map.MapRules.Current.Full || urinal != null)) FinishToileting(); // Palace settles on its fixed timer.
        }
        private bool urineInside, flowOnGrant;
        /// <summary>The latest squat release: where the stool left and whether it went into the bowl (for the falling-stool view).</summary>
        public Vector3 LastDropPoint { get; private set; }
        public bool LastDropInBowl { get; private set; }
        public int DropSerial { get; private set; }
        /// <summary>Scale on <see cref="StoolRules.ReleaseSeconds"/> (harder is slower); tests set 0 to settle at once.</summary>
        public static float ReleaseScale = 1f;
        /// <summary>Duration of the current / latest squat release.</summary>
        public float ReleaseDuration { get; private set; }
        public StoolKind LastDropKind { get; private set; }
        public bool Releasing => releaseRemaining >= 0;
        private float releaseRemaining = -1f;
        private bool dropAnnounced;
        private Vector3 lastWet;
        private int wetCount;
        /// <summary>Second C: decide where it lands now, show it leaving the buttocks, settle once it has fallen.</summary>
        /// <summary>Advances the release timer (driven by ToiletGaze every frame while squatting).</summary>
        public void TickRelease(float seconds)
        {
            if (Map.MapRules.Current.Full) return;
            if (!Releasing) return;
            releaseRemaining -= seconds;
            if (releaseRemaining <= 0)
            {
                // Settled where the buttocks ended up (WASD may have moved them during the release).
                releaseRemaining = -1; accuracy = Accuracy.Fixed(ReleaseAccuracy());
                LastDropPoint = CurrentLanding; LastDropInBowl = toilet != null && accuracy.Value >= NeedsRules.PerfectAccuracy;
                FinishToileting();
            }
        }
        private void BeginRelease()
        {
            accuracy = Accuracy.Fixed(ReleaseAccuracy());
            AnnounceDrop();
            ReleaseDuration = StoolRules.ReleaseSeconds(LastDropKind) * ReleaseScale;
            if (ReleaseDuration <= 0) FinishToileting(); else releaseRemaining = ReleaseDuration;
        }
        private void AnnounceDrop()
        {
            LastDropPoint = CurrentLanding; LastDropInBowl = toilet != null && accuracy.Value >= NeedsRules.PerfectAccuracy;
            LastDropKind = needs != null ? needs.NextStoolKind : StoolKind.Soft; DropSerial++; dropAnnounced = true;
        }
        /// <summary>Urine that misses the target wets the floor where it lands, while it lands (not after).</summary>
        private void MaybeWet(Vector3 point)
        {
            if (wetCount >= 12 || (wetCount > 0 && Vector3.Distance(Vector3.ProjectOnPlane(point, Vector3.up), Vector3.ProjectOnPlane(lastWet, Vector3.up)) < .3f)) return; // close enough to join into one trail (UrineTrails)
            lastWet = point; wetCount++;
            if (Online) facilities.GetComponent<ToiletingSync>().RequestUrineSplash(point);
            else MessSinkRegistry.Current?.AddMess(MessKind.Puddle, point, -1, movement);
        }
        public const float ToiletShuffleRadius = .7f;
        /// <summary>How far a stream carries from the body (metres, provisional).</summary>
        public const float StreamReach = 1.6f;
        public const float ShuffleSpeed = .6f, SquatShuffleRadius = .25f, UrineShuffleRadius = .35f;
        private Vector3 shuffleOrigin;
        /// <summary>WASD while toileting: a small posture shift around where the player started.</summary>
        public void Shuffle(Vector2 keys, float seconds)
        {
            if (keys.sqrMagnitude < .0001f) return; // also while pooping: the stool follows the buttocks
            if (Map.MapRules.Current.Full)
            {
                var shift = movement.transform.TransformDirection(new Vector3(keys.x, 0, keys.y)) * .35f;
                var desired = movement.transform.position + shift;
                var flat = Vector3.ProjectOnPlane(desired - shuffleOrigin, Vector3.up);
                desired = shuffleOrigin + Vector3.ClampMagnitude(flat, .25f) + Vector3.up * (desired.y - shuffleOrigin.y);
                GetComponent<CharacterController>().Move(desired - movement.transform.position);
                return;
            }
            // On a toilet the squat may shuffle back over it (straddling, towards the tank); on the floor only a little.
            float radius = Phase == Stage.Urinating && !seatedUrine ? UrineShuffleRadius : toilet != null ? ToiletShuffleRadius : SquatShuffleRadius;
            var next = movement.transform.position + movement.transform.TransformDirection(new Vector3(keys.x, 0, keys.y)).normalized * ShuffleSpeed * seconds;
            var offset = Vector3.ProjectOnPlane(next - shuffleOrigin, Vector3.up);
            if (offset.magnitude > radius) next = shuffleOrigin + offset.normalized * radius + Vector3.up * (next.y - shuffleOrigin.y);
            var controller = GetComponent<CharacterController>();
            bool was = controller != null && controller.enabled; if (was) controller.enabled = false;
            movement.transform.position = next;
            if (was) controller.enabled = true;
            Physics.SyncTransforms();
        }
        /// <summary>The floor under an aim point (where a puddle or a dropped stool ends up).</summary>
        private Vector3 FloorUnder(Vector3 point)
        {
            var mask = Physics.DefaultRaycastLayers & ~(1 << gameObject.layer) & ~(1 << NatureCalls.Camera.CameraController.LocalBodyLayer);
            if (Map.MapRules.Current.Full && toilet != null)
            {
                foreach (var value in Physics.RaycastAll(point + Vector3.up * .5f, Vector3.down, 3f, mask, QueryTriggerInteraction.Ignore).OrderBy(value => value.distance))
                    if (!value.transform.IsChildOf(toilet.transform)) return value.point;
                return new Vector3(point.x, movement.transform.position.y, point.z);
            }
            return Physics.Raycast(point + Vector3.up * .5f, Vector3.down, out var hit, 3f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point : new Vector3(point.x, movement.transform.position.y, point.z);
        }
        /// <summary>Squat result at the moment of release: in the opening, on the rim, or past the bowl.</summary>
        private float ReleaseAccuracy()
        {
            if (toilet == null) return 0f;
            // Judged where the buttocks are (aim jitter only wobbles the view): aimed means in.
            var aimed = ButtLanding() + new Vector3(correction.x, 0, correction.y); // deliberate shifts count, the jitter does not
            float distance = Vector3.Distance(Vector3.ProjectOnPlane(aimed, Vector3.up), Vector3.ProjectOnPlane(TargetCenter, Vector3.up));
            return distance <= TargetRadius ? 1f : distance <= TargetRadius * 1.6f ? (NeedsRules.PerfectAccuracy + NeedsRules.FloorAccuracy) / 2f : 0f;
        }
        private void FinishToileting()
        {
            // Messes land where the aim went (the floor under it), not at the player's feet.
            var position = FloorUnder(CurrentLanding);
            if (!urineMode && !dropAnnounced) { if (accuracy != null && accuracy.Duration > 1000f) accuracy = Accuracy.Fixed(ReleaseAccuracy()); AnnounceDrop(); }
            dropAnnounced = false; releaseRemaining = -1;
            if (seatedUrine)
            {
                if (Online) facilities.GetComponent<ToiletingSync>().ReportSeatedUrination(accuracy.Value, position);
                else ApplyUrination(movement, toilet, null, accuracy.Value, position);
                seatedUrine = false; urineMode = false; UrineFlowing = false;
                accuracy = new Accuracy(9999f); Phase = Stage.Squatting; if (needs != null) needs.Aiming = false;
                return; // still squatting: C poops, Esc stands up
            }
            if (Online) facilities.GetComponent<ToiletingSync>().ReportResult(accuracy.Value, position);
            else if (urineMode) ApplyUrination(movement, toilet, urinal, accuracy.Value, position);
            else ApplyResult(movement, toilet, urinal, accuracy.Value, position, ToiletIndex(toilet));
            if (!Online) { toilet?.Release(movement); urinal?.Release(movement); if (needs != null) needs.Toileting = false; }
            // The completion RPC precedes posture replication, so the server can still validate its reservation.
            posture.Set(PostureState.Standing);
            movement.Immobile = false; movement.Aiming = false; if (needs != null) needs.Aiming = false; Phase = Stage.None; urineMode = false;
            toilet = null; urinal = null;
        }
        /// <summary>Esc: leave a squat, a look-down or a urine aim that has not started yet.</summary>
        public bool CancelAim()
        {
            if (Releasing) return false;
            if (Phase == Stage.Squatting || Phase == Stage.Aiming || (Phase == Stage.Urinating && !UrineFlowing)) { CancelToileting(); return true; }
            return false;
        }
        private void CancelToileting()
        {
            releaseRemaining = -1; dropAnnounced = false;
            toilet?.Release(movement); urinal?.Release(movement);
            if (needs != null) { needs.Toileting = false; needs.Aiming = false; }
            posture.Set(PostureState.Standing); movement.Immobile = false; movement.Aiming = false; Phase = Stage.None; toilet = null; urinal = null; urineMode = false;
        }
        public static void ApplyUrination(Movement player, Toilet targetToilet, Urinal targetUrinal, float value, Vector3 position)
        {
            var playerNeeds = player.GetComponent<PlayerNeeds>(); if (playerNeeds == null || !playerNeeds.Ticking) return;
            playerNeeds.CompleteUrination();
            if (targetToilet != null && value >= NeedsRules.UrinalAccuracy) targetToilet.AddBowlUrine();
            // Floor wetting happens live while the stream misses (PlayerInput.MaybeWet / DoorSync.RequestUrineSplash).
        }
        public static int ToiletIndex(Toilet target)
        {
            if (target == null) return -1;
            if (MessSinkRegistry.Current != null) return MessSinkRegistry.Current.ToiletIndex(target);
            var toilets = FindObjectsByType<Toilet>(FindObjectsSortMode.InstanceID);
            return System.Array.IndexOf(toilets, target);
        }
        public static void ApplyResult(Movement player, Toilet targetToilet, Urinal targetUrinal, float value, Vector3 position, int toiletIndex)
        {
            var authority = player.GetComponent<DoorSync>();
            if (authority != null && authority.IsSpawned && !authority.IsServer) return;
            var playerNeeds = player.GetComponent<PlayerNeeds>();
            var world = FindFirstObjectByType<Playground>();
            if (playerNeeds == null || !playerNeeds.Ticking) return;
            if (targetUrinal != null)
            {
                playerNeeds.CompleteUrination(); // floor wetting already happened live while the stream missed
                return;
            }
            bool inStall = targetToilet != null;
            var stool = StoolOutput.Roll(player); // StoolKind, drawn before urgency clears
            playerNeeds.CompleteToileting(inStall);
            if (!inStall) { StoolOutput.Floor(player, position, stool); return; }
            if (targetToilet.IsBackflow || (world != null && world.IsBackflow(toiletIndex)))
            {
                StoolOutput.Floor(player, position, stool);
                playerNeeds.AddDisgust(NeedsRules.OutsideStallDisgust);
                return; // Backflow makes this equivalent to outside defecation: no paper or pipe contribution.
            }
            if (world != null && world.IsDirty(toiletIndex)) { playerNeeds.AddDisgust(NeedsRules.DirtyToiletDisgust); playerNeeds.AddComfort(-.02f); }
            var kind = NeedsRules.Defecation(value);
            if (kind == MessKind.Dropping) playerNeeds.AddDisgust(NeedsRules.OutsideStallDisgust);
            if (kind == MessKind.Dropping) StoolOutput.Floor(player, position, stool);
            else world?.AddMess(kind, kind == MessKind.DirtyToilet ? targetToilet.TargetCenter : position, toiletIndex);
            playerNeeds.MarkUnwiped(targetToilet.GetComponentInParent<StallDoor>());
            playerNeeds.SetPaperRequired(NeedsRules.PaperRequiredForSaboteur(kind, RoleRegistry.IsSaboteur(player)));
            playerNeeds.SetUnwipedPipe(targetToilet.ConnectedPipe);
            if (kind != MessKind.Dropping) { StoolOutput.Bowl(targetToilet, stool); targetToilet.AddBowlStool(); }
        }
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
            if(PalaceRound.Current?.Ended==true)return false;
            if (movement.IsTraversing) return false;
            var resting=movement.GetComponent<FurniturePose>();
            if(resting!=null && resting.Seat!=null)return resting.Seat.Perform(Context());
            RefreshFocus();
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
            if(PalaceRound.Current?.Ended==true)return false;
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
            if (carried is IPlaceableItem placeable) return Online ? facilities.GetComponent<ItemSync>().RequestPlaceItem(carried) : placeable.Place(movement);
            return carried != null && (facilities != null && facilities.IsSpawned
                ? facilities.GetComponent<ItemSync>().RequestThrow(carried, movement.transform.forward) : carried.Throw(movement, movement.transform.forward));
        }
    }
}
