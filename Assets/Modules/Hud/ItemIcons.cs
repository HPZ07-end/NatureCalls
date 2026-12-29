using System.Collections.Generic;
using System.Text;
using NatureCalls.Facility;
using NatureCalls.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace NatureCalls.UI
{
    /// <summary>
    /// Small pictures of items and fixtures, rendered once from their own models. A new item needs no drawn icon.
    /// Things that look alike share one picture, and a changed look (an empty bucket, a wilted vase) gets its own.
    /// </summary>
    internal static class ItemIcons
    {
        private const int Size = 192;
        private const float Refresh = .5f;

        private sealed class Seen { internal string Key; internal float Until; }

        private static readonly Dictionary<string, RenderTexture> icons = new();
        private static readonly Dictionary<Transform, Seen> seen = new();
        private static readonly List<Material> slots = new();
        private static readonly Dictionary<string, Sprite> glyphs = new();
        private static Material material;

        internal static int Count => icons.Count;

        /// <summary>A pictogram from Resources/Hud (see scripts/art/hud_icons.py).</summary>
        internal static Sprite Glyph(string name)
        {
            if (glyphs.TryGetValue(name, out var sprite) && sprite != null) return sprite;
            var texture = Resources.Load<Texture2D>("Hud/" + name);
            if (texture == null) return null;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f, 100, 0,
                SpriteMeshType.FullRect, Vector4.one * texture.width * .3f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return glyphs[name] = sprite;
        }

        internal static RenderTexture Print(Transform model)
        {
            if (model == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var parts = Parts(model);
            return parts.Count == 0 ? null : Draw(model, parts);
        }

        internal static Texture For(Component subject)
        {
            if (subject == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var root = subject.transform;
            if (seen.TryGetValue(root, out var known) && Time.unscaledTime < known.Until &&
                (known.Key == null || icons.TryGetValue(known.Key, out var ready) && ready != null && ready.IsCreated()))
                return known.Key == null ? null : icons[known.Key];
            var parts = Parts(root);
            var key = Look(parts);
            seen[root] = new Seen { Key = key, Until = Time.unscaledTime + Refresh };
            if (key == null) return null;
            if (icons.TryGetValue(key, out var icon) && icon != null)
            {
                if (icon.IsCreated()) return icon;
                icon.Release(); // the graphics device was lost
                Object.Destroy(icon);
            }
            return icons[key] = Draw(root, parts);
        }

        /// <summary>The soft plane painted under furniture and the smell over a mess are not part of the object.</summary>
        internal static bool IsEffect(Renderer part) => part.TryGetComponent<Wisps>(out _) ||
            part.sharedMaterial != null && part.sharedMaterial.shader.name.EndsWith("Contact");

        /// <summary>
        /// The name to write beside a picture, or "" when the picture is enough. Several Palace supplies still share one
        /// model (cloth, napkin, bin bag), and a picture alone cannot tell those apart.
        /// </summary>
        internal static string NameIfShared(Item item)
        {
            if (item is not PalaceTaskTool tool) return "";
            if (shared == null)
            {
                shared = new HashSet<string>();
                var looks = new Dictionary<string, string>();
                foreach (var other in Object.FindObjectsByType<PalaceTaskTool>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var look = Look(Parts(other.transform));
                    if (look == null) continue;
                    if (!looks.TryGetValue(look, out var first)) looks[look] = other.ToolId;
                    else if (first != other.ToolId) { shared.Add(first); shared.Add(other.ToolId); }
                }
            }
            return shared.Contains(tool.ToolId) ? tool.DisplayName : "";
        }
        private static HashSet<string> shared;

        internal static void Clear()
        {
            shared = null;
            foreach (var icon in icons.Values)
                if (icon != null) { icon.Release(); Object.Destroy(icon); }
            icons.Clear();
            seen.Clear();
        }

        // Held items hide their renderers, so ask for active objects instead of enabled renderers.
        private static List<MeshRenderer> Parts(Transform root)
        {
            var parts = new List<MeshRenderer>();
            foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!part.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                // A static batch replaces the mesh with the whole room. Those fixtures keep their written name.
                if (part.isPartOfStaticBatch || IsEffect(part)) continue;
                var owner = part.GetComponentInParent<Item>();
                if (owner != null && owner.transform != root && owner.transform.IsChildOf(root)) continue;
                parts.Add(part);
            }
            return parts;
        }

        private static string Look(List<MeshRenderer> parts)
        {
            if (parts.Count == 0) return null;
            var key = new StringBuilder();
            foreach (var part in parts)
            {
                key.Append(part.GetComponent<MeshFilter>().sharedMesh.GetInstanceID());
                part.GetSharedMaterials(slots);
                foreach (var slot in slots) key.Append(',').Append(slot != null ? slot.GetInstanceID() : 0);
                if (part.HasPropertyBlock()) key.Append('#').Append(ColorUtility.ToHtmlStringRGB(Tint(part, slots.Count > 0 ? slots[0] : null)));
                key.Append(';');
            }
            return key.ToString();
        }

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseMap"),
            PlainColor = Shader.PropertyToID("_Color"), PlainMap = Shader.PropertyToID("_MainTex"),
            IconColor = Shader.PropertyToID("_IconColor"), IconMap = Shader.PropertyToID("_IconMap"), IconMapST = Shader.PropertyToID("_IconMap_ST");

        private static Color Tint(Renderer part, Material source)
        {
            var block = new MaterialPropertyBlock();
            part.GetPropertyBlock(block);
            if (block.HasColor(BaseColor)) return block.GetColor(BaseColor);
            if (source == null) return Color.white;
            return source.HasProperty(BaseColor) ? source.GetColor(BaseColor) : source.HasProperty(PlainColor) ? source.GetColor(PlainColor) : Color.white;
        }

        private static RenderTexture Draw(Transform root, List<MeshRenderer> parts)
        {
            if (material == null)
                material = new Material(Resources.Load<Shader>("Hud/ItemIcon")) { hideFlags = HideFlags.HideAndDontSave };

            // Item space without the item's own turn, so a dropped and a shelved item give the same picture.
            var local = Matrix4x4.TRS(root.position, root.rotation, Vector3.one).inverse;
            var upright = Extent(parts, local);
            float width = Mathf.Max(upright.size.x, upright.size.z);
            // Mops and wrenches would be a hairline when shown straight. Lean them across the square.
            float lean = upright.size.y > width * 2.6f || width > upright.size.y * 6f && Mathf.Min(upright.size.x, upright.size.z) < width * .4f ? 38 : 0;
            var turn = Matrix4x4.Rotate(Quaternion.Euler(0, 0, -lean) * Quaternion.Euler(-22, 0, 0) * Quaternion.Euler(0, 208, 0)) * local;
            var box = Extent(parts, turn);
            float half = Mathf.Max(box.extents.x, box.extents.y, .001f) * 1.12f;
            float depth = box.extents.magnitude + .1f;
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Translate(-box.center + Vector3.forward * depth);

            var raw = RenderTexture.GetTemporary(new RenderTextureDescriptor(Size, Size, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear });
            var icon = new RenderTexture(new RenderTextureDescriptor(Size, Size, RenderTextureFormat.ARGB32, 0) { useMipMap = true, autoGenerateMips = true, sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear })
            { name = "Icon " + root.name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear };
            var commands = new CommandBuffer { name = "Item icon" };
            var block = new MaterialPropertyBlock();
            commands.SetRenderTarget(raw);
            commands.ClearRenderTarget(true, true, Color.clear);
            commands.SetViewProjectionMatrices(view, Matrix4x4.Ortho(-half, half, -half, half, .01f, depth * 2 + .1f));
            foreach (var part in parts)
            {
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                part.GetSharedMaterials(slots);
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var source = slots.Count > 0 ? slots[Mathf.Min(i, slots.Count - 1)] : null;
                    int map = source == null ? 0 : source.HasProperty(BaseMap) ? BaseMap : source.HasProperty(PlainMap) ? PlainMap : 0;
                    var texture = map == 0 ? null : source.GetTexture(map);
                    block.Clear();
                    block.SetColor(IconColor, Tint(part, source));
                    block.SetTexture(IconMap, texture != null ? texture : Texture2D.whiteTexture);
                    block.SetVector(IconMapST, texture == null ? new Vector4(1, 1, 0, 0) :
                        new Vector4(source.GetTextureScale(map).x, source.GetTextureScale(map).y, source.GetTextureOffset(map).x, source.GetTextureOffset(map).y));
                    commands.DrawMesh(mesh, turn * part.transform.localToWorldMatrix, material, i, 0, block);
                }
            }
            commands.Blit(raw, icon, material, 1);
            var previous = RenderTexture.active;
            Graphics.ExecuteCommandBuffer(commands);
            RenderTexture.active = previous;
            commands.Release();
            RenderTexture.ReleaseTemporary(raw);
            return icon;
        }

        private static Bounds Extent(List<MeshRenderer> parts, Matrix4x4 space)
        {
            var result = new Bounds();
            bool first = true;
            foreach (var part in parts)
            {
                var bounds = part.GetComponent<MeshFilter>().sharedMesh.bounds;
                var matrix = space * part.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (first) { result = new Bounds(corner, Vector3.zero); first = false; }
                    else result.Encapsulate(corner);
                }
            }
            return result;
        }
    }
}
