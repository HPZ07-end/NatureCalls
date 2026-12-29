using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unity.Cinemachine;
using NatureCalls.Player;

namespace NatureCalls.Camera
{
    [DefaultExecutionOrder(-20)]
    public sealed class CameraController : MonoBehaviour
    {
        public const int LocalBodyLayer = 30;
        public UnityEngine.Camera Output;
        public CinemachineBrain Brain;
        public CinemachineCamera FirstPerson;
        public CinemachineCamera ThirdPerson;
        public Transform Eye;
        public Transform Shoulder;
        [Range(1, 2.1f)] public float EyeHeight = 1.65f;
        [Range(.5f, 5)] public float ThirdPersonDistance = 1.6f;
        [Range(.3f, 3)] public float ThirdPersonHeight = .8f;
        [Range(10, 70)] public float ThirdPersonPitch = 50;
        [Range(-2, 2)] public float ShoulderOffset = 0;
        // Seated on a toilet the stall is too narrow for the camera behind: look down from above instead.
        [Range(1, 4)] public float SeatedDistance = 1.9f;
        [Range(60, 89)] public float SeatedPitch = 80;
        [Range(.05f, 2)] public float TransitionDuration = .65f;
        public LayerMask CameraCollisionLayers = 1;
        [Range(.05f, .4f)] public float CameraRadius = .15f;
        public Movement Target { get; private set; }
        /// <summary>Toileting look-down (0–1, set by Input/ToiletGaze): the seated view bows over <see cref="GazePoint"/>.</summary>
        public float Gaze { get; set; }
        public Vector3 GazePoint { get; set; }
        private Posture posture;
        private Input.PlayerInput localInput;
        private float crouch;
        private float overview, overviewVelocity;
        private const float OverviewTilt = 57, ChaseTilt = 27;
        private float tilt = OverviewTilt;
        private bool bodyVisible;
        private readonly RaycastHit[] cameraHits = new RaycastHit[32];
        private float clearFraction = 1f;
        private Renderer[] body;
        private Dictionary<GameObject, int> originalBodyLayers;
        private int outputCullingMask;
        private CinemachineThirdPersonFollow follow;

        private void Awake()
        {
            outputCullingMask = Output.cullingMask;
            follow = ThirdPerson.GetComponent<CinemachineThirdPersonFollow>();
            Unbind();
        }
        public void Bind(Movement target)
        {
            Unbind();
            Target = target;
            posture = target.GetComponent<Posture>();
            localInput = target.GetComponent<Input.PlayerInput>();
            if (localInput != null) localInput.LobbyCamera = gameObject.scene.path == Map.Match.DressingRoomScenePath;
            crouch = posture.IsSquatting ? 1 : 0;
            overview = overviewVelocity = 0;
            clearFraction = 1f;
            bodyVisible = false;
            // Register both variants so switching the mirror preview preserves first-person hiding.
            var arms = target.GetComponent<PlayerAppearance>()?.Arms;
            body = target.Body.GetComponentsInChildren<Renderer>(true).Where(renderer => renderer != arms).ToArray();
            originalBodyLayers = body.Select(renderer => renderer.gameObject).Distinct()
                .ToDictionary(item => item, item => item.layer);
            foreach (var item in originalBodyLayers.Keys) item.layer = LocalBodyLayer;
            Eye.SetPositionAndRotation(target.transform.position + Vector3.up * EyeHeight, target.ViewRotation);
            FirstPerson.gameObject.SetActive(true);
            ThirdPerson.gameObject.SetActive(true);
            Brain.enabled = true;
            Output.enabled = true; // Map3's scene saved this camera disabled, so Player builds rendered nothing
            posture.Changed += SetPosture;
            SetPosture(posture.State);
            UpdateTargets();
        }
        public void Unbind()
        {
            if (posture != null) posture.Changed -= SetPosture;
            if (body != null) foreach (var renderer in body) if (renderer != null) renderer.forceRenderingOff = false;
            if (originalBodyLayers != null)
                foreach (var pair in originalBodyLayers) if (pair.Key != null) pair.Key.layer = pair.Value;
            Output.cullingMask = outputCullingMask;
            Target = null; posture = null; body = null;
            if (localInput != null) localInput.LobbyCamera = false;
            localInput = null;
            originalBodyLayers = null;
            FirstPerson.gameObject.SetActive(false);
            ThirdPerson.gameObject.SetActive(false);
            Brain.enabled = false;
            Output.transform.position = new Vector3(5, 6, -5);
            Output.transform.LookAt(new Vector3(0, .5f, 3));
        }
        private void OnDestroy() { if (posture != null) posture.Changed -= SetPosture; }
        private void SetPosture(PostureState state)
        {
            // First person throughout, including squatting and toileting aim (the player aims by feel, looking
            // down past their own legs). The third-person rig stays as a lower-priority fallback.
            FirstPerson.Priority = 20;
            ThirdPerson.Priority = 10;
        }
        private void LateUpdate()
        {
            if (Target == null) return;
            SetPosture(posture.State);
            UpdateTargets();
            // Hide only from the local first-person output. Mirror cameras still render this layer.
            // Keep the bowl visible when looking down.

            if (overview > .55f) bodyVisible = true;
            else if (overview < .35f) bodyVisible = false;
            bool hidden = UseOverview ? !bodyVisible : !posture.IsSquatting || Gaze > .3f;
            Output.cullingMask = hidden ? outputCullingMask & ~(1 << LocalBodyLayer) : outputCullingMask;
        }
        // Simple aiming owns the close-up view until the player stands up.
        private bool UseOverview => localInput != null && (localInput.LobbyCamera || Map.MapRules.Current.OverviewCamera) &&
            (Map.MapRules.Current.Full || !localInput.IsToileting && (!posture.IsSquatting || Target.IsCrouching));
        public void UpdateTargets()
        {
            if (Target == null) return;
            Brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, TransitionDuration);
            // The seated eye is inside the avatar. Discard the standing pullback and
            // resume from first person when standing, even after looking straight down.
            if (Map.MapRules.Current.Prison && posture.IsResting)
                overview = overviewVelocity = crouch = 0;
            if (UseOverview && (Target.IsCrawling || Target.IsTraversing))
            {
                overview=overviewVelocity=crouch=0;
                Eye.SetPositionAndRotation(Target.ViewOrigin,Target.ViewRotation);
            }
            else if (UseOverview && !posture.IsResting)
            {
                crouch = Mathf.MoveTowards(crouch, posture.IsSquatting ? 1 : 0, Time.deltaTime / .28f);
                var eye = Target.transform.position + Vector3.up * (Mathf.Lerp(EyeHeight, 1.05f, Mathf.SmoothStep(0, 1, crouch)) - (Target.GetComponent<Gait>()?.FallAmount ?? 0) * .95f);
                bool manual = localInput.WheelZoom;
                // Out of control you see yourself from behind, wherever the wheel was.
                bool driven = Target.TryGetComponent<Spray>(out var spray) && spray.OutOfHands;
                tilt = Mathf.MoveTowards(tilt, driven ? ChaseTilt : OverviewTilt, (overview < .05f ? 1000 : 90) * Time.deltaTime);
                float requested = driven ? 1 : manual ? localInput.CameraZoom :
                    Mathf.SmoothStep(0, 1, Mathf.InverseLerp(40, 70, Target.Pitch));
                overview = Mathf.SmoothDamp(overview, requested, ref overviewVelocity, .18f,
                    Mathf.Infinity, Mathf.Min(Time.unscaledDeltaTime, .05f));
                // Keep horizontal heading and roll fixed as looking down reveals the body from above and behind.
                float pitch = Target.Pitch <= 35 ? Target.Pitch : 35 + 30 * (1 - Mathf.Exp(-(Target.Pitch - 35) / 30));
                // Palace pullback follows body yaw only. Mouse pitch cannot translate the rig.
                if (manual) pitch = Mathf.Lerp(Target.Pitch, tilt, overview);
                var rotation = Quaternion.Euler(pitch, Target.transform.eulerAngles.y, -(Target.GetComponent<Gait>()?.Lean ?? 0) * 4);
                var center = Target.transform.position + Vector3.up * Mathf.Lerp(.72f, .48f, crouch);
                var orbit = manual ? Quaternion.Euler(tilt, Target.transform.eulerAngles.y, 0) : rotation;
                var overviewPosition = center - orbit * Vector3.forward * Mathf.Lerp(2.8f, 2.3f, crouch);
                var desired = Vector3.Lerp(eye, overviewPosition, overview);
                var offset = desired - eye;
                // The overview moves the first-person rig, bypassing ThirdPersonFollow's obstacle filter.
                // Sweep the entire pullback, even during the blend or after a sudden turn.
                float limit = ClearFraction(eye, offset);
                clearFraction = Mathf.Min(limit, Mathf.MoveTowards(clearFraction, 1f, 3f * Time.unscaledDeltaTime));
                var position = eye + offset * clearFraction;
                if (clearFraction < 1f)
                {
                    // Keep height where possible at a wall, and tilt down to keep the body in frame.
                    var rise = Vector3.up * Mathf.Max(0, desired.y - position.y);
                    var raised = position + rise * ClearFraction(position, rise);
                    position = eye + (raised - eye) * ClearFraction(eye, raised - eye);
                    float back = Vector3.Dot(eye - position, Target.transform.forward);
                    float down = Mathf.Atan2(position.y - center.y, Mathf.Max(.01f, back)) * Mathf.Rad2Deg;
                    rotation = Quaternion.Euler(Mathf.Lerp(pitch, Mathf.Min(86, down), overview),
                        Target.transform.eulerAngles.y, -(Target.GetComponent<Gait>()?.Lean ?? 0) * 4);
                }
                if (driven && spray.Phase == SprayPhase.Spraying)
                    position += rotation * new Vector3(Mathf.Sin(Time.time * 47), Mathf.Sin(Time.time * 39 + 1)) * .012f;
                Eye.SetPositionAndRotation(position, rotation);
            }
            else if (posture.IsSquatting && Gaze > 0) // seated on a toilet or squatting on the floor: same look-down
            {
                // Seated look-down: from just in front of the head, turn toward the bowl under the body.
                // Lean forward over the knees and look down between the legs at the buttocks.
                var head = Target.transform.position + Vector3.up * (1.05f - .1f * Gaze) + Target.transform.forward * (.12f + .14f * Gaze);
                var down = Quaternion.LookRotation(GazePoint - head, Target.transform.forward);
                Eye.SetPositionAndRotation(head, Quaternion.Slerp(Target.ViewRotation, down, Mathf.SmoothStep(0, 1, Gaze)));
            }
            else if (posture.IsSquatting)
                Eye.SetPositionAndRotation(Target.transform.position + Vector3.up * 1.05f, Target.ViewRotation);
            else
            {
                var eye = posture.IsResting ? Target.ViewOrigin : Target.transform.position + Vector3.up * (Target.IsCrawling ? Target.ViewOrigin.y-Target.transform.position.y : EyeHeight);
                Eye.SetPositionAndRotation(eye, Target.ViewRotation);
            }
            if (localInput) localInput.Rescue?.Focus(Eye);
            bool seated = Target.Aiming || (posture.IsSquatting && Target.Seat != null);
            if (posture.IsSquatting || Target.Aiming)
                Shoulder.SetPositionAndRotation(Target.transform.position + Vector3.up * ThirdPersonHeight,
                    Quaternion.Euler(seated ? SeatedPitch : ThirdPersonPitch, Target.transform.eulerAngles.y, 0));
            follow.CameraDistance = seated ? SeatedDistance : ThirdPersonDistance;
            if (seated && Gaze > 0)
            {
                // Head bowed between the knees: from just above the body, straight down at the landing point.
                var head = Target.transform.position + Vector3.up * 1.05f + Target.transform.forward * .12f;
                var down = Quaternion.LookRotation(GazePoint - head, Target.transform.forward);
                Shoulder.SetPositionAndRotation(Vector3.Lerp(Shoulder.position, head, Gaze), Quaternion.Slerp(Shoulder.rotation, down, Gaze));
                follow.CameraDistance = Mathf.Lerp(SeatedDistance, .02f, Gaze);
            }
            follow.ShoulderOffset = new Vector3(ShoulderOffset, 0, 0);
            follow.VerticalArmLength = 0;
            follow.CameraSide = 1;
            follow.Damping = Vector3.zero;
            follow.AvoidObstacles = new CinemachineThirdPersonFollow.ObstacleSettings
            {
                Enabled = true, CollisionFilter = CameraCollisionLayers, CameraRadius = CameraRadius,
                IgnoreTag = "", DampingIntoCollision = 0, DampingFromCollision = .25f
            };
        }

        private float ClearFraction(Vector3 origin, Vector3 offset)
        {
            float length = offset.magnitude;
            if (length < .001f) return 1f;
            float halfHeight = Output.nearClipPlane * Mathf.Tan(Output.fieldOfView * Mathf.Deg2Rad * .5f);
            float radius = Mathf.Max(CameraRadius, halfHeight * Mathf.Sqrt(1 + Output.aspect * Output.aspect));
            int count = Physics.SphereCastNonAlloc(origin, radius, offset / length, cameraHits, length,
                CameraCollisionLayers, QueryTriggerInteraction.Ignore);
            var hits = count == cameraHits.Length
                ? Physics.SphereCastAll(origin, radius, offset / length, length, CameraCollisionLayers, QueryTriggerInteraction.Ignore)
                : cameraHits;
            if (hits != cameraHits) count = hits.Length;
            float allowed = length;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider.transform.IsChildOf(Target.transform)) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0, hit.distance - .015f));
            }
            // A sweep can miss a wall already touching the starting sphere.
            count = Physics.RaycastNonAlloc(origin, offset / length, cameraHits, allowed,
                CameraCollisionLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = cameraHits[i];
                if (!hit.collider.transform.IsChildOf(Target.transform))
                    allowed = Mathf.Min(allowed, Mathf.Max(0, hit.distance - radius - .015f));
            }
            return allowed / length;
        }
    }
}
