using NatureCalls.Core;
using NatureCalls.Facility;
using UnityEngine;
using System;
using System.Collections.Generic;

namespace NatureCalls.Player
{
    /// <summary>
    /// The player's Urgency and Disgust. Only the authority (the offline player, or the host for every networked
    /// player) changes them; other peers receive the values. They change only while a round is running.
    /// </summary>
    [RequireComponent(typeof(Posture))]
    public sealed class PlayerNeeds : MonoBehaviour, IMovementEffectSource, IForcedInputSource
    {
        public float Urgency { get; private set; }
        public float Bowel { get; private set; }
        public float Composure { get; private set; } = NeedsRules.ComposureMax;
        [Obsolete("Use Composure; retained for legacy HUD and saves.")] public float Disgust { get; private set; }
        public float Comfort { get; private set; }
        public float ComfortIntensity => Mathf.Clamp01(Comfort);
        public bool InEndurance { get; private set; }
        public float EnduranceIntensity => InEndurance ? 1f : 0f;
        public bool Vomiting { get; private set; }
        public float VomitProgress { get; private set; }
        public float ComfortBoostRemaining { get; private set; }
        public int BowelBand => NeedsBand(Bowel);
        public float BowelUrgency => Bowel;
        public float NarrowingIntensity => NeedsRules.ViewNarrowing(Urgency);
        public float ViewNarrowingIntensity => NarrowingIntensity;
        public float AimJitterIntensity => Mathf.Clamp01((Urgency - 70f) / 30f) + (InEndurance ? .5f : 0f);
        public bool Nauseous => Vomiting;
        public float VomitCountdownProgress => Mathf.Clamp01(VomitProgress / 8f);
        public float ComfortPresentationIntensity => ComfortIntensity;
        public bool ComfortBoostActive => ComfortBoostRemaining > 0;
        public bool IsOutOfControl { get; private set; }
        public float OutOfControlIntensity => IsOutOfControl ? 1f : 0f;
        public event Action<MessKind> OnAccident;
        public event Action OnRelieved;
        public event Action OnVomit;
        /// <summary>Set by whoever owns the round (offline Playground or the host); peers leave it off.</summary>
        public bool Ticking { get; private set; }
        internal bool NeedsAuthority { get; set; } = true;
        public bool Failed => false;
        private Core.Bowel transit = new();
        private BowelState replica;
        public BowelState Transit => NeedsAuthority ? transit.State : replica;
        public bool CanRelease => Transit.CanRelease;
        public int ReleasedAmount { get; private set; }
        private Toilet[] fixtures = Array.Empty<Toilet>();
        private float sampleAfter, rushCooldown;
        private bool inStall, nearbyMess;
        private Toilet nearby;
        private Vector3 previousPosition;
        private float speed;
        private bool outside;

        internal void Receive(BowelState state, StoolKind kind)
        {
            replica = state;
            NextStoolKind = kind;
        }

        internal bool Reserve()
        {
            if (!NeedsAuthority || !Ticking || !transit.Begin()) return false;
            ReleasedAmount = 0;
            trail.Clear();
            return true;
        }

        private readonly List<Vector3> trail = new(Core.Bowel.Capacity);
        internal IReadOnlyList<Vector3> Trail => trail;
        private void SampleTrail()
        {
            if (!transit.Releasing || trail.Count >= Core.Bowel.Capacity) return;
            Vector3 point = transform.position - transform.forward * NeedsRules.ButtOffset;
            if (trail.Count == 0 || (trail[^1] - point).sqrMagnitude >= .04f) trail.Add(point);
        }

        internal void CancelRelease() => transit.Cancel();

        internal bool Settle(bool missed)
        {
            if (!NeedsAuthority || !Ticking || !transit.Releasing) return false;
            ReleasedAmount = transit.Finish();
            outside = missed;
            UnwipedPipe = null;
            wipeToilet = null;
            Bowel = Urgency = 0;
            InEndurance = IsOutOfControl = false;
            lossTarget = null;
            RollNextStool();
            return true;
        }

        private Posture posture;
        private StallDoor unwipedStall;
        public bool Unwiped { get; private set; }
        public bool HandsDirty { get; private set; }
        public int PaperRequired { get; private set; }
        public Pipe UnwipedPipe { get; private set; }
        public bool Toileting { get; set; }
        /// <summary>Owner-only read flag used by needs ticking and HUD.</summary>
        public bool Aiming { get; set; }
        public StoolKind NextStoolKind { get; private set; } = StoolKind.Soft;
        // PlayMode hook: lets tests isolate contact and cleaning costs from the vision channel.
        public bool VisionSuppressedForTests { get; set; }
        public void MarkUnwiped(StallDoor stall) { unwipedStall = stall; Unwiped = true; }
        private void ClearUnwiped() { Unwiped = false; unwipedStall = null; }
        public void WipeByHand() { if (!Unwiped) return; ClearUnwiped(); HandsDirty = true; }
        public void SetPaperRequired(int units) { PaperRequired = System.Math.Max(0, units); }
        public void SetUnwipedPipe(Pipe pipe) { UnwipedPipe = pipe; }
        public void ConsumePaper(int units) { units = Math.Clamp(units, 0, PaperRequired); if (units == 0) return; transit.Wipe(); PaperRequired = System.Math.Max(0, PaperRequired - units); AddComfort(2f / 100f); if (PaperRequired == 0) ClearUnwiped(); }
        private Toilet wipeToilet;
        public void SetWipeToilet(Toilet value) => wipeToilet = value;
        public void ConsumePaper()
        {
            if (PaperRequired <= 0) return;
            if (wipeToilet != null && wipeToilet.Contains(GetComponent<Movement>())) wipeToilet.AddBowlPaper();
            ConsumePaper(1);
            if (!Unwiped) wipeToilet = null;
        }
        public void CompleteRelief()
        {
            if (!Ticking) return;
            EndReliefAlarm(); OnRelieved?.Invoke();
        }
        public void WashHands() { HandsDirty = false; AddComfort(1f / 100f); }
        public void LeaveUnwiped() { if (!Unwiped) return; AddDisgust(NeedsRules.UnwipedDisgust); ClearUnwiped(); }
        public void AddDisgust(float value) { if (Ticking) { Disgust += value; Composure = Mathf.Clamp(Composure - value, 0, NeedsRules.ComposureMax); } }
        public void AddComposure(float value) { if (Ticking) Composure = Mathf.Clamp(Composure + value, 0, NeedsRules.ComposureMax); }
        public void AddComfort(float value) { if (Ticking) { Comfort = Mathf.Clamp01(Comfort + value); comfortWindowRemaining = NeedsRules.ComfortWindowSeconds; } }
        public void SetComposure(float value) { Composure = Mathf.Clamp(value, 0, NeedsRules.ComposureMax); }
        private void EndReliefAlarm() { if (Bowel < 100) { InEndurance = false; IsOutOfControl = false; } }

        private void Awake() => posture = GetComponent<Posture>();

        /// <summary>Starts this player's needs for a new round.</summary>
        public void BeginRound(float random01)
        {
            transit = new Core.Bowel();
            replica = default;
            previousPosition = transform.position;
            sampleAfter = rushCooldown = speed = 0;
            fixtures = FindObjectsByType<Toilet>(FindObjectsSortMode.InstanceID);
            trail.Clear();
            wipeToilet = null; UnwipedPipe = null; unwipedStall = null;
            outside = Unwiped = Toileting = InEndurance = Vomiting = IsOutOfControl = false;
            ReleasedAmount = 0;
            lossTarget = nearby = null;
            Bowel = Urgency = Disgust = Comfort = comfortWindowRemaining = ComfortBoostRemaining = 0;
            Composure = NeedsRules.ComposureMax;
            HandsDirty = false;
            PaperRequired = 0;
            Ticking = true;
            RollNextStool();
        }

        public void StopRound() => Ticking = false;

        private void Update() => Advance(Time.deltaTime);

        internal void Advance(float dt)
        {
            if (!Ticking || !NeedsAuthority || Map.Match.Frozen) return;
            var player = GetComponent<Movement>();
            if (player == null) return;
            if (Time.time >= sampleAfter)
            {
                speed = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up).magnitude /
                    Mathf.Max(.1f, Time.time - sampleAfter + .15f);
                previousPosition = transform.position;
                sampleAfter = Time.time + .15f;
                nearby = null;
                float distance = 3f;
                inStall = StallDoor.Containing(player) != null;
                foreach (var toilet in fixtures)
                {
                    if (!toilet) continue;
                    float d = Vector3.Distance(transform.position, toilet.TargetCenter);
                    if (d > distance) continue;
                    if (toilet.Contains(player)) inStall = true;
                    if (toilet.IsAvailable) { distance = d; nearby = toilet; }
                }
                nearbyMess = false;
                foreach (var source in DirtField.Sources)
                    if (source is Mess mess && mess && (mess.Kind == MessKind.Dropping || mess.Kind == MessKind.Backflow ||
                        mess.Kind == MessKind.Accident || mess.Kind == MessKind.LooseStool) &&
                        (mess.transform.position - transform.position).sqrMagnitude < 9) { nearbyMess = true; break; }
            }
            var activity = player.IsCrouching || posture.IsSquatting ? Exertion.Crouch : speed > player.Speed ? Exertion.Run :
                speed > .1f ? Exertion.Walk : Exertion.Rest;
            var environment = new BowelContext(NextStoolKind, activity, nearbyMess, nearby != null, inStall,
                Mathf.Clamp(player.Profile.UrgencyRateScale * Map.MapRules.Current.NeedsRateScale, 0, 100));
            SampleTrail();
            transit.Advance(dt, environment);
            Urgency = Bowel = Mathf.Min(100, Transit.Urge);
            InEndurance = Transit.Pain;
            rushCooldown -= dt;
            if (Transit.Pain || Toileting) IsOutOfControl = false;
            else if (Transit.Slowed && nearby != null && !inStall && rushCooldown <= 0)
            {
                IsOutOfControl = true;
                lossTarget = nearby;
                lossControlElapsed = 0;
                rushCooldown = 8;
            }
            if (transit.Forced) TriggerAccident(MessKind.Accident);
            if (comfortWindowRemaining > 0) comfortWindowRemaining -= dt; else Comfort = 0;
            if (ComfortBoostRemaining > 0) ComfortBoostRemaining -= dt;
            if (!Vomiting && ComfortBoostRemaining > 0) AddComposure(3f * dt);
            if (Composure <= 0 && !Vomiting) { Vomiting = true; VomitProgress = 0; }
            if (Vomiting) TickVomit(dt);
            TickVision(dt);
            if (Unwiped && unwipedStall != null && !unwipedStall.Contains(GetComponent<Movement>())) LeaveUnwiped();
            if (Toileting && Bowel > 0)
            {
                if (GetComponent<Movement>().Pitch > 45f) AddComfort(dt / 100f);
                if (GetComponent<Movement>().LastInputMagnitude < .05f) AddComfort(.5f * dt / 100f);
            }
            if (IsOutOfControl) TickLossOfControl(dt);
            Comfort = Mathf.Clamp01(Comfort);
        }

        /// <summary>A finished toileting clears Urgency; outside a stall it also adds Disgust.</summary>
        public void CompleteToileting(bool insideStall)
        {
            if (!Ticking) return;
            Bowel = Urgency = 0;
            EndReliefAlarm();
            ComfortBoostRemaining = 15; Comfort = Mathf.Clamp01(Comfort + .1f);
            Disgust = NeedsRules.DisgustAfterToileting(Disgust, insideStall);
            if (insideStall) AddComfort(.1f);
            OnRelieved?.Invoke();
        }

        public void RollNextStool()
        {
            float urgency01 = (MatchContext.Versus || Map.MapRules.Current.Prison ? Bowel : Urgency) / NeedsRules.UrgencyMax;
            NextStoolKind = StoolRules.Roll(RoleRegistry.IsSaboteur(GetComponent<Movement>()), urgency01,
                IsOutOfControl || InEndurance, Comfort, UnityEngine.Random.value, Map.MapRules.Current.Prison ? Map.MapRules.Current.PrisonSettings.LooseBonus + (outside ? .4f : 0) : outside ? .4f : 0);
        }

        /// <summary>Peers show the authority's values.</summary>
        public void ApplyShared(float urgency, float disgust, bool unwiped = false, bool handsDirty = false, int paperRequired = 0)
        {
            Urgency = urgency;
            Disgust = disgust;
            Unwiped = unwiped;
            HandsDirty = handsDirty;
            PaperRequired = System.Math.Max(0, paperRequired);
            Bowel = urgency; Composure = Mathf.Clamp(NeedsRules.ComposureMax - disgust, 0, NeedsRules.ComposureMax);
        }
        public void ApplyVersusShared(float composure, bool endurance, bool vomiting, float vomitProgress, float comfortBoost, float comfort = 0, bool outOfControl = false)
        { Composure = composure; InEndurance = endurance; Vomiting = vomiting; VomitProgress = vomitProgress; ComfortBoostRemaining = comfortBoost; Comfort = comfort; IsOutOfControl = outOfControl; }

        private float comfortWindowRemaining, lossControlElapsed, twistTimer, twistDuration, twistAngle;
        private Toilet lossTarget;
        private readonly Dictionary<IDirtSource, float> seenDirt = new();
        private float visionElapsed;
        private static int NeedsBand(float value) => value >= 90 ? 3 : value >= 70 ? 2 : value >= 40 ? 1 : 0;
        public float CleaningSpeedMultiplier => InEndurance ? 1.4f : 1f;
        /// <summary>Walking speed with the trousers fully down. Provisional, for playtesting.</summary>
        internal const float TrousersDownSpeed = .5f;
        public MovementModifier GetModifier(Movement player)
        {
            float scale = Transit.Pain ? .15f : Transit.Slowed ? .6f : 1f;
            if (Toileting && NextStoolKind != StoolKind.Loose) scale *= .4f;
            if (player.TryGetComponent<PlayerAppearance>(out var appearance)) scale *= Mathf.Lerp(1, TrousersDownSpeed, appearance.PantsAmount);
            var author = StoolOutput.AuthorOf(player);
            foreach (var source in DirtField.Sources)
                if (source is Mess mess && mess && mess.Slows(author, player.transform.position))
                {
                    scale *= .55f;
                    break;
                }
            return new MovementModifier(scale, 0, false, false);
        }
        public bool AppliesTo(Movement player) => player == GetComponent<Movement>();
        public bool ModifyInput(Movement player, ref Vector2 input)
        {
            if (!NeedsAuthority && IsOutOfControl) lossTarget = Nearest(player);
            bool changed = false;
            if (IsOutOfControl && lossTarget != null)
            {
                Vector3 desired = Vector3.ProjectOnPlane(lossTarget.transform.position - player.transform.position, Vector3.up).normalized;
                Vector3 mixed = Vector3.Lerp(desired, player.transform.TransformDirection(new Vector3(input.x, 0, input.y)), NeedsRules.LossOfControlInputWeight).normalized;
                Vector3 local = player.transform.InverseTransformDirection(mixed); input = new Vector2(local.x, local.z); changed = true;
            }
            if (InEndurance)
            {
                twistTimer += Time.deltaTime;
                if (twistDuration <= 0 && twistTimer >= UnityEngine.Random.Range(2f, 4f)) { twistAngle = UnityEngine.Random.Range(-20f, 20f); twistDuration = .5f; twistTimer = 0; }
                if (twistDuration > 0) { twistDuration -= Time.deltaTime; float radians = twistAngle * Mathf.Deg2Rad; input = new Vector2(input.x * Mathf.Cos(radians) - input.y * Mathf.Sin(radians), input.x * Mathf.Sin(radians) + input.y * Mathf.Cos(radians)); changed = true; }
            }
            if (input.sqrMagnitude > 0)
            {
                var author = StoolOutput.AuthorOf(player);
                Vector3 direction = player.transform.TransformDirection(new Vector3(input.x, 0, input.y));
                foreach (var source in DirtField.Sources)
                {
                    if (source is not Mess mess || !mess || !mess.Excludes(author, player.transform.position)) continue;
                    Vector3 away = Vector3.ProjectOnPlane(player.transform.position - mess.transform.position, Vector3.up).normalized;
                    float toward = Vector3.Dot(direction, away);
                    if (toward >= 0) continue;
                    direction -= toward * away;
                    changed = true;
                }
                var local = player.transform.InverseTransformDirection(direction);
                input = new Vector2(local.x, local.z);
            }
            return changed;
        }
        private Toilet Nearest(Movement player)
        {
            if (fixtures.Length == 0) fixtures = FindObjectsByType<Toilet>(FindObjectsSortMode.InstanceID);
            Toilet result = null;
            float best = 3f;
            foreach (var candidate in fixtures)
            {
                if (!candidate || !candidate.IsAvailable) continue;
                float d = Vector3.Distance(player.transform.position, candidate.TargetCenter);
                if (d < best) { best = d; result = candidate; }
            }
            return result;
        }
        private void TickLossOfControl(float seconds)
        {
            lossControlElapsed += seconds;
            if (lossTarget && Vector3.Distance(transform.position, lossTarget.TargetCenter) >= 1.2f &&
                lossControlElapsed < 1.5f) return;
            IsOutOfControl = false;
            lossTarget = null;
        }
        private void TickVision(float seconds)
        {
            if (VisionSuppressedForTests) return;
            visionElapsed += seconds; if (visionElapsed < NeedsRules.VisionInterval) return; float interval = visionElapsed; visionElapsed = 0;
            var movement = GetComponent<Movement>(); if (movement == null) return;
            var sync = GetComponent<Network.DoorSync>(); if (sync != null && sync.IsSpawned && !sync.IsServer) return;
            float visibleWeight = 0; var visible = new HashSet<IDirtSource>();
            foreach (var source in DirtField.Sources)
            {
                if (source == null || source.DirtWeight <= 0) continue;
                Vector3 delta = source.DirtPosition - movement.ViewOrigin; float distance = delta.magnitude;
                if (distance > NeedsRules.VisionRadius) continue;
                Vector3 direction = delta / Mathf.Max(.001f, distance);
                if (Vector3.Dot(movement.ViewRotation * Vector3.forward, direction) < .55f) continue;
                if (Physics.Linecast(movement.ViewOrigin, source.DirtPosition, out var hit) && !hit.transform.IsChildOf(transform)) continue;
                visible.Add(source); visibleWeight += source.DirtWeight;
                seenDirt[source] = seenDirt.TryGetValue(source, out float age) ? age + interval : interval;
            }
            float loss = NeedsRules.VisionComposureLoss(visibleWeight, interval, false);
            foreach (var source in visible) if (seenDirt[source] > 5f) loss -= source.DirtWeight * NeedsRules.VisionRate * interval * .5f;
            float local = 0; foreach (var source in DirtField.Sources) if (source != null && source.DirtWeight > 0 && Vector3.Distance(transform.position, source.DirtPosition) <= NeedsRules.GroundMessRadius) local += source.DirtWeight;
            if (local > 0) loss += NeedsRules.GroundComposureRate * interval;
            if (visible.Count == 0 && local <= 0) AddComposure(interval); else AddDisgust(loss);
        }
        // A map with its own physics can consume an accident instead of creating a floor deposit.
        internal Func<StoolKind, bool> AccidentOutput { get; set; }
        private void TriggerAccident(MessKind kind)
        {
            if (kind != MessKind.Accident || transit.Releasing) return;
            var sync = GetComponent<Network.ToiletingSync>();
            if (sync && sync.IsSpawned) sync.Interrupt();
            else GetComponent<Input.PlayerInput>()?.AbortSquat();
            if (!Reserve()) return;
            var stool = NextStoolKind;
            var output = AccidentOutput;
            if (!Settle(output?.Invoke(stool) ?? true)) return;
            if (output == null) StoolOutput.Floor(GetComponent<Movement>(), transform.position, stool);
            MarkUnwiped(null);
            SetPaperRequired(4);
            OnAccident?.Invoke(kind);
        }
        private void TickVomit(float seconds)
        {
            VomitProgress += seconds * (1f + Mathf.Min(2f, .5f * DirtField.Local(transform.position)));
            if (VomitProgress < 8f) return;
            Vomiting = false; VomitProgress = 0; Composure = 50.1f; OnVomit?.Invoke();
            MessSinkRegistry.Current?.AddMess(MessKind.Vomit, transform.position, -1, GetComponent<Movement>());
            foreach (var player in FindObjectsByType<Movement>(FindObjectsSortMode.None)) if (player != GetComponent<Movement>() && Vector3.Distance(player.transform.position, transform.position) <= 1.5f) BodyEvents.Splash(player, BodyEvents.SplashKind.Vomit);
        }
        private void OnEnable() { MovementEffectRegistry.Register(this); BodyEvents.Splashed += OnSplash; BodyEvents.Knocked += OnKnock; }
        private void OnDisable() { BodyEvents.Splashed -= OnSplash; BodyEvents.Knocked -= OnKnock; MovementEffectRegistry.Unregister(this); }
        private void OnSplash(Movement target, BodyEvents.SplashKind kind) { if (target != GetComponent<Movement>()) return; AddDisgust(kind == BodyEvents.SplashKind.OwnRebound ? 15 : 35); }
        private void OnKnock(Movement target) { if (target == GetComponent<Movement>()) Comfort = Mathf.Clamp01(Comfort - .02f); }
    }

    /// <summary>Shared tool-speed hook for sabotage and cleaning tools.</summary>
    public static class ToolSpeed
    {
        public static float Multiplier(Movement player) => player != null && player.GetComponent<PlayerNeeds>()?.InEndurance == true ? 1.4f : 1f;
    }
}
