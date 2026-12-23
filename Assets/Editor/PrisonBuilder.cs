using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NatureCalls.Camera;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static class PrisonBuilder
    {
        const string Art = "Assets/Art/Prison/";
        const string ScenePath = "Assets/Scenes/Prison.unity";
        const string Preview = "Artifacts/PrisonPreview/";
        static readonly Dictionary<string, Material> Materials = new();
        static readonly Dictionary<string, GameObject> Models = new();
        static readonly List<Transform> Covers = new();
        static readonly List<Transform> Barriers = new();
        // Centre of the death cell, the last one before the latrine.
        const float DeathZ = 9.98f;
        static readonly Color Cold = new(.52f,1,.76f);
        static readonly Color Warm = new(1,.82f,.42f);

        [MenuItem("NatureCalls/Build Prison")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Covers.Clear();
            Barriers.Clear();
            Prepare();
            var world = Node(null,"Prison").gameObject.AddComponent<Map.Playground>();
            world.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAppearanceSetup.PlayerPath);
            world.Camera = CameraRig(scene);
            world.StartOffline = true;
            var prison = world.gameObject.AddComponent<Map.Prison>();
            prison.Rules = Rules();
            prison.Meshes = new Mesh[3];
            prison.Uniforms = new Material[3];
            foreach (Core.PlayerBodyType body in Enum.GetValues(typeof(Core.PlayerBodyType)))
            {
                string file = Art+"Uniform/"+body;
                prison.Meshes[(int)body] = AssetDatabase.LoadAssetAtPath<Mesh>(file+".asset");
                prison.Uniforms[(int)body] = AssetDatabase.LoadAssetAtPath<Material>(file+".mat");
            }
            var config = new SerializedObject(world);
            config.FindProperty("startOfflineRoundOnDirectPlay").boolValue = true;
            config.ApplyModifiedPropertiesWithoutUndo();
            if (!world.PlayerPrefab.GetComponent<Network.PrisonSync>())
            {
                using var contents = new PrefabUtility.EditPrefabContentsScope(PlayerAppearanceSetup.PlayerPath);
                contents.prefabContentsRoot.AddComponent<Network.PrisonSync>();
            }
            world.Spawns = new Transform[4];
            for (int i=0;i<4;i++)
                world.Spawns[i] = Cell(i+1,i==1 ? -1 : 1,new[]{5.1f,5.1f,7.54f,DeathZ}[i]);
            // The fourth ordinary cell stays shut: there are three beds outside the death cell.
            Object.DestroyImmediate(Cell(0,-1,7.54f).gameObject);
            Rooms();
            Passage();
            Lighting();
            foreach (var root in scene.GetRootGameObjects())
            foreach (Transform child in root.transform)
            {
                if (!child.name.StartsWith("Squat_")) continue;
                var toilet = child.gameObject.AddComponent<Facility.Toilet>();
                var front = child.InverseTransformDirection(Vector3.back);
                toilet.OpenUseArea = Box(child,.98f,2.4f,1.65f,0,1,.48f,true);
                var paper = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Gallery/Props/Paper roll.prefab"),child);
                paper.transform.localPosition = new Vector3(.32f,.16f,.12f);
                PropSupportReview.RollStand(paper.transform, 0);
                toilet.Anchor = Node(child,"Anchor",front.x*.65f,0,front.z*.65f);
                toilet.Interior = Node(child,"Interior",0,.08f,0);
                child.gameObject.AddComponent<Map.PrisonSqueeze>();
                // Chain and button on the wall behind, clear of the tunnel mouth.
                var button = Block(child,0,-.52f,.13f,.05f,"Ochre",.72f,.13f,"Flush button");
                button.gameObject.layer = 0;
                button.gameObject.AddComponent<Facility.ToiletFlushButton>().SnapOnStart = false;
                button.GetComponent<Facility.ToiletFlushButton>().SetToilet(toilet);
            }
            Check(world);
            AssetDatabase.SaveAssets();
            Capture();
            if (!EditorSceneManager.SaveScene(scene,ScenePath)) throw new IOException(ScenePath);
            var run = Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if (!string.IsNullOrEmpty(run))
                File.WriteAllText(Path.Combine(run,"validate.ok"),Application.unityVersion+"\n");
        }

        static Map.MapRules Rules()
        {
            const string path = "Assets/Map/Rules/Prison.asset";
            var rules = AssetDatabase.LoadAssetAtPath<Map.MapRules>(path);
            if (!rules)
            {
                rules = ScriptableObject.CreateInstance<Map.MapRules>();
                AssetDatabase.CreateAsset(rules,path);
            }
            rules.BodyControl = Map.BodyControl.Gait;
            rules.GaitDifficulty = 2;
            rules.OverviewCamera = true;
            rules.Toileting = Map.ToiletingMode.Full;
            rules.Plumbing = Map.PlumbingMode.Network;
            rules.Round = Map.RoundMode.Prison;
            rules.PlayerPush = true;
            rules.PrisonSettings = new Core.PrisonSettings();
            var catalog = AssetDatabase.LoadAssetAtPath<Map.MapCatalog>("Assets/Resources/MapCatalog.asset");
            var maps = Enumerable.Range(0,catalog.Count).Select(i => catalog[i]).ToList();
            var entry = maps.Find(m => m.ScenePath == ScenePath);
            if (entry == null) maps.Add(entry = new Map.MapCatalog.Entry { ScenePath = ScenePath });
            entry.Rules = rules;
            entry.DisplayName = "监狱";
            entry.RoundSeconds = rules.PrisonSettings.Duration;
            catalog.SetMaps(maps.ToArray());
            EditorUtility.SetDirty(catalog);
            if (EditorBuildSettings.scenes.All(s => s.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath,true)).ToArray();
            rules.Roles = rules.UrgeWaves = rules.RandomEvents = false;
            rules.NeedsRateScale = 1;
            EditorUtility.SetDirty(rules);
            return rules;
        }

        static CameraController CameraRig(Scene scene)
        {
            var template = EditorSceneManager.OpenScene(Playground.ScenePath,OpenSceneMode.Additive);
            try
            {
                var source = template.GetRootGameObjects().SelectMany(r =>
                    r.GetComponentsInChildren<Map.Playground>(true)).Single().Camera;
                var rig = new GameObject("Local camera rig");
                SceneManager.MoveGameObjectToScene(rig,template);
                foreach (var r in new[]{source.transform.root,source.Eye.root,source.Shoulder.root,
                             source.FirstPerson.transform.root,source.ThirdPerson.transform.root}.Distinct())
                    r.SetParent(rig.transform,true);
                SceneManager.SetActiveScene(scene);
                var copy = Object.Instantiate(rig);
                copy.name = rig.name;
                var camera = copy.GetComponentInChildren<CameraController>(true);
                camera.Output.enabled = true;
                camera.Output.clearFlags = CameraClearFlags.SolidColor;
                camera.Output.backgroundColor = new Color(.025f,.046f,.089f);
                return camera;
            }
            finally { EditorSceneManager.CloseScene(template,true); }
        }

        static Material Finish(string key, string hex="#FFFFFF", bool uniform=false)
        {
            if (Materials.TryGetValue(key,out var mat)) return mat;
            var path = Art+(uniform?"Uniform/":"Materials/")+key+".mat";
            mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat,path);
            }
            ColorUtility.TryParseHtmlString(hex,out var tint);
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Smoothness",key is "Glass" or "Steel" or "Waste" ? .65f : .21f);
            mat.SetFloat("_Metallic",key is "Rust" or "Steel" ? .45f : 0);
            if (hex=="#FFFFFF")
            {
                var png = Art+(uniform?"Uniform/":"Textures/")+key+".png";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
                if (!texture) throw new FileNotFoundException(png);
                mat.SetTexture("_BaseMap",texture);
            }
            if (key=="Glow")
            {
                mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",tint*1.65f);
            }
            if (key is "Waste" or "Glass")
            {
                tint.a = key=="Glass" ? .29f : .77f;
                mat.SetColor("_BaseColor",tint);
                mat.SetFloat("_Surface",1);
                mat.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite",0);
                mat.SetOverrideTag("RenderType","Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetShaderPassEnabled("ShadowCaster",false);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return Materials[key]=mat;
        }

        static void Prepare()
        {
            Materials.Clear();
            Models.Clear();
            foreach (var dir in new[]{"Materials","Prefabs"})
                if (!AssetDatabase.IsValidFolder(Art+dir)) AssetDatabase.CreateFolder("Assets/Art/Prison",dir);
            Finish("Glow","#FFE8A6");
            Finish("Blanket","#455A60");
            Finish("Dark","#201D18");
            Finish("Ochre","#ECAD2C");
            Finish("Glass","#74B1BE");
            foreach (var path in Directory.GetFiles(Art+"Models","*.fbx").OrderBy(p=>p))
            {
                var key = Path.GetFileNameWithoutExtension(path);
                var root = new GameObject(key);
                try
                {
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\','/'));
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(model,root.transform);
                    var meshes = instance.GetComponentsInChildren<MeshRenderer>();
                    if (meshes.Length==0) throw new InvalidDataException(key);
                    foreach (var mesh in meshes)
                    {
                        mesh.sharedMaterials = mesh.sharedMaterials.Select(m=>Finish(m.name)).ToArray();
                        PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
                    }
                    // Keep imported hinge at zero even if the importer flips the lateral axis.
                    if (key=="Door" && meshes[0].bounds.center.x<0)
                    {
                        instance.transform.localRotation = Quaternion.Euler(0,180,0);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                    }
                    Models[key] = PrefabUtility.SaveAsPrefabAsset(root,Art+"Prefabs/"+key+".prefab");
                }
                finally { Object.DestroyImmediate(root); }
            }
            Uniform("Swift",.69f);
            Uniform("Balanced",.70f);
            Uniform("Tall",.74f);
        }

        // The source paint atlas reuses swatches across body parts. Preserve skin, hair and shoes.
        static void Uniform(string body,float shoulder)
        {
            Finish(body,uniform:true);
            var mesh = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Mesh>(
                "Assets/Art/Models/Characters/Characters-"+body+"-CoatSlots.asset"));
            mesh.name = body;
            var p = mesh.vertices;
            var uv = mesh.uv;
            // A front and a back triangle can share vertices. Split corners on the copy
            // so the blank badge is never interpolated across the side seam.
            var normals=mesh.normals;
            var tangents=mesh.tangents;
            var weights=mesh.boneWeights;
            var bind=mesh.bindposes;
            var bounds=mesh.bounds;
            var slots = new[]{new List<int>(),new List<int>()};
            var indices = mesh.triangles;
            var result=indices.Select(v=>uv[v]).ToArray();
            if (mesh.blendShapeCount!=0 || weights.Length!=p.Length)
                throw new InvalidDataException("Unexpected skin layout on "+body);
            float height = -bounds.min.z;
            for (int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i], b=indices[i+1], c=indices[i+2];
                int tile = (int)(4*uv[a].x)+4*(int)(4*uv[a].y);
                var center = (p[a]+p[b]+p[c])/3;
                float h = -center.z/height;
                bool cloth = tile==7 || ((tile is 0 or 1 or 6) && h>.28f && h<shoulder+.025f);
                var slot = slots[cloth?1:0];
                slot.Add(i); slot.Add(i+1); slot.Add(i+2);
                if (!cloth) continue;
                float offset = center.y<0 ? .25f : .75f;
                for (int j=i;j<i+3;j++)
                {
                    int v=indices[j];
                    result[j]=new Vector2(offset+p[v].x*.65f,-p[v].z/height*.72f/shoulder);
                }
            }
            mesh.Clear(false);
            mesh.vertices=indices.Select(v=>p[v]).ToArray();
            mesh.normals=indices.Select(v=>normals[v]).ToArray();
            if (tangents.Length==p.Length) mesh.tangents=indices.Select(v=>tangents[v]).ToArray();
            mesh.bindposes=bind;
            mesh.boneWeights=indices.Select(v=>weights[v]).ToArray();
            mesh.bounds=bounds;
            mesh.subMeshCount=2;
            mesh.uv=result;
            for (int i=0;i<2;i++) mesh.SetTriangles(slots[i],i,false);
            var path=Art+"Uniform/"+body+".asset";
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!old) AssetDatabase.CreateAsset(mesh,path);
            else
            {
                EditorUtility.CopySerialized(mesh,old);
                Object.DestroyImmediate(mesh);
            }
        }

        static Transform Node(Transform parent,string name,float x=0,float y=0,float z=0,float yaw=0)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=new Vector3(x,y,z);
            t.localRotation=Quaternion.Euler(0,yaw,0);
            return t;
        }

        static Transform Put(Transform parent,string model,float x,float y,float z,float yaw=0,
            string name=null,Vector3? scale=null,string surface=null)
        {
            var t=Node(parent,name??model,x,y,z,yaw);
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(Models[model],t);
            if (scale.HasValue)
            {
                obj.transform.localScale=scale.Value;
                PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
            }
            if (surface!=null)
                foreach (var r in obj.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterial=Finish(surface);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            return t;
        }

        static BoxCollider Box(Transform t,float w,float h,float d,float x=0,float y=0,float z=0,bool trigger=false)
        {
            var box=t.gameObject.AddComponent<BoxCollider>();
            box.center=new Vector3(x,y,z);
            box.size=new Vector3(w,h,d);
            box.isTrigger=trigger;
            return box;
        }

        static Transform Block(Transform t,float x,float z,float w,float d,string surface="Paint",
            float y=1.2f,float h=2.4f,string name="Wall",bool solid=true)
        {
            var piece=Put(t,name=="Floor"?"Floor":"Wall",x,y,z,0,name,new Vector3(w,h,d),surface);
            if (solid) Box(piece,w,h,d);
            return piece;
        }

        static void Deck(Transform t,float x,float z,float w,float d,float height=2.4f,string ground="Concrete")
        {
            Block(t,x,z,w,d,ground,-.08f,.16f,"Floor");
            if (height>0) Covers.Add(Block(t,x,z,w,d,"Concrete",height+.09f,.18f,"Ceiling"));
        }

        static Transform Cell(int id,int s,float z)
        {
            bool death = z == DeathZ;
            var cell=Node(null,id==0 ? "Disused cell" : "Cell_"+id);
            Deck(cell,s*2.60f,z,3.36f,2.2f);
            float rear=s*4.16f;
            Block(cell,rear,z+.565f,.24f,1.07f,"Graffiti");
            if (death)
            {
                // A nook behind the bunk, with a barred window and a rope into the latrine.
                Deck(cell,2.60f,11.54f,3.36f,.92f);
                Box(Node(cell,"Bounds",2.54f,1.2f,10.44f),3,2.4f,3.12f,trigger:true);
                Block(cell,rear,z-1.035f,.24f,.13f);
                Block(cell,rear,z-.47f,.24f,1,"Paint",1.85f,1.1f);
                Block(cell,rear,11.6f,.24f,1.04f);
                Barriers.Add(Breach(cell,"DigWall",rear,z-.47f,-90));
                cell.Find("DigWall").gameObject.AddComponent<Map.PrisonDig>();
                var window=Node(cell,"Window",1.475f,0,12);
                Block(window,0,0,.95f,.24f,"Paint",.5f,1,"Sill");
                Covers.Add(Block(window,0,0,.95f,.24f,"Paint",2.05f,.7f,"Head"));
                for (int i=0;i<7;i++) Block(window,-.4f+i*.133f,0,.03f,.03f,"Rust",1.35f,.7f,"Bar",false);
                Box(Node(window,"Bars",0,1.35f,0),.95f,.7f,.06f);
                var rope=Node(cell,"Rope",2.2f,1.45f,11.82f);
                Block(rope,0,0,.035f,.035f,"Ochre",.25f,1.4f,"Line",false);
                Block(rope,0,0,.09f,.09f,"Rust",-.5f,.12f,"Grip",false);
                Box(rope,.2f,1.3f,.12f,0,.1f,0,true);
                rope.gameObject.AddComponent<Map.PrisonRope>();
                var pot=Put(cell,"Bucket",1.3f,.01f,11.5f,0,"Chamber pot");
                Box(pot,.37f,.35f,.37f,0,.175f);
                var item=pot.gameObject.AddComponent<Map.ChamberPot>();
                item.PromptLabel="端起便桶";
                item.PickupHeightOffset=.3f;
            }
            else
            {
                if (id>0) Box(Node(cell,"Bounds",s*2.54f,1.2f,z),3,2.4f,2.2f,trigger:true);
                Block(cell,rear,z-.535f,.24f,1.13f);
                Put(cell,"Sink",s*3.83f,.87f,z+.69f,-90*s);
            }
            var bunk=Put(cell,"Bunk",s*2.2f,0,z+.64f,90);
            Box(bunk,.82f,1.8f,2,0,.9f);
            Put(cell,"Mattress",s*2.2f,.38f,z+.64f,90);
            Put(cell,"Mattress",s*2.2f,1.38f,z+.64f,90,"Upper mattress");
            Block(cell,s*1.22f,z-.44f,.095f,1.03f,"Ochre",.004f,.008f,"RollCallLine",false);

            float line=s*.92f;
            Gate(cell,"Door",line,z+.1f,s>0?0:180,90).ClosedYaw=90;
            Block(cell,line,z-1.06f,.24f,.08f,"Rust");
            Covers.Add(Block(cell,line,z-.46f,.24f,1.12f,"Paint",2.34f,.12f,"Lintel"));
            for (int i=0;i<9;i++)
                Block(cell,line,z+.18f+i*.11f,.038f,.038f,"Rust",name:"Bar",solid:false);
            foreach (float y in new[]{.06f,1,2.22f})
                Block(cell,line,z+.60f,.062f,1,"Rust",y,.064f,"Rail",false);
            Box(Node(cell,"Bars",line,1.2f,z+.60f),.08f,2.4f,1);
            if (id==0) Object.DestroyImmediate(cell.Find("Door").GetComponent<Map.PrisonGate>());
            return Node(null,"Spawn_"+id,s*2.32f,.025f,z-.46f,-90*s);
        }

        // The leaf swings, the collider keeps the closed pose and is switched on and off.
        static Map.PrisonGate Gate(Transform parent,string name,float x,float z,float open,float closed)
        {
            var hinge=Node(parent,name,x,0,z);
            var gate=hinge.gameObject.AddComponent<Map.PrisonGate>();
            gate.Leaf=Put(hinge,"Door",0,0,0,closed,"Leaf");
            var way=Quaternion.Euler(0,closed,0)*Vector3.right;
            gate.Solid=Box(hinge,Mathf.Abs(way.x)*1.12f+.12f*Mathf.Abs(way.z),2.25f,Mathf.Abs(way.z)*1.12f+.12f*Mathf.Abs(way.x),way.x*.55f,1.125f,way.z*.55f);
            gate.OpenYaw=open;
            gate.ClosedYaw=closed;
            return gate;
        }

        // One metre of loose wall. Both ends of the tunnel open together.
        static Transform Breach(Transform parent,string name,float x,float z,float yaw)
        {
            var dig=Node(parent,name,x,0,z,yaw);
            Box(Put(dig,"Plug",0,.65f,0,0,"Intact",new Vector3(1,1.3f,.24f)),1,1.3f,.24f);
            Put(dig,"Breach",0,0,0,0,"Broken").gameObject.SetActive(false);
            dig.gameObject.AddComponent<Facility.ProgressPoint>();
            return dig;
        }

        static T Supply<T>(Transform parent,string prefab,float x,float z,float yaw) where T:Facility.Item
        {
            var item=(GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Gallery/Props/"+prefab+".prefab"),parent);
            item.transform.localPosition=new Vector3(x,.01f,z);
            item.transform.localRotation=Quaternion.Euler(0,yaw,0);
            return item.GetComponent<T>();
        }

        static void Rooms()
        {
            var hall=Node(null,"Corridor");
            for (int i=0;i<6;i++) Deck(hall,0,1+i*2,1.84f,2);
            Put(hall,"Drain",0,0,6);
            for (int i=0;i<12;i++) Put(hall,"Pipes",-.69f,2.09f,i+.5f);
            var latrine=Node(null,"Latrine");
            Deck(latrine,0,13.5f,4,3);
            Block(latrine,-1.62f,15.12f,1.24f,.24f);
            Block(latrine,1.12f,15.12f,2.24f,.24f);
            Block(latrine,-.5f,15.12f,1,.24f,"Paint",1.85f,1.1f);
            Deck(latrine,-.5f,15.12f,1,.24f,0);
            Barriers.Add(Breach(latrine,"Hole",-.5f,15.12f,180));
            Box(Node(latrine,"Bounds",0,1.2f,13.5f),4,2.4f,3,trigger:true);
            for (int i=0;i<2;i++) Put(latrine,"Squat",-1.5f+2*i,0,14.42f,180,"Squat_"+(i+1));
            Gate(latrine,"Gate",-.55f,12,-90,0);
            Block(latrine,-1.395f,12,1.69f,.24f);
            Block(latrine,.775f,12,.45f,.24f);
            Block(latrine,3.115f,12,2.33f,.24f);
            Covers.Add(Block(latrine,0,12,1.1f,.24f,"Paint",2.34f,.12f,"Lintel"));
            Put(latrine,"Shower",1.47f,0,14.9f,180);
            Put(latrine,"Drain",.91f,0,13.46f);
            foreach (int s in new[]{-1,1})
            {
                Block(hall,s*.92f,.65f,.24f,1.3f);
                Block(hall,s*.92f,3.18f,.24f,1.16f);
                Covers.Add(Block(hall,s*.92f,1.95f,.24f,1.3f,"Paint",2.34f,.12f,"Lintel"));
                foreach (float z in new[]{3.88f,6.32f,8.76f})
                    Block(hall,s*2.54f,z,3.48f,.24f,z==6.32f?"Graffiti":"Marks");
                Block(latrine,s*2.12f,13.5f,.24f,3);
            }
            Box(Node(hall,"Bounds",0,1.2f,6),1.84f,2.4f,12,trigger:true);
            Block(hall,-.92f,10.44f,.24f,3.12f);
            Block(hall,.92f,11.54f,.24f,.92f);
            Block(hall,.92f,1.95f,.24f,1.3f,"Marks");
            var laundry=Node(null,"Laundry");
            Box(Node(laundry,"Bounds",-2.48f,1.2f,2),3.12f,2.4f,2.5f,trigger:true);
            Deck(laundry,-2.54f,2,3,2.5f);
            Deck(laundry,-.98f,1.95f,.12f,1.3f);
            Block(laundry,-4.16f,2,.24f,2.98f);
            foreach (float z in new[]{.63f,3.37f}) Block(laundry,-2.54f,z,3,.24f);
            var mop=Supply<Facility.Mop>(laundry,"Tools-Mop",-3.8f,2.0f,90);
            // The Detained takes it out of whoever's hands it is in, so the control follows the mop.
            Node(laundry,"Seize").gameObject.AddComponent<Map.PrisonSeize>();
            mop.PromptLabel="拿取拖把";
            Supply<Facility.Plunger>(laundry,"Tools-DrainAuger",-3.75f,1.15f,90);
            Put(laundry,"ToothbrushRack",-1.99f,1.2f,3.16f,180);

            var guard=Node(null,"GuardBooth");
            Deck(guard,0,-1.12f,2.6f,2.24f);
            Block(guard,0,-2.36f,3.08f,.24f);
            foreach (int s in new[]{-1,1}) Block(guard,s*1.42f,-1.12f,.24f,2.24f);
            Block(guard,0,-.12f,2.6f,.24f,"Paint",.45f,.9f);
            Block(guard,0,-.12f,2.6f,.03f,"Glass",1.65f,1.5f,"Window");
            Box(Put(guard,"Desk",0,0,-.64f),1.43f,.8f,.64f,0,.4f);
            Put(guard,"Speaker",.53f,2.1f,.025f);
            // The Detained reports here, in front of the window.
            var post=Node(guard,"Post",0,.025f,.9f);
            foreach (float x in new[]{-.62f,.62f}) Block(post,x,0,.08f,1,"Ochre",-.02f,.008f,"Mark",false);
            foreach (float z in new[]{-.5f,.5f}) Block(post,0,z,1.24f,.08f,"Ochre",-.02f,.008f,"Mark",false);
            var search=Put(guard,"Searchlight",0,1.86f,.21f);
            var spot=LightAt(search,"Beam",0,0,.24f,Warm,6,11);
            spot.type=LightType.Spot;
            spot.spotAngle=31;
            spot.transform.localRotation=Quaternion.Euler(12,0,0);

        }

        static void Passage()
        {
            // Behind the death cell and the latrine. One person wide on purpose: two who meet have to back out.
            var chase=Node(null,"Chase");
            var bounds=Node(chase,"Bounds");
            Deck(chase,4.68f,12.46f,.8f,7.16f,1.3f);
            Box(bounds,.92f,1.3f,7.16f,4.62f,.65f,12.46f,true);
            Deck(chase,1.64f,15.64f,5.28f,.8f,1.3f);
            Box(bounds,5.28f,1.3f,.92f,1.64f,.65f,15.58f,true);
            Block(chase,4.68f,8.76f,.8f,.24f,"Concrete",.65f,1.3f);
            Block(chase,5.2f,12.46f,.24f,7.64f,"Concrete",.65f,1.3f);
            Block(chase,4.16f,13.68f,.24f,3.12f,"Concrete",.65f,1.3f);
            Block(chase,3.14f,15.12f,1.8f,.24f,"Concrete",.65f,1.3f);
            Block(chase,2.04f,16.16f,6.32f,.24f,"Concrete",.65f,1.3f);
            Block(chase,-1.12f,15.64f,.24f,.8f,"Concrete",.65f,1.3f);
            for (int i=0;i<7;i++) Put(chase,"Pipes",4.99f,1.07f,9.4f+i);
        }

        static Light LightAt(Transform parent,string name,float x,float y,float z,Color color,float power,float range)
        {
            var light=Node(parent,name,x,y,z).gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=range;
            light.intensity=power;
            light.color=color;
            return light;
        }

        static void Lighting()
        {
            RenderSettings.skybox=null;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.19f,.235f,.26f);
            RenderSettings.reflectionIntensity=.18f;
            var lights=Node(null,"Lights");
            for (int i=0;i<5;i++)
            {
                var tube=Put(lights,"Fluorescent",0,2.36f,1.1f+i*2.47f,0,"Fluorescent_"+(i+1));
                var bulb=tube.gameObject.AddComponent<Light>();
                bulb.type=LightType.Point;
                bulb.color=i==3?Warm:Cold;
                bulb.range=3.6f;
                bulb.intensity=1.75f;
                bulb.shadows=LightShadows.Soft;
                foreach (var r in tube.GetComponentsInChildren<Renderer>()) r.shadowCastingMode=ShadowCastingMode.Off;
            }
            foreach (var cell in new[]{new Vector2(1,5.1f),new Vector2(-1,5.1f),new Vector2(1,7.54f),new Vector2(1,DeathZ)})
                LightAt(lights,"Cell",cell.x*2.51f,2.12f,cell.y-.37f,cell.y==DeathZ?Warm:Cold,1.5f,2.64f);
            for (int i=0;i<3;i++) LightAt(lights,"Utility",4.68f,1.09f,9.6f+i*2.6f,Warm,.31f,2.25f);
            LightAt(lights,"Utility",1.4f,1,15.64f,Warm,.4f,3.5f);
            LightAt(lights,"Wash",0,2,13.46f,Cold,2.4f,3.4f);
            LightAt(lights,"Laundry",-2.54f,2,2,Warm,1.5f,2.8f);
            LightAt(lights,"Desk",0,1.55f,-1.44f,Warm,.55f,1.72f);
        }

        static void Scan(string label,float x,float z,float endX,float endZ,float height,float radius)
        {
            var start=new Vector3(x,0,z);
            var end=new Vector3(endX,0,endZ);
            int n=Mathf.CeilToInt(Vector3.Distance(start,end)/.05f);
            for (int i=0;i<=n;i++)
            {
                var p=Vector3.Lerp(start,end,(float)i/n);
                var hits=Physics.OverlapCapsule(p+Vector3.up*(radius+.006f),p+Vector3.up*(height-radius+.006f),
                    radius,~0,QueryTriggerInteraction.Ignore);
                if (hits.Length!=0 || !Physics.Raycast(p+Vector3.up*.08f,Vector3.down,.1f,~0,QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException($"{label} at {p:F3} blocked by {hits.FirstOrDefault()?.name ?? "missing floor"}");
            }
        }

        static void Check(Map.Playground world)
        {
            var player=world.PlayerPrefab.GetComponent<Player.Movement>();
            float r=player.GetComponent<CharacterController>().radius;
            float crouch=player.SquattingHeight;
            // The doors stand open for most of the day.
            foreach (var gate in Object.FindObjectsByType<Map.PrisonGate>(FindObjectsSortMode.None)) gate.Solid.enabled=false;
            Physics.SyncTransforms();
            Scan("Corridor",0,.5f,0,13.5f,player.StandingHeight,r);
            Scan("Laundry",-2.3f,1.95f,0,1.95f,2.25f,r);
            Scan("Rope",3.62f,9.5f,3.62f,11.48f,player.StandingHeight,r);
            Scan("Rope",3.62f,11.48f,1.95f,11.48f,player.StandingHeight,r);
            foreach (var spawn in world.Spawns)
                Scan(spawn.name,spawn.position.x,spawn.position.z,0,spawn.position.z,2.25f,r);
            try
            {
                foreach (var wall in Barriers)
                {
                    wall.Find("Intact").gameObject.SetActive(false);
                    wall.Find("Broken").gameObject.SetActive(true);
                }
                Physics.SyncTransforms();
                Scan("DigWall",2.32f,DeathZ-.47f,4.68f,DeathZ-.47f,crouch,r);
                Scan("Chase",4.68f,DeathZ-.47f,4.68f,15.64f,crouch,r);
                Scan("Chase",4.68f,15.64f,-.5f,15.64f,crouch,r);
                Scan("Hole",-.5f,15.64f,-.5f,13.5f,crouch,r);
            }
            finally
            {
                foreach (var wall in Barriers)
                {
                    wall.Find("Broken").gameObject.SetActive(false);
                    wall.Find("Intact").gameObject.SetActive(true);
                }
                foreach (var gate in Object.FindObjectsByType<Map.PrisonGate>(FindObjectsSortMode.None)) gate.Solid.enabled=true;
                Physics.SyncTransforms();
            }
            Debug.Log("Prison clearance passed");
        }

        static void Capture()
        {
            Directory.CreateDirectory(Preview);
            var camera=Node(null,"Prison review").gameObject.AddComponent<UnityEngine.Camera>();
            camera.enabled=false;
            camera.nearClipPlane=.025f;
            camera.fieldOfView=74;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.026f,.043f,.072f);
            var rt=RenderTexture.GetTemporary(1350,900,24);
            var old=RenderTexture.active;
            var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            void Shot(string name,Vector3 eye,Vector3 target)
            {
                camera.transform.position=eye;
                camera.transform.LookAt(target);
                camera.targetTexture=rt;
                camera.Render();
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                image.Apply();
                File.WriteAllBytes(Preview+"unity-"+name+".png",image.EncodeToPNG());
            }
            try
            {
                foreach (var cover in Covers) cover.gameObject.SetActive(false);
                camera.orthographic=true;
                camera.orthographicSize=10;
                Shot("layout",new Vector3(.4f,26,6.8f),new Vector3(.4f,0,6.81f));
                camera.orthographic=false;
                foreach (var cover in Covers) cover.gameObject.SetActive(true);
                Shot("corridor",new Vector3(.21f,1.52f,3.16f),new Vector3(-.14f,1.32f,8));
                Shot("cell",new Vector3(1.69f,1.54f,4.37f),new Vector3(3.59f,1.04f,5.23f));
                Shot("latrine",new Vector3(.25f,1.61f,11.8f),new Vector3(0,.64f,14.37f));
                Shot("death",new Vector3(3.8f,1.54f,9.1f),new Vector3(1.7f,.9f,10.2f));
                Shot("rope",new Vector3(3.7f,1.54f,11.4f),new Vector3(1.6f,1.3f,11.9f));
                Shot("laundry",new Vector3(-1.2f,1.54f,1.95f),new Vector3(-3.7f,.6f,1.8f));
                Shot("post",new Vector3(0,1.6f,3.6f),new Vector3(0,.6f,.2f));
                Shot("chase",new Vector3(4.68f,.88f,9.6f),new Vector3(4.68f,.6f,14));
            }
            finally
            {
                foreach (var cover in Covers) cover.gameObject.SetActive(true);
                camera.targetTexture=null;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
