using System;
using System.Linq;
using NatureCalls.Facility;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static partial class GalleryBuilder
    {
        private static T PlaceProp<T>(Transform room, string label, Vector3 position, string model, string prompt,
            float yaw = 0, float scale = 1) where T : Item
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(model);
            var root = new GameObject(name);
            var art = model.EndsWith(".fbx", StringComparison.Ordinal)
                ? Model(root.transform, model, Vector3.zero) : ArtModel(root.transform, model, Vector3.zero);
            art.localScale = Vector3.one * scale;
            FitCollider(root.transform);
            var item = root.AddComponent<T>();
            item.PromptLabel = prompt;
            item.PickupHeightOffset = .58f;
            if (item is PlaceableItem placeable) placeable.FloorOnly = item is Bucket || name == "RococoScreen" || name == "ExpressionistDivider";
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(SaveProp(root), room);
            placed.name = label;
            placed.transform.localPosition = position;
            placed.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            return placed.GetComponent<T>();
        }

        private static GameObject SaveProp(GameObject root)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Art + "Props/" + root.name + ".prefab");
            Object.DestroyImmediate(root);
            if (prefab == null) throw new InvalidOperationException("Unable to save Gallery prop.");
            return prefab;
        }

        private static void ConnectMirrors(Transform shell, UnityEngine.Camera viewer)
        {
            const string source = "Assets/Materials/DressingRoom/Mirror";
            var material = AssetDatabase.LoadAssetAtPath<Material>(source + ".mat");
            var texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(source + ".renderTexture");
            foreach (var filter in shell.GetComponentsInChildren<MeshFilter>(true).Where(f =>
                         f.name.StartsWith("Mirror glass", StringComparison.Ordinal) || f.name == "Recessed mirror"))
            {
                var art = filter.transform.parent;
                var original = filter.sharedMesh;
                var plane = Node(art, "Reflection surface", Vector3.zero);
                plane.SetPositionAndRotation(filter.transform.TransformPoint(original.bounds.center) - art.forward*.012f, art.rotation);
                var points = original.vertices.Select(point => plane.InverseTransformPoint(filter.transform.TransformPoint(point))).ToArray();
                for (int i=0;i<points.Length;i++) points[i].z = 0;
                float width = points.Max(point => point.x) - points.Min(point => point.x);
                float height = points.Max(point => point.y) - points.Min(point => point.y);
                var faces = original.triangles;
                if (Vector3.Cross(points[faces[1]]-points[faces[0]],points[faces[2]]-points[faces[0]]).z > 0)
                    Array.Reverse(faces);
                var path = Art + "Props/" + art.name + "Reflection.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null)
                {
                    mesh = new Mesh { name = art.name + " Reflection" };
                    AssetDatabase.CreateAsset(mesh, path);
                }
                mesh.Clear();
                mesh.vertices = points;
                mesh.uv = points.Select(point => new Vector2(.5f-point.x/width,.5f+point.y/height)).ToArray();
                mesh.triangles = faces;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                plane.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var surface = plane.gameObject.AddComponent<MeshRenderer>();
                surface.sharedMaterial = material;
                surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                surface.receiveShadows = false;
                filter.GetComponent<Renderer>().enabled = false;
                var camera = Node(art, "Reflection camera", Vector3.zero).gameObject.AddComponent<UnityEngine.Camera>();
                camera.enabled = false;
                camera.allowHDR = false;
                camera.targetTexture = texture;
                var mirror = art.gameObject.AddComponent<PlanarMirror>();
                mirror.Surface = surface;
                mirror.Size = new Vector2(width,height);
                mirror.ReflectionCamera = camera;
                mirror.ViewerCamera = viewer;
            }
        }

        private static void Rug(Transform room, string name, Vector3 position, Vector2 size, Material middle, Material border)
        {
            var root = new GameObject(name);
            Block(root.transform, "Woven wool", new Vector3(0,.006f,0), new Vector3(size.x,.012f,size.y), middle, false);
            foreach (int side in new[] { -1, 1 })
            {
                Block(root.transform, "Woven edge", new Vector3(side * (size.x*.5f-.032f),.013f,0), new Vector3(.023f,.003f,size.y-.045f), border, false);
                Block(root.transform, "Woven edge", new Vector3(0,.013f,side * (size.y*.5f-.032f)), new Vector3(size.x-.05f,.003f,.023f), border, false);
            }
            var shape = root.AddComponent<BoxCollider>();
            shape.size = new Vector3(size.x,.034f,size.y);
            shape.isTrigger = true;
            var item = root.AddComponent<PlaceableItem>();
            item.FloorOnly = true;
            item.PromptLabel = "搬起地垫";
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(SaveProp(root), room);
            placed.transform.localPosition = position;
        }

        private static void BuildCurtains(Transform room, Material oak, Material gilt)
        {
            var rod = Node(room, "Curtain assembly", new Vector3(0,0,4.31f));
            var open = ArtModel(rod, "RococoCurtain", Vector3.zero);
            open.localScale = new Vector3(1.42f,1,1);
            var drawn = Node(rod, "Drawn curtain leaves", Vector3.zero);
            var velvet = Surface("Crimson velvet", "#801C26");
            var fold = Surface("Crimson fold highlight", "#A32D31");
            foreach (int side in new[] { -1, 1 })
            {
                Block(rod, "Carved curtain support", new Vector3(side*2.83f,1.15f,.019f), new Vector3(.15f,2.3f,.17f), oak);
                Block(drawn, "Velvet leaf", new Vector3(side*1.59f,1.14f,0), new Vector3(1.80f,2.13f,.04f), velvet, false);
                for (int i = 0; i < 12; i++)
                {
                    var x = side*(.76f + i*.148f);
                    Block(drawn, "Velvet fold", new Vector3(x,1.16f,-.022f), new Vector3(.046f,2.09f,.031f), i%2==0 ? fold : velvet, false);
                }
            }
            Block(rod, "Gilt rail", new Vector3(0,2.28f,0), new Vector3(5.84f,.050f,.046f), gilt, false);
            drawn.gameObject.SetActive(false);
            var target = Node(rod, "Curtain tieback", new Vector3(-1.71f,1.04f,-.095f));
            var shape = target.gameObject.AddComponent<BoxCollider>();
            shape.isTrigger = true;
            shape.size = new Vector3(.34f,.42f,.21f);
            var curtain = target.gameObject.AddComponent<Curtain>();
            curtain.OpenLeaves = open.gameObject;
            curtain.DrawnLeaves = drawn.gameObject;
            curtain.TiePoint = target;
            curtain.TieRibbon = Block(target, "Fastened linen", new Vector3(0,0,-.09f), new Vector3(.22f,.056f,.048f),
                Surface("Curtain linen", "#E8C692"), false).gameObject;
            curtain.TieRibbon.SetActive(false);
        }

        private static void DrawPalaceBorder(Transform room, Material gilt, Material rose)
        {
            foreach (int sign in new[] { -1, 1 })
            {
                Block(room, "Marble inlay", new Vector3(sign*3.64f,.004f,3.58f), new Vector3(.068f,.007f,6.13f), gilt, false);
                Block(room, "Marble inlay", new Vector3(0,.004f,3.58f+sign*3.06f), new Vector3(7.28f,.007f,.068f), gilt, false);
                for (int i = 0; i < 10; i++)
                {
                    var motif = Block(room,"Inlaid petal",new Vector3(sign*3.64f,.009f,.75f+i*.61f),new Vector3(.116f,.007f,.116f),rose,false);
                    motif.localRotation = Quaternion.Euler(0,45,0);
                }
            }
        }

        private static void ConfigureParkDetails(Transform room, Material timber)
        {
            var copper = Surface("Park patinated copper", "#835538");
            var enamel = Surface("Park iron grate", "#5C4236");
            var terra = Surface("Plein air brick plinth", "#A95C3E", Pattern("Terracotta"), new Vector2(4, .4f));
            Block(room, "Brick rear plinth", new Vector3(0,.38f,7.44f), new Vector3(9.8f,.76f,.05f), terra, false);
            Block(room, "Copper main", new Vector3(-.34f,2.04f,7.39f), new Vector3(8.93f,.067f,.067f), copper, false);
            foreach (float x in new[] { -3.32f,1.4f,3.0f })
            {
                Block(room, "Copper feed", new Vector3(x,1.60f,7.385f), new Vector3(.052f,.89f,.061f), copper, false);
                Block(room, "Copper union", new Vector3(x,1.68f,7.367f), new Vector3(.106f,.079f,.096f), copper, false);
            }
            foreach (float h in new[] { .45f, .98f, 1.52f })
                Block(room, "Supply shelf", new Vector3(-4.33f,h,2.91f), new Vector3(.77f,.073f,1.58f), timber);
            Block(room, "Supply backboard", new Vector3(-4.72f,1.09f,2.91f), new Vector3(.09f,2.13f,1.58f), timber);
            ArtModel(room, "Toiletries", new Vector3(-4.34f,1.56f,2.45f), 90);
            ArtModel(room, "FoldedLinen", new Vector3(-4.27f,1.56f,3.19f), 90);
            ArtModel(room, "FoldedLinen", new Vector3(-4.23f,.49f,2.99f), 90);
            PlaceRoll(room, new Vector3(-4.27f,1.075f,3.15f), false);
            PlaceRoll(room, new Vector3(-4.17f,1.075f,3.43f), false);
            PlaceProp<ClothStrip>(room, "Cloth strip", new Vector3(-4.26f,1.03f,2.49f), "FoldedLinen", "拿取布条", 90, .82f);
            PlaceProp<Bucket>(room, "Enamel bucket", new Vector3(-4.0f,0,1.46f), "Tools/Tools-Bucket.fbx", "拿取水桶");
            var mop = PlaceProp<Mop>(room, "Mop in wall clip", new Vector3(-4.65f,0,3.86f), "Tools/Tools-Mop.fbx", "拿取拖把", 12);
            PlaceProp<Wrench>(room, "Wrench", new Vector3(-4.27f,.53f,2.43f), "Tools/Tools-Wrench.fbx", "拿取扳手", 90);
            PlaceProp<Plunger>(room, "Plunger", new Vector3(-4.58f,0,1.97f), "Tools/Tools-DrainAuger.fbx", "拿取疏通器", 90);
            var box = Model(room, "Tools/Tools-Toolbox.fbx", new Vector3(-4.48f,0,1.15f), 90);
            FitCollider(box);
            var toolbox = box.gameObject.AddComponent<Toolbox>();
            toolbox.Mop = mop;
            toolbox.DiscoverTools = false;
            toolbox.StartWithToolsStored = false;
            var bin = Model(room, "Facilities/Facilities-WasteBin.fbx", new Vector3(4.45f,0,2.73f), -90);
            FitCollider(bin);
            ArtModel(room, "TowelRail", new Vector3(4.88f,1.33f,5.19f), 90);
            ArtModel(room, "SoapDispenser", new Vector3(4.87f,1.03f,3.64f), 90);
            ArtModel(room, "Toiletries", new Vector3(4.68f,.95f,4.55f), 90);
            Drain(room, new Vector3(2.81f, .009f, 5.28f), enamel);
            ArtModel(room, "TowelRail", new Vector3(-1.32f,1.41f,7.33f));
            for (int i = 0; i < 5; i++)
            {
                var mark = Block(room, "Incised paint mark", new Vector3(-.39f+i*.112f,1.33f+(i%2)*.09f,7.438f),
                    new Vector3(.28f,.026f,.013f), copper, false);
                mark.localRotation = Quaternion.Euler(0,0,i%2==0 ? 43 : -21);
            }
        }

        private static void Drain(Transform room, Vector3 position, Material material)
        {
            var drain = Node(room,"Floor grate",position);
            Block(drain,"Drain recess",Vector3.zero,new Vector3(.34f,.014f,.34f),Surface("Drain shadow","#302A2C"),false);
            for(int i=-2; i<=2; i++) Block(drain,"Grate bar",new Vector3(0,.009f,i*.061f),new Vector3(.31f,.014f,.023f),material,false);
        }

        private static void ConfigureWarpedDetails(Transform room)
        {
            var copper = Surface("Bent copper", "#9E603E");
            ArtModel(room,"ExpressionistRiser",new Vector3(-4.69f,0,1.25f),90);
            var pipe = ArtModel(room,"ExpressionistPipe",new Vector3(-1.79f,1.21f,7.24f));
            pipe.localScale = new Vector3(2.60f,.79f,1f);
            var drop = Block(room,"Bent pipe to handwheel",new Vector3(.50f,2.06f,7.145f),new Vector3(.069f,1.26f,.071f),copper,false);
            drop.localRotation=Quaternion.Euler(0,0,11);
            PlaceProp<PlaceableItem>(room,"Warped divider",new Vector3(-2.05f,0,4.55f),"ExpressionistDivider","搬动隔板",40);
            ArtModel(room,"SoapDispenser",new Vector3(-4.79f,1.28f,3.06f),-90).localRotation *= Quaternion.Euler(0,0,-12);
            var bin = ArtModel(room,"ExpressionistBin",new Vector3(-4.32f,0,1.68f));
            FitCollider(bin);
            foreach (float x in new[] { -2.76f,1.38f })
            {
                ArtModel(room,"PopMosaicPendant",new Vector3(x,3.31f,5.78f)).localRotation *= Quaternion.Euler(7,0,-8);
                Lamp(room,"Amber hanging light",new Vector3(x,2.33f,5.80f),"#FFAC75",2.1f,4.20f);
            }
            Drain(room,new Vector3(1.49f,.01f,4.73f),copper);
        }

        private static void ConfigureMosaicDetails(Transform room, Material wood, Material red)
        {
            var cream = Surface("Pop cream weave", "#EBBC85");
            Block(room,"Red window ledge",new Vector3(-2.773f,1.54f,3.82f),new Vector3(.36f,.085f,2.72f),red,false);
            ArtModel(room,"PottedPlant",new Vector3(-2.73f,1.58f,4.80f),90);
            ArtModel(room,"PottedPlant",new Vector3(-2.75f,1.58f,2.61f),90).localScale=Vector3.one*.72f;
            ArtModel(room,"Toiletries",new Vector3(-2.72f,1.58f,3.60f),90);
            ArtModel(room,"Toiletries",new Vector3(-1.27f,.89f,5.26f),0);
            Block(room,"Walnut vanity storage",new Vector3(-1.88f,.29f,4.25f),new Vector3(.60f,.58f,.61f),wood);
            for(int i=0;i<4;i++)
                Block(room,"Walnut drawer edge",new Vector3(-1.88f,.09f+i*.13f,3.939f),new Vector3(.58f,.025f,.022f),red,false);
            ArtModel(room,"FoldedLinen",new Vector3(-1.88f,.59f,4.27f));
            ArtModel(room,"PottedPlant",new Vector3(-1.73f,.59f,4.37f)).localScale=Vector3.one*.65f;
            ArtModel(room,"PopBotanicalFrame",new Vector3(-2.884f,.86f,2.06f),-90);
            ArtModel(room,"PopBotanicalFrame",new Vector3(-2.882f,.58f,2.57f),-90).localScale=Vector3.one*.72f;
            ArtModel(room,"PopBotanicalFrame",new Vector3(2.42f,1.22f,5.462f));
            Block(room,"Rear counter ledge",new Vector3(1.68f,1.12f,5.422f),new Vector3(2.02f,.068f,.28f),Surface("Pop stone shelf","#466657"));
            ArtModel(room,"Toiletries",new Vector3(2.40f,1.16f,5.35f));
            ArtModel(room,"PottedPlant",new Vector3(.95f,1.152f,5.39f)).localScale=Vector3.one*.62f;
            var bin = Model(room,"Facilities/Facilities-WasteBin.fbx",new Vector3(2.53f,0,4.51f));
            FitCollider(bin);
            ArtModel(room,"PopSlippers",new Vector3(1.38f,.009f,2.50f),-17);
            Rug(room,"Cherry floral mat",new Vector3(-.63f,.006f,3.70f),new Vector2(.88f,.84f),red,cream);
            StoreHigh(room,2.45f,5.30f,wood,integrated:true);
            room.Find("Step stool").localPosition=new Vector3(-2.41f,0,4.76f);
        }

        private static WaterValve AddValve(Transform room, Vector3 position, float yaw)
        {
            var inlet = ArtModel(room, "PopMosaicShutoff", position, yaw);
            var control = Node(inlet,"Supply handwheel",new Vector3(0,0,-.155f));
            var box = control.gameObject.AddComponent<BoxCollider>();
            box.isTrigger=true;
            box.size=new Vector3(.23f,.22f,.22f);
            var valve = control.gameObject.AddComponent<WaterValve>();
            valve.Indicator = inlet.GetComponentsInChildren<MeshRenderer>().First(mesh => mesh.name == "Single brass handwheel");
            return valve;
        }

        private static void ConnectPlumbing(Transform room, WaterValve valve = null)
        {
            var pipe = Node(room,"Room plumbing",Vector3.zero).gameObject.AddComponent<Pipe>();
            pipe.SupplyValve = valve;
            if (valve != null) valve.Pipe = pipe;
            var fixtures = room.GetComponentsInChildren<MonoBehaviour>().Where(value => value is IWaterFixture).ToArray();
            pipe.SetFixtures(fixtures);
            foreach (var fixture in fixtures)
            {
                ((IWaterFixture)fixture).SetPipe(pipe);
                if (fixture is Toilet toilet)
                    MarkRepairPoint(toilet, toilet.GetComponentInChildren<ToiletFlushButton>().transform.position);
                if (fixture is Sink sink)
                    MarkRepairPoint(sink, sink.transform.position + Vector3.up*.98f - sink.transform.forward*.14f);
            }
        }

        private static void MarkRepairPoint(MonoBehaviour fixture, Vector3 position)
        {
            var target = Node(fixture.transform,"Repair point",Vector3.zero);
            target.position = position;
            var hit = target.gameObject.AddComponent<SphereCollider>();
            hit.isTrigger = true;
            hit.radius = .092f;
            target.gameObject.AddComponent<Breakable>().TargetComponent = fixture;
        }
    }
}
