using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Presentation reads shared litres; never changes simulation.</summary>
    public sealed class PalacePipeView : MonoBehaviour
    {
        public PalacePipe Pipe;
        public Vector3 BasinSize=new(.5f,.2f,.35f);
        private Transform water;
        private Renderer surface;
        private Material material;
        private void Start()
        {
            if(Core.RuntimeMode.Dedicated)return;
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="Stored water";go.transform.SetParent(transform,false);
            Destroy(go.GetComponent<Collider>());water=go.transform;surface=go.GetComponent<Renderer>();
            material=new Material(Shader.Find("Universal Render Pipeline/Lit"));surface.sharedMaterial=material;
        }
        private void LateUpdate()
        {
            if(water==null || Pipe==null)return;
            float fraction=Mathf.Clamp01(Pipe.Water.Volume/Pipe.Capacity);
            surface.enabled=fraction>.001f;
            water.localScale=new Vector3(BasinSize.x,Mathf.Max(.005f,BasinSize.y*fraction),BasinSize.z);
            water.localPosition=Vector3.up*(BasinSize.y*fraction*.5f);
            material.color=Pipe.Water.Dirty?new Color(.32f,.22f,.08f):new Color(.25f,.65f,.85f);
        }
        private void OnDestroy(){if(material!=null)Destroy(material);}
    }
}
