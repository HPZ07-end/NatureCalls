using NatureCalls.Network;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    // Only the local view plays sounds. The existing round remains authoritative.
    // CameraController refreshes the eye at -20, before Cinemachine reads it.
    [DefaultExecutionOrder(-10)]
    public sealed class SpaceAudio : MonoBehaviour
    {
        internal enum Phase { Quiet, Warning, Radiation, Impact }
        internal Phase Current { get; private set; }
        private SpacePracticeRound practice;
        private Playground world;
        private SpaceWallRepair[] walls;
        private SpaceWallRepair breach;
        private AudioSource eventLoop, leak, effects, thruster;
        private AudioSource brushMotor, vacuum, charge, hammer, feedback;
        private AudioClip grip, slurp, strike;
        private AudioSource recovery;
        internal void Recovery(bool play)
        {
            if (play && recovery.clip) recovery.Play();
            else recovery.Stop();
        }

        private AudioClip padConnect, padReady, padMiss;
        internal AudioClip LastPadCue { get; private set; }

        internal void StartMonitor()
        {
            if (padConnect) feedback.PlayOneShot(padConnect, .19f);
        }

        internal void PadFeedback(bool connected, bool ready)
        {
            LastPadCue = !connected ? padMiss : ready ? padReady : padConnect;
            if (LastPadCue) feedback.PlayOneShot(LastPadCue, .32f);
        }

        private AudioClip transit;
        private int lastPlacement;
        internal int TransitCount { get; private set; }
        internal int PlacementCount { get; private set; }
        internal int DoorCount { get; private set; }
        private readonly System.Collections.Generic.List<DoorSound> doors = new();

        private sealed class DoorSound
        {
            public InteractableComponent Target;
            public AudioSource Source;
            public AudioClip Open, Close;
            public bool WasOpen;
        }

        private void WatchDoors<T>(string family) where T : InteractableComponent
        {
            var open = Load("Generated/" + family + "Open");
            var close = Load("Generated/" + family + "Close");
            foreach (var target in FindObjectsByType<T>(FindObjectsSortMode.None))
                doors.Add(new DoorSound { Target = target, Source = Source(family, false, true), Open = open, Close = close });
        }

        private void UpdateDoors()
        {
            foreach (var door in doors)
            {
                if (!door.Target) continue;
                bool open = door.Target is Door panel ? panel.IsOpen : ((HingedContainer)door.Target).IsOpen;
                if (initialized && open != door.WasOpen)
                {
                    door.Source.transform.position = door.Target.AimPoint;
                    door.Source.PlayOneShot(open ? door.Open : door.Close, .46f);
                    DoorCount++;
                }
                door.WasOpen = open;
            }
        }

        private Item held;
        private bool gripping;
        private int lastSuction, lastStrike;
        internal int GripCount { get; private set; }
        internal int StrikeCount { get; private set; }
        internal int SlurpCount { get; private set; }
        private float thrust;
        private float thrustTime;
        private AudioClip maneuverVoice, radiationVoice, meteorVoice, burn, splat;
        private AudioSource pulse, breathing;
        private AudioClip lowAir;
        private bool warned;
        internal const float AirWarning = 30f, CriticalAir = 15f;
        internal static bool WarnAir(float air, bool busy, ref bool warned)
        {
            if (air >= 35f) warned = false;
            if (busy || warned || air >= AirWarning) return false;
            warned = true;
            return true;
        }

        private AudioSource announcement, splashes;
        private bool maneuverPending, voiceDue, burning;
        private float nextSplat;
        internal static void Splat(Vector3 point)
        {
            var audio = FindFirstObjectByType<SpaceAudio>();
            if (!audio || !audio.isActiveAndEnabled || !audio.splat || Time.time < audio.nextSplat) return;
            audio.splashes.transform.position = point;
            audio.splashes.PlayOneShot(audio.splat, .68f);
            audio.nextSplat = Time.time + .1f;
        }

        private AudioClip alarm, storm, impact, rumble, tear, clear;
        private bool initialized;
        private SpaceEventEffects visuals;

        private AudioSource Source(string label, bool loop, bool spatial = false)
        {
            var node = new GameObject("Space audio " + label);
            node.transform.SetParent(transform, false);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 14;
            return source;
        }

        private static AudioClip Load(string path) => Resources.Load<AudioClip>("Audio/Space/" + path);

        private static AudioClip BrushLoop()
        {
            const int rate = 24000;
            var samples = new float[rate];
            var random = new System.Random(314);
            float smooth = 0;
            for (int i = 0; i < rate; i++)
            {
                float phase = 2 * Mathf.PI * i / rate;
                float noise = (float)random.NextDouble() * 2 - 1;
                smooth += (noise - smooth) * .32f;
                float rub = .55f + .35f * Mathf.Sin(4 * phase) + .1f * Mathf.Sin(13 * phase);
                float edge = Mathf.Clamp01(Mathf.Min(i, rate-1-i) / 180f);
                samples[i] = edge * (.13f * Mathf.Sin(142 * phase) + .055f * Mathf.Sin(284 * phase)
                    + rub * (.8f * smooth + .15f * noise));
            }
            var clip = AudioClip.Create("Rotary brush", rate, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (brushMotor && brushMotor.clip) Destroy(brushMotor.clip);
        }

        private void Awake()
        {
            world = GetComponent<Playground>();
            visuals = gameObject.AddComponent<SpaceEventEffects>();
            practice = GetComponent<SpacePracticeRound>();
            walls = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None);
            brushMotor = Source("brush", true);
            brushMotor.clip = BrushLoop();
            brushMotor.volume = 0;
            vacuum = Source("vacuum", true);
            vacuum.clip = Load("Generated/Vacuum");
            vacuum.volume = 0;
            charge = Source("charge", true);
            charge.clip = Load("Generated/Charge");
            charge.volume = 0;
            hammer = Source("hammer", false, true);
            feedback = Source("feedback", false);
            WatchDoors<Door>("Airlock");
            WatchDoors<HingedContainer>("Locker");
            recovery = Source("recovery", false);
            recovery.clip = Load("Generated/RescueRecovery");
            recovery.volume = .37f;
            padConnect = Load("Generated/PadConnect");
            padReady = Load("Generated/PadReady");
            padMiss = Load("Generated/PadMiss");
            transit = Load("Generated/Transit");
            grip = Load("Generated/GripPop");
            slurp = Load("Generated/Slurp");
            strike = Load("Generated/HammerStrike");
            thruster = Source("thruster", true);
            thruster.clip = Load("Generated/Thruster");
            thruster.volume = 0;
            eventLoop = Source("event", true);
            leak = Source("leak", true, true);
            leak.clip = Load("Generated/AirLeak");
            leak.volume = .32f;
            effects = Source("effects", false);
            pulse = Source("heartbeat", true);
            breathing = Source("breathing", true);
            pulse.volume = breathing.volume = 0;
            pulse.clip = Load("Generated/Heartbeat");
            breathing.clip = Load("Generated/Breath");
            lowAir = Load("Generated/LowAir");
            announcement = Source("announcement", false);
            splashes = Source("splashes", false, true);
            maneuverVoice = Load("Generated/Maneuver");
            radiationVoice = Load("Generated/Radiation");
            meteorVoice = Load("Generated/Meteor");
            splat = Load("Generated/Splat");
            burn = Load("Generated/Burn");
            alarm = Load("Generated/WarningAlarm");
            storm = Load("Generated/RadiationStorm");
            impact = Load("Generated/MeteorImpact");
            rumble = Load("Generated/MetalRumble");
            tear = Load("Generated/HullBreach");
            clear = Load("Generated/AllClear");
        }

        private void SetLoop()
        {
            eventLoop.Stop();
            bool warning = Current == Phase.Warning;
            if (!warning && Current != Phase.Radiation) return;
            eventLoop.clip = warning ? alarm : storm;
            eventLoop.volume = warning ? .075f : .22f;
            if (eventLoop.clip) eventLoop.Play();
        }

        private void UpdateThrust(Player.Movement pilot)
        {
            bool active = pilot && pilot.Controlled && !pilot.Immobile &&
                pilot.TryGetComponent<NatureCalls.Input.PlayerInput>(out var input) && input.enabled && input.Thrusting;
            float dt = Time.deltaTime;
            bool starting = active && thrust == 0;
            thrust = Mathf.MoveTowards(thrust, active ? 1f : 0f, dt / (active ? .12f : .25f));
            if (thrust <= 0)
            {
                if (thruster.volume > 0) thruster.Stop();
                thruster.volume = 0;
                thrustTime = 0;
                return;
            }
            if (starting && thruster.clip) thruster.Play();
            thrustTime += dt;
            float blend = Mathf.SmoothStep(0, 1, thrust);
            thruster.pitch = .91f + .09f * blend + .012f * Mathf.Sin(5.2f * thrustTime);
            thruster.volume = blend * (.26f + .12f * Mathf.Exp(-9 * thrustTime));
            if (!pilot || !world.Camera || world.Camera.Target != pilot || !world.Camera.Eye) return;
            // Only rotate the rendered eye. Movement.ViewRay and the network pose stay unchanged.
            float t = Time.time;
            float roll = .32f * Mathf.Sin(4.1f * t) + .12f * Mathf.Sin(8.7f * t);
            float pitch = .095f * Mathf.Sin(6.2f * t) + .035f * Mathf.Sin(19.3f * t);
            float yaw = .055f * Mathf.Sin(5.3f * t + 1.2f);
            world.Camera.Eye.rotation *= Quaternion.Euler(pitch * blend, yaw * blend, roll * blend);
        }

        private static void Fade(AudioSource source, float volume)
        {
            if (volume > 0 && source.volume == 0) source.Play();
            float previous = source.volume;
            source.volume = Mathf.MoveTowards(previous, volume, Time.deltaTime * 1.8f);
            if (previous > 0 && source.volume == 0) source.Stop();
        }

        private void Tools(Movement pilot, SpaceWallRepair wall, float oxygen)
        {
            var input = pilot.GetComponent<NatureCalls.Input.PlayerInput>();
            var flight = pilot.GetComponent<SpaceHandrailFlight>();
            var needs = pilot.GetComponent<SpacePracticeNeeds>();
            bool active = input && input.enabled && !pilot.Immobile && input.Rescue == null;
            bool attached = flight && flight.Holding;
            var item = input ? input.HeldItem : null;
            if (active && (attached && !gripping || item != held && (item is SpaceRepairItem || item is SpaceAED)))
            {
                feedback.PlayOneShot(grip, .43f);
                GripCount++;
            }
            if (input && input.SpacePlacements != lastPlacement)
            {
                lastPlacement = input.SpacePlacements;
                feedback.PlayOneShot(grip, .43f);
                PlacementCount++;
            }
            if (input && input.SpaceTransits != TransitCount)
            {
                TransitCount = input.SpaceTransits;
                feedback.PlayOneShot(transit, .34f);
            }
            held = item;
            gripping = attached;

            Fade(brushMotor, active && item is SpaceBrush brush && brush.Brushing ? .31f : 0);
            Fade(vacuum, active && input.UsingVacuum && item is SpaceVacuum ? .21f : 0);
            if (needs && needs.SuctionCount != lastSuction)
            {
                lastSuction = needs.SuctionCount;
                feedback.PlayOneShot(slurp, .38f);
                SlurpCount++;
            }
            float power = attached ? flight.Charge : input && input.SpaceThrowCharging ? input.SpaceThrowCharge : 0;
            charge.pitch = .86f + power * 1.35f;
            Fade(charge, active && power > 0 ? .08f + .075f * power : 0);

            // Two strokes per corner. Network observers follow replicated repair progress.
            float progress = wall && wall.PlateAligned && wall.Hammer.PickedUpBy ?
                (practice ? input.SpaceRepairProgress : wall.Progress) : 0;
            int beat = Mathf.Clamp(Mathf.FloorToInt(progress * 8 + .5f), 0, 8);
            if (beat > lastStrike)
            {
                var point = visuals.Strike(wall, (beat - 1) / 2);
                hammer.transform.position = point;
                hammer.pitch = .94f + .04f * (beat % 4);
                hammer.PlayOneShot(strike, .56f);
                StrikeCount++;
            }
            lastStrike = beat;
            visuals.ProcessOxygen(oxygen);
        }

        internal static float Distress(float health) =>
            health > 0 ? Mathf.InverseLerp(40f, 0f, health) : 0f;

        private void LateUpdate()
        {
            var shared = Facilities.Current;
            if (!practice && (!shared || !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining < 0)) return;
            if (practice ? practice.Result.Ended : shared.Result.Ended)
            {
                enabled = false;
                return;
            }
            var pilot = practice ? world.OfflinePlayer : world.Camera?.Target;
            UpdateThrust(pilot);
            if (!pilot) return;
            Phase next = Phase.Quiet;
            if (practice)
            {
                if (practice.Radiation == SpacePracticeRound.RadiationStage.Warning ||
                    practice.Meteor == SpacePracticeRound.MeteorStage.Warning) next = Phase.Warning;
                else if (practice.Radiation == SpacePracticeRound.RadiationStage.Storm) next = Phase.Radiation;
                else if (practice.Meteor == SpacePracticeRound.MeteorStage.Impact) next = Phase.Impact;
            }
            else if (shared.CurrentHazard != Facilities.Hazard.None)
                next = shared.Warning ? Phase.Warning : shared.CurrentHazard == Facilities.Hazard.Meteor ? Phase.Impact : Phase.Radiation;

            var maneuver = !practice && !shared.HasSpacePower ? default : SpaceManeuver.At(practice ? practice.Remaining : LobbyRoom.Current.RoundRemaining);
            if (maneuver.Pending && !maneuverPending && !maneuver.VoiceDue && next == Phase.Quiet)
                Audio.GameAudio.Play(Audio.Sound.Tick);
            if (maneuver.VoiceDue && !voiceDue && next == Phase.Quiet)
            {
                announcement.Stop();
                announcement.PlayOneShot(maneuverVoice);
            }
            voiceDue = maneuver.VoiceDue;
            maneuverPending = maneuver.Pending;
            if (maneuver.Active && !burning) effects.PlayOneShot(burn, .75f);
            burning = maneuver.Active;
            if (burning && world.Camera && world.Camera.Eye)
            {
                float shake = Mathf.Min(1f, maneuver.Elapsed * 6f, (3f - maneuver.Elapsed) * 4f);
                world.Camera.Eye.rotation *= Quaternion.Euler(.16f * Mathf.Sin(Time.time * 47f) * shake,
                    0, .45f * Mathf.Sin(Time.time * 31f) * shake);
            }
            if (next == Phase.Warning && Current != next)
            {
                bool meteor = practice ? practice.Meteor == SpacePracticeRound.MeteorStage.Warning :
                    shared.CurrentHazard == Facilities.Hazard.Meteor;
                announcement.Stop();
                announcement.PlayOneShot(meteor ? meteorVoice : radiationVoice);
            }
            bool sheltered = practice ? practice.IsSheltered(pilot) : SpacePracticeRound.IsSheltered(pilot, shared.ShelterDoor);
            effects.volume = sheltered ? .48f : 1f;
            if (next != Current)
            {
                var previous = Current;
                Current = next;
                SetLoop();
                if (initialized && next == Phase.Impact)
                {
                    effects.PlayOneShot(impact, .8f);
                    effects.PlayOneShot(rumble, .29f);
                }
                if (previous == Phase.Radiation && next == Phase.Quiet) effects.PlayOneShot(clear, .35f);
            }
            if (next == Phase.Radiation)
                eventLoop.volume = .22f * (sheltered ? .28f : 1f);

            SpaceWallRepair active = null;
            foreach (var wall in walls)
                if (wall && wall.Leaking) { active = wall; break; }
            if (active != breach)
            {
                leak.Stop();
                breach = active;
                if (breach)
                {
                    leak.transform.position = breach.AimPoint;
                    if (leak.clip) leak.Play();
                    if (initialized) effects.PlayOneShot(tear, .55f);
                }
                else if (initialized) effects.PlayOneShot(clear, .3f);
            }
            UpdateDoors();
            Tools(pilot, breach, practice ? practice.OxygenProcessRemaining : shared.SpaceProcessing);
            float health = practice ? pilot.GetComponent<SpacePracticeNeeds>()?.Health ?? 0f
                                    : pilot.GetComponent<NeedsSync>()?.SpaceHealth ?? 0f;
            float air = practice ? practice.Air : LobbyRoom.Current.SpaceAir;
            bool critical = health > 0 && health < 20;
            float distress = Distress(health);
            float urgency = Mathf.InverseLerp(.5f, 1f, distress);
            pulse.pitch = Mathf.Lerp(1.1f, 1.95f, distress);
            breathing.pitch = Mathf.Lerp(1f, 1.18f, urgency);
            float mix = announcement.isPlaying ? .65f : 1f;
            Fade(pulse, distress > 0 ? mix * Mathf.Lerp(.32f, .65f, distress) : 0);
            Fade(breathing, critical ? mix * Mathf.Lerp(.3f, .46f, urgency) : 0);
            bool busy = next != Phase.Quiet || maneuver.Pending || maneuver.Active || announcement.isPlaying;
            if (WarnAir(air, busy, ref warned)) announcement.PlayOneShot(lowAir);
            // Heartbeat.wav repeats a double beat every second. Follow its playback
            // position so changing pitch cannot move the edge pulse off the beat.
            visuals.HealthEdge = critical ? SpaceEventEffects.EdgeStrength(urgency, pulse.time) : 0;
            visuals.CriticalAir = air < CriticalAir;
            visuals.Present(next, sheltered, breach, world.Camera.Eye);
            initialized = true;
        }

        private void OnDisable()
        {
            foreach (var door in doors) if (door.Source) door.Source.Stop();
            if (visuals) visuals.enabled = false;
            if (pulse) pulse.Stop();
            if (breathing) breathing.Stop();
            if (announcement) announcement.Stop();
            if (splashes) splashes.Stop();
            if (brushMotor) brushMotor.Stop();
            if (vacuum) vacuum.Stop();
            if (charge) charge.Stop();
            if (feedback) feedback.Stop();
            if (recovery) recovery.Stop();
            if (hammer) hammer.Stop();
            if (thruster) thruster.Stop();
            if (eventLoop) eventLoop.Stop();
            if (effects) effects.Stop();
            if (leak) leak.Stop();
        }
    }
}
