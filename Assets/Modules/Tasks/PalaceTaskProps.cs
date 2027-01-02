using System;
using System.Collections.Generic;
using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Tasks
{
    /// <summary>
    /// What a task fixture looks like in each state. Everything here is derived from the fixture's fields, so a step
    /// that changes a field also changes the picture. It never changes a field. Positions are Palace coordinates of the
    /// authored furniture; the parts then follow the fixture when a round picks another piece.
    /// </summary>
    internal sealed class PalaceTaskProps
    {
        private sealed class Part
        {
            internal Transform Body;
            internal Func<bool> When;
            internal Func<float> Travel;
            internal Vector3 From, To, Size, FinalSize;
            internal Quaternion Rest, Turned;
            internal float T = -1;

            internal Part Show(Func<bool> when) { When = when; return this; }
            /// <summary>Moves and turns by this much while the condition holds.</summary>
            internal Part Move(Func<bool> when, Vector3 by, Vector3 euler = default) => Move(() => when() ? 1 : 0, by, euler);
            internal Part Move(Func<float> travel, Vector3 by, Vector3 euler = default)
            {
                Travel = travel;
                To = From + by;
                Turned = Quaternion.Euler(euler) * Rest;
                return this;
            }
            internal Part Grow(Func<float> travel, Vector3 size) { Travel = travel; FinalSize = Vector3.Scale(Size, size); return this; }
        }

        private readonly PalaceTaskObject owner;
        private readonly List<Part> parts = new();
        private readonly List<(Renderer part, Func<bool> hide)> hidden = new();
        private readonly List<(Light light, bool on, Func<bool> hide)> lights = new();
        private bool shown;
        private MeshRenderer roll;

        private static Dictionary<string, Material> materials;
        private static PalaceTaskManager stage;
        private static GameObject library;
        private static Mesh ball, rod, slab;

        internal IEnumerable<Transform> Bodies { get { foreach (var part in parts) yield return part.Body; } }

        internal PalaceTaskProps(PalaceTaskObject owner, PalaceTaskManager manager)
        {
            this.owner = owner;
            if (stage != manager || materials == null)
            {
                stage = manager;
                materials = new Dictionary<string, Material>();
                foreach (var part in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    foreach (var material in part.sharedMaterials)
                        if (material) materials.TryAdd(material.name, material);
                library = Resources.Load<GameObject>("PalaceTaskModels");
                foreach (var part in library.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var material in part.sharedMaterials)
                        if (material) materials.TryAdd(material.name.Replace("Duty_", ""), material);
            }
            // Lay the parts out around the authored spot, then let them follow the fixture to where the map has it now.
            var now = new Pose(owner.transform.position, owner.transform.rotation);
            if (Authored(owner.ObjectId) is { } drawn) owner.transform.SetPositionAndRotation(drawn, Quaternion.identity);
            Build();
            owner.transform.SetPositionAndRotation(now.position, now.rotation);
            BindFurniture();
            Refresh(true);
        }

        private static Vector3? Authored(string id) => id switch
        {
            "ba03_holder" => P(5.45f, 2.75f, 26.7f),
            "di04_table" => P(-16.78f, 2.77f, 40.18f),
            "di05_cart" => P(-9.4f, 1.8f, 40.55f),
            "di06_table" => P(-18.22f, 2.77f, 36.74f),
            "di07_table" => P(-16.78f, 2.77f, 37.98f),
            "be04_curtain" => P(-28.44f, 3.34f, 26.43f),
            "ha03_switch" => P(-7.67f, 3f, 7.56f),
            _ => null
        };

        private float V(string field) => owner.Value(field);
        private Func<bool> Has(string field, float more = 0) => () => V(field) > more;
        private Func<bool> Not(string field) => () => V(field) <= 0;

        private static Vector3 P(float x, float y, float z) => new(x, y, z);

        private static Mesh Primitive(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(go);
            return mesh;
        }

        private static Mesh Slab()
        {
            var mesh = UnityEngine.Object.Instantiate(Primitive(PrimitiveType.Cube));
            mesh.name = "Task slab";
            return mesh;
        }

        private Transform Shape(Mesh mesh, string material, Vector3 at, Vector3 size, Vector3 euler, Transform parent = null)
        {
            var go = new GameObject("Task part " + material);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(euler));
            go.transform.localScale = size;
            go.transform.SetParent(parent ? parent : owner.transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = materials[material];
            return go.transform;
        }

        private Transform BallAt(string material, Vector3 at, Vector3 size, Transform parent = null) =>
            Shape(ball ? ball : ball = Primitive(PrimitiveType.Sphere), material, at, size, default, parent);
        /// <summary>A cylinder of this diameter and length. Stands upright unless turned.</summary>
        private Transform RodAt(string material, Vector3 at, float diameter, float length, Vector3 euler = default, Transform parent = null) =>
            Shape(rod ? rod : rod = Primitive(PrimitiveType.Cylinder), material, at, new Vector3(diameter, length * .5f, diameter), euler, parent);
        private Transform SlabAt(string material, Vector3 at, Vector3 size, Vector3 euler = default, Transform parent = null) =>
            Shape(slab ? slab : slab = Slab(), material, at, size, euler, parent);

        private Transform Group(string name, Vector3 at)
        {
            var go = new GameObject("Task " + name);
            go.transform.position = at;
            go.transform.SetParent(owner.transform, true);
            return go.transform;
        }

        /// <summary>A copy of the supply the player carries here, or a mesh of the task library, standing on a point.</summary>
        private Transform Model(string id, Vector3 at, Vector3 size, float yaw = 0, string material = null)
        {
            var root = Group(id, at);
            PalaceTaskTool tool = null;
            if (size == Vector3.zero)
                foreach (var candidate in stage.GetComponentsInChildren<PalaceTaskTool>(true))
                    if (candidate.ToolId == id && (!tool || Array.IndexOf(candidate.OwnerTaskIds, owner.OwnerTaskIds[0]) >= 0)) tool = candidate;
            if (tool)
            {
                foreach (var source in tool.GetComponentsInChildren<MeshFilter>(true))
                {
                    var copy = new GameObject(source.name);
                    copy.transform.SetParent(root, false);
                    var pose = tool.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
                    copy.transform.localPosition = pose.GetColumn(3);
                    copy.transform.localRotation = pose.rotation;
                    copy.transform.localScale = pose.lossyScale;
                    copy.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                    copy.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
                }
                root.localScale = tool.transform.lossyScale;
            }
            else
            {
                var source = Array.Find(library.GetComponentsInChildren<MeshFilter>(true), f => f.name == id);
                var bounds = source.sharedMesh.bounds;
                var copy = new GameObject(id);
                copy.transform.SetParent(root, false);
                var scale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
                copy.transform.localScale = scale;
                copy.transform.localPosition = Vector3.up * size.y * .5f - Vector3.Scale(bounds.center, scale);
                copy.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                copy.AddComponent<MeshRenderer>().sharedMaterials = Array.ConvertAll(source.GetComponent<MeshRenderer>().sharedMaterials,
                    m => materials[material ?? m.name.Replace("Duty_", "")]);
            }
            root.rotation = Quaternion.Euler(0, yaw, 0);
            return root;
        }

        private Part Add(Transform body)
        {
            var part = new Part
            {
                Body = body, From = body.localPosition, To = body.localPosition, Rest = body.localRotation, Turned = body.localRotation,
                Size = body.localScale, FinalSize = body.localScale
            };
            parts.Add(part);
            return part;
        }

        /// <summary>Flat blobs that lie on a surface. The normal decides whether that is a floor, a rim or a mirror.</summary>
        private Transform Blobs(string name, string material, Vector3 at, Vector3 normal, Vector2 size, float height, int count, int seed)
        {
            var root = Group(name, at);
            root.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.4f, r = count == 1 ? 0 : Mathf.Sqrt((i + .3f) / count) * .5f;
                float d = Mathf.Min(size.x, size.y) * (.34f + (float)random.NextDouble() * .22f) * Mathf.Pow(6f / Mathf.Max(6, count), .4f);
                var blob = BallAt(material, at, Vector3.one, root);
                blob.localPosition = new Vector3(Mathf.Cos(angle) * r * size.x, height * .2f, Mathf.Sin(angle) * r * size.y);
                blob.localRotation = Quaternion.identity;
                blob.localScale = new Vector3(d * 1.2f, height, d);
            }
            return root;
        }

        /// <summary>Replaces a misplaced authored stain, keeping its field, so it lies on the surface that is dirty.</summary>
        private void Dirt(string field, Vector3 at, Vector3 normal, Vector2 size)
        {
            var body = Blobs("stain " + field, "Walnut", at, normal, size, .022f, 6, 3);
            var visual = Array.Find(owner.Visuals, v => v.Field == field && v.VisibleWhenAbove);
            if (visual == null)
            {
                Array.Resize(ref owner.Visuals, owner.Visuals.Length + 1);
                owner.Visuals[^1] = visual = new TaskVisual { Field = field };
            }
            else if (visual.Target) visual.Target.SetActive(false);
            visual.Target = body.gameObject;
        }

        /// <summary>Suds that shrink with the dirt below them, so every wipe shows.</summary>
        private Part Foam(Vector3 at, Vector3 normal, Vector2 size, Func<bool> when, float height = .055f)
        {
            var foam = Add(Blobs("foam", "Porcelain", at, normal, size, height, 14, 11)).Show(when);
            if (Array.Exists(owner.Fields, f => f.Name is "DirtLevel" or "DirtyCount"))
            {
                string field = Array.Exists(owner.Fields, f => f.Name == "DirtLevel") ? "DirtLevel" : "DirtyCount";
                float whole = V(field);
                foam.Grow(() => whole > 0 ? 1 - V(field) / whole : 0, P(.4f, .7f, .4f));
            }
            return foam;
        }

        private Part Stream(Vector3 top, float length, Func<bool> when) => Add(RodAt("Water", top + Vector3.down * length * .5f, .028f, length)).Show(when);

        private Func<bool> Recent(string rule, float seconds = 3) => () => Time.time - owner.LastUse(rule) < seconds;

        private void Drop(string field)
        {
            foreach (var visual in owner.Visuals) if (visual.Field == field && visual.Target) visual.Target.SetActive(false);
            owner.Visuals = Array.FindAll(owner.Visuals, v => v.Field != field);
        }

        private void Hide(string material, Func<bool> when)
        {
            foreach (var part in owner.Source.GetComponentsInChildren<MeshRenderer>(true))
                if (part.sharedMaterial && part.sharedMaterial.name == material && !part.GetComponentInParent<PalaceTaskTool>()) hidden.Add((part, when));
        }

        private void Extinguish(Func<bool> when)
        {
            var hearth = owner.Source.GetComponent<FixtureSwitch>();
            foreach (var part in hearth.EmissiveParts) if (part) hidden.Add((part, when));
            Hide("Flame", when);
            if (!hearth.Effect) return;
            foreach (var part in hearth.Effect.GetComponentsInChildren<Renderer>(true)) hidden.Add((part, when));
            foreach (var light in hearth.Effect.GetComponentsInChildren<Light>(true)) lights.Add((light, light.enabled, when));
        }

        // Both stove tasks stand at one fireplace: it burns until the burners are turned off, and is cold for cleaning.
        private static bool StoveOut()
        {
            var burners = stage.GetObject("ki05_stove") as PalaceTaskObject;
            var cleaning = stage.GetObject("ki02_stove") as PalaceTaskObject;
            if (burners && burners.Presented) return burners.Value("Flames") < 2;
            return cleaning && cleaning.Presented;
        }

        private void Build()
        {
            var up = Vector3.up;
            switch (owner.ObjectId)
            {
                case "ba01_toilet":
                    owner.Cover(P(6.90f, 2.20f, 24.42f), P(7.70f, 2.48f, 25.08f), true);
                    owner.Cover(P(7.34f, 2.90f, 24.82f), P(7.56f, 3.14f, 25.08f));
                    Dirt("DirtLevel", P(7.02f, 2.44f, 24.76f), up, new Vector2(.16f, .34f));
                    Foam(P(7.02f, 2.45f, 24.76f), up, new Vector2(.16f, .42f), () => V("AgentApplied") > 0 && V("DirtLevel") > 0);
                    break;
                case "ba03_holder":
                    owner.Cover(P(5.22f, 2.60f, 26.52f), P(5.68f, 2.90f, 26.84f));
                    Drop("Installed");
                    Add(RodAt("Walnut", P(5.45f, 2.75f, 26.605f), .062f, .22f, P(0, 0, 90))).Show(Not("OldRemoved"));
                    Add(RodAt("Linen", P(5.45f, 2.74f, 26.605f), .15f, .19f, P(0, 0, 90))).Show(Has("Installed"))
                        .Move(Not("SlotAligned"), P(0, .015f, -.02f), P(0, 16, 9));
                    break;
                case "ba04_bucket": owner.Cover(P(7.12f, 1.80f, 19.78f), P(7.58f, 2.26f, 20.22f)); break;
                case "ba05_faucet":
                    owner.Cover(P(-.20f, 2.62f, 20.03f), P(.50f, 3.06f, 20.97f));
                    Add(Model("seal_ring", P(.28f, 2.79f, 20.5f), P(.12f, .03f, .12f), 0, "Walnut")).Show(Not("OldSealRemoved")).Move(() => 1f, P(0, .01f, 0), P(14, 0, 10));
                    Add(Model("seal_ring", P(.28f, 2.785f, 20.5f), P(.12f, .035f, .12f), 0, "Rose")).Show(Has("SealInstalled"))
                        .Move(Not("JointFixed"), P(0, .06f, 0), P(0, 0, 8));
                    Stream(P(.34f, 2.95f, 20.5f), .22f, Recent("test_flow", 4));
                    break;
                case "ba05_valve":
                    owner.Cover(P(.44f, 2.30f, 20.36f), P(.76f, 2.60f, 20.64f));
                    // The supply comes up from the floor, through the valve and into the pedestal.
                    Add(RodAt("Copper", P(.74f, 2.115f, 20.5f), .055f, .66f)).Show(() => true);
                    Add(RodAt("Copper", P(.72f, 2.42f, 20.5f), .055f, .08f, P(0, 0, 90))).Show(() => true);
                    Add(RodAt("Copper", P(.29f, 2.42f, 20.5f), .055f, .42f, P(0, 0, 90))).Show(() => true);
                    Add(RodAt("Gilt", P(.74f, 1.81f, 20.5f), .12f, .02f)).Show(() => true);
                    break;
                case "ba06_bottle":
                {
                    owner.Cover(P(3.62f, 3.02f, 20.40f), P(3.94f, 3.54f, 20.72f));
                    // The dispenser is a wall model. On the cabinet it needs a foot and a post.
                    Add(SlabAt("Gilt", P(3.78f, 3.04f, 20.55f), P(.24f, .025f, .22f))).Show(() => true);
                    Add(SlabAt("Gilt", P(3.78f, 3.22f, 20.655f), P(.10f, .36f, .03f))).Show(() => true);
                    var body = Group("reservoir", P(3.78f, 3.27f, 20.565f));
                    if (owner.transform.Find("Model") is { } model) body.SetParent(model, true);
                    foreach (var part in owner.GetComponentsInChildren<MeshRenderer>(true))
                        if (part.name is "Soap Reservoir" or "Level Window") part.transform.SetParent(body, true);
                    Add(RodAt("Gilt", P(3.78f, 3.465f, 20.565f), .10f, .035f, default, body)).Show(() => true)
                        .Move(Has("CapOpen"), P(.10f, .05f, 0), P(0, 0, -70));
                    Add(body).Show(() => true).Move(Not("BottleInstalled"), P(-.05f, .10f, 0), P(0, 0, 16));
                    Foam(P(3.78f, 3.05f, 20.42f), up, new Vector2(.12f, .1f), Has("PumpDispenseTestPassed"));
                    Foam(P(3.90f, 3.05f, 20.70f), up, new Vector2(.12f, .1f), Has("PumpDispenseTestPassed"));
                    break;
                }
                case "ba07_mirror":
                    owner.Cover(P(-.84f, 2.80f, 20.12f), P(-.68f, 4.31f, 20.88f));
                    Dirt("DirtLevel", P(-.775f, 3.48f, 20.5f), Vector3.right, new Vector2(.42f, .42f));
                    Foam(P(-.765f, 3.48f, 20.5f), Vector3.right, new Vector2(.6f, .5f), () => V("Sprayed") > 0 && V("DirtLevel") > 0, .03f);
                    break;
                case "be03_mirror":
                    owner.Cover(P(-1.33f, 2.71f, 19.12f), P(-1.17f, 4.22f, 19.88f));
                    Dirt("DirtLevel", P(-1.235f, 3.35f, 19.5f), Vector3.left, new Vector2(.42f, .42f));
                    Foam(P(-1.245f, 3.35f, 19.5f), Vector3.left, new Vector2(.6f, .5f), () => V("Sprayed") > 0 && V("DirtLevel") > 0, .03f);
                    break;
                case "ba08_bin":
                {
                    var lid = Group("lid", P(4.35f, 2.36f, 21.27f));
                    RodAt("Walnut", P(4.35f, 2.445f, 21.45f), .40f, .03f, default, lid);
                    BallAt("Gilt", P(4.35f, 2.475f, 21.45f), Vector3.one * .06f, lid);
                    Add(lid).Show(() => true).Move(Has("BinOpen"), P(0, -.02f, 0), P(-105, 0, 0));
                    Add(Model("seal_ring", P(4.35f, 2.325f, 21.45f), P(.42f, .05f, .42f), 0, "Linen")).Show(Has("NewBagInstalled"));
                    break;
                }
                case "ba09_tub":
                    owner.Cover(P(-.43f, 1.90f, 24.88f), P(.73f, 2.97f, 26.92f));
                    Dirt("DirtLevel", P(.655f, 2.55f, 25.9f), up, new Vector2(.12f, .55f));
                    Foam(P(.655f, 2.56f, 25.9f), up, new Vector2(.13f, .8f), () => V("AgentApplied") > 0 && V("Rinsed") <= 0, .07f);
                    Stream(P(.15f, 2.86f, 26.55f), .7f, () => V("TapOpen") > 0 || Recent("rinse")() && owner.LastUse("close_tap") < 0);
                    Add(RodAt("Water", P(.15f, 2.10f, 25.9f), .5f, .012f)).Show(Has("WaterLevel"))
                        .Move(() => V("WaterLevel") / 100, P(0, .34f, 0));
                    parts[^1].Size = Vector3.Scale(parts[^1].Size, P(1.1f, 1, 2.4f));
                    parts[^1].FinalSize = Vector3.Scale(parts[^1].Size, P(1.6f, 1, 1.45f));
                    break;
                case "ki01_dishes":
                    owner.Cover(P(14.87f, 2.70f, 14.87f), P(15.39f, 2.98f, 15.48f));
                    Dirt("DirtyCount", P(15.13f, 2.80f, 15.19f), up, new Vector2(.16f, .2f));
                    Foam(P(15.13f, 2.82f, 15.19f), up, new Vector2(.3f, .3f), () => V("SoapApplied") > 0 && V("Rinsed") <= 0, .07f);
                    break;
                case "ki01_sink":
                {
                    owner.Cover(P(16.98f, 2.55f, 26.55f), P(17.68f, 3.06f, 27.49f));
                    // The rack that receives the clean plates: a shelf over the basin, filled one plate per action.
                    var shelf = Group("plate rack", P(17.60f, 3.24f, 27.02f));
                    SlabAt("Walnut", P(17.60f, 3.24f, 27.02f), P(.16f, .025f, .66f), default, shelf);
                    SlabAt("Walnut", P(17.535f, 3.29f, 27.02f), P(.018f, .018f, .66f), default, shelf);
                    Add(shelf).Show(() => true);
                    for (int i = 0; i < 4; i++)
                    {
                        int n = i;
                        Add(RodAt("Porcelain", P(17.61f, 3.35f, 26.78f + i * .16f), .20f, .018f, P(0, 0, 80)))
                            .Show(() => stage.TryRead("ki01_dishes", "RackCount", out var racked) && racked > n);
                    }
                    break;
                }
                case "ki02_stove":
                    owner.Cover(P(11.56f, 1.90f, 26.96f), P(13.54f, 3.34f, 27.10f));
                    Dirt("DirtLevel", P(12.35f, 3.315f, 27.2f), up, new Vector2(.42f, .18f));
                    Foam(P(12.35f, 3.32f, 27.2f), up, new Vector2(.55f, .2f), () => V("AgentApplied") > 0 && V("DirtLevel") > 0);
                    Extinguish(StoveOut);
                    break;
                case "ki05_stove":
                    owner.Cover(P(11.56f, 1.90f, 26.96f), P(13.54f, 3.34f, 27.10f));
                    Drop("Flames");
                    for (int i = 0; i < 2; i++)
                    {
                        string burner = i == 0 ? "Burner1" : "Burner2";
                        float x = i == 0 ? 11.88f : 13.22f;
                        var knob = Group("burner knob", P(x, 2.62f, 27.08f));
                        RodAt("Gilt", P(x, 2.62f, 27.07f), .17f, .05f, P(90, 0, 0), knob);
                        SlabAt("Dark", P(x, 2.62f, 27.03f), P(.035f, .16f, .04f), default, knob);
                        Add(knob).Show(() => true).Move(Has(burner), default, P(0, 0, 90));
                        for (int j = 0; j < 2; j++)
                            Add(BallAt("Flame", P((i == 0 ? 12.32f : 12.66f) + j * .16f, 2.27f, 27.32f), P(.11f, .24f, .11f)))
                                .Show(() => V(burner) > 0 && V("Flames") < 2);
                    }
                    Extinguish(StoveOut);
                    break;
                case "ki03_cabinet":
                    owner.Cover(P(15.60f, 1.82f, 16.45f), P(17.60f, 3.03f, 17.80f)); // with the doors swung open
                    Drop("IngredientCount");
                    Add(Model("ingredient_flour", P(16.15f, 2.03f, 17.40f), Vector3.zero)).Show(Has("IngredientCount"))
                        .Move(Not("MatchedSlots"), P(.05f, 0, -.06f), P(0, 38, 0));
                    Add(Model("ingredient_sugar", P(17.02f, 2.03f, 17.40f), Vector3.zero)).Show(Has("IngredientCount", 1))
                        .Move(Not("MatchedSlots"), P(-.05f, 0, -.05f), P(0, -35, 0));
                    // Two empty trays mark what is missing once the shelves have been checked.
                    foreach (float x in new[] { 16.15f, 17.02f })
                        Add(Model("seal_ring", P(x, 2.0f, 17.40f), P(.28f, .025f, .28f), 0, "Gilt")).Show(Has("Checked"));
                    break;
                case "ki06_floor":
                case "ha04_floor":
                {
                    bool hall = owner.ObjectId == "ha04_floor";
                    if (!hall) Dirt("DirtLevel", P(11.62f, 1.804f, 23.72f), up, new Vector2(.8f, .42f));
                    var at = hall ? P(8.40f, .004f, 3.05f) : P(11.55f, 1.804f, 23.75f);
                    if (hall)
                    {
                        Dirt("DirtLevel", at, up, new Vector2(.8f, .45f));
                        Foam(at, up, new Vector2(.8f, .45f), () => V("DetergentUsed") > 0 && V("WetnessLevel") < 50 && owner.LastUse("mop") < 0);
                    }
                    // After sweeping a few marks stay behind. They show where the cleaner goes.
                    if (hall) Add(Blobs("marks", "Walnut", at, up, new Vector2(.26f, .13f), .008f, 5, 21)).Show(() => V("DirtLevel") <= 0 && V("DetergentUsed") <= 0);
                    Add(Blobs("wet floor", "Water", at, up, new Vector2(.85f, .48f), .012f, 7, 5))
                        .Show(() => V("DirtLevel") <= 0 && V("WetnessLevel") >= 50)
                        .Grow(() => V("WetnessLevel") < 80 ? 1 : 0, P(.6f, 1, .6f));
                    break;
                }
                case "ki07_tea":
                {
                    owner.Cover(P(14.85f, 2.70f, 12.88f), P(15.38f, 3.02f, 13.95f));
                    Drop("KettleOnHeater");
                    // Heater, kettle, teapot and tray stand along the free table edge beside the setting.
                    var heater = P(14.98f, 2.70f, 13.62f);
                    Add(RodAt("Dark", heater + up * .015f, .17f, .03f)).Show(() => true);
                    Add(Model("ki05_stove_state", heater + up * .025f, P(.19f, .10f, .16f), 0, "Flame")).Show(Has("HeaterOn"));
                    Add(Model("kettle", heater + up * .075f, P(.24f, .19f, .17f))).Show(Has("KettleOnHeater"));
                    Add(Blobs("steam", "Porcelain", heater + up * .32f, up, new Vector2(.1f, .1f), .06f, 5, 7))
                        .Show(() => V("WaterTemperature") >= 90 && V("HeaterOn") > 0);
                    var tray = Group("tray", P(15.24f, 2.705f, 13.66f));
                    RodAt("Gilt", P(15.24f, 2.71f, 13.66f), .27f, .012f, default, tray);
                    for (int i = 0; i < 2; i++)
                    {
                        int n = i;
                        var cup = Model("cup", P(15.17f + i * .14f, 2.716f, 13.76f), P(.085f, .065f, .085f));
                        cup.SetParent(tray, true);
                        Add(cup).Show(() => V("CupsPlaced") > n);
                    }
                    Add(tray).Show(() => true).Move(Has("TrayDelivered"), P(-.42f, 0, .02f));
                    var pot = Model("kettle", P(15.12f, 2.705f, 13.86f), P(.19f, .13f, .13f), 0, "Porcelain");
                    pot.SetParent(tray, true);
                    var leaves = BallAt("Leaf", P(15.13f, 2.835f, 13.86f), P(.085f, .035f, .085f), pot);
                    Add(leaves).Show(() => V("TeaLeavesInPot") > 0 && V("HotWaterInPot") <= 0);
                    Add(Blobs("tea steam", "Porcelain", P(15.13f, 2.89f, 13.86f), up, new Vector2(.08f, .08f), .045f, 4, 9)).Show(Has("HotWaterInPot"));
                    parts[^1].Body.SetParent(pot, true);
                    parts[^1].From = parts[^1].To = parts[^1].Body.localPosition;
                    Add(pot).Show(() => true).Move(Has("TeapotOnTray"), P(.12f, .012f, -.24f));
                    Stream(P(14.98f, 3.12f, 13.62f), .3f, Recent("fill_kettle", 2));
                    break;
                }
                case "di01_table":
                case "di04_table":
                    Setting(owner.ObjectId == "di01_table");
                    break;
                case "di02_table":
                    owner.Cover(P(13.82f, 2.44f, 12.41f), P(15.39f, 2.72f, 16.0f));
                    Dirt("DirtLevel", P(14.18f, 2.70f, 12.66f), up, new Vector2(.36f, .26f));
                    break;
                case "di05_cart":
                    owner.Cover(P(-9.80f, 1.80f, 40.34f), P(-9.0f, 2.45f, 40.76f));
                    Drop("PlatesInCart");
                    for (int i = 0; i < 4; i++)
                    {
                        int n = i;
                        Add(Model("dirty_plate", P(-9.60f + i % 2 * .2f, 2.215f + i / 2 * .08f, 40.55f), Vector3.zero, i * 25)).Show(() => V("PlatesInCart") > n);
                        Add(Model("dirty_cutlery", P(-9.17f, 2.215f + i * .025f, 40.55f), P(.1f, .02f, .26f), i * 14 - 20)).Show(() => V("CutleryInCart") > n);
                    }
                    break;
                case "di06_table":
                    owner.Cover(P(-18.29f, 2.44f, 33.76f), P(-16.72f, 2.72f, 37.35f));
                    Hide("Linen", () => V("OldClothRemoved") > 0 && V("NewClothInstalled") <= 0);
                    Hide("Rose", Has("OldClothRemoved"));
                    for (int i = 0; i < 7; i++)
                        Add(BallAt("Linen", P(-17.5f + (i % 2 == 0 ? -.32f : .34f), 2.705f, 34.05f + i * .5f), P(.62f, .05f, .07f)))
                            .Show(() => V("NewClothInstalled") > 0 && V("Flatness") < 100);
                    owner.Tilt("NewClothInstalled", () => V("Aligned") <= 0, 2.4f);
                    break;
                case "di07_table":
                    owner.Cover(P(-18.29f, 2.44f, 37.66f), P(-16.72f, 2.72f, 41.25f));
                    Drop("GlassesFilled");
                    // The end of the table is free of settings.
                    Add(Model("seal_ring", P(-17.5f, 2.70f, 37.86f), P(.3f, .02f, .3f), 0, "Gilt")).Show(() => true);
                    Add(Model("bottle", P(-17.5f, 2.70f, 37.86f), Vector3.zero)).Show(Has("ContainersReturned"));
                    for (int i = 0; i < 2; i++)
                    {
                        int n = i;
                        var at = P(i == 0 ? -17.82f : -17.18f, 2.70f, 37.82f);
                        Add(Model("glass", at, P(.12f, .2f, .12f))).Show(Has("BottlesPlaced"));
                        Add(BallAt("Rose", at + up * .145f, P(.12f, .10f, .12f))).Show(() => V("GlassesFilled") > n);
                    }
                    break;
                case "be01_bed":
                    owner.Cover(P(-16.60f, 2.10f, 21.70f), P(-13.76f, 5.06f, 24.30f));
                    Drop("PillowCount");
                    var rolled = RodAt("Blue", P(-14.05f, 2.72f, 23f), .34f, 2.2f, P(90, 0, 0));
                    roll = rolled.GetComponent<MeshRenderer>();
                    Add(rolled).Show(Not("QuiltSpread"));
                    for (int i = 0; i < 6; i++)
                        Add(BallAt("Linen", P(-15.35f + i % 3 * .42f, 2.62f, i < 3 ? 22.55f : 23.45f), P(.09f, .1f, .85f)))
                            .Show(Not("SheetFlat"));
                    for (int i = 0; i < 2; i++)
                    {
                        int n = i;
                        Add(BallAt("Linen", P(-15.80f, 2.82f, 22.5f + i), P(.58f, .2f, .84f)))
                            .Show(() => V("PillowCount") > n && V("PillowsAligned") <= 0).Move(() => 1f, P(.12f, 0, 0), P(0, n == 0 ? 24 : -20, 0));
                    }
                    break;
                case "be02_wardrobe":
                {
                    owner.Cover(P(-6.60f, 1.86f, 24.32f), P(-6.24f, 4.10f, 26.08f));
                    Drop("FoldedClothes");
                    var drawer = Group("drawer", P(-6.44f, 2.02f, 25.2f));
                    SlabAt("Walnut", P(-6.46f, 1.93f, 25.2f), P(.42f, .03f, 1.5f), default, drawer);
                    var front = SlabAt("Walnut", P(-6.25f, 2.04f, 25.2f), P(.03f, .24f, 1.5f), default, drawer);
                    SlabAt("Walnut", P(-6.46f, 2.0f, 24.46f), P(.42f, .16f, .03f), default, drawer);
                    SlabAt("Walnut", P(-6.46f, 2.0f, 25.94f), P(.42f, .16f, .03f), default, drawer);
                    var handle = BallAt("Gilt", P(-6.21f, 2.04f, 25.2f), Vector3.one * .07f, drawer);
                    // Follow the moving drawer, including the protruding handle.
                    var face = drawer.gameObject.AddComponent<BoxCollider>();
                    face.isTrigger = true;
                    var bounds = front.GetComponent<Renderer>().bounds;
                    bounds.Encapsulate(handle.GetComponent<Renderer>().bounds);
                    face.center = drawer.InverseTransformPoint(bounds.center);
                    face.size = bounds.size;
                    owner.DrawerFace = face;
                    for (int i = 0; i < 2; i++)
                    {
                        int n = i;
                        var folded = Model("folded_clothes", P(-6.45f, 1.95f, 24.95f + i * .5f), P(.3f, .14f, .4f));
                        folded.SetParent(drawer, true);
                        Add(folded).Show(() => V("FoldedClothes") > n);
                        Add(Model("hanging_clothes", P(-6.45f, 2.75f, 24.8f + i * .8f), P(.55f, .85f, .16f), 90)).Show(() => V("HangingClothes") > n);
                    }
                    Add(drawer).Show(Has("ClosetOpen")).Move(Has("DrawerOpen"), P(.34f, 0, 0));
                    Add(RodAt("Gilt", P(-6.45f, 3.62f, 25.2f), .035f, 1.7f, P(90, 0, 0))).Show(Has("ClosetOpen"));
                    break;
                }
                case "be04_curtain":
                    var size = owner.Source.lossyScale;
                    float w = size.x / .9953f, h = size.y / 1.3707f, middle = 2.46f + 2.04f * h;
                    owner.Cover(P(-28.90f, 2.60f, 26.43f - 1.13f * w), P(-28.50f, 4.70f, 26.43f + 1.13f * w));
                    // The real panels stay a separate control. While the task is open its own panels hang in front of the glass.
                    for (int i = 0; i < 2; i++)
                    {
                        string field = i == 0 ? "LeftPosition" : "RightPosition";
                        var panel = Group("curtain panel", P(-28.62f, middle, 26.43f + (i == 0 ? .89f : -.89f) * w));
                        for (int j = 0; j < 7; j++)
                            RodAt(j % 2 == 0 ? "Blue" : "Sage", P(-28.62f + j % 2 * .03f, middle, 26.43f + (i == 0 ? 1 : -1) * (.81f - j * .125f) * w), .15f * w, 3.6f * h, default, panel);
                        Add(panel).Show(() => true).Grow(() => V(field), P(1, 1, .3f));
                    }
                    break;
                case "be05_fireplace":
                {
                    owner.Cover(P(-10.24f, 1.90f, 27.02f), P(-8.26f, 3.34f, 27.16f));
                    for (int i = 0; i < 2; i++)
                    {
                        float side = i == 0 ? -1 : 1;
                        var leaf = Group("fire screen", P(-9.25f + side * .56f, 2.45f, 27.10f));
                        for (int j = 0; j < 6; j++) RodAt("Gilt", P(-9.25f + side * (.04f + j * .1f), 2.44f, 27.10f), .022f, .84f, default, leaf);
                        foreach (float y in new[] { 2.03f, 2.86f }) SlabAt("Gilt", P(-9.25f + side * .29f, y, 27.10f), P(.54f, .035f, .035f), default, leaf);
                        Add(leaf).Show(() => true).Move(Has("DoorOpen"), default, P(0, side * 110, 0));
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        int n = i;
                        Add(RodAt("Walnut", P(-9.25f, 2.10f + i / 2 * .11f, 27.20f + i % 2 * .13f), .12f, .72f, P(0, 0, 90))).Show(() => V("WoodCount") > n)
                            .Move(Not("WoodAdjusted"), P(i * .05f, .02f + i * .03f, 0), P(0, i * 34 - 30, i * 12 - 10));
                    }
                    break;
                }
                case "ha01_painting":
                {
                    owner.Cover(P(8.07f, 2.90f, 5.30f), P(10.41f, 5.20f, 5.50f));
                    var front = Vector3.back;
                    Dirt("PaintingDirtLevel", P(9.24f, 3.38f, 5.42f), front, new Vector2(.6f, .34f));
                    Dirt("FrameDirtLevel", P(8.62f, 3.02f, 5.42f), front, new Vector2(.5f, .12f));
                    Dirt("EdgeDirtLevel", P(10.28f, 3.35f, 5.42f), front, new Vector2(.12f, .5f));
                    break;
                }
                case "ha03_chandelier":
                    owner.Cover(P(-.40f, 4.45f, 11.6f), P(.40f, 5.10f, 12.4f));
                    var ladder = Group("ladder", P(.75f, 1.8f, 12f));
                    foreach (float z in new[] { 11.75f, 12.25f })
                    {
                        RodAt("Walnut", P(.55f, 2.75f, z), .05f, 1.95f, P(0, 0, 13), ladder);
                        RodAt("Walnut", P(.95f, 2.75f, z), .05f, 1.95f, P(0, 0, -13), ladder);
                    }
                    for (int i = 0; i < 6; i++) RodAt("Gilt", P(.38f + i * .068f, 2.05f + i * .29f, 12f), .035f, .5f, P(90, 0, 0), ladder);
                    Add(ladder).Show(Has("LadderUsed"));
                    for (int i = 0; i < 3; i++)
                    {
                        int n = i;
                        var at = P(Mathf.Cos(i * 2.1f) * .27f, 4.62f, 12 + Mathf.Sin(i * 2.1f) * .27f);
                        Add(Model("new_bulb", at, P(.12f, .2f, .12f), 0, "Dark")).Show(() => n > 0 && V("DamagedBulbs") >= n);
                        Add(Model("new_bulb", at, P(.12f, .2f, .12f), 0, "Ivory")).Show(() => V("WorkingBulbs") > n && !Powered());
                        Add(Model("new_bulb", at, P(.12f, .2f, .12f), 0, "Flame")).Show(() => V("WorkingBulbs") > n && Powered());
                        // The socket shows where a bulb is missing.
                        Add(RodAt("Gilt", at + up * .22f, .07f, .07f)).Show(() => true);
                        Add(RodAt("Gilt", at + up * .33f, .028f, .24f)).Show(() => true);
                    }
                    break;
                case "ha03_switch": owner.Cover(P(-7.95f, 2.84f, 7.42f), P(-7.70f, 3.16f, 7.70f)); break;
                case "ha05_window":
                    owner.Cover(P(10.10f, .95f, 3.18f), P(10.92f, 4.2f, 5.60f)); // with the casements standing in the room
                    // Casements stand into the room until they are pushed shut.
                    for (int i = 0; i < 2; i++)
                    {
                        float side = i == 0 ? -1 : 1, hinge = 4.39f + side * .90f;
                        var leaf = Group("casement", P(10.80f, 1.9f, hinge));
                        foreach (float z in new[] { .04f, .84f }) SlabAt("Ivory", P(10.78f, 1.9f, hinge - side * z), P(.05f, 1.45f, .06f), default, leaf);
                        foreach (float y in new[] { 1.2f, 1.9f, 2.6f }) SlabAt("Ivory", P(10.78f, y, hinge - side * .44f), P(.05f, .06f, .84f), default, leaf);
                        Add(leaf).Show(() => true).Move(Has("WindowOpen"), default, P(0, side * -62, 0));
                    }
                    break;
                case "ha07_vase":
                    // A round moves this fixture onto the axis of the chosen vase, just below its rim.
                    Add(RodAt("Water", owner.transform.position + up * .035f, .19f, .012f)).Show(() => V("WaterLevel") >= 60 && V("NewFlowerInstalled") <= 0);
                    // The rim can be above eye level, so the pouring itself has to show.
                    Stream(owner.transform.position + up * .42f, .38f, Recent("add_water", 2.5f));
                    break;
                case "wg01_west":
                case "wg01_middle":
                case "wg01_east":
                {
                    // The whole plant is the target, not one spot on the pot.
                    var plant = owner.Source.GetComponentInChildren<Renderer>().bounds;
                    foreach (var part in owner.Source.GetComponentsInChildren<Renderer>()) plant.Encapsulate(part.bounds);
                    plant.Expand(P(-.2f, -.1f, -.2f));
                    owner.Cover(plant.min, plant.max);
                    break;
                }
                case "ha07_waste": break;
            }
        }

        /// <summary>A round may choose another bed of the same make: find its own pillows and quilt, and show the old ones again.</summary>
        internal void BindFurniture()
        {
            if (owner.ObjectId != "be01_bed") return;
            foreach (var (part, _) in hidden) if (part) part.forceRenderingOff = false;
            hidden.Clear();
            foreach (var part in owner.Source.GetComponentsInChildren<MeshRenderer>(true))
            {
                var at = owner.transform.InverseTransformPoint(part.bounds.center); // relative to the foot end of the mattress
                if (at.y < -.5f || at.y > .3f) continue;
                if (at.x > -1.4f)
                {
                    hidden.Add((part, Not("QuiltSpread")));
                    if (roll && part.sharedMaterial.name != "Gilt") roll.sharedMaterial = part.sharedMaterial;
                }
                else if (at.x < -1.9f && at.y > -.05f && part.sharedMaterial.name == "Linen") hidden.Add((part, () => V("PillowsAligned") <= 0));
            }
        }

        private static bool Powered() => stage.TryRead("ha03_switch", "PowerOn", out var on) && on > 0;

        private void Setting(bool banquet)
        {
            if (banquet) owner.Cover(P(13.82f, 2.44f, 12.41f), P(15.39f, 2.72f, 16.0f));
            else owner.Cover(P(-18.29f, 2.44f, 37.66f), P(-16.72f, 2.72f, 41.25f));
            Drop(banquet ? "Plates" : "Cups");
            string aligned = banquet ? "Aligned" : "Matched";
            // Both seats are at the free end of the table, clear of the settings already laid.
            for (int i = 0; i < 2; i++)
            {
                int n = i;
                float side = i == 0 ? -1 : 1;
                var at = banquet ? P(14.6f + side * .42f, 2.70f, 15.78f) : P(-17.5f + side * .42f, 2.70f, 41.02f);
                Part Lay(Transform body, string field, float turn) => Add(body).Show(() => V(field) > n).Move(Not(aligned), P(side * -.02f, 0, -.02f), P(0, turn, 0));
                Lay(Model("plate", at, P(.25f, .035f, .25f)), "Plates", 0);
                Lay(Model("cutlery", at + P(.19f, 0, 0), P(.09f, .015f, .24f)), "Cutlery", 26);
                if (banquet)
                {
                    Lay(Model("glass", at + P(-.19f, 0, -.05f), P(.09f, .17f, .09f)), "Glasses", 0);
                    Lay(Model("napkin", at + P(0, .035f, 0), P(.13f, .05f, .1f), 0, "Rose"), "Napkins", -32);
                }
                else Lay(Model("cup", at + P(-.19f, 0, 0), P(.12f, .1f, .12f)), "Cups", 40);
            }
        }

        internal void Present(bool visible)
        {
            shown = visible;
            foreach (var part in parts)
                foreach (var mesh in part.Body.GetComponentsInChildren<Renderer>(true)) mesh.forceRenderingOff = !visible;
            Refresh(true);
        }

        internal void Refresh(bool snap = false)
        {
            foreach (var part in parts)
            {
                bool visible = part.When();
                if (part.Body.gameObject.activeSelf != visible) part.Body.gameObject.SetActive(visible);
                if (part.Travel == null) continue;
                float target = Mathf.Clamp01(part.Travel());
                float next = snap || part.T < 0 || !visible ? target : Mathf.MoveTowards(part.T, target, Time.deltaTime * 4);
                if (next == part.T) continue;
                part.T = next;
                float k = Mathf.SmoothStep(0, 1, next);
                part.Body.SetLocalPositionAndRotation(Vector3.Lerp(part.From, part.To, k), Quaternion.Slerp(part.Rest, part.Turned, k));
                part.Body.localScale = Vector3.Lerp(part.Size, part.FinalSize, k);
            }
            foreach (var (part, hide) in hidden) if (part) part.forceRenderingOff = Active && hide();
            foreach (var (light, on, hide) in lights) if (light) light.enabled = on && !(Active && hide());
        }

        // The other stove task may still need the shared fire hidden after this one is put away.
        private bool Active => shown || owner.ObjectId is "ki02_stove" or "ki05_stove";
    }
}
