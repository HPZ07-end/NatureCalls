using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    [DefaultExecutionOrder(300)]
    public sealed class HeldItemVisual : MonoBehaviour
    {
        private Item item;
        private PipeNode[] pipes;
        private GameObject visual;
        private Transform hand;
        private bool firstPerson;
        private PalaceSpring pitch, roll;
        private Vector3 previousGrip;
        private bool spaceView;
        private Vector3 spaceVisualCenter;
        private Transform rotor;
        private float motor, angle;
        public GameObject Visual=>visual;
        private void Awake()=>item=GetComponent<Item>();
        private void LateUpdate()
        {
            var player=item.PickedUpBy;
            if(player==null){Clear();return;}
            var appearance=player.GetComponent<PlayerAppearance>();
            var input = player.Controlled ? player.GetComponent<NatureCalls.Input.PlayerInput>() : null;
            Vector3 handPoint = default;
            bool left = false;
            bool trial = input != null && input.TryGetHeldItem(item, out handPoint, out left);
            if (!trial) left = item.HeldSide == HandSide.Left;
            bool space = !trial && player.Controlled && player.gameObject.scene.path == "Assets/Scenes/SpaceMapV2Prototype.unity" &&
                (item is SpaceRepairItem || item is SpaceAED) && player.GetComponent<NatureCalls.Map.SpacePracticeNeeds>() != null;
            if (!trial && appearance != null && appearance.ActiveAnimator != null &&
                appearance.ActiveAnimation == HandAnimation.Reach && appearance.StunAmount <= 0f)
            {
                var avatar = player.GetComponent<NatureCalls.Network.Avatar>();
                bool aiming = avatar != null && avatar.IsSpawned && avatar.SharedThrowAim.Value == (left ? 1 : 2);
                appearance.BendArm(left, player.transform.forward * .6f + Vector3.up * (aiming ? .28f : -.15f),
                    player.transform.forward + Vector3.up * (aiming ? .65f : .2f));
            }
            var next = appearance != null ? appearance.GetHandBone(left) : player.transform;
            if (next == null) next = player.transform;
            if (visual != null && hand == next && firstPerson == trial && spaceView == space)
            {
                if (trial) visual.transform.position = handPoint;
                if (space) PositionSpaceVisual(player);
                AnimateTool(player);
                return;
            }
            Clear();hand=next;firstPerson=trial;spaceView=space;
            visual=new GameObject("Held "+name);visual.transform.SetParent(hand,false);
            visual.transform.localPosition=new Vector3(0,.025f,.09f);
            var sources=item.GetComponentsInChildren<MeshFilter>(true);
            var bounds=new Bounds();bool first=true;
            foreach(var source in sources)
            {
                var renderer=source.GetComponent<MeshRenderer>();if(renderer==null)continue;
                if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);
            }
            spaceVisualCenter = Quaternion.Inverse(item.transform.rotation) * (bounds.center - item.transform.position);
            foreach(var source in sources)
            {
                var renderer=source.GetComponent<MeshRenderer>();if(renderer==null)continue;
                var go=new GameObject(source.name);go.transform.SetParent(visual.transform,false);
                if (source.name == Map.SpaceCleaningModel.Rotor) rotor = go.transform;
                var matrix=Matrix4x4.TRS(Vector3.zero,item.transform.rotation,Vector3.one).inverse*source.transform.localToWorldMatrix;
                go.transform.localPosition=Quaternion.Inverse(item.transform.rotation)*(source.transform.position-bounds.center);
                go.transform.localRotation=matrix.rotation;go.transform.localScale=matrix.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;go.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                go.layer=trial || space ? 0 : player.Controlled ? NatureCalls.Camera.CameraController.LocalBodyLayer : player.gameObject.layer;
            }
            float scale=Mathf.Min(1,.65f/Mathf.Max(.01f,Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z))));
            var parentScale=hand.lossyScale;
            visual.transform.localScale=new Vector3(scale/Mathf.Max(.001f,parentScale.x),scale/Mathf.Max(.001f,parentScale.y),scale/Mathf.Max(.001f,parentScale.z));
            if (trial) visual.transform.position = handPoint;
            if(Map.MapRules.Current.Palace && item is PlaceableItem piece)
            {
                var touch=piece.LastTouch;
                var arm=touch.Fresh ? touch.Offset : new Vector3(.38f,0,.65f);
                float impulse=(piece.FloorOnly ? 67f : 258f)*(.55f+touch.Force);
                roll.Reset(0,impulse*(.5f+Mathf.Abs(arm.x))*Mathf.Sign(arm.x));
                pitch.Reset(0,impulse*(arm.z*.54f-.18f*arm.y));
                previousGrip=player.transform.InverseTransformPoint(visual.transform.position);
            }
            if (space) { visual.transform.SetParent(null, true); PositionSpaceVisual(player); }
        }
        private void PositionSpaceVisual(Movement player)
        {
            var rotation = player.ViewRotation * (item.name == "Steel plate" ? Quaternion.Euler(90, 0, 0) : item.name == "Hammer" ? Quaternion.Euler(0, 90, 0) : Quaternion.identity);
            var offset = new Vector3(item.HeldSide == HandSide.Left ? -.3f : .3f, -.3f, .65f);
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            if (item is Map.SpaceBrush brush && rotor)
            {
                motor = Mathf.MoveTowards(motor, brush.Brushing ? 1 : 0, 6 * Time.deltaTime);
                angle = (angle + 590 * motor * Time.deltaTime) % 360;
                rotor.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
                float stroke = Mathf.Sin(Time.time * 12f);
                offset += motor * new Vector3(.035f * stroke, .018f * Mathf.Cos(Time.time * 12f), .064f);
                rotation *= Quaternion.Euler(-6 * motor, 0, stroke * 4 * motor);
            }
            if (item is Map.SpaceVacuum && input && input.UsingVacuum && input.HeldItem == item)
                offset += new Vector3(0, .003f * Mathf.Sin(Time.time * 31), .024f);
            if (item.name == "Hammer" && input != null && input.Focus is NatureCalls.Map.SpaceWallRepair && input.SpaceRepairProgress > 0f)
            {
                int corner = Mathf.Min(3, Mathf.FloorToInt(input.SpaceRepairProgress * 4));
                float stroke = -Mathf.Cos(input.SpaceRepairProgress * Mathf.PI * 16f);
                offset += new Vector3(corner % 2 == 0 ? -.15f : .08f, corner < 2 ? .12f : -.06f, .12f + stroke * .055f);
                rotation *= Quaternion.Euler(stroke * 22f, 0, 0);
            }
            visual.transform.SetPositionAndRotation(player.ViewOrigin + player.ViewRotation * offset, rotation);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            var direction = player.ViewRotation * Vector3.forward;
            float extent = 0f;
            foreach (var renderer in renderers)
            {
                var e = renderer.bounds.extents;
                extent = Mathf.Max(extent, Mathf.Abs(direction.x) * e.x + Mathf.Abs(direction.y) * e.y + Mathf.Abs(direction.z) * e.z);
            }
            var hits = Physics.SphereCastAll(player.ViewOrigin, .08f, direction, offset.z + extent + .1f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(player.transform) || hit.collider.transform.IsChildOf(item.transform)) continue;
                nearest = Mathf.Min(nearest, hit.distance);
            }
            float allowed = float.IsPositiveInfinity(nearest) ? offset.z : Mathf.Min(offset.z, nearest - extent - .06f);
            foreach (var renderer in renderers) renderer.enabled = allowed > .12f;
            if (allowed > .12f && allowed < offset.z) visual.transform.position -= direction * (offset.z - allowed);
        }
        public bool TryGetSpaceDropPose(out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            if (!spaceView || visual == null) return false;
            rotation = visual.transform.rotation;
            position = visual.transform.position - rotation * spaceVisualCenter;
            return true;
        }
        private void AnimateTool(Movement player)
        {
            if (Map.MapRules.Current.Palace && item is PlaceableItem portable)
            {
                float dt=Time.deltaTime;
                float frequency=portable.FloorOnly ? 13 : name=="Flowers" ? 22 : 29;
                var grip=player.transform.InverseTransformPoint(visual.transform.position);
                var speed=firstPerson && dt>.0001f ? Vector3.ClampMagnitude((grip-previousGrip)/dt,2) : Vector3.zero;
                previousGrip=grip;
                float inertia=portable.FloorOnly ? 1.7f : 4;
                float x=pitch.Advance((speed.z-.4f*speed.y)*inertia,dt,7.5f,frequency);
                float z=roll.Advance(-speed.x*inertia,dt,7.5f,frequency);
                visual.transform.localRotation=Quaternion.Euler(Mathf.Clamp(x,-15,15),0,Mathf.Clamp(z,-18,18));
                return;
            }
            if(!Map.MapRules.Current.Gait || visual==null || item is not Wrench && item is not Plunger && item is not Screwdriver)return;
            pipes??=Object.FindObjectsByType<PipeNode>(FindObjectsSortMode.None);
            foreach(var pipe in pipes)if(pipe!=null && pipe.Progress>0 && pipe.Worker==player)
            {
                visual.transform.localRotation=Quaternion.Euler(item is Plunger?0:Mathf.Sin(Time.time*14)*25,0,0);
                if(item is Plunger)visual.transform.position+=Vector3.up*(Mathf.Sin(Time.time*8)*.04f);
                return;
            }
            visual.transform.localRotation=Quaternion.identity;
        }
        private void Clear(){if(visual!=null)Destroy(visual);visual=null;hand=null;}
        private void OnDestroy()=>Clear();
        private void OnDisable()=>Clear();
    }
}
