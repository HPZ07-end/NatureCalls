using NatureCalls.Facility;
using NatureCalls.Tasks;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NatureCalls.Editor
{
    /// <summary>Small, repeatable authoring corrections for decorative Palace props that drifted into their supports.</summary>
    public static class PalaceLayoutCorrections
    {
        [MenuItem("NatureCalls/Layout/Correct Palace Prop Supports")]
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Palace.unity", OpenSceneMode.Single);
            Physics.SyncTransforms();
            var manager = Object.FindFirstObjectByType<PalaceTaskManager>();
            AlignFurniture(manager.transform.Find("Palace art"));
            Bind(manager);
            int moved = 0, total = 0;
            foreach (var item in Object.FindObjectsByType<Item>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // Only authored tabletop props. Leave tools, trays and functional supplies at their own anchors.
                if (item.name is not ("Flowers" or "Service" or "Teacup" or "Candelabrum" or "Journal" or "Cookware")
                    || item is IPalaceTaskObject) continue;
                total++;
                if (SnapToSupport(item)) moved++;
            }
            PalaceFittings.Seat(manager);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException("Palace save failed");
            Debug.Log($"PALACE_LAYOUT_CORRECTIONS total={total} moved={moved}");
        }

        internal static void AlignFurniture(Transform art)
        {
            // These imports have their working side on local +Z. The seat anchor
            // inherits the same rotation as the rendered frame.
            var salon = art.Find("Central salon");
            var piano = salon.Find("Pianoforte");
            var stool = salon.Find("Bench");
            piano.forward = (stool.position - piano.position).normalized;
            stool.forward = -piano.forward;
            foreach (var seat in art.GetComponentsInChildren<FurnitureSeat>(true))
            {
                var t = seat.transform;
                if (t.name == "Throne")
                {
                    t.forward = Vector3.left;
                    if (t.position.z < 0) t.position = new Vector3(t.position.x, t.position.y, -3.5f);
                }
                if (t.name != "Bench") continue;
                switch (t.parent.name)
                {
                    case "Entrance porch": t.forward = t.position.x < 0 ? Vector3.right : Vector3.left; break;
                    case "Entrance hall": t.forward = Vector3.forward; break;
                    case "Bathroom": t.forward = Vector3.left; break;
                    case "Winter garden":
                        t.forward = t.position.z > t.parent.Find("CoffeeTable").position.z ? Vector3.back : Vector3.forward;
                        break;
                }
            }

            var kitchen = art.Find("Kitchen");
            var stove = kitchen.Find("Fireplace");
            stove.GetComponent<FixtureSwitch>().IsCooktop = true;
            var rack = kitchen.Find("PlateRail");
            rack.position = stove.position + Vector3.up * 2.42f + Vector3.forward * .28f;
            // Give the plate rack a solid envelope. Measure every mesh in rack space,
            // excluding any child triggers or editor-only controls.
            var vertices = rack.GetComponentsInChildren<MeshFilter>()
                .SelectMany(f => f.sharedMesh.vertices.Select(p => rack.InverseTransformPoint(f.transform.TransformPoint(p))));
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var v in vertices) bounds.Encapsulate(v);
            if (!rack.TryGetComponent<BoxCollider>(out var box)) box = rack.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            Physics.SyncTransforms();
        }

        private static void RemoveModel(Transform root)
        {
            var model = root.Find("Model");
            if (model) Object.DestroyImmediate(model.gameObject);
        }

        internal static void Bind(PalaceTaskManager manager)
        {
            Physics.SyncTransforms();

            var anchors = System.Array.FindAll(manager.GetComponentsInChildren<Transform>(true),
                t => !t.GetComponentInParent<PalaceTaskStation>());
            foreach (var t in anchors)
            {
                if (t.name != "OrangeryPot" || !t.TryGetComponent<BoxCollider>(out var box)) continue;
                float limit = t.parent.name == "Entrance hall" ? 1.38f : 1.05f;
                var span = Mathf.Max(box.bounds.size.x, box.bounds.size.z);
                if (span > limit + .001f) t.localScale *= limit / span;
            }
            void Anchor(PalaceTaskObject fixture, string name, float x, float z, float height, float width = .34f)
            {
                var at = new Vector3(x, fixture.GetComponentInParent<PalaceTaskStation>().FloorY + height, z);
                Transform nearest = null;
                float best = name == "DiningTable" ? 1.85f : 1.55f;
                foreach (var candidate in anchors)
                {
                    if (candidate.name != name) continue;
                    float d = Vector2.Distance(new Vector2(x,z), new Vector2(candidate.position.x, candidate.position.z));
                    if (d >= best) continue;
                    nearest = candidate;
                    best = d;
                }
                if (!nearest) throw new System.InvalidOperationException(fixture.ObjectId + " missing " + name);
                fixture.Source = nearest;
                fixture.transform.position = at;
                var box = fixture.GetComponent<BoxCollider>();
                box.center = Vector3.zero;
                box.size = new Vector3(width, .32f, .28f);
                RemoveModel(fixture.transform);
            }
            void Ground(PalaceTaskObject fixture, float x, float z, float top = 0)
            {
                var box = fixture.GetComponent<BoxCollider>();
                float floor = fixture.GetComponentInParent<PalaceTaskStation>().FloorY;
                fixture.transform.position = new Vector3(x, floor + top + box.size.y * .5f - box.center.y, z);
            }
            foreach (var station in manager.GetComponentsInChildren<PalaceTaskStation>(true))
            {
                // Keep the cart and its authored children clear of the north throne.
                if (station.TaskId == "DI-05")
                    station.transform.position = PalaceTaskSpecs.Build().Single(s => s.TaskId == station.TaskId).Position;
                foreach (var movable in station.GetComponentsInChildren<PalaceTaskMovable>(true))
                {
                    var (name, x, z) = movable.ObjectId switch
                    {
                        "di03_chair_a" => ("Chair", 13.2f, 13.21f),
                        "di03_chair_b" => ("Chair", 13.2f, 15.19f),
                        "ha02_carpet" => ("HeraldicRug", -6.7f, 4.53f),
                        "be06_carpet" => ("BedRug", -15.5f, 12f),
                        "ha06_vase" => ("Flowers", 0f, 14.7f),
                        "ha06_candle" => ("Candelabrum", 14.6f, 15.27f),
                        _ => (null, 0f, 0f)
                    };
                    if (name == null) continue;
                    var source = System.Array.Find(anchors, t => t.name == name &&
                        Mathf.Abs(t.position.x - x) < .05f && Mathf.Abs(t.position.z - z) < .05f);
                    if (!source) throw new System.InvalidOperationException(movable.ObjectId);
                    movable.Source = source;
                    RemoveModel(movable.transform);
                }
                foreach (var fixture in station.GetComponentsInChildren<PalaceTaskObject>(true))
                {
                    switch (fixture.ObjectId)
                    {
                        case "ba01_toilet": Anchor(fixture,"Toilet",7.04f,24.94f,.64f,.26f); break;
                        case "ba04_bucket": Anchor(fixture,"Bucket",7.35f,20,.54f); break;
                        case "ba05_faucet": Anchor(fixture,"Sink",.45f,20.50f,1.08f); break;
                        case "ba07_mirror": Anchor(fixture,"Mirror",-.64f,20.50f,1.63f); break;
                        case "ba09_tub": Anchor(fixture,"Bath",.75f,25.90f,.8f); break;
                        case "ki01_sink": Anchor(fixture,"Sink",17.04f,26.78f,1.03f); break;
                        case "be01_bed": Anchor(fixture,"Bed",-13.76f,23,.96f,.5f); break;
                        case "be02_wardrobe": Anchor(fixture,"Wardrobe",-5.97f,25.85f,1.3f); break;
                        case "be03_mirror": Anchor(fixture,"Mirror",-1.4f,19.5f,1.32f); break;
                        case "ba05_valve": fixture.transform.position = new Vector3(.6f,2.45f,20.5f); break;
                        case "ki01_dishes": Anchor(fixture,"Service",15.2f,15.19f,1.1f); break;
                        case "ki07_tea": Anchor(fixture,"Service",15.2f,13.21f,1.1f); break;
                        case "ki02_stove": Anchor(fixture,"Fireplace",12.13f,26.97f,1.35f); break;
                        case "ki05_stove": Anchor(fixture,"Fireplace",12.97f,26.97f,.8f); break;
                        case "ki03_cabinet":
                        case "di04_cabinet":
                        case "di07_cabinet": Anchor(fixture,"Cabinet",16.6f,17.02f,.9f); break;
                        case "di01_table": Anchor(fixture,"DiningTable",14.6f,15.86f,.96f); break;
                        case "di02_table": Anchor(fixture,"DiningTable",14.6f,12.78f,.96f); break;
                        case "di04_table": Anchor(fixture,"DiningTable",15.22f,3.18f,.97f); break;
                        case "di06_table": Anchor(fixture,"DiningTable",13.78f,-.26f,.97f); break;
                        case "di07_table": Anchor(fixture,"DiningTable",15.22f,.98f,.97f); break;
                        case "be04_curtain": Anchor(fixture,"Window",-19.44f,10.55f,1.54f); break;
                        case "be05_fireplace": Anchor(fixture,"Fireplace",-9.25f,26.98f,.85f); break;
                        case "ha01_painting": Anchor(fixture,"ClayLandscape",9.24f,5.49f,2.67f,.65f); break;
                        case "wg01_west": case "wg01_middle": case "wg01_east":
                            Anchor(fixture,"OrangeryPot",fixture.transform.position.x,33.2f,.83f,.56f);
                            var planter=fixture.Source.GetComponent<BoxCollider>().bounds;
                            fixture.transform.position=new Vector3(planter.center.x,planter.center.y,planter.min.z-.06f);
                            break;
                        case "ha03_chandelier": Anchor(fixture,"BulbPoint",0,12,2.7f); break;
                        case "ha03_switch":
                            var power = manager.transform.Find("Palace art/Central salon/Chandelier/Light switch").position;
                            Anchor(fixture,"Light switch",power.x,power.z,1.2f,.15f); break;
                        case "ha05_window": Anchor(fixture,"Window",10.53f,4.39f,1.37f); break;
                        case "ha07_vase": Anchor(fixture,"Flowers",-6.54f,14.9f,1.49f); break;
                        case "ba08_disposal": Ground(fixture,4.31f,27.31f); break;
                        case "ha07_waste": Ground(fixture,-5.28f,16.50f); break;
                        case "ba06_bottle": Ground(fixture,3.78f,20.56f,1.234f); break;
                    }
                }
            }
            ConfigureVisuals(manager);
        }

        private static void ConfigureVisuals(PalaceTaskManager manager)
        {
            var anchorsForGarden=System.Array.FindAll(manager.GetComponentsInChildren<Transform>(true),t=>t.name=="Watering stand");
            var library = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Palace/Models/Floristry.fbx");
            var taskModels = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PalaceTaskModels.fbx");
            GameObject Make(Transform parent, string meshName, string label, Vector3 size, float bottom)
            {
                var models = meshName is "WateringCan" or "Bouquet" or "Wilted" ? library : taskModels;
                var source = System.Array.Find(models.GetComponentsInChildren<MeshFilter>(true),
                    f => f.name == meshName);
                if (!source) throw new System.InvalidOperationException("Missing floristry mesh " + meshName);
                var go = new GameObject(label);
                go.transform.SetParent(parent, false);
                var mesh = go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                var bounds = mesh.bounds;
                go.transform.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
                go.transform.localPosition = Vector3.up * (bottom + size.y * .5f) -
                    Vector3.Scale(bounds.center, go.transform.localScale);
                go.AddComponent<MeshRenderer>().sharedMaterials = System.Array.ConvertAll(
                    source.GetComponent<MeshRenderer>().sharedMaterials, mat =>
                    {
                        var key = mat.name.Replace("Duty_", "");
                        if (key == "Steel") key = "Gilt";
                        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/" + key + ".mat");
                        return material ? material : throw new System.InvalidOperationException("Missing material " + key);
                    });
                return go;
            }

            foreach (var tool in manager.GetComponentsInChildren<PalaceTaskTool>(true))
            {
                if (tool.ToolId is not ("water_can" or "fresh_bouquet")) continue;
                bool can = tool.ToolId == "water_can";
                RemoveModel(tool.transform);
                var size = can ? new Vector3(.36f,.26f,.2f) : new Vector3(.27f,.37f,.27f);
                Make(tool.transform, can ? "WateringCan" : "Bouquet", "Model", size, 0);
                var box = tool.GetComponent<BoxCollider>();
                box.center = Vector3.up * size.y * .5f;
                box.size = size;
            }
            foreach (var item in manager.GetComponentsInChildren<PalaceTaskObject>(true))
            {
                // Keep authored dirt/leak layers. Supplement missing state meshes with the existing task library.
                void State(string field, string model, Vector3 size, float bottom, float x = 0, float z = 0, float threshold = 0)
                {
                    if (System.Array.Exists(item.Visuals, v => v.Field == field && v.Threshold == threshold)) return;
                    if (!System.Array.Exists(item.Fields, f => f.Name == field)) throw new System.InvalidOperationException(item.ObjectId + "." + field);
                    var go = Make(item.transform, model, "State " + field, size, bottom);
                    go.transform.localPosition += new Vector3(x, 0, z);
                    int n = item.Visuals.Length;
                    System.Array.Resize(ref item.Visuals, n + 1);
                    item.Visuals[n] = new TaskVisual { Target = go, Field = field, Threshold = threshold };
                }
                var shape = item.GetComponent<BoxCollider>();
                float top = shape.center.y + shape.size.y * .5f;
                switch (item.ObjectId)
                {
                    case "wg01_west": case "wg01_middle": case "wg01_east":
                        var stand=System.Array.Find(anchorsForGarden, t=>Mathf.Abs(t.position.x-item.transform.position.x-.61f)<.01f);
                        if(!stand)throw new System.InvalidOperationException("Missing watering stand "+item.ObjectId);
                        var offset=stand.position-item.transform.position;
                        State("Watered","WateringCan",new(.36f,.26f,.2f),offset.y+.35f,offset.x,offset.z);
                        item.Visuals[0].VisibleWhenAbove=false;
                        break;
                    case "ba03_holder": State("Installed","paper_roll",new(.14f,.14f,.14f),-.07f,0,.07f); break;
                    case "ba04_bucket": State("MopWet","ba04_floor_state",new(.31f,.015f,.31f),-.16f); break;
                    case "ba08_bin": State("TrashCount","bag_full",new(.25f,.17f,.25f),top-.09f); break;
                    case "ba08_disposal": State("BagsDeposited","bag_full",new(.26f,.2f,.26f),top-.1f); break;
                    case "ki03_cabinet": State("IngredientCount","ingredient_flour",new(.22f,.28f,.2f),-.71f,-.42f,.43f); break;
                    case "ki05_stove": State("Flames","ki05_stove_state",new(.35f,.25f,.21f),-.24f); break;
                    case "ki07_tea": State("KettleOnHeater","kettle",new(.26f,.24f,.22f),-.18f,-.2f,.35f); break;
                    case "di01_table": State("Plates","plate",new(.25f,.045f,.25f),-.055f,-.43f,-.07f); break;
                    case "di04_table": State("Cups","cup",new(.12f,.14f,.12f),-.065f,-.19f,.41f); break;
                    case "di05_cart": State("PlatesInCart","dirty_plate",new(.28f,.1f,.28f),top); break;
                    case "di06_table": State("NewClothInstalled","new_tablecloth",new(1.51f,.012f,3.49f),-.068f,.72f,-1.19f); break;
                    case "di07_table": State("GlassesFilled","glass",new(.12f,.18f,.12f),-.065f,-.19f,-.13f); break;
                    case "be01_bed": State("PillowCount","be01_bed_state",new(.72f,.14f,.92f),.06f,-1.77f); break;
                    case "be02_wardrobe": State("FoldedClothes","folded_clothes",new(.38f,.27f,.43f),-1.1f,-.45f); break;
                    case "be04_curtain": State("TiebackInstalled","tieback",new(.19f,.12f,.35f),0,-.18f); break;
                    case "be05_fireplace": State("FireIntensity","be05_fireplace_state",new(.59f,.42f,.22f),-.59f,0,.15f,80); break;
                    case "ha03_chandelier": State("LightsNormal","ha03_chandelier_state",new(.56f,.22f,.51f),.34f); break;
                    case "ha05_window": State("WindowLocked","seal_ring",new(.085f,.13f,.054f),-.06f,.14f); break;
                }
                if (item.ObjectId is not ("ha07_vase" or "ha07_waste")) continue;
                foreach (var old in item.Visuals)
                    if (old.Target) Object.DestroyImmediate(old.Target);
                if (item.ObjectId == "ha07_vase")
                {
                    item.Visuals = new[]
                    {
                        new TaskVisual { Target = Make(item.transform, "Wilted", "Old flowers", new Vector3(.53f,.28f,.53f), 0),
                            Field = "OldFlowerRemoved", VisibleWhenAbove = false },
                        new TaskVisual { Target = Make(item.transform, "Bouquet", "Fresh flowers", new Vector3(.65f,.5f,.65f), 0),
                            Field = "NewFlowerInstalled" }
                    };
                }
                else
                {
                    var box = item.GetComponent<BoxCollider>();
                    item.Visuals = new[] { new TaskVisual { Field = "OldFlowersDeposited",
                        Target = Make(item.transform, "Wilted", "Discarded flowers", new Vector3(.32f,.22f,.32f),
                            box.center.y + box.size.y * .5f - .09f) } };
                }
            }
        }

        internal static bool SnapToSupport(Item item)
        {
            var renderers = item.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return false;
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            var origin = new Vector3(bounds.center.x, bounds.min.y + .25f, bounds.center.z);
            float top = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(new Ray(origin, Vector3.down), .55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || hit.transform.IsChildOf(item.transform) || hit.normal.y < .9f) continue;
                if (hit.point.y < bounds.min.y - .15f || hit.point.y > bounds.min.y + .15f) continue;
                top = Mathf.Max(top, hit.point.y);
            }
            if (float.IsNegativeInfinity(top)) return false;
            float shift = top + .002f - bounds.min.y;
            if (Mathf.Abs(shift) <= .0015f) return false;
            item.transform.position += Vector3.up * shift;
            Physics.SyncTransforms();
            return true;
        }
    }
}
