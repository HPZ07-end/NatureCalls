using System;
using System.Collections.Generic;
using NatureCalls.Facility;
using NatureCalls.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NatureCalls.UI
{
    /// <summary>
    /// White outline around whatever the crosshair would act on. The pass is queued on the player's camera only while a
    /// target exists, so mirrors, icons and the pipeline assets stay untouched.
    /// </summary>
    internal sealed class TargetOutline : IDisposable
    {
        internal static readonly Color Usable = Color.white;
        /// <summary>Aimed at, but both hands are full or a tool or an earlier step is missing.</summary>
        internal static readonly Color Unavailable = new(1f, 1f, 1f, .32f);

        private readonly List<Renderer> renderers = new();
        private readonly Material material;
        private readonly Pass pass;
        private UnityEngine.Camera camera;
        private IInteractable target;
        private Transform selectedPart;
        private float refreshAt;

        internal IReadOnlyList<Renderer> Renderers => renderers;
        internal IInteractable Target => target;
        internal Color Color { get; private set; }

        internal TargetOutline()
        {
            var shader = Resources.Load<Shader>("Hud/TargetOutline");
            if (shader == null) return;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            pass = new Pass(material, renderers);
            RenderPipelineManager.beginCameraRendering += Queue;
        }

        internal void Show(IInteractable next, Color color, UnityEngine.Camera view, Transform part = null)
        {
            camera = view;
            Color = color;
            if (material != null)
            {
                material.SetColor("_OutlineColor", color);
                // Clip the mask on shared surfaces, never the original scene material.
                var region = Vector4.zero;
                if (next is PipeControl { Action: PipeAction.Float } port && port.ContactSurface)
                {
                    var point = port.AimPoint;
                    region = new Vector4(point.x, point.y, point.z, port.Internal ? .11f : .14f);
                }
                material.SetVector("_ContactRegion", region);
            }
            if (ReferenceEquals(next, target) && selectedPart == part && renderers.Count > 0 && Time.unscaledTime < refreshAt) return;
            target = next;
            selectedPart = part;
            refreshAt = Time.unscaledTime + .2f; // stains and cabinet leaves appear and disappear while aimed at
            renderers.Clear();
            if (part) Add(part, renderers);
            if (renderers.Count == 0) Collect(next, renderers);
        }

        internal void Hide()
        {
            target = null;
            selectedPart = null;
            renderers.Clear();
        }

        /// <summary>The visible models that stand for a target. Shared with the task journal's icons.</summary>
        internal static void Collect(IInteractable target, List<Renderer> into)
        {
            if (target == null || target is UnityEngine.Object unity && unity == null) return;
            switch (target)
            {
                case Map.PalaceMaintenanceAccess { ManualPanel: true } access when access.Lid:
                    Add(access.Lid, into);
                    return;
                case RepairPoint repair when repair.ContactSurface:
                    Add(repair.ContactSurface, into);
                    return;
                case PipeControl port when port.ContactSurface:
                    Add(port.ContactSurface, into);
                    return;
                case PipeControl control when control.Lever:
                    Add(control.Lever, into);
                    if (into.Count > 0) return;
                    break;
                case Sink sink when sink.Basin:
                    Add(sink.Basin, into);
                    return;
                case Breakable broken when broken.TargetComponent is Sink basin && basin.Basin:
                    Add(basin.Basin, into);
                    return;
                case PipeControl port when port.Pipe && port.Pipe.InteractionSurface && !port.Internal &&
                                           port.Action != PipeAction.Float:
                    // Plumbing triggers are siblings of the actual basin, bath or toilet.
                    Add(port.Pipe.InteractionSurface, into);
                    if (into.Count > 0) return;
                    break;
                // Space trigger volumes are siblings of the visible models.
                case Map.LobbyCompartmentPanel panel:
                    var toilet = panel.transform.parent?.Find("Toilet " + (panel.Slot + 1));
                    if (toilet) Add(toilet, into);
                    return;
                case Map.CabinDoorTransit door:
                    AddNearest(door.transform, door.AimPoint, "CabinDoor visual", into);
                    return;
                case Map.SpaceHandrail rail:
                    AddNearest(rail.transform, rail.AimPoint, "Handrail ", into);
                    return;
                case Map.SpaceOxygenStation station when station.Button:
                    Add(station.Button.transform, into);
                    if (into.Count > 0) return;
                    break;
                case PalaceTaskObject fixture:
                    if (fixture.Source && fixture.Source.TryGetComponent<RepairPoint>(out var point) && point.ContactSurface)
                        Add(point.ContactSurface, into);
                    else if (fixture.Source != null) Add(fixture.Source, into);
                    Add(fixture.transform, into);
                    // Stains and puddles are authored beside the fixture, not always below it.
                    foreach (var visual in fixture.Visuals)
                        if (visual.Target != null && visual.Target.activeInHierarchy && !visual.Target.transform.IsChildOf(fixture.transform))
                            Add(visual.Target.transform, into);
                    return;
                case PalaceTaskMovable movable:
                    Add(movable.PhysicalItem.transform, into);
                    return;
            }
            if (target.Target != null) Add(target.Target, into);
            if (into.Count == 0 && target is Component component && component.transform != target.Target)
                Add(component.transform, into);
            // Bed edges and repair points are bare hit areas. Outline the piece they belong to, but never a whole room.
            var parent = target.Target != null ? target.Target.parent : null;
            for (int i = 0; i < 2 && into.Count == 0 && parent != null; i++, parent = parent.parent)
            {
                Add(parent, into);
                if (into.Count == 0) continue;
                var bounds = into[0].bounds;
                foreach (var part in into) bounds.Encapsulate(part.bounds);
                if (into.Count <= 60 && bounds.size.magnitude <= 6) continue;
                into.Clear();
                return;
            }
        }

        private static void AddNearest(Transform trigger, Vector3 center, string prefix, List<Renderer> into)
        {
            if (!trigger.parent) return;
            Transform nearest = null;
            float best = float.PositiveInfinity;
            foreach (Transform sibling in trigger.parent)
            {
                if (sibling == trigger || !sibling.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                foreach (var part in sibling.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!part.enabled) continue;
                    float distance = part.bounds.SqrDistance(center);
                    if (distance >= best) continue;
                    best = distance;
                    nearest = sibling;
                }
            }
            if (nearest) Add(nearest, into);
        }

        private static void Add(Transform root, List<Renderer> into)
        {
            foreach (var part in root.GetComponentsInChildren<Renderer>())
            {
                if (part is not (MeshRenderer or SkinnedMeshRenderer) || !part.enabled || part.forceRenderingOff || ItemIcons.IsEffect(part) || into.Contains(part)) continue;
                // Control meshes can be children of a different operation's root.
                if (part.name == "Water tank cover" && root.TryGetComponent<ToiletFlushButton>(out _)) continue;
                var control = part.GetComponentInParent<FixtureSwitch>();
                if (control && control.transform != root && control.transform.IsChildOf(root)) continue;
                // A cup in a cabinet or a roll beside a toilet is a target of its own. Seats that a task lets the
                // player carry are the exception: they are the thing being carried.
                var owner = part.GetComponentInParent<Item>();
                if (owner != null && owner.transform != root && owner.transform.IsChildOf(root)) continue;
                into.Add(part);
            }
        }

        private void Queue(ScriptableRenderContext context, UnityEngine.Camera rendering)
        {
            if (rendering != camera || renderers.Count == 0) return;
            rendering.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Queue;
            Hide();
            if (material != null) UnityEngine.Object.Destroy(material);
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private readonly Material material;
            private readonly List<Renderer> renderers;
            private readonly List<Material> slots = new();

            private sealed class Data { internal TextureHandle Mask; }

            internal Pass(Material material, List<Renderer> renderers)
            {
                this.material = material;
                this.renderers = renderers;
                // Before transparents, so the camera-space HUD (clock, map) stays on top of the line.
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var description = graph.GetTextureDesc(resources.activeColorTexture);
                description.name = "Crosshair target";
                description.format = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
                description.msaaSamples = MSAASamples.None;
                description.bindTextureMS = false;
                description.clearBuffer = true;
                description.clearColor = Color.clear;
                description.filterMode = FilterMode.Bilinear;
                var mask = graph.CreateTexture(description);

                using (var builder = graph.AddRasterRenderPass<Data>("Target silhouette", out _))
                {
                    builder.SetRenderAttachment(mask, 0);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Data _, RasterGraphContext context) =>
                    {
                        foreach (var part in renderers)
                        {
                            if (part == null) continue;
                            part.GetSharedMaterials(slots);
                            for (int i = 0; i < slots.Count; i++) context.cmd.DrawRenderer(part, material, i, 0);
                        }
                    });
                }
                using (var builder = graph.AddRasterRenderPass<Data>("Target outline", out var data))
                {
                    data.Mask = mask;
                    builder.UseTexture(mask);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0);
                    builder.SetRenderFunc((Data ring, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, ring.Mask, new Vector4(1, 1, 0, 0), material, 1));
                }
            }
        }
    }
}
