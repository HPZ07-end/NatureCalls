using UnityEngine;

namespace NatureCalls.Archive
{
    internal sealed partial class ModelPreviewRenderer
    {
        Transform set, prop,beam;
        Material timber,metal;
        internal void Stage(int i,Transform reader)
        {
            Show("portrait",reader);
            Articulate(reader,i);
            foreach(var light in stage.GetComponentsInChildren<Light>())light.intensity*=.52f;
            var rt=Image;camera.targetTexture=null;rt.Release();Object.Destroy(rt);
            camera.targetTexture=Image=new RenderTexture(980,600,24);Image.Create();
            camera.orthographicSize=1.35f;
            camera.backgroundColor=ArchiveController.Accent(i)*.36f;
            pivot.localScale=Vector3.one*.88f;
            set=new GameObject("Engraving").transform;set.SetParent(stage.transform,false);set.localPosition=Vector3.forward*5;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            timber=new Material(shader){color=i switch{0=>new Color(.56f,.65f,.54f),1=>new Color(.45f,.11f,.16f),2=>new Color(.28f,.36f,.32f),_=>new Color(.19f,.35f,.46f)}};
            metal=new Material(shader){color=ArchiveController.Accent(i)};
            void Box(float x,float y,float z,float w,float h,float d,bool bright)
            {
                var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.GetComponent<Collider>().enabled=false;Object.Destroy(g.GetComponent<Collider>());
                g.layer=31;g.transform.SetParent(set,false);g.transform.localPosition=new(x,y,z);
                g.transform.localScale=new(w,h,d);g.GetComponent<Renderer>().sharedMaterial=bright?metal:timber;
            }
            Box(0,0,1.45f,6,4,.1f,false);Box(0,-1.15f,0,6,.22f,4,false);
            for(int n=-3;n<=3;n++)
            {
                Box(n*.84f,0,1.27f,i==1?.115f:.024f,3,.12f,true);
                if(i==2)Box(n*.75f+.23f,0,-.64f,.048f,3,.08f,false);
                if(i==3)Box(n*.84f,.96f,1.2f,.56f,.08f,.12f,true);
            }
            for(int n=-1;n<=1;n++) Box(0,n*.96f,1.28f,6,.04f,.08f,true);
            if(i==1)
            {
                Box(0,-1.022f,0,5,.04f,1,true);
                for(int n=-2;n<=2;n++)
                {
                    Box(n*.84f,.86f,1.1f,.24f,.16f,.22f,true);
                    Box(n*.84f,-.87f,1.1f,.24f,.16f,.22f,true);
                }
            }
            var asset=ArchiveModels.Model(i==1?"Coffee":i==3?"rail":"pit",set);
            prop=asset.transform;
            var parts=asset.GetComponentsInChildren<Renderer>();
            if(parts.Length>0)
            {
                var bounds=parts[0].bounds;
                foreach(var r in parts){bounds.Encapsulate(r.bounds);r.gameObject.layer=31;}
                float size=(i==1?.29f:i==3?.83f:.94f)/Mathf.Max(.01f,bounds.extents.magnitude);
                prop.localScale=Vector3.one*size;
                prop.localPosition=(set.position-bounds.center)*size;
            }
            var mount=new GameObject("Prop").transform;mount.SetParent(set,false);
            prop.SetParent(mount,false);prop=mount;
            var lamp=new GameObject("Watch").AddComponent<Light>();
            lamp.cullingMask=1<<31;lamp.range=3;lamp.intensity=1.4f;lamp.color=ArchiveController.Accent(i);
            beam=lamp.transform;beam.SetParent(set,false);
        }
        internal void Animate(int i,bool done)
        {
            float a=Time.unscaledTime*Mathf.PI/3,s=Mathf.Sin(a),c=Mathf.Cos(a);
            Pose(i,done,a);
            beam.localPosition=new(2*s,.63f,-.95f);
            prop.localPosition=new(1.12f,-.46f,.3f);
            float x=done?1: - .52f+.56f*s, y=done?-.32f:-.08f+.042f*Mathf.Sin(8*a), yaw=208+48*c, roll=0, bow=0;
            if(done){yaw=207;bow=5*s;}
            if(i==1)
            {
                x=done?0:1.22f*s;y=-.06f+.036f*Mathf.Sin(8*a);yaw=done?180:180-66*c;
                bow=done?18*(1-c):8;prop.localPosition=new(x+.33f,y+.16f,-.28f);
            }
            if(i==2&&!done){x=-.23f+.08f*s;y=-.08f; yaw=180+24*s;bow=5*c;}
            if(i==3){x=done?.12f:-.42f+.6f*s;y=done?0:.29f*c;roll=done?6:43*s;prop.localPosition=new(1,.08f,.09f);}
            pivot.localPosition=new(x,y,5);pivot.localRotation=Quaternion.Euler(bow,yaw,roll);
            camera.transform.localRotation=Quaternion.Euler(0,1.8f*s,0);
        }
        void ClearScene(){if(timber)Object.Destroy(timber);if(metal)Object.Destroy(metal);}
    }
}
