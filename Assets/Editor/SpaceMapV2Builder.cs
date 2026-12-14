using System;
using System.IO;
using System.Linq;
using NatureCalls.Map;
using NatureCalls.Facility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.Editor
{
    public static class SpaceMapV2Builder
    {
        private const string ScenePath = "Assets/Scenes/SpaceMapV2Prototype.unity";
        private const string ModelPath = "Assets/Art/SpaceMapV2/Models/Cabin_Normal.fbx";

        public static void RestyleEmergencyShelter()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/IndustrialEmergencyShelter.png");
            var labelTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/EquipmentSigns/EmergencyShelterLabel.png");
            var oldExterior = AssetDatabase.LoadAssetAtPath<Material>(folder + "/ShelterExterior/ShelterExterior.mat");
            var oldInterior = AssetDatabase.LoadAssetAtPath<Material>(folder + "/ShelterInterior/Shelter interior wall.mat");
            var oldTrim = AssetDatabase.LoadAssetAtPath<Material>(folder + "/ShelterInterior/Shelter interior trim.mat");
            var trim = AssetDatabase.LoadAssetAtPath<Material>(folder + "/IndustrialPropSteel.mat");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (texture == null || labelTexture == null || oldExterior == null || oldInterior == null || oldTrim == null || trim == null || shader == null || unlit == null)
                throw new InvalidOperationException("Shelter assets are missing.");
            var path = folder + "/IndustrialEmergencyShelter.mat";
            var signPath = folder + "/EquipmentSigns/EmergencyShelterLabel.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null || AssetDatabase.LoadAssetAtPath<Material>(signPath) != null)
                throw new InvalidOperationException("Shelter materials already exist; refusing to overwrite.");
            var exterior = new Material(shader) { name = "Industrial emergency shelter" };
            exterior.SetTexture("_BaseMap", texture); exterior.SetFloat("_Metallic", .18f); exterior.SetFloat("_Smoothness", .3f);
            AssetDatabase.CreateAsset(exterior, path);
            var sign = new Material(unlit) { name = "Emergency shelter label" };
            sign.SetTexture("_BaseMap", labelTexture);
            AssetDatabase.CreateAsset(sign, signPath);
            foreach (var name in new[] { "Circle", "Cross", "Triangle" })
            {
                var symbol = AssetDatabase.LoadAssetAtPath<Material>(folder + "/EquipmentSigns/" + name + ".mat");
                if (symbol == null) throw new InvalidOperationException("Missing door symbol material: " + name);
                symbol.SetColor("_BaseColor", new Color(.55f, .5f, .6f, 1)); EditorUtility.SetDirty(symbol);
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(root => root.name == "Emergency shelter");
            var door = shelter.GetComponent<Door>();
            if (door == null || door.Leaf == null || door.Panel == null || door.Leaf.Find("Emergency shelter label") != null)
                throw new InvalidOperationException("Shelter door is missing or already labeled.");
            int changed = 0;
            foreach (var renderer in shelter.GetComponentsInChildren<Renderer>(true))
            {
                var mats = renderer.sharedMaterials; bool replaced = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == oldExterior || mats[i] == oldInterior) { mats[i] = exterior; replaced = true; }
                    else if (mats[i] == oldTrim) { mats[i] = trim; replaced = true; }
                }
                if (!replaced) continue;
                renderer.sharedMaterials = mats; PrefabUtility.RecordPrefabInstancePropertyModifications(renderer); changed++;
            }
            if (changed == 0) throw new InvalidOperationException("No original shelter materials found.");
            Physics.SyncTransforms();
            var bounds = door.Panel.bounds;
            var forward = shelter.transform.forward;
            float depth = Mathf.Abs(forward.x) * bounds.extents.x + Mathf.Abs(forward.z) * bounds.extents.z;
            var label = GameObject.CreatePrimitive(PrimitiveType.Quad); label.name = "Emergency shelter label";
            label.transform.SetParent(door.Leaf, true);
            label.transform.SetPositionAndRotation(bounds.center - forward * (depth + .025f) + Vector3.up * (bounds.extents.y * .48f), shelter.transform.rotation);
            var parentScale = door.Leaf.lossyScale;
            label.transform.localScale = new Vector3(Mathf.Min(bounds.size.x * .85f, 1.1f) / Mathf.Max(.001f, parentScale.x), .22f / Mathf.Max(.001f, parentScale.y), 1f);
            label.GetComponent<Renderer>().sharedMaterial = sign; UnityEngine.Object.DestroyImmediate(label.GetComponent<Collider>());
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save emergency shelter restyle.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_SHELTER_RESTYLE_OK|parts=" + changed);
        }

        public static void CenterHatchSymbolsAndMatchWallColor()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures";
            const string materialPath = folder + "/IndustrialHatchMetal.mat";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/IndustrialPropMetal.png");
            var wall = AssetDatabase.LoadAssetAtPath<Material>(folder + "/IndustrialCabinWall.mat");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (texture == null || wall == null || shader == null || AssetDatabase.LoadAssetAtPath<Material>(materialPath) != null)
                throw new InvalidOperationException("Missing hatch assets or hatch material already exists.");
            var hatch = new Material(shader) { name = "Industrial hatch warm grey" };
            hatch.SetTexture("_BaseMap", texture);
            hatch.SetColor("_BaseColor", new Color(1.07f, 1.12f, 1.18f, 1f));
            hatch.SetFloat("_Metallic", .12f); hatch.SetFloat("_Smoothness", .28f);
            AssetDatabase.CreateAsset(hatch, materialPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(root => root.name == "Cabin entrances").transform;
            var visuals = holder.Cast<Transform>().Where(item => item.name == "CabinDoor visual").ToArray();
            int changed = 0;
            foreach (var name in new[] { "A", "C", "D" })
            {
                var door = holder.Find("B to " + name);
                var symbol = holder.Find("B to " + name + " symbol");
                if (door == null || symbol == null) throw new InvalidOperationException("Hatch or symbol missing: " + name);
                var visual = visuals.OrderBy(item => Vector3.Distance(Vector3.ProjectOnPlane(item.position - door.position, Vector3.up), Vector3.zero)).First();
                var barrier = visual.GetComponentsInChildren<Renderer>(true).Single(item => item.name == "Fixed_Circular_Barrier");
                var bounds = barrier.bounds;
                float depth = Mathf.Abs(door.forward.x) * bounds.extents.x + Mathf.Abs(door.forward.z) * bounds.extents.z;
                symbol.position = bounds.center - door.forward * (depth + .035f);
                symbol.rotation = door.rotation;
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
                {
                    var list = renderer.sharedMaterials; bool replaced = false;
                    for (int i = 0; i < list.Length; i++) if (list[i] == wall) { list[i] = hatch; replaced = true; }
                    if (!replaced) continue;
                    renderer.sharedMaterials = list; PrefabUtility.RecordPrefabInstancePropertyModifications(renderer); changed++;
                }
            }
            if (changed == 0) throw new InvalidOperationException("No hatch surfaces used the wall material.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save centered hatch signs.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_HATCH_CENTERED_OK|parts=" + changed);
        }

        public static void InspectHatchSurfaces()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(root => root.name == "Cabin entrances").transform;
            var visuals = holder.Cast<Transform>().Where(item => item.name == "CabinDoor visual").ToArray();
            foreach (var name in new[] { "A", "C", "D" })
            {
                var door = holder.Find("B to " + name);
                var visual = visuals.OrderBy(item => Vector3.Distance(Vector3.ProjectOnPlane(item.position - door.position, Vector3.up), Vector3.zero)).First();
                Debug.Log($"HATCH_POS|{name}|door={door.position}|forward={door.forward}|visual={visual.position}");
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true).Where(item => item.name.Contains("Barrier")))
                    Debug.Log($"HATCH_SURFACE|{name}|{renderer.name}|center={renderer.bounds.center}|extents={renderer.bounds.extents}");
            }
        }

        public static void ApplyLargeEquipmentSignsAndHatchSymbols()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures/EquipmentSigns";
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var aed = roots.Single(root => root.name == "AED wall cabinet").transform;
            var hinge = aed.Find("AED cabinet hinge");
            var station = roots.Single(root => root.name == "Space oxygen station").transform;
            var entrances = roots.Single(root => root.name == "Cabin entrances").transform;
            var wall = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/SpaceMapV2/Textures/IndustrialCabinWall.mat");
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (hinge == null || wall == null || shader == null) throw new InvalidOperationException("Missing AED, wall material or shader.");
            Material SignMaterial(string name)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{name}.png");
                if (texture == null) throw new InvalidOperationException("Missing sign texture: " + name);
                var path = $"{folder}/{name}.mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) throw new InvalidOperationException("Sign material already exists: " + path);
                var material = new Material(shader) { name = name + " sign" };
                material.SetTexture("_BaseMap", texture);
                material.SetFloat("_Surface", 1f); material.SetOverrideTag("RenderType", "Transparent");
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0); material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                AssetDatabase.CreateAsset(material, path); return material;
            }
            var names = new[] { "AED", "UrineTank", "WaterFilter", "Oxygen", "Circle", "Cross", "Triangle" };
            var materials = names.ToDictionary(name => name, SignMaterial);
            void Quad(Transform parent, string name, Vector3 position, Quaternion rotation, Vector2 size, Material material)
            {
                var obj = GameObject.CreatePrimitive(PrimitiveType.Quad); obj.name = name; obj.transform.SetParent(parent, false);
                obj.transform.localPosition = position; obj.transform.localRotation = rotation; obj.transform.localScale = new Vector3(size.x, size.y, 1);
                obj.GetComponent<Renderer>().sharedMaterial = material;
                UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            }
            foreach (var old in new[] { hinge.Find("AED label"), station.Find("Tank label"), station.Find("Filter label"), station.Find("Oxygen label") })
            {
                if (old == null) throw new InvalidOperationException("Expected old label not found.");
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            Quad(hinge, "AED label texture", new Vector3(.4f, 0, -.04f), Quaternion.identity, new Vector2(.55f, .20f), materials["AED"]);
            var front = Quaternion.Euler(0, 180, 0);
            Quad(station, "Urine tank label texture", new Vector3(-.5f, .18f, .395f), front, new Vector2(.65f, .16f), materials["UrineTank"]);
            Quad(station, "Water filter label texture", new Vector3(.35f, -.17f, .286f), front, new Vector2(.62f, .15f), materials["WaterFilter"]);
            Quad(station, "Oxygen label texture", new Vector3(.35f, -.39f, .286f), front, new Vector2(.55f, .15f), materials["Oxygen"]);
            var visuals = entrances.Cast<Transform>().Where(item => item.name == "CabinDoor visual").ToArray();
            var mapping = new[] { ("A", "Circle"), ("C", "Cross"), ("D", "Triangle") };
            foreach (var entry in mapping)
            {
                var door = entrances.Find("B to " + entry.Item1);
                if (door == null) throw new InvalidOperationException("Missing entrance B to " + entry.Item1);
                var visual = visuals.OrderBy(item => Vector3.Distance(Vector3.ProjectOnPlane(item.position - door.position, Vector3.up), Vector3.zero)).First();
                var renderers = visual.GetComponentsInChildren<Renderer>(true);
                float top = renderers.Max(item => item.bounds.max.y);
                foreach (var renderer in renderers)
                {
                    var list = renderer.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < list.Length; i++)
                        if (list[i] != null && (list[i].name == "IndustrialPropSteel" || list[i].name == "IndustrialPropBlue")) { list[i] = wall; changed = true; }
                    if (changed) { renderer.sharedMaterials = list; PrefabUtility.RecordPrefabInstancePropertyModifications(renderer); }
                }
                var symbol = new GameObject("B to " + entry.Item1 + " symbol").transform;
                symbol.SetParent(entrances, false);
                symbol.SetPositionAndRotation(new Vector3(door.position.x, Mathf.Min(top + .45f, 5.8f), door.position.z) - door.forward * .18f, door.rotation);
                Quad(symbol, entry.Item2 + " decal", Vector3.zero, Quaternion.identity, new Vector2(.85f, .85f), materials[entry.Item2]);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save equipment signs.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_LARGE_SIGNS_OK|circle=A|cross=C|triangle=D");
        }

        public static void RefineSpaceEquipmentLabels()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var aed = roots.Single(root => root.name == "AED wall cabinet");
            var hinge = aed.transform.Find("AED cabinet hinge");
            var device = aed.transform.Find("AED device placeholder");
            var station = roots.Single(root => root.name == "Space oxygen station").transform;
            var entrances = roots.Single(root => root.name == "Cabin entrances").transform;
            var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/SpaceMapV2/Textures/IndustrialPropSteel.mat");
            if (hinge == null || device == null || steel == null) throw new InvalidOperationException("Space equipment not ready.");
            foreach (var node in new[] { hinge.Find("Door cross horizontal"), hinge.Find("Door cross vertical"), device.Find("Cross horizontal"), device.Find("Cross vertical") })
            {
                if (node == null) throw new InvalidOperationException("Expected AED cross missing.");
                UnityEngine.Object.DestroyImmediate(node.gameObject);
            }
            void Label(Transform parent, string name, string text, Vector3 position, Quaternion rotation, float size, Color color)
            {
                if (parent.Find(name) != null) throw new InvalidOperationException("Label already exists: " + name);
                var label = new GameObject(name).AddComponent<TextMesh>();
                label.transform.SetParent(parent, false); label.transform.localPosition = position; label.transform.localRotation = rotation;
                label.text = text; label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
                label.fontSize = 64; label.characterSize = size; label.color = color;
            }
            Label(hinge, "AED label", "AED", new Vector3(.4f, 0, -.033f), Quaternion.identity, .005f, Color.white);
            var front = Quaternion.Euler(0, 180, 0);
            var ink = new Color(.08f, .1f, .12f);
            Label(station, "Tank label", "URINE TANK", new Vector3(-.5f, .18f, .39f), front, .0028f, ink);
            Label(station, "Filter label", "WATER FILTER", new Vector3(.35f, -.15f, .282f), front, .0022f, ink);
            Label(station, "Oxygen label", "OXYGEN", new Vector3(.35f, -.36f, .282f), front, .0028f, ink);
            int changed = 0;
            foreach (var visual in entrances.GetComponentsInChildren<Transform>(true).Where(t => t.name == "CabinDoor visual"))
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool replaced = false;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && materials[i].name == "IndustrialPropBlue") { materials[i] = steel; replaced = true; }
                if (!replaced) continue;
                renderer.sharedMaterials = materials; PrefabUtility.RecordPrefabInstancePropertyModifications(renderer); changed++;
            }
            if (changed == 0) throw new InvalidOperationException("No colored hatch materials found.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save equipment labels.");
            Debug.Log("SPACE_EQUIPMENT_LABELS_OK|hatchParts=" + changed);
        }

        public static void UnifyIndustrialSpaceProps()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures";
            const string uvFolder = folder + "/IndustrialGeneratedUV";
            if (AssetDatabase.IsValidFolder(uvFolder)) throw new InvalidOperationException("Industrial UV assets already exist; refusing to overwrite.");
            var metalTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/IndustrialPropMetal.png");
            var fabricTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/IndustrialPropFabric.png");
            var floorTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/IndustrialWarmFloor.png");
            var floorMaterial = AssetDatabase.LoadAssetAtPath<Material>(folder + "/IndustrialCabinFloor.mat");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (metalTexture == null || fabricTexture == null || floorTexture == null || floorMaterial == null || shader == null)
                throw new InvalidOperationException("Industrial textures or material missing.");
            floorMaterial.SetTexture("_BaseMap", floorTexture); EditorUtility.SetDirty(floorMaterial);
            Material Make(string name, Texture2D texture, Color color, float metallic)
            {
                var path = folder + "/" + name + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) throw new InvalidOperationException("Material exists: " + path);
                var value = new Material(shader) { name = name };
                value.SetTexture("_BaseMap", texture); value.SetColor("_BaseColor", color);
                value.SetFloat("_Metallic", metallic); value.SetFloat("_Smoothness", metallic > 0 ? .35f : .15f);
                AssetDatabase.CreateAsset(value, path); return value;
            }
            var neutral = Make("IndustrialPropSteel", metalTexture, Color.white, .3f);
            var accent = Make("IndustrialPropBlue", metalTexture, new Color(.65f, .72f, .8f), .25f);
            var dark = Make("IndustrialPropDark", metalTexture, new Color(.55f, .55f, .55f), .25f);
            var red = Make("IndustrialPropRed", metalTexture, new Color(1f, .2f, .16f), .12f);
            var yellow = Make("IndustrialPropYellow", metalTexture, new Color(1f, .8f, .2f), .12f);
            var fabric = Make("IndustrialPropFabric", fabricTexture, Color.white, 0f);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(folder, "IndustrialGeneratedUV"))) throw new IOException("Cannot create industrial UV folder.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var names = new[] { "Toilet capsules", "Cabin furniture preview", "Handrails preview", "Engineering props preview", "AED wall cabinet", "Space oxygen station", "Emergency shelter", "Cabin entrances" };
            var cached = new System.Collections.Generic.Dictionary<Mesh, Mesh>();
            int changed = 0;
            foreach (var root in roots.Where(item => names.Contains(item.name)))
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.gameObject.activeInHierarchy || filter.sharedMesh == null) continue;
                if (root.name == "Cabin entrances" && !filter.GetComponentsInParent<Transform>().Any(t => t.name == "CabinDoor visual")) continue;
                var renderer = filter.GetComponent<Renderer>();
                if (renderer == null || filter.name.Contains("Mirror_Surface") || filter.name.Contains("Reflection") || filter.name.Contains("Screen_Surface")) continue;
                var sourceMaterials = renderer.sharedMaterials;
                var next = new Material[sourceMaterials.Length];
                bool changedMaterial = false;
                for (int i = 0; i < sourceMaterials.Length; i++)
                {
                    var source = sourceMaterials[i];
                    if (source == null) { next[i] = source; continue; }
                    string n = source.name.ToLowerInvariant();
                    if (n.Contains("shelterexterior") || n.Contains("shelter interior") || n.Contains("mirror") || n.Contains("screen") || n.Contains("glass")) { next[i] = source; continue; }
                    next[i] = n.Contains("aed cabinet red") ? red : n.Contains("aed device yellow") ? yellow :
                        n.Contains("aed detail white") ? source : n.Contains("padding") || n.Contains("cushion") || n.Contains("mattress") || n.Contains("blanket") || n.Contains("fabric") ? fabric :
                        n.Contains("dark") || n.Contains("gasket") || n.Contains("seal") || n.Contains("recess") ? dark :
                        n.Contains("violet") || n.Contains("lavender") || n.Contains("blue") ? accent : neutral;
                    changedMaterial |= next[i] != source;
                }
                if (!changedMaterial) continue;
                var mesh = filter.sharedMesh;
                if (mesh.uv.Length != mesh.vertexCount)
                {
                    if (!cached.TryGetValue(mesh, out var copy))
                    {
                        copy = UnityEngine.Object.Instantiate(mesh); copy.name = mesh.name + " industrial UV";
                        var vertices = copy.vertices; var normals = copy.normals; var b = copy.bounds;
                        var size = Vector3.Max(b.size, Vector3.one * .0001f); var uv = new Vector2[vertices.Length];
                        for (int i = 0; i < vertices.Length; i++)
                        {
                            var p = vertices[i] - b.min; var n = normals.Length == vertices.Length ? normals[i] : Vector3.up;
                            float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
                            uv[i] = x >= y && x >= z ? new Vector2(p.z / size.z, p.y / size.y) : y >= z ? new Vector2(p.x / size.x, p.z / size.z) : new Vector2(p.x / size.x, p.y / size.y);
                        }
                        copy.uv = uv; AssetDatabase.CreateAsset(copy, $"{uvFolder}/Mesh_{cached.Count:D3}.asset"); cached.Add(mesh, copy);
                    }
                    filter.sharedMesh = copy; PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                }
                renderer.sharedMaterials = next; PrefabUtility.RecordPrefabInstancePropertyModifications(renderer); changed++;
            }
            if (changed == 0) throw new InvalidOperationException("No industrial props updated.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save industrial props scene.");
            AssetDatabase.SaveAssets();
            Debug.Log($"SPACE_INDUSTRIAL_PROPS_OK|renderers={changed}|uvMeshes={cached.Count}");
        }

        public static void ReportSpaceArt()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!new[] { "Toilet capsules", "Cabin furniture preview", "Handrails preview", "Engineering props preview", "AED wall cabinet", "Space oxygen station", "Emergency shelter" }.Contains(root.name) && !root.GetComponentsInChildren<CabinDoorTransit>(true).Any()) continue;
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer = filter.GetComponent<Renderer>();
                    if (renderer == null || filter.sharedMesh == null || !filter.gameObject.activeInHierarchy) continue;
                    string path = filter.name;
                    for (var parent = filter.transform.parent; parent != null && parent != root.transform; parent = parent.parent) path = parent.name + "/" + path;
                    var mesh = filter.sharedMesh;
                    Debug.Log($"SPACE_ART|{root.name}|{path}|uv={mesh.uv.Length}/{mesh.vertexCount}|materials={string.Join(",", renderer.sharedMaterials.Select(m => m != null ? m.name : "null"))}");
                }
            }
        }

        public static void ApplyIndustrialCabinTextures()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures";
            var old = AssetDatabase.LoadAssetAtPath<Material>(folder + "/A_Wall_Preview.mat");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (old == null || shader == null) throw new InvalidOperationException("Existing hull material or URP shader missing.");
            Material Make(string name)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + name + ".png");
                if (texture == null) throw new InvalidOperationException("Missing texture " + name);
                var path = folder + "/" + name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material != null) return material;
                material = new Material(shader) { name = name };
                material.SetTexture("_BaseMap", texture);
                material.SetFloat("_Metallic", .12f); material.SetFloat("_Smoothness", .28f);
                AssetDatabase.CreateAsset(material, path);
                return material;
            }
            var walls = Make("IndustrialCabinWall");
            var horizontal = Make("IndustrialCabinFloor");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var model = roots.Single(item => item.name == "SpaceMap V2");
            int wallCount = 0, horizontalCount = 0;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.sharedMaterial != old) continue;
                bool flat = renderer.name.Contains("Floor") || renderer.name.Contains("Roof") || renderer.name == "Ceiling";
                renderer.sharedMaterial = flat ? horizontal : walls;
                if (flat) horizontalCount++; else wallCount++;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            foreach (var root in roots.Where(item => item.name.EndsWith("high wall preview", StringComparison.Ordinal)))
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.sharedMaterial != old || renderer.name == "Installed steel patch") continue;
                renderer.sharedMaterial = walls; wallCount++;
            }
            if (wallCount == 0 || horizontalCount == 0) throw new InvalidOperationException("Expected textured hull surfaces not found.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save industrial hull textures.");
            AssetDatabase.SaveAssets();
            Debug.Log($"SPACE_INDUSTRIAL_HULL_OK|walls={wallCount}|horizontal={horizontalCount}");
        }

        public static void TextureOxygenStation()
        {
            const string texturePath = "Assets/Art/SpaceMapV2/Textures/OxygenStationMetal.png";
            const string materialPath = "Assets/Art/SpaceMapV2/Textures/OxygenStationMetal.mat";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (texture == null || shader == null) throw new InvalidOperationException("Oxygen station texture or shader missing.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "Oxygen station metal" };
                material.SetTexture("_BaseMap", texture);
                material.SetFloat("_Metallic", .25f);
                material.SetFloat("_Smoothness", .42f);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var station = scene.GetRootGameObjects().Single(item => item.name == "Space oxygen station").transform;
            foreach (var name in new[] { "Urine storage tank", "Filter housing", "Connecting pipe" })
            {
                var part = station.Find(name);
                if (part == null || part.GetComponent<Renderer>() == null) throw new InvalidOperationException("Missing station part: " + name);
                part.GetComponent<Renderer>().sharedMaterial = material;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save oxygen station texture.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_OXYGEN_TEXTURE_OK");
        }

        public static void CreateSpaceOxygenStation()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(root => root.name == "Space oxygen station")) throw new InvalidOperationException("Oxygen station already exists.");
            var metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Metal-Brushed.mat");
            var highlight = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/SpaceMapV2/AED/AED device yellow.mat");
            if (metal == null || highlight == null) throw new InvalidOperationException("Station materials missing.");
            var root = new GameObject("Space oxygen station").transform;
            root.position = new Vector3(14.55f, 1.65f, -2.12f);
            GameObject Part(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
            {
                var piece = GameObject.CreatePrimitive(type); piece.name = name; piece.transform.SetParent(root, false);
                piece.transform.localPosition = position; piece.transform.localScale = scale;
                piece.GetComponent<Renderer>().sharedMaterial = material;
                return piece;
            }
            Part("Urine storage tank", PrimitiveType.Cylinder, new Vector3(-.5f, 0, 0), new Vector3(.75f, .85f, .75f), metal);
            Part("Filter housing", PrimitiveType.Cube, new Vector3(.35f, -.1f, 0), new Vector3(.7f, 1.3f, .55f), metal);
            Part("Connecting pipe", PrimitiveType.Cube, new Vector3(-.06f, .18f, 0), new Vector3(.35f, .12f, .12f), metal);
            var button = Part("Production button", PrimitiveType.Cube, new Vector3(.35f, .15f, .31f), new Vector3(.32f, .28f, .08f), highlight);
            var indicator = Part("Rotating process indicator", PrimitiveType.Cube, new Vector3(.35f, .52f, .31f), new Vector3(.22f, .05f, .04f), highlight);
            UnityEngine.Object.DestroyImmediate(indicator.GetComponent<Collider>());
            var station = root.gameObject.AddComponent<SpaceOxygenStation>(); station.Button = button.GetComponent<Collider>(); station.Indicator = indicator.transform;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save oxygen station.");
            Debug.Log("SPACE_OXYGEN_STATION_CREATED");
        }

        public static void ConfigureAedCabinetInteraction()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cabinet = scene.GetRootGameObjects().Single(item => item.name == "AED wall cabinet");
            if (cabinet.GetComponent<HingedContainer>() != null) throw new InvalidOperationException("AED cabinet already configured.");
            var device = cabinet.transform.Find("AED device placeholder");
            if (device == null) throw new InvalidOperationException("AED device missing.");
            var red = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/SpaceMapV2/AED/AED cabinet red.mat");
            var white = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/SpaceMapV2/AED/AED detail white.mat");
            if (red == null || white == null) throw new InvalidOperationException("AED materials missing.");
            var hinge = new GameObject("AED cabinet hinge").transform;
            hinge.SetParent(cabinet.transform, false); hinge.localPosition = new Vector3(-.4f, 0, -.17f);
            void Box(string name, Vector3 pos, Vector3 scale, Material material, bool collider)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = name; part.transform.SetParent(hinge, false);
                part.transform.localPosition = pos; part.transform.localScale = scale;
                part.GetComponent<Renderer>().sharedMaterial = material;
                if (!collider) UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            }
            Box("AED door", new Vector3(.4f, 0, 0), new Vector3(.8f, .9f, .05f), red, true);
            Box("Door cross horizontal", new Vector3(.4f, 0, -.031f), new Vector3(.3f, .07f, .015f), white, false);
            Box("Door cross vertical", new Vector3(.4f, 0, -.032f), new Vector3(.07f, .3f, .015f), white, false);
            var shape = cabinet.AddComponent<BoxCollider>(); shape.size = new Vector3(.85f, .95f, .4f); shape.isTrigger = true;
            var container = cabinet.AddComponent<HingedContainer>();
            container.Shape = shape; container.Hinges = new[] { hinge }; container.OpenAngle = 95f; container.ReverseOpenDirection = true;
            var target = device.gameObject.AddComponent<BoxCollider>(); target.center = new Vector3(0, .05f, 0); target.size = new Vector3(.55f, .62f, .18f);
            var aed = device.gameObject.AddComponent<SpaceAED>(); aed.PickupContainer = container; aed.PromptLabel = "拾取 AED";
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save AED interaction scene.");
            Debug.Log("SPACE_AED_INTERACTION_OK");
        }

        public static void CreateEmergencyAedCabinet()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "AED wall cabinet")) throw new InvalidOperationException("AED cabinet already exists.");
            const string folder = "Assets/Art/SpaceMapV2/AED";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Art/SpaceMapV2", "AED");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP shader unavailable.");
            Material Make(string name, Color color)
            {
                var path = folder + "/" + name + ".mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null) return existing;
                var material = new Material(shader) { name = name, color = color };
                AssetDatabase.CreateAsset(material, path);
                return material;
            }
            var cabinetColor = Make("AED cabinet red", new Color(.8f, .08f, .06f));
            var deviceColor = Make("AED device yellow", new Color(1f, .73f, .05f));
            var light = Make("AED detail white", new Color(.95f, .95f, .92f));
            var holder = new GameObject("AED wall cabinet").transform;
            holder.SetPositionAndRotation(new Vector3(2.45f, 3.2f, 2.94f), Quaternion.identity);
            void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = name; part.transform.SetParent(parent, false);
                part.transform.localPosition = position; part.transform.localScale = size;
                part.GetComponent<Renderer>().sharedMaterial = material;
            }
            Box(holder, "Back", new Vector3(0, 0, .12f), new Vector3(.8f, .9f, .06f), cabinetColor);
            Box(holder, "Left side", new Vector3(-.37f, 0, 0), new Vector3(.06f, .9f, .3f), cabinetColor);
            Box(holder, "Right side", new Vector3(.37f, 0, 0), new Vector3(.06f, .9f, .3f), cabinetColor);
            Box(holder, "Top", new Vector3(0, .42f, 0), new Vector3(.8f, .06f, .3f), cabinetColor);
            Box(holder, "Bottom", new Vector3(0, -.42f, 0), new Vector3(.8f, .06f, .3f), cabinetColor);
            var device = new GameObject("AED device placeholder").transform; device.SetParent(holder, false);
            device.localPosition = new Vector3(0, -.05f, -.02f);
            Box(device, "Device body", Vector3.zero, new Vector3(.51f, .42f, .14f), deviceColor);
            Box(device, "Handle left", new Vector3(-.14f, .255f, 0), new Vector3(.045f, .1f, .08f), deviceColor);
            Box(device, "Handle right", new Vector3(.14f, .255f, 0), new Vector3(.045f, .1f, .08f), deviceColor);
            Box(device, "Handle top", new Vector3(0, .30f, 0), new Vector3(.32f, .045f, .08f), deviceColor);
            Box(device, "Cross horizontal", new Vector3(0, 0, -.076f), new Vector3(.24f, .06f, .015f), light);
            Box(device, "Cross vertical", new Vector3(0, 0, -.077f), new Vector3(.06f, .24f, .015f), light);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save AED cabinet scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_AED_CABINET_CREATED");
        }

        public static void ResizeCabinetAndPlacePlateOutside()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Engineering props preview");
            var assembly = holder.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Cabinet assembly 1.5x");
            var plate = assembly.GetComponentsInChildren<SpaceRepairItem>(true).Single(item => item.name == "Steel plate");
            var hammer = assembly.GetComponentsInChildren<SpaceRepairItem>(true).Single(item => item.name == "Hammer");
            plate.transform.SetParent(holder.transform, true);
            plate.PickupContainer = null;
            assembly.localScale *= .75f;
            hammer.transform.localScale /= .75f;
            Physics.SyncTransforms();
            var cabinet = assembly.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Tool cabinet");
            var cabinetRenderers = cabinet.GetComponentsInChildren<Renderer>(true);
            var bounds = cabinetRenderers[0].bounds;
            foreach (var renderer in cabinetRenderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            var plateBounds = plate.GetComponent<Collider>().bounds;
            var offsets = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            bool placed = false;
            foreach (var direction in offsets)
            {
                float cabinetExtent = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z;
                float plateExtent = Mathf.Abs(direction.x) * plateBounds.extents.x + Mathf.Abs(direction.z) * plateBounds.extents.z;
                var desiredCenter = bounds.center + direction * (cabinetExtent + plateExtent + .3f);
                var position = plate.transform.position + desiredCenter - plateBounds.center;
                if (!plate.CanRestAt(position, plate.transform.rotation)) continue;
                plate.transform.position = position;
                placed = true;
                break;
            }
            if (!placed) throw new InvalidOperationException("No clear position for the steel plate next to the cabinet.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_CABINET_SMALL_PLATE_OUTSIDE_OK");
        }

        public static void IncreaseEngineeringPlateToTriple()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var holder = roots.Single(item => item.name == "Engineering props preview");
            var plate = holder.GetComponentsInChildren<SpaceRepairItem>(true).Single(item => item.name == "Steel plate");
            plate.transform.localScale *= 1.5f; // Previous pass made it twice the original size.
            foreach (var repair in roots.SelectMany(root => root.GetComponentsInChildren<SpaceWallRepair>(true)))
                repair.InstalledPatch.transform.localScale = Vector3.Scale(repair.InstalledPatch.transform.localScale, new Vector3(1f, 1.5f, 1.5f));
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_PLATE_TRIPLE_OK");
        }

        public static void EnlargeEngineeringCabinetAndPlate()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var holder = roots.Single(item => item.name == "Engineering props preview");
            var assembly = holder.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Cabinet assembly 1.5x");
            var plate = assembly.GetComponentsInChildren<SpaceRepairItem>(true).Single(item => item.name == "Steel plate");
            var hammer = assembly.GetComponentsInChildren<SpaceRepairItem>(true).Single(item => item.name == "Hammer");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/SpaceMapV2/Textures/A_Wall_Preview.mat");
            if (material == null) throw new InvalidOperationException("Space metal texture material missing.");
            assembly.localScale = Vector3.Scale(assembly.localScale, new Vector3(1.6f, 1.6f, 2f));
            plate.transform.localScale *= 1.25f;
            hammer.transform.localScale = Vector3.Scale(hammer.transform.localScale, new Vector3(1f / 1.6f, 1f / 1.6f, .5f));
            foreach (var renderer in plate.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = material;
            foreach (var repair in roots.SelectMany(root => root.GetComponentsInChildren<SpaceWallRepair>(true)))
            {
                var patch = repair.InstalledPatch;
                if (patch == null) throw new InvalidOperationException("Missing wall patch: " + repair.name);
                patch.transform.localScale = Vector3.Scale(patch.transform.localScale, new Vector3(1f, 1.35f, 1.35f));
                patch.GetComponent<Renderer>().sharedMaterial = material;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_CABINET_AND_PLATE_ENLARGED");
        }

        public static void TextureShelterInteriorPlates()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures/ShelterInterior";
            var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "/Shelter interior trim.mat");
            if (material == null) throw new InvalidOperationException("Shelter interior trim material missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            var shell = shelter.transform.Find("Beveled shelter shell");
            if (shell == null) throw new InvalidOperationException("Shelter shell missing.");
            var names = new[] { "Beveled floor", "Beveled ceiling" };
            for (int index = 0; index < names.Length; index++)
            {
                var plate = shell.Find(names[index]);
                if (plate == null || plate.Find("Interior texture") != null) throw new InvalidOperationException("Unexpected shelter plate: " + names[index]);
                var filter = plate.GetComponent<MeshFilter>();
                var source = filter != null ? filter.sharedMesh : null;
                if (source == null || plate.GetComponent<MeshRenderer>() == null) throw new InvalidOperationException("Shelter plate mesh missing.");
                var vertices = source.vertices; var world = vertices.Select(plate.TransformPoint).ToArray();
                var inward = index == 0 ? Vector3.up : Vector3.down;
                var inside = new System.Collections.Generic.List<int>(); var groups = new System.Collections.Generic.List<int[]>();
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    var triangles = source.GetTriangles(sub); var keep = new System.Collections.Generic.List<int>();
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                        var normal = Vector3.Cross(world[b] - world[a], world[c] - world[a]).normalized;
                        (Vector3.Dot(normal, inward) > .7f ? inside : keep).AddRange(new[] { a, b, c });
                    }
                    groups.Add(keep.ToArray());
                }
                if (inside.Count == 0) throw new InvalidOperationException("Cannot locate inside face: " + plate.name);
                float minX = inside.Min(i => world[i].x), maxX = inside.Max(i => world[i].x);
                float minZ = inside.Min(i => world[i].z), maxZ = inside.Max(i => world[i].z);
                if (maxX - minX < .001f || maxZ - minZ < .001f) throw new InvalidOperationException("Invalid plate UV bounds.");
                var uv = new Vector2[vertices.Length];
                foreach (int i in inside) uv[i] = new Vector2((world[i].x - minX) / (maxX - minX), (world[i].z - minZ) / (maxZ - minZ));
                var rest = UnityEngine.Object.Instantiate(source); rest.name = plate.name + " exterior preserved";
                for (int sub = 0; sub < groups.Count; sub++) rest.SetTriangles(groups[sub], sub);
                AssetDatabase.CreateAsset(rest, $"{folder}/PlateRest_{index:D2}.asset");
                var interior = new Mesh { name = plate.name + " interior", vertices = vertices, uv = uv };
                if (source.normals.Length == vertices.Length) interior.normals = source.normals;
                interior.SetTriangles(inside, 0); interior.RecalculateBounds();
                AssetDatabase.CreateAsset(interior, $"{folder}/PlateInterior_{index:D2}.asset");
                filter.sharedMesh = rest;
                var face = new GameObject("Interior texture", typeof(MeshFilter), typeof(MeshRenderer));
                face.transform.SetParent(plate, false);
                face.GetComponent<MeshFilter>().sharedMesh = interior;
                face.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save shelter interior plates.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_SHELTER_INTERIOR_PLATES_OK|count=2");
        }

        public static void TextureShelterInterior()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures/ShelterInterior";
            if (AssetDatabase.IsValidFolder(folder)) throw new InvalidOperationException("Shelter interior already exists.");
            var wallTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/SpaceMapV2/Textures/Shelter_InteriorWall.png");
            var trimTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/SpaceMapV2/Textures/Shelter_InteriorTrim.png");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (wallTexture == null || trimTexture == null || shader == null) throw new InvalidOperationException("Interior textures or shader missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            var door = shelter.GetComponent<Door>();
            if (door == null || door.Leaf == null) throw new InvalidOperationException("Shelter door missing.");
            var nodes = shelter.GetComponentsInChildren<Transform>(true);
            var specs = new[] { ("Beveled wall 2", false), ("Beveled wall 4", false), ("Beveled wall 6", false), ("Door_Leaf", false),
                ("Front left", true), ("Front right", true), ("Beveled wall 1", true), ("Beveled wall 3", true), ("Beveled wall 5", true), ("Beveled wall 7", true),
                ("Door_Jamb", true), ("Door_Jamb.001", true), ("Door_Frame_Top", true), ("Door_Header", true) };
            var filters = specs.Select(spec => nodes.Single(item => item.name == spec.Item1).GetComponent<MeshFilter>()).ToArray();
            if (filters.Any(item => item == null || item.sharedMesh == null || item.GetComponent<MeshRenderer>() == null))
                throw new InvalidOperationException("Shelter interior geometry missing.");
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Art/SpaceMapV2/Textures", "ShelterInterior")))
                throw new IOException("Cannot create shelter interior folder.");
            Material MakeMaterial(string name, Texture texture)
            {
                var material = new Material(shader) { name = name };
                material.SetTexture("_BaseMap", texture); material.SetColor("_BaseColor", Color.white); material.SetFloat("_Smoothness", .25f);
                AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
                return material;
            }
            var wallMaterial = MakeMaterial("Shelter interior wall", wallTexture);
            var trimMaterial = MakeMaterial("Shelter interior trim", trimTexture);
            for (int index = 0; index < filters.Length; index++)
            {
                var filter = filters[index]; var source = filter.sharedMesh;
                var vertices = source.vertices; var world = vertices.Select(filter.transform.TransformPoint).ToArray();
                bool front = filter.name.StartsWith("Door_") || filter.transform.IsChildOf(door.Leaf);
                var away = filter.transform.position - shelter.transform.position; away.y = 0;
                var inward = front ? shelter.transform.forward : -away.normalized;
                var horizontal = Vector3.Cross(inward, Vector3.up).normalized;
                var inside = new System.Collections.Generic.List<int>(); var groups = new System.Collections.Generic.List<int[]>();
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    var triangles = source.GetTriangles(sub); var keep = new System.Collections.Generic.List<int>();
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                        var normal = Vector3.Cross(world[b] - world[a], world[c] - world[a]).normalized;
                        (Vector3.Dot(normal, inward) > .7f ? inside : keep).AddRange(new[] { a, b, c });
                    }
                    groups.Add(keep.ToArray());
                }
                if (inside.Count == 0) throw new InvalidOperationException("Cannot locate inside face: " + filter.name);
                float minU = inside.Min(i => Vector3.Dot(world[i], horizontal)), maxU = inside.Max(i => Vector3.Dot(world[i], horizontal));
                float minV = inside.Min(i => world[i].y), maxV = inside.Max(i => world[i].y);
                if (maxU - minU < .001f || maxV - minV < .001f) throw new InvalidOperationException("Invalid interior UV bounds: " + filter.name);
                var uv = new Vector2[vertices.Length];
                foreach (int i in inside) uv[i] = new Vector2((Vector3.Dot(world[i], horizontal) - minU) / (maxU - minU), (world[i].y - minV) / (maxV - minV));
                var rest = UnityEngine.Object.Instantiate(source); rest.name = filter.name + " exterior preserved";
                for (int sub = 0; sub < groups.Count; sub++) rest.SetTriangles(groups[sub], sub);
                AssetDatabase.CreateAsset(rest, $"{folder}/ExteriorRest_{index:D2}.asset");
                var interior = new Mesh { name = filter.name + " interior", vertices = vertices, uv = uv };
                if (source.normals.Length == vertices.Length) interior.normals = source.normals;
                interior.SetTriangles(inside, 0); interior.RecalculateBounds();
                AssetDatabase.CreateAsset(interior, $"{folder}/Interior_{index:D2}.asset");
                filter.sharedMesh = rest;
                var face = new GameObject("Interior texture", typeof(MeshFilter), typeof(MeshRenderer));
                face.transform.SetParent(filter.transform, false);
                face.GetComponent<MeshFilter>().sharedMesh = interior;
                face.GetComponent<MeshRenderer>().sharedMaterial = specs[index].Item2 ? trimMaterial : wallMaterial;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save shelter interior.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_SHELTER_INTERIOR_OK|faces=" + filters.Length);
        }

        public static void TextureShelterTrimWithMetal()
        {
            const string metalPath = "Assets/Art/SpaceMapV2/Textures/A_Wall_Preview.mat";
            const string signPath = "Assets/Art/SpaceMapV2/Textures/ShelterExterior/ShelterExterior.mat";
            var metal = AssetDatabase.LoadAssetAtPath<Material>(metalPath);
            var sign = AssetDatabase.LoadAssetAtPath<Material>(signPath);
            if (metal == null || sign == null) throw new InvalidOperationException("Shelter materials are missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            var nodes = shelter.GetComponentsInChildren<Transform>(true);
            var names = new[] { "Door_Jamb", "Door_Jamb.001", "Door_Frame_Top", "Door_Header", "Front left", "Front right", "Beveled wall 1", "Beveled wall 3", "Beveled wall 5", "Beveled wall 7" };
            var renderers = names.Select(name => nodes.Single(item => item.name == name).GetComponent<MeshRenderer>()).ToArray();
            if (renderers.Any(item => item == null || !item.sharedMaterials.Contains(sign)))
                throw new InvalidOperationException("Shelter exterior material is missing from one or more trim pieces.");
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) if (materials[i] == sign) materials[i] = metal;
                renderer.sharedMaterials = materials;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save shelter trim material.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_SHELTER_METAL_TRIM_OK|count=" + renderers.Length);
        }

        public static void TextureShelterDoorFrame()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures/ShelterExterior";
            var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "/ShelterExterior.mat");
            if (material == null) throw new InvalidOperationException("Shelter exterior material missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            var names = new[] { "Door_Jamb", "Door_Jamb.001", "Door_Frame_Top", "Door_Header" };
            var nodes = shelter.GetComponentsInChildren<Transform>(true);
            var filters = names.Select(name => nodes.Single(item => item.name == name).GetComponent<MeshFilter>()).ToArray();
            if (filters.Any(item => item == null || item.sharedMesh == null || item.GetComponent<MeshRenderer>() == null))
                throw new InvalidOperationException("Shelter door frame geometry missing.");
            for (int index = 0; index < filters.Length; index++)
            {
                var filter = filters[index];
                var path = $"{folder}/Frame_{index:D2}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) throw new InvalidOperationException("Shelter frame texture already exists.");
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                var vertices = mesh.vertices;
                var world = vertices.Select(filter.transform.TransformPoint).ToArray();
                var exterior = new System.Collections.Generic.List<int>();
                var groups = new System.Collections.Generic.List<int[]>();
                int oldCount = mesh.subMeshCount;
                for (int sub = 0; sub < oldCount; sub++)
                {
                    var triangles = mesh.GetTriangles(sub); var keep = new System.Collections.Generic.List<int>();
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                        var normal = Vector3.Cross(world[b] - world[a], world[c] - world[a]).normalized;
                        (Vector3.Dot(normal, -shelter.transform.forward) > .7f ? exterior : keep).AddRange(new[] { a, b, c });
                    }
                    groups.Add(keep.ToArray());
                }
                if (exterior.Count == 0) throw new InvalidOperationException("Cannot locate frame outside face: " + filter.name);
                var horizontal = shelter.transform.right; var vertical = shelter.transform.up;
                float minU = exterior.Min(i => Vector3.Dot(world[i], horizontal)), maxU = exterior.Max(i => Vector3.Dot(world[i], horizontal));
                float minV = exterior.Min(i => Vector3.Dot(world[i], vertical)), maxV = exterior.Max(i => Vector3.Dot(world[i], vertical));
                if (maxU - minU < .001f || maxV - minV < .001f) throw new InvalidOperationException("Invalid frame UV bounds: " + filter.name);
                var uv = mesh.uv.Length == vertices.Length ? mesh.uv : new Vector2[vertices.Length];
                foreach (int i in exterior) uv[i] = new Vector2((Vector3.Dot(world[i], horizontal) - minU) / (maxU - minU), (Vector3.Dot(world[i], vertical) - minV) / (maxV - minV));
                mesh.uv = uv; mesh.subMeshCount = oldCount + 1;
                for (int sub = 0; sub < oldCount; sub++) mesh.SetTriangles(groups[sub], sub);
                mesh.SetTriangles(exterior, oldCount); mesh.name = filter.name + " exterior UV";
                AssetDatabase.CreateAsset(mesh, path); filter.sharedMesh = mesh;
                var renderer = filter.GetComponent<MeshRenderer>(); var oldMaterials = renderer.sharedMaterials;
                var materials = new Material[oldCount + 1];
                for (int i = 0; i < oldCount; i++) materials[i] = oldMaterials[Mathf.Min(i, oldMaterials.Length - 1)];
                materials[oldCount] = material; renderer.sharedMaterials = materials;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save shelter door frame textures.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_SHELTER_FRAME_TEXTURE_OK|count=" + filters.Length);
        }

        public static void TextureShelterExterior()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures/ShelterExterior";
            const string texturePath = "Assets/Art/SpaceMapV2/Textures/EmergencyShelter_Exterior.png";
            if (AssetDatabase.IsValidFolder(folder)) throw new InvalidOperationException("Shelter exterior already exists.");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (texture == null || shader == null) throw new InvalidOperationException("Shelter texture or shader is missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            var shell = shelter.transform.Find("Beveled shelter shell");
            var door = shelter.GetComponent<Door>();
            if (shell == null || door == null || door.Leaf == null) throw new InvalidOperationException("Beveled shelter or door missing.");
            var filters = shell.GetComponentsInChildren<MeshFilter>().Concat(door.Leaf.GetComponentsInChildren<MeshFilter>()).ToArray();
            if (filters.Length != 12 || filters.Any(item => item.sharedMesh == null || item.GetComponent<MeshRenderer>() == null))
                throw new InvalidOperationException("Unexpected shelter exterior geometry: " + filters.Length);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Art/SpaceMapV2/Textures", "ShelterExterior")))
                throw new IOException("Cannot create shelter texture folder.");
            var material = new Material(shader) { name = "Emergency shelter exterior" };
            material.SetTexture("_BaseMap", texture); material.SetColor("_BaseColor", Color.white); material.SetFloat("_Smoothness", .25f);
            AssetDatabase.CreateAsset(material, folder + "/ShelterExterior.mat");
            for (int index = 0; index < filters.Length; index++)
            {
                var filter = filters[index];
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                var vertices = mesh.vertices;
                var world = vertices.Select(filter.transform.TransformPoint).ToArray();
                bool floor = filter.name == "Beveled floor", ceiling = filter.name == "Beveled ceiling";
                bool isDoor = filter.transform.IsChildOf(door.Leaf);
                var away = filter.transform.position - shelter.transform.position;
                away.y = 0;
                var outward = floor ? Vector3.down : ceiling ? Vector3.up : isDoor ? -shelter.transform.forward : away.normalized;
                var horizontal = floor || ceiling ? shelter.transform.right : Vector3.Cross(outward, Vector3.up).normalized;
                var vertical = floor || ceiling ? shelter.transform.forward : Vector3.up;
                var exterior = new System.Collections.Generic.List<int>();
                var groups = new System.Collections.Generic.List<int[]>();
                int oldCount = mesh.subMeshCount;
                for (int sub = 0; sub < oldCount; sub++)
                {
                    var triangles = mesh.GetTriangles(sub); var keep = new System.Collections.Generic.List<int>();
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                        var normal = Vector3.Cross(world[b] - world[a], world[c] - world[a]).normalized;
                        (Vector3.Dot(normal, outward) > .7f ? exterior : keep).AddRange(new[] { a, b, c });
                    }
                    groups.Add(keep.ToArray());
                }
                if (exterior.Count == 0) throw new InvalidOperationException("Cannot locate outside face: " + filter.name);
                float minU = exterior.Min(i => Vector3.Dot(world[i], horizontal)), maxU = exterior.Max(i => Vector3.Dot(world[i], horizontal));
                float minV = exterior.Min(i => Vector3.Dot(world[i], vertical)), maxV = exterior.Max(i => Vector3.Dot(world[i], vertical));
                if (maxU - minU < .001f || maxV - minV < .001f) throw new InvalidOperationException("Invalid exterior UV bounds: " + filter.name);
                var uv = mesh.uv.Length == vertices.Length ? mesh.uv : new Vector2[vertices.Length];
                foreach (int i in exterior) uv[i] = new Vector2((Vector3.Dot(world[i], horizontal) - minU) / (maxU - minU), (Vector3.Dot(world[i], vertical) - minV) / (maxV - minV));
                mesh.uv = uv; mesh.subMeshCount = oldCount + 1;
                for (int sub = 0; sub < oldCount; sub++) mesh.SetTriangles(groups[sub], sub);
                mesh.SetTriangles(exterior, oldCount);
                mesh.name = filter.name + " exterior UV";
                AssetDatabase.CreateAsset(mesh, $"{folder}/Exterior_{index:D2}.asset");
                filter.sharedMesh = mesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                var oldMaterials = renderer.sharedMaterials;
                var materials = new Material[oldCount + 1];
                for (int i = 0; i < oldCount; i++) materials[i] = oldMaterials[Mathf.Min(i, oldMaterials.Length - 1)];
                materials[oldCount] = material; renderer.sharedMaterials = materials;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save shelter exterior.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_SHELTER_TEXTURE_OK|faces=" + filters.Length);
        }

        public static void BevelEmergencyShelter()
        {
            const string meshPath = "Assets/Art/SpaceMapV2/Models/ShelterBeveledPlate.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) throw new InvalidOperationException("Shelter bevel mesh already exists.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            if (shelter.transform.Find("Beveled shelter shell") != null || shelter.GetComponent<Door>() == null)
                throw new InvalidOperationException("Unexpected shelter state.");
            var nodes = shelter.GetComponentsInChildren<Transform>(true);
            Transform Find(string name) => nodes.Single(item => item.name == name);
            var oldNames = new[] { "Floor", "Ceiling", "Back_Wall", "Side_Wall", "Side_Wall.001", "Front_Wall_Side", "Front_Wall_Side.001", "Front_Accent", "Front_Accent.001" };
            var old = oldNames.Select(Find).ToArray();
            var wallMaterial = Find("Back_Wall").GetComponent<Renderer>().sharedMaterial;
            var floorMaterial = Find("Floor").GetComponent<Renderer>().sharedMaterial;
            if (wallMaterial == null || floorMaterial == null) throw new InvalidOperationException("Shelter materials missing.");
            var outline = new[] { new Vector2(-.85f,-1.15f), new Vector2(.85f,-1.15f), new Vector2(1.2f,-.8f), new Vector2(1.2f,.8f), new Vector2(.85f,1.15f), new Vector2(-.85f,1.15f), new Vector2(-1.2f,.8f), new Vector2(-1.2f,-.8f) };
            var vertices = new Vector3[16];
            for (int i = 0; i < 8; i++) { vertices[i] = new Vector3(outline[i].x, -.05f, outline[i].y); vertices[i + 8] = new Vector3(outline[i].x, .05f, outline[i].y); }
            var triangles = new System.Collections.Generic.List<int>();
            for (int i = 1; i < 7; i++) { triangles.AddRange(new[] { 0, i, i + 1, 8, i + 9, i + 8 }); }
            for (int i = 0; i < 8; i++) { int next = (i + 1) % 8; triangles.AddRange(new[] { i, i + 8, next + 8, i, next + 8, next }); }
            var mesh = new Mesh { name = "Shelter beveled plate", vertices = vertices, triangles = triangles.ToArray() };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, meshPath);
            var shell = new GameObject("Beveled shelter shell").transform;
            shell.SetParent(shelter.transform, false);
            void Plate(string name, float y, Material material)
            {
                var plate = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                plate.transform.SetParent(shell, false); plate.transform.localPosition = new Vector3(0, y, 0);
                plate.GetComponent<MeshFilter>().sharedMesh = mesh; plate.GetComponent<MeshRenderer>().sharedMaterial = material;
                var collider = plate.GetComponent<MeshCollider>(); collider.sharedMesh = mesh; collider.convex = true;
            }
            void Wall(Vector2 from, Vector2 to, string name)
            {
                var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name = name; piece.transform.SetParent(shell, false);
                var mid = (from + to) * .5f; var direction = to - from;
                piece.transform.localPosition = new Vector3(mid.x, 1.35f, mid.y);
                piece.transform.localRotation = Quaternion.LookRotation(new Vector3(direction.x, 0, direction.y), Vector3.up);
                piece.transform.localScale = new Vector3(.1f, 2.7f, direction.magnitude);
                piece.GetComponent<Renderer>().sharedMaterial = wallMaterial;
            }
            Plate("Beveled floor", .05f, floorMaterial);
            Plate("Beveled ceiling", 2.65f, wallMaterial);
            Wall(outline[0], new Vector2(-.6f, -1.15f), "Front left");
            Wall(new Vector2(.6f, -1.15f), outline[1], "Front right");
            for (int i = 1; i < 8; i++) Wall(outline[i], outline[(i + 1) % 8], "Beveled wall " + i);
            foreach (var item in old) item.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save beveled shelter.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_SHELTER_BEVELED_OK|corners=4");
        }

        public static void TextureCabinFloorsAndCeilings()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures/HorizontalMeshes";
            const string materialPath = "Assets/Art/SpaceMapV2/Textures/A_Wall_Preview.mat";
            if (AssetDatabase.IsValidFolder(folder)) throw new InvalidOperationException("Floor and ceiling meshes already exist.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null) throw new InvalidOperationException("Wall material is missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var model = scene.GetRootGameObjects().Single(item => item.name == "SpaceMap V2");
            var names = new[] { "A_Floor", "B_Floor", "C_Floor", "D_Floor", "A_Rectangular_Roof", "C_Rectangular_Roof", "D_Rectangular_Roof", "Ceiling" };
            var all = model.GetComponentsInChildren<MeshFilter>(true);
            var surfaces = names.Select(name => all.Single(item => item.name == name && item.gameObject.activeInHierarchy)).ToArray();
            if (surfaces.Any(item => item.sharedMesh == null || item.GetComponent<MeshRenderer>() == null))
                throw new InvalidOperationException("Missing floor or ceiling mesh or renderer.");
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Art/SpaceMapV2/Textures", "HorizontalMeshes")))
                throw new IOException("Cannot create horizontal mesh folder.");
            foreach (var filter in surfaces)
            {
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                var vertices = mesh.vertices;
                var uv = new Vector2[vertices.Length];
                for (int i = 0; i < uv.Length; i++)
                {
                    var point = filter.transform.TransformPoint(vertices[i]);
                    uv[i] = new Vector2(point.x / 2.1f, point.z / 2.1f);
                }
                mesh.uv = uv;
                mesh.name = filter.name + " texture UV";
                AssetDatabase.CreateAsset(mesh, $"{folder}/{filter.name}.asset");
                filter.sharedMesh = mesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 floors and ceilings.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_HORIZONTAL_TEXTURES_OK|count=" + surfaces.Length);
        }

        public static void ExtendCabinWallTexture()
        {
            const string folder = "Assets/Art/SpaceMapV2/Textures/WallMeshes";
            const string materialPath = "Assets/Art/SpaceMapV2/Textures/A_Wall_Preview.mat";
            if (AssetDatabase.IsValidFolder(folder)) throw new InvalidOperationException("Wall texture meshes already exist.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null) throw new InvalidOperationException("Preview material is missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var model = roots.Single(item => item.name == "SpaceMap V2");
            var walls = model.GetComponentsInChildren<MeshFilter>(true).Where(item => item.gameObject.activeInHierarchy &&
                (item.name.Contains("_Rectangular_Side") || item.name.Contains("_Rectangular_End") || item.name.StartsWith("Wall_")) &&
                item.name != "A_Rectangular_Side.001").ToList();
            foreach (var cabin in new[] { "A", "C", "D" })
            {
                var root = roots.Single(item => item.name == cabin + " high wall preview");
                walls.AddRange(root.GetComponentsInChildren<MeshFilter>(true).Where(item =>
                    item.name.StartsWith("Wall ") || item.name == "Solid patch" || item.name == "Jagged through hole"));
            }
            if (walls.Count == 0 || walls.Any(item => item.sharedMesh == null || item.GetComponent<MeshRenderer>() == null))
                throw new InvalidOperationException("Missing wall mesh or renderer.");
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Art/SpaceMapV2/Textures", "WallMeshes")))
                throw new IOException("Cannot create wall mesh folder.");
            for (int index = 0; index < walls.Count; index++)
            {
                var filter = walls[index];
                var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                var vertices = mesh.vertices;
                var world = vertices.Select(filter.transform.TransformPoint).ToArray();
                float widthX = world.Max(p => p.x) - world.Min(p => p.x);
                float widthZ = world.Max(p => p.z) - world.Min(p => p.z);
                var uv = new Vector2[vertices.Length];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2((widthX >= widthZ ? world[i].x : world[i].z) / 2.1f, world[i].y / 2.1f);
                mesh.uv = uv;
                mesh.name = filter.name + " wall texture UV";
                AssetDatabase.CreateAsset(mesh, $"{folder}/Wall_{index:D2}.asset");
                filter.sharedMesh = mesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 wall textures.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_ALL_WALL_TEXTURES_OK|count=" + walls.Count);
        }

        public static void PreviewCabinWallTexture()
        {
            const string texturePath = "Assets/Art/SpaceMapV2/Textures/CabinWall_Panels.png";
            const string meshPath = "Assets/Art/SpaceMapV2/Textures/A_Wall_PreviewMesh.asset";
            const string materialPath = "Assets/Art/SpaceMapV2/Textures/A_Wall_Preview.mat";
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(meshPath) != null || AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(materialPath) != null)
                throw new InvalidOperationException("Wall preview assets already exist; refusing to overwrite.");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null) throw new InvalidOperationException("Wall texture is missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().Single(item => item.name == "SpaceMap V2");
            var wall = root.GetComponentsInChildren<Transform>(true).Single(item => item.name == "A_Rectangular_Side.001");
            var filter = wall.GetComponent<MeshFilter>();
            var renderer = wall.GetComponent<MeshRenderer>();
            if (!wall.gameObject.activeInHierarchy || filter == null || filter.sharedMesh == null || renderer == null)
                throw new InvalidOperationException("A preview wall is missing or inactive.");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader is missing.");
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            mesh.name = "A Wall Preview UV";
            var vertices = mesh.vertices;
            var uv = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var point = wall.TransformPoint(vertices[i]);
                uv[i] = new Vector2(point.x / 2.1f, point.y / 2.1f);
            }
            mesh.uv = uv;
            var material = new Material(shader) { name = "A Wall Preview" };
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", .25f);
            AssetDatabase.CreateAsset(mesh, meshPath);
            AssetDatabase.CreateAsset(material, materialPath);
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 texture preview.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_WALL_TEXTURE_PREVIEW_OK|wall=" + wall.name + "|vertices=" + vertices.Length);
        }

        public static void Build()
        {
            if (File.Exists(ScenePath)) throw new InvalidOperationException("V2 scene already exists; refusing to overwrite it.");
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("V2 cabin model is missing.");
            if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; importer.SaveAndReimport(); }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var root = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
            if (root == null) throw new InvalidOperationException("Cannot instantiate cabin model.");
            root.name = "SpaceMap V2";
            var collisionRoot = new GameObject("Cabin collisions").transform;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var collision = new GameObject(filter.name).transform;
                collision.SetParent(collisionRoot, false);
                collision.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                collision.localScale = filter.transform.lossyScale;
                collision.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
            ConfigureFloorCollision(collisionRoot);
            var world = SpaceMapPrototypeBuilder.ConfigureWorld(scene, root.transform);
            SpaceMapPrototypeBuilder.ConfigureLighting(scene, root.transform);
            SpaceMapPrototypeBuilder.ConfigureSpawns(world, root.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_MAP_V2_OK|spawns=" + world.Spawns.Length);
        }

        private static void ConfigureFloorCollision(Transform root)
        {
            foreach (var name in new[] { "A_Floor", "B_Floor", "C_Floor", "D_Floor" })
            {
                var floor = root.Cast<Transform>().Single(item => item.name == name);
                var mesh = floor.GetComponent<MeshCollider>();
                if (mesh == null) throw new InvalidOperationException("Missing floor collider: " + name);
                var bounds = mesh.bounds;
                mesh.enabled = false;
                var slab = floor.Find("Floor edge collision") ?? new GameObject("Floor edge collision").transform;
                slab.SetParent(root, false);
                slab.SetPositionAndRotation(bounds.center, Quaternion.identity);
                slab.localScale = Vector3.one;
                var box = slab.GetComponent<BoxCollider>();
                if (box == null) box = slab.gameObject.AddComponent<BoxCollider>();
                box.size = bounds.size + new Vector3(.26f, 0f, .26f);
                slab.name = name + " edge collision";
            }
        }

        public static void FixFloorEdges()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().Single(item => item.name == "Cabin collisions").transform;
            if (root.Cast<Transform>().Any(item => item.name.EndsWith(" edge collision", StringComparison.Ordinal)))
                throw new InvalidOperationException("Floor edge collision already exists.");
            Physics.SyncTransforms();
            ConfigureFloorCollision(root);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_MAP_V2_FLOOR_EDGES_OK|count=4");
        }

        public static void RemoveRaisedFloors()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var model = scene.GetRootGameObjects().Single(item => item.name == "SpaceMap V2").transform;
            var collision = scene.GetRootGameObjects().Single(item => item.name == "Cabin collisions").transform;
            var nodes = model.GetComponentsInChildren<Transform>(true);
            foreach (var name in new[] { "A_Floor", "C_Floor", "D_Floor" })
            {
                var visual = nodes.Single(item => item.name == name);
                visual.gameObject.SetActive(false);
                var existing = collision.Cast<Transform>().Single(item => item.name == name);
                existing.gameObject.SetActive(false);
            }
            // B_Floor is the central cabin's only floor; keep it so players cannot fall out.
            foreach (var slab in collision.Cast<Transform>().Where(item => item.name.EndsWith(" edge collision", StringComparison.Ordinal)).ToArray())
                UnityEngine.Object.DestroyImmediate(slab.gameObject);
            var centralFloor = collision.Cast<Transform>().Single(item => item.name == "B_Floor");
            centralFloor.GetComponent<MeshCollider>().enabled = true;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_MAP_V2_RAISED_FLOORS_REMOVED|count=3|central_floor=kept");
        }

        public static void FixCabinWallCollisions()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var model = scene.GetRootGameObjects().Single(item => item.name == "SpaceMap V2").transform;
            var root = scene.GetRootGameObjects().Single(item => item.name == "Cabin collisions").transform;
            var nodes = model.GetComponentsInChildren<Transform>(true);
            foreach (var name in new[] { "A_Floor", "C_Floor", "D_Floor" })
            {
                nodes.Single(item => item.name == name).gameObject.SetActive(true);
                var floor = root.Cast<Transform>().Single(item => item.name == name);
                floor.gameObject.SetActive(true);
                floor.GetComponent<MeshCollider>().enabled = true;
            }
            Physics.SyncTransforms();
            var walls = root.Cast<Transform>().Where(item =>
                (item.name.StartsWith("A_Rectangular_", StringComparison.Ordinal) ||
                 item.name.StartsWith("C_Rectangular_", StringComparison.Ordinal) ||
                 item.name.StartsWith("D_Rectangular_", StringComparison.Ordinal)) &&
                (item.name.Contains("Side") || item.name.Contains("End"))).ToArray();
            if (walls.Length != 9) throw new InvalidOperationException("Expected nine cabin walls, found " + walls.Length);
            foreach (var wall in walls)
            {
                var mesh = wall.GetComponent<MeshCollider>();
                if (mesh == null || !mesh.enabled) throw new InvalidOperationException("Wall collider missing: " + wall.name);
                var bounds = mesh.bounds;
                mesh.enabled = false;
                var boxObject = new GameObject(wall.name + " solid collision").transform;
                boxObject.SetParent(root, false);
                boxObject.position = bounds.center;
                boxObject.gameObject.AddComponent<BoxCollider>().size = bounds.size;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_MAP_V2_WALL_COLLISIONS_OK|walls=" + walls.Length + "|floors=restored");
        }

        public static void AddEntrances()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "Cabin entrances"))
                throw new InvalidOperationException("Entrances already exist; refusing to overwrite them.");
            var root = scene.GetRootGameObjects().First(item => item.name == "SpaceMap V2").transform;
            var nodes = root.GetComponentsInChildren<Transform>(true);
            var center = nodes.First(item => item.name == "Cabin_B_Placement").position;
            var holder = new GameObject("Cabin entrances").transform;
            Physics.SyncTransforms();
            foreach (var label in new[] { "A", "C", "D" })
            {
                var cabin = nodes.First(item => item.name == "Cabin_" + label + "_Placement");
                var direction = Vector3.ProjectOnPlane(cabin.position - center, Vector3.up).normalized;
                var floor = Physics.Raycast(new Ray(center + Vector3.up * 3f, Vector3.down), out var hit, 4f) ? hit.point.y : .6f;
                var boundary = center + direction * 3.08f;
                boundary.y = floor;
                var entrance = GameObject.CreatePrimitive(PrimitiveType.Cube);
                entrance.name = "B to " + label;
                entrance.transform.SetParent(holder, false);
                entrance.transform.SetPositionAndRotation(boundary + Vector3.up * 1.1f, Quaternion.LookRotation(direction, Vector3.up));
                entrance.transform.localScale = new Vector3(1.4f, 2.2f, .12f);
                var transit = entrance.AddComponent<CabinDoorTransit>();
                transit.Panel = entrance.GetComponent<BoxCollider>();
                transit.InsideName = label;
                transit.OutsideName = "B";
                transit.Inside = Point(holder, label + " side", boundary + direction * 1.1f, direction);
                transit.Outside = Point(holder, "B side " + label, boundary - direction * 1.1f, -direction);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_MAP_V2_ENTRANCES_OK|count=3");
        }

        private static Transform Point(Transform parent, string name, Vector3 position, Vector3 forward)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.SetPositionAndRotation(position + Vector3.up * .03f, Quaternion.LookRotation(forward, Vector3.up));
            return point;
        }

        public static void ReplaceEntranceVisuals()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/SpaceMapV2/Models/CabinDoor.fbx");
            if (model == null) throw new InvalidOperationException("CabinDoor model is missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var entrances = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<CabinDoorTransit>(true)).ToArray();
            if (entrances.Length != 3) throw new InvalidOperationException("Expected three existing entrances.");
            foreach (var entrance in entrances)
            {
                if (entrance.transform.Find("CabinDoor visual") != null) throw new InvalidOperationException("Door visuals already exist.");
                var renderer = entrance.GetComponent<MeshRenderer>();
                if (renderer == null) throw new InvalidOperationException("Missing placeholder renderer.");
                renderer.enabled = false;
                var visual = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (visual == null) throw new InvalidOperationException("Cannot instantiate door model.");
                visual.name = "CabinDoor visual";
                // The placeholder is scaled to the opening. Place the artwork under a separate
                // scene root so that its Blender-authored scale is not multiplied by that scale.
                visual.transform.SetParent(entrance.transform.parent, true);
                var doorPosition = entrance.transform.position;
                doorPosition.y = 2.027f;
                visual.transform.SetPositionAndRotation(doorPosition,
                    entrance.transform.rotation * Quaternion.Euler(0, 90f, 0));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_MAP_V2_DOORS_OK|count=" + entrances.Length);
        }

        public static void AlignEntranceVisuals()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Cabin entrances").transform;
            var visuals = holder.Cast<Transform>().Where(item => item.name == "CabinDoor visual").ToArray();
            if (visuals.Length != 3) throw new InvalidOperationException("Expected three door visuals.");
            foreach (var visual in visuals)
            {
                var position = visual.position;
                position.y = 2.027f;
                visual.position = position;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_MAP_V2_DOOR_HEIGHT_OK|count=" + visuals.Length);
        }

        public static void PlaceToiletCapsules()
        {
            var path = "Assets/Art/SpaceMapV2/Models/ToiletCapsule.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Capsule FBX is missing.");
            if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; importer.SaveAndReimport(); }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "Toilet capsules"))
                throw new InvalidOperationException("Capsules already exist; refusing to overwrite them.");
            var holder = new GameObject("Toilet capsules").transform;
            // Coordinates match the four cabin shells. Blender's capsule opens along -Y,
            // which becomes Unity -Z; place each opening toward the center of its cabin.
            foreach (var spec in new[] {
                ("A", new Vector3(-7.4f, .8f, 1.65f), 0f),
                ("C", new Vector3(1.65f, .8f, -6.8f), 90f),
                ("D1", new Vector3(7.2f, .8f, 1.65f), 0f),
                ("D2", new Vector3(12.4f, .8f, 1.65f), 0f) })
            {
                var capsule = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
                if (capsule == null) throw new InvalidOperationException("Cannot instantiate capsule.");
                capsule.name = "Toilet capsule " + spec.Item1;
                capsule.transform.SetParent(holder, false);
                capsule.transform.SetPositionAndRotation(spec.Item2, Quaternion.Euler(0, spec.Item3, 0));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_V2_CAPSULES_OK|A=1|C=1|D=2");
        }

        public static void InspectToiletCapsules()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Toilet capsules");
            var collisionRoot = scene.GetRootGameObjects().Single(item => item.name == "Cabin collisions");
            Physics.SyncTransforms();
            var walls = collisionRoot.GetComponentsInChildren<Collider>().Where(item => item.enabled &&
                (item.name.Contains("Rectangular_Side") || item.name.Contains("Rectangular_End"))).ToArray();
            foreach (Transform capsule in holder.transform)
            {
                var renderers = capsule.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                var intersections = walls.Where(wall => wall.bounds.Intersects(bounds)).Select(wall => wall.name).ToArray();
                Debug.Log($"SPACE_CAPSULE_CHECK|{capsule.name}|bounds={bounds}|walls={string.Join(",", intersections)}");
            }
        }

        public static void ConfigureCapsuleInteractions()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Toilet capsules").transform;
            if (holder.childCount != 4) throw new InvalidOperationException("Expected four capsules.");
            foreach (Transform capsule in holder)
            {
                if (capsule.GetComponent<Door>() != null) throw new InvalidOperationException("Capsule already configured: " + capsule.name);
                PrefabUtility.UnpackPrefabInstance(capsule.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var nodes = capsule.GetComponentsInChildren<Transform>(true);
                var shell = nodes.First(item => item.name.StartsWith("Capsule_HollowShell", StringComparison.Ordinal));
                var platform = nodes.First(item => item.name.StartsWith("Interior_StandingPlatform", StringComparison.Ordinal));
                var pivot = nodes.First(item => item.name.StartsWith("Door_Hinge_Pivot", StringComparison.Ordinal));
                foreach (var part in new[] { shell, platform })
                {
                    var filter = part.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) throw new InvalidOperationException("Missing capsule mesh: " + part.name);
                    part.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                }
                // Blender authored the door 100 degrees open. Close it around the world vertical
                // before introducing a Unity-aligned pivot for the existing Door component.
                pivot.rotation = Quaternion.AngleAxis(100f, Vector3.up) * pivot.rotation;
                var hinge = new GameObject("Capsule door hinge").transform;
                hinge.SetParent(capsule, false);
                hinge.SetPositionAndRotation(pivot.position, capsule.rotation);
                pivot.SetParent(hinge, true);
                var renderers = pivot.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) throw new InvalidOperationException("Capsule door has no visible mesh.");
                var bounds = new Bounds();
                var first = true;
                foreach (var renderer in renderers)
                for (var i = 0; i < 8; i++)
                {
                    var b = renderer.bounds;
                    var p = hinge.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                    if (first) { bounds = new Bounds(p, Vector3.zero); first = false; } else bounds.Encapsulate(p);
                }
                var panel = hinge.gameObject.AddComponent<BoxCollider>();
                panel.center = bounds.center;
                panel.size = Vector3.Max(bounds.size, Vector3.one * .02f);
                var door = capsule.gameObject.AddComponent<Door>();
                door.Leaf = hinge;
                door.Panel = panel;
                door.OpenAngle = 100f;
                door.InitiallyOpen = false;
                door.SolidWhenOpen = true;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_V2_CAPSULE_INTERACTIONS_OK|count=4");
        }

        public static void FixCapsuleDoorDirectionAndCollision()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Toilet capsules");
            var doors = holder.GetComponentsInChildren<Door>(true);
            if (doors.Length != 4) throw new InvalidOperationException("Expected four capsule doors.");
            foreach (var door in doors)
            {
                door.OpenAngle = 100f;
                door.SolidWhenOpen = true;
                EditorUtility.SetDirty(door);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_CAPSULE_DOORS_SOLID_OK|count=" + doors.Length);
        }

        public static void AlignCapsuleClosedDoors()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Toilet capsules");
            var doors = holder.GetComponentsInChildren<Door>(true);
            if (doors.Length != 4) throw new InvalidOperationException("Expected four capsule doors.");
            foreach (var door in doors)
            {
                var nodes = door.GetComponentsInChildren<Transform>(true);
                var shell = nodes.Single(item => item.name.StartsWith("Capsule_HollowShell", StringComparison.Ordinal));
                var pivot = nodes.Single(item => item.name.StartsWith("Door_Hinge_Pivot", StringComparison.Ordinal));
                var leaf = nodes.Single(item => item.name.StartsWith("Capsule_Door_Leaf", StringComparison.Ordinal));
                var hinge = door.Leaf;
                var from = Vector3.ProjectOnPlane(leaf.position - pivot.position, Vector3.up);
                var to = Vector3.ProjectOnPlane(shell.position - pivot.position, Vector3.up);
                if (from.sqrMagnitude < .001f || to.sqrMagnitude < .001f) throw new InvalidOperationException("Cannot calculate closed door: " + door.name);
                pivot.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(from, to, Vector3.up), Vector3.up) * pivot.rotation;
                var renderers = pivot.GetComponentsInChildren<Renderer>();
                var bounds = new Bounds(); var first = true;
                foreach (var renderer in renderers)
                for (var i = 0; i < 8; i++)
                {
                    var b = renderer.bounds;
                    var point = hinge.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
                }
                door.Panel.center = bounds.center;
                door.Panel.size = Vector3.Max(bounds.size, Vector3.one * .02f);
                door.OpenAngle = -65f;
                door.SolidWhenOpen = true;
                EditorUtility.SetDirty(door);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_CAPSULE_CLOSED_ALIGNED|count=" + doors.Length);
        }

        public static void OpenCapsuleDoorsOutward()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Toilet capsules");
            var doors = holder.GetComponentsInChildren<Door>(true);
            if (doors.Length != 4) throw new InvalidOperationException("Expected four capsule doors.");
            foreach (var door in doors) { door.OpenAngle = 65f; EditorUtility.SetDirty(door); }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_CAPSULE_OUTWARD_OK|count=" + doors.Length);
        }

        public static void PlaceHandrails()
        {
            var path = "Assets/Art/SpaceMapV2/Models/Handrail.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Handrail FBX is missing.");
            if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; importer.SaveAndReimport(); }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "Handrails preview"))
                throw new InvalidOperationException("Handrails already exist; refusing to overwrite them.");
            var holder = new GameObject("Handrails preview").transform;
            // The imported rail faces local -Z. Its mount sits on the wall and the rail protrudes inward.
            foreach (var entry in new[] {
                ("near A", new Vector3(-3.18f, 2f, 1.8f), -90f),
                ("near D", new Vector3(3.18f, 2f, 1.8f), 90f),
                ("near C", new Vector3(1.8f, 2f, -3.18f), 180f),
                ("north wall", new Vector3(0f, 2f, 3.18f), 0f) })
            {
                var rail = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (rail == null) throw new InvalidOperationException("Could not instantiate handrail.");
                rail.name = "Handrail " + entry.Item1;
                rail.transform.SetParent(holder, false);
                rail.transform.SetPositionAndRotation(entry.Item2, Quaternion.Euler(0, entry.Item3, 0));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_HANDRAILS_OK|count=4");
        }

        public static void ArrangeHandrails()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/SpaceMapV2/Models/Handrail.fbx");
            if (model == null) throw new InvalidOperationException("Handrail FBX is missing.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Handrails preview").transform;
            var original = holder.Cast<Transform>().ToArray();
            if (original.Length != 4 || original.Any(item => !item.name.StartsWith("Handrail ", StringComparison.Ordinal)))
                throw new InvalidOperationException("Handrail layout changed; refusing to overwrite it.");
            var layout = new[] {
                ("B A left", new Vector3(-3.18f, 2f, -2.15f), -90f),
                ("B A right", new Vector3(-3.18f, 2f, 2.15f), -90f),
                ("B D left", new Vector3(3.18f, 2f, -2.15f), 90f),
                ("B D right", new Vector3(3.18f, 2f, 2.15f), 90f),
                ("B C left", new Vector3(-2.15f, 2f, -3.18f), 180f),
                ("B C right", new Vector3(2.15f, 2f, -3.18f), 180f),
                ("B north left", new Vector3(-1.55f, 2f, 3.18f), 0f),
                ("B north right", new Vector3(1.55f, 2f, 3.18f), 0f),
                ("A wall 1", new Vector3(-8.8f, 2f, -3.06f), 180f),
                ("A wall 2", new Vector3(-6f, 2f, -3.06f), 180f),
                ("C wall 1", new Vector3(-3.06f, 2f, -8f), -90f),
                ("C wall 2", new Vector3(-3.06f, 2f, -5.6f), -90f),
                ("D wall 1", new Vector3(7.2f, 2f, -3.06f), 180f),
                ("D wall 2", new Vector3(12.4f, 2f, -3.06f), 180f) };
            for (var i = 0; i < layout.Length; i++)
            {
                var item = layout[i];
                var rail = i < original.Length ? original[i].gameObject : PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (rail == null) throw new InvalidOperationException("Could not instantiate handrail.");
                rail.name = "Handrail " + item.Item1;
                rail.transform.SetParent(holder, false);
                rail.transform.SetPositionAndRotation(item.Item2, Quaternion.Euler(0, item.Item3, 0));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_HANDRAILS_ARRANGED|B=8|A=2|C=2|D=2");
        }

        public static void AdjustDoorHandrails()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Handrails preview").transform;
            foreach (var name in new[] { "B A left", "B A right", "B D left", "B D right", "B C left", "B C right" })
            {
                var rail = holder.Find("Handrail " + name);
                if (rail == null) throw new InvalidOperationException("Missing handrail: " + name);
                var position = rail.position;
                if (name.StartsWith("B C", StringComparison.Ordinal)) position.x = Mathf.Sign(position.x) * 2.15f;
                else position.z = Mathf.Sign(position.z) * 2.15f;
                rail.position = position;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_DOOR_HANDRAILS_ADJUSTED|count=6|door_gap_approx=0.27m");
        }

        public static void AddHandrailPrototype()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Handrails preview").transform;
            var rail = holder.Find("Handrail B north left");
            if (rail == null || rail.Find("Handrail interaction") != null) throw new InvalidOperationException("Handrail missing or prototype already exists.");
            var renderers = rail.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            var target = new GameObject("Handrail interaction").transform;
            target.SetParent(holder, false);
            target.position = bounds.center;
            var panel = target.gameObject.AddComponent<BoxCollider>();
            panel.size = Vector3.Max(bounds.size, new Vector3(.2f, .2f, .2f));
            panel.isTrigger = true;
            target.gameObject.AddComponent<SpaceHandrail>().Panel = panel;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_HANDRAIL_PROTOTYPE_OK");
        }

        public static void AddAllHandrailInteractions()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Handrails preview").transform;
            var rails = holder.Cast<Transform>().Where(item => item.name.StartsWith("Handrail ", StringComparison.Ordinal) &&
                item.GetComponentsInChildren<Renderer>().Length > 0).ToArray();
            var existing = holder.GetComponentsInChildren<SpaceHandrail>(true);
            if (rails.Length != 14 || existing.Length != 1) throw new InvalidOperationException("Expected 14 rails and one existing prototype.");
            var prototype = existing[0];
            foreach (var rail in rails)
            {
                var renderers = rail.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                if (Vector3.Distance(prototype.Panel.bounds.center, bounds.center) < .05f) continue;
                var target = new GameObject("Interaction " + rail.name).transform;
                target.SetParent(holder, false);
                target.position = bounds.center;
                var panel = target.gameObject.AddComponent<BoxCollider>();
                panel.size = Vector3.Max(bounds.size, new Vector3(.2f, .2f, .2f));
                panel.isTrigger = true;
                target.gameObject.AddComponent<SpaceHandrail>().Panel = panel;
            }
            if (holder.GetComponentsInChildren<SpaceHandrail>(true).Length != rails.Length)
                throw new InvalidOperationException("Handrail interaction count mismatch.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_HANDRAILS_ALL_OK|count=" + rails.Length);
        }

        public static void AddHandrailSolidCollisions()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Handrails preview");
            var rails = holder.GetComponentsInChildren<SpaceHandrail>(true);
            if (rails.Length != 14) throw new InvalidOperationException("Expected 14 handrail interactions.");
            foreach (var rail in rails)
            {
                if (rail.transform.Find("Handrail solid collision") != null) throw new InvalidOperationException("Collision already exists: " + rail.name);
                var solid = new GameObject("Handrail solid collision").transform;
                solid.SetParent(rail.transform, false);
                var box = solid.gameObject.AddComponent<BoxCollider>();
                box.center = rail.Panel.center;
                box.size = rail.Panel.size;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_HANDRAIL_SOLID_OK|count=" + rails.Length);
        }

        public static void AddDamageWallPreview()
        {
            const string path = "Assets/Art/SpaceMapV2/Models/Cabin_C_DamageParts.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Damage parts FBX is missing.");
            if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; importer.SaveAndReimport(); }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "C wall damage preview")) throw new InvalidOperationException("Damage preview already exists.");
            var model = scene.GetRootGameObjects().Single(item => item.name == "SpaceMap V2");
            var oldWall = model.GetComponentsInChildren<Transform>(true).Single(item => item.name == "C_Rectangular_Side.001");
            var collisionRoot = scene.GetRootGameObjects().Single(item => item.name == "Cabin collisions");
            var oldCollision = collisionRoot.GetComponentsInChildren<Transform>(true).Single(item => item.name == "C_Rectangular_Side.001 solid collision");
            var oldMesh = collisionRoot.GetComponentsInChildren<Transform>(true).Single(item => item.name == "C_Rectangular_Side.001");
            oldWall.gameObject.SetActive(false); oldCollision.gameObject.SetActive(false); oldMesh.gameObject.SetActive(false);
            var parts = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene) as GameObject;
            if (parts == null) throw new InvalidOperationException("Cannot instantiate damage parts.");
            parts.name = "C wall damage preview";
            PrefabUtility.UnpackPrefabInstance(parts, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var nodes = parts.GetComponentsInChildren<Transform>(true);
            foreach (var name in new[] { "C_WallSide", "C_WallSide.001", "C_WallBelow", "C_WallAbove", "C_Repair_Intact", "C_Repair_Broken" })
            {
                var part = nodes.Single(item => item.name == name);
                var mesh = part.GetComponent<MeshFilter>();
                if (mesh == null || mesh.sharedMesh == null) throw new InvalidOperationException("Missing damage mesh " + name);
                var collider = part.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh.sharedMesh;
            }
            var preview = parts.AddComponent<SpaceWallDamagePreview>();
            preview.Intact = nodes.Single(item => item.name == "C_Repair_Intact").gameObject;
            preview.Broken = nodes.Single(item => item.name == "C_Repair_Broken").gameObject;
            preview.SetBroken(false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_DAMAGE_PREVIEW_OK|cabin=C|points=1");
        }

        public static void RebuildHighDamagePreview()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var old = scene.GetRootGameObjects().Single(item => item.name == "C wall damage preview");
            if (scene.GetRootGameObjects().Any(item => item.name == "C high wall preview"))
                throw new InvalidOperationException("High wall preview already exists.");
            var original = scene.GetRootGameObjects().Single(item => item.name == "SpaceMap V2")
                .GetComponentsInChildren<Transform>(true).Single(item => item.name == "C_Rectangular_Side.001");
            var sourceRenderer = original.GetComponent<Renderer>();
            if (sourceRenderer == null) throw new InvalidOperationException("Original wall material missing.");
            old.SetActive(false);
            var root = new GameObject("C high wall preview");
            var material = sourceRenderer.sharedMaterial;
            void Block(Transform parent, string name, Vector3 center, Vector3 size)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = name;
                block.transform.SetParent(parent, false);
                block.transform.SetPositionAndRotation(center, Quaternion.identity);
                block.transform.localScale = size;
                block.GetComponent<Renderer>().sharedMaterial = material;
            }
            const float x = -3.14f, z = -6.8f, holeY = 3.55f;
            // Wall is 7.2 m long and 6.4 m high. The replaceable patch is 1.2 x 1.0 m.
            Block(root.transform, "Wall before patch", new Vector3(x, 3.2f, z - 2.1f), new Vector3(.12f, 6.4f, 3f));
            Block(root.transform, "Wall after patch", new Vector3(x, 3.2f, z + 2.1f), new Vector3(.12f, 6.4f, 3f));
            Block(root.transform, "Wall below patch", new Vector3(x, (holeY - .5f) / 2f, z), new Vector3(.12f, holeY - .5f, 1.2f));
            Block(root.transform, "Wall above patch", new Vector3(x, (holeY + .5f + 6.4f) / 2f, z), new Vector3(.12f, 6.4f - holeY - .5f, 1.2f));
            var intact = new GameObject("Intact patch"); intact.transform.SetParent(root.transform, false);
            Block(intact.transform, "Solid patch", new Vector3(x, holeY, z), new Vector3(.12f, 1f, 1.2f));
            var broken = new GameObject("Broken patch"); broken.transform.SetParent(root.transform, false);
            // A visible through-hole (0.65 x 0.5 m), sized to be comparable to the repair plate.
            Block(broken.transform, "Hole left edge", new Vector3(x, holeY, z - .46f), new Vector3(.12f, 1f, .28f));
            Block(broken.transform, "Hole right edge", new Vector3(x, holeY, z + .46f), new Vector3(.12f, 1f, .28f));
            Block(broken.transform, "Hole lower edge", new Vector3(x, holeY - .375f, z), new Vector3(.12f, .25f, .65f));
            Block(broken.transform, "Hole upper edge", new Vector3(x, holeY + .375f, z), new Vector3(.12f, .25f, .65f));
            var preview = root.AddComponent<SpaceWallDamagePreview>();
            preview.Intact = intact; preview.Broken = broken; preview.SetBroken(false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_HIGH_WALL_OK|hole_y=3.55|hole=.65x.5");
        }

        public static void MakeIrregularDamagePreview()
        {
            const string meshPath = "Assets/Art/SpaceMapV2/Models/C_WallDamageJagged.asset";
            const string materialPath = "Assets/Art/SpaceMapV2/Models/C_WallCrack.mat";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null || AssetDatabase.LoadAssetAtPath<Material>(materialPath) != null)
                throw new InvalidOperationException("Damage assets already exist; refusing to overwrite them.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().Single(item => item.name == "C high wall preview");
            var preview = root.GetComponent<SpaceWallDamagePreview>();
            if (preview == null || preview.Broken == null) throw new InvalidOperationException("Damage preview missing.");
            var oldPieces = preview.Broken.transform.Cast<Transform>().ToArray();
            if (oldPieces.Length != 4) throw new InvalidOperationException("Unexpected damage preview geometry.");
            var wallMaterial = oldPieces[0].GetComponent<Renderer>().sharedMaterial;
            foreach (var part in oldPieces) part.gameObject.SetActive(false);
            // Counter-clockwise rings in the wall's local z/y plane: a rectangular patch
            // surrounding a smaller jagged through-hole. The surface is extruded through the wall.
            var outer = new[] { new Vector2(-.6f,-.5f), new Vector2(0,-.5f), new Vector2(.6f,-.5f), new Vector2(.6f,0), new Vector2(.6f,.5f), new Vector2(0,.5f), new Vector2(-.6f,.5f), new Vector2(-.6f,0) };
            var inner = new[] { new Vector2(-.22f,-.24f), new Vector2(.04f,-.16f), new Vector2(.30f,-.23f), new Vector2(.24f,.03f), new Vector2(.29f,.22f), new Vector2(-.04f,.15f), new Vector2(-.27f,.25f), new Vector2(-.22f,.02f) };
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var start = vertices.Count; vertices.AddRange(new[] { a, b, c, d });
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3,
                    start + 2, start + 1, start, start + 3, start + 2, start });
            }
            Vector3 Point(float x, Vector2 v) => new Vector3(x, v.y, v.x);
            for (int i = 0; i < outer.Length; i++)
            {
                int next = (i + 1) % outer.Length;
                Quad(Point(.06f, outer[i]), Point(.06f, outer[next]), Point(.06f, inner[next]), Point(.06f, inner[i]));
                Quad(Point(-.06f, outer[i]), Point(-.06f, inner[i]), Point(-.06f, inner[next]), Point(-.06f, outer[next]));
                Quad(Point(-.06f, inner[i]), Point(.06f, inner[i]), Point(.06f, inner[next]), Point(-.06f, inner[next]));
            }
            var mesh = new Mesh { name = "C jagged damage patch" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, meshPath);
            var jagged = new GameObject("Jagged through hole", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            jagged.transform.SetParent(preview.Broken.transform, false);
            jagged.transform.position = new Vector3(-3.14f, 3.55f, -6.8f);
            jagged.GetComponent<MeshFilter>().sharedMesh = mesh;
            jagged.GetComponent<MeshRenderer>().sharedMaterial = wallMaterial;
            jagged.GetComponent<MeshCollider>().sharedMesh = mesh;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) throw new InvalidOperationException("No shader for cracks.");
            var crackMaterial = new Material(shader) { name = "C wall crack", color = new Color(.07f, .08f, .1f) };
            AssetDatabase.CreateAsset(crackMaterial, materialPath);
            void Crack(Vector2 a, Vector2 b)
            {
                var start = new Vector3(-3.074f, 3.55f + a.y, -6.8f + a.x);
                var end = new Vector3(-3.074f, 3.55f + b.y, -6.8f + b.x);
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = "Crack";
                line.transform.SetParent(preview.Broken.transform, false);
                line.transform.position = (start + end) * .5f;
                line.transform.rotation = Quaternion.FromToRotation(Vector3.up, end - start);
                line.transform.localScale = new Vector3(.006f, (end - start).magnitude, .012f);
                line.GetComponent<Renderer>().sharedMaterial = crackMaterial;
                UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());
            }
            Crack(new Vector2(-.27f,.25f), new Vector2(-.38f,.36f));
            Crack(new Vector2(-.38f,.36f), new Vector2(-.42f,.44f));
            Crack(new Vector2(.29f,.22f), new Vector2(.42f,.31f));
            Crack(new Vector2(.42f,.31f), new Vector2(.48f,.43f));
            Crack(new Vector2(.30f,-.23f), new Vector2(.43f,-.34f));
            Crack(new Vector2(-.22f,-.24f), new Vector2(-.35f,-.38f));
            preview.SetBroken(false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_V2_JAGGED_WALL_OK|cracks=6");
        }

        public static void AddADWallDamagePreviews()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var source = roots.Single(item => item.name == "C high wall preview");
            if (roots.Any(item => item.name == "A high wall preview" || item.name == "D high wall preview"))
                throw new InvalidOperationException("A or D wall preview already exists.");
            var original = roots.Single(item => item.name == "SpaceMap V2").GetComponentsInChildren<Transform>(true);
            var collisions = roots.Single(item => item.name == "Cabin collisions").GetComponentsInChildren<Transform>(true);
            foreach (var spec in new[] {
                ("A", "A_Rectangular_Side", -11.6f, -3.2f, -7.4f),
                ("D", "D_Rectangular_Side.001", 3.2f, 15.8f, 5.4f) })
            {
                var wall = original.Single(item => item.name == spec.Item2);
                var collider = collisions.Single(item => item.name == spec.Item2 + " solid collision");
                var mesh = collisions.Single(item => item.name == spec.Item2);
                wall.gameObject.SetActive(false); collider.gameObject.SetActive(false); mesh.gameObject.SetActive(false);
                var copy = UnityEngine.Object.Instantiate(source, scene) as GameObject;
                if (copy == null) throw new InvalidOperationException("Cannot copy wall preview.");
                copy.name = spec.Item1 + " high wall preview";
                var rotation = Quaternion.Euler(0, -90, 0);
                var sourceCenter = new Vector3(-3.14f, 0f, -6.8f);
                var targetCenter = new Vector3(spec.Item5, 0f, -3.14f);
                copy.transform.SetPositionAndRotation(targetCenter - rotation * sourceCenter, rotation);
                var before = copy.transform.Find("Wall before patch");
                var after = copy.transform.Find("Wall after patch");
                float leftSize = (spec.Item5 - .6f) - spec.Item3;
                float rightSize = spec.Item4 - (spec.Item5 + .6f);
                if (before == null || after == null || leftSize <= 0 || rightSize <= 0)
                    throw new InvalidOperationException("Invalid wall segments in " + spec.Item1);
                before.position = new Vector3(spec.Item3 + leftSize * .5f, 3.2f, -3.14f);
                after.position = new Vector3(spec.Item5 + .6f + rightSize * .5f, 3.2f, -3.14f);
                before.localScale = new Vector3(.12f, 6.4f, leftSize);
                after.localScale = new Vector3(.12f, 6.4f, rightSize);
                copy.GetComponent<SpaceWallDamagePreview>().SetBroken(false);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_AD_DAMAGE_PREVIEWS_OK|A=1|C=1|D=1");
        }

        public static void AddCWallRepairPrototype()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var wall = roots.Single(item => item.name == "C high wall preview");
            var preview = wall.GetComponent<SpaceWallDamagePreview>();
            if (preview == null || wall.GetComponent<SpaceWallRepair>() != null) throw new InvalidOperationException("C wall missing or already configured.");
            var items = roots.SelectMany(item => item.GetComponentsInChildren<SpaceRepairItem>(true)).ToArray();
            var plate = items.Single(item => item.name == "Steel plate");
            var hammer = items.Single(item => item.name == "Hammer");
            var area = new GameObject("Wall repair target"); area.transform.SetParent(wall.transform, false);
            area.transform.position = new Vector3(-3.02f, 3.55f, -6.8f);
            var box = area.AddComponent<BoxCollider>(); box.size = new Vector3(.18f, .8f, 1f); box.isTrigger = true;
            var patch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            patch.name = "Installed steel patch"; patch.transform.SetParent(wall.transform, false);
            patch.transform.position = new Vector3(-3.065f, 3.55f, -6.8f);
            patch.transform.localScale = new Vector3(.025f, .67f, .98f);
            var plateRenderer = plate.GetComponentInChildren<Renderer>(true);
            if (plateRenderer != null) patch.GetComponent<Renderer>().sharedMaterial = plateRenderer.sharedMaterial;
            UnityEngine.Object.DestroyImmediate(patch.GetComponent<Collider>());
            patch.SetActive(false);
            var repair = wall.AddComponent<SpaceWallRepair>();
            repair.Preview = preview; repair.Hammer = hammer; repair.Plate = plate; repair.HitArea = box; repair.InstalledPatch = patch;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_C_WALL_REPAIR_OK|hold=3|radius=1.5");
        }

        public static void ExpandWallRepairs()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var source = roots.Single(item => item.name == "C high wall preview").GetComponent<SpaceWallRepair>();
            if (source == null) throw new InvalidOperationException("C wall repair is missing.");
            foreach (var cabin in new[] { "A", "D" })
            {
                var wall = roots.Single(item => item.name == cabin + " high wall preview");
                if (wall.GetComponent<SpaceWallRepair>() != null) throw new InvalidOperationException(cabin + " repair already exists.");
                var area = UnityEngine.Object.Instantiate(source.HitArea.gameObject, wall.transform, false);
                area.name = "Wall repair target";
                var patch = UnityEngine.Object.Instantiate(source.InstalledPatch, wall.transform, false);
                patch.name = "Installed steel patch";
                patch.SetActive(false);
                var repair = wall.AddComponent<SpaceWallRepair>();
                repair.Preview = wall.GetComponent<SpaceWallDamagePreview>();
                repair.Hammer = source.Hammer; repair.Plate = source.Plate;
                repair.HitArea = area.GetComponent<Collider>(); repair.InstalledPatch = patch;
                repair.PlateRadius = source.PlateRadius;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_WALL_REPAIRS_EXPANDED|count=3");
        }

        public static void PlaceEmergencyShelter()
        {
            const string path = "Assets/Art/SpaceMapV2/Models/EmergencyShelter.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Shelter FBX is missing.");
            if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; importer.SaveAndReimport(); }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "Emergency shelter"))
                throw new InvalidOperationException("Emergency shelter already exists.");
            var shelter = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene) as GameObject;
            if (shelter == null) throw new InvalidOperationException("Could not instantiate shelter.");
            shelter.name = "Emergency shelter";
            shelter.transform.SetPositionAndRotation(new Vector3(0f, 1f, 1.45f), Quaternion.identity);
            PrefabUtility.UnpackPrefabInstance(shelter, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var nodes = shelter.GetComponentsInChildren<Transform>(true);
            var pivot = nodes.Single(item => item.name == "Door_Hinge_Pivot");
            var leaf = nodes.Single(item => item.name == "Door_Leaf");
            foreach (var filter in shelter.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.transform.IsChildOf(pivot) || filter.sharedMesh == null || filter.name.StartsWith("Front_Accent", StringComparison.Ordinal)) continue;
                var box = filter.gameObject.AddComponent<BoxCollider>();
                box.center = filter.sharedMesh.bounds.center;
                box.size = filter.sharedMesh.bounds.size;
            }
            var current = Vector3.ProjectOnPlane(leaf.position - pivot.position, Vector3.up);
            var closed = shelter.transform.right;
            pivot.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(current, closed, Vector3.up), Vector3.up) * pivot.rotation;
            var hinge = new GameObject("Shelter door hinge").transform;
            hinge.SetParent(shelter.transform, false);
            hinge.SetPositionAndRotation(pivot.position, shelter.transform.rotation);
            pivot.SetParent(hinge, true);
            var renderers = pivot.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("Shelter door mesh is missing.");
            var b = new Bounds(); var first = true;
            foreach (var renderer in renderers)
            for (int i = 0; i < 8; i++)
            {
                var w = renderer.bounds;
                var point = hinge.InverseTransformPoint(new Vector3((i & 1) == 0 ? w.min.x : w.max.x, (i & 2) == 0 ? w.min.y : w.max.y, (i & 4) == 0 ? w.min.z : w.max.z));
                if (first) { b = new Bounds(point, Vector3.zero); first = false; } else b.Encapsulate(point);
            }
            var panel = hinge.gameObject.AddComponent<BoxCollider>();
            panel.center = b.center; panel.size = Vector3.Max(b.size, Vector3.one * .02f);
            var door = shelter.AddComponent<Door>();
            door.Leaf = hinge; door.Panel = panel; door.OpenAngle = 90f; door.SolidWhenOpen = true;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_SHELTER_OK");
        }

        public static void AdjustShelterDoor()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            var door = shelter.GetComponent<Door>();
            if (door == null) throw new InvalidOperationException("Shelter door missing.");
            door.OpenAngle = -90f;
            var frameTop = shelter.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Door_Frame_Top");
            // Decorative trim sits a few centimetres lower than the actual header and catches
            // the standing character's capsule. The structural header still blocks passage above it.
            var trimCollider = frameTop.GetComponent<BoxCollider>();
            if (trimCollider != null) trimCollider.enabled = false;
            var header = shelter.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Door_Header");
            var headerCollider = header.GetComponent<BoxCollider>();
            if (headerCollider != null) headerCollider.enabled = false;
            EditorUtility.SetDirty(door);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_SHELTER_DOOR_ADJUSTED");
        }

        public static void FloatShelterAndOpenOutward()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            var door = shelter.GetComponent<Door>();
            if (door == null) throw new InvalidOperationException("Shelter door missing.");
            shelter.transform.position = new Vector3(0f, 1f, 1.45f);
            door.OpenAngle = 90f;
            EditorUtility.SetDirty(door);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_SHELTER_FLOAT_OK|height=1|z=1.45|angle=90");
        }

        public static void CenterShelterNearCeiling()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            if (shelter.GetComponent<Door>() == null) throw new InvalidOperationException("Shelter door missing.");
            // Cabin ceiling is 6.4 m high; the shelter is 2.7 m high.
            shelter.transform.position = new Vector3(0f, 2.7f, 0f);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_SHELTER_CENTER_OK|bottom=2.7|top_gap=1");
        }

        public static void PlaceShelterNearEmptyWallAndCeiling()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shelter = scene.GetRootGameObjects().Single(item => item.name == "Emergency shelter");
            if (shelter.GetComponent<Door>() == null) throw new InvalidOperationException("Shelter door missing.");
            // B cabin north inner wall is z=3.14 and ceiling begins at y=6.28.
            // Shelter back extends 1.15 m in +z, top extends 2.7 m above its origin.
            shelter.transform.SetPositionAndRotation(new Vector3(0f, 3.38f, 1.84f), Quaternion.identity);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_SHELTER_WALL_CEILING_OK|wall_gap=.15|ceiling_gap=.20");
        }

        public static void PlaceEngineeringProps()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "Engineering props preview"))
                throw new InvalidOperationException("Engineering props already exist; refusing to overwrite.");
            var holder = new GameObject("Engineering props preview").transform;
            foreach (var item in new[] {
                ("Tool cabinet", "ToolCabinet", new Vector3(9.8f, .8f, -3.0f), 180f),
                ("Hammer and plate", "Tools", new Vector3(9.15f, 1.3f, -2.35f), 0f) })
            {
                var path = "Assets/Art/SpaceMapV2/Models/" + item.Item2 + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new InvalidOperationException("Missing model: " + path);
                if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; importer.SaveAndReimport(); }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (instance == null) throw new InvalidOperationException("Cannot instantiate " + path);
                instance.name = item.Item1;
                instance.transform.SetParent(holder, false);
                instance.transform.SetPositionAndRotation(item.Item3, Quaternion.Euler(0, item.Item4, 0));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_V2_ENGINEERING_PROPS_OK|cabinet=1|hammer=1|plate=1");
        }

        public static void PlaceCabinFurniture()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            if (roots.Any(item => item.name == "Cabin furniture preview")) throw new InvalidOperationException("Furniture preview already exists.");
            var capsules = roots.Single(item => item.name == "Toilet capsules").transform;
            var replaced = capsules.Find("Toilet capsule D2");
            if (replaced == null || !replaced.gameObject.activeSelf) throw new InvalidOperationException("Expected active D2 capsule.");
            var holder = new GameObject("Cabin furniture preview").transform;
            foreach (var spec in new[] {
                ("D bed", "Bed", new Vector3(12.4f, .8f, 2.5f), 0f),
                ("A mirror", "Mirror", new Vector3(-10f, 4.35f, -3.06f), 180f),
                ("C mirror", "Mirror", new Vector3(-3.06f, 4.35f, -9.2f), -90f),
                ("D mirror", "Mirror", new Vector3(14.6f, 4.35f, -3.06f), 180f),
                ("B desk left", "Desk", new Vector3(-1.05f, .18f, 2.65f), 0f),
                ("B desk right", "Desk", new Vector3(1.05f, .18f, 2.65f), 0f),
                ("B chair left", "Chair", new Vector3(-1.05f, .18f, 1.65f), 180f),
                ("B chair right", "Chair", new Vector3(1.05f, .18f, 1.65f), 180f) })
            {
                var path = "Assets/Art/SpaceMapV2/Models/" + spec.Item2 + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new InvalidOperationException("Missing furniture model " + path);
                if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; importer.SaveAndReimport(); }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (instance == null) throw new InvalidOperationException("Cannot instantiate " + path);
                instance.name = spec.Item1;
                instance.transform.SetParent(holder, false);
                instance.transform.SetPositionAndRotation(spec.Item3, Quaternion.Euler(0, spec.Item4, 0));
            }
            // Keep the removed capsule recoverable in the scene, including its door and colliders.
            replaced.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_V2_FURNITURE_OK|bed=1|mirrors=3|desks=2|chairs=2|D_capsules=1");
        }

        public static void ExpandCabinMirrors()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Cabin furniture preview").transform;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/SpaceMapV2/Models/Mirror.fbx");
            if (model == null) throw new InvalidOperationException("Mirror model missing.");
            foreach (var spec in new[] {
                ("A", new Vector3(-4.8f, 3.91f, -3.06f), 180f),
                ("C", new Vector3(-3.06f, 3.91f, -4.8f), -90f),
                ("D", new Vector3(10.9f, 3.91f, -3.06f), 180f) })
            {
                var existing = holder.Find(spec.Item1 + " mirror");
                if (existing == null || holder.Find(spec.Item1 + " mirror 2") != null)
                    throw new InvalidOperationException("Unexpected mirror layout in " + spec.Item1);
                var bounds = existing.GetComponentsInChildren<Renderer>().Select(r => r.bounds).ToArray();
                var center = bounds[0]; foreach (var b in bounds.Skip(1)) center.Encapsulate(b);
                existing.localScale *= 2f;
                var enlarged = existing.GetComponentsInChildren<Renderer>().Select(r => r.bounds).ToArray();
                var newBounds = enlarged[0]; foreach (var b in enlarged.Skip(1)) newBounds.Encapsulate(b);
                existing.position += Vector3.up * (center.center.y - newBounds.center.y);
                var added = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (added == null) throw new InvalidOperationException("Cannot instantiate mirror.");
                added.name = spec.Item1 + " mirror 2";
                added.transform.SetParent(holder, false);
                added.transform.SetPositionAndRotation(spec.Item2, Quaternion.Euler(0, spec.Item3, 0));
                added.transform.localScale = Vector3.one * 2f;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_V2_MIRRORS_EXPANDED|count=6|scale=2");
        }

        public static void AddCMirrorReflectionPrototype()
        {
            const string meshPath = "Assets/Art/SpaceMapV2/Models/ReflectionQuad.asset";
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "C mirror reflection prototype"))
                throw new InvalidOperationException("C mirror prototype already exists.");
            var furniture = scene.GetRootGameObjects().Single(item => item.name == "Cabin furniture preview").transform;
            var frame = furniture.Find("C mirror");
            if (frame == null) throw new InvalidOperationException("C mirror missing.");
            var glass = frame.GetComponentsInChildren<Renderer>(true).Single(item => item.name == "Mirror_Surface");
            var world = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Map.Playground>(true)).Single();
            if (world.Camera == null || world.Camera.Output == null) throw new InvalidOperationException("Viewer camera missing.");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/DressingRoom/Mirror.mat");
            var texture = AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/Materials/DressingRoom/Mirror.renderTexture");
            if (material == null || texture == null) throw new InvalidOperationException("Existing mirror assets missing.");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Space mirror reflection quad" };
                mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
                mesh.uv = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1) };
                mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            var holder = new GameObject("C mirror reflection prototype");
            var plane = new GameObject("Reflection surface", typeof(MeshFilter), typeof(MeshRenderer));
            plane.transform.SetParent(holder.transform, false);
            var bounds = glass.bounds;
            var normal = -frame.forward;
            var right = frame.right;
            float width = 2f * (Mathf.Abs(right.x) * bounds.extents.x + Mathf.Abs(right.y) * bounds.extents.y + Mathf.Abs(right.z) * bounds.extents.z);
            plane.transform.SetPositionAndRotation(bounds.center + normal * .01f, frame.rotation);
            plane.transform.localScale = new Vector3(width, bounds.size.y, 1f);
            plane.GetComponent<MeshFilter>().sharedMesh = mesh;
            var surface = plane.GetComponent<MeshRenderer>();
            surface.sharedMaterial = material;
            surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.receiveShadows = false;
            glass.enabled = false;
            var reflection = new GameObject("Reflection camera").AddComponent<UnityEngine.Camera>();
            reflection.transform.SetParent(holder.transform, false);
            reflection.enabled = false; reflection.targetTexture = texture; reflection.allowHDR = false;
            var mirror = holder.AddComponent<PlanarMirror>();
            mirror.ViewerCamera = world.Camera.Output; mirror.ReflectionCamera = reflection; mirror.Surface = surface; mirror.Size = Vector2.one;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log($"SPACE_V2_MIRROR_OK|width={width:F2}|height={bounds.size.y:F2}|normal={normal}");
        }

        public static void RoundCMirrorReflection()
        {
            const string meshPath = "Assets/Art/SpaceMapV2/Models/ReflectionRounded.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) throw new InvalidOperationException("Rounded mirror mesh already exists.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var frame = scene.GetRootGameObjects().Single(item => item.name == "Cabin furniture preview").transform.Find("C mirror");
            var glass = frame.GetComponentsInChildren<MeshFilter>(true).Single(item => item.name == "Mirror_Surface");
            var mirror = scene.GetRootGameObjects().Single(item => item.name == "C mirror reflection prototype").GetComponent<PlanarMirror>();
            var plane = mirror.Surface.transform;
            var source = glass.sharedMesh;
            if (source == null) throw new InvalidOperationException("Mirror glass mesh missing.");
            var vertices = source.vertices.Select(vertex => {
                var point = plane.InverseTransformPoint(glass.transform.TransformPoint(vertex));
                return new Vector3(point.x, point.y, 0f);
            }).ToArray();
            var triangles = source.triangles.ToArray();
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]]; var b = vertices[triangles[i + 1]]; var c = vertices[triangles[i + 2]];
                if (Vector3.Cross(b - a, c - a).z > 0) { var t = triangles[i + 1]; triangles[i + 1] = triangles[i + 2]; triangles[i + 2] = t; }
            }
            var mesh = new Mesh { name = "Space mirror rounded reflection" };
            mesh.vertices = vertices;
            mesh.uv = vertices.Select(point => new Vector2(.5f - point.x, .5f + point.y)).ToArray();
            mesh.triangles = triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, meshPath);
            mirror.Surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_V2_ROUNDED_MIRROR_OK|vertices=" + vertices.Length);
        }

        public static void ExpandMirrorReflections()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var furniture = roots.Single(item => item.name == "Cabin furniture preview").transform;
            var world = roots.SelectMany(item => item.GetComponentsInChildren<Map.Playground>(true)).Single();
            var template = roots.Single(item => item.name == "C mirror reflection prototype").GetComponent<PlanarMirror>();
            var mesh = template.Surface.GetComponent<MeshFilter>().sharedMesh;
            var material = template.Surface.sharedMaterial;
            var texture = template.ReflectionCamera.targetTexture;
            if (world.Camera == null || world.Camera.Output == null || mesh == null || material == null || texture == null)
                throw new InvalidOperationException("Validated mirror template is incomplete.");
            foreach (var name in new[] { "A mirror", "A mirror 2", "C mirror 2", "D mirror", "D mirror 2" })
            {
                if (scene.GetRootGameObjects().Any(item => item.name == name + " reflection")) throw new InvalidOperationException("Mirror reflection already exists: " + name);
                var frame = furniture.Find(name);
                if (frame == null) throw new InvalidOperationException("Mirror frame missing: " + name);
                var glass = frame.GetComponentsInChildren<Renderer>(true).Single(item => item.name == "Mirror_Surface");
                var bounds = glass.bounds;
                var normal = -frame.forward;
                var right = frame.right;
                var width = 2f * (Mathf.Abs(right.x) * bounds.extents.x + Mathf.Abs(right.y) * bounds.extents.y + Mathf.Abs(right.z) * bounds.extents.z);
                var holder = new GameObject(name + " reflection");
                var plane = new GameObject("Reflection surface", typeof(MeshFilter), typeof(MeshRenderer));
                plane.transform.SetParent(holder.transform, false);
                plane.transform.SetPositionAndRotation(bounds.center + normal * .01f, frame.rotation);
                plane.transform.localScale = new Vector3(width, bounds.size.y, 1f);
                plane.GetComponent<MeshFilter>().sharedMesh = mesh;
                var surface = plane.GetComponent<MeshRenderer>();
                surface.sharedMaterial = material;
                surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                surface.receiveShadows = false;
                glass.enabled = false;
                var reflection = new GameObject("Reflection camera").AddComponent<UnityEngine.Camera>();
                reflection.transform.SetParent(holder.transform, false);
                reflection.enabled = false; reflection.targetTexture = texture; reflection.allowHDR = false;
                var mirror = holder.AddComponent<PlanarMirror>();
                mirror.ViewerCamera = world.Camera.Output; mirror.ReflectionCamera = reflection; mirror.Surface = surface; mirror.Size = Vector2.one;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_V2_ALL_MIRRORS_OK|count=6");
        }

        public static void ConfigureEngineeringProps()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Engineering props preview").transform;
            var cabinet = holder.Find("Tool cabinet");
            var tools = holder.Find("Hammer and plate");
            if (cabinet == null || tools == null || cabinet.GetComponent<HingedContainer>() != null)
                throw new InvalidOperationException("Expected untouched cabinet and tools.");
            PrefabUtility.UnpackPrefabInstance(cabinet.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            PrefabUtility.UnpackPrefabInstance(tools.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var nodes = cabinet.GetComponentsInChildren<Transform>(true);
            var hinges = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var source = nodes.Single(item => item.name.StartsWith(i == 0 ? "Left_HingePivot" : "Right_HingePivot", StringComparison.Ordinal));
                var wrapper = new GameObject(i == 0 ? "Left cabinet hinge" : "Right cabinet hinge").transform;
                wrapper.SetParent(holder, false);
                wrapper.SetPositionAndRotation(source.position, cabinet.rotation);
                source.SetParent(wrapper, true);
                var bounds = source.GetComponentsInChildren<Renderer>().Select(item => item.bounds).ToArray();
                if (bounds.Length == 0) throw new InvalidOperationException("Cabinet door has no renderer.");
                var world = bounds[0]; foreach (var b in bounds.Skip(1)) world.Encapsulate(b);
                var collider = wrapper.gameObject.AddComponent<BoxCollider>();
                collider.center = wrapper.InverseTransformPoint(world.center);
                var size = Quaternion.Inverse(wrapper.rotation) * world.size;
                collider.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                collider.isTrigger = true;
                hinges[i] = wrapper;
            }
            var interaction = new GameObject("Cabinet interaction").transform;
            interaction.SetParent(holder, false);
            interaction.SetPositionAndRotation(cabinet.position + Vector3.up * .8f + Vector3.forward * .2f, cabinet.rotation);
            var shape = interaction.gameObject.AddComponent<BoxCollider>();
            shape.size = new Vector3(.8f, 1.6f, .45f);
            shape.isTrigger = true;
            var container = interaction.gameObject.AddComponent<HingedContainer>();
            container.Hinges = hinges;
            container.Shape = shape;
            // Item children remain under the container until picked up, so its open state gates access.
            foreach (var part in new[] { "Hammer", "Steel_Plate" })
            {
                var itemObject = new GameObject(part == "Hammer" ? "Hammer" : "Steel plate");
                itemObject.transform.SetParent(interaction, false);
                itemObject.transform.position = tools.position;
                var pieces = tools.GetComponentsInChildren<Transform>(true).Where(node => node.name.StartsWith(part, StringComparison.Ordinal) && node.GetComponent<MeshFilter>() != null).ToArray();
                if (pieces.Length == 0) throw new InvalidOperationException("Missing tool meshes: " + part);
                foreach (var piece in pieces) piece.SetParent(itemObject.transform, true);
                itemObject.transform.localPosition = part == "Hammer" ? new Vector3(-.25f, -.35f, 0f) : new Vector3(.02f, -.42f, 0f);
                // Blender hammer is vertical; rotate the steel plate upright against the cabinet back.
                if (part == "Steel_Plate") itemObject.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var renderers = itemObject.GetComponentsInChildren<Renderer>();
                var worldBounds = renderers[0].bounds; foreach (var r in renderers.Skip(1)) worldBounds.Encapsulate(r.bounds);
                var target = itemObject.AddComponent<BoxCollider>();
                target.center = itemObject.transform.InverseTransformPoint(worldBounds.center);
                var localSize = itemObject.transform.InverseTransformVector(worldBounds.size);
                target.size = Vector3.Max(new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z)), Vector3.one * .04f);
                var item = itemObject.AddComponent<SpaceRepairItem>();
                item.PickupContainer = container;
                item.PromptLabel = part == "Hammer" ? "拿起锤子" : "拿起钢板";
            }
            tools.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPACE_ENGINEERING_INTERACTIONS_OK|cabinet=1|items=2");
        }

        public static void RefineEngineeringCabinet()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Engineering props preview").transform;
            var cabinet = holder.Find("Tool cabinet");
            var interaction = holder.Find("Cabinet interaction");
            if (cabinet == null || interaction == null || holder.Find("Cabinet assembly 1.5x") != null)
                throw new InvalidOperationException("Expected unmodified engineering setup.");
            var container = interaction.GetComponent<HingedContainer>();
            container.OpenAngle = 90f;
            var assembly = new GameObject("Cabinet assembly 1.5x").transform;
            assembly.SetParent(holder, false);
            assembly.SetPositionAndRotation(cabinet.position, cabinet.rotation);
            cabinet.SetParent(assembly, true);
            interaction.SetParent(assembly, true);
            foreach (var hinge in container.Hinges)
            {
                hinge.SetParent(assembly, true);
                hinge.localRotation = Quaternion.identity;
            }
            // Position each visible mesh by its actual bounds in the closed cabinet, not by its FBX pivot.
            foreach (var item in interaction.GetComponentsInChildren<SpaceRepairItem>(true))
            {
                var renderers = item.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                var desired = item.name == "Hammer" ? new Vector3(-.25f, .85f, -.24f) : new Vector3(0f, .75f, -.09f);
                item.transform.position += assembly.TransformPoint(desired) - bounds.center;
            }
            assembly.localScale = Vector3.one * 1.5f;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_CABINET_REFINED|scale=1.5|doors=closed|items=2");
        }

        public static void ReverseEngineeringCabinetDoors()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Engineering props preview");
            var container = holder.GetComponentInChildren<HingedContainer>(true);
            if (container == null || container.Hinges.Length != 2) throw new InvalidOperationException("Expected two-door engineering cabinet.");
            container.ReverseOpenDirection = true;
            EditorUtility.SetDirty(container);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_CABINET_OPEN_OUTWARD_OK");
        }

        public static void AddEngineeringCabinetCollisions()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var holder = scene.GetRootGameObjects().Single(item => item.name == "Engineering props preview");
            var container = holder.GetComponentInChildren<HingedContainer>(true);
            if (container == null || container.Hinges.Length != 2) throw new InvalidOperationException("Cabinet door setup missing.");
            foreach (var hinge in container.Hinges)
            {
                var panel = hinge.GetComponent<BoxCollider>();
                if (panel == null) throw new InvalidOperationException("Door collider missing.");
                panel.isTrigger = false;
            }
            var cabinet = holder.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Tool cabinet");
            var parts = cabinet.GetComponentsInChildren<MeshFilter>(true).Where(item =>
                item.name.StartsWith("Cabinet_Back", StringComparison.Ordinal) ||
                item.name.StartsWith("Cabinet_Side", StringComparison.Ordinal) ||
                item.name.StartsWith("Cabinet_Horizontal", StringComparison.Ordinal)).ToArray();
            if (parts.Length != 5) throw new InvalidOperationException("Expected five cabinet frame parts, found " + parts.Length);
            foreach (var part in parts)
            {
                var box = part.GetComponent<BoxCollider>();
                if (box == null) box = part.gameObject.AddComponent<BoxCollider>();
                box.center = part.sharedMesh.bounds.center;
                box.size = part.sharedMesh.bounds.size;
                box.isTrigger = false;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save V2 scene.");
            Debug.Log("SPACE_CABINET_COLLIDERS_OK|doors=2|frame=5");
        }
    }
}
