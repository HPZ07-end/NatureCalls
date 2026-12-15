using UnityEngine;

namespace NatureCalls.Player
{
    // Dress the animated torso without changing its skin, UVs, arm split or trouser rig.
    [DefaultExecutionOrder(250)]
    internal sealed class MapOutfit : MonoBehaviour
    {
        private PlayerAppearance appearance;
        private Animator rig;
        private Transform hips, left, right, jacket;
        private Material fabric;
        private MaterialPropertyBlock paint;
        private Renderer[] pieces;
        private readonly System.Collections.Generic.List<Renderer> dyed = new();
        private Color last;

        private int layer = -1;

        internal void Bind(PlayerAppearance source, bool flight)
        {
            paint = new MaterialPropertyBlock();
            appearance = source;

            fabric = new Material(source.OutfitRenderer.sharedMaterials[1]);
            fabric.mainTexture = null;
            fabric.SetFloat("_Smoothness", .21f);
            jacket = new GameObject(flight ? "Flight suit" : "Court coat").transform;
            jacket.SetParent(transform, false);
            var ivory = new Color(.96f,.91f,.77f);
            var gold = new Color(.96f,.68f,.24f);
            var ink = new Color(.09f,.14f,.21f);
            // The local unit is the measured shoulder span. Y scales with the torso.
            if (flight)
            {
                Part("Life support", 0,-.4f,-.53f, 1.02f,.94f,.68f, ivory);
                Part("Pressure seal", 0,.035f,0, 1.13f,.21f,1.04f, ink);
                Part("Neck ring", 0,.09f,0, 1.08f,.14f,1.01f, ivory);
                Part("Chest module",0,-.405f,.49f,.81f,.47f,.36f,ivory);
                Part("Harness",0,-.715f,0,1.31f,.125f,1.17f,ink);
                Part("Display",0,-.365f,.658f,.47f,.18f,.09f,ink);
                for(int i=-1;i<=1;i++)
                    Part("Indicator",i*.105f,-.49f,.66f,.065f,.052f,.06f,i==0?gold:ivory);
                foreach (int side in new[]{-1,1})
                {
                    Part("Shoulder guard",side*.56f,0,0,.54f,.34f,.85f,ivory);
                    Part("Oxygen cylinder",side*.42f,-.4f,-.63f,.35f,.86f,.34f,null);
                }
            }
            else
            {
                Part("Standing collar",0,.028f,0,1.05f,.23f,.95f,null);
                Part("Collar braid",0,.104f,0,1.08f,.08f,.97f,gold);
                Part("Cravat",0,-.165f,.54f,.37f,.41f,.23f,ivory);
                foreach(int side in new[]{-1,1})
                {
                    Part("Epaulette",side*.53f,.025f,0,.56f,.19f,.75f,gold);
                    Part("Velvet",side*.53f,.084f,0,.45f,.12f,.61f,null);
                    Part("Bow",side*.12f,-.086f,.645f,.28f,.16f,.16f,ink);
                    for(int i=0;i<3;i++)
                        Part("Brass button",side*.235f,-.37f-i*.164f,.477f,.085f,.07f,.12f,gold);
                }
                Part("Brooch",0,-.09f,.72f,.139f,.127f,.09f,gold);
            }
            pieces = jacket.GetComponentsInChildren<Renderer>();
            Refresh();
        }

        private void Part(string label,float x,float y,float z,float w,float h,float d,Color? color)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name=label;
            var collider=obj.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            obj.transform.SetParent(jacket,false);
            obj.transform.localPosition=new Vector3(x,y,z);
            obj.transform.localScale=new Vector3(w,h,d);
            var renderer=obj.GetComponent<Renderer>();
            renderer.sharedMaterial=fabric;
            if(color.HasValue) Paint(renderer,color.Value);
            else dyed.Add(renderer);
        }

        private void Paint(Renderer renderer,Color color)
        {
            paint.SetColor("_BaseColor",color);
            paint.SetColor("_Color",color);
            renderer.SetPropertyBlock(paint);
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (!appearance || !appearance.OutfitRenderer) return;
            if (rig != appearance.ActiveAnimator)
            {
                rig=appearance.ActiveAnimator;
                hips=PlayerAppearance.FindBone(rig,HumanBodyBones.Hips);
                left=PlayerAppearance.FindBone(rig,HumanBodyBones.LeftUpperArm);
                right=PlayerAppearance.FindBone(rig,HumanBodyBones.RightUpperArm);
            }
            if (!left || !right || !hips) { jacket.gameObject.SetActive(false); return; }
            var center=(left.position+right.position)*.5f;
            var up=center-hips.position;
            var across=right.position-left.position;
            var forward=Vector3.Cross(across,up);
            if(forward.sqrMagnitude<.000001f) return;
            if(Vector3.Dot(forward,appearance.Body.forward)<0) forward=-forward;
            jacket.gameObject.SetActive(true);
            jacket.SetPositionAndRotation(center,Quaternion.LookRotation(forward,up));
            jacket.localScale=new Vector3(across.magnitude,up.magnitude,across.magnitude);
            int nextLayer=appearance.OutfitRenderer.gameObject.layer;
            if(layer!=nextLayer)
            {
                layer=nextLayer;
                foreach(var part in pieces) part.gameObject.layer=layer;
            }
            if(last!=appearance.OutfitColor)
            {
                last=appearance.OutfitColor;
                foreach(var part in dyed) Paint(part,last);
            }
        }

        private void OnDestroy()
        {
            if(jacket) Destroy(jacket.gameObject);
            if(fabric) Destroy(fabric);
        }
    }
}
