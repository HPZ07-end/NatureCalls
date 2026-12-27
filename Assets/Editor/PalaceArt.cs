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
            "StateArch", "FlutedColumn", "MantelClock", "LinenRail", "PlateRail", "Luggage", "Festoon",
            "RoyalCrest", "ClayLandscape", "Valance", "ClayCameo", "Boiserie", "DoorFrame", "Door", "Window", "Pilaster", "Sconce", "Sofa", "Armchair",
            "Chair", "Desk", "Bed", "Cabinet", "Wardrobe", "Bookcase", "StorageRack", "Toilet",
            "Cistern", "Sink", "Bath", "Mirror", "Fireplace"
        };

        private static readonly Dictionary<string, (string color, float smooth, float metal)> Palette = new()
        {
            ["Ivory"] = ("#EADBBE", .21f, 0), ["Gilt"] = ("#DFA957", .38f, .31f),
            ["Walnut"] = ("#714832", .23f, 0), ["Rose"] = ("#873F48", .23f, 0),
            ["Linen"] = ("#ECD3AE", .17f, 0), ["Blue"] = ("#527580", .28f, 0),
            ["Sage"] = ("#708469", .36f, 0), ["Dark"] = ("#372927", .14f, 0),
            ["Copper"] = ("#B9784F", .36f, .31f), ["Glass"] = ("#FBEAC6", .40f, .06f),
            ["Flame"] = ("#FFD092", .30f, 0), ["Leaf"] = ("#526837", .16f, 0),
            ["Stone"] = ("#D7C2A5", .41f, 0), ["Porcelain"] = ("#B8D1C2", .39f, 0),
            ["Water"] = ("#739E96", .67f, .07f), ["Panel"] = ("#F0E0C8", .26f, 0),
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
            if(texture==null && !emission && name!="Water")
                ApplyClay(material,Vector2.one,null,metallic>0?.32f:.64f);
            if (emission)
            {
                material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", tint * (name == "Flame" ? 2.05f : .116f));
            }
            EditorUtility.SetDirty(material);
            return ArtMaterials[name] = material;
        }

        private static void PrepareArt()
        {
            MakeSurfaces();
            ArtPrefabs.Clear();
            ArtMaterials.Clear();
            RoomDoors.Clear();
            foreach (string folder in new[] { "Materials", "Prefabs" })
                if (!AssetDatabase.IsValidFolder(ArtPath + "/" + folder)) AssetDatabase.CreateFolder(ArtPath, folder);

            string[] solid = { "Footstool", "Throne", "Pianoforte", "Ledge", "OrangeryPot", "Sofa", "Armchair", "Chair", "Bench", "CoffeeTable", "DiningTable", "Desk",
                "Worktable", "Bed", "Cabinet", "Wardrobe", "Bookcase", "StorageRack", "Toilet", "Sink",
                "Bath", "Fireplace", "Barrel", "Crate" };
            var models = AssetDatabase.FindAssets("t:Model", new[] { ArtPath + "/Models" });
            foreach (string guid in models)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                // Task visuals load individual meshes and their embedded materials from this library.
                if (name == "Floristry") continue;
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
                        Lamp(root.transform, "Candlelight", new Vector3(0, .38f, .54f), .22f, 4.2f, false);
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
            if(model=="ClayLandscape") Paint(item,ArtMaterials["Porcelain"],"Glass");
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
            light.type = shadows ? LightType.Spot : LightType.Point;
            if(shadows)
            {
                light.transform.localRotation=Quaternion.Euler(90,0,0);
                light.spotAngle=126;
                light.innerSpotAngle=65;
            }
            light.color = new Color(1, .84f, .62f);
            light.intensity = shadows ? intensity*2.0f : intensity*1.3f;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = .79f;
            light.shadowBias = .06f;
            light.shadowNormalBias = .15f;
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
                bool oak=stone=="Parquet";
                Paint(floor,Clay(zone.Name+" floor","#FFFFFF",new Vector2(bounds.width,bounds.height)/(oak?3.2f:1.65f),
                    oak?boards:stoneware,.31f));
                var decor = Node(art, zone.Name, Vector3.zero);
                FinishWalls(decor, zone);
                InstallVault(decor,zone);
                if (zone.Name=="Winter garden") { WinterGarden(decor); continue; }
                if (zone.Name is "State dining" or "Entrance porch") continue;
                var focal = zone.Name switch
                {
                    "Dining room" => new Vector2(14.6f,14.2f),
                    "Bedchamber" => new Vector2(-13.3f,22.9f),
                    _ => bounds.center
                };
                bool mainHall = zone.Name is "Entrance hall" or "Central salon";
                var chain=decor.Find("Pendant chain");
                chain.position=new Vector3(focal.x,chain.position.y,focal.y);
                var chandelier = Place(decor, "Chandelier",
                    new Vector3(focal.x, zone.Elevation + zone.Suspension - .012f, focal.y),
                    scale: Vector3.one * (mainHall ? 1.55f : .81f));
                if(zone.Height>=6)
                {
                    Place(chandelier.transform,"CrystalBasket",Vector3.zero);
                    var glow=Node(chandelier.transform.Find("Candlelight"),"Warm glass",new Vector3(0,1.01f,0)).gameObject.AddComponent<Light>();
                    glow.type=LightType.Point;
                    glow.color=new Color(1,.8f,.51f);
                    glow.range=4.5f;
                    glow.intensity=.54f;
                }
                var light = chandelier.GetComponentInChildren<Light>();
                if (!mainHall)
                {
                    light.intensity = 4.1f;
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

            StateRooms(art);
            var foyer = art.Find("Entrance hall");
            foreach(int sign in new[]{-1,1})
            {
                Prop(foyer,"OrangeryPot",sign*.92f,5.20f,sign*23,0);
                Lamp(foyer,"Stair wash",new Vector3(sign*3.6f,3.9f,2.3f),2.2f,6,true);
            }
            Rug(foyer,"EntryMedallion",0,1.09f,2.1f,1.7f,0);
            PlaceDoor(foyer,"Entrance west",new Vector3(-1.01f,0,0),0,1.0f,2.74f,false);
            PlaceDoor(foyer,"Entrance east",new Vector3(1.01f,0,0),180,1.0f,2.74f,false);
            var porch=art.Find("Entrance porch");
            Rug(porch,"HeraldicRug",0,-1.8f,3.2f,2.1f,0);
            Prop(porch,"Bench",-2.43f,-1.8f,-90,0);
            Prop(porch,"Bench",2.43f,-1.8f,90,0);
            Prop(foyer,"Bench",-5.2f,.47f,180,0);
            Prop(foyer,"Bench",5.2f,.47f,180,0);
            foreach (float x in new[] { -1.31f, 1.31f, -5.0f, 5.0f })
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
                    if (part.name is "Handrail" or "Rail post" || part.name.StartsWith("Step "))
                    {
                        part.GetComponent<MeshRenderer>().enabled=false;
                        var trim=Place(foyer,"SoftBlock",part.position,0,part.localScale);
                        trim.transform.rotation=part.rotation;
                        Paint(trim,ArtMaterials[part.name=="Handrail"?"Walnut":part.name=="Rail post"?"Gilt":"Ivory"]);
                    }
                    if(part.name=="Rail post")
                        Place(foyer,"Baluster",part.position,flight.name=="East stair"?40:-40);
                    if (!part.name.StartsWith("Step ", StringComparison.Ordinal)) continue;
                    var p = part.position;
                    var s = part.localScale;
                    Rug(foyer,"Runner",p.x,p.z,s.x * .68f,s.z * .99f,p.y+s.y*.5f);
                    var riser=Place(foyer,"SoftBlock",new Vector3(p.x,s.y-.075f,p.z-.151f),0,new Vector3(s.x*.68f,.15f,.025f));
                    Paint(riser,ArtMaterials["Rose"]);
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
            Prop(kitchen,"Worktable",17.24f,25.12f,90);
            Prop(kitchen,"Sink",17.38f,27.02f,90);
            Prop(kitchen,"StorageRack",11.47f,25.7f,-90);
            Prop(kitchen,"Barrel",17.3f,23.64f);

            DressRooms(art);
        }

        private static void FinishWalls(Transform parent, Zone zone)
        {
            var r = zone.Bounds;
            bool service = (zone.Bounds.yMin==0 && zone.Name!="Entrance hall") || zone.Name.Contains("service") || zone.Name is "Kitchen" or "Pantry";
            bool wet = zone.Name is "WC" or "Bathroom";
            bool crimson=zone.Name is "State dining" or "Royal suite" or "Dining room" or "Bedchamber";
            string hue=zone.Name switch
            {
                "Royal suite" => "#55728B", "Store room" => "#667B65",
                "Wardrobe" => "#A9B7AB", "East gallery" => "#CFB58C", "West gallery" => "#B5BBA8",
                _ => crimson?"#912F40":"#EAD9BB"
            };
            var wallpaper=Clay("Clay panel "+zone.Name,hue,new Vector2(1.6f,zone.Spring*.48f),service?grain:damask,.59f);
            var trim=ArtMaterials["Ivory"];
            var tile=Clay("Porcelain dado","#B4D4D1",new Vector2(5,4),porcelain,.34f);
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
                        var cornice = Place(parent,"Wall",At(start+.22f+(i+.5f)*width,zone.Spring-.32f,.147f),
                            yaw,new Vector3(width,.31f,.165f));
                        Paint(cornice,trim);
                    }
                }
                float edge = start + .22f;
                foreach (var door in openings)
                {
                    Decorate(edge, door.Center - door.Width / 2 - .27f);
                    edge = door.Center + door.Width / 2 + .27f;
                    if(zone.Height>=7 && !service)
                    {
                        float lintel=door.Position.y-zone.Elevation+DoorHeight;
                        float high=zone.Spring-(lintel+.42f);
                        var overdoor=Place(parent,"SoftBlock",At(door.Center,lintel+.31f+high*.5f,.154f),yaw,
                            new Vector3(door.Width+.32f,high,.095f));
                        Paint(overdoor,wallpaper);
                        float span=Mathf.Min(high*.45f,door.Width*.45f);
                        Place(parent,"RoyalCrest",At(door.Center,lintel+.28f+high*.49f,.246f),yaw,
                            new Vector3(span,span,1));
                    }
                    if (door.Name.StartsWith("Garden ") || (door.Width < 2.05f && (service || wet) && edge + 1.0f < end))
                    {
                        if (RoomDoors.Add(door.Name))
                        {
                            float doorYaw = door.AlongX ? (door.Name=="Dining pantry" ? 180 : 0) : (door.Name=="Kitchen gallery" ? 270 : 90);
                            var along = Quaternion.Euler(0,doorYaw,0)*Vector3.right;
                            PlaceDoor(parent,door.Name,door.Position-along*(door.Width/2-.095f),
                                doorYaw,door.Width-.19f,DoorHeight-.06f,true);
                        }
                    }
                }
                Decorate(edge,end-.22f);

                void Decorate(float a,float b)
                {
                    float size = b-a;
                    if (size < .54f) return;
                    int modules = Mathf.Max(1,Mathf.RoundToInt(size/(zone.Height>=7?3.2f:2.35f)));
                    float moduleWidth = size/modules;
                    for (int i=0;i<modules;i++)
                    {
                        float center = a+(i+.5f)*moduleWidth;
                        bool window = !service && !wet && size >= 3.9f && (zone.Name=="Winter garden" ? i%3!=2 : i%3==1) && IsExterior(zone,side)
                            && !(zone.Name=="Royal suite" && side==3);
                        if (window)
                        {
                            var windowFrame=Place(parent,"Window",At(center,zone.Name=="Winter garden"?.32f:.66f,.15f),yaw,new Vector3(moduleWidth/2.15f,(zone.Spring-(zone.Name=="Winter garden"?.61f:.95f))/2.87f,1));
                            DaylightPane(windowFrame,zone.Name is "Winter garden" or "Entrance porch");
                            Place(parent,"Valance",At(center,zone.Spring-.46f,.48f),yaw,new Vector3(moduleWidth*.43f,1.44f,1));
                            var daylight=Node(parent,"Window light",At(center,zone.Spring*.68f,.65f)).gameObject.AddComponent<Light>();
                            daylight.type=LightType.Spot;
                            daylight.transform.rotation=Quaternion.Euler(31,yaw+196,0);
                            daylight.spotAngle=84;
                            daylight.cookie=windowLight;
                            daylight.innerSpotAngle=48;
                            daylight.range=10;
                            bool behindBed=zone.Name=="Royal suite";
                            if(behindBed)
                            {
                                daylight.transform.position=At(center,zone.Spring*.83f,.72f);
                                daylight.transform.rotation=Quaternion.Euler(32,yaw+158,0);
                            }
                            daylight.intensity=behindBed?3.7f:zone.Name=="Winter garden"?8:21;
                            daylight.shadows=zone.Name=="Winter garden"?LightShadows.None:LightShadows.Soft;
                            daylight.shadowStrength=.67f;
                            daylight.shadowBias=.07f;
                            daylight.shadowNormalBias=.16f;
                            daylight.color=new Color(.87f,.94f,1);
                        }
                        else if (!service && !wet)
                        {
                            var panel = Place(parent,"Boiserie",At(center,.10f,.146f),yaw,
                                new Vector3(moduleWidth/1.54f,(zone.Spring-.60f)/2.83f,1));
                            Paint(panel,wallpaper,"Panel");
                            if(zone.Height>=7 && i>0)
                                Place(parent,"Pilaster",At(center-moduleWidth/2,.02f,.26f),yaw,
                                    new Vector3(.86f,(zone.Spring-.38f)/3.1f,.83f));
                            if(moduleWidth>1.55f && zone.Height>=7 && i%3==1 &&
                                !(zone.Name=="Royal suite" && side is 1 or 3) &&
                                !(zone.Name=="Throne room" && side==1 && center>16))
                            {
                                float scale=Mathf.Min(moduleWidth*.43f,(zone.Spring-1.8f)/2.65f);
                                string relief=side==1 || side==2?"ClayLandscape":"ClayCameo";
                                Place(parent,relief,At(center,zone.Spring*.56f,.29f),yaw,Vector3.one*scale);
                            }
                        }
                        if(service || wet)
                        {
                            float h=wet?1.5f:1.11f;
                            if(!wet)
                            {
                                var basePanel=Place(parent,"Wall",At(center,h*.5f,.143f),yaw,new Vector3(moduleWidth,h,.043f));
                                Paint(basePanel,Clay("Service wainscot "+zone.Name,zone.Name=="Laundry"?"#889FA5":"#788B80",Vector2.one));
                                var inset=Place(parent,"SoftBlock",At(center,h*.52f,.17f),yaw,
                                    new Vector3(moduleWidth-.13f,h-.18f,.065f));
                                Paint(inset,Clay("Wainscot inset","#82968B",Vector2.one));
                            }
                            var mould=Place(parent,"SoftBlock",At(center,h,.18f),yaw,new Vector3(moduleWidth,.095f,.12f));
                            Paint(mould,ArtMaterials[wet?"Ivory":"Walnut"]);
                            var skirting=Place(parent,"SoftBlock",At(center,.075f,.19f),yaw,new Vector3(moduleWidth,.146f,.13f));
                            Paint(skirting,ArtMaterials[wet?"Ivory":"Walnut"]);
                        }
                        if (wet)
                        {
                            var dado = Place(parent,"Wall",At(center,.74f,.141f),yaw,new Vector3(moduleWidth,1.48f,.041f));
                            Paint(dado,tile);
                        }
                        bool gallery=zone.Name is "West gallery" or "East gallery";
                        if(!window && !service && !wet && moduleWidth>1.33f && (gallery || zone.Height>=6.6f))
                        {
                            Place(parent,"Festoon",At(center,zone.Spring-.78f,.267f),yaw,
                                new Vector3(moduleWidth*.421f,Mathf.Min(1.22f,moduleWidth*.42f),.88f));
                            if(gallery && (side==2 || (side==3 && i%3!=0)) && !(zone.Name=="East gallery" && side==2 && center>18))
                                Place(parent,i%2==0?"ClayLandscape":"ClayCameo",At(center,2.13f,.285f),yaw,Vector3.one*.681f);
                        }
                        bool clockBay=side==1 && (zone.Name=="West gallery" ||
                            (zone.Name=="Wardrobe" && center< -4) ||
                            (zone.Name=="Royal suite" && center< -17));
                        if (!window && !clockBay && (i % 3 == 0 || modules == 1) && moduleWidth > 1.15f && (side == 1 || side == 3))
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
            var model=Place(pivot,"Door",new Vector3(width/2,0,0),180,new Vector3(width/.93f,height/2.46f,1));
            // Import axes can flip the leaf. Measure both protruding brass grips at hand height.
            var grips=model.GetComponentsInChildren<MeshFilter>()
                .SelectMany(f=>f.sharedMesh.vertices.Select(v=>pivot.InverseTransformPoint(f.transform.TransformPoint(v))))
                .Where(p=>Mathf.Abs(p.z)>.12f && p.y>.34f*height && p.y<.5f*height).ToArray();
            if(grips.Length==0)throw new InvalidOperationException("Missing grips on "+name);
            float grip=grips.Average(v=>v.x);
            if(grip<width*.5f)model.transform.Rotate(0,180,0);
            Debug.Log($"PALACE_GRIP {name} x={Mathf.Max(grip,width-grip):F2}/{width:F2} h={grips.Average(v=>v.y):F2}");
            var panel = pivot.gameObject.AddComponent<BoxCollider>();
            panel.center = new Vector3(width/2,height/2,0);
            panel.size = new Vector3(width,height,.14f);
            var door = root.gameObject.AddComponent<Door>();
            door.Leaf = pivot;
            door.Panel = panel;
            door.InitiallyOpen = initiallyOpen;
            door.SolidWhenOpen = true;
            if (name.StartsWith("Garden ") || name is "Entrance west" or "Bath south" or "Pantry gallery") door.OpenAngle = -90;
            door.SetOpen(initiallyOpen);
            pivot.localRotation=Quaternion.Euler(0,initiallyOpen?door.OpenAngle:0,0);
        }

        private static bool IsExterior(Zone zone,int side)
        {
            // Tall windows are inset in the outer walls only.
            return (zone.Bounds.yMax==35 && side==1) || (zone.Bounds.xMin==-20 && side==2)
                || (zone.Bounds.xMax>=18 && side==3) || (zone.Name=="Entrance hall" && side!=1)
                || (zone.Name is "State dining" or "Entrance porch" && side==0);
        }

        private static void Prop(Transform parent,string model,float x,float z,float yaw=0,float elevation=UpperLevel)
        {
            var placed = Place(parent,model,new Vector3(x,elevation,z),yaw);
            if (model == "Flowers" && placed.TryGetComponent<Item>(out var item))
            {
                Physics.SyncTransforms();
                PalaceLayoutCorrections.SnapToSupport(item);
            }
        }

        private static void Rug(Transform parent,string pattern,float x,float z,float width,float depth,float elevation=UpperLevel)
        {
            var rug = Place(parent,"Rug",new Vector3(x,elevation+.013f,z),0,new Vector3(width,.015f,depth));
            var rugMap=pattern switch
            {
                "BedRug" or "BathRug" or "FloralRug" => tapestry,
                "Runner" => grain,
                _ => weave
            };
            var felt=Clay("Felt "+pattern,"#FFFFFF",Vector2.one,rugMap,.30f);
            if(pattern=="Runner")felt.SetColor("_BaseColor",new Color(.57f,.13f,.18f));
            Paint(rug,felt);
            rug.name = pattern;
        }

        private static void Picture(Transform parent,string pattern,Vector3 point,float yaw,float width,float height)
        {
            Place(parent,"ClayCameo",point+Vector3.up*height*.5f,yaw,new Vector3(width/1.58f,height/2.18f,1));
        }
    }
}
