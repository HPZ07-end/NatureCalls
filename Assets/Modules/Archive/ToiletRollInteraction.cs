using System.Linq;
using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Archive
{
    public sealed class ToiletRollInteraction : InteractableComponent
    {
        public const float Height=1.08f, Offset=-.79f, Radius=.058f;
        ArchiveController owner;
        Transform spool,tail;
        GameObject mark;
        Material ink,paper;
        Texture2D tissue;
        public override float Distance=>2.45f;
        public override Vector3 AimPoint=>transform.position+new Vector3(0,-.055f,-.15f);
        public override bool CanInteract(InteractionContext context)=>owner && owner.Available(context.Player) &&
            Vector3.Distance(context.Player.ViewOrigin,AimPoint)<=Distance && context.Player.transform.position.z>20.4f;
        internal bool Aimed(InteractionContext context)=>CanInteract(context) &&
            GetComponent<BoxCollider>().bounds.IntersectRay(context.Player.ViewRay);
        public override string Prompt(InteractionContext context)=>"E  查看玩法与图鉴";
        public override bool Perform(InteractionContext context)=>CanInteract(context) && owner.Open(this,context.Player);
        internal static void Mount(ArchiveController owner,Transform toilet)
        {
            var go=new GameObject("Annals · "+toilet.name);
            go.transform.SetParent(toilet.parent,false);
            go.transform.position=toilet.position+new Vector3(Offset,Height,.72f);
            var box=go.AddComponent<BoxCollider>();
            box.center=new Vector3(0,-.07f,-.095f);box.size=new Vector3(.25f,.32f,.2f);box.isTrigger=true;
            var rack=go.AddComponent<ToiletRollInteraction>();
            rack.owner=owner;
            var panel=toilet.parent.GetComponentInChildren<Map.LobbyCompartmentPanel>();
            if(panel)panel.ReadingRack=rack;
            rack.Build();
        }
        void Build()
        {
            ArchiveModels.Model("rack",transform);
            spool=new GameObject("Axle").transform;
            spool.SetParent(transform,false);
            spool.localPosition=new Vector3(0,0,-.108f);
            var roll=ArchiveModels.Model("roll",spool).transform;
            roll.localRotation=Quaternion.Euler(0,0,-90);
            roll.localPosition=new Vector3(-.055f,0,0);
            if(roll.Find("Loose Paper End") is Transform loose) loose.gameObject.SetActive(false);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            tissue=CreateTissue();
            paper=new Material(shader){mainTexture=tissue,mainTextureScale=new Vector2(4,6)};
            paper.SetFloat("_Smoothness",.04f);
            if(roll.Find("Rolled Paper") is Transform body)
                body.GetComponent<MeshRenderer>().sharedMaterial=paper;
            ink=new Material(shader){color=new Color32(140,44,30,255)};
            Transform Strip(string label,Material mat)
            {
                var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.name=label; obj.transform.SetParent(transform,false);
                obj.GetComponent<Collider>().enabled=false; Destroy(obj.GetComponent<Collider>());
                obj.GetComponent<MeshRenderer>().sharedMaterial=mat;
                return obj.transform;
            }
            tail=Strip("Leaf",paper);
            var bookmark=Strip("Unread",ink);
            bookmark.localScale=new Vector3(.019f,.064f,.003f);
            bookmark.localPosition=new Vector3(.032f,-.152f,-.169f);
            mark=bookmark.gameObject;
            var seal=Strip("Ex libris",ink);
            seal.localPosition=new Vector3(0,-.085f,-.168f);
            seal.localScale=new Vector3(.025f,.025f,.002f);
            seal.localRotation=Quaternion.Euler(0,0,45);
            Wind(0,0);Refresh();
        }
        internal void Refresh()=>mark.SetActive(ArchiveSaveService.Data.entries.Any(r=>!r.viewed));
        internal void Wind(float t,float travel)
        {
            float length=.17f+t*.32f;
            tail.localScale=new Vector3(.109f,length,.002f);
            tail.localPosition=new Vector3(0,-length/2,-.166f);
            spool.localRotation=Quaternion.AngleAxis(-(t*.32f+travel*.0002f*t)/Radius*Mathf.Rad2Deg,Vector3.right);
        }
        // One tile of the same pressed tissue for the lobby roll and the reader.
        internal static Texture2D CreateTissue()
        {
            const int size=128;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Repeat};
            var noise=new System.Random(404);
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                int u=x%64-32,v=y%64-32;
                int a=System.Math.Abs(u),b=System.Math.Abs(v);
                // Alternating highlights and shadows on the quilting and four petals.
                int ridge=a+b-32;
                float petal=Mathf.Sqrt((a-6)*(a-6)+(b-6)*(b-6))-5;
                int tone=242+noise.Next(-7,8);
                if(System.Math.Abs(ridge)<=2 && x%5<4)
                    tone+=ridge*System.Math.Sign(v)>=0?-25:13;
                else if(Mathf.Abs(petal)<1.5f)
                    tone+=petal*(b-6)*System.Math.Sign(v)>=0?-16:11;
                else if(a%8<2 && b%8<2)tone-=10;
                tone=System.Math.Min(252,tone);
                pixels[y*size+x]=new Color32((byte)(tone+3),(byte)(tone+2),(byte)(tone-3),255);
            }
            tex.SetPixels32(pixels);tex.Apply(true,true);
            return tex;
        }
        void OnDestroy(){ if(tissue)Destroy(tissue);if(ink)Destroy(ink);if(paper)Destroy(paper); }
    }
}
