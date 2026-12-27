using System.Collections.Generic;
using System.Globalization;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace NatureCalls.Map
{
    /// <summary>
    /// Presentation only: skips drawing what the palace walls already hide. Rooms are rectangles joined by door
    /// apertures, so sight is followed from the viewer's room through each aperture it can see. Fixed renderers in
    /// unseen rooms, lamps whose shadowed light cannot reach a seen room, and mirrors behind walls are switched off.
    /// Anything that can move or be used is left alone, and whenever the answer is uncertain everything is drawn.
    /// </summary>
    [DefaultExecutionOrder(900)] // After the camera has moved, before PlanarMirror (1000) renders.
    public sealed class PalaceVisibility : MonoBehaviour
    {
        private const float DoorHeight = 2.8f, Slack = .1f, Threshold = .35f, LeakReach = 2.5f;

        private struct Room { public string Name; public Rect Area; public float Floor, Top; }
        private struct Portal
        {
            public int A, B;          // A lies on the negative side of the wall
            public bool AlongX;       // the wall runs along x, so the aperture faces z
            public float Line, Low, High, Bottom, Top;
        }
        private struct Piece { public Renderer Renderer; public ulong Rooms; public Matrix4x4 Pose; public bool Hidden; }
        private struct Lamp { public Light Light; public ulong[] Paths; public bool Off; }

        /// <summary>Diagnostics and comparisons: draw everything, as if this component did not exist.</summary>
        public static bool Suspended;

        private readonly List<Room> rooms = new();
        private readonly List<Portal> portals = new();
        private readonly List<int>[] doors = new List<int>[64];
        private readonly HashSet<string> taskFurniture = new();
        private Piece[] pieces;
        private Lamp[] lamps;
        private PlanarMirror[] mirrors;
        private PalaceMaintenanceAccess[] hatches;
        private UnityEngine.Camera viewer;
        private Matrix4x4 seenFrom;
        private int sweep;
        private bool culling;

        internal ulong Visible { get; private set; }
        internal int HiddenPieces { get; private set; }
        internal int LampsOff { get; private set; }
        internal int PieceCount => pieces?.Length ?? 0;
        internal int LampCount => lamps?.Length ?? 0;
        internal int RoomCount => rooms.Count;
        internal int PortalCount => portals.Count;
        internal string RoomName(int index) => rooms[index].Name;

        private void Start()
        {
            if (RuntimeMode.Dedicated || !FindRooms() || !FindPortals()) { enabled = false; return; }
            mirrors = FindObjectsByType<PlanarMirror>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            hatches = FindObjectsByType<PalaceMaintenanceAccess>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        private void OnEnable() => RenderPipelineManager.beginContextRendering += BeforeRender;
        private void OnDisable() { RenderPipelineManager.beginContextRendering -= BeforeRender; ShowAll(); }

        private void LateUpdate()
        {
            if (viewer == null)
            {
                var world = MessSinkRegistry.Current as Playground;
                viewer = world && world.Camera ? world.Camera.Output : null;
            }
            Refresh();
        }

        // A review camera, or the viewer moved after LateUpdate, must not see a stale answer.
        private void BeforeRender(ScriptableRenderContext context, List<UnityEngine.Camera> cameras)
        {
            if (!culling) return;
            foreach (var camera in cameras)
            {
                if (camera == viewer) { if (camera.projectionMatrix * camera.worldToCameraMatrix != seenFrom) Refresh(); continue; }
                bool reflection = false;
                foreach (var mirror in mirrors) if (mirror && mirror.ReflectionCamera == camera) { reflection = true; break; }
                if (!reflection && (camera.cullingMask & 1) != 0) { ShowAll(); return; }
            }
        }

        internal void Refresh()
        {
            if (rooms.Count == 0 || portals.Count == 0) return;
            if (Suspended || viewer == null || HatchOpen()) { ShowAll(); return; }
            var eye = viewer.transform.position;
            int start = RoomAt(eye);
            if (start < 0) { ShowAll(); return; }
            if (pieces == null) Collect();

            seenFrom = viewer.projectionMatrix * viewer.worldToCameraMatrix;
            Visible = 0;
            Walk(eye, Frustum(seenFrom), start, float.PositiveInfinity, 1UL << start, (room, planes, path) => Visible |= 1UL << room);
            foreach (var mirror in mirrors) Reflect(mirror);

            // A lamp matters when its shadowed light reaches a seen room; the rooms it crosses hold its shadow casters.
            ulong needed = Visible;
            LampsOff = 0;
            for (int i = 0; i < lamps.Length; i++)
            {
                ref var lamp = ref lamps[i];
                if (!lamp.Light) continue;
                ulong through = 0;
                for (int room = 0; room < rooms.Count; room++) if ((Visible & 1UL << room) != 0) through |= lamp.Paths[room];
                bool off = through == 0;
                needed |= through;
                if (off) LampsOff++;
                if (off == lamp.Off) continue;
                lamp.Off = off;
                lamp.Light.enabled = !off;
            }
            HiddenPieces = 0;
            int phase = sweep++ % 30;
            for (int i = 0; i < pieces.Length; i++)
            {
                ref var piece = ref pieces[i];
                if (piece.Rooms == 0 || !piece.Renderer) continue;
                bool hidden = (piece.Rooms & needed) == 0;
                // A fixture that was moved after all belongs to nobody: draw it from now on.
                if ((hidden && !piece.Hidden || i % 30 == phase) && piece.Renderer.localToWorldMatrix != piece.Pose) { piece.Rooms = 0; hidden = false; }
                if (hidden) HiddenPieces++;
                if (hidden == piece.Hidden) continue;
                piece.Hidden = hidden;
                piece.Renderer.forceRenderingOff = hidden;
            }
            culling = true;
        }

        private void ShowAll()
        {
            if (!culling) return;
            culling = false;
            Visible = ulong.MaxValue; HiddenPieces = LampsOff = 0;
            for (int i = 0; i < pieces.Length; i++)
                if (pieces[i].Hidden) { pieces[i].Hidden = false; if (pieces[i].Renderer) pieces[i].Renderer.forceRenderingOff = false; }
            for (int i = 0; i < lamps.Length; i++)
                if (lamps[i].Off) { lamps[i].Off = false; if (lamps[i].Light) lamps[i].Light.enabled = true; }
            foreach (var mirror in mirrors) if (mirror) mirror.Occluded = false;
        }

        // An open hatch joins rooms below the floor, where the aperture list does not reach.
        private bool HatchOpen()
        {
            foreach (var hatch in hatches) if (hatch && hatch.Open) return true;
            return false;
        }

        // A mirror is drawn when its glass lies inside a line of sight, and what it reflects is then seen as well.
        private void Reflect(PlanarMirror mirror)
        {
            if (!mirror || !mirror.Surface || mirror.ViewerCamera != viewer) return;
            var glass = mirror.Surface.bounds;
            int room = RoomAt(glass.center);
            bool seen = room < 0;
            if (!seen)
                Walk(viewer.transform.position, Frustum(seenFrom), RoomAt(viewer.transform.position), float.PositiveInfinity,
                    1UL << RoomAt(viewer.transform.position), (at, planes, path) => seen |= at == room && Inside(planes, glass));
            mirror.Occluded = !seen;
            if (!seen || room < 0 || !mirror.UpdateView()) return;
            var camera = mirror.ReflectionCamera;
            Walk(camera.transform.position, Frustum(camera.cullingMatrix), room, float.PositiveInfinity, 1UL << room,
                (at, planes, path) => Visible |= 1UL << at);
        }

        private delegate void Visit(int room, List<Plane> planes, ulong path);

        // Follows straight lines from one point through the apertures. Rooms are convex, so no line enters one twice.
        private void Walk(Vector3 eye, List<Plane> planes, int room, float range, ulong path, Visit visit)
        {
            visit(room, planes, path);
            foreach (int index in doors[room])
            {
                var portal = portals[index];
                int next = portal.A == room ? portal.B : portal.A;
                if ((path & 1UL << next) != 0) continue;
                float depth = (portal.AlongX ? eye.z : eye.x) - portal.Line, along = portal.AlongX ? eye.x : eye.z;
                if (portal.B == room) depth = -depth;
                List<Plane> narrowed;
                // Standing in the doorway: the aperture surrounds the eye instead of framing the view.
                if (Mathf.Abs(depth) < Threshold && along > portal.Low - Threshold && along < portal.High + Threshold) narrowed = planes;
                else
                {
                    if (depth > 0) continue; // seen from behind
                    var frame = Clip(Corners(portal), planes);
                    if (frame.Count < 3 || Nearest(eye, portal) > range) continue;
                    narrowed = Through(eye, frame, planes);
                }
                Walk(eye, narrowed, next, range, path | 1UL << next, visit);
            }
        }

        private static List<Vector3> Corners(Portal p) => p.AlongX
            ? new() { new(p.Low, p.Bottom, p.Line), new(p.High, p.Bottom, p.Line), new(p.High, p.Top, p.Line), new(p.Low, p.Top, p.Line) }
            : new() { new(p.Line, p.Bottom, p.Low), new(p.Line, p.Bottom, p.High), new(p.Line, p.Top, p.High), new(p.Line, p.Top, p.Low) };

        private static float Nearest(Vector3 eye, Portal p)
        {
            float along = p.AlongX ? eye.x : eye.z, across = (p.AlongX ? eye.z : eye.x) - p.Line;
            return new Vector3(along - Mathf.Clamp(along, p.Low, p.High), eye.y - Mathf.Clamp(eye.y, p.Bottom, p.Top), across).magnitude;
        }

        private static List<Vector3> Clip(List<Vector3> shape, List<Plane> planes)
        {
            foreach (var plane in planes)
            {
                var kept = new List<Vector3>(shape.Count + 1);
                for (int i = 0; i < shape.Count; i++)
                {
                    var a = shape[i]; var b = shape[(i + 1) % shape.Count];
                    float da = plane.GetDistanceToPoint(a) + Slack, db = plane.GetDistanceToPoint(b) + Slack;
                    if (da >= 0) kept.Add(a);
                    if (da >= 0 != db >= 0) kept.Add(Vector3.Lerp(a, b, da / (da - db)));
                }
                shape = kept;
                if (shape.Count < 3) break;
            }
            return shape;
        }

        private static List<Plane> Through(Vector3 eye, List<Vector3> frame, List<Plane> before)
        {
            var centre = Vector3.zero;
            foreach (var corner in frame) centre += corner;
            centre /= frame.Count;
            var planes = new List<Plane>(before); // keep the view's own limits, such as its far plane
            for (int i = 0; i < frame.Count; i++)
            {
                var normal = Vector3.Cross(frame[i] - eye, frame[(i + 1) % frame.Count] - eye);
                if (normal.sqrMagnitude < 1e-8f) continue;
                var plane = new Plane(normal.normalized, eye);
                planes.Add(plane.GetSide(centre) ? plane : plane.flipped);
            }
            return planes;
        }

        private static readonly Plane[] frustum = new Plane[6];
        private static List<Plane> Frustum(Matrix4x4 worldToClip)
        {
            GeometryUtility.CalculateFrustumPlanes(worldToClip, frustum);
            return new List<Plane> { frustum[0], frustum[1], frustum[2], frustum[3], frustum[5] }; // a doorway may be nearer than the near plane
        }

        private static bool Inside(List<Plane> planes, Bounds bounds)
        {
            foreach (var plane in planes)
            {
                var normal = plane.normal;
                float reach = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z)));
                if (plane.GetDistanceToPoint(bounds.center) + reach + Slack < 0) return false;
            }
            return true;
        }

        internal int RoomAt(Vector3 point)
        {
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].Area.Contains(new Vector2(point.x, point.z)) && point.y > rooms[i].Floor - .05f && point.y < rooms[i].Top) return i;
            return -1;
        }

        private bool FindRooms()
        {
            foreach (Transform child in transform)
            {
                var floor = child.Find("Floor"); var ceiling = child.Find("Ceiling");
                if (!floor || !ceiling || !floor.TryGetComponent<Renderer>(out var ground) || !ceiling.TryGetComponent<Renderer>(out var roof)) continue;
                var bounds = ground.bounds;
                rooms.Add(new Room
                {
                    Name = child.name, Area = Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z),
                    Floor = bounds.max.y, Top = roof.bounds.max.y
                });
            }
            for (int i = 0; i < doors.Length; i++) doors[i] = new List<int>();
            return rooms.Count is > 1 and <= 64;
        }

        private bool FindPortals()
        {
            var list = transform.Find("Door apertures");
            if (!list) return false;
            foreach (Transform door in list)
            {
                int open = door.name.LastIndexOf('('), end = door.name.LastIndexOf(" m)", System.StringComparison.Ordinal);
                if (open < 0 || end < open || !float.TryParse(door.name.Substring(open + 1, end - open - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float width)) return false;
                var at = door.position + Vector3.up;
                const float step = .3f;
                int west = RoomAt(at + Vector3.left * step), east = RoomAt(at + Vector3.right * step);
                int south = RoomAt(at + Vector3.back * step), north = RoomAt(at + Vector3.forward * step);
                bool alongX = south != north && south >= 0 && north >= 0;
                int a = alongX ? south : west, b = alongX ? north : east;
                if (a < 0 || b < 0 || a == b) { Debug.LogWarning($"PALACE_VISIBILITY_OFF|{door.name} joins no two rooms"); return false; }
                float centre = alongX ? door.position.x : door.position.z;
                doors[a].Add(portals.Count); doors[b].Add(portals.Count);
                portals.Add(new Portal
                {
                    A = a, B = b, AlongX = alongX, Line = alongX ? door.position.z : door.position.x,
                    Low = centre - width / 2 - .02f, High = centre + width / 2 + .02f,
                    Bottom = door.position.y - .05f, Top = door.position.y + DoorHeight + .05f
                });
            }
            return portals.Count > 0;
        }

        internal bool Manages(Renderer renderer) => pieces != null && System.Array.Exists(pieces, piece => piece.Renderer == renderer && piece.Rooms != 0);

        private void Collect()
        {
            // Tasks hide parts of their furniture with the same renderer flag, and a round may pick another piece of the same name.
            foreach (var task in FindObjectsByType<PalaceTaskObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (task.Source) taskFurniture.Add(task.Source.name);
                foreach (var visual in task.Visuals) if (visual.Target != null) taskFurniture.Add(visual.Target.name);
            }
            var found = new List<Piece>();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (!Fixed(renderer)) continue;
                var bounds = renderer.bounds;
                ulong mask = 0;
                for (int i = 0; i < rooms.Count; i++)
                {
                    var area = rooms[i].Area;
                    // Walls straddle the boundary and belong to both sides.
                    if (bounds.max.x > area.xMin - .1f && bounds.min.x < area.xMax + .1f && bounds.max.z > area.yMin - .1f && bounds.min.z < area.yMax + .1f) mask |= 1UL << i;
                }
                if (mask != 0) found.Add(new Piece { Renderer = renderer, Rooms = mask, Pose = renderer.localToWorldMatrix });
            }
            pieces = found.ToArray();

            var lights = new List<Lamp>();
            foreach (var light in GetComponentsInChildren<Light>(true))
            {
                // Without shadows a lamp shines through walls, and switching it off would show.
                if (!light.enabled || light.shadows == LightShadows.None || light.type is not (LightType.Point or LightType.Spot) || !Fixed(light)) continue;
                int room = RoomAt(light.transform.position);
                if (room < 0) continue;
                var paths = new ulong[rooms.Count];
                Walk(light.transform.position, new List<Plane>(), room, light.range, 1UL << room, (at, planes, path) => paths[at] |= path);
                // A shadow map lets a thin line of light under a nearby wall. Keep it, or it would come and go with the view.
                for (int i = 0; i < rooms.Count; i++)
                {
                    var at = light.transform.position;
                    var area = rooms[i].Area;
                    var gap = new Vector2(at.x - Mathf.Clamp(at.x, area.xMin, area.xMax), at.z - Mathf.Clamp(at.z, area.yMin, area.yMax));
                    if (paths[i] == 0 && gap.magnitude < LeakReach) paths[i] = 1UL << room | 1UL << i;
                }
                lights.Add(new Lamp { Light = light, Paths = paths });
            }
            lamps = lights.ToArray();
        }

        // Fixed scenery carries no gameplay component (labels aside) and no physics between itself and the palace root.
        private bool Fixed(Component part)
        {
            for (var node = part.transform; node != null && node != transform; node = node.parent)
            {
                if (taskFurniture.Contains(node.name)) return false;
                if (node.TryGetComponent<Rigidbody>(out _) || node.TryGetComponent<Animator>(out _)) return false;
                foreach (var script in node.GetComponents<MonoBehaviour>())
                    if (script && script is not (PalaceMaintenanceSurface or PropClassification) && script.GetType().Namespace?.StartsWith("UnityEngine") != true) return false;
            }
            return true;
        }
    }
}
