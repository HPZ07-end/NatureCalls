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

        private void Start()
        {
            // Replace the fixed, backwards-facing ID signs with the projected HUD.
            var sign = transform.Find("Task id " + TaskId);
            if (sign != null && sign.TryGetComponent<TextMesh>(out var text))
                text.GetComponent<Renderer>().enabled = false;
        }

        // Mesh coordinates are baked into each original interaction volume.
        // Swap geometry in place so held visuals, animation and task references stay intact.
        internal static void ApplyModels(PalaceTaskManager manager)
        {
            var library = Resources.Load<GameObject>("PalaceTaskModels");
            if (library == null) { Debug.LogError("Missing PalaceTaskModels", manager); return; }
            var models = new Dictionary<string, MeshFilter>();
            foreach (var source in library.GetComponentsInChildren<MeshFilter>(true))
                models[source.name] = source;
            var palette = new Dictionary<string, Material>();
            foreach (var renderer in manager.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (material != null) palette.TryAdd(material.name, material);

            void Fit(Transform part, string key)
            {
                if (!models.TryGetValue(key, out var source) || source.sharedMesh == null)
                {
                    Debug.LogError("Missing Palace task mesh " + key, part);
                    return;
                }
                var target = part.GetComponent<MeshRenderer>();
                var slots = source.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var name = slots[i] != null ? slots[i].name.Replace("Duty_", "") : "";
                    slots[i] = palette.TryGetValue(name, out var material) ? material : target.sharedMaterial;
                }
                part.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                target.sharedMaterials = slots;
            }

            // A small task hit area beside the authored control leaves the original component intact.
            var anchors = manager.GetComponentsInChildren<Transform>(true);
            var tables = manager.GetComponentsInChildren<PlaceableItem>(true);
            void Anchor(PalaceTaskObject fixture, string name, float x, float z, float height, float width = .34f)
            {
                var at = new Vector3(x, 1.8f + height, z);
                Transform nearest = null;
                float best = 1.55f;
                foreach (var candidate in anchors)
                {
                    if (candidate.name != name) continue;
                    float d = Vector2.Distance(new Vector2(x,z), new Vector2(candidate.position.x, candidate.position.z));
                    if (d >= best) continue;
                    nearest = candidate;
                    best = d;
                }
                var previous = fixture.transform.position;
                fixture.Reuse(nearest, at, new Vector3(width, .32f, .28f));
                // State overlays are siblings of their proxies, so they need the same translation.
                foreach (var visual in fixture.Visuals)
                    if (visual.Target != null) visual.Target.transform.position += fixture.transform.position - previous;
            }
            var stations = manager.GetComponentsInChildren<PalaceTaskStation>(true);
            foreach (var station in stations)
            {
                foreach (var tool in station.GetComponentsInChildren<PalaceTaskTool>(true))
                {
                    Fit(tool.transform, tool.ToolId);
                    station.Stow(tool);
                    if (tool.HomePosition.y - tool.FloorY > .87f)
                        foreach (var table in tables)
                        {
                            if (table.name is not ("DiningTable" or "Worktable")) continue;
                            var bounds = table.GetComponent<BoxCollider>().bounds;
                            var point = tool.HomePosition;
                            point.y = bounds.center.y;
                            if (bounds.Contains(point)) { tool.RestOn(table); break; }
                        }
                }
                foreach (var prop in station.GetComponentsInChildren<PalaceTaskMovable>(true))
                    Fit(prop.transform, prop.ObjectId);
                foreach (var fixture in station.GetComponentsInChildren<PalaceTaskObject>(true))
                {
                    Fit(fixture.transform, fixture.ObjectId);
                    switch (fixture.ObjectId)
                    {
                        case "ba01_toilet": Anchor(fixture,"Toilet",7.04f,24.94f,.64f,.26f); break;
                        case "ba02_toilet": Anchor(fixture,"Toilet",7.04f,24.54f,.64f,.26f); break;
                        case "ba04_bucket": Anchor(fixture,"Bucket",7.35f,20,.54f); break;
                        case "ba05_faucet": Anchor(fixture,"Sink",.45f,20.50f,1.08f); break;
                        case "ba07_mirror": Anchor(fixture,"Mirror",-.64f,20.50f,1.63f); break;
                        case "ba09_tub": Anchor(fixture,"Bath",.75f,25.90f,.8f); break;
                        case "ba10_tap": Anchor(fixture,"Sink",.44f,20.84f,1.02f,.24f); break;
                        case "ki01_sink": Anchor(fixture,"Sink",17.04f,26.78f,1.03f); break;
                        case "ki04_sink": Anchor(fixture,"Sink",17.04f,27.24f,.64f); break;
                        case "be01_bed": Anchor(fixture,"Bed",-13.76f,23,.96f,.5f); break;
                        case "be02_wardrobe": Anchor(fixture,"Wardrobe",-5.97f,25.85f,1.3f); break;
                        case "be03_mirror": Anchor(fixture,"Mirror",-1.4f,19.5f,1.32f); break;
                        case "ba08_disposal": fixture.transform.position = new Vector3(4.31f,2.15f,27.31f); break;
                        case "ha07_waste": fixture.transform.position = new Vector3(-5.28f,2.1f,16.50f); break;
                    }
                    var support = fixture.transform.Find("Station base");
                    var fixtureBottom = fixture.GetComponent<MeshRenderer>().bounds.min.y;
                    if (fixtureBottom < station.FloorY - .003f)
                    {
                        fixture.transform.position += Vector3.up * (station.FloorY - fixtureBottom);
                        Physics.SyncTransforms();
                    }
                    if (support != null)
                    {
                        var bottom = fixture.GetComponent<MeshRenderer>().bounds.min.y;
                        if (bottom <= station.FloorY + .002f) support.GetComponent<MeshRenderer>().enabled = false;
                        else Fit(support, "stand");
                    }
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
                        Fit(overlay, fixture.ObjectId + "_state");
                    }
                }
            }
            // Hard-coded shelf heights drifted as the procedural models changed. Resolve the real surface once,
            // so kitchen tools, cloths and buckets rest on their counter/cabinet instead of sinking into them.
            foreach (var station in stations)
            {
                if (station.TaskId == null || !station.TaskId.StartsWith("KI-")) continue;
                foreach (var tool in station.GetComponentsInChildren<PalaceTaskTool>(true))
                    SnapToSupport(tool);
            }
        }

        private static void SnapToSupport(PalaceTaskTool tool)
        {
            var renderer = tool.GetComponent<MeshRenderer>();
            if (renderer == null) return;
            var bounds = renderer.bounds;
            float originY = bounds.max.y + .6f;
            var hits = Physics.RaycastAll(new Ray(new Vector3(bounds.center.x, originY, bounds.center.z), Vector3.down),
                originY - (bounds.min.y - .35f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            float top = float.NegativeInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.transform.IsChildOf(tool.transform) || hit.normal.y < .9f) continue;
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
                var bottom = tool.GetComponent<MeshRenderer>().bounds.min.y;
                tool.HomePosition = new Vector3(x, tool.FloorY + height + tool.transform.position.y - bottom, z);
                tool.transform.position = tool.HomePosition;
            }
            switch (TaskId)
            {
                case "BA-01": Put(id == "detergent" ? 7.46f : 7.71f, 26.94f); break;
                case "BA-02": Put(5.45f, 19.15f); break;
                case "BA-03": Put(5.46f, 19.48f); break;
                case "BA-04": Put(4.47f, 19.43f); break;
                case "BA-05":
                    if (id == "seal_ring") Put(3.78f, 19.57f, 1.13f);
                    else Put(4.48f, 19.82f);
                    break;
                case "BA-06": Put(4.48f, 26.78f); break;
                case "BA-07": Put(3.78f, id == "cloth" ? 20.61f : 20.39f, 1.13f); break;
                case "BA-08":
                    if (id == "bag_full") Put(4.48f, 21.92f);
                    else Put(.48f, 27.49f);
                    break;
                case "BA-09": Put(id == "detergent" ? 3.56f : id == "drain_plug" ? 3.88f : 4.19f, 18.58f); break;
                case "BA-10": Put(3.78f, 19.82f, 1.13f); break;
                case "KI-01": Put(12.20f, id == "sponge" ? 24.07f : 24.49f, .96f); break;
                case "KI-02":
                    if (id == "pot") Put(13.65f, 26.15f, .9f);
                    else Put(11.99f, id == "cloth" ? 25.24f : 25.56f);
                    break;
                case "KI-03": Put(id == "ingredient_sugar" ? 12.89f : 13.23f, 19.07f); break;
                case "KI-04": Put(id == "wrench" ? 13.65f : 13.96f, 19.22f); break;
                case "KI-06": Put(id == "mop" ? 11.98f : id == "cloth" ? 12.20f : 12.48f, 26.73f); break;
                case "KI-07": Put(16.91f, id == "tea_leaves" ? 19.88f : 20.26f); break;
                case "DI-01":
                    Put((id switch { "plate" => 16.07f, "cutlery" => 16.28f, "glass" => 16.53f, _ => 16.82f }) + i * (id == "cutlery" ? .1f : 0),
                        17.3f + (id == "cutlery" ? .14f : i * .3f), 1.13f);
                    break;
                case "DI-02":
                    if (id == "cloth") Put(17.15f,17.45f,1.13f);
                    else Put(14.6f, 13.55f, .91f);
                    break;
                case "DI-04": Put(-17.5f + (id == "plate" ? -.26f : id == "cup" ? .25f : .1f), (id == "cutlery" ? 39.81f : 40.36f) + i*.34f, id == "plate" ? .901f : id == "cutlery" ? .91f : .89f); break;
                case "DI-05": Put(id == "dirty_plate" ? -17.68f : -17.27f, 34.77f + i*.48f, id == "dirty_plate" ? .901f : .89f); break;
                case "DI-06":
                    if (id == "new_tablecloth") Put(-17.5f, 34.05f, .91f);
                    else Put(-17.5f, 37.92f, .91f);
                    break;
                case "DI-07": Put(-17.5f, 36.23f, .91f); break;
                case "BE-02":
                    if (id == "folded_clothes") Put(-16.7f, 20.55f + i*.9f, 1.13f);
                    else Put(-5.04f, 27.55f - i*.28f);
                    break;
                case "BE-03": Put(-9.48f + (id == "cloth" ? .65f : 0), 18.57f, 1.13f); break;
                case "BE-04": Put(27.18f,31,1.13f); break;
                case "BE-05": Put(28.02f,31,1.13f); break;
                case "HA-01": Put(-6.26f,5.39f,1.13f); break;
                case "HA-03": Put(-6.9f,14.30f+i*.22f,1.13f); break;
                case "HA-04":
                    if (id is "cloth" or "detergent") Put(6.7f+(id=="cloth" ? -.46f : .46f),5.39f,1.13f);
                    else Put(4.03f+(id=="mop" ? .26f : 0),.53f);
                    break;
                case "HA-07":
                    if (id=="fresh_bouquet") Put(-6.9f,15.35f,1.13f);
                    else Put(-7.49f,15.58f);
                    break;
            }
        }
    }

    // Boundaries count authored actions, including repeated strokes and waits.
    // The journal only observes those actions. It never grants completion.
    internal static class PalaceTaskHint
    {
        internal static (int End, string Goal)[] Goals(string task) => task switch
        {
            "BA-01" => new[] { (1,"软化积垢"), (4,"瓷面洁净"), (5,"水路畅通") },
            "BA-02" => new[] { (4,"松动堵塞"), (5,"排除异物"), (6,"恢复冲水") },
            "BA-03" => new[] { (1,"清出空芯"), (2,"备好新卷"), (3,"出纸顺畅") },
            "BA-04" => new[] { (1,"备好湿拖具"), (4,"地面不再湿滑") },
            "BA-05" => new[] { (1,"隔断水源"), (3,"恢复密封"), (5,"接头复位并通水"), (6,"确认不再滴漏") },
            "BA-06" => new[] { (2,"取出空瓶"), (3,"补足余量"), (5,"瓶身归位"), (6,"出液正常") },
            "BA-07" or "BE-03" => new[] { (1,"松解水垢"), (4,"镜面无痕") },
            "BA-08" => new[] { (2,"清空旧袋"), (3,"废物送走"), (5,"换袋封盖") },
            "BA-09" => new[] { (5,"缸壁洁净"), (6,"洗去残液"), (7,"封住排水口"), (10,"水位合适且停水") },
            "BA-10" => new[] { (1,"露出滤口"), (4,"清除缠绕物"), (5,"盖板归位"), (7,"排水顺畅") },
            "KI-01" => new[] { (2,"收拢浸泡"), (6,"洗净油渍"), (8,"冲净泡沫"), (12,"餐具沥干") },
            "KI-02" => new[] { (2,"灶面冷却腾空"), (6,"油垢清净"), (7,"锅具归位") },
            "KI-03" => new[] { (2,"核对缺货"), (4,"补齐食材"), (6,"分格收好") },
            "KI-04" => new[] { (3,"断水排查"), (4,"排除堵塞"), (6,"接头与柜门复位"), (8,"通水验漏") },
            "KI-05" => new[] { (1,"左侧停火"), (2,"右侧停火"), (3,"检查余焰") },
            "KI-06" => new[] { (3,"清除残渣"), (5,"清除油迹"), (7,"地面干爽") },
            "KI-07" => new[] { (3,"生火备水"), (6,"茶汤沏好"), (10,"茶具随盘送达"), (11,"热源关闭") },
            "DI-01" => new[] { (2,"盘碟到席"), (4,"刀叉成对"), (8,"杯巾齐备"), (9,"席位齐整") },
            "DI-02" => new[] { (1,"清空桌面"), (4,"去尽污迹"), (5,"布巾归位") },
            "DI-03" => new[] { (1,"第一把椅子归位"), (2,"第二把椅子归位") },
            "DI-04" => new[] { (3,"补齐盘碟"), (5,"补齐杯具"), (7,"补齐刀叉"), (9,"收柜理席") },
            "DI-05" => new[] { (4,"收回旧盘"), (8,"收回旧餐具") },
            "DI-06" => new[] { (2,"撤下旧布"), (3,"换上净布"), (5,"布面平整对齐") },
            "DI-07" => new[] { (2,"取来饮品"), (4,"杯中有余"), (5,"酒瓶归位") },
            "BE-01" => new[] { (1,"床单平整"), (2,"被面舒展"), (5,"枕头成对齐整") },
            "BE-02" => new[] { (2,"清点柜内空间"), (4,"外衣挂好"), (6,"叠衣入屉"), (8,"柜门合拢") },
            "BE-04" => new[] { (2,"左帘收拢"), (4,"右帘收拢"), (5,"帘束固定") },
            "BE-05" => new[] { (1,"炉膛就绪"), (4,"柴火充足"), (5,"火势稳定"), (6,"护门闭合") },
            "BE-06" or "HA-02" => new[] { (1,"边缘平展，纹路对正") },
            "HA-01" => new[] { (2,"画面洁净"), (4,"框饰无尘"), (6,"边缘无垢") },
            "HA-03" => new[] { (2,"断电并稳住梯架"), (4,"坏灯移除"), (6,"灯位补齐"), (8,"复电验亮") },
            "HA-04" => new[] { (4,"除去浮尘"), (6,"擦净石面"), (7,"地面干爽") },
            "HA-05" => new[] { (1,"窗扇合拢"), (2,"锁扣归位"), (3,"不再漏风") },
            "HA-06" => new[] { (1,"花瓶归位"), (2,"烛台归位") },
            "HA-07" => new[] { (2,"撤走枯花"), (3,"瓶中添水"), (4,"新花入瓶"), (5,"花枝舒展") },
            _ => System.Array.Empty<(int, string)>()
        };
        internal static string Clue(string task, string tool) => (task,tool) switch
        {
            ("BA-01",_) => "瓷器专用的清洁品，通常留在厕间北角。",
            ("BA-02",_) => "更衣间南柜收着处理堵塞的长柄工具。",
            ("BA-03",_) => "备用的纸怕潮，南门内侧有块干燥的墙角。",
            ("BA-04",_) => "厕间南面是湿清洁用具的归处。",
            (_, "wrench") => "维修用具通常归在浴室侧柜，或本区备品架边。",
            ("BA-05",_) => "接缝里的小零件，常和柜上的备品放一起。",
            ("BA-06",_) => "浴室东北角还有没开封的备品。",
            ("BA-07",_) => "盥洗柜上的小瓶旁，常有柔软的布料。",
            ("BA-08","bag_full") => "旧袋还在桶边等着清运。",
            ("BA-08",_) => "浴缸北侧的干处留着成卷备品。",
            ("BA-09",_) => "照料浴缸的东西收在浴室南墙一带。",
            ("BA-10",_) => "盥洗柜台面上有件细长小工具。",
            ("KI-01",_) => "备餐台西头是洗涤用品的归处。",
            ("KI-02","pot") => "锅具在备餐台一带周转。",
            ("KI-02",_) => "厨房西架下留着去油的用品。",
            ("KI-03",_) => "从储藏间南排货架查起。",
            ("KI-04",_) => "更衣间南柜常备长柄工具，储藏间南架也有备件。",
            ("KI-06" or "HA-04","mop") => "湿拖具在厕间南侧集中清洗。",
            ("KI-06",_) => "西北炉边的空隙常收清扫用具。",
            ("KI-07",_) => "茶水备品怕烟，收在储藏间东架前。",
            ("DI-01",_) => "净餐具由餐厅北墙的边柜周转。",
            ("DI-02","cloth") => "餐厅边柜的尽头留着布巾。",
            ("DI-02" or "DI-06","crockery" or "tableware_set") => "上一轮的席面还没撤干净。",
            ("DI-04",_) => "宴会厅北桌的尽头备着多余席具。",
            ("DI-05",_) => "宴会厅南桌还有上一席的痕迹。",
            ("DI-06",_) => "南桌尽头有叠好的宴会用布。",
            ("DI-07",_) => "宴会厅两张长桌相接处常留着酒水。",
            ("BE-02","hanging_clothes") => "更衣间北面的行李旁有散落衣物。",
            ("BE-02",_) => "寝宫西柜旁还有叠好的衣物。",
            ("BE-03",_) => "寝宫南柜收着擦拭梳妆用具的东西。",
            ("BE-04" or "BE-05",_) => "套房北墙的边柜保管着细小配件。",
            ("HA-01",_) => "西边柜的花饰旁常备除尘布。",
            ("HA-03",_) => "会客厅西柜备着易碎的替换件。",
            ("HA-04","broom") => "南面长凳尽头倚着长柄清扫用具。",
            ("HA-04",_) => "门厅东柜上有保养石面的用品。",
            ("HA-07",_) => "会客厅西边花饰附近能找到花艺用品。",
            _ => "留意本区的边柜与收纳处。"
        };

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
            int prior = 0;
            for (int j = 0; j < i; j++)
                if (steps[j].ObjectId == step.ObjectId && steps[j].RuleId == step.RuleId) prior++;
            return fixture.Uses(rule) > prior;
        }

        internal static string Describe(PalaceTaskManager manager, TaskDefinitionData task, int i,
            Item active, Item other, out Vector3 point)
        {
            var step = task.Steps[i];
            if (step.Kind == TaskStepKind.Wait)
            {
                point = ((Component)manager.GetObject(task.Steps[i+1].ObjectId)).transform.position;
                return "下一步：等待过程自行完成，无需按键。\n线索：" +
                    (task.TaskId == "BA-09" ? "水声未止，留意水位。" : "炉火正旺，沸水才出茶香。");
            }
            var target = manager.GetObject(step.ObjectId);
            if (target is PalaceTaskMovable prop)
            {
                bool carrying = active == prop || other == prop;
                point = carrying ? prop.TargetPosition : prop.transform.position;
                if (!carrying) return $"下一步：走到{prop.DisplayName}旁，对准它短按 E 拾取；再搬到地面旧印处面向标记，短按 E 放下。\n线索：{prop.DisplayName}与周围的摆设不太协调。";
                if (other == prop) return $"下一步：按 Tab 切换到另一只手，再面向地面旧印，短按 E 放下{prop.DisplayName}。";
                var forward = prop.TargetRotation * Vector3.forward;
                var player = prop.PickedUpBy.transform;
                var stand = point - forward * prop.PlacementDistance;
                stand.y = prop.FloorY;
                if (Vector3.Distance(player.position, stand) > prop.PositionTolerance * .65f)
                {
                    point = stand;
                    return $"下一步：面向旧印从正面靠近{prop.DisplayName}的落点，对准地面短按 E 放下，再调整站位与朝向。\n线索：地面留有旧印。";
                }
                var angle = Vector3.SignedAngle(player.forward, forward, Vector3.up);
                if (Mathf.Abs(angle) > 5)
                    return $"下一步：微调站位与朝向（{prop.DisplayName}需与旧印对齐）。\n线索：{(angle > 0 ? "纹路偏向右边。" : "纹路偏向左边。")}";
                return $"下一步：对准地面旧印短按 E 放下{prop.DisplayName}，保持纹路与边缘对齐。\n线索：边缘和旧印已对齐。";
            }
            var fixture = (PalaceTaskObject)target;
            point = fixture.transform.position;
            var rule = System.Array.Find(fixture.Rules, r => r.RuleId == step.RuleId);
            var operation = rule != null && !string.IsNullOrEmpty(rule.Prompt) ? rule.Prompt : "完成这一步";
            if (string.IsNullOrEmpty(step.ToolId))
                return active == null
                    ? $"下一步：空手对准{fixture.DisplayName}，按住 E「{operation}」。"
                    : $"下一步：先腾空当前手（对准可放置处短按 E 放下，或长按 E 投掷），再对准{fixture.DisplayName}按住 E「{operation}」。";
            if (PalaceTaskObject.Matches(step.ToolId, active))
                return $"下一步：用激活手对准{fixture.DisplayName}，按住 E「{operation}」。\n线索：手中的物件与{fixture.DisplayName}的痕迹相符。";
            if (PalaceTaskObject.Matches(step.ToolId, other))
                return $"下一步：按 Tab 切换到另一只手，再对准{fixture.DisplayName}按住 E「{operation}」。\n线索：线索就在另一只手里。";
            return $"下一步：找到合适的工具后对准它短按 E 拾取（每手一件）；按 Tab 选好激活手，再对准{fixture.DisplayName}按住 E「{operation}」。\n线索：{Clue(task.TaskId, step.ToolId)}";
        }
    }
}
