using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NatureCalls.Camera;
using NatureCalls.Facility;
using NatureCalls.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static class GalleryBuilder
    {
        public const string ScenePath = "Assets/Scenes/Gallery.unity";
        private const string Art = "Assets/Art/Gallery/";
        private const string Models = "Assets/Art/Models/";
        private const float HalfWidth = 5.16f, Depth = 7.7f, CorridorHalf = 1.5f;
        private static readonly Dictionary<string, Material> Materials = new();

        private enum Style { Rococo, Impressionism, Expressionism, PopArt }

        [MenuItem("NatureCalls/Build Gallery")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new OperationCanceledException();
            foreach (var name in new[] { "RococoChandelier", "RococoCurtain", "RococoFrieze", "ImpressionistPlanter",
                         "ExpressionistPipe", "ExpressionistDoor", "ExpressionistMirror", "PopMosaicBathtub",
                         "PopMosaicVanity", "PopMosaicMirror", "PopMosaicPendant", "PopMosaicShutoff" })
                RequireModel(Art + name + ".fbx");

            Materials.Clear();
            EnsureFolder("Materials");
            EnsureFolder("Textures");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var shell = new GameObject("Gallery").transform;
            ConfigureCorridor(shell);
            BuildRoom(shell, Style.Rococo, -5.35f, 1);
            BuildRoom(shell, Style.Impressionism, 5.35f, 1);
            BuildRoom(shell, Style.Expressionism, -5.35f, -1);
            BuildRoom(shell, Style.PopArt, 5.35f, -1);
            var spawnRoot = Node(shell, "Spawn points", Vector3.zero);
            var spawns = new[] { -2.1f, -.7f, .7f, 2.1f }.Select((x, i) =>
            {
                var spawn = Node(spawnRoot, $"Spawn {i + 1}", new Vector3(x, .06f, 0));
                spawn.localRotation = Quaternion.Euler(0, -90, 0);
                return spawn;
            }).ToArray();
            var world = new GameObject("Playground").AddComponent<Map.Playground>();
            world.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAppearanceSetup.PlayerPath);
            world.Spawns = spawns;
            world.Camera = CopyCamera(scene);
            world.StartOffline = true;
            using (var serializedWorld = new SerializedObject(world))
            {
                serializedWorld.FindProperty("startOfflineRoundOnDirectPlay").boolValue = true;
                serializedWorld.ApplyModifiedPropertiesWithoutUndo();
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.52f, .50f, .51f);
            RenderSettings.fog = false;
            LobbyFlowBuilder.AddMatchHud();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save Gallery.");
            RegisterMap();
            AssetDatabase.SaveAssets();
            Verify(scene);
            Debug.Log("GALLERY_SCENE_OK | four rooms plus corridor | five toilets | two high rolls | two step stools");
        }

        private static void BuildRoom(Transform shell, Style style, float x, int side)
        {
            var room = Node(shell, style.ToString(), new Vector3(x, 0, side * CorridorHalf));
            if (side == -1) room.localRotation = Quaternion.Euler(0, 180, 0);
            var height = style == Style.Rococo ? 4.25f : 3.32f;
            var wall = style switch
            {
                Style.Rococo => Surface("Rococo plaster", "#F0D8AF"),
                Style.Impressionism => Surface("Impressionist brushwork", "#C7CCA2", Pattern("Impressionism"), new Vector2(2, 2)),
                Style.Expressionism => Surface("Expressionist waves", "#FFFFFF", Pattern("Expressionism"), new Vector2(1, 1)),
                _ => Surface("Pop cream", "#EDC399")
            };
            var floor = style switch
            {
                Style.Rococo => Surface("Palace marble", "#EBC6A3", Pattern("Marble"), new Vector2(3, 2)),
                Style.Impressionism => Surface("Hazy limestone", "#BCC1A2", Pattern("Impressionism"), new Vector2(3, 2)),
                Style.Expressionism => Surface("Indigo wave tiles", "#FFFFFF", Pattern("Indigo"), new Vector2(1, 1)),
                _ => Surface("Aqua mosaic tile", "#FFFFFF", Pattern("Mosaic"), new Vector2(5, 4))
            };
            Block(room, "Floor", new Vector3(0, -.12f, Depth / 2), new Vector3(2 * HalfWidth, .24f, Depth), floor);
            Block(room, "Ceiling", new Vector3(0, height + .11f, Depth / 2), new Vector3(2 * HalfWidth, .22f, Depth),
                style == Style.Expressionism ? Surface("Plum ceiling", "#644269") : Surface(style + " ceiling", style == Style.Rococo ? "#F4DDB9" : "#DCCBAD"));
            Block(room, "Rear wall", new Vector3(0, height / 2, Depth - .11f), new Vector3(2 * HalfWidth, height, .22f), wall);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var wide = HalfWidth - 1.1f;
                Block(room, sign < 0 ? "Front left" : "Front right", new Vector3(sign * (1.1f + wide * .5f), height * .5f, .11f), new Vector3(wide, height, .22f), wall);
                if (style == Style.Impressionism && sign == 1) ConfigureGardenWall(room, height, wall);
                else Block(room, sign < 0 ? "West wall" : "East wall", new Vector3(sign * (HalfWidth - .11f), height *.5f, Depth *.5f), new Vector3(.22f, height, Depth), wall);
            }
            Block(room, "Doorway header", new Vector3(0, (height + 2.64f) * .5f, .11f), new Vector3(2.2f, height - 2.64f, .22f), wall);
            var tint = style switch { Style.Expressionism => "#FFD7C8", Style.Impressionism => "#F0EACF", Style.PopArt => "#FFE1B0", _ => "#FFE1B0" };
            Lamp(room, "Front fill", new Vector3(0, height - .65f, 2.05f), tint, 2.0f, 8.1f);
            Lamp(room, "Rear fill", new Vector3(0, height - .65f, 6.0f), style == Style.Expressionism ? "#BBC8FF" : tint, 2.2f, 8.2f);

            switch (style)
            {
                case Style.Rococo: Rococo(room, height); break;
                case Style.Impressionism: Impressionism(room); break;
                case Style.Expressionism: Expressionism(room); break;
                case Style.PopArt: PopArt(room, height); break;
            }
        }

        private static void Rococo(Transform room, float height)
        {
            var oak = Surface("Gilt stall wood", "#654037");
            var gilt = Surface("Moulded gold", "#BF8847");
            var rose = Surface("Rose lacquer panel", "#A15C64");
            Stall(room, "Palace left stall", -1.10f, oak);
            Stall(room, "Palace right stall", 1.13f, oak);
            ArtModel(room, "RococoChandelier", new Vector3(0, height -.015f, 2.75f));
            Lamp(room, "Chandelier warm light", new Vector3(0, height -1.18f, 2.75f), "#FFCE91", 2f, 6.5f);
            var curtain = ArtModel(room, "RococoCurtain", new Vector3(0, 0, 4.32f));
            curtain.localScale = new Vector3(1.42f, 1f, 1f);
            // Curtain leaves remain outside the open centre; keep the detectable opening true to their silhouette.
            Block(room, "Left curtain screen", new Vector3(-1.95f, .95f, 4.31f), new Vector3(1.42f, 1.9f, .075f), null);
            Block(room, "Right curtain screen", new Vector3(1.95f, .95f, 4.31f), new Vector3(1.42f, 1.9f, .075f), null);
            Sink(room, new Vector3(-3.68f, 0, 3.3f), 90);
            for (int i = -2; i <= 2; ++i)
            {
                var panelX = i * 1.95f;
                Block(room, "Rose wall panel", new Vector3(panelX, 1.12f, 7.455f), new Vector3(1.62f, 1.81f, .04f), rose, false);
                ArtModel(room, "RococoFrieze", new Vector3(panelX, 2.55f, 7.405f));
            }
            foreach (var h in new[] { .15f, 2.45f, 3.76f, 4.04f })
            {
                Block(room, "Rear cornice", new Vector3(0, h, 7.38f), new Vector3(10f, .07f, .16f), gilt, false);
                for (int side = -1; side <= 1; side += 2)
                    Block(room, "Side cornice", new Vector3(side * 4.985f, h, Depth/2), new Vector3(.16f,.07f,7.28f), gilt, false);
            }
            Block(room, "Velvet rug", new Vector3(-2.65f, .009f, 2.96f), new Vector3(1.35f,.018f,1.9f), rose, false);
            for (int i = 0; i < 3; ++i)
                Block(room, "Folding screen panel", new Vector3(3.9f + (i % 2) * .15f, .90f, 3.12f + i * .53f), new Vector3(.12f,1.8f,.52f), i == 1 ? rose : oak);
            Block(room, "Display pedestal", new Vector3(4f,.54f, 6.67f), new Vector3(.58f,1.08f,.55f), oak);
            var ornament = ArtModel(room, "RococoFrieze", new Vector3(4f, 1.08f, 6.65f));
            ornament.localScale = Vector3.one * .44f;
        }

        private static void ConfigureGardenWall(Transform room, float height, Material wall)
        {
            var wood = Surface("Window painted timber", "#718E83");
            const float x = HalfWidth - .11f;
            Block(room, "Garden sill wall", new Vector3(x,.67f,Depth/2), new Vector3(.22f,1.34f,Depth), wall);
            Block(room, "Garden wall head", new Vector3(x,(2.84f+height)*.5f,Depth/2), new Vector3(.22f,height-2.84f,Depth), wall);
            for (int i = 0; i < 5; ++i)
                Block(room, "Plein air window post", new Vector3(x,2.09f,.3f+i*1.78f), new Vector3(.24f,1.52f,.17f), wood);
            Block(room, "Garden hand rail", new Vector3(x,1.38f,Depth/2), new Vector3(.26f,.11f,Depth), wood);
            // The painted garden outside the high sill is scenery viewed from this roofed public toilet.
            var garden = Surface("Garden pastel", "#C9D4A1", Pattern("Impressionism"), new Vector2(3,3));
            Block(room, "Garden soil", new Vector3(7.8f,-.17f,4.5f), new Vector3(5.4f,.3f,8f), garden, false);
            Block(room, "Garden backdrop", new Vector3(10.34f,1.6f,4.5f), new Vector3(.16f,4.4f,8f), garden, false);
            for (int i = 0; i < 5; ++i)
            {
                var planter = ArtModel(room, "ImpressionistPlanter", new Vector3(6.35f + .65f * (i % 3), .03f, 1f + 1.42f * i), 90);
                planter.localScale = Vector3.one * (1.15f + .12f * (i % 3));
            }
            Lamp(room, "Soft light from garden", new Vector3(4.45f,2.36f,3.93f), "#FFF3C0", 2.8f, 8.0f);
        }

        private static void Impressionism(Transform room)
        {
            var pine=Surface("Sage stall wood", "#819D82");
            var oak=Surface("Weathered pine", "#A67D50");
            Stall(room, "Park toilet stall", -3.35f, pine);
            UrinalAt(room, new Vector3(1.5f,0,7.20f));
            UrinalAt(room, new Vector3(2.93f,0,7.20f));
            Sink(room, new Vector3(4.04f,0,4.05f), -90);
            Block(room, "Low supply cabinet", new Vector3(-4.19f,.43f,1.53f), new Vector3(1.0f,.86f,.60f), oak);
            Model(room, "Tools/Tools-Mop.fbx", new Vector3(-4.60f,0,2.15f), 12);
            PlaceRoll(room, new Vector3(-4.14f,.91f,1.51f), false);
            StoreHigh(room, -3.45f, 3.38f, oak);
        }

        private static void Expressionism(Transform room)
        {
            var plum=Surface("Crooked plum paint", "#5F345E");
            var cobalt=Surface("Slate violet", "#343D68");
            Stall(room, "Warped stall", 3.04f, plum, true);
            Sink(room, new Vector3(-3.63f,0,2.19f), 90, true);
            ArtModel(room, "ExpressionistMirror", new Vector3(-4.94f,1.13f,2.19f), 90);
            var pipe = ArtModel(room, "ExpressionistPipe", new Vector3(-3.58f,.22f,7.32f));
            pipe.localScale = new Vector3(1.65f,1,1.35f);
            var divider = Block(room, "Warped divider", new Vector3(-2.55f,.92f,4.60f), new Vector3(1.58f,1.84f,.15f), cobalt);
            divider.localRotation = Quaternion.Euler(0,-28,-6);
            for(int i=0; i<3; i++)
            {
                var tile = Block(room, "Bending trim", new Vector3(-4.95f,1.03f+i*.12f,4.6f+i*.48f), new Vector3(.065f,.065f,1.3f),
                    Surface("Red-orange trim", "#D05A4C"), false);
                tile.localRotation = Quaternion.Euler(-9,0,0);
            }
            PlaceRoll(room, new Vector3(3.85f,.97f,5.24f), false);
            Block(room, "Paper ledge", new Vector3(3.85f,.88f,5.24f), new Vector3(.38f,.06f,.35f), plum);
        }

        private static void PopArt(Transform room, float height)
        {
            var aqua=Surface("Aqua mosaic panels", "#FFFFFF", Pattern("Mosaic"), new Vector2(5,2));
            var red=Surface("Tomato red graphic trim", "#C54D39");
            var timber=Surface("Pop walnut", "#84543B");
            Block(room, "Mosaic rear wainscot", new Vector3(0,.77f,7.466f), new Vector3(10.0f,1.54f,.036f), aqua, false);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(room, "Mosaic side wainscot", new Vector3(side * 4.925f,.77f,Depth/2), new Vector3(.036f,1.54f,Depth-.5f), aqua, false);
                Block(room, "Pop red edge stripe", new Vector3(side * 4.895f,1.54f,Depth/2), new Vector3(.03f,.085f,Depth-.5f), red, false);
            }
            Block(room, "Mosaic rear graphic stripe", new Vector3(0,1.54f,7.438f), new Vector3(10f,.085f,.032f), red, false);
            var bathtub = ArtModel(room, "PopMosaicBathtub", new Vector3(-3.49f,0,2.10f), 10);
            FitCollider(bathtub);
            var vanity = ArtModel(room, "PopMosaicVanity", new Vector3(-.90f,0,7.05f));
            FitCollider(vanity);
            vanity.gameObject.AddComponent<Sink>();
            ArtModel(room, "PopMosaicMirror", new Vector3(-.90f,1.16f,7.41f));
            ArtModel(room, "PopMosaicPendant", new Vector3(.46f,height-.01f,6.37f));
            Lamp(room, "Pendant", new Vector3(.46f,height-1.0f,6.37f), "#FFD5A0", 1.5f,4.7f);
            ArtModel(room, "PopMosaicShutoff", new Vector3(.28f,.67f,7.32f));
            ToiletAt(room, new Vector3(2.84f,0,6.75f), open: true);
            Block(room, "Wooden window surround", new Vector3(-4.926f,2.13f,4.75f), new Vector3(.075f,1.32f,2.48f), timber,false);
            var windowLight=Surface("Pop window light", "#F5D896");
            Block(room, "Bright window behind blinds", new Vector3(-4.879f,2.14f,4.75f), new Vector3(.035f,1.18f,2.32f), windowLight,false);
            for (int i=0; i<11; ++i)
                Block(room, "Horizontal blind slat", new Vector3(-4.855f,1.61f+i*.106f,4.75f), new Vector3(.09f,.047f,2.34f), timber,false);
            var plant=ArtModel(room, "ImpressionistPlanter", new Vector3(-4.47f,0,5.11f),90);
            plant.localScale=Vector3.one*.49f;
            Block(room, "Walnut wash cabinet", new Vector3(-3.71f,.36f,5.29f), new Vector3(.63f,.72f,.58f), timber);
            Block(room, "Cherry mat", new Vector3(-.85f,.009f,4.95f), new Vector3(.83f,.018f,1.06f), red,false);
            StoreHigh(room, 3.49f, 3.54f, timber);
        }

        private static void ConfigureCorridor(Transform root)
        {
            var neutral=Surface("Neutral linen corridor", "#B8B2A4");
            var floor=Surface("Neutral stone corridor", "#8F8E86");
            var wood=Surface("Plain doorway trim", "#5E5147");
            Block(root,"Corridor floor",new Vector3(0,-.12f,0),new Vector3(21.06f,.24f,3f),floor);
            Block(root,"Corridor ceiling",new Vector3(0,3.23f,0),new Vector3(21.06f,.22f,3f),neutral);
            for(int side=-1;side<=1;side+=2)
            {
                Block(root,"Corridor end wall",new Vector3(side*10.48f,1.56f,0),new Vector3(.18f,3.12f,3f),neutral);
                Block(root,"Room divider infill",new Vector3(0,1.56f,side*1.61f),new Vector3(.38f,3.12f,.22f),neutral);
                foreach (float x in new[]{-5.35f,5.35f})
                {
                    for(int jamb=-1;jamb<=1;jamb+=2)
                        Block(root,"Plain door casing",new Vector3(x+1.13f*jamb,1.35f,side*1.49f),new Vector3(.12f,2.70f,.23f),wood);
                    Block(root,"Plain lintel",new Vector3(x,2.70f,side*1.49f),new Vector3(2.38f,.12f,.23f),wood);
                }
            }
            for(int i=-2;i<=2;i++) Lamp(root,"Corridor downlight",new Vector3(i*4.15f,2.87f,0),"#FFF0D9",1.7f,5.5f);
        }

        private static void Stall(Transform room, string name, float x, Material shade, bool skew = false)
        {
            var stall = Node(room,name,new Vector3(x,0,4.93f));
            var door = stall.gameObject.AddComponent<StallDoor>();
            var hinge=Node(stall,"Hinge",new Vector3(-.92f,0,0));
            door.DoorLeaf = door.DoorColliderPivot = hinge;
            door.OpenAngle = 98;
            if (skew)
            {
                var leaf=ArtModel(hinge,"ExpressionistDoor",new Vector3(.73f,0,0));
                leaf.localScale=new Vector3(1.59f,1.12f,1);
            }
            else Block(hinge,"Door leaf",new Vector3(.80f,1.04f,0),new Vector3(1.60f,1.92f,.08f),shade,false);
            var blocker=hinge.gameObject.AddComponent<BoxCollider>();
            blocker.center=new Vector3(.80f,1.04f,0); blocker.size=new Vector3(1.6f,1.92f,.08f);
            foreach(var side in new[]{-1,1})
                Block(stall,"Stall partition",new Vector3(side*.97f,1.09f,1.21f),new Vector3(.095f,2.18f,2.45f),shade);
            Block(stall,"Stall back",new Vector3(0,1.09f,2.43f),new Vector3(1.90f,2.18f,.09f),shade);
            ToiletAt(stall,new Vector3(0,0,1.84f));
            using var serialized = new SerializedObject(door);
            serialized.FindProperty("initialState").enumValueIndex = (int)StallDoorState.Open;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ToiletAt(Transform root, Vector3 location, bool open = false)
        {
            var fixture=Node(root,"Toilet",location);
            Model(fixture,"Facilities/Facilities-Toilet.fbx",Vector3.zero);
            Block(fixture,"Fixture collider",new Vector3(0,.22f,-.11f),new Vector3(.49f,.44f,.66f),null);
            ConfigureToilet(fixture.gameObject.AddComponent<Toilet>(), open);
        }

        public static void UpdateToilets()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var gallery=scene.GetRootGameObjects().Single(o=>o.name=="Gallery");
            foreach(var toilet in gallery.GetComponentsInChildren<Toilet>(true))
                ConfigureToilet(toilet,toilet.GetComponentInParent<StallDoor>()==null);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Gallery toilets.");
        }

        private static void ConfigureToilet(Toilet toilet, bool open)
        {
            var fixture=toilet.transform;
            var model=fixture.Find("Facilities-Toilet");
            var parts=model.GetComponentsInChildren<MeshRenderer>(true);
            var water=parts.Single(part=>part.name == "Water Surface");
            var tank=parts.Single(part=>part.name == "Tank");
            var front=Vector3.ProjectOnPlane(water.bounds.center-tank.bounds.center,Vector3.up);
            model.rotation=Quaternion.FromToRotation(front,-fixture.forward)*model.rotation;
            toilet.Interior=fixture.Find("Bowl opening");
            if(toilet.Interior==null) toilet.Interior=Node(fixture,"Bowl opening",Vector3.zero);
            toilet.Interior.position=water.bounds.center;
            toilet.Anchor=fixture.Find("Seat");
            if(toilet.Anchor==null) toilet.Anchor=Node(fixture,"Seat",Vector3.zero);
            toilet.Anchor.localPosition=new Vector3(toilet.Interior.localPosition.x,0,toilet.Interior.localPosition.z-.35f);
            toilet.Anchor.localRotation=Quaternion.Euler(0,180,0);
            if(open)
            {
                var areaNode=fixture.Find("Toilet use area");
                if(areaNode==null) areaNode=Node(fixture,"Toilet use area",new Vector3(0,0,-.76f));
                var area=areaNode.GetComponent<BoxCollider>();
                if(area==null) area=areaNode.gameObject.AddComponent<BoxCollider>();
                area.isTrigger=true;
                area.size=new Vector3(1.28f,.65f,1.25f);
                toilet.OpenUseArea=area;
            }
            var control=fixture.Find("Flush control");
            if(control==null) control=Node(fixture,"Flush control",Vector3.zero);
            var button=control.GetComponent<ToiletFlushButton>();
            if(button==null) button=control.gameObject.AddComponent<ToiletFlushButton>();
            var shape=control.GetComponent<BoxCollider>();
            if(shape==null) shape=control.gameObject.AddComponent<BoxCollider>();
            shape.isTrigger=true;
            button.SetToilet(toilet);
            toilet.SetFlushTarget(button.transform);
            button.SnapToModel();
            PrefabUtility.RecordPrefabInstancePropertyModifications(model);
            EditorUtility.SetDirty(toilet);
        }

        private static void Sink(Transform room,Vector3 position,float yaw,bool warp = false)
        {
            var fixture=Model(room,"Facilities/Facilities-Sink.fbx",position,yaw);
            if(warp) fixture.localScale = new Vector3(1.27f,.91f,.89f);
            FitCollider(fixture);
            fixture.gameObject.AddComponent<Sink>();
        }

        private static void UrinalAt(Transform room,Vector3 position)
        {
            var fixture=Node(room,"Urinal",position);
            Model(fixture,"Facilities/Facilities-Urinal.fbx",Vector3.zero);
            var urinal=fixture.gameObject.AddComponent<Urinal>();
            urinal.Center=new Vector3(0,.78f,-.12f); urinal.Front=new Vector3(0,0,-.63f);
            Block(fixture,"Porcelain collision",new Vector3(0,.72f,-.09f),new Vector3(.42f,.62f,.28f),null);
        }

        private static void StoreHigh(Transform room, float x, float z, Material wood)
        {
            var shelf=Node(room,"High supplies",new Vector3(x,0,z));
            Block(shelf,"Shelf top",new Vector3(0,2.03f,0),new Vector3(.97f,.09f,.42f),wood);
            Block(shelf,"Shelf backing",new Vector3(0,1.34f,.195f),new Vector3(.96f,2.65f,.055f),wood);
            foreach(var side in new[]{-1,1})
                Block(shelf,"Support",new Vector3(side*.415f,1.0f,.14f),new Vector3(.09f,2.0f,.09f),wood);
            PlaceRoll(room,new Vector3(x,2.10f,z-.05f),true);
            var stool = Node(room, "Step stool", new Vector3(x+.8f,0,z-1.4f));
            var collision=stool.gameObject.AddComponent<BoxCollider>();
            collision.center=new Vector3(0,.21f,0); collision.size=new Vector3(.54f,.42f,.48f);
            Block(stool,"Seat",new Vector3(0,.39f,0),new Vector3(.54f,.06f,.48f),wood,false);
            for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                    Block(stool,"Leg",new Vector3(i*.19f,.19f,j*.16f),new Vector3(.075f,.38f,.075f),wood,false);
            var item=stool.gameObject.AddComponent<StepStool>();
            item.PromptLabel="搬起凳子 · Space 跳上凳子";
        }

        private static void PlaceRoll(Transform room, Vector3 p, bool high)
        {
            var roll=Node(room, high ? "High paper roll" : "Paper roll", p);
            Model(roll,"Supplies/Supplies-PaperRoll.fbx",new Vector3(0,-.025f,0));
            // The imported roll origin differs from its interaction point. Keep the collider explicit.
            var shape=roll.gameObject.AddComponent<BoxCollider>();
            shape.size=new Vector3(.20f,.22f,.20f);
            var item=roll.gameObject.AddComponent<PaperRoll>();
            item.PickupHeightOffset=high ? 1.18f : .40f;
            if (high) item.StandingReachFloor=room;
        }

        private static CameraController CopyCamera(Scene scene)
        {
            var template=EditorSceneManager.OpenScene(Playground.ScenePath,OpenSceneMode.Additive);
            var source=template.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Map.Playground>(true)).Single().Camera;
            var rig=new GameObject("Local camera rig");
            SceneManager.MoveGameObjectToScene(rig,template);
            foreach(var root in new[]{source.transform.root,source.Eye.root,source.Shoulder.root,source.FirstPerson.transform.root,source.ThirdPerson.transform.root}.Distinct())
                root.SetParent(rig.transform,true);
            SceneManager.SetActiveScene(scene);
            var copy=Object.Instantiate(rig);
            copy.name=rig.name;
            EditorSceneManager.CloseScene(template,true);
            var camera=copy.GetComponentInChildren<CameraController>(true);
            camera.Output.enabled=true;
            return camera;
        }

        private static void RegisterMap()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<MapCatalog>(LobbyFlowBuilder.MapCatalogPath);
            var entries=Enumerable.Range(0,catalog.Count).Select(i=>catalog[i]).ToList();
            var entry=entries.SingleOrDefault(e=>e.ScenePath==ScenePath);
            if (entry==null) { entry=new MapCatalog.Entry{ScenePath=ScenePath}; entries.Add(entry); }
            entry.DisplayName="gallery";
            catalog.SetMaps(entries.ToArray());
            EditorUtility.SetDirty(catalog);
            EditorBuildSettings.scenes=EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)
                .Append(new EditorBuildSettingsScene(ScenePath,true)).ToArray();
        }

        private static void Verify(Scene scene)
        {
            var gallery=scene.GetRootGameObjects().Single(o=>o.name=="Gallery").transform;
            Physics.SyncTransforms();
            foreach(var style in Enum.GetNames(typeof(Style)))
            {
                var room=gallery.Find(style);
                var point=room.TransformPoint(new Vector3(0,1.09f,1.87f));
                if(!Physics.Raycast(point,Vector3.down,out var floor,1.2f) || floor.collider.name!="Floor" ||
                   !Physics.Raycast(point,Vector3.up,out var ceiling,4f) || ceiling.collider.name!="Ceiling")
                    throw new InvalidOperationException(style+" must have a solid floor and ceiling above the aisle");
                if(Physics.CheckCapsule(point+Vector3.down*.66f,point+Vector3.up*.45f,.28f))
                    throw new InvalidOperationException(style+" has a blocked main aisle");
            }
            if (gallery.GetComponentsInChildren<Toilet>().Length!=5 || gallery.GetComponentsInChildren<StepStool>().Length!=2)
                throw new InvalidOperationException("Gallery fixture count does not match its layout.");
        }

        private static Transform Node(Transform parent,string name,Vector3 position)
        {
            var node=new GameObject(name).transform;
            node.SetParent(parent,false); node.localPosition=position; return node;
        }

        private static Transform Block(Transform parent,string name,Vector3 position,Vector3 size,Material material,bool collision=true)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            part.name=name; part.SetParent(parent,false); part.localPosition=position; part.localScale=size;
            if(material==null) Object.DestroyImmediate(part.GetComponent<MeshRenderer>());
            else part.GetComponent<MeshRenderer>().sharedMaterial=material;
            if(!collision) Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }

        private static GameObject RequireModel(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path) ??
            throw new FileNotFoundException("Gallery model must be imported before generating the scene.",path);

        private static Transform Model(Transform room,string path,Vector3 p,float yaw=0) => Instance(room,Models+path,p,yaw,false);
        private static Transform ArtModel(Transform room,string name,Vector3 p,float yaw=0) => Instance(room,Art+name+".fbx",p,yaw,true);

        private static Transform Instance(Transform room,string path,Vector3 p,float yaw,bool galleryArt)
        {
            var part=((GameObject)PrefabUtility.InstantiatePrefab(RequireModel(path),room)).transform;
            part.localPosition=p; part.localRotation=Quaternion.Euler(0,yaw,0);
            if(galleryArt)
                foreach(var mesh in part.GetComponentsInChildren<MeshRenderer>(true))
                    mesh.sharedMaterials=mesh.sharedMaterials.Select(m=>m==null ? Surface("Ivory fallback","#DFC6A1") :
                        Surface(m.name, m.HasProperty("_Color") ? "#"+ColorUtility.ToHtmlStringRGB(m.color) : "#E0C1A6")).ToArray();
            return part;
        }

        private static void FitCollider(Transform part)
        {
            var bounds=new Bounds(); var first=true;
            foreach(var renderer in part.GetComponentsInChildren<MeshRenderer>())
            {
                var b=renderer.localBounds;
                for(int i=0;i<8;++i)
                {
                    var q=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                    q=part.InverseTransformPoint(renderer.transform.TransformPoint(q));
                    if(first) { bounds=new Bounds(q,Vector3.zero); first=false; } else bounds.Encapsulate(q);
                }
            }
            if(first) throw new InvalidOperationException(part.name+" has no renderers.");
            var shape=part.gameObject.AddComponent<BoxCollider>(); shape.center=bounds.center; shape.size=bounds.size;
        }

        private static void Lamp(Transform room,string name,Vector3 p,string html,float intensity,float range)
        {
            var lamp=Node(room,name,p).gameObject.AddComponent<Light>();
            lamp.type=LightType.Point; lamp.color=ColorOf(html); lamp.intensity=intensity; lamp.range=range;
        }

        private static Color ColorOf(string html) { ColorUtility.TryParseHtmlString(html,out var color); return color; }
        private static void EnsureFolder(string folder)
        {
            if(!AssetDatabase.IsValidFolder(Art+folder)) AssetDatabase.CreateFolder(Art.TrimEnd('/'),folder);
        }

        private static Material Surface(string name,string html, Texture2D texture=null,Vector2 scale=default)
        {
            if(Materials.TryGetValue(name,out var found)) return found;
            var path=Art+"Materials/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat==null)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit")) { name=name };
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.SetColor("_BaseColor",ColorOf(html));
            mat.SetFloat("_Smoothness", name.Contains("mosaic") ? .61f : .29f);
            mat.SetTexture("_BaseMap",texture);
            if(texture!=null) mat.SetTextureScale("_BaseMap",scale);
            if(name.Contains("Mirror")||name.Contains("Glass")||name.Contains("segment")) mat.SetFloat("_Cull",0f);
            if(name.Contains("Candle"))
            {
                mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor",new Color(.65f,.28f,.08f));
            }
            EditorUtility.SetDirty(mat); Materials.Add(name,mat); return mat;
        }

        private static Texture2D Pattern(string name)
        {
            var path=Art+"Textures/"+name+".png";
            var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(existing!=null) return existing;
            const int size=192;
            var raw=new Texture2D(size,size,TextureFormat.RGB24,false);
            var data=new Color[size*size];
            var cool=ColorOf(name=="Indigo"?"#374777":"#554679");
            var hot=ColorOf(name=="Indigo"?"#6F3462":"#D66240");
            for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float noise=Mathf.PerlinNoise(x*.082f,y*.13f);
                    Color color;
                    if(name=="Mosaic")
                    {
                        int i=x/12,j=y/12;
                        color=x%12==0||y%12==0 ? ColorOf("#D9D2B6") :
                            (i%8==4&&j%8==4 ? ColorOf("#C84C36") : ColorOf("#69A5A1")*(.81f+.25f*Mathf.PerlinNoise(i*1.13f,j*1.37f)));
                    }
                    else if(name=="Expressionism"||name=="Indigo")
                    {
                        float value=.5f+.5f*Mathf.Sin(y*.14f+4.7f*Mathf.Sin(x*.033f)+1.8f*Mathf.Sin(y*.065f+x*.035f));
                        color=Color.Lerp(cool,hot,value)*(.83f+.19f*noise);
                        if (name=="Indigo" && (x%22==0||y%21==0)) color*=.72f;
                    }
                    else if(name=="Marble")
                    {
                        float vein=Mathf.Pow(.5f+.5f*Mathf.Sin(y*.083f+x*.062f+9f*Mathf.PerlinNoise(x*.016f,y*.021f)),12);
                        color=Color.Lerp(Color.white,ColorOf("#BD9583"),vein*.53f)*(.87f+.13f*noise);
                    }
                    else
                    {
                        float dab=Mathf.PerlinNoise(x*.29f+y*.08f,y*.08f+x*.013f);
                        color=Color.Lerp(ColorOf("#B5BCAB"),Color.white,dab)*(.86f+.19f*noise);
                    }
                    data[y*size+x]=color;
                }
            raw.SetPixels(data); raw.Apply(); File.WriteAllBytes(path,raw.EncodeToPNG()); Object.DestroyImmediate(raw);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.filterMode=name=="Mosaic"?FilterMode.Point:FilterMode.Bilinear;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
