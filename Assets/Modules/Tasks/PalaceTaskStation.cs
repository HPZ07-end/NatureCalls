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
                    fixture.Dress(manager);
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
                case "detergent": tool.FloorY = 1.8f; Put(-16.63f,.77f,.96f); return;
                case "cloth": tool.FloorY = 1.8f; Put(-16.26f,.79f,.96f); return;
                case "spray_bottle": Put(-15.89f,.79f,.96f); return;
                case "broom": tool.FloorY = 1.8f; Put(-18.88f,2.09f); return;
                case "new_bag": Put(-13f,.89f,.47f); return;
                case "soap_refill": Put(-15.43f,.8f,.96f); return;
                case "new_bulb": Put(-14.56f+i*.28f,5.25f,2.08f); return;
                case "seal_ring": Put(-13.86f,5.25f,2.08f); return;
                case "water_can": Put(-19.26f,3.41f,2.08f); return;
                case "fresh_bouquet": Put(-18.13f,1.14f); return;
                case "new_tablecloth": Put(-16.13f,1.17f,.96f); return;
                case "tieback": Put(-15.42f,1.17f,.96f); return;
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
                case "KI-01": Put(id == "sponge" ? 17.04f : 17.46f, 25.83f, .96f); break;
                case "KI-03": Put(id == "ingredient_sugar" ? 12.89f : 13.23f, 19.07f); break;
                case "KI-06": Put(id == "mop" ? 11.98f : id == "cloth" ? 12.20f : 12.48f, 26.73f); break;
                case "KI-07": Put(16.91f, id == "tea_leaves" ? 19.88f : 20.26f); break;
                case "DI-01":
                    Put((id switch { "plate" => 16.07f, "cutlery" => 16.28f, "glass" => 16.53f, _ => 16.82f }) + i * (id == "cutlery" ? .1f : 0),
                        17.3f + (id == "cutlery" ? .14f : i * .3f), 1.13f);
                    break;
                case "DI-02": Put(14.6f,13.55f,.91f); break;
                case "DI-04":
                    Put(i == 0 ? 19f : 19.4f, -1.3f + (id == "plate" ? -.52f : id == "cup" ? 0 : .52f), .96f);
                    break;
                case "DI-05":
                    bool plate = id == "dirty_plate";
                    Put(14.5f + (i % 2 == 0 ? -1 : 1) * (plate ? .44f : .64f),
                        i < 2 ? -2.03f : -1.03f, plate ? .901f : .89f);
                    break;
                case "DI-06": Put(14.5f,.92f,.91f); break;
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
            if (fixture.Uses(rule) <= prior) return false;
            // A switch can be pressed again at any time. Send the player back when a later step needs its other position.
            for (int j = i + 1; j < steps.Length; j++)
            {
                if (steps[j].Kind == TaskStepKind.Wait || manager.GetObject(steps[j].ObjectId) is not PalaceTaskObject next) continue;
                var action = System.Array.Find(next.Rules, r => r.RuleId == steps[j].RuleId);
                if (action?.Requirements != null && System.Array.Exists(action.Requirements,
                        r => (r.ObjectId == step.ObjectId || next == fixture && string.IsNullOrEmpty(r.ObjectId)) && fixture.Undone(rule, r)) &&
                    !Done(manager, steps, j)) return false;
            }
            return true;
        }

        /// <summary>The next thing to find or act on. The journal draws Subject (and Onto) and writes only Place.</summary>
        internal struct Clue
        {
            internal string Label, Place;
            /// <summary>What to do now, in one short sentence.</summary>
            internal string Say;
            internal Vector3 Point;
            /// <summary>What to look for, or the matching tool already in hand.</summary>
            internal Component Subject;
            /// <summary>Where the held Subject goes. Null while it still has to be found.</summary>
            internal Component Onto;
            internal bool Waiting;
            /// <summary>HUD pictogram of the action, such as "wipe" or "turn".</summary>
            internal string Gesture;
            /// <summary>The step works only with nothing in the active hand.</summary>
            internal bool EmptyHand;
            internal string Text => Label + " · " + Place;
        }

        /// <summary>
        /// Pictogram for a rule, or null when the rule is unknown. The action itself is always "hold E" or "hold F";
        /// this only tells what that hold will do.
        /// </summary>
        internal static string Gesture(TaskRule rule) => rule?.RuleId switch
        {
            "remove_old" when rule.RequiredToolId == "wrench" => "turn",
            "remove_core" or "remove_old" or "remove_bottle" or "remove_damaged_bulb" or "remove_old_cloth" or
                "take_out_bag" or "clear_items" or "move_pot" => "grab",
            "close_valve" or "open_valve" or "tighten_joint" or "open_tap" or "close_tap" or "test_flow" or
                "turn_knob1" or "turn_knob2" or "turn_lock" or "open_cap" or "close_cap" => "turn",
            "agent_apply" or "apply_soap" or "apply_agent" or "apply_cleaner" or "spray" or "pour_soap" or "pour_water" or
                "pour_glass" or "fill_kettle" or "add_water" or "water" or "rinse" => "pour",
            "scrub" or "wipe" or "wipe_table" or "wipe_painting" or "wipe_frame" or "clean_edges" or "mop" or "mop_puddle" or
                "dry" or "sweep" or "pull_sheet" or "spread_quilt" or "spread_cloth" => "wipe",
            "align_roll" or "align_slots" or "align_setting" or "align_cloth" or "align_pillows" or "arrange" or
                "adjust_wood" or "adjust_bouquet" or "slide_left" or "slide_right" => "align",
            "confirm_off" or "confirm_flames" or "check_missing" or "check_locked" or "test_lights" => "look",
            "flush" or "pump_test" or "start_heater" or "turn_off_heater" or "turn_off" or "turn_on" => "use",
            "open_bin" or "open_door" or "open_drawer" or "open_cabinet" or "open_closet" => "open",
            "close_bin" or "close_door" or "close_drawer" or "close_cabinet" or "close_closet" or "push_closed" => "close",
            "install_roll" or "install_seal" or "install_bottle" or "install_new_bag" or "install_flour" or "install_sugar" or
                "install_new_cloth" or "install_tieback" or "install_bulb" or "insert_new" or "deposit_bag" or "deposit_old" or
                "dip_mop" or "load_sink" or "to_rack" or "return_pot" or "return_cloth" or "return_bottle" or "bring_bottle" or
                "place_kettle" or "place_teapot" or "place_cups" or "place_plate" or "place_cutlery" or "place_glass" or
                "place_napkin" or "place_cup" or "place_pillow" or "add_tea" or "add_wood" or "deliver_tray" or
                "hang_clothes" or "fold_clothes" or "position_ladder" => "fit",
            _ => null
        };

        internal static Clue Describe(PalaceTaskManager manager, TaskDefinitionData task, int i, Item active, Item other)
        {
            var step = task.Steps[i];
            var target = manager.GetObject(step.ObjectId);
            var clue = new Clue();
            string suffix = "";
            if (step.Kind == TaskStepKind.Wait)
            {
                clue.Point = ((Component)manager.GetObject(task.Steps[i+1].ObjectId)).transform.position;
                clue.Label = "等待";
                clue.Say = "等它完成";
                clue.Waiting = true;
            }
            else if (target is PalaceTaskMovable prop)
            {
                bool carried = active == prop.PhysicalItem || other == prop.PhysicalItem;
                clue.Point = carried ? prop.TargetPosition : prop.PhysicalItem.transform.position;
                clue.Gesture = carried ? "drop" : "grab";
                clue.Label = prop.DisplayName;
                clue.Say = carried ? $"把{prop.DisplayName}放回原位" : $"捡起{prop.DisplayName}";
                clue.Subject = prop.PhysicalItem;
            }
            else
            {
                var fixture = (PalaceTaskObject)target;
                Component model = fixture.Source ? fixture.Source : fixture;
                clue.Point = fixture.AimPoint;
                clue.Label = fixture.DisplayName;
                clue.Subject = model;
                var rule = System.Array.Find(fixture.Rules, r => r.RuleId == step.RuleId);
                clue.Gesture = Gesture(rule) ?? "use";
                clue.Say = rule?.Prompt ?? fixture.DisplayName;
                bool isDoor = false;
                if (fixture.Source && fixture.Source.TryGetComponent<HingedContainer>(out var door) &&
                    step.RuleId is "open_cabinet" or "close_cabinet" or "open_closet" or "close_closet")
                {
                    isDoor = true;
                    clue.Point = door.IsOpen ? door.Hinges[0].position : door.Shape.bounds.center;
                    if (door.Locked && manager.AvailableKey() is Item key)
                    {
                        clue.Label = "万能钥匙";
                        clue.Subject = key;
                        if (active != key && other != key)
                        {
                            clue.Point = key.transform.position;
                            clue.Gesture = "grab";
                            clue.Say = "上锁了，先拿万能钥匙";
                        }
                        else
                        {
                            clue.Onto = model;
                            clue.Gesture = "unlock";
                            clue.Say = "用万能钥匙开锁";
                        }
                    }
                }
                else if (!string.IsNullOrEmpty(step.ToolId))
                {
                    clue.Label = manager.SupplyName(task.TaskId, step.ToolId);
                    var held = PalaceTaskObject.Matches(step.ToolId,active) ? active : PalaceTaskObject.Matches(step.ToolId,other) ? other : null;
                    if (held != null)
                    {
                        clue.Subject = held;
                        clue.Onto = model;
                    }
                    else if (manager.Supply(task.TaskId,step.ToolId) is Item supply)
                    {
                        clue.Subject = supply;
                        clue.Gesture = "grab";
                        clue.Say = $"去拿{clue.Label}";
                        clue.Point = supply.transform.position;
                        if (supply.PickupContainer && supply.transform.IsChildOf(supply.PickupContainer.transform)) suffix = "柜内";
                        else if (step.ToolId == "water_can") suffix = "置物架";
                    }
                    else clue.Subject = null;
                }
                // Cabinet doors open with either hand, whatever it holds.
                else clue.EmptyHand = !isDoor;
                if (step.RuleId is "turn_off" or "turn_on" or "open_tap" or "close_tap" && fixture.Fault is { } fault)
                {
                    clue.Point = fault.AimPoint;
                    clue.Subject = fault;
                    clue.Gesture = "turn";
                    clue.EmptyHand = false;
                    clue.Say = $"{fixture.DisplayName}坏了，先修好它";
                }
            }
            clue.Place = manager.RoomAt(clue.Point,task.Area) + suffix;
            return clue;
        }
    }
}
