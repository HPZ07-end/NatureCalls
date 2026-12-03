using System;
using System.IO;
using System.Linq;
using NatureCalls.Camera;
using NatureCalls.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    // Static authoring geometry and route markers; no visitor gameplay.
    public static partial class PalaceBuilder
    {
        public const string ScenePath = "Assets/Scenes/Palace.unity";
        private const string MaterialsPath = "Assets/Materials/Palace";
        private const float Wall = .24f, DoorHeight = 2.8f;
        public const float UpperLevel = 1.8f;
        private const float StairStart = 2f, StairEnd = 5.6f;
        private readonly struct Zone
        {
            public readonly string Name, Color;
            public readonly Rect Bounds;
            public readonly float Height;
            public float Elevation => Name == "Entrance hall" ? 0 : UpperLevel;
            public Zone(string name,float x,float z,float w,float d,float h,string color)
            { Name=name;Bounds=new Rect(x,z,w,d);Height=h;Color=color; }
        }
        private readonly struct Opening
        {
            public readonly string Name;
            public readonly bool AlongX;
            public readonly float Line,Center,Width;
            public Opening(string name,bool along,float line,float center,float width=1.8f)
            {Name=name;AlongX=along;Line=line;Center=center;Width=width;}
            public Vector3 Position => AlongX?new Vector3(Center,UpperLevel,Line):new Vector3(Line,UpperLevel,Center);
        }
        private static readonly Zone[] Zones = {
            new("Entrance hall",-11,0,22,6,5.4f,"#B5ADA0"),
            new("Central salon",-8,6,16,12,5.4f,"#CBC1AF"),
            new("West gallery",-11,6,3,12,4.2f,"#A8ADB2"),
            new("East gallery",8,6,3,22,4.2f,"#A8ADB2"),
            new("Library",-18,6,7,12,4.6f,"#ABA896"),
            new("Dining room",11,6,7,12,4.6f,"#B6A49B"),
            new("Bedchamber",-18,18,11,10,4.6f,"#BAA9AE"),
            new("Wardrobe",-7,18,6,10,4.2f,"#ABA99D"),
            new("Bathroom",-1,18,6,10,4.2f,"#9EAFB3"),
            new("WC",5,18,3,10,4.2f,"#A3B5A9"),
            new("Pantry",11,18,7,5,4.2f,"#B4AA98"),
            new("Kitchen",11,23,7,5,4.2f,"#A2ACAA"),
            new("North service corridor",-21,28,42,4,4.2f,"#989DA4"),
            new("West service corridor",-21,6,3,22,4.2f,"#989DA4"),
            new("East service corridor",18,6,3,22,4.2f,"#989DA4")
        };
        private static readonly Opening[] Openings = {
            new("Foyer to salon",true,6,0,3.6f),
            new("Foyer west",true,6,-9.5f,2.2f),new("Foyer east",true,6,9.5f,2.2f),
            new("Salon west",false,-8,11,2.4f),new("Salon east",false,8,11,2.4f),
            new("Library platform",false,-11,8,2),new("Dining platform",false,11,8,2),
            new("Bedroom south",true,18,-13,2),new("Wardrobe south",true,18,-4),
            new("Bath south",true,18,2),new("WC south",true,18,6.5f,1.4f),
            new("Bedroom wardrobe",false,-7,23,1.6f),new("Wardrobe bath",false,-1,23,1.6f),
            new("Bath WC",false,5,23,1.4f),new("Library service",false,-18,10),
            new("Bedroom service",false,-18,24),new("Dining service",false,18,10),
            new("Pantry gallery",false,11,20.5f),new("Pantry kitchen",true,23,15),
            new("Kitchen service",false,18,25.5f),new("Bedroom north",true,28,-13),
            new("Wardrobe north",true,28,-4),new("Bath north",true,28,2),
            new("WC north",true,28,6.5f,1.4f),new("Gallery north",true,28,9.5f,2.2f),
            new("Kitchen north",true,28,15),new("West service north",true,28,-19.5f,2.2f),
            new("East service north",true,28,19.5f,2.2f)
        };

        [MenuItem("NatureCalls/Build Palace")]
        public static void Build()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!AssetDatabase.IsValidFolder(MaterialsPath))AssetDatabase.CreateFolder("Assets/Materials","Palace");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Palace").transform;
            var walls=Node(root,"Walls",Vector3.zero);
            var wallMat=Mat("Walls","#C4C1BA");var roofMat=Mat("Ceiling","#C6C7C5");
            foreach(var zone in Zones)
            {
                var room=Node(root,zone.Name,Vector3.zero);var r=zone.Bounds;
                Box(room,"Floor",new Vector3(r.center.x,zone.Elevation-.15f,r.center.y),new Vector3(r.width,.3f,r.height),Mat(zone.Name,zone.Color));
                Box(room,"Ceiling",new Vector3(r.center.x,zone.Elevation+zone.Height+.12f,r.center.y),new Vector3(r.width,.24f,r.height),roofMat);
                Label(room,zone.Name+$"  {r.width:0.#} x {r.height:0.#} m",new Vector3(r.center.x,zone.Elevation+.025f,r.center.y),true);
                for(float z=r.yMin+2;z<r.yMax;z+=5)
                for(float x=r.xMin+2;x<r.xMax;x+=6)
                {
                    var light=Node(room,"Greybox fill",new Vector3(x,zone.Elevation+zone.Height-.5f,z)).gameObject.AddComponent<Light>();
                    light.type=LightType.Point;light.range=9;light.intensity=zone.Name.Contains("corridor") ? .63f : .32f;light.color=new Color(1,.95f,.85f);
                }
            }
            // Union shared boundaries, then cut real apertures instead of overlapping wall boxes.
            foreach(bool along in new[]{true,false})
            foreach(float line in Zones.SelectMany(z=>along?new[]{z.Bounds.yMin,z.Bounds.yMax}:new[]{z.Bounds.xMin,z.Bounds.xMax}).Distinct())
            {
                var breaks=Zones.SelectMany(z=>along?new[]{z.Bounds.xMin,z.Bounds.xMax}:new[]{z.Bounds.yMin,z.Bounds.yMax})
                    .Concat(Openings.Where(o=>o.AlongX==along&&o.Line==line).SelectMany(o=>new[]{o.Center-o.Width/2,o.Center+o.Width/2})).Distinct().OrderBy(x=>x).ToArray();
                for(int i=0;i<breaks.Length-1;i++)
                {
                    float a=breaks[i],b=breaks[i+1],mid=(a+b)/2;
                    var touching=Zones.Where(z=>along?(z.Bounds.yMin==line||z.Bounds.yMax==line)&&mid>z.Bounds.xMin&&mid<z.Bounds.xMax:(z.Bounds.xMin==line||z.Bounds.xMax==line)&&mid>z.Bounds.yMin&&mid<z.Bounds.yMax).ToArray();
                    if(touching.Length==0)continue;
                    float h=touching.Max(z=>z.Elevation+z.Height);
                    float bottom=touching.Min(z=>z.Elevation);
                    float floor=touching.Max(z=>z.Elevation);
                    bool door=Openings.Any(o=>o.AlongX==along&&o.Line==line&&mid>o.Center-o.Width/2&&mid<o.Center+o.Width/2);
                    float low=door?floor+DoorHeight:bottom;
                    if(door&&floor>bottom)
                        Box(walls,"Raised threshold support",along?new Vector3(mid,(floor+bottom)/2,line):new Vector3(line,(floor+bottom)/2,mid),along?new Vector3(b-a,floor-bottom,Wall):new Vector3(Wall,floor-bottom,b-a),wallMat);
                    Box(walls,door?"Door lintel":"Wall",along?new Vector3(mid,(low+h)/2,line):new Vector3(line,(low+h)/2,mid),along?new Vector3(b-a,h-low,Wall):new Vector3(Wall,h-low,b-a),wallMat);
                }
            }
            BuildEntranceStairs(root);
            var doors=Node(root,"Door apertures",Vector3.zero);
            foreach(var o in Openings)Node(doors,o.Name+$" ({o.Width:0.#} m)",o.Position);
            PrepareArt();
            Furnish(root);
            PalaceRepairSetup.ConfigureScene(scene);
            var spawns=Node(root,"Spawn points",Vector3.zero);
            var world=new GameObject("Playground").AddComponent<Map.Playground>();
            world.PlayerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAppearanceSetup.PlayerPath);
            world.Spawns=Enumerable.Range(0,4).Select(i=>Node(spawns,"Spawn "+(i+1),new Vector3(-2.25f+i*1.5f,.04f,.9f))).ToArray();
            world.StartOffline=true; // Direct play remains a layout practice; catalog entry uses the existing match flow.
            world.Camera=CopyCamera(scene);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.44f,.43f,.42f);RenderSettings.fog=false;
            LobbyFlowBuilder.AddMatchHud();
            PalacePropSetup.ConfigureScene(scene);
            Verify();
            RegisterMap();
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Could not save Palace");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                Capture(root,world.Camera.Output);
            Debug.Log($"PALACE_ART_SCENE_OK | {Zones.Length} zones | {Openings.Length} apertures | ceilings | no route markers | four practice spawns");
        }
        public static void Verify()
        {
            Physics.SyncTransforms();
            foreach(var zone in Zones)
            {
                var p=new Vector3(zone.Bounds.center.x,zone.Elevation+1,zone.Name=="Entrance hall"?1.2f:zone.Bounds.center.y);
                if(!Physics.Raycast(p,Vector3.down,out var floor,1.2f)||floor.collider.name!="Floor")throw new Exception(zone.Name+" floor missing");
                if(!Physics.Raycast(p,Vector3.up,out var roof,5)||roof.collider.name!="Ceiling")throw new Exception(zone.Name+" ceiling missing");
            }
            foreach(var o in Openings)
                if(Physics.CheckCapsule(o.Position+Vector3.up*.4f,o.Position+Vector3.up*1.95f,.32f))throw new Exception(o.Name+" aperture blocked");
        }
        private static void RegisterMap()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<MapCatalog>(LobbyFlowBuilder.MapCatalogPath);
            var entries=Enumerable.Range(0,catalog.Count).Select(i=>catalog[i]).ToList();
            var entry=entries.SingleOrDefault(e=>e.ScenePath==ScenePath);
            if(entry==null){entry=new MapCatalog.Entry{ScenePath=ScenePath};entries.Add(entry);}
            entry.DisplayName="Palace";
            entry.RoundSeconds=Map.PalaceRound.Duration;
            catalog.SetMaps(entries.ToArray());EditorUtility.SetDirty(catalog);
            EditorBuildSettings.scenes=EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)
                .Append(new EditorBuildSettingsScene(ScenePath,true)).ToArray();
        }
        private static void BuildEntranceStairs(Transform root)
        {
            var stairs=Node(root,"Entrance stairs",Vector3.zero);
            var material=Mat("Stair treads","#BEB7A8");var rails=Mat("Stair rails","#8F969D");
            foreach(var x in new[]{0f,-9.5f,9.5f})
            {
                string name=x==0?"Central stair":x<0?"West stair":"East stair";
                float width=x==0?3.6f:2.2f;
                var flight=Node(stairs,name,Vector3.zero);
                for(int i=0;i<12;i++)
                {
                    float top=(i+1)*.15f;
                    Box(flight,$"Step {i+1:00}",new Vector3(x,top/2,StairStart+(i+.5f)*.3f),new Vector3(width,top,.3f),material);
                    Box(flight,"Tread edge",new Vector3(x,top+.005f,StairStart+i*.3f+.025f),new Vector3(width,.01f,.05f),rails);
                    Object.DestroyImmediate(flight.GetChild(flight.childCount-1).GetComponent<Collider>());
                }
                Box(flight,"Upper landing",new Vector3(x,UpperLevel-.15f,5.86f),new Vector3(width,.3f,.52f),material);
                for(int side=-1;side<=1;side+=2)
                {
                    var rail=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                    rail.name="Handrail";rail.SetParent(flight,false);
                    rail.position=new Vector3(x+side*(width/2+.09f),UpperLevel/2+.95f,(StairStart+StairEnd)/2);
                    rail.localScale=new Vector3(.12f,.12f,Mathf.Sqrt(UpperLevel*UpperLevel+3.6f*3.6f));
                    rail.rotation=Quaternion.Euler(-Mathf.Atan2(UpperLevel,3.6f)*Mathf.Rad2Deg,0,0);
                    rail.GetComponent<Renderer>().sharedMaterial=rails;
                    for(int i=0;i<=4;i++)
                    {
                        float z=StairStart+i*.9f,baseY=UpperLevel*i/4;
                        Box(flight,"Rail post",new Vector3(x+side*(width/2+.09f),baseY+.475f,z),new Vector3(.1f,.95f,.1f),rails);
                    }
                }
            }
            // The first three metres of each upper gallery form the library/dining landing.
            foreach(float x in new[]{-9.5f,9.5f})
                Node(stairs,x<0?"West platform to library":"East platform to dining",new Vector3(x,UpperLevel,7.5f));
        }
        private static CameraController CopyCamera(Scene scene)
        {
            var template=EditorSceneManager.OpenScene(Playground.ScenePath,OpenSceneMode.Additive);
            var source=template.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Map.Playground>(true)).Single().Camera;
            var rig=new GameObject("Local camera rig");SceneManager.MoveGameObjectToScene(rig,template);
            foreach(var r in new[]{source.transform.root,source.Eye.root,source.Shoulder.root,source.FirstPerson.transform.root,source.ThirdPerson.transform.root}.Distinct())r.SetParent(rig.transform,true);
            SceneManager.SetActiveScene(scene);var copy=Object.Instantiate(rig);copy.name=rig.name;
            EditorSceneManager.CloseScene(template,true);var camera=copy.GetComponentInChildren<CameraController>(true);camera.Output.enabled=true;return camera;
        }
        private static Transform Node(Transform parent,string name,Vector3 p)
        {var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=p;return t;}
        private static void Box(Transform parent,string name,Vector3 p,Vector3 size,Material mat)
        {var t=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;t.name=name;t.SetParent(parent,false);t.localPosition=p;t.localScale=size;t.GetComponent<Renderer>().sharedMaterial=mat;}
        private static Material Mat(string name,string color)
        {
            var path=MaterialsPath+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            ColorUtility.TryParseHtmlString(color,out var c);m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.05f);EditorUtility.SetDirty(m);return m;
        }
        private static void Label(Transform parent,string text,Vector3 p,bool floor)
        {
            var t=Node(parent,"Label",p);if(floor)t.localRotation=Quaternion.Euler(90,0,0);
            var label=t.gameObject.AddComponent<TextMesh>();label.text=text;label.characterSize=.16f;label.fontSize=40;label.anchor=TextAnchor.MiddleCenter;label.color=new Color(.12f,.13f,.15f);
            if((parent.name.Contains("corridor")&&!parent.name.StartsWith("North"))||parent.name.EndsWith("gallery"))t.localRotation=Quaternion.Euler(90,0,90);
            if(parent.name=="WC")label.characterSize=.10f;
            t.gameObject.SetActive(false); // Default font is an overlay shader; use labels only in plan previews.
        }
        private static void Capture(Transform root,UnityEngine.Camera source)
        {
            Directory.CreateDirectory("Artifacts/PalacePreview");var temp=new GameObject("Preview camera");
            var camera=temp.AddComponent<UnityEngine.Camera>();camera.CopyFrom(source);camera.enabled=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.18f,.20f,.23f);
            var roofs=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Ceiling").ToArray();
            var lintels=root.Find("Palace art").Cast<Transform>().Where(t=>t.name=="Door lintel finish")
                .SelectMany(t=>t.GetComponentsInChildren<MeshRenderer>()).ToArray();
            var labels=root.GetComponentsInChildren<TextMesh>(true);
            try
            {
                foreach(var r in roofs)r.enabled=false;
                foreach(var r in lintels)r.enabled=false;
                foreach(var label in labels)label.gameObject.SetActive(true);
                camera.transform.SetPositionAndRotation(new Vector3(0,55,16),Quaternion.Euler(90,0,0));camera.orthographic=true;camera.orthographicSize=24;Shot(camera,"layout");
                foreach(var label in labels)label.gameObject.SetActive(false);
                foreach(var r in lintels)r.enabled=true;
                foreach(var r in roofs)r.enabled=true;camera.orthographic=false;camera.fieldOfView=75;
                camera.transform.SetPositionAndRotation(new Vector3(0,1.65f,1.2f),Quaternion.identity);Shot(camera,"entrance");
                camera.transform.SetPositionAndRotation(new Vector3(0,3.8f,1),Quaternion.Euler(12,-45,0));Shot(camera,"west-stairs");
                camera.transform.SetPositionAndRotation(new Vector3(0,3.8f,1),Quaternion.Euler(12,45,0));Shot(camera,"east-stairs");
                camera.transform.SetPositionAndRotation(new Vector3(0,UpperLevel+1.65f,8),Quaternion.Euler(-12,0,0));Shot(camera,"salon");
                camera.transform.SetPositionAndRotation(new Vector3(6.5f,UpperLevel+1.65f,19.5f),Quaternion.identity);Shot(camera,"wc");
                camera.transform.SetPositionAndRotation(new Vector3(-13f,UpperLevel+1.65f,8.6f),Quaternion.Euler(0,-18,0));Shot(camera,"library");
                camera.transform.SetPositionAndRotation(new Vector3(14f,UpperLevel+1.65f,9.5f),Quaternion.Euler(0,4,0));Shot(camera,"dining");
                camera.transform.SetPositionAndRotation(new Vector3(-11.9f,UpperLevel+1.65f,19.3f),Quaternion.Euler(0,-25,0));Shot(camera,"bedchamber");
                camera.transform.SetPositionAndRotation(new Vector3(2,UpperLevel+1.65f,22.4f),Quaternion.Euler(0,-22,0));Shot(camera,"bath");
                camera.transform.SetPositionAndRotation(new Vector3(14.5f,UpperLevel+1.65f,23.7f),Quaternion.Euler(0,-23,0));Shot(camera,"kitchen");
                camera.transform.SetPositionAndRotation(new Vector3(15f,UpperLevel+1.65f,21.65f),Quaternion.Euler(0,145,0));Shot(camera,"pantry");
                camera.transform.SetPositionAndRotation(new Vector3(-4.2f,UpperLevel+1.65f,20f),Quaternion.Euler(0,0,0));Shot(camera,"wardrobe");
                camera.transform.SetPositionAndRotation(new Vector3(19.5f,UpperLevel+1.65f,30f),Quaternion.Euler(0,-90,0));Shot(camera,"service");
            }
            finally{foreach(var r in roofs)r.enabled=true;foreach(var r in lintels)r.enabled=true;foreach(var label in labels)label.gameObject.SetActive(false);Object.DestroyImmediate(temp);}
        }
        private static void Shot(UnityEngine.Camera camera,string name)
        {
            var rt=RenderTexture.GetTemporary(1400,1000,24);var old=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            var texture=new Texture2D(1400,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1400,1000),0,0);texture.Apply();
            File.WriteAllBytes("Artifacts/PalacePreview/"+name+".png",texture.EncodeToPNG());Object.DestroyImmediate(texture);
            camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        }
    }
}
