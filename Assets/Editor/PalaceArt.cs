using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NatureCalls.Facility;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static partial class PalaceBuilder
    {
        private const string ArtPath = "Assets/Art/Palace";
        private static readonly Dictionary<string, GameObject> ArtPrefabs = new();
        private static readonly Dictionary<string, Material> ArtMaterials = new();
        private static readonly HashSet<string> RoomDoors = new();
        // FBX maps the authored front (-Y) to +Z. These pieces use a -Z front in the placement plan.
        private static readonly HashSet<string> ForwardFacing = new()
        {
            "Boiserie", "DoorFrame", "Door", "Window", "Pilaster", "Sconce", "Sofa", "Armchair",
            "Chair", "Desk", "Bed", "Cabinet", "Wardrobe", "Bookcase", "StorageRack", "Toilet",
            "Cistern", "Sink", "Bath", "Mirror", "Fireplace"
        };

        private static readonly Dictionary<string, (string color, float smooth, float metal)> Palette = new()
        {
            ["Ivory"] = ("#EAD9BB", .35f, 0), ["Gilt"] = ("#C89742", .56f, .55f),
            ["Walnut"] = ("#65402D", .4f, 0), ["Rose"] = ("#97485A", .23f, 0),
            ["Linen"] = ("#ECD3AE", .17f, 0), ["Blue"] = ("#527580", .28f, 0),
            ["Sage"] = ("#708469", .36f, 0), ["Dark"] = ("#372927", .14f, 0),
            ["Copper"] = ("#A96742", .48f, .50f), ["Glass"] = ("#91B6C5", .48f, .10f),
            ["Flame"] = ("#FFD092", .30f, 0), ["Leaf"] = ("#526837", .16f, 0),
            ["Stone"] = ("#D7C2A5", .41f, 0), ["Porcelain"] = ("#AABFA3", .54f, 0),
            ["Water"] = ("#739E96", .78f, .07f), ["Panel"] = ("#F0E0C8", .26f, 0),
            ["Cloth"] = ("#8D4E50", .14f, 0)
        };

        private static Material Finish(string name, string color, string texture = null,
            float smoothness = .25f, float metallic = 0, Vector2 tiling = default, bool emission = false)
        {
            if (ArtMaterials.TryGetValue(name, out var cached)) return cached;
            string path = ArtPath + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(color, out var tint);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (texture != null)
            {
                var map = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath + "/Textures/" + texture + ".png");
                if (map == null) throw new FileNotFoundException("Palace texture missing: " + texture);
                material.SetTexture("_BaseMap", map);
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map));
                var wrap = tiling == default ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (importer.wrapMode != wrap || importer.anisoLevel != 4)
                {
                    importer.wrapMode = wrap;
                    importer.anisoLevel = 4;
                    importer.SaveAndReimport();
                }
                material.SetTextureScale("_BaseMap", tiling == default ? Vector2.one : tiling);
            }
            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", tint * (name == "Flame" ? 1.35f : .32f));
            }
            EditorUtility.SetDirty(material);
            return ArtMaterials[name] = material;
        }

        private static void PrepareArt()
        {
            ArtPrefabs.Clear();
            ArtMaterials.Clear();
            RoomDoors.Clear();
            foreach (string folder in new[] { "Materials", "Prefabs" })
                if (!AssetDatabase.IsValidFolder(ArtPath + "/" + folder)) AssetDatabase.CreateFolder(ArtPath, folder);

            string[] solid = { "Sofa", "Armchair", "Chair", "Bench", "CoffeeTable", "DiningTable", "Desk",
                "Worktable", "Bed", "Cabinet", "Wardrobe", "Bookcase", "StorageRack", "Toilet", "Sink",
                "Bath", "Fireplace", "Barrel", "Crate" };
            var models = AssetDatabase.FindAssets("t:Model", new[] { ArtPath + "/Models" });
            foreach (string guid in models)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                var root = new GameObject(name);
                try
                {
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                    var renderers = instance.GetComponentsInChildren<MeshRenderer>();
                    if (renderers.Length == 0) throw new InvalidOperationException(name + " has no imported mesh.");
                    foreach (var renderer in renderers)
                    {
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                        {
                            if (material == null || !Palette.TryGetValue(material.name, out var finish))
                                throw new InvalidOperationException("Unknown material on " + name + ": " + material?.name);
                            return Finish(material.name, finish.color, smoothness: finish.smooth, metallic: finish.metal,
                                emission: material.name is "Flame" or "Glass");
                        }).ToArray();
                        renderer.receiveShadows = true;
                    }
                    if (solid.Contains(name))
                    {
                        var bounds = renderers[0].bounds;
                        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                        var collider = root.AddComponent<BoxCollider>();
                        collider.center = bounds.center;
                        collider.size = bounds.size;
                    }
                    if (name == "Chandelier")
                        Lamp(root.transform, "Candlelight", new Vector3(0, -1.56f, 0), 4.2f, 14, true);
                    if (name == "Sconce")
                        Lamp(root.transform, "Candlelight", new Vector3(0, .32f, .46f), .62f, 4.2f, false);
                    ArtPrefabs[name] = PrefabUtility.SaveAsPrefabAsset(root, ArtPath + "/Prefabs/" + name + ".prefab");
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        private static GameObject Place(Transform parent, string model, Vector3 point, float yaw = 0, Vector3 scale = default)
        {
            if (!ArtPrefabs.TryGetValue(model, out var prefab) || prefab == null)
                throw new FileNotFoundException("Missing Palace FBX and prefab: " + model);
            var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (ForwardFacing.Contains(model)) yaw += 180;
            item.transform.SetLocalPositionAndRotation(point, Quaternion.Euler(0, yaw, 0));
            if (scale != default) item.transform.localScale = scale;
            return item;
        }

        private static void Paint(GameObject obj, Material material, string source = null)
        {
            foreach (var renderer in obj.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(old =>
                    source == null || old.name == source ? material : old).ToArray();
        }

        private static void Lamp(Transform parent, string name, Vector3 point, float intensity, float range, bool shadows)
        {
            var light = Node(parent, name, point).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1, .84f, .62f);
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = .67f;
            light.shadowBias = .06f;
        }

        private static void Furnish(Transform root)
        {
            var art = Node(root, "Palace art", Vector3.zero);
            foreach (var zone in Zones)
            {
                var room = root.Find(zone.Name);
                string stone = zone.Name is "Entrance hall" or "Central salon" ? "Marble"
                    : zone.Name is "Bathroom" or "WC" ? "PorcelainTile"
                    : zone.Name.Contains("corridor") || zone.Name is "Kitchen" or "Pantry" ? "ServantTile" : "Parquet";
                var bounds = zone.Bounds;
                room.Find("Floor").GetComponent<MeshRenderer>().enabled = false;
                var floor = Place(art, "Floor", new Vector3(bounds.center.x, zone.Elevation - .15f, bounds.center.y), 0,
                    new Vector3(bounds.width, .30f, bounds.height));
                floor.name = zone.Name + " stonework";
                Paint(floor, Finish(zone.Name + " floor", "#FFFFFF", stone, stone == "Marble" ? .45f : .28f,
                    tiling: new Vector2(bounds.width * .57f, bounds.height * .57f)));
                var decor = Node(art, zone.Name, Vector3.zero);
                FinishWalls(decor, zone);
                bool mainHall = zone.Name is "Entrance hall" or "Central salon";
                var chandelier = Place(decor, "Chandelier",
                    new Vector3(bounds.center.x, zone.Elevation + zone.Height - .012f, bounds.center.y),
                    scale: Vector3.one * (mainHall ? 1.55f : .81f));
                var light = chandelier.GetComponentInChildren<Light>();
                if (!mainHall)
                {
                    light.intensity = 1.7f;
                    light.range = 8;
                }
            }

            var wall = Finish("Cream plaster", "#DFCAB1", smoothness: .30f);
            foreach (Transform shell in root.Find("Walls"))
            {
                shell.GetComponent<MeshRenderer>().enabled = false;
                var s = shell.localScale;
                bool alongX = s.x > s.z;
                var visual = Place(art, "Wall", shell.position, alongX ? 0 : 90,
                    alongX ? s : new Vector3(s.z,s.y,s.x));
                visual.name = shell.name + " finish";
                Paint(visual, wall);
            }
            foreach (var opening in Openings)
            {
                float yaw = opening.AlongX ? 0 : 90;
                Vector3 scale = new Vector3(opening.Width + .24f, DoorHeight + .11f, .72f);
                Vector3 normal = (opening.AlongX ? Vector3.forward : Vector3.right) * .141f;
                Place(art, "DoorFrame", opening.Position - normal, yaw, scale);
                Place(art, "DoorFrame", opening.Position + normal, yaw + 180, scale);
            }

            var foyer = art.Find("Entrance hall");
            Rug(foyer,"EntryMedallion",0,1.09f,2.1f,1.7f,0);
            PlaceDoor(foyer,"Entrance west",new Vector3(-1.01f,0,.19f),0,1.0f,3.27f,false);
            PlaceDoor(foyer,"Entrance east",new Vector3(1.01f,0,.19f),180,1.0f,3.27f,false);
            Place(foyer,"DoorFrame",new Vector3(0,0,.19f),180,new Vector3(2.24f,3.35f,1.6f));
            Prop(foyer,"Bench",-5.2f,.47f,180,0);
            Prop(foyer,"Bench",5.2f,.47f,180,0);
            foreach (float x in new[] { -2.15f, 2.15f, -7.9f, 7.9f })
                Place(foyer, "Pilaster", new Vector3(x,0,5.82f), 0, new Vector3(1,1.57f,1));
            foreach (float x in new[] { -6.7f,6.7f })
            {
                Rug(foyer,"HeraldicRug",x,4.53f,2.40f,2.05f,0);
                Prop(foyer,"Cabinet",x,5.39f,elevation:0);
                Prop(foyer,"Flowers",x,5.39f,elevation:1.14f);
            }
            foreach (Transform flight in root.Find("Entrance stairs"))
            {
                foreach (Transform part in flight)
                {
                    if (part.name == "Handrail" || part.name == "Rail post")
                        part.GetComponent<MeshRenderer>().sharedMaterial = ArtMaterials["Gilt"];
                    if (!part.name.StartsWith("Step ", StringComparison.Ordinal)) continue;
                    var p = part.position;
                    var s = part.localScale;
                    Rug(foyer,"Runner",p.x,p.z,s.x * .58f,s.z * .98f,p.y+s.y*.5f);
                }
            }

            var salon = art.Find("Central salon");
            Rug(salon,"SalonRug",0,14.85f,6.4f,4.8f);
            Prop(salon,"Sofa",-3.3f,14.75f,-90);
            Prop(salon,"Sofa",3.3f,14.75f,90);
            Prop(salon,"CoffeeTable",0,14.70f);
            Prop(salon,"Flowers",0,14.70f,elevation:UpperLevel+.58f);
            Prop(salon,"Armchair",-1.5f,16.40f);
            Prop(salon,"Armchair",1.5f,16.40f);
            Prop(salon,"Fireplace",-.96f,17.45f);
            Picture(salon, "GardenPanel", new Vector3(-.95f,UpperLevel+1.72f,17.70f), 0, 1.88f, 1.58f);
            Prop(salon,"Cabinet",-6.9f,14.9f,-90);
            Prop(salon,"Flowers",-6.9f,14.9f,elevation:UpperLevel+1.14f);

            var library = art.Find("Library");
            Rug(library,"FloralRug",-14.75f,14.1f,4.4f,5.5f);
            Prop(library,"Bookcase",-17.45f,12.8f,-90);
            Prop(library,"Bookcase",-17.45f,15.2f,-90);
            Prop(library,"Desk",-14.7f,14.18f,180);
            Prop(library,"Chair",-14.7f,15.38f);
            Prop(library,"Candelabrum",-15.20f,14.15f,elevation:UpperLevel+.88f);
            Prop(library,"Armchair",-15.7f,7.4f,-35);
            Prop(library,"Cabinet",-16.25f,17.37f);
            Prop(library,"Flowers",-16.25f,17.37f,elevation:UpperLevel+1.14f);

            var dining = art.Find("Dining room");
            Rug(dining,"DiningRug",14.6f,14.2f,4.5f,6.45f);
            Prop(dining,"DiningTable",14.6f,14.2f);
            for (int i = -1; i <= 1; i++)
            {
                Prop(dining,"Chair",13.20f,14.2f+i*.99f,-90);
                Prop(dining,"Chair",16.00f,14.2f+i*.99f,90);
            }
            Prop(dining,"Chair",14.6f,12.05f,180);
            Prop(dining,"Chair",14.6f,16.35f);
            Prop(dining,"Flowers",14.6f,14.2f,elevation:UpperLevel+.91f);
            Prop(dining,"Candelabrum",14.6f,13.13f,elevation:UpperLevel+.91f);
            Prop(dining,"Candelabrum",14.6f,15.27f,elevation:UpperLevel+.91f);
            Prop(dining,"Cabinet",16.6f,17.46f);
            Picture(dining, "GardenPanel", new Vector3(14.6f,UpperLevel+1.96f,17.70f), 0, 1.30f, 1.25f);

            var bed = art.Find("Bedchamber");
            Rug(bed,"BedRug",-13.3f,22.9f,5.3f,5.5f);
            Prop(bed,"Bed",-15.15f,23.0f,-90);
            Prop(bed,"Cabinet",-16.7f,21.0f,-90);
            Prop(bed,"Flowers",-16.7f,21,elevation:UpperLevel+1.14f);
            Prop(bed,"Bench",-12.05f,23,90);
            Prop(bed,"Fireplace",-9.25f,27.44f);
            Prop(bed,"Armchair",-9.9f,25.6f,180);
            Prop(bed,"Cabinet",-9.1f,18.57f,180);

            var wardrobe = art.Find("Wardrobe");
            Rug(wardrobe,"FloralRug",-4,25.1f,3.3f,2.2f);
            Prop(wardrobe,"Wardrobe",-6.42f,25.2f,-90);
            Prop(wardrobe,"Wardrobe",-1.58f,25.2f,90);
            Prop(wardrobe,"Bench",-4,24.85f,90);
            Prop(wardrobe,"Cabinet",-2.15f,19.5f,90);
            Prop(wardrobe,"Mirror",-1.17f,19.5f,90,UpperLevel+1.13f);

            var bath = art.Find("Bathroom");
            Rug(bath,"BathRug",2.0f,25.05f,1.38f,1.64f);
            Prop(bath,"Bath",.15f,25.9f);
            Prop(bath,"Bench",3.88f,25.46f,90);
            Prop(bath,"Sink",.1f,20.5f,-90);
            Prop(bath,"Mirror",-.84f,20.5f,-90,UpperLevel+1.22f);
            Prop(bath,"Cabinet",3.78f,20.1f,90);
            Prop(bath,"Flowers",3.78f,20.1f,elevation:UpperLevel+1.13f);

            var wc = art.Find("WC");
            Prop(wc,"Toilet",7.37f,24.75f,90);
            Prop(wc,"Cistern",7.71f,24.75f,90);
            Prop(wc,"Sink",5.67f,20.54f,-90);
            Prop(wc,"Mirror",5.15f,20.54f,-90,UpperLevel+1.22f);
            Rug(wc,"BathRug",6.54f,24.75f,1.10f,1.48f);

            var pantry = art.Find("Pantry");
            Prop(pantry,"StorageRack",13.25f,18.52f,180);
            Prop(pantry,"StorageRack",17.48f,20.2f,90);
            Prop(pantry,"Barrel",12.3f,22.34f);
            Prop(pantry,"Crate",13.25f,22.36f);

            var kitchen = art.Find("Kitchen");
            Prop(kitchen,"Fireplace",12.55f,27.38f);
            Prop(kitchen,"Worktable",12.91f,24.27f);
            Prop(kitchen,"Sink",17.38f,27.02f,90);
            Prop(kitchen,"StorageRack",11.47f,25.7f,-90);
            Prop(kitchen,"Barrel",17.3f,23.64f);

            foreach (float x in new[] { -19.5f, 19.5f })
            {
                var corridor = art.Find(x < 0 ? "West service corridor" : "East service corridor");
                Prop(corridor,"Crate",x+Mathf.Sign(x)*.96f,14.6f);
                Prop(corridor,"Barrel",x+Mathf.Sign(x)*.90f,21.4f);
            }
            foreach (float x in new[] { -15f, -8, 0, 7, 14 })
                Prop(art.Find("North service corridor"),"Bench",x,31.36f);
        }

        private static void FinishWalls(Transform parent, Zone zone)
        {
            var r = zone.Bounds;
            bool service = zone.Name.Contains("service") || zone.Name is "Kitchen" or "Pantry";
            bool wet = zone.Name is "WC" or "Bathroom";
            string pattern = zone.Name is "Bedchamber" or "Dining room" ? "RoseBrocade" : "SageBrocade";
            var wallpaper = Finish(pattern, "#FFFFFF", pattern);
            var trim = Finish("Cornice pattern", "#FFFFFF", "CeilingFrieze");
            var tile = Finish("Porcelain dado", "#FFFFFF", "PorcelainTile", .37f);
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float line = side == 0 ? r.yMin : side == 1 ? r.yMax : side == 2 ? r.xMin : r.xMax;
                float start = alongX ? r.xMin : r.yMin;
                float end = alongX ? r.xMax : r.yMax;
                float inward = side % 2 == 0 ? 1 : -1;
                float yaw = side == 0 ? 180 : side == 1 ? 0 : side == 2 ? -90 : 90;
                Vector3 At(float t,float height,float inset) => alongX
                    ? new(t,zone.Elevation+height,line+inward*inset)
                    : new(line+inward*inset,zone.Elevation+height,t);
                var openings = Openings.Where(o => o.AlongX == alongX && Mathf.Abs(o.Line-line) < .01f)
                    .Where(o => o.Center > start && o.Center < end).OrderBy(o => o.Center);
                if (!service)
                {
                    int bands = Mathf.Max(1, Mathf.RoundToInt((end-start)/2.0f));
                    float width = (end-start-.44f)/bands;
                    for (int i=0; i<bands; i++)
                    {
                        var cornice = Place(parent,"Wall",At(start+.22f+(i+.5f)*width,zone.Height-.22f,.147f),
                            yaw,new Vector3(width,.38f,.048f));
                        Paint(cornice,trim);
                    }
                }
                float edge = start + .22f;
                foreach (var door in openings)
                {
                    Decorate(edge, door.Center - door.Width / 2 - .27f);
                    edge = door.Center + door.Width / 2 + .27f;
                    if (door.Width < 2.05f && (service || wet) && edge + 1.0f < end)
                    {
                        if (RoomDoors.Add(door.Name))
                        {
                            float doorYaw = door.AlongX ? 0 : 90;
                            var along = Quaternion.Euler(0,doorYaw,0)*Vector3.right;
                            PlaceDoor(parent,door.Name,door.Position-along*(door.Width/2-.06f),
                                doorYaw,door.Width-.12f,DoorHeight-.06f,true);
                        }
                    }
                }
                Decorate(edge,end-.22f);

                void Decorate(float a,float b)
                {
                    float size = b-a;
                    if (size < .54f) return;
                    int modules = Mathf.Max(1,Mathf.RoundToInt(size/1.95f));
                    float moduleWidth = size/modules;
                    for (int i=0;i<modules;i++)
                    {
                        float center = a+(i+.5f)*moduleWidth;
                        bool window = !service && !wet && size >= 3.9f && i % 3 == 1 && IsExterior(zone,side);
                        if (window)
                        {
                            Place(parent,"Window",At(center,.66f,.15f),yaw,new Vector3(moduleWidth/2.15f,1.02f,1));
                        }
                        else if (!service && !wet)
                        {
                            var panel = Place(parent,"Boiserie",At(center,.10f,.146f),yaw,
                                new Vector3(moduleWidth/1.54f,(zone.Height-.78f)/2.83f,1));
                            Paint(panel,wallpaper,"Panel");
                        }
                        if (wet)
                        {
                            var dado = Place(parent,"Wall",At(center,.74f,.141f),yaw,new Vector3(moduleWidth,1.48f,.041f));
                            Paint(dado,tile);
                        }
                        if ((i % 3 == 0 || modules == 1) && moduleWidth > 1.15f && (side == 1 || side == 3))
                            Place(parent,"Sconce",At(center,2.38f,.23f),yaw);
                    }
                }
            }
        }

        private static void PlaceDoor(Transform parent, string name, Vector3 hinge, float yaw,
            float width, float height, bool initiallyOpen)
        {
            var root = Node(parent, name + " door", hinge);
            root.localRotation = Quaternion.Euler(0,yaw,0);
            var pivot = Node(root,"Hinge",Vector3.zero);
            Place(pivot,"Door",new Vector3(width/2,0,0),180,new Vector3(width/.93f,height/2.46f,1));
            var panel = pivot.gameObject.AddComponent<BoxCollider>();
            panel.center = new Vector3(width/2,height/2,0);
            panel.size = new Vector3(width,height,.23f);
            var door = root.gameObject.AddComponent<Door>();
            door.Leaf = pivot;
            door.Panel = panel;
            door.InitiallyOpen = initiallyOpen;
            door.SetOpen(initiallyOpen);
        }

        private static bool IsExterior(Zone zone,int side)
        {
            // Tall windows are inset in the outer walls only.
            return (zone.Name=="Entrance hall" && side!=1)
                || ((zone.Name=="Library" || zone.Name=="Dining room") && side==0);
        }

        private static void Prop(Transform parent,string model,float x,float z,float yaw=0,float elevation=UpperLevel)
            => Place(parent,model,new Vector3(x,elevation,z),yaw);

        private static void Rug(Transform parent,string pattern,float x,float z,float width,float depth,float elevation=UpperLevel)
        {
            var rug = Place(parent,"Rug",new Vector3(x,elevation+.013f,z),0,new Vector3(width,.015f,depth));
            Paint(rug,Finish(pattern,"#FFFFFF",pattern,.13f));
            rug.name = pattern;
        }

        private static void Picture(Transform parent,string pattern,Vector3 point,float yaw,float width,float height)
        {
            var panel = Place(parent,"Wall",point+Vector3.up*height*.5f,yaw,new Vector3(width,height,.045f));
            Paint(panel,Finish(pattern,"#FFFFFF",pattern,.27f));
        }
    }
}
