using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NatureCalls.Editor
{
    public static partial class PalaceBuilder
    {
        private static Texture2D grain, impression, weave, boards, stoneware, damask, porcelain, tapestry, windowLight, garden, winter;

        // Periodic fields keep the kneaded surface seamless. Colour and relief share coordinates.
        private static void MakeSurfaces()
        {
            const int n=512;
            var body=new Color32[n*n];
            var relief=new Color32[n*n];
            var wool=new Color32[n*n];
            var wood=new Color32[n*n];
            var stone=new Color32[n*n];
            var silk=new Color32[n*n];
            var blueFelt=new Color32[n*n];
            var tiles=new Color32[n*n];
            var daylight=new Color32[n*n];
            var outdoors=new Color32[n*n];
            var snow=new Color32[n*n];
            var height=new float[n*n];
            float Noise(float x,float y,int size)
            {
                float u=x*size,v=y*size;
                return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(u,v),Mathf.PerlinNoise(u-size,v),x),
                    Mathf.Lerp(Mathf.PerlinNoise(u,v-size),Mathf.PerlinNoise(u-size,v-size),x),y);
            }
            for(int i=0;i<body.Length;i++)
            {
                float u=(i%n)/(float)n,v=(i/n)/(float)n;
                float a=Noise(u,v,6)-.5f,b=Noise(u,v,27)-.5f,c=Noise(u,v,92)-.5f;
                // Short, bent tool strokes fade into the grain between pinched patches.
                float tool=Mathf.Cos(Mathf.PI*2*(41*u+27*v+2.1f*a+.23f*b))*Mathf.SmoothStep(0,1,Mathf.Abs(a)*3.4f);
                float tone=Mathf.Clamp01(.946f+a*.115f+b*.085f+c*.046f+tool*.013f);
                height[i]=a*.91f+b*.36f+c*.105f+tool*.047f;
                body[i]=new Color(tone,tone,tone);
                float y=v*8,x=u*2+Mathf.Floor(y)*.375f;
                float dx=Mathf.Abs(Mathf.Repeat(x,1)-.5f),dy=Mathf.Abs(Mathf.Repeat(y,1)-.5f);
                float inset=Mathf.Clamp01(Mathf.Min((.5f-dx)*145,(.5f-dy)*40));
                float tint=.07f*Mathf.Sin(3.141593f*Mathf.Floor(x)+Mathf.Floor(y)*1.7f);
                float striation=.018f*Mathf.Sin(2*Mathf.PI*(v*49+1.1f*a+.25f*b));
                wood[i]=new Color(.65f+tint,.421f+tint,.295f+tint)*((.68f+.32f*inset)*(tone+striation));
                float tile=Mathf.Max(Mathf.Abs(u-.5f),Mathf.Abs(v-.5f));
                float edge=Mathf.Clamp01((.5f-tile)*130);
                stone[i]=new Color(.89f,.79f,.65f)*((.81f+.19f*edge)*tone);
                float px=u-.5f,py=v-.5f;
                float angle=Mathf.Atan2(py,px),r=Mathf.Sqrt(px*px+py*py);
                float petal=.217f+.035f*Mathf.Cos(angle*12);
                var cream=new Color(.91f,.724f,.564f);
                var russet=new Color(.53f,.158f,.23f);
                var peacock=new Color(.26f,.405f,.41f);
                var gilt=new Color(.87f,.57f,.305f);
                var pigment=russet;
                if(r<petal) pigment=peacock;
                if(Mathf.Abs(r-petal)<.008f || Mathf.Abs(r-.158f)<.005f) pigment=cream;
                if(r<.093f+.03f*Mathf.Cos(angle*8))pigment=gilt;
                if(r<.045f+.013f*Mathf.Sin(angle*8))pigment=russet;
                if(Mathf.Abs(r-.325f-.03f*Mathf.Sin(angle*16))<.005f) pigment=gilt;
                if(Mathf.Abs(r-.33f)<.044f*Mathf.Cos(angle*16))pigment=cream;
                if(tile>.412f) pigment=peacock;
                if(tile>.47f) pigment=russet;
                float run=Mathf.Min(Mathf.Abs(px),Mathf.Abs(py));
                if(Mathf.Abs(tile-.442f-.016f*Mathf.Cos(run*122))<.006f) pigment=cream;
                if(Mathf.Abs(tile-.402f)<.006f||Mathf.Abs(tile-.481f)<.006f) pigment=gilt;
                float corner=new Vector2(Mathf.Abs(px)-.315f,Mathf.Abs(py)-.315f).magnitude;
                float phi=Mathf.Atan2(Mathf.Abs(py)-.315f,Mathf.Abs(px)-.315f);
                if(corner<.061f+.022f*Mathf.Sin(phi*7))pigment=cream;
                if(corner<.033f) pigment=peacock;
                // Fine inlaid leaves around the outer field and a quieter bedroom colourway.
                if(r>.24f && r<.279f && Mathf.Cos(24*angle)>.53f && r>petal) pigment=gilt;
                if(r<.137f && r>.068f && Mathf.Cos(8*angle)<-.51f) pigment=cream;
                wool[i]=pigment*tone;
                float floret=.31f+.068f*Mathf.Cos(angle*8);
                Color ground=new Color(.376f,.488f,.52f);
                Color sky=new Color(.48f,.57f,.593f);
                Color petalTint=new Color(.737f,.415f,.407f);
                Color thread=tile>.421f?pigment:ground;
                if(r<floret) thread=sky;
                if(Mathf.Abs(r-floret)<.011f || Mathf.Abs(r-.397f)<.006f)thread=cream;
                if(r<floret*.59f) thread=petalTint;
                if(Mathf.Abs(r-.23f)<.028f*Mathf.Cos(16*angle) || Mathf.Abs(r-.145f)<.043f*Mathf.Sin(8*angle))thread=gilt;
                if(r<.072f+.021f*Mathf.Sin(angle*8))thread=cream;
                if(corner<.043f+.014f*Mathf.Sin(6*phi))thread=petalTint;
                blueFelt[i]=thread*tone;
                // Self-colour pressed botanical motif in the silk panels.
                float sx=Mathf.Abs(Mathf.Repeat(2*u+.5f*Mathf.Floor(2*v),1)-.5f);
                float sy=Mathf.Repeat(2*v,1)-.5f;
                float vine=Mathf.Abs(sx-.275f-.12f*Mathf.Sin(sy*6.283185f));
                float leaf=new Vector2((sx-.13f+.17f*sy)*2.8f,sy+.07f).magnitude;
                float motif=vine<.019f || (leaf<.205f && leaf>.12f) || Mathf.Abs(sy)+sx*2.1f<.28f ? .08f:0;
                silk[i]=Color.white*(tone-motif);
                float bevel=Mathf.Clamp01((.5f-tile)*80);
                Color ceramic=Color.Lerp(new Color(.74f,.85f,.86f),Color.white,bevel);
                if(Mathf.Abs(tile-.445f)<.009f || r<.14f+.044f*Mathf.Cos(8*angle))ceramic=new Color(.55f,.71f,.76f);
                if(r<.062f)ceramic=cream;
                tiles[i]=ceramic*tone;
                // A soft-edged three-by-four projection, with broad bars that survive the cookie atlas.
                float barX=Mathf.Abs(Mathf.Repeat(u*3,1)-.5f);
                float barY=Mathf.Abs(Mathf.Repeat(v*4,1)-.5f);
                float inside=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.49f,.38f,Mathf.Max(barX,barY)));
                daylight[i]=Color.white*(.27f+.73f*inside);
                float horizon=.254f+.069f*Mathf.Sin(u*9)+.028f*Mathf.Sin(u*30)+a*.038f;
                var day=Color.Lerp(new Color(.995f,.934f,.795f),new Color(.57f,.775f,.902f),Mathf.Clamp01(v-.21f));
                var foliage=Color.Lerp(new Color(.52f,.67f,.54f),new Color(.81f,.849f,.649f),v*3+a*.25f);
                float cloud=Mathf.SmoothStep(0,1,Mathf.Clamp01((a+.4f*b-.052f)*4));
                day=Color.Lerp(day,Color.white,cloud*.33f);
                // Cold sky, distant ridge and three staggered layers of snow-laden firs.
                var vista=Color.Lerp(new Color(.99f,.88f,.75f),new Color(.35f,.61f,.85f),v);
                if(v<horizon+.19f)vista=new Color(.65f,.76f,.88f)*tone;
                for(int layer=0;layer<3;layer++)
                {
                    float tree=u*(9-3*layer)+.37f*layer;
                    float trunk=Mathf.Floor(tree);
                    float h=.27f+Mathf.PerlinNoise(trunk*.67f,layer+.3f)*.34f;
                    float t=(v-.19f+.04f*layer)/h;
                    float w=Mathf.Abs(Mathf.Repeat(tree,1)-.5f);
                    float branch=Mathf.Repeat(t*5,1);
                    float branchEdge=(1-t)*.37f+.15f*(1-branch)+b*.08f;
                    if(t>0 && t<1 && w<branchEdge)
                        vista=Color.Lerp(new Color(.39f,.56f,.64f),new Color(.12f,.31f,.34f),layer*.5f)*tone;
                    if(t>0 && t<1 && w<branchEdge && (branch>.66f || t>.93f))
                        vista=new Color(.9f,.95f,1)*tone;
                }
                if(v<.19f+.036f*Mathf.Sin(u*7)+.024f*a)vista=new Color(.85f,.92f,1)*tone;
                snow[i]=c>.31f?Color.white:vista;
                outdoors[i]=Color.Lerp(foliage,day,Mathf.SmoothStep(0,1,Mathf.InverseLerp(horizon-.045f,horizon+.047f,v)))*(.97f+.035f*b);
            }
            for(int i=0;i<body.Length;i++)
            {
                int row=i/n*n;
                float x=height[row+(i+n-1)%n]-height[row+(i+1)%n];
                float y=height[(i+height.Length-n)%height.Length]-height[(i+n)%height.Length];
                var v=new Vector3(x*2.6f,y*2.6f,1).normalized;
                relief[i]=new Color(v.x*.5f+.5f,v.y*.5f+.5f,v.z*.5f+.5f);
            }
            Texture2D Save(string label,Color32[] pixels,bool normal=false)
            {
                string path=ArtPath+"/Textures/"+label+".png";
                var image=new Texture2D(n,n,TextureFormat.RGB24,false);
                image.SetPixels32(pixels);
                image.Apply();
                var png=image.EncodeToPNG();
                Object.DestroyImmediate(image);
                if(!File.Exists(path)||!File.ReadAllBytes(path).SequenceEqual(png))
                {
                    File.WriteAllBytes(path,png);
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                }
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
                importer.wrapMode=TextureWrapMode.Repeat;
                importer.anisoLevel=8;
                importer.mipmapEnabled=true;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            grain=Save("PressedClay",body);
            impression=Save("ClayImprint",relief,true);
            garden=Save("Garden sky",outdoors);
            winter=Save("Winter park",snow);
            windowLight=Save("Window projection",daylight);
            weave=Save("Rosette",wool);
            tapestry=Save("Tapestry",blueFelt);
            damask=Save("Damask",silk);
            porcelain=Save("Delft",tiles);
            boards=Save("ClayOak",wood);
            stoneware=Save("HoneyStone",stone);
        }

        private static void DaylightPane(GameObject frame,bool snowy)
        {
            var pane=frame.GetComponentsInChildren<MeshRenderer>().Single(r=>r.sharedMaterial.name=="Glass");
            var filter=pane.GetComponent<MeshFilter>();
            string path=ArtPath+"/InteractionMeshes/WindowPane.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)
            {
                mesh=Object.Instantiate(filter.sharedMesh);
                mesh.name="Window pane";
                var local=frame.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                var points=mesh.vertices.Select(p=>local.MultiplyPoint3x4(p)).ToArray();
                var b=new Bounds(points[0],Vector3.zero);
                foreach(var p in points) b.Encapsulate(p);
                mesh.uv=points.Select(p=>new Vector2(Mathf.Lerp(.016f,.984f,(p.x-b.min.x)/b.size.x),
                    Mathf.Lerp(.016f,.984f,(p.y-b.min.y)/b.size.y))).ToArray();
                AssetDatabase.CreateAsset(mesh,path);
            }
            filter.sharedMesh=mesh;
            var glass=Finish(snowy?"Winter glass":"Morning glass","#D3E4EA",smoothness:.32f,emission:true);
            glass.SetTexture("_BaseMap",snowy?winter:garden);
            glass.SetTexture("_EmissionMap",snowy?winter:garden);
            glass.SetColor("_EmissionColor",new Color(.58f,.60f,.63f));
            pane.sharedMaterial=glass;
        }

        private static Material Clay(string name,string hex,Vector2 repeat,Texture2D texture=null,float strength=.44f)
        {
            var m=Finish(name,hex,smoothness:.18f);
            ApplyClay(m,repeat,texture,strength);
            return m;
        }

        private static void ApplyClay(Material m,Vector2 repeat,Texture2D texture,float strength)
        {
            m.SetTexture("_BaseMap",texture!=null?texture:grain);
            m.SetTextureScale("_BaseMap",repeat);
            m.SetTexture("_BumpMap",impression);
            m.SetFloat("_BumpScale",strength);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
        }

        private static void InstallVault(Transform room,Zone zone)
        {
            var r=zone.Bounds;
            var origin=new Vector3(r.center.x,zone.Elevation+zone.Height,r.center.y);
            var vault=Place(room,zone.Domed?"FanDome":"CovedVault",origin,0,
                new Vector3(r.width*.1f,zone.Rise/3,r.height*.1f));
            vault.name="Vault";
            var shell=vault.GetComponentsInChildren<MeshFilter>().Single(m=>m.GetComponent<Renderer>().sharedMaterial.name=="Ivory");
            shell.gameObject.AddComponent<MeshCollider>().sharedMesh=shell.sharedMesh;
            var trim=ArtMaterials["Gilt"];
            foreach(int side in new[]{-1,1})
            {
                void Moulding(float x,float z,float width,float depth)
                {
                    var band=Place(room,"SoftBlock",new Vector3(x,origin.y-zone.Rise-.09f,z),0,new Vector3(width,.18f,depth));
                    Paint(band,trim);
                }
                Moulding(r.center.x,r.center.y+side*(r.height/2-.18f),r.width-.2f,.32f);
                Moulding(r.center.x+side*(r.width/2-.18f),r.center.y,.32f,r.height-.2f);
            }
            if(zone.Name is "State dining" or "Winter garden" or "Entrance porch")return;
            var chain=Place(room,"SoftBlock",origin-Vector3.up*(zone.Height-zone.Suspension)*.5f,
                0,new Vector3(.053f,zone.Height-zone.Suspension+.07f,.053f));
            chain.name="Pendant chain";
            Paint(chain,ArtMaterials["Walnut"]);
            if(zone.Height<6)return;
            var bounce=Node(room,"Cove bounce",origin-Vector3.up*(zone.Rise+1.3f)).gameObject.AddComponent<Light>();
            bounce.type=LightType.Spot;
            bounce.transform.rotation=Quaternion.Euler(-90,0,0);
            bounce.spotAngle=155;
            bounce.innerSpotAngle=110;
            bounce.color=new Color(1,.88f,.68f);
            bounce.range=12;
            bounce.intensity=zone.Domed?17:6;
            foreach(int sign in new[]{-1,1})
            {
                bool chamber=zone.Name is "Royal suite" or "Bedchamber";
                var offset=new Vector3(sign*r.width*.26f,-zone.Rise-(chamber?.67f:1.8f),0);
                var grazing=Node(room,"Reflected light",origin+offset).gameObject.AddComponent<Light>();
                grazing.type=LightType.Point;
                grazing.range=Mathf.Min(10,r.width*.68f);
                grazing.intensity=chamber?.87f:zone.Domed?2.9f:1.95f;
                grazing.color=new Color(1,.865f,.68f);
            }
        }
    }
}
