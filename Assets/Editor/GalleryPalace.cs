using System.IO;
using System.Linq;
using NatureCalls.Facility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static partial class GalleryBuilder
    {
        private const float PalaceSide = 8f;
        private const float PalaceHeight = 4.25f;
        private const float PalaceWallThickness = .20f;
        private const float PalaceStallZ = 4.55f;
        private const float PalaceWashZ = 2.53f;
        private const float PalaceDoorWidth = 1.09f, PalaceDoorHeight = 2.12f;

        [MenuItem("NatureCalls/Update Gallery Palace")]
        public static void UpdatePalace()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Materials.Clear();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var gallery = scene.GetRootGameObjects().Single(root => root.name == "Gallery").transform;
            var old = gallery.Find("Rococo");
            int index = old.GetSiblingIndex();
            var room = Node(gallery, "Rococo", old.localPosition);
            BuildPalace(room);
            var world = scene.GetRootGameObjects().Select(root => root.GetComponent<Map.Playground>())
                .Single(component => component != null);
            ConnectMirrors(room, world.Camera.Output);
            Object.DestroyImmediate(old.gameObject);
            room.SetSiblingIndex(index);
            Verify(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the Gallery palace.");
            Debug.Log("GALLERY_PALACE_OK | square foyer | one toilet | exact-fit bath alcove | five collectible bottles");
        }

        private static void BuildPalace(Transform room)
        {
            var paint = PalacePaint("Palace brushwork");
            var plaster = BrushFinish(Surface("Palace painted plaster", "#F2DEBB", paint, new Vector2(2.8f,1.4f)),
                "Plaster",.22f,.19f);
            var wood = BrushFinish(Surface("Palace painted walnut", "#8E6945", paint, new Vector2(1,2)),
                "Walnut",.19f,.32f);
            var gilt = BrushFinish(Surface("Palace gilded molding", "#CC9E56"),
                "Gold",.29f,.47f,.32f);
            var floor = BrushFinish(Surface("Palace painted stone", "#F5DEBE", PalacePaint("Palace oil stone"), new Vector2(4,4)),
                "Stone",.19f,.33f);
            var silk = BrushFinish(Surface("Palace painted floral silk", "#FFFFFF", PalacePaint("Palace floral silk"), Vector2.one),
                "Silk",.22f,.21f);
            float half = PalaceSide * .5f;
            Block(room, "Floor", new Vector3(0,-.12f,half), new Vector3(PalaceSide,.24f,PalaceSide), floor);
            Block(room, "Ceiling", new Vector3(0,PalaceHeight+.11f,half), new Vector3(PalaceSide,.22f,PalaceSide), plaster);

            for (int side = -1; side <= 1; side += 2)
                Block(room, side < 0 ? "Front left" : "Front right", new Vector3(side*2.55f,PalaceHeight*.5f,.10f),
                    new Vector3(2.90f,PalaceHeight,PalaceWallThickness), plaster);
            Block(room, "Doorway header", new Vector3(0,(PalaceHeight+2.64f)*.5f,.10f),
                new Vector3(2.2f,PalaceHeight-2.64f,PalaceWallThickness), plaster);
            Block(room, "East wall", new Vector3(half-.10f,PalaceHeight*.5f,half),
                new Vector3(PalaceWallThickness,PalaceHeight,PalaceSide), plaster);

            const float stallHalfWidth = PalaceDoorWidth*.5f;
            PalaceWestWall(room, "West wall south", 0, PalaceStallZ-stallHalfWidth, plaster);
            PalaceWestWall(room, "West wall north", PalaceStallZ+stallHalfWidth, PalaceSide, plaster);
            Block(room, "WC doorway head", new Vector3(-half+.10f,(PalaceHeight+PalaceDoorHeight)*.5f,PalaceStallZ),
                new Vector3(PalaceWallThickness,PalaceHeight-PalaceDoorHeight,PalaceDoorWidth), plaster);
            BuildPalaceStall(room,new Vector3(-half+.028f,0,PalaceStallZ),plaster,floor,gilt,silk);

            var alcove = BuildPalaceBath(room, floor, plaster, paint, gilt, silk);
            BuildPalaceVanity(room, paint, wood, gilt);
            BuildPalaceDressingRoom(room, wood, plaster, gilt, silk);

            var rug = BrushFinish(Surface("Palace heraldic rug", "#FFFFFF", PalacePaint("Palace heraldic oil rug"), Vector2.one),
                "Silk",.27f,.18f);
            Block(room, "Square heraldic rug", new Vector3(0,.012f,half), new Vector3(4.12f,.021f,4.12f), rug, false);
            var chandelier = ArtModel(room, "RococoChandelier", new Vector3(0,PalaceHeight-.018f,half));
            chandelier.localScale = Vector3.one * 1.43f;
            Lamp(room, "Chandelier warm light", new Vector3(0,2.89f,half), "#FFE6C3", 1.68f, 7.3f);
            PalaceSpot(alcove, "Bath soft light", new Vector3(0,2.23f,.32f),new Vector3(0,.56f,.82f),"#FFF0D8",.90f,3.4f,83);
            PalaceSpot(room, "Low angle wall light",new Vector3(2.8f,3.37f,2.12f),new Vector3(-3.8f,1.45f,3.24f),"#FFF1D8",.78f,8f,64);
            Lamp(room, "Palace entrance fill", new Vector3(-.92f,3.12f,1.6f), "#E6F1F1", .53f, 6.1f);
            PalaceTrim(room, plaster, paint, gilt, silk);
            PalaceMessFinish(room);
            ConnectPlumbing(room);
        }

        private static void BuildPalaceStall(Transform room, Vector3 position, Material plaster, Material floor,
            Material gilt, Material silk)
        {
            var stall = Node(room,"Palace toilet compartment",position);
            stall.localRotation = Quaternion.Euler(0,-90,0);
            var door = stall.gameObject.AddComponent<StallDoor>();
            var hinge = Node(stall,"Hinge",new Vector3(-.518f,0,-.105f));
            door.DoorLeaf = door.DoorColliderPivot = hinge;
            door.OpenAngle = 99;
            var leaf = ArtModel(hinge,"RococoWcDoor",new Vector3(.518f,0,0));
            var enamel = BrushFinish(Surface("Palace ivory door enamel","#F1DCAF"),"Glaze",.27f,.39f);
            foreach (var renderer in leaf.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.name.StartsWith("Painted door slab")) renderer.sharedMaterial = enamel;
                else if (renderer.name.Contains("Gilt") || renderer.name.StartsWith("Swept panel")) renderer.sharedMaterial = gilt;
            }
            foreach (int side in new[] { -1,1 })
            {
                var inset = Node(hinge,"Door face",new Vector3(.518f,0,side*.067f));
                inset.localRotation = Quaternion.Euler(0,side < 0 ? 0 : 180,0);
                Block(inset,"Lower floral inset",new Vector3(0,.375f,0),new Vector3(.59f,.48f,.015f),silk,false);
                Block(inset,"Upper floral inset",new Vector3(0,1.40f,0),new Vector3(.59f,.48f,.015f),silk,false);
                ArtModel(hinge,"RococoWcPull",new Vector3(.89f,1.033f,side*.075f),side < 0 ? 180 : 0);
                Block(stall,"Ivory door jamb",new Vector3(side*.572f,1.07f,-.12f),new Vector3(.112f,2.14f,.13f),enamel,false);
                Block(stall,"Gilt door jamb line",new Vector3(side*.621f,1.07f,-.189f),new Vector3(.026f,2.19f,.035f),gilt,false);
            }
            var doorCollider = hinge.gameObject.AddComponent<BoxCollider>();
            doorCollider.center = new Vector3(.518f,1.046f,0);
            doorCollider.size = new Vector3(1.033f,2.051f,.085f);
            var crown = ArtModel(stall,"RococoRocaille",new Vector3(0,2.16f,-.265f),180);
            crown.localScale = Vector3.one*.60f;
            Block(stall,"Ivory door cornice",new Vector3(0,2.12f,-.16f),new Vector3(1.28f,.109f,.16f),enamel,false);

            Block(stall,"WC floor",new Vector3(0,-.12f,1.23f),new Vector3(2.03f,.24f,2.48f),floor);
            Block(stall,"WC ceiling",new Vector3(0,2.36f,1.23f),new Vector3(2.03f,.18f,2.48f),plaster);
            var tile = BrushFinish(Surface("Palace porcelain wainscot","#C8D8C3",PalacePaint("Palace oil stone"),new Vector2(5,3)),
                "Glaze",.26f,.56f);
            foreach (int side in new[] { -1,1 })
            {
                Block(stall,"WC side wall",new Vector3(side*.97f,1.14f,1.23f),new Vector3(.095f,2.28f,2.45f),plaster);
                Block(stall,"WC tile wainscot",new Vector3(side*.913f,.60f,1.23f),new Vector3(.018f,1.20f,2.43f),tile,false);
                Block(stall,"WC side chair rail",new Vector3(side*.901f,1.23f,1.23f),new Vector3(.052f,.062f,2.44f),gilt,false);
            }
            Block(stall,"WC back wall",new Vector3(0,1.14f,2.43f),new Vector3(1.93f,2.28f,.09f),plaster);
            Block(stall,"WC rear tiles",new Vector3(0,.62f,2.377f),new Vector3(1.84f,1.24f,.018f),tile,false);
            ToiletAt(stall,new Vector3(0,0,1.80f));
            var toilet = stall.GetComponentInChildren<Toilet>();
            var porcelain = BrushFinish(Surface("Palace vitreous porcelain","#F9EDD5"),"Glaze",.18f,.65f);
            foreach (var renderer in toilet.GetComponentsInChildren<MeshRenderer>())
                if (renderer.name.StartsWith("Bowl") || renderer.name.StartsWith("Tank") ||
                    renderer.name.StartsWith("Seat") || renderer.name.StartsWith("Pedestal"))
                    renderer.sharedMaterial = porcelain;
            ArtModel(stall,"RococoWcSupply",new Vector3(.43f,0,2.342f));
            ArtModel(stall,"RococoPaperRest",new Vector3(.896f,.91f,1.14f),-90);
            PlaceRoll(stall,new Vector3(.807f,.969f,1.14f),false);
            PalaceSpot(stall,"WC porcelain light",new Vector3(-.31f,2.09f,.78f),new Vector3(0,.62f,1.78f),
                "#FFF2DF",.92f,3.25f,78);
        }

        private static void PalaceWestWall(Transform room, string name, float near, float far, Material plaster)
        {
            Block(room, name, new Vector3(-PalaceSide*.5f+.10f, PalaceHeight*.5f,(near+far)*.5f),
                new Vector3(PalaceWallThickness,PalaceHeight,far-near), plaster);
        }

        private static void BuildPalaceVanity(Transform room, Texture2D paint, Material wood, Material gilt)
        {
            var vanity = Node(room, "West vanity", new Vector3(-3.82f,0,PalaceWashZ));
            vanity.localRotation = Quaternion.Euler(0,-90,0);
            var basin = ArtModel(vanity, "RococoPedestalSink", new Vector3(0,0,-.31f));
            basin.localScale = new Vector3(1,1.17f,1);
            var jade = BrushFinish(Surface("Palace jade oil glaze", "#93B29B", paint, new Vector2(2,1)),
                "Glaze",.18f,.55f);
            var inside = BrushFinish(Surface("Palace jade basin interior", "#467769", paint, new Vector2(2,1)),
                "Glaze",.12f,.64f);
            var lip = BrushFinish(Surface("Palace jade rolled lip", "#B5C8A4", paint, new Vector2(2,1)),
                "Glaze",.12f,.60f);
            foreach(var renderer in basin.GetComponentsInChildren<MeshRenderer>()
                        .Where(renderer => renderer.name.StartsWith("Jade ") || renderer.name.StartsWith("Glazed moulding")))
                renderer.sharedMaterial = renderer.name.StartsWith("Jade basin bowl") ? inside :
                    renderer.name.StartsWith("Jade basin lip") ? lip : jade;
            FitCollider(basin);
            basin.gameObject.AddComponent<Sink>();
            var mirror = ArtModel(vanity, "RococoMirror", new Vector3(0,1.255f,-.072f));
            mirror.localScale = new Vector3(1.31f,.93f,1);
            var crown = ArtModel(vanity, "RococoRocaille", new Vector3(0,2.43f,-.134f));
            crown.localScale = Vector3.one * .78f;
            Block(vanity, "Vanity toiletries shelf", new Vector3(0,1.265f,-.149f), new Vector3(1.36f,.042f,.258f), wood);
            Block(vanity, "Shelf gilt edge", new Vector3(0,1.246f,-.278f), new Vector3(1.38f,.018f,.017f), gilt, false);
            for (int side = -1; side <= 1; side += 2)
                Block(vanity, "Shelf bracket", new Vector3(side*.51f,1.181f,-.10f), new Vector3(.066f,.151f,.19f), gilt, false);
            var bottles = new[] { ("RococoAmberPerfume", "Amber perfume", "琥珀香水"), ("RococoJadeJar","Jade face cream", "绿釉面霜"),
                ("RococoRosePerfume","Rose perfume", "玫瑰香水"), ("RococoIvoryCream","Ivory cleanser", "乳白洁面霜"),
                ("RococoVioletSerum","Violet serum", "紫瓶精华") };
            for (int i = 0; i < bottles.Length; i++)
                PlaceProp<PlaceableItem>(vanity, bottles[i].Item2, new Vector3(-.47f+i*.232f,1.287f,-.192f),
                    bottles[i].Item1, "拾取" + bottles[i].Item3);
            ArtModel(vanity, "RococoSconce", new Vector3(.78f,1.98f,-.035f),180);
            PalaceSpot(vanity,"Vanity soft sconce light",new Vector3(.86f,2.32f,-.46f),new Vector3(.21f,1.13f,-.40f),
                "#FFF0D9",.46f,2.8f,67);
        }

        private static Transform BuildPalaceBath(Transform room, Material floor, Material plaster, Texture2D paint,
            Material gilt, Material silk)
        {
            var alcove = Node(room, "Bath alcove", new Vector3(0,0,PalaceSide));
            var bath = ArtModel(alcove, "RococoBathtub", Vector3.zero);
            var ivory = BrushFinish(Surface("Palace bath oil glaze", "#F4E2C3", paint, new Vector2(3,2)),
                "Glaze",.27f,.61f);
            bath.GetComponentsInChildren<MeshRenderer>().Single(r => r.name.StartsWith("Bath porcelain")).sharedMaterial = ivory;
            FitCollider(bath);
            var shape = bath.GetComponent<BoxCollider>();
            var width = shape.size.x;
            var depth = shape.size.z;
            bath.localPosition = new Vector3(-shape.center.x,0,depth*.5f-shape.center.z);
            float half = width*.5f;

            Block(alcove, "Bath floor", new Vector3(0,-.12f,depth*.5f),
                new Vector3(width+.4f,.24f,depth+.2f), floor);
            Block(alcove, "Bath ceiling", new Vector3(0,2.57f,depth*.5f),
                new Vector3(width+.4f,.20f,depth+.2f), plaster);
            Block(alcove, "Bath back wall", new Vector3(0,1.235f,depth+.10f),
                new Vector3(width+.4f,2.47f,.20f), plaster);
            var lining = Surface("Palace bath painted florals", "#FFFFFF", PalacePaint("Palace floral silk"), Vector2.one);
            Block(alcove, "Bath back lining", new Vector3(0,1.08f,depth-.018f),
                new Vector3(width,2.16f,.036f), lining, false);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(alcove, "Bath alcove side", new Vector3(side*(half+.10f),1.235f,depth*.5f),
                    new Vector3(.20f,2.47f,depth), plaster);
                float shoulder = PalaceSide*.5f-half;
                Block(room, "Rear wall", new Vector3(side*(half+shoulder*.5f),PalaceHeight*.5f,PalaceSide-.10f),
                    new Vector3(shoulder,PalaceHeight,.20f), plaster);
                Block(room, "Bath arch jamb", new Vector3(side*(half+.05f),1.29f,PalaceSide-.17f),
                    new Vector3(.16f,2.58f,.24f), gilt, false);
            }
            Block(room, "Bath doorway head", new Vector3(0,(PalaceHeight+2.47f)*.5f,PalaceSide-.10f),
                new Vector3(width,PalaceHeight-2.47f,.20f), plaster);
            Block(room, "Bath arch gilded head", new Vector3(0,2.47f,PalaceSide-.20f),
                new Vector3(width+.22f,.21f,.15f), gilt, false);
            ArtModel(room, "RococoFrieze", new Vector3(0,2.76f,PalaceSide-.22f));

            var screen = PalaceScreen(room, "Bath sliding screen", new Vector3(0,1.01f,PalaceSide-.31f), 0, width, 2, false, silk, gilt);
            screen.gameObject.AddComponent<FoldingScreen>().SetSlide(screen);
            FitCollider(ArtModel(room, "RococoBathStool", new Vector3(.94f,0,6.69f), 8));
            return alcove;
        }

        private static void BuildPalaceDressingRoom(Transform room, Material wood, Material plaster, Material gilt, Material silk)
        {
            var dressing = Node(room, "Dressing room", new Vector3(2.99f,0,.80f));
            Block(dressing, "Entry side of dressing room", new Vector3(0,1.28f,0), new Vector3(2.02f,2.56f,.13f), wood);
            Block(dressing, "Far dressing partition", new Vector3(0,1.28f,3.17f), new Vector3(2.02f,2.56f,.13f), wood);
            Block(dressing, "Dressing doorway pier", new Vector3(-.95f,1.28f,.26f), new Vector3(.13f,2.56f,.52f), wood);
            Block(dressing, "Dressing doorway return", new Vector3(-.95f,1.28f,2.44f), new Vector3(.13f,2.56f,1.55f), wood);
            Block(dressing, "Dressing doorway lintel", new Vector3(-.95f,2.43f,1.10f), new Vector3(.13f,.26f,1.20f), gilt);
            Block(dressing, "Dressing ceiling", new Vector3(0,2.64f,1.6f), new Vector3(2.02f,.16f,3.20f), plaster);
            var screen = PalaceScreen(dressing, "Dressing doorway screen", new Vector3(-1.09f,1.01f,1.10f), 90, 1.22f, 1, true, silk, gilt);
            var curtain = screen.gameObject.AddComponent<Curtain>();
            curtain.Slide = screen;
            curtain.TiePoint = screen.transform;
            curtain.TieRibbon = Block(screen.transform,"Fastened linen",new Vector3(-.74f,.034f,-.043f),
                new Vector3(.14f,.072f,.055f),Surface("Curtain linen", "#E8C692"),false).gameObject;
            curtain.TieRibbon.SetActive(false);
            FitCollider(ArtModel(dressing, "RococoDressingStool", new Vector3(.39f,0,1.03f)));
            FitCollider(ArtModel(dressing, "RococoClothesRail", new Vector3(.56f,0,1.93f), 90));
            var tool = PlaceProp<Wrench>(dressing, "Dressing wrench", new Vector3(.52f,0,.45f),
                "Tools/Tools-Wrench.fbx", "拿取扳手");
            var box = Model(dressing, "Tools/Tools-Toolbox.fbx", new Vector3(.50f,0,.44f));
            FitCollider(box);
            var tools = box.gameObject.AddComponent<Toolbox>();
            tools.Wrench = tool;
            tools.DiscoverTools = false;
            Lamp(dressing, "Dressing room warm light", new Vector3(.15f,2.34f,1.48f), "#FFE1BB", 1.05f, 3.1f);
        }

        private static ScreenSlide PalaceScreen(Transform parent, string title, Vector3 point, float yaw,
            float width, int leavesPerSide, bool initiallyOpen, Material silk, Material gilt)
        {
            var screen = Node(parent,title,point);
            screen.localRotation = Quaternion.Euler(0,yaw,0);
            var left = Node(screen,"Left sliding panel",new Vector3(-width*.5f,-point.y,0));
            var right = Node(screen,"Right sliding panel",new Vector3(0,-point.y,0));
            float leafWidth = width / (2f*leavesPerSide);
            foreach (var panel in new[] { left,right })
            {
                for (int i = 0; i < leavesPerSide; i++)
                {
                    var leaf = ArtModel(panel,"RococoBathScreenLeaf",Vector3.zero);
                    foreach (var renderer in leaf.GetComponentsInChildren<MeshRenderer>()
                                 .Where(renderer => renderer.name.StartsWith("Painted screen silk")))
                        renderer.sharedMaterial = silk;
                    FitCollider(leaf);
                    var shape = leaf.GetComponent<BoxCollider>();
                    shape.isTrigger = true;
                    float scale = leafWidth / shape.size.x;
                    float leftEdge = (shape.center.x-shape.size.x*.5f)*scale;
                    leaf.localScale = new Vector3(scale,1,1);
                    leaf.localPosition = Vector3.right*(i*leafWidth-leftEdge);
                }
            }
            Block(screen, "Gilt screen rail", new Vector3(0,2.06f-point.y,0), new Vector3(2*width+.2f,.05f,.085f), gilt, false);
            var touch = screen.gameObject.AddComponent<BoxCollider>();
            touch.size = new Vector3(.19f,.32f,.16f);
            touch.isTrigger = true;
            var movement = screen.gameObject.AddComponent<ScreenSlide>();
            movement.Configure(left,right,width*.5f+.04f,initiallyOpen);
            return movement;
        }

        private static void PalaceTrim(Transform room, Material plaster, Texture2D paint, Material gilt, Material silk)
        {
            var mural = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/Rococo Garden Boiserie.png");
            if (mural == null) throw new FileNotFoundException("Import the Rococo garden wall panel before building the Gallery.");
            var paintedPanel = BrushFinish(Surface("Palace painted rococo wall panel", "#FFFFFF", mural, Vector2.one),
                "Plaster",.34f,.25f);
            var sage = BrushFinish(Surface("Palace painted sage boiserie", "#9CB4A0", paint, new Vector2(2,1.2f)),
                "Walnut",.13f,.26f);
            PalaceWallPanel(room, "East garden panel", new Vector3(3.784f,2.12f,5.06f), 90, new Vector2(1.86f,2.87f), paintedPanel, gilt);
            PalaceWallPanel(room, "East garden panel", new Vector3(3.784f,2.12f,7.02f), 90, new Vector2(1.54f,2.87f), paintedPanel, gilt);
            PalaceWallPanel(room, "West garden panel", new Vector3(-3.784f,2.15f,6.72f), -90, new Vector2(1.91f,2.87f), paintedPanel, gilt);
            PalaceWallPanel(room, "Vanity boiserie", new Vector3(-3.790f,1.61f,1.93f), -90, new Vector2(3.43f,2.74f), sage, gilt, false);
            PalaceWallPanel(room, "Vanity floral inset", new Vector3(-3.736f,1.40f,.84f), -90, new Vector2(.72f,1.95f), silk, gilt);

            foreach (int side in new[] { -1,1 })
            {
                PalaceWallPanel(room, "Bathside garden panel", new Vector3(side*2.70f,2.20f,7.755f), 0,
                    new Vector2(1.94f,2.81f), paintedPanel, gilt);
                Block(room, "Gilt side cornice", new Vector3(side*3.77f,3.95f,4), new Vector3(.23f,.15f,7.59f), gilt, false);
                Block(room, "Ivory cove molding", new Vector3(side*3.76f,3.84f,4), new Vector3(.18f,.07f,7.6f), plaster, false);
            }
            Block(room, "Rear cove cornice", new Vector3(0,3.95f,7.77f), new Vector3(7.65f,.15f,.25f), gilt, false);
        }

        private static void PalaceWallPanel(Transform room, string name, Vector3 point, float yaw, Vector2 size,
            Material panel, Material gilt, bool crest = true)
        {
            var group = Node(room,name,point);
            group.localRotation = Quaternion.Euler(0,yaw,0);
            PalaceFrame(group, "Painted panel", Vector3.zero, size, panel, gilt);
            if (crest)
            {
                var ornament = ArtModel(group, "RococoRocaille", new Vector3(0,size.y*.5f-.14f,-.065f));
                ornament.localScale = Vector3.one*Mathf.Min(size.x*.54f,.70f);
            }
        }

        private static void PalaceFrame(Transform root, string name, Vector3 center, Vector2 size, Material field, Material gilt)
        {
            Block(root,name,center,new Vector3(size.x,size.y,.025f),field,false);
            foreach (int side in new[] { -1,1 })
            {
                Block(root,"Gilded vertical bead",center+new Vector3(side*size.x*.5f,0,-.026f),
                    new Vector3(.039f,size.y+.034f,.035f),gilt,false);
                Block(root,"Gilded horizontal bead",center+new Vector3(0,side*size.y*.5f,-.026f),
                    new Vector3(size.x+.041f,.037f,.035f),gilt,false);
            }
        }

        private static Texture2D PalacePaint(string name)
        {
            var path = Art + "Textures/" + name + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            bool rug = name == "Palace heraldic oil rug";
            bool stone = name == "Palace oil stone";
            bool floral = name == "Palace floral silk";
            int size = rug ? 512 : 256;
            var texture = new Texture2D(size,size,TextureFormat.RGB24,false);
            var pixels = new Color32[size*size];
            var claret = ColorOf("#841E31");
            var shadow = ColorOf("#4D1528");
            var gold = ColorOf("#DCAD61");
            var goldShadow = ColorOf("#A76F3D");
            var cream = ColorOf("#DCCFA1");
            var sage = ColorOf("#81916F");
            var petal = ColorOf("#B6756D");
            for (int j=0; j<size; j++)
            for (int i=0; i<size; i++)
            {
                float stroke = Mathf.PerlinNoise(i*.038f+j*.041f, j*.28f-i*.13f);
                float scumble = Mathf.PerlinNoise(i*.10f-j*.025f,j*.082f+i*.045f);
                float grain = Mathf.PerlinNoise(i*.42f+j*.07f,j*.62f);
                Color pigment;
                if (rug)
                {
                    var point = new Vector2((i+.5f)/size-.5f,(j+.5f)/size-.5f);
                    pigment = PalaceRugPigment(point,claret,shadow,gold,goldShadow);
                }
                else if (stone)
                {
                    float vein = Mathf.Pow(.5f+.5f*Mathf.Sin(i*.14f+j*.067f+scumble*8),12);
                    pigment = Color.Lerp(ColorOf("#F0E1D3"),ColorOf("#AD8978"),vein*.24f);
                    if (i<2 || j<2) pigment *= .68f;
                }
                else if (floral)
                {
                    float u = (i+.5f)/size;
                    float v = (j+.5f)/size;
                    float leaf = Mathf.Abs(u-(.50f+.11f*Mathf.Sin(v*4*Mathf.PI)));
                    var repeat = new Vector2(Mathf.Repeat(u*3f+.17f*Mathf.Sin(v*4*Mathf.PI),1)-.5f,
                        Mathf.Repeat(v*4,1)-.5f);
                    float angle = Mathf.Atan2(repeat.y,repeat.x);
                    float radius = repeat.magnitude;
                    float bloom = .15f+.065f*Mathf.Cos(5*angle);
                    float tendril = Mathf.Abs(radius-(.35f+.085f*Mathf.Sin(angle*3)));
                    pigment = Color.Lerp(cream,gold,.26f*scumble);
                    if (leaf<.014f || tendril<.026f) pigment = sage;
                    if (radius<bloom) pigment = Color.Lerp(petal,cream,radius*.9f);
                    if (radius<.07f) pigment = gold;
                }
                else
                    pigment = Color.Lerp(ColorOf("#B9A99A"),ColorOf("#FFF4E1"),.25f+.69f*scumble);
                pixels[j*size+i] = pigment*(.79f+.27f*stroke+.10f*scumble+.055f*grain);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var import = (TextureImporter)AssetImporter.GetAtPath(path);
            import.wrapMode = rug || floral ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            import.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Color PalaceRugPigment(Vector2 point, Color claret, Color shadow, Color gold, Color goldShadow)
        {
            var symmetric = new Vector2(Mathf.Abs(point.x),Mathf.Abs(point.y));
            float square = Mathf.Max(symmetric.x,symmetric.y);
            float along = Mathf.Min(symmetric.x,symmetric.y);
            float angle = Mathf.Atan2(point.y,point.x);
            float r = point.magnitude;
            float rim = .232f + .024f*Mathf.Cos(8*angle) + .015f*Mathf.Cos(16*angle);
            if (square>.478f || Mathf.Abs(square-.419f)<.004f || Mathf.Abs(square-.463f)<.003f)
                return gold;
            if (square>.424f)
                return Mathf.Abs(square-(.443f+.012f*Mathf.Sin(along*146f)))<.004f ? gold : shadow;
            if (Mathf.Abs(r-rim)<.007f || Mathf.Abs(r-rim+.026f)<.004f)
                return gold;
            if (r<.162f+.020f*Mathf.Cos(12*angle) && r>.088f+.044f*Mathf.Cos(12*angle))
                return goldShadow;
            if (r<.061f+.023f*Mathf.Cos(8*angle))
                return gold;
            var corner = symmetric - new Vector2(.287f,.287f);
            float petal = corner.magnitude;
            float petalAngle = Mathf.Atan2(corner.y,corner.x);
            if (petal<.058f+.024f*Mathf.Cos(4*(petalAngle-.785f)))
                return petal>.035f ? gold : goldShadow;
            return r<rim ? shadow : claret;
        }
    }
}
