using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace NatureCalls.Editor
{
    public static class ArtStudy
    {
        const string Folder = "Artifacts/ArtStudy/";
        [MenuItem("NatureCalls/Preview Art ABCDE")]
        public static void Render()
        {
            Directory.CreateDirectory(Folder);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/ArtStudy.shader");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new System.Exception("ArtStudy shader failed");
            for(int style=0;style<4;style++)
            for (int room=0; room<(style==3?1:2); room++)
            {
                bool toy=style==1;
                Mesh rounded=null;
                var scene = EditorSceneManager.NewPreviewScene();
                var materials = new List<Material>();
                var rt = RenderTexture.GetTemporary(1600,1200,24);
                var image = new Texture2D(1600,1200,TextureFormat.RGB24,false);
                var previous = RenderTexture.active;
                try
                {
                    GameObject Place(GameObject o,Vector3 p,float yaw=0)
                    {
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(o,scene);
                        o.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));
                        return o;
                    }
                    Material Paint(string hex,Texture texture=null,bool shadow=false)
                    {
                        ColorUtility.TryParseHtmlString("#"+hex,out var color);
                        var m = new Material(shader);
                        materials.Add(m);
                        m.SetColor("_Tint",color);
                        if(texture) m.mainTexture=texture;
                        m.SetFloat("_Shadow",shadow?1:0);
                        return m;
                    }
                    void Box(Vector3 p,Vector3 size,string tint)
                    {
                        var b=Place(GameObject.CreatePrimitive(PrimitiveType.Cube),p);
                        b.transform.localScale=size;
                        b.GetComponent<Renderer>().sharedMaterial=Paint(tint);
                    }
                    void Cast(GameObject o)
                    {
                        var copy=Place(Object.Instantiate(o),o.transform.position,o.transform.eulerAngles.y);
                        foreach(var r in copy.GetComponentsInChildren<Renderer>())
                            r.sharedMaterials=r.sharedMaterials.Select(m=>Paint("FFFFFF",null,true)).ToArray();
                    }
                    var cam=Place(new GameObject("Study"),Vector3.zero).AddComponent<UnityEngine.Camera>();
                    cam.scene=scene;
                    cam.enabled=false;
                    cam.targetTexture=rt;
                    cam.orthographic=true;
                    cam.orthographicSize=room==1?2.14f:1.19f;
                    cam.clearFlags=CameraClearFlags.SolidColor;
                    cam.backgroundColor=new Color(.99f,.966f,.91f);
                    var aim=new Vector3(room==1?0:-.18f,room==1?1.12f:.82f,room==1?.05f:0);
                    cam.transform.position=aim+new Vector3(room==1?3:1,room==1?3.6f:1.8f,-8);
                    cam.transform.LookAt(aim);
                    GameObject Ball(Transform parent,Vector3 p,Vector3 size,string color,float tilt=0)
                    {
                        var o=Place(GameObject.CreatePrimitive(PrimitiveType.Sphere),Vector3.zero);
                        o.transform.SetParent(parent,false);
                        o.transform.localPosition=p;
                        o.transform.localScale=size;
                        o.transform.localRotation=Quaternion.Euler(0,0,tilt);
                        o.GetComponent<Renderer>().sharedMaterial=Paint(color);
                        return o;
                    }
                    bool lineup=style==3;
                    if(style>=2)
                    {
                        const string plum="695280", cream="FFFAE9";
                        void Soft(Transform t,Vector3 p,Vector3 size,string color,float tilt=0)
                        {
                            var o=Ball(t,p,size,color,tilt);
                            var filter=o.GetComponent<MeshFilter>();
                            if(!rounded)
                            {
                                rounded=Object.Instantiate(filter.sharedMesh);
                                var v=rounded.vertices;
                                float Bend(float x)=>.5f*Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x*2),.34f);
                                for(int i=0;i<v.Length;i++)v[i]=new(Bend(v[i].x),Bend(v[i].y),Bend(v[i].z));
                                rounded.vertices=v;
                                rounded.RecalculateNormals();
                            }
                            filter.sharedMesh=rounded;
                        }
                        void Player(int id,float x,float z,float scale,float yaw)
                        {
                            var body=lineup?new[]{"Swift","Balanced","Tall"}[id]:"Balanced";
                            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Prefabs/Characters/Characters-{body}.prefab");
                            var player=Place(Object.Instantiate(prefab),new(x,.025f,z),180+yaw);
                            player.transform.localScale=Vector3.one*scale;
                            var skin=player.GetComponentInChildren<SkinnedMeshRenderer>();
                            skin.updateWhenOffscreen=true;
                            var slots=skin.sharedMaterials;
                            var coat=new[]{"FF9263","38CFAD","679BFF"}[id];
                            skin.sharedMaterials=new[]{Paint("FFFFFF",slots[0].GetTexture("_BaseMap")),Paint(coat,slots[1].GetTexture("_BaseMap"))};
                            foreach(var m in skin.sharedMaterials)m.SetFloat("_Portrait",1);
                            if(room==1)Cast(player);
                            Ball(null,new(x,.02f,z),new(.79f*scale,.024f,.37f*scale),room==0?"D9C6BD":"B0B2AA");
                        }
                        cam.backgroundColor=new Color(.99f,.963f,.917f);
                        cam.orthographicSize=room==0?1.69f:3.28f;
                        aim=new(0,room==0?.89f:.3f,0);
                        cam.transform.position=aim+new Vector3(0,room==0?1.2f:9,-8);
                        cam.transform.LookAt(aim);
                        if(room==0)
                        {
                            for(int j=0;j<3;j++){
                                float x=(j-1)*1.43f;
                                Ball(null,new(x,.825f,.73f),new(1.39f,1.46f,.03f),new[]{"FFE3AB","ADEEE7","E5D4FF"}[j]);
                                Player(j,x,0,1,lineup?0:(j-1)*23);
                            }
                        }
                        else
                        {
                            Box(new(0,-.14f,0),new(14,.2f,12),"FFDA85");
                            Soft(null,new(0,-.18f,0),new(8.26f,.31f,6.7f),"DDAE79");
                            for(int a=-4;a<=4;a++)
                            for(int b=-3;b<=3;b++)
                                Box(new(a*.88f,-.046f,b*.88f),new(.874f,.09f,.874f),(a+b)%2==0?"FFF4D4":"FFF7DD");
                            foreach(int k in new[]{-1,1}){
                                Soft(null,new(k*3.82f,.32f,0),new(.43f,.67f,6.32f),"B79ACC");
                                Soft(null,new(k*2.45f,.29f,-2.96f),new(2.91f,.61f,.43f),"A188BE");
                                Soft(null,new(k*3.37f,.26f,1.86f),new(.52f,.55f,.52f),"D77757");
                                for(int l=-2;l<=2;l++)Ball(null,new(k*3.37f+l*.112f,.72f-.04f*l*l,1.86f),new(.22f,.69f,.32f),l%2==0?"67B879":"99D869",-l*29);
                            }
                            Soft(null,new(0,.53f,2.96f),new(8,1.14f,.52f),"B199C4");
                            Soft(null,new(-1.8f,1.39f,2.74f),new(1.44f,1.53f,.2f),plum);
                            Soft(null,new(-1.8f,1.39f,2.63f),new(1.27f,1.34f,.08f),"82DCEE");
                            for(int i=0;i<2;i++)Soft(null,new(-2.1f+i*.22f,1.59f,2.575f),new(.103f,.63f,.04f),cream,-30);
                            Soft(null,new(-1.8f,.42f,2.17f),new(1.54f,.84f,.88f),"DF7367");
                            Soft(null,new(-1.8f,.86f,2.14f),new(1.67f,.19f,1.02f),cream);
                            Ball(null,new(-1.8f,.95f,2.08f),new(1.18f,.1f,.65f),"72C7D8");
                            Soft(null,new(-1.8f,1.13f,2.43f),new(.16f,.43f,.15f),plum);
                            Soft(null,new(-1.8f,1.31f,2.31f),new(.16f,.12f,.43f),plum);
                            Soft(null,new(1.89f,.55f,2.38f),new(1.01f,1.16f,.46f),cream);
                            Soft(null,new(1.89f,1.14f,2.38f),new(.24f,.043f,.14f),plum);
                            Ball(null,new(1.89f,.33f,1.82f),new(.94f,.8f,1.24f),"EBDEDB");
                            Ball(null,new(1.89f,.69f,1.82f),new(1.09f,.23f,1.28f),cream);
                            Ball(null,new(1.89f,.77f,1.82f),new(.79f,.1f,.96f),"66C4D9");
                            Soft(null,new(0,.46f,.15f),new(1.48f,.87f,.77f),"AA8CB9");
                            Soft(null,new(0,.9f,.15f),new(1.21f,.08f,.59f),"77CEE1");
                            foreach(float x in new[]{-1.8f,1.89f}){
                                Box(new(x,.009f,.81f),new(1.33f,.017f,.61f),"EE7966");
                                for(int i=0;i<2;i++)Box(new(x,.021f,.59f+i*.44f),new(1.33f,.009f,.036f),"FFCA88");
                            }
                            for(int j=0;j<8;j++)Box(new(0,.012f,-2.53f-j*.19f),new(1.96f,.06f,.176f),"AC745A");
                            Player(0,-2.23f,-.7f,.75f,-24);
                            Player(1,.14f,-1.59f,.79f,12);
                            Player(2,2.41f,-.41f,.77f,25);
                        }
                    }
                    else
                    {
                    if(toy)
                    {
                        cam.backgroundColor=new Color(.32f,.32f,.68f);
                        cam.orthographicSize=room==1?2.39f:1.14f;
                        aim=new Vector3(0,room==1?1.15f:.91f,0);
                        cam.transform.position=aim+new Vector3(room==1?3:2,room==1?6.4f:2.8f,-8);
                        cam.transform.LookAt(aim);
                        var hero=Place(new GameObject("Cleaner"),room==1?new Vector3(.08f,0,-.62f):Vector3.zero,-7);
                        var t=hero.transform;
                        const string ink="302254", gold="FFB919", aqua="00C8AF", face="FFAC68";
                        Ball(t,new(0,.49f,0),new(.69f,.72f,.56f),aqua);
                        Ball(t,new(0,.72f,0),new(.79f,.21f,.86f),"FF5048");
                        Ball(t,new(0,.48f,-.264f),new(.26f,.23f,.06f),"FFF6CE");
                        Ball(t,new(0,.5f,-.296f),new(.12f,.12f,.03f),gold);
                        Ball(t,new(0,1.09f,.04f),new(1.14f,1.04f,.97f),ink);
                        Ball(t,new(0,1.08f,-.106f),new(1.06f,.94f,.9f),face);
                        foreach(int k in new[]{-1,1})
                        {
                            Ball(t,new(k*.185f,.14f,k*.082f),new(.295f,.28f,.39f),ink);
                            Ball(t,new(k*.41f,.54f,0),new(.25f,.38f,.29f),aqua,k*36);
                            Ball(t,new(k*.495f,.43f,-.12f),new(.28f,.29f,.29f),gold);
                            Ball(t,new(k*.179f,1.108f,-.528f),new(.098f,.173f,.06f),ink);
                            Ball(t,new(k*.179f-.012f,1.153f,-.557f),new(.032f,.032f,.014f),"FFFFFF");
                            Ball(t,new(k*.305f,1.015f,-.467f),new(.121f,.061f,.034f),"FF6662");
                            Ball(t,new(k*.52f,1.06f,-.08f),new(.15f,.2f,.16f),face);
                        }
                        Ball(t,new(0,1.006f,-.553f),new(.101f,.051f,.028f),ink);
                        Ball(t,new(0,1.456f,.003f),new(1.18f,.58f,1.01f),aqua);
                        Ball(t,new(0,1.387f,-.308f),new(1.15f,.109f,.86f),"058C91");
                        Ball(t,new(0,1.414f,-.31f),new(1.16f,.097f,.87f),aqua);
                        Ball(t,new(0,1.746f,0),new(.135f,.073f,.135f),gold);
                        Ball(t,new(0,1.565f,-.477f),new(.214f,.2f,.063f),"FFEDAF");
                        Ball(t,new(0,1.566f,-.511f),new(.113f,.111f,.031f),"FF6D35");
                        Cast(hero);
                    }
                    else
                    {
                        var actor=Place(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/Art/Prefabs/Characters/Characters-Balanced.prefab")),new Vector3(room==1?-.68f:0,0,room==1?-.48f:0),143);
                    var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();
                    skin.updateWhenOffscreen=true;
                    var slots=skin.sharedMaterials;
                    skin.sharedMaterials=new[]{Paint("FFFFFF",slots[0].GetTexture("_BaseMap")),Paint("60B89F",slots[1].GetTexture("_BaseMap"))};
                    Cast(actor);
                    }
                    if(room==0) Box(new Vector3(0,-.05f,0),new Vector3(20,.1f,20),toy?"FFE18A":"FFF8ED");
                    else
                    {
                        Box(new Vector3(0,-.065f,0),new Vector3(3.88f,.13f,2.7f),(toy?"24417D":"F6EBCF"));
                        for(int i=0;i<6;i++)
                        for(int j=0;j<4;j++)
                            Box(new Vector3((i-2.5f)*.64f,0,(j-1.5f)*.66f),new Vector3(.633f,.004f,.653f),(i+j)%2==0?(toy?"B6F6ED":"DAE8E1"):(toy?"83DFEC":"C3DAD6"));
                        Box(new Vector3(0,1.31f,1.34f),new Vector3(3.88f,2.62f,.12f),(toy?"FFBF46":"FFF2CF"));
                        Box(new Vector3(0,.53f,1.27f),new Vector3(3.88f,1.06f,.04f),(toy?"1FC6C2":"5CA997"));
                        Box(new Vector3(0,1.08f,1.25f),new Vector3(3.9f,.055f,.08f),(toy?"156595":"285755"));
                        Box(new Vector3(-.62f,1.79f,1.22f),new Vector3(.97f,1.08f,.09f),(toy?"25427A":"31565B"));
                        Box(new Vector3(-.62f,1.79f,1.16f),new Vector3(.9f,1,.04f),(toy?"85E9FF":"ACD7DE"));
                        foreach(float x in new[]{-.82f,-.71f}){
                            Box(new Vector3(x,1.97f,1.135f),new Vector3(.045f,.46f,.01f),"EFFAF4");
                        }

                        Box(new Vector3(-.62f,.395f,.98f),new Vector3(.69f,.74f,.51f),(toy?"CE4767":"C58856"));
                        foreach(float x in new[]{-.79f,-.45f}){
                            Box(new Vector3(x,.412f,.71f),new Vector3(.325f,.65f,.04f),(toy?"FF765C":"F0BA74"));
                            Box(new Vector3(Mathf.Lerp(x,-.62f,.62f),.55f,.68f),new Vector3(.047f,.09f,.03f),"524045");
                        }
                        Box(new Vector3(-.62f,.77f,.98f),new Vector3(.79f,.06f,.56f),"FFEFDA");
                        foreach(var name in new[]{"Sink","Toilet"}){
                            var prop=Place(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                                "Assets/Art/Models/Facilities/Facilities-"+name+".fbx")),Vector3.zero);
                            var rs=prop.GetComponentsInChildren<MeshRenderer>();
                            var bounds=rs[0].bounds;
                            foreach(var r in rs){
                                bounds.Encapsulate(r.bounds);
                                r.sharedMaterials=r.sharedMaterials.Select(m=>Paint(
                                    System.Text.RegularExpressions.Regex.IsMatch(m.name,"Metal|Chrome|Button|Tap")?"426974":
                                    m.name.Contains("Water")?"51ABBC":"FFF6DE")).ToArray();
                            }
                            prop.transform.position=new Vector3((name=="Sink"?-.62f:.91f)-bounds.center.x,
                                (name=="Sink"?.94f-bounds.max.y:-bounds.min.y),1.22f-bounds.max.z);
                            Cast(prop);
                        }
                    }
                    if(toy && room==1)
                    {
                        Box(new(1.48f,.37f,.72f),new(.17f,.07f,.17f),"FFB42A");
                        Ball(null,new(1.48f,.206f,.72f),new(.39f,.41f,.39f),"FF6955");
                        for(int k=-2;k<=2;k++)
                            Ball(null,new(1.48f+k*.085f,.57f-.041f*k*k,.72f),new(.14f,.44f,.17f),k%2==0?"14CD9C":"008D8C",-k*29);
                        Box(new(.21f,1.58f,1.15f),new(.39f,.06f,.1f),"173F70");
                        Box(new(.21f,1.37f,1.09f),new(.27f,.44f,.06f),"FF6258");
                        Box(new(.21f,1.22f,1.05f),new(.27f,.04f,.023f),"FFE69A");
                        Box(new(.94f,.012f,-.27f),new(.92f,.018f,.5f),"FF6A54");
                        foreach(float x in new[]{.56f,1.32f})
                            Box(new(x,.024f,-.27f),new(.04f,.008f,.5f),"FFF199");
                    }
                    }
                    for(int mode=style>=2?4:toy?3:0;mode<(style>=2?5:toy?4:3);mode++){
                        foreach(var m in materials)m.SetFloat("_Mode",mode);
                        cam.Render();
                        RenderTexture.active=rt;
                        image.ReadPixels(new Rect(0,0,1600,1200),0,0);
                        if(style==0) Ink(image,mode);
                        var output=lineup?"E-lineup":"ABCDE"[mode]+(room==1?"-room":"-player");
                        File.WriteAllBytes(Folder+output+".png",image.EncodeToPNG());
                        if(lineup)
                        {
                            var portrait=new Texture2D(520,1000,TextureFormat.RGB24,false);
                            try
                            {
                                for(int j=0;j<3;j++)
                                {
                                    portrait.ReadPixels(new Rect(32+j*508,100,520,1000),0,0);
                                    File.WriteAllBytes(Folder+"E-"+new[]{"Swift","Balanced","Tall"}[j]+".png",portrait.EncodeToPNG());
                                }
                            }
                            finally { Object.DestroyImmediate(portrait); }
                        }
                    }
                }
                finally
                {
                    RenderTexture.active=previous;
                    EditorSceneManager.ClosePreviewScene(scene);
                    if(rounded) Object.DestroyImmediate(rounded);
                    foreach(var m in materials)Object.DestroyImmediate(m);
                    Object.DestroyImmediate(image);
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
            var run=System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if(!string.IsNullOrEmpty(run))File.WriteAllText(Path.Combine(run,"validate.ok"),Application.unityVersion);
        }

        static void Ink(Texture2D image,int mode)
        {
            var src=image.GetPixels32();
            var dst=(Color32[])src.Clone();
            int width=image.width, radius=mode==2?4:mode==0?2:1;
            int Diff(Color32 a,Color32 b)=>Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b);
            for(int y=radius;y<image.height-radius;y++)
            for(int x=radius;x<width-radius;x++){
                int i=y*width+x;
                int delta=Mathf.Max(Diff(src[i-radius],src[i+radius]),Diff(src[i-radius*width],src[i+radius*width]));
                if(delta>125)dst[i]=Color32.Lerp(src[i],new Color32(39,29,39,255),Mathf.Clamp01((delta-125)/130f)*(mode==1?.62f:.92f));
            }
            image.SetPixels32(dst);
            image.Apply();
        }
    }
}
