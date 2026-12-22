using NatureCalls.Facility;
using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Tasks
{
    /// <summary>Authoring marker for a task's scene station and its floor elevation.</summary>
    public sealed class PalaceTaskStation : MonoBehaviour
    {
        public string TaskId;
        public string Room;
        public float FloorY;

        // Station models are authored in the scene. Only arrange the interactive roots here.
        internal static void Arrange(PalaceTaskManager manager)
        {
            // A small task hit area beside the authored control leaves the original component intact.
            var tables = manager.GetComponentsInChildren<PlaceableItem>(true);
            var cabinets = manager.GetComponentsInChildren<HingedContainer>(true);
            var stations = manager.GetComponentsInChildren<PalaceTaskStation>(true);
            foreach (var station in stations)
            {
                station.copies.Clear();
                foreach (var movable in station.GetComponentsInChildren<PalaceTaskMovable>(true))
                    if (movable.Source) movable.Reuse(movable.Source);
                foreach (var tool in station.GetComponentsInChildren<PalaceTaskTool>(true))
                {
                    station.Stow(tool);
                    if (tool.ToolId == "paper_roll")
                    {
                        var cabinet = System.Array.Find(cabinets, c => c.transform.parent.name == "Bathroom");
                        tool.PickupContainer = cabinet;
                        tool.HomePosition = tool.transform.position = cabinet.transform.TransformPoint(-.37f,.185f,.06f);
                    }
                    if (tool.HomePosition.y - tool.FloorY > .87f)
                        foreach (var table in tables)
                        {
                            if (table.name is not ("DiningTable" or "Worktable" or "StorageRack")) continue;
                            var bounds = table.GetComponent<BoxCollider>().bounds;
                            var point = tool.HomePosition;
                            point.y = bounds.center.y;
                            if (bounds.Contains(point)) { tool.RestOn(table); break; }
                        }
                }
                foreach (var fixture in station.GetComponentsInChildren<PalaceTaskObject>(true))
                {
                    fixture.BindVisuals();
                    if (fixture.Source) fixture.Reuse(fixture.Source);
                    foreach (var visual in fixture.Visuals)
                    {
                        if (visual.Target == null) continue;
                        var overlay = visual.Target.transform;
                        if (fixture.ObjectId.EndsWith("_floor"))
                        {
                            var at = overlay.position;
                            at.y = station.FloorY + .007f;
                            overlay.position = at;
                        }
                        if (visual.Field == "LeakRate")
                        {
                            var point = overlay.position;
                            point.x = fixture.transform.position.x;
                            overlay.position = point;
                        }
                    }
                }
            }
            // Task tools detach when the manager resets them, so resolve their homes before that reset.
            Physics.SyncTransforms();
            foreach (var station in stations)
            {
                if (station.TaskId == null) continue;
                foreach (var tool in station.GetComponentsInChildren<PalaceTaskTool>(true))
                    if (tool.PickupContainer) continue;
                    else if (tool.ToolId == "pot")
                    {
                        var stove = station.GetComponentInChildren<PalaceTaskObject>();
                        tool.HomePosition = tool.transform.position = stove.GetComponent<Collider>().bounds.center +
                            Vector3.up * stove.GetComponent<BoxCollider>().size.y * .5f;
                    }
                    else SnapToSupport(tool);
            }
        }

        private static void SnapToSupport(PalaceTaskTool tool)
        {
            var parts = tool.GetComponentsInChildren<MeshRenderer>(true);
            if (parts.Length == 0) return;
            var bounds = parts[0].bounds;
            for (int i = 1; i < parts.Length; i++) bounds.Encapsulate(parts[i].bounds);
            float originY = bounds.max.y + .6f;
            var hits = Physics.RaycastAll(new Ray(new Vector3(bounds.center.x, originY, bounds.center.z), Vector3.down),
                originY - (bounds.min.y - .35f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            float top = float.NegativeInfinity;
            foreach (var hit in hits)
            {
                if (!hit.collider || hit.collider.GetComponentInParent<PalaceTaskTool>() || hit.normal.y < .9f) continue;
                if (hit.point.y > bounds.min.y + .32f || hit.point.y < bounds.min.y - .35f) continue;
                if (hit.point.y > top) { top = hit.point.y; found = true; }
            }
            if (!found) return;
            float lift = top + .002f - bounds.min.y;
            if (Mathf.Abs(lift) <= .0005f) return;
            tool.HomePosition += Vector3.up * lift;
            tool.transform.position += Vector3.up * lift;
        }

        private readonly Dictionary<string, int> copies = new();

        private void Stow(PalaceTaskTool tool)
        {
            // Authored Palace coordinates. Only duplicates of one supply share a row.
            var id = tool.ToolId;
            copies.TryGetValue(id, out int i);
            copies[id] = i + 1;
            void Put(float x, float z, float height = 0)
            {
                tool.PickupHeightOffset = height > 1.5f ? 1f : 0f;
                tool.HomePosition = new Vector3(x, tool.FloorY + height, z);
                tool.transform.position = tool.HomePosition;
            }
            // Supplies have homes in service rooms. Reusable tools keep the same home for every task.
            switch (id)
            {
                case "detergent": tool.FloorY = 1.8f; Put(18.87f,.77f,.96f); return;
                case "cloth": tool.FloorY = 1.8f; Put(19.24f,.79f,.96f); return;
                case "spray_bottle": Put(19.61f,.79f,.96f); return;
                case "broom": tool.FloorY = 1.8f; Put(27.87f,2.09f); return;
                case "new_bag": Put(-13f,.89f,.47f); return;
                case "soap_refill": Put(20.07f,.8f,.96f); return;
                case "new_bulb": Put(-14.56f+i*.28f,5.25f,2.08f); return;
                case "seal_ring": Put(-13.86f,5.25f,2.08f); return;
                case "water_can": Put(28.26f,3.41f,2.08f); return;
                case "fresh_bouquet": Put(2.96f,48.58f); return;
                case "new_tablecloth": Put(19.37f,1.17f,.96f); return;
                case "tieback": Put(20.08f,1.17f,.96f); return;
                case "fire_tongs": Put(-13.46f,5.25f,2.08f); return;
                case "bottle": Put(13.8f,18.65f,2.08f); return;
            }
            switch (TaskId)
            {
                case "BA-01": Put(7.71f,26.94f); break;
                case "BA-04": Put(4.47f,19.43f); break;
                case "BA-05": Put(4.48f,19.82f); break;
                case "BA-08": Put(4.48f,21.92f); break;
                case "BA-09": Put(4.19f,18.58f); break;
                case "KI-01": Put(12.20f, id == "sponge" ? 24.07f : 24.49f, .96f); break;
                case "KI-03": Put(id == "ingredient_sugar" ? 12.89f : 13.23f, 19.07f); break;
                case "KI-06": Put(id == "mop" ? 11.98f : id == "cloth" ? 12.20f : 12.48f, 26.73f); break;
                case "KI-07": Put(16.91f, id == "tea_leaves" ? 19.88f : 20.26f); break;
                case "DI-01":
                    Put((id switch { "plate" => 16.07f, "cutlery" => 16.28f, "glass" => 16.53f, _ => 16.82f }) + i * (id == "cutlery" ? .1f : 0),
                        17.3f + (id == "cutlery" ? .14f : i * .3f), 1.13f);
                    break;
                case "DI-02": Put(14.6f,13.55f,.91f); break;
                case "DI-04":
                    Put(-19.5f + (id == "plate" ? -.52f : id == "cup" ? 0 : .52f),
                        i == 0 ? .55f : 1.15f, .96f);
                    break;
                case "DI-05":
                    bool plate = id == "dirty_plate";
                    Put(-17.5f + (i % 2 == 0 ? -1 : 1) * (plate ? .44f : .64f),
                        i < 2 ? 34.97f : 35.97f, plate ? .901f : .89f);
                    break;
                case "DI-06": Put(-17.5f,37.92f,.91f); break;
                case "BE-02":
                    if (id == "folded_clothes") Put(-16.7f, 20.55f + i*.9f, 1.13f);
                    else Put(-5.04f, 27.55f - i*.28f);
                    break;
                case "HA-04": Put(4.29f,.53f); break;
            }
        }
    }

    // The journal only observes those actions. It never grants completion.
    internal static class PalaceTaskHint
    {
        internal static bool Done(PalaceTaskManager manager, TaskStep[] steps, int i)
        {
            var step = steps[i];
            if (step.Kind == TaskStepKind.Wait)
            {
                if (i + 1 >= steps.Length) return false;
                var next = steps[i + 1];
                if (manager.GetObject(next.ObjectId) is not PalaceTaskObject device) return false;
                var ready = System.Array.Find(device.Rules, r => r.RuleId == next.RuleId);
                return ready != null && (device.Uses(ready) > 0 || device.RequirementsMet(ready.Requirements));
            }
            var target = manager.GetObject(step.ObjectId);
            if (target is PalaceTaskMovable prop)
                return prop.TryReadTaskField("InPlace", out var value) && value > 0;
            if (target is not PalaceTaskObject fixture) return false;
            var rule = System.Array.Find(fixture.Rules, r => r.RuleId == step.RuleId);
            if (rule == null) return false;
            if (fixture.Source && fixture.Source.TryGetComponent<HingedContainer>(out var door))
            {
                if (step.RuleId is "close_cabinet" or "close_closet") return !door.IsOpen && fixture.Uses(rule) > 0;
                if (step.RuleId is "open_cabinet" or "open_closet")
                {
                    if (door.IsOpen) return true;
                    // If someone closed it early, guide the player back before the next gated step.
                    for (int j = i + 1; j < steps.Length; j++)
                    {
                        if (steps[j].RuleId is "close_cabinet" or "close_closet") break;
                        if (manager.GetObject(steps[j].ObjectId) is not PalaceTaskObject next) continue;
                        var action = System.Array.Find(next.Rules, r => r.RuleId == steps[j].RuleId);
                        if (action?.Requirements != null && System.Array.Exists(action.Requirements,
                                r => r.ObjectId == step.ObjectId || next == fixture) && !Done(manager, steps, j)) return false;
                    }
                }
            }
            int prior = 0;
            for (int j = 0; j < i; j++)
                if (steps[j].ObjectId == step.ObjectId && steps[j].RuleId == step.RuleId) prior++;
            return fixture.Uses(rule) > prior;
        }

        internal static string Describe(PalaceTaskManager manager, TaskDefinitionData task, int i,
            Item active, Item other, out Vector3 point)
        {
            var step = task.Steps[i];
            var target = manager.GetObject(step.ObjectId);
            string label;
            if (step.Kind == TaskStepKind.Wait)
            {
                point = ((Component)manager.GetObject(task.Steps[i+1].ObjectId)).transform.position;
                label = "等待";
            }
            else if (target is PalaceTaskMovable prop)
            {
                point = active == prop.PhysicalItem || other == prop.PhysicalItem
                    ? prop.TargetPosition : prop.PhysicalItem.transform.position;
                label = prop.DisplayName;
            }
            else
            {
                var fixture = (PalaceTaskObject)target;
                point = fixture.AimPoint;
                label = fixture.DisplayName;
                if (fixture.Source && fixture.Source.TryGetComponent<HingedContainer>(out var door) &&
                    step.RuleId is "open_cabinet" or "close_cabinet" or "open_closet" or "close_closet")
                {
                    point = door.IsOpen ? door.Hinges[0].position : door.Shape.bounds.center;
                    if (door.Locked && manager.AvailableKey() is Item key)
                    {
                        label = "万能钥匙";
                        if (active != key && other != key) point = key.transform.position;
                    }
                }
                else if (!string.IsNullOrEmpty(step.ToolId))
                {
                    label = manager.SupplyName(task.TaskId, step.ToolId);
                    if (!PalaceTaskObject.Matches(step.ToolId,active) && !PalaceTaskObject.Matches(step.ToolId,other)
                        && manager.Supply(task.TaskId,step.ToolId) is Item supply)
                    {
                        point = supply.transform.position;
                        if (supply.PickupContainer && supply.transform.IsChildOf(supply.PickupContainer.transform))
                            return label + " · " + manager.RoomAt(point,task.Area) + "柜内";
                        if (step.ToolId == "water_can") return label + " · " + manager.RoomAt(point,task.Area) + "置物架";
                    }
                }
            }
            return label + " · " + manager.RoomAt(point,task.Area);
        }
    }
}
