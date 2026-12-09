using NatureCalls.Core;
using System.Linq;
using UnityEngine;

namespace NatureCalls.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerAppearance : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private OutfitCatalog catalog;
        [SerializeField] private Animator[] rigs;

        public Transform Body => body;
        public OutfitCatalog Catalog => catalog;
        public int OutfitIndex { get; private set; } = -1;
        public PlayerBodyType BodyType { get; private set; }
        public bool HasRiggedBody => rigs != null && rigs.Length == 3;
        public Animator ActiveAnimator => HasRiggedBody ? rigs[(int)BodyType] : null;
        public static Transform FindBone(Animator animator, HumanBodyBones bone)
        {
            if(animator==null)return null;
            if(animator.isHuman)return animator.GetBoneTransform(bone);
            // compat: the shipped three character rigs use named Generic bones.
            string name=bone switch
            {
                HumanBodyBones.Hips=>"Pelvis",HumanBodyBones.Head=>"Head",
                HumanBodyBones.RightHand=>"Hand.R",HumanBodyBones.LeftHand=>"Hand.L",
                HumanBodyBones.RightUpperArm=>"UpperArm.R",HumanBodyBones.RightLowerArm=>"Forearm.R",
                HumanBodyBones.LeftUpperArm=>"UpperArm.L",HumanBodyBones.LeftLowerArm=>"Forearm.L",
                HumanBodyBones.LeftUpperLeg=>"Thigh.L",HumanBodyBones.RightUpperLeg=>"Thigh.R",
                HumanBodyBones.LeftLowerLeg=>"Calf.L",HumanBodyBones.RightLowerLeg=>"Calf.R",
                HumanBodyBones.LeftFoot=>"Foot.L",HumanBodyBones.RightFoot=>"Foot.R",_=>bone.ToString()
            };
            return animator.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
        }
        public Renderer OutfitRenderer { get; private set; }
        public Renderer PalaceArms => palaceMeshes.Arms;
        private readonly PalaceArmMeshes palaceMeshes = new();
        private Limb leftArm, rightArm, leftLeg, rightLeg;
        private readonly RaycastHit[] footHits = new RaycastHit[8];
        private int walkingFoot;
        private Vector3 supportPoint, landingPoint, stepOrigin;
        private Vector3 lastLeftFoot, lastRightFoot;
        private bool fixedLanding;
        private float weightShift, walkingBlend;

        private readonly struct Limb
        {
            public readonly Transform Upper, Lower, End;
            public Limb(Transform upper, Transform lower, Transform end) { Upper = upper; Lower = lower; End = end; }
            public bool Valid => Upper != null && Lower != null && End != null;
        }

        private static readonly int SpeedParameter = Animator.StringToHash("Speed");
        private static readonly int GroundedParameter = Animator.StringToHash("Grounded");
        private static readonly int SquattingParameter = Animator.StringToHash("Squatting");
        private static readonly int CrawlingParameter = Animator.StringToHash("Crawling");
        private static readonly int ReachParameter = Animator.StringToHash("Reach");
        private MaterialPropertyBlock tintBlock;
        private Movement movement;
        private Posture posture;
        private Input.PlayerInput input;
        private CharacterController capsule;
        private Vector3 previousPosition;
        private Vector3 bodyOrigin;
        private float floorOffset;
        private float speed;
        private Color tint;
        private bool hasTint;
        private bool remoteAirborne;
        public bool PalacePantsLowered { get; private set; }
        private float pantsAnimationStarted;
        private Transform leftTrouserLeg, rightTrouserLeg;
        private Mesh trouserCuff;
        private Material trouserFabric;

        private void Awake()
        {
            if (body == null)
                body = transform.Find("Body");
            if (!HasRiggedBody) return;
            movement = GetComponent<Movement>();
            posture = GetComponent<Posture>();
            input = GetComponent<Input.PlayerInput>();
            capsule = GetComponent<CharacterController>();
            previousPosition = transform.position;
            bodyOrigin = body.localPosition;
            SetBodyType(BodyType);
        }

        public void SetBodyType(PlayerBodyType bodyType)
        {
            if (!OutfitSelection.IsValidBodyType(bodyType)) return;
            BodyType = bodyType;
            if (HasRiggedBody)
            {
                foreach (var rig in rigs)
                    rig.transform.parent.gameObject.SetActive(rig == ActiveAnimator);
                OutfitRenderer = ActiveAnimator.GetComponentInChildren<SkinnedMeshRenderer>();
                var animator = ActiveAnimator;
                leftArm = FindLimb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                rightArm = FindLimb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                leftLeg = FindLimb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
                rightLeg = FindLimb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
                // Some imported rigs name the sides from the mesh's authored forward direction.
                // Order the whole chains by the controllable character's actual left and right.
                OrderBySide(ref leftArm, ref rightArm);
                OrderBySide(ref leftLeg, ref rightLeg);
                walkingFoot = 0;
                walkingBlend = 0;
            }
            if (hasTint) ApplyColor(tint);
        }

        public void SetRemoteAirborne(bool airborne) => remoteAirborne = airborne;
        private static Limb FindLimb(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end) =>
            new(FindBone(animator, upper), FindBone(animator, lower), FindBone(animator, end));

        private void OrderBySide(ref Limb left, ref Limb right)
        {
            if (!left.Valid || !right.Valid) return;
            if (Vector3.Dot(right.Upper.position - left.Upper.position, transform.right) < 0)
                (left, right) = (right, left);
        }

        internal Transform GetPalaceHandBone(bool left) => (left ? leftArm : rightArm).End;

        internal bool TryGetPalaceArm(bool left, out Vector3 shoulder, out float length)
        {
            var arm = left ? leftArm : rightArm;
            shoulder = arm.Valid ? arm.Upper.position : Vector3.zero;
            length = arm.Valid ? Vector3.Distance(shoulder, arm.Lower.position) + Vector3.Distance(arm.Lower.position, arm.End.position) : 0;
            return length > .12f;
        }

        public void LowerPalacePants()
        {
            if (PalacePantsLowered) return;
            PalacePantsLowered = true;
            pantsAnimationStarted = Time.time;
        }

        public void PlayReach()
        {
            if (ActiveAnimator != null && posture.State == PostureState.Standing)
                ActiveAnimator.SetTrigger(ReachParameter);
        }

        private void LateUpdate()
        {
            if (!HasRiggedBody) return;
            var position = transform.position;
            var delta = position - previousPosition;
            previousPosition = position;
            delta.y = 0;
            var airborne = !posture.IsResting && (movement.Controlled ? movement.Airborne : remoteAirborne);
            var squatting = posture.IsSquatting;
            // Remote planar movement already arrives through NetworkTransform.
            var dt = Time.deltaTime;
            var targetSpeed = squatting || posture.IsResting || delta.sqrMagnitude > .25f || dt <= 0 ? 0 : delta.magnitude / dt;
            speed = Mathf.Lerp(speed, Mathf.Min(movement.Speed, targetSpeed), 1 - Mathf.Exp(-18 * dt));
            var animator = ActiveAnimator;
            bool palaceLocal = input != null && input.PalaceTrial && movement.Controlled;
            animator.SetFloat(SpeedParameter, palaceLocal ? 0f : speed / movement.Speed);
            animator.SetBool(GroundedParameter, !airborne);
            animator.SetBool(SquattingParameter, squatting);
            animator.SetBool(CrawlingParameter, posture.IsCrawling);

            // Offset only the visible model for the capsule's skin gap. Retain this offset in the air.
            if (!airborne && Physics.Raycast(position + Vector3.up * .035f, Vector3.down, out var floor,
                capsule.skinWidth + .09f, Physics.DefaultRaycastLayers & ~(1 << gameObject.layer),
                QueryTriggerInteraction.Ignore))
                floorOffset = floor.point.y - position.y;
            body.localPosition = bodyOrigin + body.parent.InverseTransformVector(Vector3.up * floorOffset);
            if (palaceLocal)
            {
                palaceMeshes.SetSource(OutfitRenderer as SkinnedMeshRenderer, leftArm.Upper, rightArm.Upper);
                if (input.TryGetPalaceHandPose(true, out var left)) PoseHand(leftArm, left, -1);
                if (input.TryGetPalaceHandPose(false, out var right)) PoseHand(rightArm, right, 1);
                AnimatePalaceStep(dt);
            }
            else if (palaceMeshes.Arms != null) palaceMeshes.Clear();
            if (PalacePantsLowered) AnimatePalacePants();
        }

        private void AnimatePalaceStep(float seconds)
        {
            if (!leftLeg.Valid || !rightLeg.Valid || movement.Airborne || posture.State != PostureState.Standing)
            {
                walkingFoot = 0;
                weightShift = walkingBlend = 0;
                return;
            }
            if (!input.TryGetPalaceFoot(out int foot, out var reach, out float lift, out bool planted))
            {
                walkingFoot = 0;
                weightShift = Mathf.MoveTowards(weightShift, 0, seconds * .55f);
                walkingBlend = Mathf.MoveTowards(walkingBlend, 0, seconds / .12f);
                if (walkingBlend > 0)
                {
                    SettleFoot(leftLeg, lastLeftFoot, -1);
                    SettleFoot(rightLeg, lastRightFoot, 1);
                }
                return;
            }

            var swing = foot < 0 ? leftLeg : rightLeg;
            var support = foot < 0 ? rightLeg : leftLeg;
            if (walkingFoot != foot)
            {
                walkingFoot = foot;
                var previousSupport = foot < 0 ? lastRightFoot : lastLeftFoot;
                supportPoint = FindFootGround(Vector3.Lerp(support.End.position, previousSupport, walkingBlend), support.End.position);
                stepOrigin = transform.position;
                fixedLanding = false;
            }
            weightShift = Mathf.MoveTowards(weightShift, planted ? 0 : -foot * .025f, seconds * .55f);
            body.position += transform.right * weightShift;

            var swingRest = swing.End.position;
            // Use achieved capsule travel to shorten the swing when a wall stops the player.
            float walked = Mathf.Max(0, Vector3.Dot(transform.position - stepOrigin, reach.normalized));
            var extension = Vector3.ClampMagnitude(reach, .055f + walked * .32f);
            var target = FindFootGround(swingRest + extension, swingRest) + Vector3.up * lift;
            if (planted)
            {
                if (!fixedLanding) landingPoint = target;
                fixedLanding = true;
                target = landingPoint;
            }
            var supportRest = support.End.position;
            var supportTarget = supportRest + Vector3.ClampMagnitude(supportPoint - supportRest, .35f);
            var supportRotation = support.End.rotation;
            var landingRotation = swing.End.rotation;
            PoseLimb(swing, target, transform.forward + transform.right * (foot * .12f));
            PoseLimb(support, supportTarget, transform.forward - transform.right * (foot * .12f));
            support.End.rotation = supportRotation;
            if (planted) swing.End.rotation = landingRotation;
            lastLeftFoot = leftLeg.End.position;
            lastRightFoot = rightLeg.End.position;
            walkingBlend = 1;
        }

        private void SettleFoot(Limb leg, Vector3 plantedPosition, int side)
        {
            var rest = leg.End.position;
            var shift = Vector3.ClampMagnitude(plantedPosition - rest, .35f);
            var sole = leg.End.rotation;
            PoseLimb(leg, rest + shift * walkingBlend, transform.forward + transform.right * (side * .12f));
            leg.End.rotation = sole;
        }

        private Vector3 FindFootGround(Vector3 target, Vector3 rest)
        {
            float ankleHeight = Mathf.Clamp(rest.y - (transform.position.y + floorOffset), .02f, .15f);
            var origin = target + Vector3.up * .32f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, footHits, .65f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = .65f;
            for (int i = 0; i < count; i++)
            {
                var hit = footHits[i];
                if (hit.normal.y < .45f || hit.distance >= nearest || hit.transform.IsChildOf(transform)) continue;
                nearest = hit.distance;
                target.y = hit.point.y + ankleHeight;
            }
            return target;
        }

        private void AnimatePalacePants()
        {
            if (OutfitRenderer == null || OutfitRenderer.sharedMaterial == null) return;
            var leftHip = leftLeg.Upper;
            var rightHip = rightLeg.Upper;
            var leftKnee = leftLeg.Lower;
            var rightKnee = rightLeg.Lower;
            if (leftHip == null || rightHip == null || leftKnee == null || rightKnee == null) return;
            if (leftTrouserLeg == null)
            {
                trouserFabric = new Material(OutfitRenderer.sharedMaterial) { mainTexture = null, color = new Color(.19f, .16f, .26f) };
                trouserCuff = BuildTrouserCuff();
                leftTrouserLeg = MakeTrouserLeg("Left lowered trouser leg");
                rightTrouserLeg = MakeTrouserLeg("Right lowered trouser leg");
            }
            float progress = Mathf.Clamp01((Time.time - pantsAnimationStarted) / .47f);
            float travelled = Mathf.SmoothStep(.08f, .88f, progress);
            leftTrouserLeg.gameObject.layer = rightTrouserLeg.gameObject.layer = OutfitRenderer.gameObject.layer;
            var left = PlaceTrouserLeg(leftTrouserLeg, leftHip, leftKnee, travelled);
            var right = PlaceTrouserLeg(rightTrouserLeg, rightHip, rightKnee, travelled);
            if (progress >= 1f) return;
            PoseHand(leftArm, left - transform.right * .1f + transform.forward * .15f, -1);
            PoseHand(rightArm, right + transform.right * .1f + transform.forward * .15f, 1);
        }

        private Transform MakeTrouserLeg(string label)
        {
            var part = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(body, false);
            part.GetComponent<MeshFilter>().sharedMesh = trouserCuff;
            part.GetComponent<MeshRenderer>().sharedMaterial = trouserFabric;
            return part.transform;
        }

        private Vector3 PlaceTrouserLeg(Transform fabric, Transform hip, Transform knee, float position)
        {
            var leg = hip.position - knee.position;
            var center = Vector3.Lerp(hip.position, knee.position, position);
            fabric.SetPositionAndRotation(center, Quaternion.FromToRotation(Vector3.up, leg));
            fabric.localScale = Vector3.one * (leg.magnitude * .83f / Mathf.Max(.01f, body.lossyScale.x));
            return center;
        }

        private static Mesh BuildTrouserCuff()
        {
            const int sides = 16, rings = 5;
            var vertices = new Vector3[sides * rings];
            var triangles = new int[sides * (rings - 1) * 6];
            for (int row = 0; row < rings; row++)
            for (int side = 0; side < sides; side++)
            {
                float angle = side * (2f * Mathf.PI / sides);
                float radius = (row == 0 || row == rings - 1 ? .32f : .38f) + .025f * Mathf.Sin(side * 3 + row * 2);
                int index = row * sides + side;
                vertices[index] = new Vector3(Mathf.Cos(angle) * radius, (row - 2) * .105f, Mathf.Sin(angle) * radius);
                if (row == rings - 1) continue;
                int next = row * sides + (side + 1) % sides;
                int triangle = index * 6;
                triangles[triangle] = index;
                triangles[triangle + 1] = index + sides;
                triangles[triangle + 2] = next;
                triangles[triangle + 3] = next;
                triangles[triangle + 4] = index + sides;
                triangles[triangle + 5] = next + sides;
            }
            var mesh = new Mesh { name = "Lowered trouser folds", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void OnDestroy()
        {
            palaceMeshes.Clear();
            if (trouserCuff != null) Destroy(trouserCuff);
            if (trouserFabric != null) Destroy(trouserFabric);
        }

        private void PoseHand(Limb arm, Vector3 target, int side) =>
            PoseLimb(arm, target, transform.right * side - transform.up * .6f - transform.forward * .1f);

        private static void PoseLimb(Limb limb, Vector3 target, Vector3 bendHint)
        {
            if (!limb.Valid) return;
            var origin = limb.Upper.position;
            var toward = target - origin;
            var direction = toward.normalized;
            var bend = Vector3.ProjectOnPlane(bendHint, direction).normalized;
            if (toward.sqrMagnitude < .0001f || bend.sqrMagnitude < .001f) return;
            float upperLength = Vector3.Distance(origin, limb.Lower.position);
            float lowerLength = Vector3.Distance(limb.Lower.position, limb.End.position);
            if (upperLength <= .001f || lowerLength <= .001f) return;
            float distance = Mathf.Clamp(toward.magnitude, Mathf.Abs(upperLength - lowerLength) + .001f, upperLength + lowerLength - .001f);
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float sideways = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            var joint = origin + direction * along + bend * sideways;
            var end = origin + direction * distance;
            limb.Upper.rotation = Quaternion.FromToRotation(limb.Lower.position - origin, joint - origin) * limb.Upper.rotation;
            limb.Lower.rotation = Quaternion.FromToRotation(limb.End.position - limb.Lower.position, end - limb.Lower.position) * limb.Lower.rotation;
        }

        public void ApplyIdentityColor(Color color)
        {
            ApplyColor(color);
        }

        public void ApplyOutfit(int index)
        {
            if (catalog == null || !catalog.Contains(index))
            {
                Debug.LogWarning($"OUTFIT_INVALID|player={name}|index={index}|catalog={catalog != null}");
                return;
            }
            OutfitIndex = index;
            ApplyColor(catalog[index].Color);
        }

        private void ApplyColor(Color color)
        {
            tint = color;
            hasTint = true;
            if (body == null) return;
            tintBlock ??= new MaterialPropertyBlock();
            tintBlock.SetColor("_BaseColor", color);
            tintBlock.SetColor("_Color", color);
            if (OutfitRenderer != null)
            {
                // Slot 1 uses a grayscale brush atlas for the recolorable cloth.
                OutfitRenderer.SetPropertyBlock(tintBlock, 1);
                if (palaceMeshes.Arms != null) palaceMeshes.Arms.SetPropertyBlock(tintBlock, 1);
                return;
            }
            // Legacy primitive player used by the standalone map builder.
            foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
                renderer.SetPropertyBlock(tintBlock);
        }
    }
}
