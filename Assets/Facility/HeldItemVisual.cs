using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    [DefaultExecutionOrder(300)]
    public sealed class HeldItemVisual : MonoBehaviour
    {
        private Item item;
        private PalacePipe[] pipes;
        private GameObject visual;
        private Transform hand;
        private bool firstPerson;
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
            bool trial = input != null && input.TryGetPalaceHeldItem(item, out handPoint, out left);
            var handBone = left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
            if (!trial && appearance != null && appearance.ActiveAnimator != null)
            {
                var animator=appearance.ActiveAnimator;
                Bend(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, player.transform.forward * .6f - Vector3.up * .15f);
                Bend(animator, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, player.transform.forward + Vector3.up * .2f);
            }
            var next = trial ? appearance?.GetPalaceHandBone(left) :
                appearance != null && appearance.ActiveAnimator != null ? PlayerAppearance.FindBone(appearance.ActiveAnimator, handBone) : player.transform;
            if (next == null) next = player.transform;
            if (visual != null && hand == next && firstPerson == trial)
            {
                if (trial) visual.transform.position = handPoint;
                AnimateTool(player);
                return;
            }
            Clear();hand=next;firstPerson=trial;
            visual=new GameObject("Held "+name);visual.transform.SetParent(hand,false);
            visual.transform.localPosition=new Vector3(0,.025f,.09f);
            var sources=item.GetComponentsInChildren<MeshFilter>(true);
            var bounds=new Bounds();bool first=true;
            foreach(var source in sources)
            {
                var renderer=source.GetComponent<MeshRenderer>();if(renderer==null)continue;
                if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);
            }
            foreach(var source in sources)
            {
                var renderer=source.GetComponent<MeshRenderer>();if(renderer==null)continue;
                var go=new GameObject(source.name);go.transform.SetParent(visual.transform,false);
                var matrix=Matrix4x4.TRS(Vector3.zero,item.transform.rotation,Vector3.one).inverse*source.transform.localToWorldMatrix;
                go.transform.localPosition=Quaternion.Inverse(item.transform.rotation)*(source.transform.position-bounds.center);
                go.transform.localRotation=matrix.rotation;go.transform.localScale=matrix.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;go.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                go.layer=trial ? 0 : player.Controlled ? NatureCalls.Camera.CameraController.LocalBodyLayer : player.gameObject.layer;
            }
            float scale=Mathf.Min(1,.65f/Mathf.Max(.01f,Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z))));
            var parentScale=hand.lossyScale;
            visual.transform.localScale=new Vector3(scale/Mathf.Max(.001f,parentScale.x),scale/Mathf.Max(.001f,parentScale.y),scale/Mathf.Max(.001f,parentScale.z));
            if (trial) visual.transform.position = handPoint;
        }
        private void AnimateTool(Movement player)
        {
            if(Map.PalaceRound.Current==null || visual==null || item is not Wrench && item is not Plunger && item is not Screwdriver)return;
            pipes??=Object.FindObjectsByType<PalacePipe>(FindObjectsSortMode.None);
            foreach(var pipe in pipes)if(pipe!=null && pipe.Progress>0 && pipe.Worker==player)
            {
                visual.transform.localRotation=Quaternion.Euler(item is Plunger?0:Mathf.Sin(Time.time*14)*25,0,0);
                if(item is Plunger)visual.transform.position+=Vector3.up*(Mathf.Sin(Time.time*8)*.04f);
                return;
            }
            visual.transform.localRotation=Quaternion.identity;
        }
        private static void Bend(Animator animator,HumanBodyBones from,HumanBodyBones to,Vector3 direction)
        {var a=PlayerAppearance.FindBone(animator,from);var b=PlayerAppearance.FindBone(animator,to);if(a!=null && b!=null)a.rotation=Quaternion.FromToRotation(b.position-a.position,direction)*a.rotation;}
        private void Clear(){if(visual!=null)Destroy(visual);visual=null;hand=null;}
        private void OnDestroy()=>Clear();
        private void OnDisable()=>Clear();
    }
}
