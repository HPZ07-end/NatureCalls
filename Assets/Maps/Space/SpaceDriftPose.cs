using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Local space-prototype presentation only; movement and collisions remain authoritative.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class SpaceDriftPose : MonoBehaviour
    {
        private Movement movement;
        private PlayerAppearance appearance;
        private Transform body, chest, leftArm, rightArm;
        private Quaternion bodyRest, chestRest, leftArmRest, rightArmRest;
        private Vector3 previousPosition;
        private Vector3 bodyOffset;
        private Vector2 lean;
        private bool chestApplied;
        private bool armsApplied;
        private float strokePhase, strokeBlend;
        private float incapacitatedBlend;
#if UNITY_EDITOR
        public Vector3 DebugBodyUp { get; private set; }
        public Vector3 DebugHeadOffset { get; private set; }
        public Vector3 DebugFootOffset { get; private set; }
        public float DebugStroke { get; private set; }
#endif

        private void Awake()
        {
            movement = GetComponent<Movement>();
            appearance = GetComponent<PlayerAppearance>();
            body = movement.Body;
            if (body != null) bodyRest = body.localRotation;
            previousPosition = transform.position;
        }

        // Restore the unmodified pose before the Animator evaluates the next frame.
        private void Update()
        {
            RestoreArms();
            RestoreChest();
            RestoreBody();
        }

        private void LateUpdate()
        {
            var delta = transform.position - previousPosition;
            previousPosition = transform.position;
            float dt = Time.deltaTime;
            var local = dt > 0 && delta.sqrMagnitude < .25f ? transform.InverseTransformDirection(delta / dt) : Vector3.zero;
            var target = movement.Controlled && !movement.IsTraversing ? Vector2.ClampMagnitude(new Vector2(local.x, local.z) / Mathf.Max(.1f, movement.Speed), 1f) : Vector2.zero;
            lean = Vector2.Lerp(lean, target, 1f - Mathf.Exp(-5f * dt));
            if (body == null) return;
            var animator = appearance != null ? appearance.ActiveAnimator : null;
            var head = PlayerAppearance.FindBone(animator, HumanBodyBones.Head);
            var fallbackAnchor = body.InverseTransformPoint(transform.position + Vector3.up * Movement.StandingEyeHeight);
            var anchorBefore = head != null ? head.position : body.TransformPoint(fallbackAnchor);
            var bodyBefore = body.localPosition;
            bool incapacitated = GetComponent<SpacePracticeNeeds>()?.Incapacitated == true;
            incapacitatedBlend = Mathf.MoveTowards(incapacitatedBlend, incapacitated ? 1f : 0f, dt * .8f);
            if (body != null) body.localRotation = bodyRest * Quaternion.Euler(lean.y * 9f + incapacitatedBlend * 12f, 0,
                -lean.x * 9f + incapacitatedBlend * (22f + Mathf.Sin(Time.time * .8f) * 3f));
            var nextChest = PlayerAppearance.FindBone(animator, HumanBodyBones.Chest);
            if (nextChest != null)
            {
                chest = nextChest;
                chestRest = chest.localRotation;
                var pitch = Quaternion.AngleAxis(lean.y * 7f, transform.right);
                var roll = Quaternion.AngleAxis(-lean.x * 7f, transform.forward);
                chest.rotation = roll * pitch * chest.rotation;
                chestApplied = true;
            }
            // Keep the head at the player's moving position; the torso and feet trail behind it.
            var anchorAfter = head != null ? head.position : body.TransformPoint(fallbackAnchor);
            body.position += anchorBefore - anchorAfter;
            bodyOffset = body.localPosition - bodyBefore;
            var flight = GetComponent<SpaceHandrailFlight>();
            float vertical = movement.Controlled && !movement.IsTraversing && flight?.Flying != true && flight?.Holding != true
                ? Mathf.Clamp(local.y / Mathf.Max(.1f, movement.Speed), -1f, 1f) : 0f;
            strokeBlend = Mathf.Lerp(strokeBlend, Mathf.Abs(vertical), 1f - Mathf.Exp(-7f * dt));
            if (Mathf.Abs(vertical) > .02f) strokePhase += Mathf.Sign(vertical) * 5f * dt;
            else if (strokeBlend < .01f) strokePhase = 0f;
            float stroke = Mathf.Sin(strokePhase) * 32f * strokeBlend;
            leftArm = PlayerAppearance.FindBone(animator, HumanBodyBones.LeftUpperArm);
            rightArm = PlayerAppearance.FindBone(animator, HumanBodyBones.RightUpperArm);
            if (leftArm != null && rightArm != null)
            {
                leftArmRest = leftArm.localRotation; rightArmRest = rightArm.localRotation;
                StrokeArm(leftArm, stroke); StrokeArm(rightArm, stroke);
                armsApplied = true;
            }
#if UNITY_EDITOR
            DebugBodyUp = body.up;
            DebugHeadOffset = head != null ? head.position - transform.position : Vector3.zero;
            var foot = PlayerAppearance.FindBone(animator, HumanBodyBones.LeftFoot);
            DebugFootOffset = foot != null ? foot.position - transform.position : Vector3.zero;
            DebugStroke = stroke;
#endif
        }

        private void StrokeArm(Transform arm, float angle)
        {
            float side = Mathf.Sign(Vector3.Dot(arm.position - transform.position, transform.right));
            arm.rotation = Quaternion.AngleAxis(-side * angle, transform.forward) * arm.rotation;
        }

        private void RestoreArms()
        {
            if (armsApplied && leftArm != null && rightArm != null)
            {
                leftArm.localRotation = leftArmRest;
                rightArm.localRotation = rightArmRest;
            }
            armsApplied = false;
        }

        private void RestoreChest()
        {
            if (chestApplied && chest != null) chest.localRotation = chestRest;
            chestApplied = false;
        }

        private void RestoreBody()
        {
            if (body == null) return;
            body.localPosition -= bodyOffset;
            body.localRotation = bodyRest;
            bodyOffset = Vector3.zero;
        }

        private void OnDisable()
        {
            RestoreArms();
            RestoreChest();
            RestoreBody();
        }
    }
}
