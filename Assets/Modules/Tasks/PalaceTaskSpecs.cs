using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Tasks
{
    public sealed class TaskObjectSpec
    {
        public string ObjectId;
        public string DisplayName;
        public string MeshName;
        public Vector3 LocalPosition = new Vector3(0, .8f, 0);
        public Vector3 Size = new Vector3(.38f, .38f, .38f);
        public int Shape;
        public Color Color = Color.gray;
        public TaskField[] Fields = new TaskField[0];
        public TaskRule[] Rules = new TaskRule[0];
        public TaskAutoChange[] AutoChanges = new TaskAutoChange[0];
        public bool HasVisual;
        public string VisualField;
        public float VisualThreshold;
        public bool VisualVisibleWhenAbove = true;
        public Vector3 VisualLocalPosition;
        public Vector3 VisualScale = new Vector3(.2f, .2f, .2f);
        public int VisualShape;
        public Color VisualColor = new Color(.35f, .22f, .1f);
    }

    public sealed class TaskToolSpec
    {
        public string ObjectId;
        public string ToolId;
        public string DisplayName;
        public Vector3 LocalPosition = new Vector3(.4f, .2f, .3f);
        public Vector3 Scale = new Vector3(.14f, .14f, .14f);
        public int Shape;
        public Color Color = new Color(.75f, .7f, .5f);
    }

    public sealed class TaskMovableSpec
    {
        public string ObjectId;
        public string DisplayName;
        public Vector3 HomeLocal;
        public float HomeYaw;
        public Vector3 TargetLocal;
        public float TargetYaw;
        public float PositionTolerance = .35f;
        public float RotationTolerance = 20f;
        public Vector3 Size = new Vector3(.45f, .9f, .45f);
        public int Shape;
        public Color Color = new Color(.55f, .38f, .24f);
        public bool FloorOnly = true;
        public float InitialFoldLevel = 60f;
        public float FoldThreshold = 5f;
    }

    public sealed class TaskStationSpec
    {
        public string TaskId;
        public string TaskName;
        public string Area;
        public string Description;
        public string TaskType;
        public string Room;
        public Vector3 Position;
        public List<TaskObjectSpec> Objects = new List<TaskObjectSpec>();
        public List<TaskToolSpec> Tools = new List<TaskToolSpec>();
        public List<TaskMovableSpec> Movables = new List<TaskMovableSpec>();
        public List<TaskCondition> Conditions = new List<TaskCondition>();
        public List<TaskStep> Steps = new List<TaskStep>();
    }

    /// <summary>Authoritative data definitions for all 37 Buckingham Palace servant tasks (no rewards or bonus).</summary>
    public static class PalaceTaskSpecs
    {
        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out var color);
            return color;
        }

        private static TaskField F(string name, float initial, float min = -999999f, float max = 999999f)
            => new TaskField { Name = name, Initial = initial, Min = min, Max = max };

        private static TaskRequirement Req(string objectId, string field, TaskCompare compare, float value)
            => new TaskRequirement { ObjectId = objectId, Field = field, Compare = compare, Value = value };

        private static TaskRequirement[] R(params TaskRequirement[] values) => values;

        private static TaskRuleChange Add(string field, float value)
            => new TaskRuleChange { Field = field, Value = value };

        private static TaskRuleChange Set(string field, float value)
            => new TaskRuleChange { Field = field, Set = true, Value = value };

        private static TaskRuleChange[] C(params TaskRuleChange[] values) => values;

        private static TaskAutoChange Auto(string field, float rate, float min, float max, params TaskRequirement[] whileConditions)
            => new TaskAutoChange { Field = field, RatePerSecond = rate, Min = min, Max = max, While = whileConditions };

        private static TaskCondition Cond(string label, string objectId, string field, TaskCompare compare, float value)
            => new TaskCondition { Label = label, ObjectId = objectId, Field = field, Compare = compare, Value = value };

        private static TaskStep Step(string objectId, string ruleId, string toolId = "")
            => new TaskStep { Kind = TaskStepKind.Action, ObjectId = objectId, RuleId = ruleId, ToolId = toolId };

        private static TaskStep MoveStep(string objectId)
            => new TaskStep { Kind = TaskStepKind.Move, ObjectId = objectId };

        private static TaskStep WaitStep(float seconds)
            => new TaskStep { Kind = TaskStepKind.Wait, WaitSeconds = seconds };

        private static TaskRule Rule(string id, string prompt, string tool, TaskRequirement[] requirements, TaskRuleChange[] changes, bool consume = false, bool release = false)
            => new TaskRule
            {
                RuleId = id,
                Prompt = prompt,
                RequiredToolId = string.IsNullOrEmpty(tool) ? "hand" : tool,
                ConsumeTool = consume,
                ReleaseHeld = release,
                Requirements = requirements ?? new TaskRequirement[0],
                Changes = changes ?? new TaskRuleChange[0]
            };

        private static TaskStationSpec Station(string id, string name, string area, string description, string type, string room, float x, float z)
        {
            float elevation = room == "Entrance hall" ? 0f : 1.8f;
            return new TaskStationSpec
            {
                TaskId = id,
                TaskName = name,
                Area = area,
                Description = description,
                TaskType = type,
                Room = room,
                Position = new Vector3(x, elevation, z)
            };
        }

        private static TaskObjectSpec Obj(TaskStationSpec station, string id, string display, string mesh, Vector3 local, Vector3 size, Color color, TaskField[] fields, TaskRule[] rules, params TaskAutoChange[] autos)
        {
            var spec = new TaskObjectSpec
            {
                ObjectId = id,
                DisplayName = display,
                MeshName = mesh,
                LocalPosition = local,
                Size = size,
                Color = color,
                Fields = fields ?? new TaskField[0],
                Rules = rules ?? new TaskRule[0],
                AutoChanges = autos ?? new TaskAutoChange[0]
            };
            station.Objects.Add(spec);
            return spec;
        }

        private static TaskObjectSpec Visual(TaskObjectSpec spec, string field, float threshold, bool visibleAbove, Color color, Vector3 local, Vector3 scale, int shape = 0)
        {
            spec.HasVisual = true;
            spec.VisualField = field;
            spec.VisualThreshold = threshold;
            spec.VisualVisibleWhenAbove = visibleAbove;
            spec.VisualColor = color;
            spec.VisualLocalPosition = local;
            spec.VisualScale = scale;
            spec.VisualShape = shape;
            return spec;
        }

        private static void Tool(TaskStationSpec station, string toolId, string display, Vector3 local, Color color, int shape = 0, Vector3? scale = null)
        {
            station.Tools.Add(new TaskToolSpec
            {
                ToolId = toolId,
                DisplayName = display,
                LocalPosition = local,
                Color = color,
                Shape = shape,
                Scale = scale ?? new Vector3(.16f, .16f, .16f)
            });
        }

        private static void Movable(TaskStationSpec station, string id, string display, Vector3 homeLocal, float homeYaw, Vector3 targetLocal, float targetYaw, Vector3 size, Color color, float positionTolerance = .35f, float rotationTolerance = 20f, float foldLevel = 60f, float foldThreshold = 5f, int shape = 0)
        {
            station.Movables.Add(new TaskMovableSpec
            {
                ObjectId = id,
                DisplayName = display,
                HomeLocal = homeLocal,
                HomeYaw = homeYaw,
                TargetLocal = targetLocal,
                TargetYaw = targetYaw,
                Size = size,
                Color = color,
                PositionTolerance = positionTolerance,
                RotationTolerance = rotationTolerance,
                InitialFoldLevel = foldLevel,
                FoldThreshold = foldThreshold,
                Shape = shape
            });
        }

        public static List<TaskStationSpec> Build()
        {
            var all = new List<TaskStationSpec>();
            Color cream = Hex("#E8E0CF");
            Color porcelain = Hex("#F2F2EA");
            Color steel = Hex("#B8C0C6");
            Color brass = Hex("#C9A75B");
            Color water = Hex("#4E9BC4");
            Color dirt = Hex("#6B4A2F");
            Color cloth = Hex("#B6C7D4");
            Color wood = Hex("#8A5A33");
            Color leaf = Hex("#5B8A4A");
            Color flame = Hex("#E8792E");
            Color clothRed = Hex("#9E3A3A");

            // ----------------------------- Bathroom / WC (BA-01 .. BA-10) -----------------------------
            {
                var s = Station("BA-01", "清洁马桶", "厕所与浴室", "给马桶涂抹清洁剂，用马桶刷擦净所有污渍区域，然后按下冲水按钮。", "清洁", "WC", 7.40f, 23.45f);
                var toilet = Obj(s, "ba01_toilet", "马桶", "Toilet station", new Vector3(0, .55f, 0), new Vector3(.5f, .65f, .6f), porcelain,
                    new[] { F("DirtLevel", 100, 0, 100), F("RegionsRemaining", 3, 0, 3), F("AgentApplied", 0, 0, 1), F("FlushSucceeded", 0, 0, 1), F("Usable", 1, 0, 1) },
                    new[]
                    {
                        Rule("agent_apply", "将清洁剂涂抹在污渍上", "detergent", R(Req("", "AgentApplied", TaskCompare.Less, 1), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Set("AgentApplied", 1))),
                        Rule("scrub", "用马桶刷擦洗污渍", "toilet_brush", R(Req("", "AgentApplied", TaskCompare.GreaterOrEqual, 1), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Add("DirtLevel", -34), Add("RegionsRemaining", -1))),
                        Rule("flush", "按下冲水按钮", "hand", R(Req("", "FlushSucceeded", TaskCompare.Less, 1)), C(Set("FlushSucceeded", 1)))
                    });
                Visual(toilet, "DirtLevel", 0, true, dirt, new Vector3(0, .18f, 0), new Vector3(.28f, .06f, .28f), 2);
                Tool(s, "detergent", "清洁剂", new Vector3(-.38f, .55f, .25f), Hex("#4E8FC4"), 1, new Vector3(.12f, .22f, .12f));
                Tool(s, "toilet_brush", "马桶刷", new Vector3(-.38f, .35f, 0), brass, 1, new Vector3(.08f, .5f, .08f));
                s.Conditions.AddRange(new[]
                {
                    Cond("清洁度达标", "ba01_toilet", "DirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("所有指定污渍已清理", "ba01_toilet", "RegionsRemaining", TaskCompare.LessOrEqual, 0),
                    Cond("冲水成功", "ba01_toilet", "FlushSucceeded", TaskCompare.GreaterOrEqual, 1),
                    Cond("马桶处于可使用状态", "ba01_toilet", "Usable", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[] { Step("ba01_toilet", "agent_apply", "detergent"), Step("ba01_toilet", "scrub", "toilet_brush"), Step("ba01_toilet", "scrub", "toilet_brush"), Step("ba01_toilet", "scrub", "toilet_brush"), Step("ba01_toilet", "flush") });
                all.Add(s);
            }
            {
                var s = Station("BA-02", "疏通马桶", "厕所与浴室", "拿皮搋子对准排水口反复按压，清除堵塞物并测试冲水。", "维修", "WC", 5.50f, 22.35f);
                var toilet = Obj(s, "ba02_toilet", "堵塞马桶", "Toilet station", new Vector3(0, .55f, 0), new Vector3(.5f, .65f, .6f), porcelain,
                    new[] { F("IsBlocked", 1, 0, 1), F("BlockageCount", 1, 0, 1), F("WaterLevel", 100, 0, 100), F("PressCount", 0, 0, 4), F("FlushSucceeded", 0, 0, 1) },
                    new[]
                    {
                        Rule("plunge", "用皮搋子对准排水口按压", "plunger", R(Req("", "IsBlocked", TaskCompare.GreaterOrEqual, 1), Req("", "PressCount", TaskCompare.Less, 4)), C(Add("PressCount", 1))),
                        Rule("clear_blockage", "清除堵塞物", "plunger", R(Req("", "PressCount", TaskCompare.GreaterOrEqual, 4), Req("", "IsBlocked", TaskCompare.GreaterOrEqual, 1)), C(Set("IsBlocked", 0), Set("BlockageCount", 0), Set("WaterLevel", 15))),
                        Rule("flush_test", "按下冲水按钮测试", "hand", R(Req("", "IsBlocked", TaskCompare.Less, 1), Req("", "FlushSucceeded", TaskCompare.Less, 1)), C(Set("FlushSucceeded", 1)))
                    });
                Visual(toilet, "WaterLevel", 40, true, water, new Vector3(0, .32f, 0), new Vector3(.34f, .05f, .34f));
                Tool(s, "plunger", "皮搋子", new Vector3(.38f, .35f, 0), Hex("#8B4B3A"), 1, new Vector3(.1f, .45f, .1f));
                s.Conditions.AddRange(new[]
                {
                    Cond("堵塞解除", "ba02_toilet", "IsBlocked", TaskCompare.LessOrEqual, 0),
                    Cond("堵塞物已移除", "ba02_toilet", "BlockageCount", TaskCompare.LessOrEqual, 0),
                    Cond("水位恢复正常", "ba02_toilet", "WaterLevel", TaskCompare.LessOrEqual, 40),
                    Cond("冲水测试成功", "ba02_toilet", "FlushSucceeded", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[] { Step("ba02_toilet", "plunge", "plunger"), Step("ba02_toilet", "plunge", "plunger"), Step("ba02_toilet", "plunge", "plunger"), Step("ba02_toilet", "plunge", "plunger"), Step("ba02_toilet", "clear_blockage", "plunger"), Step("ba02_toilet", "flush_test") });
                all.Add(s);
            }
            {
                var s = Station("BA-03", "更换厕纸", "厕所与浴室", "取下空纸芯，取新厕纸卷安装到纸架，并调整好出纸方向。", "搬运与补充", "WC", 5.45f, 26.70f);
                var holder = Obj(s, "ba03_holder", "厕纸架", "Paper holder", new Vector3(0, .95f, 0), new Vector3(.38f, .28f, .2f), steel,
                    new[] { F("Installed", 0, 0, 1), F("PaperRemaining", 0, 0, 100), F("OldRemoved", 0, 0, 1), F("SlotAligned", 0, 0, 1), F("HolderNormal", 1, 0, 1) },
                    new[]
                    {
                        Rule("remove_core", "取下空纸芯", "hand", R(Req("", "OldRemoved", TaskCompare.Less, 1)), C(Set("OldRemoved", 1))),
                        Rule("install_roll", "将新厕纸卷安装到纸架", "paper_roll", R(Req("", "OldRemoved", TaskCompare.GreaterOrEqual, 1), Req("", "Installed", TaskCompare.Less, 1)), C(Set("Installed", 1), Set("PaperRemaining", 40)), true),
                        Rule("align_roll", "调整厕纸卷方向", "hand", R(Req("", "Installed", TaskCompare.GreaterOrEqual, 1), Req("", "SlotAligned", TaskCompare.Less, 1)), C(Set("SlotAligned", 1)))
                    });
                Visual(holder, "OldRemoved", 0, false, Hex("#C7B89C"), new Vector3(0, .05f, 0), new Vector3(.24f, .12f, .12f), 1);
                Tool(s, "paper_roll", "新厕纸卷", new Vector3(.35f, .65f, .15f), cream, 1, new Vector3(.13f, .14f, .13f));
                s.Conditions.AddRange(new[]
                {
                    Cond("新厕纸卷已安装", "ba03_holder", "Installed", TaskCompare.GreaterOrEqual, 1),
                    Cond("厕纸卷处于正确槽位", "ba03_holder", "SlotAligned", TaskCompare.GreaterOrEqual, 1),
                    Cond("厕纸余量充足", "ba03_holder", "PaperRemaining", TaskCompare.GreaterOrEqual, 20),
                    Cond("厕纸架状态正常", "ba03_holder", "HolderNormal", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[] { Step("ba03_holder", "remove_core"), Step("ba03_holder", "install_roll", "paper_roll"), Step("ba03_holder", "align_roll") });
                all.Add(s);
            }
            {
                var s = Station("BA-04", "清理地面积水", "厕所与浴室", "把拖把放入水桶浸湿，拖净所有积水区域并达到安全湿度。", "清洁", "Bathroom", 2.0f, 21.8f);
                var bucket = Obj(s, "ba04_bucket", "拖把桶", "Bucket station", new Vector3(.65f, .22f, .15f), new Vector3(.32f, .35f, .32f), steel,
                    new[] { F("MopWet", 0, 0, 1) },
                    new[] { Rule("dip_mop", "将拖把放入水桶", "mop", R(Req("", "MopWet", TaskCompare.Less, 1)), C(Set("MopWet", 1))) });
                var floor = Obj(s, "ba04_floor", "积水地面", "Puddle patch", new Vector3(0, .04f, 0), new Vector3(1.1f, .05f, .8f), cream,
                    new[] { F("PuddleCount", 3, 0, 3), F("WetnessLevel", 100, 0, 100), F("RegionsRemaining", 3, 0, 3) },
                    new[] { Rule("mop_puddle", "用拖把擦除积水", "mop", R(Req("ba04_bucket", "MopWet", TaskCompare.GreaterOrEqual, 1), Req("", "PuddleCount", TaskCompare.Greater, 0)), C(Add("PuddleCount", -1), Add("WetnessLevel", -35), Add("RegionsRemaining", -1))) });
                Visual(floor, "PuddleCount", 0, true, water, new Vector3(0, .03f, 0), new Vector3(.85f, .02f, .6f));
                Tool(s, "mop", "拖把", new Vector3(-.45f, .2f, .25f), cloth, 1, new Vector3(.1f, .55f, .1f));
                s.Conditions.AddRange(new[]
                {
                    Cond("所有指定积水区域已处理", "ba04_floor", "PuddleCount", TaskCompare.LessOrEqual, 0),
                    Cond("湿度达到安全标准", "ba04_floor", "WetnessLevel", TaskCompare.LessOrEqual, 10),
                    Cond("指定清洁区域全部完成", "ba04_floor", "RegionsRemaining", TaskCompare.LessOrEqual, 0),
                    Cond("拖把已在水桶浸湿", "ba04_bucket", "MopWet", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[] { Step("ba04_bucket", "dip_mop", "mop"), Step("ba04_floor", "mop_puddle", "mop"), Step("ba04_floor", "mop_puddle", "mop"), Step("ba04_floor", "mop_puddle", "mop") });
                all.Add(s);
            }
            {
                var s = Station("BA-05", "修理水龙头", "厕所与浴室", "先关闭供水阀，用扳手拆下旧密封件并安装新密封圈、拧紧接头，恢复供水并开水测试。", "维修", "Bathroom", -.35f, 21.7f);
                var valve = Obj(s, "ba05_valve", "供水阀门", "Valve wheel", new Vector3(0, 1.05f, .25f), new Vector3(.24f, .24f, .18f), brass,
                    new[] { F("ValveOpen", 1, 0, 1) },
                    new[]
                    {
                        Rule("close_valve", "关闭供水阀门", "hand", R(Req("", "ValveOpen", TaskCompare.Greater, 0)), C(Set("ValveOpen", 0))),
                        Rule("open_valve", "恢复供水", "hand", R(Req("", "ValveOpen", TaskCompare.Less, 1), Req("ba05_faucet", "SealInstalled", TaskCompare.GreaterOrEqual, 1), Req("ba05_faucet", "JointFixed", TaskCompare.GreaterOrEqual, 1)), C(Set("ValveOpen", 1)))
                    });
                var faucet = Obj(s, "ba05_faucet", "漏水水龙头", "Faucet repair", new Vector3(0, .72f, -.25f), new Vector3(.4f, .32f, .3f), steel,
                    new[] { F("OldSealRemoved", 0, 0, 1), F("SealInstalled", 0, 0, 1), F("JointFixed", 0, 0, 1), F("LeakRate", 100, 0, 100), F("WaterFlowTestPassed", 0, 0, 1) },
                    new[]
                    {
                        Rule("remove_old", "用扳手拆卸损坏的连接件", "wrench", R(Req("ba05_valve", "ValveOpen", TaskCompare.LessOrEqual, 0), Req("", "OldSealRemoved", TaskCompare.Less, 1)), C(Set("OldSealRemoved", 1))),
                        Rule("install_seal", "安装新密封圈", "seal_ring", R(Req("ba05_valve", "ValveOpen", TaskCompare.LessOrEqual, 0), Req("", "OldSealRemoved", TaskCompare.GreaterOrEqual, 1), Req("", "SealInstalled", TaskCompare.Less, 1)), C(Set("SealInstalled", 1), Set("LeakRate", 0)), true),
                        Rule("tighten_joint", "重新固定管道连接处", "wrench", R(Req("ba05_valve", "ValveOpen", TaskCompare.LessOrEqual, 0), Req("", "SealInstalled", TaskCompare.GreaterOrEqual, 1), Req("", "JointFixed", TaskCompare.Less, 1)), C(Set("JointFixed", 1))),
                        Rule("test_flow", "打开水龙头进行测试", "hand", R(Req("ba05_valve", "ValveOpen", TaskCompare.GreaterOrEqual, 1), Req("", "SealInstalled", TaskCompare.GreaterOrEqual, 1), Req("", "JointFixed", TaskCompare.GreaterOrEqual, 1), Req("", "LeakRate", TaskCompare.LessOrEqual, 0)), C(Set("WaterFlowTestPassed", 1)))
                    });
                Visual(faucet, "LeakRate", 0, true, water, new Vector3(.22f, -.15f, 0), new Vector3(.05f, .35f, .05f), 1);
                Tool(s, "wrench", "扳手", new Vector3(.42f, .5f, .25f), steel, 0, new Vector3(.1f, .07f, .32f));
                Tool(s, "seal_ring", "新密封圈", new Vector3(.42f, .35f, -.1f), Hex("#3A3A3A"), 1, new Vector3(.13f, .05f, .13f));
                s.Conditions.AddRange(new[]
                {
                    Cond("密封圈安装正确", "ba05_faucet", "SealInstalled", TaskCompare.GreaterOrEqual, 1),
                    Cond("管道连接已固定", "ba05_faucet", "JointFixed", TaskCompare.GreaterOrEqual, 1),
                    Cond("供水已恢复", "ba05_valve", "ValveOpen", TaskCompare.GreaterOrEqual, 1),
                    Cond("漏水停止", "ba05_faucet", "LeakRate", TaskCompare.LessOrEqual, 0),
                    Cond("水流测试通过", "ba05_faucet", "WaterFlowTestPassed", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ba05_valve", "close_valve"), Step("ba05_faucet", "remove_old", "wrench"), Step("ba05_faucet", "install_seal", "seal_ring"),
                    Step("ba05_faucet", "tighten_joint", "wrench"), Step("ba05_valve", "open_valve"), Step("ba05_faucet", "test_flow")
                });
                all.Add(s);
            }
            {
                var s = Station("BA-06", "补充洗手液", "厕所与浴室", "取下空瓶，打开瓶盖，倒入补充装，盖好并装回洗手液架，按压泵头测试。", "搬运与补充", "Bathroom", .55f, 18.65f);
                var bottle = Obj(s, "ba06_bottle", "洗手液瓶", "Soap bottle", new Vector3(0, .95f, 0), new Vector3(.26f, .42f, .22f), Hex("#D9E6D1"),
                    new[] { F("SoapAmount", 0, 0, 100), F("BottleInstalled", 1, 0, 1), F("CapOpen", 0, 0, 1), F("PumpDispenseTestPassed", 0, 0, 1), F("Overflow", 0, 0, 100) },
                    new[]
                    {
                        Rule("remove_bottle", "取下洗手液瓶", "hand", R(Req("", "BottleInstalled", TaskCompare.GreaterOrEqual, 1)), C(Set("BottleInstalled", 0))),
                        Rule("open_cap", "打开瓶盖", "hand", R(Req("", "BottleInstalled", TaskCompare.Less, 1), Req("", "CapOpen", TaskCompare.Less, 1)), C(Set("CapOpen", 1))),
                        Rule("pour_soap", "倒入洗手液补充装", "soap_refill", R(Req("", "CapOpen", TaskCompare.GreaterOrEqual, 1), Req("", "SoapAmount", TaskCompare.Less, 80)), C(Set("SoapAmount", 100))),
                        Rule("close_cap", "盖好瓶盖", "hand", R(Req("", "CapOpen", TaskCompare.GreaterOrEqual, 1), Req("", "SoapAmount", TaskCompare.GreaterOrEqual, 80)), C(Set("CapOpen", 0))),
                        Rule("install_bottle", "将瓶体安装回洗手液架", "hand", R(Req("", "SoapAmount", TaskCompare.GreaterOrEqual, 80), Req("", "BottleInstalled", TaskCompare.Less, 1), Req("", "CapOpen", TaskCompare.LessOrEqual, 0)), C(Set("BottleInstalled", 1))),
                        Rule("pump_test", "按压泵头测试出液", "hand", R(Req("", "BottleInstalled", TaskCompare.GreaterOrEqual, 1), Req("", "SoapAmount", TaskCompare.GreaterOrEqual, 80), Req("", "CapOpen", TaskCompare.LessOrEqual, 0), Req("", "PumpDispenseTestPassed", TaskCompare.Less, 1)), C(Set("PumpDispenseTestPassed", 1)))
                    });
                Tool(s, "soap_refill", "洗手液补充罐", new Vector3(.38f, .55f, .22f), Hex("#9CC7A4"), 1, new Vector3(.16f, .26f, .16f));
                s.Conditions.AddRange(new[]
                {
                    Cond("洗手液达到指定容量", "ba06_bottle", "SoapAmount", TaskCompare.GreaterOrEqual, 80),
                    Cond("瓶体安装正确", "ba06_bottle", "BottleInstalled", TaskCompare.GreaterOrEqual, 1),
                    Cond("按压泵出液测试通过", "ba06_bottle", "PumpDispenseTestPassed", TaskCompare.GreaterOrEqual, 1),
                    Cond("无明显溢出", "ba06_bottle", "Overflow", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ba06_bottle", "remove_bottle"), Step("ba06_bottle", "open_cap"), Step("ba06_bottle", "pour_soap", "soap_refill"),
                    Step("ba06_bottle", "close_cap"), Step("ba06_bottle", "install_bottle"), Step("ba06_bottle", "pump_test")
                });
                all.Add(s);
            }
            {
                var s = Station("BA-07", "清洁镜子", "厕所与浴室", "用喷雾清洁剂喷在镜面上，再用抹布逐区擦净所有水渍和指纹。", "清洁", "Bathroom", -.35f, 27.35f);
                var mirror = Obj(s, "ba07_mirror", "浴室镜", "Mirror panel", new Vector3(0, 1.18f, 0), new Vector3(.62f, .85f, .1f), Hex("#BCD5DE"),
                    new[] { F("DirtLevel", 100, 0, 100), F("RegionsRemaining", 3, 0, 3), F("Sprayed", 0, 0, 1) },
                    new[]
                    {
                        Rule("spray", "对镜面喷洒清洁剂", "spray_bottle", R(Req("", "Sprayed", TaskCompare.Less, 1)), C(Set("Sprayed", 1))),
                        Rule("wipe", "用抹布擦拭镜面区域", "cloth", R(Req("", "Sprayed", TaskCompare.GreaterOrEqual, 1), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Add("DirtLevel", -34), Add("RegionsRemaining", -1)))
                    });
                Visual(mirror, "DirtLevel", 0, true, Hex("#C6D3D8"), new Vector3(0, 0, -.07f), new Vector3(.5f, .7f, .02f));
                Tool(s, "spray_bottle", "喷雾清洁剂", new Vector3(.42f, .65f, .25f), Hex("#5A9CC9"), 1, new Vector3(.12f, .24f, .12f));
                Tool(s, "cloth", "抹布", new Vector3(.42f, .45f, .25f), cloth, 0, new Vector3(.22f, .05f, .18f));
                s.Conditions.AddRange(new[]
                {
                    Cond("镜面清洁度达标", "ba07_mirror", "DirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("所有镜面区域清洁达标", "ba07_mirror", "RegionsRemaining", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[] { Step("ba07_mirror", "spray", "spray_bottle"), Step("ba07_mirror", "wipe", "cloth"), Step("ba07_mirror", "wipe", "cloth"), Step("ba07_mirror", "wipe", "cloth") });
                all.Add(s);
            }
            {
                var s = Station("BA-08", "清理垃圾桶", "厕所与浴室", "打开垃圾桶，取出满垃圾袋送到垃圾收集点，装入新垃圾袋并关闭垃圾桶。", "搬运与补充", "Bathroom", 4.35f, 21.45f);
                var bin = Obj(s, "ba08_bin", "垃圾桶", "Trash bin", new Vector3(0, .35f, 0), new Vector3(.42f, .55f, .42f), steel,
                    new[] { F("BinOpen", 0, 0, 1), F("TrashCount", 10, 0, 10), F("BagRemoved", 0, 0, 1), F("NewBagInstalled", 0, 0, 1) },
                    new[]
                    {
                        Rule("open_bin", "打开垃圾桶", "hand", R(Req("", "BinOpen", TaskCompare.Less, 1)), C(Set("BinOpen", 1))),
                        Rule("take_out_bag", "取出装满的垃圾袋", "bag_full", R(Req("", "BinOpen", TaskCompare.GreaterOrEqual, 1), Req("", "BagRemoved", TaskCompare.Less, 1)), C(Set("BagRemoved", 1), Set("TrashCount", 0))),
                        Rule("install_new_bag", "安装新的垃圾袋", "new_bag", R(Req("", "BinOpen", TaskCompare.GreaterOrEqual, 1), Req("", "BagRemoved", TaskCompare.GreaterOrEqual, 1), Req("", "NewBagInstalled", TaskCompare.Less, 1)), C(Set("NewBagInstalled", 1)), true),
                        Rule("close_bin", "关闭垃圾桶", "hand", R(Req("", "NewBagInstalled", TaskCompare.GreaterOrEqual, 1), Req("", "BinOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("BinOpen", 0)))
                    });
                var disposal = Obj(s, "ba08_disposal", "垃圾收集点", "Disposal point", new Vector3(-.55f, .35f, -.35f), new Vector3(.5f, .5f, .45f), Hex("#5A635D"),
                    new[] { F("BagsDeposited", 0, 0, 5) },
                    new[] { Rule("deposit_bag", "将垃圾袋放入收集点", "bag_full", R(Req("", "BagsDeposited", TaskCompare.Less, 5)), C(Add("BagsDeposited", 1)), true) });
                Tool(s, "bag_full", "满垃圾袋", new Vector3(.35f, .45f, .2f), Hex("#6D7B80"), 2, new Vector3(.2f, .24f, .2f));
                Tool(s, "new_bag", "新垃圾袋卷", new Vector3(.55f, .35f, .25f), Hex("#3E6F9A"), 1, new Vector3(.14f, .16f, .14f));
                s.Conditions.AddRange(new[]
                {
                    Cond("原有垃圾已移除", "ba08_bin", "TrashCount", TaskCompare.LessOrEqual, 0),
                    Cond("新垃圾袋安装完成", "ba08_bin", "NewBagInstalled", TaskCompare.GreaterOrEqual, 1),
                    Cond("垃圾桶已关闭", "ba08_bin", "BinOpen", TaskCompare.LessOrEqual, 0),
                    Cond("旧垃圾袋已送至收集点", "ba08_disposal", "BagsDeposited", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ba08_bin", "open_bin"), Step("ba08_bin", "take_out_bag", "bag_full"), Step("ba08_disposal", "deposit_bag", "bag_full"),
                    Step("ba08_bin", "install_new_bag", "new_bag"), Step("ba08_bin", "close_bin")
                });
                all.Add(s);
            }
            {
                var s = Station("BA-09", "清洁并准备浴缸", "厕所与浴室", "涂抹清洁剂擦净浴缸、冲掉残留，安装浴缸塞并注水至目标区间后关闭水龙头。", "组合", "Bathroom", 4.05f, 27.05f);
                var tub = Obj(s, "ba09_tub", "浴缸", "Bathtub station", new Vector3(0, .35f, 0), new Vector3(.85f, .55f, 1.05f), porcelain,
                    new[] { F("DirtLevel", 100, 0, 100), F("RegionsRemaining", 4, 0, 4), F("AgentApplied", 0, 0, 1), F("Rinsed", 0, 0, 1), F("DrainPlugInstalled", 0, 0, 1), F("TapOpen", 0, 0, 1), F("WaterLevel", 0, 0, 100) },
                    new[]
                    {
                        Rule("agent_apply", "使用清洁剂清洁浴缸", "detergent", R(Req("", "AgentApplied", TaskCompare.Less, 1), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Set("AgentApplied", 1))),
                        Rule("scrub", "擦拭浴缸内壁", "bathtub_brush", R(Req("", "AgentApplied", TaskCompare.GreaterOrEqual, 1), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Add("DirtLevel", -25), Add("RegionsRemaining", -1))),
                        Rule("rinse", "冲洗清洁剂残留", "hand", R(Req("", "DirtLevel", TaskCompare.LessOrEqual, 0), Req("", "Rinsed", TaskCompare.Less, 1)), C(Set("Rinsed", 1))),
                        Rule("install_plug", "安装浴缸塞", "drain_plug", R(Req("", "Rinsed", TaskCompare.GreaterOrEqual, 1), Req("", "DrainPlugInstalled", TaskCompare.Less, 1)), C(Set("DrainPlugInstalled", 1)), true),
                        Rule("open_tap", "打开水龙头注水", "hand", R(Req("", "DrainPlugInstalled", TaskCompare.GreaterOrEqual, 1), Req("", "TapOpen", TaskCompare.Less, 1)), C(Set("TapOpen", 1))),
                        Rule("close_tap", "达到水位后关闭水龙头", "hand", R(Req("", "WaterLevel", TaskCompare.GreaterOrEqual, 40), Req("", "TapOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("TapOpen", 0)))
                    },
                    Auto("WaterLevel", 20, 0, 100, Req("", "TapOpen", TaskCompare.GreaterOrEqual, 1), Req("", "DrainPlugInstalled", TaskCompare.GreaterOrEqual, 1)));
                Visual(tub, "DirtLevel", 0, true, dirt, new Vector3(0, .22f, 0), new Vector3(.6f, .05f, .8f));
                Tool(s, "detergent", "清洁剂", new Vector3(-.55f, .25f, .35f), Hex("#4E8FC4"), 1, new Vector3(.12f, .22f, .12f));
                Tool(s, "bathtub_brush", "清洁刷", new Vector3(-.55f, .2f, -.25f), brass, 1, new Vector3(.09f, .45f, .09f));
                Tool(s, "drain_plug", "浴缸塞", new Vector3(.5f, .18f, .35f), Hex("#33393D"), 1, new Vector3(.14f, .08f, .14f));
                s.Conditions.AddRange(new[]
                {
                    Cond("浴缸洁净", "ba09_tub", "DirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("指定清洁区域全部完成", "ba09_tub", "RegionsRemaining", TaskCompare.LessOrEqual, 0),
                    Cond("浴缸塞已安装", "ba09_tub", "DrainPlugInstalled", TaskCompare.GreaterOrEqual, 1),
                    Cond("水位达到目标区间", "ba09_tub", "WaterLevel", TaskCompare.GreaterOrEqual, 40),
                    Cond("水位未超过目标区间", "ba09_tub", "WaterLevel", TaskCompare.LessOrEqual, 80),
                    Cond("水龙头已关闭", "ba09_tub", "TapOpen", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ba09_tub", "agent_apply", "detergent"), Step("ba09_tub", "scrub", "bathtub_brush"), Step("ba09_tub", "scrub", "bathtub_brush"),
                    Step("ba09_tub", "scrub", "bathtub_brush"), Step("ba09_tub", "scrub", "bathtub_brush"), Step("ba09_tub", "rinse"),
                    Step("ba09_tub", "install_plug", "drain_plug"), Step("ba09_tub", "open_tap"), WaitStep(3f), Step("ba09_tub", "close_tap")
                });
                all.Add(s);
            }
            {
                var s = Station("BA-10", "清理排水口", "厕所与浴室", "取下排水盖，用清洁工具取出毛发杂物，装回盖子并打开水龙头测试排水。", "组合", "Bathroom", 2.0f, 24.45f);
                var drain = Obj(s, "ba10_drain", "排水口", "Floor drain", new Vector3(0, .08f, 0), new Vector3(.42f, .1f, .42f), Hex("#67717A"),
                    new[] { F("BlockageCount", 3, 0, 3), F("CoverInstalled", 1, 0, 1), F("DrainageEfficiency", 20, 0, 100), F("TestPassed", 0, 0, 1) },
                    new[]
                    {
                        Rule("remove_cover", "取下排水盖", "hand", R(Req("", "CoverInstalled", TaskCompare.GreaterOrEqual, 1)), C(Set("CoverInstalled", 0))),
                        Rule("remove_hair", "用清洁工具取出毛发和杂物", "drain_tool", R(Req("", "CoverInstalled", TaskCompare.LessOrEqual, 0), Req("", "BlockageCount", TaskCompare.Greater, 0)), C(Add("BlockageCount", -1), Add("DrainageEfficiency", 27))),
                        Rule("install_cover", "重新安装排水盖", "hand", R(Req("", "BlockageCount", TaskCompare.LessOrEqual, 0), Req("", "CoverInstalled", TaskCompare.Less, 1)), C(Set("CoverInstalled", 1))),
                        Rule("drain_test", "打开水龙头进行排水测试", "hand", R(Req("", "CoverInstalled", TaskCompare.GreaterOrEqual, 1), Req("ba10_tap", "TapOpen", TaskCompare.GreaterOrEqual, 1), Req("", "BlockageCount", TaskCompare.LessOrEqual, 0), Req("", "TestPassed", TaskCompare.Less, 1)), C(Set("TestPassed", 1)))
                    });
                Visual(drain, "BlockageCount", 0, true, dirt, new Vector3(0, .04f, 0), new Vector3(.28f, .03f, .28f), 1);
                Obj(s, "ba10_tap", "测试水龙头", "Test tap", new Vector3(.45f, .95f, .1f), new Vector3(.22f, .25f, .2f), steel,
                    new[] { F("TapOpen", 0, 0, 1) },
                    new[]
                    {
                        Rule("open_tap", "打开水龙头", "hand", R(Req("ba10_drain", "CoverInstalled", TaskCompare.GreaterOrEqual, 1), Req("ba10_drain", "BlockageCount", TaskCompare.LessOrEqual, 0), Req("", "TapOpen", TaskCompare.Less, 1)), C(Set("TapOpen", 1))),
                        Rule("close_tap", "关闭水龙头", "hand", R(Req("", "TapOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("TapOpen", 0)))
                    });
                Tool(s, "drain_tool", "排水口清洁夹", new Vector3(-.4f, .16f, .2f), steel, 0, new Vector3(.08f, .06f, .28f));
                s.Conditions.AddRange(new[]
                {
                    Cond("堵塞物已清除", "ba10_drain", "BlockageCount", TaskCompare.LessOrEqual, 0),
                    Cond("排水盖安装正确", "ba10_drain", "CoverInstalled", TaskCompare.GreaterOrEqual, 1),
                    Cond("排水效率恢复正常", "ba10_drain", "DrainageEfficiency", TaskCompare.GreaterOrEqual, 100),
                    Cond("排水测试通过", "ba10_drain", "TestPassed", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ba10_drain", "remove_cover"), Step("ba10_drain", "remove_hair", "drain_tool"), Step("ba10_drain", "remove_hair", "drain_tool"),
                    Step("ba10_drain", "remove_hair", "drain_tool"), Step("ba10_drain", "install_cover"), Step("ba10_tap", "open_tap"), Step("ba10_drain", "drain_test")
                });
                all.Add(s);
            }

            // ----------------------------- Kitchen (KI-01 .. KI-07) -----------------------------
            {
                var s = Station("KI-01", "清洗餐具", "厨房", "把散落餐具放入水槽，加洗洁精用海绵擦净，开水龙头冲洗后放入沥水架。", "清洁", "Kitchen", 16.35f, 26.45f);
                var sink = Obj(s, "ki01_sink", "厨房水槽", "Sink station", new Vector3(-.45f, .85f, -.35f), new Vector3(.35f, .22f, .32f), steel,
                    new[] { F("TapOpen", 0, 0, 1) },
                    new[] { Rule("open_tap", "打开水龙头", "hand", R(Req("", "TapOpen", TaskCompare.Less, 1), Req("ki01_dishes", "DirtyCount", TaskCompare.LessOrEqual, 0), Req("ki01_dishes", "InSink", TaskCompare.GreaterOrEqual, 1)), C(Set("TapOpen", 1))) });
                var dishes = Obj(s, "ki01_dishes", "待洗餐具", "Dish stack", new Vector3(0, .85f, 0), new Vector3(.45f, .32f, .4f), porcelain,
                    new[] { F("DirtyCount", 4, 0, 4), F("CleanCount", 0, 0, 4), F("InSink", 0, 0, 1), F("SoapApplied", 0, 0, 1), F("Rinsed", 0, 0, 1), F("RackCount", 0, 0, 4) },
                    new[]
                    {
                        Rule("load_sink", "把散落餐具放入水槽", "hand", R(Req("", "DirtyCount", TaskCompare.GreaterOrEqual, 1), Req("", "InSink", TaskCompare.Less, 1)), C(Set("InSink", 1))),
                        Rule("apply_soap", "挤入洗洁精", "dish_soap", R(Req("", "InSink", TaskCompare.GreaterOrEqual, 1), Req("", "SoapApplied", TaskCompare.Less, 1)), C(Set("SoapApplied", 1))),
                        Rule("scrub", "使用海绵擦洗一件餐具", "sponge", R(Req("", "SoapApplied", TaskCompare.GreaterOrEqual, 1), Req("", "DirtyCount", TaskCompare.Greater, 0)), C(Add("DirtyCount", -1), Add("CleanCount", 1))),
                        Rule("rinse", "打开水龙头冲洗干净餐具", "hand", R(Req("ki01_sink", "TapOpen", TaskCompare.GreaterOrEqual, 1), Req("", "CleanCount", TaskCompare.GreaterOrEqual, 4), Req("", "Rinsed", TaskCompare.Less, 1)), C(Set("Rinsed", 1))),
                        Rule("to_rack", "将餐具放入沥水架指定位置", "hand", R(Req("", "Rinsed", TaskCompare.GreaterOrEqual, 1), Req("", "RackCount", TaskCompare.Less, 4)), C(Add("RackCount", 1)))
                    });
                Visual(dishes, "DirtyCount", 0, true, dirt, new Vector3(0, .18f, 0), new Vector3(.3f, .08f, .3f));
                Tool(s, "dish_soap", "洗洁精", new Vector3(.5f, .45f, .25f), Hex("#6DB5C8"), 1, new Vector3(.12f, .22f, .12f));
                Tool(s, "sponge", "海绵", new Vector3(.5f, .35f, .45f), Hex("#D4C36A"), 0, new Vector3(.18f, .08f, .14f));
                s.Conditions.AddRange(new[]
                {
                    Cond("所有指定餐具洁净", "ki01_dishes", "CleanCount", TaskCompare.GreaterOrEqual, 4),
                    Cond("每件餐具进入沥水位置", "ki01_dishes", "RackCount", TaskCompare.GreaterOrEqual, 4),
                    Cond("无指定餐具遗留在水槽", "ki01_dishes", "DirtyCount", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ki01_dishes", "load_sink"), Step("ki01_dishes", "apply_soap", "dish_soap"), Step("ki01_dishes", "scrub", "sponge"), Step("ki01_dishes", "scrub", "sponge"),
                    Step("ki01_dishes", "scrub", "sponge"), Step("ki01_dishes", "scrub", "sponge"), Step("ki01_sink", "open_tap"), Step("ki01_dishes", "rinse"),
                    Step("ki01_dishes", "to_rack"), Step("ki01_dishes", "to_rack"), Step("ki01_dishes", "to_rack"), Step("ki01_dishes", "to_rack")
                });
                all.Add(s);
            }
            {
                var s = Station("KI-02", "清理灶台", "厨房", "移开锅具并确认灶台关闭冷却，喷洒清洁剂用抹布擦净油污，再把锅具放回。", "清洁", "Kitchen", 13.65f, 26.15f);
                var stove = Obj(s, "ki02_stove", "厨房灶台", "Stove station", new Vector3(0, .8f, 0), new Vector3(.6f, .18f, .5f), steel,
                    new[] { F("StoveOn", 0, 0, 1), F("DirtLevel", 100, 0, 100), F("RegionsRemaining", 3, 0, 3), F("AgentApplied", 0, 0, 1), F("PotAside", 0, 0, 1), F("PotReturned", 0, 0, 1), F("Checked", 0, 0, 1) },
                    new[]
                    {
                        Rule("move_pot", "移开锅具", "pot", R(Req("", "PotAside", TaskCompare.Less, 1)), C(Set("PotAside", 1)), false, true),
                        Rule("confirm_off", "确认灶台关闭并冷却", "hand", R(Req("", "PotAside", TaskCompare.GreaterOrEqual, 1), Req("", "StoveOn", TaskCompare.LessOrEqual, 0), Req("", "Checked", TaskCompare.Less, 1)), C(Set("Checked", 1))),
                        Rule("apply_agent", "喷洒清洁剂", "detergent", R(Req("", "Checked", TaskCompare.GreaterOrEqual, 1), Req("", "DirtLevel", TaskCompare.Greater, 0), Req("", "AgentApplied", TaskCompare.Less, 1)), C(Set("AgentApplied", 1))),
                        Rule("wipe", "使用抹布擦拭灶台", "cloth", R(Req("", "AgentApplied", TaskCompare.GreaterOrEqual, 1), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Add("DirtLevel", -34), Add("RegionsRemaining", -1))),
                        Rule("return_pot", "将锅具放回指定位置", "pot", R(Req("", "DirtLevel", TaskCompare.LessOrEqual, 0), Req("", "PotAside", TaskCompare.GreaterOrEqual, 1), Req("", "PotReturned", TaskCompare.Less, 1)), C(Set("PotReturned", 1)), false, true)
                    });
                Visual(stove, "DirtLevel", 0, true, dirt, new Vector3(0, .12f, 0), new Vector3(.45f, .04f, .35f));
                Tool(s, "pot", "锅具", new Vector3(.25f, .75f, .0f), Hex("#4A4E52"), 1, new Vector3(.32f, .18f, .32f));
                Tool(s, "detergent", "清洁剂", new Vector3(-.45f, .35f, .25f), Hex("#4E8FC4"), 1, new Vector3(.12f, .22f, .12f));
                Tool(s, "cloth", "抹布", new Vector3(-.45f, .28f, .05f), cloth, 0, new Vector3(.22f, .05f, .18f));
                s.Conditions.AddRange(new[]
                {
                    Cond("灶台已关闭", "ki02_stove", "StoveOn", TaskCompare.LessOrEqual, 0),
                    Cond("灶台清洁区域达标", "ki02_stove", "DirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("所有指定清洁区域完成", "ki02_stove", "RegionsRemaining", TaskCompare.LessOrEqual, 0),
                    Cond("锅具已归位", "ki02_stove", "PotReturned", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ki02_stove", "move_pot", "pot"), Step("ki02_stove", "confirm_off"), Step("ki02_stove", "apply_agent", "detergent"),
                    Step("ki02_stove", "wipe", "cloth"), Step("ki02_stove", "wipe", "cloth"), Step("ki02_stove", "wipe", "cloth"), Step("ki02_stove", "return_pot", "pot")
                });
                all.Add(s);
            }
            {
                var s = Station("KI-03", "补充食材", "厨房", "打开储物柜检查缺少的食材，从仓储区取来对应食材放入指定储物格，然后关闭储物柜。", "搬运与补充", "Pantry", 16.25f, 21.55f);
                var cabinet = Obj(s, "ki03_cabinet", "食材储物柜", "Pantry cabinet", new Vector3(0, .9f, 0), new Vector3(.65f, .85f, .4f), wood,
                    new[] { F("CabinetOpen", 0, 0, 1), F("Checked", 0, 0, 1), F("IngredientCount", 0, 0, 2), F("MatchedSlots", 0, 0, 1) },
                    new[]
                    {
                        Rule("open_cabinet", "打开储物柜", "hand", R(Req("", "CabinetOpen", TaskCompare.Less, 1)), C(Set("CabinetOpen", 1))),
                        Rule("check_missing", "检查缺少的食材", "hand", R(Req("", "CabinetOpen", TaskCompare.GreaterOrEqual, 1), Req("", "Checked", TaskCompare.Less, 1)), C(Set("Checked", 1))),
                        Rule("install_flour", "将面粉放入对应储物格", "ingredient_flour", R(Req("", "CabinetOpen", TaskCompare.GreaterOrEqual, 1), Req("", "Checked", TaskCompare.GreaterOrEqual, 1), Req("", "IngredientCount", TaskCompare.Less, 2)), C(Add("IngredientCount", 1)), true),
                        Rule("install_sugar", "将糖放入对应储物格", "ingredient_sugar", R(Req("", "CabinetOpen", TaskCompare.GreaterOrEqual, 1), Req("", "Checked", TaskCompare.GreaterOrEqual, 1), Req("", "IngredientCount", TaskCompare.GreaterOrEqual, 1), Req("", "IngredientCount", TaskCompare.Less, 2), Req("ki03_cabinet", "MatchedSlots", TaskCompare.Less, 1)), C(Add("IngredientCount", 1)), true),
                        Rule("align_slots", "整理食材使其匹配储物格", "hand", R(Req("", "IngredientCount", TaskCompare.GreaterOrEqual, 2), Req("", "MatchedSlots", TaskCompare.Less, 1)), C(Set("MatchedSlots", 1))),
                        Rule("close_cabinet", "关闭储物柜", "hand", R(Req("", "IngredientCount", TaskCompare.GreaterOrEqual, 2), Req("", "MatchedSlots", TaskCompare.GreaterOrEqual, 1), Req("", "CabinetOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("CabinetOpen", 0)))
                    });
                Tool(s, "ingredient_flour", "面粉", new Vector3(.5f, .35f, .2f), cream, 0, new Vector3(.22f, .18f, .16f));
                Tool(s, "ingredient_sugar", "糖", new Vector3(.5f, .35f, -.1f), Hex("#E9E3D8"), 0, new Vector3(.2f, .16f, .16f));
                s.Conditions.AddRange(new[]
                {
                    Cond("指定食材数量达标", "ki03_cabinet", "IngredientCount", TaskCompare.GreaterOrEqual, 2),
                    Cond("食材类别与储物格匹配", "ki03_cabinet", "MatchedSlots", TaskCompare.GreaterOrEqual, 1),
                    Cond("储物柜已关闭", "ki03_cabinet", "CabinetOpen", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ki03_cabinet", "open_cabinet"), Step("ki03_cabinet", "check_missing"), Step("ki03_cabinet", "install_flour", "ingredient_flour"),
                    Step("ki03_cabinet", "install_sugar", "ingredient_sugar"), Step("ki03_cabinet", "align_slots"), Step("ki03_cabinet", "close_cabinet")
                });
                all.Add(s);
            }
            {
                var s = Station("KI-04", "修理水槽", "厨房", "关闭供水阀，打开水槽柜检查排水管，清除堵塞并重新固定接头，恢复供水后做排水测试。", "维修", "Kitchen", 16.55f, 24.85f);
                var valve = Obj(s, "ki04_valve", "厨房供水阀", "Valve wheel", new Vector3(-.3f, 1.0f, .2f), new Vector3(.24f, .24f, .18f), brass,
                    new[] { F("ValveOpen", 1, 0, 1) },
                    new[]
                    {
                        Rule("close_valve", "关闭供水阀门", "hand", R(Req("", "ValveOpen", TaskCompare.Greater, 0)), C(Set("ValveOpen", 0))),
                        Rule("open_valve", "恢复供水", "hand", R(Req("", "ValveOpen", TaskCompare.Less, 1), Req("ki04_sink", "JointFixed", TaskCompare.GreaterOrEqual, 1), Req("ki04_sink", "DrainBlocked", TaskCompare.LessOrEqual, 0)), C(Set("ValveOpen", 1)))
                    });
                var sink = Obj(s, "ki04_sink", "故障厨房水槽", "Sink repair", new Vector3(.15f, .75f, 0), new Vector3(.55f, .45f, .45f), steel,
                    new[] { F("CabinetOpen", 0, 0, 1), F("BlockageRemoved", 0, 0, 1), F("DrainBlocked", 1, 0, 1), F("Inspected", 0, 0, 1), F("JointFixed", 0, 0, 1), F("LeakRate", 100, 0, 100), F("DrainageTestPassed", 0, 0, 1) },
                    new[]
                    {
                        Rule("open_cabinet", "打开水槽下方柜门", "hand", R(Req("", "CabinetOpen", TaskCompare.Less, 1)), C(Set("CabinetOpen", 1))),
                        Rule("inspect_drain", "检查排水管", "hand", R(Req("", "CabinetOpen", TaskCompare.GreaterOrEqual, 1), Req("", "Inspected", TaskCompare.Less, 1)), C(Set("Inspected", 1))),
                        Rule("clear_blockage", "清除排水管堵塞物", "drain_auger", R(Req("ki04_valve", "ValveOpen", TaskCompare.LessOrEqual, 0), Req("", "Inspected", TaskCompare.GreaterOrEqual, 1), Req("", "DrainBlocked", TaskCompare.Greater, 0)), C(Set("BlockageRemoved", 1), Set("DrainBlocked", 0))),
                        Rule("fix_joint", "重新固定管道接头", "wrench", R(Req("ki04_valve", "ValveOpen", TaskCompare.LessOrEqual, 0), Req("", "BlockageRemoved", TaskCompare.GreaterOrEqual, 1), Req("", "JointFixed", TaskCompare.Less, 1)), C(Set("JointFixed", 1), Set("LeakRate", 0))),
                        Rule("close_cabinet", "关闭水槽下方柜门", "hand", R(Req("", "JointFixed", TaskCompare.GreaterOrEqual, 1), Req("", "CabinetOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("CabinetOpen", 0))),
                        Rule("test_drain", "恢复供水并进行排水测试", "hand", R(Req("ki04_valve", "ValveOpen", TaskCompare.GreaterOrEqual, 1), Req("", "JointFixed", TaskCompare.GreaterOrEqual, 1), Req("", "CabinetOpen", TaskCompare.LessOrEqual, 0), Req("", "DrainBlocked", TaskCompare.LessOrEqual, 0), Req("", "DrainageTestPassed", TaskCompare.Less, 1)), C(Set("DrainageTestPassed", 1)))
                    });
                Visual(sink, "LeakRate", 0, true, water, new Vector3(.22f, -.18f, 0), new Vector3(.05f, .3f, .05f), 1);
                Tool(s, "wrench", "扳手", new Vector3(-.5f, .25f, .25f), steel, 0, new Vector3(.1f, .07f, .32f));
                Tool(s, "drain_auger", "疏通器", new Vector3(-.5f, .22f, .42f), brass, 1, new Vector3(.08f, .42f, .08f));
                s.Conditions.AddRange(new[]
                {
                    Cond("水槽排水恢复通畅", "ki04_sink", "DrainBlocked", TaskCompare.LessOrEqual, 0),
                    Cond("管道接头固定", "ki04_sink", "JointFixed", TaskCompare.GreaterOrEqual, 1),
                    Cond("排水测试通过", "ki04_sink", "DrainageTestPassed", TaskCompare.GreaterOrEqual, 1),
                    Cond("漏水停止", "ki04_sink", "LeakRate", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ki04_valve", "close_valve"), Step("ki04_sink", "open_cabinet"), Step("ki04_sink", "inspect_drain"),
                    Step("ki04_sink", "clear_blockage", "drain_auger"), Step("ki04_sink", "fix_joint", "wrench"), Step("ki04_sink", "close_cabinet"),
                    Step("ki04_valve", "open_valve"), Step("ki04_sink", "test_drain")
                });
                all.Add(s);
            }
            {
                var s = Station("KI-05", "熄灭炉火", "厨房", "找到正在燃烧的两个灶眼，分别旋转旋钮至关闭位置，并确认火焰熄灭。", "设备操作", "Kitchen", 13.80f, 23.55f);
                var stove = Obj(s, "ki05_stove", "燃气灶", "Gas stove", new Vector3(0, .78f, 0), new Vector3(.55f, .25f, .45f), steel,
                    new[] { F("Burner1", 1, 0, 1), F("Burner2", 1, 0, 1), F("Flames", 2, 0, 2), F("Confirmed", 0, 0, 1) },
                    new[]
                    {
                        Rule("turn_knob1", "将左侧燃气旋钮旋转至关闭", "hand", R(Req("", "Burner1", TaskCompare.Greater, 0)), C(Set("Burner1", 0), Add("Flames", -1))),
                        Rule("turn_knob2", "将右侧燃气旋钮旋转至关闭", "hand", R(Req("", "Burner2", TaskCompare.Greater, 0)), C(Set("Burner2", 0), Add("Flames", -1))),
                        Rule("confirm_flames", "确认火焰已熄灭", "hand", R(Req("", "Burner1", TaskCompare.LessOrEqual, 0), Req("", "Burner2", TaskCompare.LessOrEqual, 0), Req("", "Flames", TaskCompare.LessOrEqual, 0), Req("", "Confirmed", TaskCompare.Less, 1)), C(Set("Confirmed", 1)))
                    });
                Visual(stove, "Flames", 0, true, flame, new Vector3(0, .18f, 0), new Vector3(.35f, .13f, .28f), 1);
                s.Conditions.AddRange(new[]
                {
                    Cond("所有指定灶眼关闭", "ki05_stove", "Burner1", TaskCompare.LessOrEqual, 0),
                    Cond("第二灶眼关闭", "ki05_stove", "Burner2", TaskCompare.LessOrEqual, 0),
                    Cond("火焰已熄灭", "ki05_stove", "Flames", TaskCompare.LessOrEqual, 0),
                    Cond("已确认熄灭", "ki05_stove", "Confirmed", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[] { Step("ki05_stove", "turn_knob1"), Step("ki05_stove", "turn_knob2"), Step("ki05_stove", "confirm_flames") });
                all.Add(s);
            }
            {
                var s = Station("KI-06", "清理厨房地面", "厨房", "用扫帚清扫食物残渣，用拖把清洁污渍，再用干布擦干积水。", "清洁", "Kitchen", 11.45f, 23.75f);
                var floor = Obj(s, "ki06_floor", "厨房地面", "Kitchen dirty floor", new Vector3(.1f, .04f, 0), new Vector3(.9f, .05f, .8f), cream,
                    new[] { F("DebrisCount", 3, 0, 3), F("DirtLevel", 100, 0, 100), F("WetnessLevel", 40, 0, 100), F("RegionsRemaining", 2, 0, 2) },
                    new[]
                    {
                        Rule("sweep", "用扫帚清扫食物残渣", "broom", R(Req("", "DebrisCount", TaskCompare.Greater, 0)), C(Add("DebrisCount", -1))),
                        Rule("mop", "用拖把清洁污渍", "mop", R(Req("", "DebrisCount", TaskCompare.LessOrEqual, 0), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Add("DirtLevel", -50), Add("RegionsRemaining", -1), Add("WetnessLevel", 30))),
                        Rule("dry", "用干布擦干残余水分", "cloth", R(Req("", "DirtLevel", TaskCompare.LessOrEqual, 0), Req("", "WetnessLevel", TaskCompare.Greater, 0)), C(Add("WetnessLevel", -50)))
                    });
                Visual(floor, "DebrisCount", 0, true, dirt, new Vector3(0, .03f, 0), new Vector3(.6f, .02f, .45f));
                Tool(s, "broom", "扫帚", new Vector3(.35f, .2f, .35f), wood, 1, new Vector3(.08f, .7f, .08f));
                Tool(s, "mop", "拖把", new Vector3(.2f, .2f, .35f), cloth, 1, new Vector3(.08f, .55f, .08f));
                Tool(s, "cloth", "干抹布", new Vector3(.05f, .16f, .35f), cloth, 0, new Vector3(.2f, .05f, .16f));
                s.Conditions.AddRange(new[]
                {
                    Cond("残渣已清除", "ki06_floor", "DebrisCount", TaskCompare.LessOrEqual, 0),
                    Cond("地面污渍达标", "ki06_floor", "DirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("没有积水", "ki06_floor", "WetnessLevel", TaskCompare.LessOrEqual, 10),
                    Cond("清洁区域全部完成", "ki06_floor", "RegionsRemaining", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ki06_floor", "sweep", "broom"), Step("ki06_floor", "sweep", "broom"), Step("ki06_floor", "sweep", "broom"),
                    Step("ki06_floor", "mop", "mop"), Step("ki06_floor", "mop", "mop"), Step("ki06_floor", "dry", "cloth"), Step("ki06_floor", "dry", "cloth")
                });
                all.Add(s);
            }
            {
                var s = Station("KI-07", "准备茶水", "厨房", "水壶装水放上加热底座烧开，茶壶放入茶叶并倒入热水，摆好茶杯和托盘，最后关闭加热设备。", "组合", "Pantry", 13.35f, 20.85f);
                var tea = Obj(s, "ki07_tea", "茶具组", "Tea service", new Vector3(0, .8f, 0), new Vector3(.55f, .4f, .45f), porcelain,
                    new[] { F("KettleFilled", 0, 0, 1), F("KettleOnHeater", 0, 0, 1), F("HeaterOn", 0, 0, 1), F("WaterTemperature", 20, 20, 100), F("TeaLeavesInPot", 0, 0, 1), F("HotWaterInPot", 0, 0, 1), F("TeapotOnTray", 0, 0, 1), F("CupsPlaced", 0, 0, 2), F("TrayDelivered", 0, 0, 1) },
                    new[]
                    {
                        Rule("fill_kettle", "拿水壶装水", "kettle", R(Req("", "KettleFilled", TaskCompare.Less, 1)), C(Set("KettleFilled", 1))),
                        Rule("place_kettle", "将水壶放到加热底座", "kettle", R(Req("", "KettleFilled", TaskCompare.GreaterOrEqual, 1), Req("", "KettleOnHeater", TaskCompare.Less, 1)), C(Set("KettleOnHeater", 1)), false, true),
                        Rule("start_heater", "启动加热", "hand", R(Req("", "KettleOnHeater", TaskCompare.GreaterOrEqual, 1), Req("", "HeaterOn", TaskCompare.Less, 1)), C(Set("HeaterOn", 1))),
                        Rule("add_tea", "将茶叶放入茶壶", "tea_leaves", R(Req("", "KettleOnHeater", TaskCompare.GreaterOrEqual, 1), Req("", "TeaLeavesInPot", TaskCompare.Less, 1)), C(Set("TeaLeavesInPot", 1)), true),
                        Rule("pour_water", "将热水倒入茶壶", "hand", R(Req("", "TeaLeavesInPot", TaskCompare.GreaterOrEqual, 1), Req("", "WaterTemperature", TaskCompare.GreaterOrEqual, 90), Req("", "HotWaterInPot", TaskCompare.Less, 1)), C(Set("HotWaterInPot", 1))),
                        Rule("place_teapot", "将茶壶摆放到托盘", "hand", R(Req("", "HotWaterInPot", TaskCompare.GreaterOrEqual, 1), Req("", "TeapotOnTray", TaskCompare.Less, 1)), C(Set("TeapotOnTray", 1))),
                        Rule("place_cups", "将茶杯摆放到托盘", "hand", R(Req("", "TeapotOnTray", TaskCompare.GreaterOrEqual, 1), Req("", "CupsPlaced", TaskCompare.Less, 2)), C(Add("CupsPlaced", 1))),
                        Rule("deliver_tray", "将托盘放到指定位置", "hand", R(Req("", "CupsPlaced", TaskCompare.GreaterOrEqual, 2), Req("", "TrayDelivered", TaskCompare.Less, 1)), C(Set("TrayDelivered", 1))),
                        Rule("turn_off_heater", "关闭加热设备", "hand", R(Req("", "HeaterOn", TaskCompare.GreaterOrEqual, 1), Req("", "WaterTemperature", TaskCompare.GreaterOrEqual, 90), Req("", "TrayDelivered", TaskCompare.GreaterOrEqual, 1)), C(Set("HeaterOn", 0)))
                    },
                    Auto("WaterTemperature", 30, 20, 100, Req("", "HeaterOn", TaskCompare.GreaterOrEqual, 1), Req("", "KettleOnHeater", TaskCompare.GreaterOrEqual, 1)));
                Visual(tea, "HeaterOn", 0, true, flame, new Vector3(0, .18f, 0), new Vector3(.2f, .1f, .2f), 1);
                Tool(s, "kettle", "水壶", new Vector3(.45f, .45f, .25f), steel, 1, new Vector3(.22f, .26f, .22f));
                Tool(s, "tea_leaves", "茶叶", new Vector3(.45f, .35f, -.1f), leaf, 0, new Vector3(.14f, .12f, .14f));
                s.Conditions.AddRange(new[]
                {
                    Cond("水温达到要求", "ki07_tea", "WaterTemperature", TaskCompare.GreaterOrEqual, 90),
                    Cond("茶壶中有茶叶", "ki07_tea", "TeaLeavesInPot", TaskCompare.GreaterOrEqual, 1),
                    Cond("茶壶中有热水", "ki07_tea", "HotWaterInPot", TaskCompare.GreaterOrEqual, 1),
                    Cond("指定数量茶杯已摆放", "ki07_tea", "CupsPlaced", TaskCompare.GreaterOrEqual, 2),
                    Cond("茶壶已摆放到托盘", "ki07_tea", "TeapotOnTray", TaskCompare.GreaterOrEqual, 1),
                    Cond("托盘位于指定位置", "ki07_tea", "TrayDelivered", TaskCompare.GreaterOrEqual, 1),
                    Cond("加热设备关闭", "ki07_tea", "HeaterOn", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ki07_tea", "fill_kettle", "kettle"), Step("ki07_tea", "place_kettle", "kettle"), Step("ki07_tea", "start_heater"),
                    Step("ki07_tea", "add_tea", "tea_leaves"), WaitStep(3f), Step("ki07_tea", "pour_water"), Step("ki07_tea", "place_teapot"),
                    Step("ki07_tea", "place_cups"), Step("ki07_tea", "place_cups"), Step("ki07_tea", "deliver_tray"), Step("ki07_tea", "turn_off_heater")
                });
                all.Add(s);
            }

            // ----------------------------- Dining hall (DI-01 .. DI-07) -----------------------------
            {
                var s = Station("DI-01", "布置餐桌", "宴会厅与餐厅", "从餐具柜取餐具，为指定座位摆放餐盘、刀叉、酒杯和餐巾，并调整对齐。", "位置调整", "Dining room", 11.95f, 17.15f);
                var table = Obj(s, "di01_table", "宴会餐桌", "Banquet table", new Vector3(0, .82f, 0), new Vector3(.85f, .12f, .75f), wood,
                    new[] { F("Plates", 0, 0, 2), F("Cutlery", 0, 0, 2), F("Glasses", 0, 0, 2), F("Napkins", 0, 0, 2), F("Aligned", 0, 0, 1) },
                    new[]
                    {
                        Rule("place_plate", "拿取餐盘放置到指定座位", "plate", R(Req("", "Plates", TaskCompare.Less, 2)), C(Add("Plates", 1)), true),
                        Rule("place_cutlery", "摆放刀叉", "cutlery", R(Req("", "Cutlery", TaskCompare.Less, 2)), C(Add("Cutlery", 1)), true),
                        Rule("place_glass", "摆放酒杯", "glass", R(Req("", "Glasses", TaskCompare.Less, 2)), C(Add("Glasses", 1)), true),
                        Rule("place_napkin", "放置餐巾", "napkin", R(Req("", "Napkins", TaskCompare.Less, 2)), C(Add("Napkins", 1)), true),
                        Rule("align_setting", "调整餐具位置和方向", "hand", R(Req("", "Plates", TaskCompare.GreaterOrEqual, 2), Req("", "Cutlery", TaskCompare.GreaterOrEqual, 2), Req("", "Glasses", TaskCompare.GreaterOrEqual, 2), Req("", "Napkins", TaskCompare.GreaterOrEqual, 2), Req("", "Aligned", TaskCompare.Less, 1)), C(Set("Aligned", 1)))
                    });
                Tool(s, "plate", "餐盘", new Vector3(-.5f, .45f, .3f), porcelain, 1, new Vector3(.24f, .04f, .24f));
                Tool(s, "plate", "餐盘", new Vector3(-.5f, .45f, 0), porcelain, 1, new Vector3(.24f, .04f, .24f));
                Tool(s, "cutlery", "刀叉", new Vector3(-.5f, .35f, -.3f), steel, 0, new Vector3(.06f, .03f, .3f));
                Tool(s, "cutlery", "刀叉", new Vector3(-.35f, .35f, -.3f), steel, 0, new Vector3(.06f, .03f, .3f));
                Tool(s, "glass", "酒杯", new Vector3(.45f, .45f, .3f), Hex("#BFD9E4"), 1, new Vector3(.1f, .2f, .1f));
                Tool(s, "glass", "酒杯", new Vector3(.45f, .45f, .1f), Hex("#BFD9E4"), 1, new Vector3(.1f, .2f, .1f));
                Tool(s, "napkin", "餐巾", new Vector3(.45f, .35f, -.25f), cream, 0, new Vector3(.16f, .03f, .16f));
                Tool(s, "napkin", "餐巾", new Vector3(.45f, .35f, -.45f), cream, 0, new Vector3(.16f, .03f, .16f));
                s.Conditions.AddRange(new[]
                {
                    Cond("每个指定座位均有餐盘", "di01_table", "Plates", TaskCompare.GreaterOrEqual, 2),
                    Cond("刀叉摆放正确", "di01_table", "Cutlery", TaskCompare.GreaterOrEqual, 2),
                    Cond("酒杯处于指定位置", "di01_table", "Glasses", TaskCompare.GreaterOrEqual, 2),
                    Cond("餐巾已放置", "di01_table", "Napkins", TaskCompare.GreaterOrEqual, 2),
                    Cond("餐具位置和方向已调整", "di01_table", "Aligned", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("di01_table", "place_plate", "plate"), Step("di01_table", "place_plate", "plate"), Step("di01_table", "place_cutlery", "cutlery"),
                    Step("di01_table", "place_cutlery", "cutlery"), Step("di01_table", "place_glass", "glass"), Step("di01_table", "place_glass", "glass"),
                    Step("di01_table", "place_napkin", "napkin"), Step("di01_table", "place_napkin", "napkin"), Step("di01_table", "align_setting")
                });
                all.Add(s);
            }
            {
                var s = Station("DI-02", "擦拭餐桌", "宴会厅与餐厅", "移走桌面物品，拿抹布擦拭桌面不同区域，擦净后把抹布放回指定位置。", "清洁", "Dining room", 17.0f, 7.2f);
                var table = Obj(s, "di02_table", "待擦餐桌", "Dining table", new Vector3(0, .78f, 0), new Vector3(.8f, .1f, .65f), wood,
                    new[] { F("ItemsCleared", 0, 0, 1), F("DirtLevel", 100, 0, 100), F("RegionsRemaining", 3, 0, 3), F("ClothReturned", 0, 0, 1) },
                    new[]
                    {
                        Rule("clear_items", "移走桌面物品", "crockery", R(Req("", "ItemsCleared", TaskCompare.Less, 1)), C(Set("ItemsCleared", 1)), false, true),
                        Rule("wipe_table", "擦拭桌面区域", "cloth", R(Req("", "ItemsCleared", TaskCompare.GreaterOrEqual, 1), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Add("DirtLevel", -34), Add("RegionsRemaining", -1))),
                        Rule("return_cloth", "将抹布放回指定位置", "cloth", R(Req("", "DirtLevel", TaskCompare.LessOrEqual, 0), Req("", "ClothReturned", TaskCompare.Less, 1)), C(Set("ClothReturned", 1)), false, true)
                    });
                Visual(table, "DirtLevel", 0, true, dirt, new Vector3(0, .08f, 0), new Vector3(.6f, .03f, .45f));
                Tool(s, "crockery", "桌面餐具", new Vector3(.35f, .72f, .15f), porcelain, 1, new Vector3(.25f, .12f, .25f));
                Tool(s, "cloth", "抹布", new Vector3(.45f, .35f, -.25f), cloth, 0, new Vector3(.22f, .05f, .18f));
                s.Conditions.AddRange(new[]
                {
                    Cond("桌面清洁度达标", "di02_table", "DirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("指定清洁区域全部覆盖", "di02_table", "RegionsRemaining", TaskCompare.LessOrEqual, 0),
                    Cond("桌面物品已移走", "di02_table", "ItemsCleared", TaskCompare.GreaterOrEqual, 1),
                    Cond("抹布已放回指定位置", "di02_table", "ClothReturned", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("di02_table", "clear_items", "crockery"), Step("di02_table", "wipe_table", "cloth"), Step("di02_table", "wipe_table", "cloth"),
                    Step("di02_table", "wipe_table", "cloth"), Step("di02_table", "return_cloth", "cloth")
                });
                all.Add(s);
            }
            {
                var s = Station("DI-03", "摆正座椅", "宴会厅与餐厅", "抓住偏离的餐椅，将两把椅子分别推到目标位置并旋转至正确方向。", "位置调整", "Dining room", 12.0f, 11.6f);
                Movable(s, "di03_chair_a", "餐桌椅A", new Vector3(-.35f, 0, .75f), 35f, new Vector3(-.35f, 0, -.35f), 0f, new Vector3(.42f, .85f, .42f), wood, .38f, 22f);
                Movable(s, "di03_chair_b", "餐桌椅B", new Vector3(1.0f, 0, .4f), -30f, new Vector3(.8f, 0, -.35f), 0f, new Vector3(.42f, .85f, .42f), wood, .38f, 22f);
                s.Conditions.AddRange(new[]
                {
                    Cond("椅子A位置偏差在阈值内", "di03_chair_a", "Distance", TaskCompare.LessOrEqual, .38f),
                    Cond("椅子A朝向正确", "di03_chair_a", "Angle", TaskCompare.LessOrEqual, 22f),
                    Cond("椅子B位置偏差在阈值内", "di03_chair_b", "Distance", TaskCompare.LessOrEqual, .38f),
                    Cond("椅子B朝向正确", "di03_chair_b", "Angle", TaskCompare.LessOrEqual, 22f)
                });
                s.Steps.AddRange(new[] { MoveStep("di03_chair_a"), MoveStep("di03_chair_b") });
                all.Add(s);
            }
            {
                var s = Station("DI-04", "补充餐具", "宴会厅与餐厅", "打开餐具柜取出缺少的餐具，搬运到餐桌并分类摆放整齐。", "搬运与补充", "State dining", -9.4f, 33.6f);
                var cabinet = Obj(s, "di04_cabinet", "餐具柜", "Sideboard", new Vector3(-.25f, .9f, -.55f), new Vector3(.6f, .85f, .35f), wood,
                    new[] { F("IsOpen", 0, 0, 1) },
                    new[] { Rule("open_cabinet", "打开餐具柜", "hand", R(Req("", "IsOpen", TaskCompare.Less, 1)), C(Set("IsOpen", 1))), Rule("close_cabinet", "关闭餐具柜", "hand", R(Req("", "IsOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("IsOpen", 0))) });
                var table = Obj(s, "di04_table", "待补充餐桌", "Table setting", new Vector3(0, .82f, .25f), new Vector3(.7f, .1f, .65f), wood,
                    new[] { F("Plates", 0, 0, 2), F("Cups", 0, 0, 2), F("Cutlery", 0, 0, 2), F("Matched", 0, 0, 1) },
                    new[]
                    {
                        Rule("place_plate", "将盘子放到对应位置", "plate", R(Req("di04_cabinet", "IsOpen", TaskCompare.GreaterOrEqual, 1), Req("", "Plates", TaskCompare.Less, 2)), C(Add("Plates", 1)), true),
                        Rule("place_cup", "将杯子放到对应位置", "cup", R(Req("di04_cabinet", "IsOpen", TaskCompare.GreaterOrEqual, 1), Req("", "Cups", TaskCompare.Less, 2)), C(Add("Cups", 1)), true),
                        Rule("place_cutlery", "将刀叉放到对应位置", "cutlery", R(Req("di04_cabinet", "IsOpen", TaskCompare.GreaterOrEqual, 1), Req("", "Cutlery", TaskCompare.Less, 2)), C(Add("Cutlery", 1)), true),
                        Rule("arrange", "整理分类摆放", "hand", R(Req("", "Plates", TaskCompare.GreaterOrEqual, 2), Req("", "Cups", TaskCompare.GreaterOrEqual, 2), Req("", "Cutlery", TaskCompare.GreaterOrEqual, 2), Req("", "Matched", TaskCompare.Less, 1)), C(Set("Matched", 1)))
                    });
                Tool(s, "plate", "盘子", new Vector3(.25f, .45f, .4f), porcelain, 1, new Vector3(.22f, .04f, .22f));
                Tool(s, "plate", "盘子", new Vector3(.25f, .45f, .15f), porcelain, 1, new Vector3(.22f, .04f, .22f));
                Tool(s, "cup", "杯子", new Vector3(.45f, .45f, .4f), porcelain, 1, new Vector3(.1f, .16f, .1f));
                Tool(s, "cup", "杯子", new Vector3(.45f, .45f, .15f), porcelain, 1, new Vector3(.1f, .16f, .1f));
                Tool(s, "cutlery", "刀叉", new Vector3(-.45f, .35f, .35f), steel, 0, new Vector3(.06f, .03f, .28f));
                Tool(s, "cutlery", "刀叉", new Vector3(-.45f, .35f, .1f), steel, 0, new Vector3(.06f, .03f, .28f));
                s.Conditions.AddRange(new[]
                {
                    Cond("盘子数量达标", "di04_table", "Plates", TaskCompare.GreaterOrEqual, 2),
                    Cond("杯子数量达标", "di04_table", "Cups", TaskCompare.GreaterOrEqual, 2),
                    Cond("刀叉数量达标", "di04_table", "Cutlery", TaskCompare.GreaterOrEqual, 2),
                    Cond("餐具类别与位置正确", "di04_table", "Matched", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("di04_cabinet", "open_cabinet"), Step("di04_table", "place_plate", "plate"), Step("di04_table", "place_plate", "plate"),
                    Step("di04_table", "place_cup", "cup"), Step("di04_table", "place_cup", "cup"), Step("di04_table", "place_cutlery", "cutlery"),
                    Step("di04_table", "place_cutlery", "cutlery"), Step("di04_cabinet", "close_cabinet"), Step("di04_table", "arrange")
                });
                all.Add(s);
            }
            {
                var s = Station("DI-05", "清理餐盘", "宴会厅与餐厅", "逐个拿起用过的餐盘和餐具，放入托盘并搬运至餐具回收车指定回收区域。", "搬运与补充", "State dining", -9.4f, 40.55f);
                var cart = Obj(s, "di05_cart", "餐具回收车", "Recycling cart", new Vector3(0, .72f, 0), new Vector3(.7f, .75f, .6f), steel,
                    new[] { F("PlatesInCart", 0, 0, 4), F("CutleryInCart", 0, 0, 4) },
                    new[]
                    {
                        Rule("place_plate", "将用过的餐盘放入回收区域", "dirty_plate", R(Req("", "PlatesInCart", TaskCompare.Less, 4)), C(Add("PlatesInCart", 1)), true),
                        Rule("place_cutlery", "将用过的餐具放入回收区域", "dirty_cutlery", R(Req("", "CutleryInCart", TaskCompare.Less, 4)), C(Add("CutleryInCart", 1)), true)
                    });
                for (int i = 0; i < 4; i++)
                    Tool(s, "dirty_plate", "用过的餐盘", new Vector3(-.55f + i * .25f, .35f, .3f), Hex("#D3C7B0"), 1, new Vector3(.2f, .04f, .2f));
                for (int i = 0; i < 4; i++)
                    Tool(s, "dirty_cutlery", "用过的餐具", new Vector3(-.55f + i * .25f, .32f, -.25f), steel, 0, new Vector3(.05f, .03f, .24f));
                s.Conditions.AddRange(new[]
                {
                    Cond("指定餐盘全部离开餐桌进入回收区", "di05_cart", "PlatesInCart", TaskCompare.GreaterOrEqual, 4),
                    Cond("所有指定餐具进入回收区域", "di05_cart", "CutleryInCart", TaskCompare.GreaterOrEqual, 4)
                });
                for (int i = 0; i < 4; i++) s.Steps.Add(Step("di05_cart", "place_plate", "dirty_plate"));
                for (int i = 0; i < 4; i++) s.Steps.Add(Step("di05_cart", "place_cutlery", "dirty_cutlery"));
                all.Add(s);
            }
            {
                var s = Station("DI-06", "更换桌布", "宴会厅与餐厅", "移走桌面餐具，取下旧桌布，拿新桌布展开铺平并调整边缘位置。", "组合", "State dining", -9.4f, 42.0f);
                var table = Obj(s, "di06_table", "长餐桌", "Cloth table", new Vector3(0, .82f, 0), new Vector3(.8f, .12f, .65f), wood,
                    new[] { F("ItemsCleared", 0, 0, 1), F("OldClothRemoved", 0, 0, 1), F("NewClothInstalled", 0, 0, 1), F("Coverage", 0, 0, 100), F("Flatness", 0, 0, 100), F("Aligned", 0, 0, 1) },
                    new[]
                    {
                        Rule("clear_items", "移走桌面餐具", "tableware_set", R(Req("", "ItemsCleared", TaskCompare.Less, 1)), C(Set("ItemsCleared", 1)), false, true),
                        Rule("remove_old_cloth", "取下旧桌布", "hand", R(Req("", "ItemsCleared", TaskCompare.GreaterOrEqual, 1), Req("", "OldClothRemoved", TaskCompare.Less, 1)), C(Set("OldClothRemoved", 1))),
                        Rule("install_new_cloth", "展开并铺设新桌布", "new_tablecloth", R(Req("", "OldClothRemoved", TaskCompare.GreaterOrEqual, 1), Req("", "NewClothInstalled", TaskCompare.Less, 1)), C(Set("NewClothInstalled", 1), Set("Coverage", 100)), true),
                        Rule("spread_cloth", "铺平新桌布", "hand", R(Req("", "NewClothInstalled", TaskCompare.GreaterOrEqual, 1), Req("", "Flatness", TaskCompare.Less, 100)), C(Set("Flatness", 100))),
                        Rule("align_cloth", "调整桌布边缘和旋转", "hand", R(Req("", "Flatness", TaskCompare.GreaterOrEqual, 100), Req("", "Aligned", TaskCompare.Less, 1)), C(Set("Aligned", 1)))
                    });
                Tool(s, "tableware_set", "桌面餐具", new Vector3(.25f, .72f, .25f), porcelain, 1, new Vector3(.28f, .12f, .28f));
                Tool(s, "new_tablecloth", "新桌布", new Vector3(.45f, .4f, -.3f), clothRed, 0, new Vector3(.3f, .08f, .24f));
                s.Conditions.AddRange(new[]
                {
                    Cond("旧桌布已移除", "di06_table", "OldClothRemoved", TaskCompare.GreaterOrEqual, 1),
                    Cond("新桌布已安装", "di06_table", "NewClothInstalled", TaskCompare.GreaterOrEqual, 1),
                    Cond("覆盖范围符合要求", "di06_table", "Coverage", TaskCompare.GreaterOrEqual, 90),
                    Cond("平整度达到标准", "di06_table", "Flatness", TaskCompare.GreaterOrEqual, 90),
                    Cond("位置与旋转对齐", "di06_table", "Aligned", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("di06_table", "clear_items", "tableware_set"), Step("di06_table", "remove_old_cloth"), Step("di06_table", "install_new_cloth", "new_tablecloth"),
                    Step("di06_table", "spread_cloth"), Step("di06_table", "align_cloth")
                });
                all.Add(s);
            }
            {
                var s = Station("DI-07", "补充饮品", "宴会厅与餐厅", "从储藏柜取出饮品，搬至餐桌并向酒杯倒入饮品，最后将容器放回指定位置。", "搬运与补充", "State dining", -9.4f, 39.1f);
                var cabinet = Obj(s, "di07_cabinet", "饮品储藏柜", "Drink cabinet", new Vector3(-.25f, .9f, -.55f), new Vector3(.6f, .85f, .35f), wood,
                    new[] { F("IsOpen", 0, 0, 1) },
                    new[] { Rule("open_cabinet", "打开饮品储藏柜", "hand", R(Req("", "IsOpen", TaskCompare.Less, 1)), C(Set("IsOpen", 1))) });
                var table = Obj(s, "di07_table", "饮品餐桌", "Drinks table", new Vector3(0, .82f, .2f), new Vector3(.7f, .1f, .6f), wood,
                    new[] { F("BottlesPlaced", 0, 0, 1), F("GlassesFilled", 0, 0, 2), F("ContainersReturned", 0, 0, 1), F("ContainerInPlace", 0, 0, 1), F("Spill", 0, 0, 100) },
                    new[]
                    {
                        Rule("bring_bottle", "拿取指定饮品到餐桌", "bottle", R(Req("di07_cabinet", "IsOpen", TaskCompare.GreaterOrEqual, 1), Req("", "BottlesPlaced", TaskCompare.Less, 1)), C(Set("BottlesPlaced", 1)), false, true),
                        Rule("pour_glass", "向指定酒杯倒入饮品", "bottle", R(Req("", "BottlesPlaced", TaskCompare.GreaterOrEqual, 1), Req("", "GlassesFilled", TaskCompare.Less, 2)), C(Add("GlassesFilled", 1))),
                        Rule("return_bottle", "将饮品容器放回指定位置", "bottle", R(Req("", "GlassesFilled", TaskCompare.GreaterOrEqual, 2), Req("", "ContainersReturned", TaskCompare.Less, 1)), C(Set("ContainersReturned", 1), Set("ContainerInPlace", 1)), false, true)
                    });
                Tool(s, "bottle", "饮品瓶", new Vector3(.35f, .65f, .25f), Hex("#5A7A36"), 1, new Vector3(.13f, .34f, .13f));
                s.Conditions.AddRange(new[]
                {
                    Cond("指定饮品已取出并放置", "di07_table", "BottlesPlaced", TaskCompare.GreaterOrEqual, 1),
                    Cond("酒杯液体容量达到要求", "di07_table", "GlassesFilled", TaskCompare.GreaterOrEqual, 2),
                    Cond("饮品容器已放回指定位置", "di07_table", "ContainersReturned", TaskCompare.GreaterOrEqual, 1),
                    Cond("容器摆放正确", "di07_table", "ContainerInPlace", TaskCompare.GreaterOrEqual, 1),
                    Cond("洒落量低于容许阈值", "di07_table", "Spill", TaskCompare.LessOrEqual, 5)
                });
                s.Steps.AddRange(new[]
                {
                    Step("di07_cabinet", "open_cabinet"), Step("di07_table", "bring_bottle", "bottle"), Step("di07_table", "pour_glass", "bottle"),
                    Step("di07_table", "pour_glass", "bottle"), Step("di07_table", "return_bottle", "bottle")
                });
                all.Add(s);
            }

            // ----------------------------- Bedroom (BE-01 .. BE-06) -----------------------------
            {
                var s = Station("BE-01", "整理床铺", "卧室与寝宫", "拉平床单、铺平被子，拿起两个枕头放到指定位置并整理排列。", "组合", "Bedchamber", -13.0f, 26.3f);
                var bed = Obj(s, "be01_bed", "大床", "Bed station", new Vector3(0, .45f, 0), new Vector3(1.2f, .35f, 1.5f), Hex("#D8D1C2"),
                    new[] { F("SheetFlat", 0, 0, 1), F("QuiltSpread", 0, 0, 1), F("PillowCount", 0, 0, 2), F("Flatness", 20, 0, 100), F("PillowsAligned", 0, 0, 1) },
                    new[]
                    {
                        Rule("pull_sheet", "抓住床单边缘并拉平", "hand", R(Req("", "SheetFlat", TaskCompare.Less, 1), Req("", "Flatness", TaskCompare.Less, 100)), C(Set("SheetFlat", 1), Add("Flatness", 35))),
                        Rule("spread_quilt", "整理被子并铺平", "hand", R(Req("", "SheetFlat", TaskCompare.GreaterOrEqual, 1), Req("", "QuiltSpread", TaskCompare.Less, 1)), C(Set("QuiltSpread", 1), Add("Flatness", 35))),
                        Rule("place_pillow", "拿起枕头放到指定位置", "hand", R(Req("", "QuiltSpread", TaskCompare.GreaterOrEqual, 1), Req("", "PillowCount", TaskCompare.Less, 2)), C(Add("PillowCount", 1))),
                        Rule("align_pillows", "整理枕头排列", "hand", R(Req("", "PillowCount", TaskCompare.GreaterOrEqual, 2), Req("", "Flatness", TaskCompare.GreaterOrEqual, 70), Req("", "PillowsAligned", TaskCompare.Less, 1)), C(Set("PillowsAligned", 1)))
                    });
                Visual(bed, "Flatness", 55, false, cloth, new Vector3(0, .2f, 0), new Vector3(1.0f, .06f, 1.2f));
                s.Conditions.AddRange(new[]
                {
                    Cond("床单覆盖平整", "be01_bed", "SheetFlat", TaskCompare.GreaterOrEqual, 1),
                    Cond("被子铺设整齐", "be01_bed", "QuiltSpread", TaskCompare.GreaterOrEqual, 1),
                    Cond("枕头数量符合要求", "be01_bed", "PillowCount", TaskCompare.GreaterOrEqual, 2),
                    Cond("枕头排列正确", "be01_bed", "PillowsAligned", TaskCompare.GreaterOrEqual, 1),
                    Cond("床铺平整度达到标准", "be01_bed", "Flatness", TaskCompare.GreaterOrEqual, 90)
                });
                s.Steps.AddRange(new[]
                {
                    Step("be01_bed", "pull_sheet"), Step("be01_bed", "spread_quilt"), Step("be01_bed", "place_pillow"), Step("be01_bed", "place_pillow"), Step("be01_bed", "align_pillows")
                });
                all.Add(s);
            }
            {
                var s = Station("BE-02", "整理衣柜", "卧室与寝宫", "打开衣柜和抽屉，把散落衣物分别挂上衣架或折叠放入抽屉，最后关闭抽屉和衣柜。", "组合", "Bedchamber", -8.15f, 21.25f);
                var wardrobe = Obj(s, "be02_wardrobe", "衣柜", "Wardrobe station", new Vector3(0, .95f, 0), new Vector3(.7f, 1.2f, .45f), wood,
                    new[] { F("ClosetOpen", 0, 0, 1), F("DrawerOpen", 0, 0, 1), F("HangingClothes", 0, 0, 2), F("FoldedClothes", 0, 0, 2) },
                    new[]
                    {
                        Rule("open_closet", "打开衣柜", "hand", R(Req("", "ClosetOpen", TaskCompare.Less, 1)), C(Set("ClosetOpen", 1))),
                        Rule("open_drawer", "打开抽屉", "hand", R(Req("", "ClosetOpen", TaskCompare.GreaterOrEqual, 1), Req("", "DrawerOpen", TaskCompare.Less, 1)), C(Set("DrawerOpen", 1))),
                        Rule("hang_clothes", "将需要悬挂的衣服挂到衣架", "hanging_clothes", R(Req("", "ClosetOpen", TaskCompare.GreaterOrEqual, 1), Req("", "HangingClothes", TaskCompare.Less, 2)), C(Add("HangingClothes", 1)), true),
                        Rule("fold_clothes", "将其他衣物折叠放入抽屉", "folded_clothes", R(Req("", "DrawerOpen", TaskCompare.GreaterOrEqual, 1), Req("", "FoldedClothes", TaskCompare.Less, 2)), C(Add("FoldedClothes", 1)), true),
                        Rule("close_drawer", "关闭抽屉", "hand", R(Req("", "FoldedClothes", TaskCompare.GreaterOrEqual, 2), Req("", "DrawerOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("DrawerOpen", 0))),
                        Rule("close_closet", "关闭衣柜", "hand", R(Req("", "HangingClothes", TaskCompare.GreaterOrEqual, 2), Req("", "FoldedClothes", TaskCompare.GreaterOrEqual, 2), Req("", "DrawerOpen", TaskCompare.LessOrEqual, 0), Req("", "ClosetOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("ClosetOpen", 0)))
                    });
                Tool(s, "hanging_clothes", "待挂衣物", new Vector3(.5f, .45f, .25f), clothRed, 0, new Vector3(.22f, .3f, .12f));
                Tool(s, "hanging_clothes", "待挂衣物", new Vector3(.5f, .45f, 0), Hex("#3A5680"), 0, new Vector3(.22f, .3f, .12f));
                Tool(s, "folded_clothes", "待叠衣物", new Vector3(.5f, .3f, -.3f), cream, 0, new Vector3(.22f, .1f, .18f));
                Tool(s, "folded_clothes", "待叠衣物", new Vector3(.5f, .3f, -.5f), Hex("#7C9A6A"), 0, new Vector3(.22f, .1f, .18f));
                s.Conditions.AddRange(new[]
                {
                    Cond("悬挂衣物全部归位", "be02_wardrobe", "HangingClothes", TaskCompare.GreaterOrEqual, 2),
                    Cond("折叠衣物全部归位", "be02_wardrobe", "FoldedClothes", TaskCompare.GreaterOrEqual, 2),
                    Cond("抽屉已关闭", "be02_wardrobe", "DrawerOpen", TaskCompare.LessOrEqual, 0),
                    Cond("衣柜已关闭", "be02_wardrobe", "ClosetOpen", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("be02_wardrobe", "open_closet"), Step("be02_wardrobe", "open_drawer"), Step("be02_wardrobe", "hang_clothes", "hanging_clothes"),
                    Step("be02_wardrobe", "hang_clothes", "hanging_clothes"), Step("be02_wardrobe", "fold_clothes", "folded_clothes"), Step("be02_wardrobe", "fold_clothes", "folded_clothes"),
                    Step("be02_wardrobe", "close_drawer"), Step("be02_wardrobe", "close_closet")
                });
                all.Add(s);
            }
            {
                var s = Station("BE-03", "擦拭梳妆镜", "卧室与寝宫", "用清洁剂喷洒梳妆镜，再用抹布擦净镜面指纹和灰尘。", "清洁", "Bedchamber", -17.35f, 26.1f);
                var mirror = Obj(s, "be03_mirror", "梳妆镜", "Dressing mirror", new Vector3(0, 1.18f, 0), new Vector3(.55f, .85f, .1f), Hex("#C4D8DE"),
                    new[] { F("DirtLevel", 100, 0, 100), F("RegionsRemaining", 3, 0, 3), F("Sprayed", 0, 0, 1) },
                    new[]
                    {
                        Rule("spray", "对镜面喷洒清洁剂", "spray_bottle", R(Req("", "Sprayed", TaskCompare.Less, 1)), C(Set("Sprayed", 1))),
                        Rule("wipe", "使用抹布擦拭镜面", "cloth", R(Req("", "Sprayed", TaskCompare.GreaterOrEqual, 1), Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Add("DirtLevel", -34), Add("RegionsRemaining", -1)))
                    });
                Visual(mirror, "DirtLevel", 0, true, Hex("#B7C5CA"), new Vector3(0, 0, -.06f), new Vector3(.45f, .7f, .02f));
                Tool(s, "spray_bottle", "清洁剂", new Vector3(.4f, .65f, .25f), Hex("#5A9CC9"), 1, new Vector3(.12f, .24f, .12f));
                Tool(s, "cloth", "抹布", new Vector3(.4f, .45f, .25f), cloth, 0, new Vector3(.22f, .05f, .18f));
                s.Conditions.AddRange(new[]
                {
                    Cond("镜面清洁度达标", "be03_mirror", "DirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("指定污渍全部清除", "be03_mirror", "RegionsRemaining", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[] { Step("be03_mirror", "spray", "spray_bottle"), Step("be03_mirror", "wipe", "cloth"), Step("be03_mirror", "wipe", "cloth"), Step("be03_mirror", "wipe", "cloth") });
                all.Add(s);
            }
            {
                var s = Station("BE-04", "整理窗帘", "卧室与寝宫", "抓住左右窗帘边缘沿轨道拉至打开位置，调整两侧对称，并用绑带固定（本任务目标为打开并绑扎）。", "位置调整", "Royal suite", 21.75f, 30.55f);
                var curtain = Obj(s, "be04_curtain", "宫廷窗帘", "Curtain station", new Vector3(.1f, 1.15f, 0), new Vector3(.35f, 1.15f, .14f), clothRed,
                    new[] { F("LeftPosition", 0, 0, 1), F("RightPosition", 0, 0, 1), F("OnTrack", 1, 0, 1), F("TiebackInstalled", 0, 0, 1), F("TiebackRequired", 1, 0, 1) },
                    new[]
                    {
                        Rule("slide_left", "抓住左窗帘边缘沿轨道移动", "hand", R(Req("", "LeftPosition", TaskCompare.Less, 1), Req("", "OnTrack", TaskCompare.GreaterOrEqual, 1)), C(Add("LeftPosition", .5f))),
                        Rule("slide_right", "抓住右窗帘边缘沿轨道移动", "hand", R(Req("", "RightPosition", TaskCompare.Less, 1), Req("", "OnTrack", TaskCompare.GreaterOrEqual, 1)), C(Add("RightPosition", .5f))),
                        Rule("install_tieback", "使用绑带固定窗帘", "tieback", R(Req("", "LeftPosition", TaskCompare.GreaterOrEqual, .99f), Req("", "RightPosition", TaskCompare.GreaterOrEqual, .99f), Req("", "TiebackInstalled", TaskCompare.Less, 1)), C(Set("TiebackInstalled", 1)), true)
                    });
                Tool(s, "tieback", "窗帘绑带", new Vector3(.4f, .55f, .35f), brass, 0, new Vector3(.08f, .04f, .28f));
                s.Conditions.AddRange(new[]
                {
                    Cond("左侧窗帘位置符合目标", "be04_curtain", "LeftPosition", TaskCompare.GreaterOrEqual, .99f),
                    Cond("右侧窗帘位置符合目标", "be04_curtain", "RightPosition", TaskCompare.GreaterOrEqual, .99f),
                    Cond("窗帘未脱离轨道", "be04_curtain", "OnTrack", TaskCompare.GreaterOrEqual, 1),
                    Cond("绑带已固定", "be04_curtain", "TiebackInstalled", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("be04_curtain", "slide_left"), Step("be04_curtain", "slide_left"), Step("be04_curtain", "slide_right"), Step("be04_curtain", "slide_right"),
                    Step("be04_curtain", "install_tieback", "tieback")
                });
                all.Add(s);
            }
            {
                var s = Station("BE-05", "补充壁炉燃料", "卧室与寝宫", "打开壁炉防护门，用火钳分次放入三块木柴并调整位置，火焰恢复后关闭防护门。", "组合", "Royal suite", 21.65f, 28.1f);
                var fireplace = Obj(s, "be05_fireplace", "壁炉", "Fireplace station", new Vector3(0, .75f, 0), new Vector3(.7f, .85f, .35f), Hex("#6C5B4E"),
                    new[] { F("DoorOpen", 0, 0, 1), F("WoodCount", 0, 0, 3), F("FireIntensity", 20, 0, 100), F("WoodAdjusted", 0, 0, 1) },
                    new[]
                    {
                        Rule("open_door", "打开壁炉防护门", "hand", R(Req("", "DoorOpen", TaskCompare.Less, 1)), C(Set("DoorOpen", 1))),
                        Rule("add_wood", "使用火钳将木柴放入壁炉", "fire_tongs", R(Req("", "DoorOpen", TaskCompare.GreaterOrEqual, 1), Req("", "WoodCount", TaskCompare.Less, 3)), C(Add("WoodCount", 1), Add("FireIntensity", 30))),
                        Rule("adjust_wood", "调整木柴位置", "fire_tongs", R(Req("", "DoorOpen", TaskCompare.GreaterOrEqual, 1), Req("", "WoodCount", TaskCompare.GreaterOrEqual, 3), Req("", "WoodAdjusted", TaskCompare.Less, 1)), C(Set("WoodAdjusted", 1))),
                        Rule("close_door", "关闭壁炉防护门", "hand", R(Req("", "WoodAdjusted", TaskCompare.GreaterOrEqual, 1), Req("", "DoorOpen", TaskCompare.GreaterOrEqual, 1)), C(Set("DoorOpen", 0)))
                    });
                Visual(fireplace, "FireIntensity", 80, true, flame, new Vector3(0, -.15f, 0), new Vector3(.35f, .3f, .2f), 1);
                Tool(s, "fire_tongs", "火钳", new Vector3(.45f, .4f, .3f), steel, 0, new Vector3(.08f, .04f, .38f));
                s.Conditions.AddRange(new[]
                {
                    Cond("木柴数量达到要求", "be05_fireplace", "WoodCount", TaskCompare.GreaterOrEqual, 3),
                    Cond("木柴位置已调整", "be05_fireplace", "WoodAdjusted", TaskCompare.GreaterOrEqual, 1),
                    Cond("火焰达到目标强度", "be05_fireplace", "FireIntensity", TaskCompare.GreaterOrEqual, 90),
                    Cond("壁炉防护门已关闭", "be05_fireplace", "DoorOpen", TaskCompare.LessOrEqual, 0)
                });
                s.Steps.AddRange(new[]
                {
                    Step("be05_fireplace", "open_door"), Step("be05_fireplace", "add_wood", "fire_tongs"), Step("be05_fireplace", "add_wood", "fire_tongs"),
                    Step("be05_fireplace", "add_wood", "fire_tongs"), Step("be05_fireplace", "adjust_wood", "fire_tongs"), Step("be05_fireplace", "close_door")
                });
                all.Add(s);
            }
            {
                var s = Station("BE-06", "整理卧室地毯", "卧室与寝宫", "抓住卧室地毯边缘拖动，调整方向并铺平，使地毯位置和方向回到目标范围。", "位置调整", "Royal suite", 23.2f, 27.8f);
                Movable(s, "be06_carpet", "卧室地毯", new Vector3(-.6f, 0, -1.2f), 25f, Vector3.zero, 0f, new Vector3(1.4f, .05f, 1.0f), clothRed, .35f, 20f, 60f, 5f);
                s.Conditions.AddRange(new[]
                {
                    Cond("地毯位置偏差在阈值内", "be06_carpet", "Distance", TaskCompare.LessOrEqual, .35f),
                    Cond("地毯旋转角度偏差在阈值内", "be06_carpet", "Angle", TaskCompare.LessOrEqual, 20f),
                    Cond("地毯平整度达标", "be06_carpet", "FoldLevel", TaskCompare.LessOrEqual, 5f)
                });
                s.Steps.Add(MoveStep("be06_carpet"));
                all.Add(s);
            }

            // ----------------------------- Corridor & Hall (HA-01 .. HA-07) -----------------------------
            {
                var s = Station("HA-01", "清洁墙上画像", "走廊与大厅", "拿抹布擦拭画框、清洁画像表面并清理边缘，保持画像悬挂位置正常。", "清洁", "Entrance hall", -9.35f, 5.15f);
                var painting = Obj(s, "ha01_painting", "墙上肖像画", "Framed painting", new Vector3(0, 1.35f, 0), new Vector3(1.0f, .72f, .14f), brass,
                    new[] { F("PaintingDirtLevel", 100, 0, 100), F("FrameDirtLevel", 100, 0, 100), F("EdgeDirtLevel", 100, 0, 100), F("PaintingOffset", 0, 0, 100), F("Mounted", 1, 0, 1) },
                    new[]
                    {
                        Rule("wipe_painting", "清洁画像表面", "cloth", R(Req("", "PaintingDirtLevel", TaskCompare.Greater, 0)), C(Add("PaintingDirtLevel", -50))),
                        Rule("wipe_frame", "擦拭画框", "cloth", R(Req("", "FrameDirtLevel", TaskCompare.Greater, 0)), C(Add("FrameDirtLevel", -50))),
                        Rule("clean_edges", "清理画像边缘位置", "cloth", R(Req("", "EdgeDirtLevel", TaskCompare.Greater, 0)), C(Add("EdgeDirtLevel", -50)))
                    });
                Visual(painting, "PaintingDirtLevel", 0, true, Hex("#6B5B45"), new Vector3(0, 0, -.08f), new Vector3(.78f, .52f, .02f));
                Tool(s, "cloth", "抹布", new Vector3(.55f, .55f, .3f), cloth, 0, new Vector3(.22f, .05f, .18f));
                s.Conditions.AddRange(new[]
                {
                    Cond("画像表面洁净", "ha01_painting", "PaintingDirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("画框恢复整洁", "ha01_painting", "FrameDirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("画像边缘洁净", "ha01_painting", "EdgeDirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("画像位置未异常偏移", "ha01_painting", "PaintingOffset", TaskCompare.LessOrEqual, 5),
                    Cond("画像仍在正确悬挂位置", "ha01_painting", "Mounted", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ha01_painting", "wipe_painting", "cloth"), Step("ha01_painting", "wipe_painting", "cloth"), Step("ha01_painting", "wipe_frame", "cloth"),
                    Step("ha01_painting", "wipe_frame", "cloth"), Step("ha01_painting", "clean_edges", "cloth"), Step("ha01_painting", "clean_edges", "cloth")
                });
                all.Add(s);
            }
            {
                var s = Station("HA-02", "整理大厅地毯", "走廊与大厅", "抓住长条地毯边缘拖动并调整方向，使地毯居中、方向对齐且表面平整。", "位置调整", "Entrance hall", -8.8f, 3.4f);
                Movable(s, "ha02_carpet", "大厅长条地毯", new Vector3(-.5f, 0, -1.0f), 25f, Vector3.zero, 0f, new Vector3(1.8f, .05f, 1.25f), Hex("#7A2E35"), .4f, 20f, 60f, 5f);
                s.Conditions.AddRange(new[]
                {
                    Cond("地毯位置偏差小于阈值", "ha02_carpet", "Distance", TaskCompare.LessOrEqual, .4f),
                    Cond("地毯旋转角度偏差小于阈值", "ha02_carpet", "Angle", TaskCompare.LessOrEqual, 20f),
                    Cond("地毯表面平整", "ha02_carpet", "FoldLevel", TaskCompare.LessOrEqual, 5f)
                });
                s.Steps.Add(MoveStep("ha02_carpet"));
                all.Add(s);
            }
            {
                var s = Station("HA-03", "修理吊灯", "走廊与大厅", "先关闭吊灯电源，架好梯子接近吊灯，拆下损坏灯泡并装上两个新灯泡，恢复供电后确认全部点亮。", "维修", "Central salon", 3.5f, 17.0f);
                var chandelier = Obj(s, "ha03_chandelier", "吊灯", "Chandelier station", new Vector3(0, 1.25f, 0), new Vector3(.55f, .45f, .55f), brass,
                    new[] { F("LadderUsed", 0, 0, 1), F("WorkingBulbs", 1, 0, 3), F("DamagedBulbs", 2, 0, 2), F("OldBulbRemoved", 0, 0, 2), F("LightsNormal", 0, 0, 1) },
                    new[]
                    {
                        Rule("position_ladder", "使用梯子接近吊灯", "hand", R(Req("", "LadderUsed", TaskCompare.Less, 1)), C(Set("LadderUsed", 1))),
                        Rule("remove_damaged_bulb", "拆下损坏灯泡", "hand", R(Req("", "LadderUsed", TaskCompare.GreaterOrEqual, 1), Req("ha03_switch", "PowerOn", TaskCompare.LessOrEqual, 0), Req("", "DamagedBulbs", TaskCompare.Greater, 0)), C(Add("DamagedBulbs", -1), Add("OldBulbRemoved", 1))),
                        Rule("install_bulb", "安装新灯泡", "new_bulb", R(Req("", "OldBulbRemoved", TaskCompare.GreaterOrEqual, 1), Req("ha03_switch", "PowerOn", TaskCompare.LessOrEqual, 0), Req("", "WorkingBulbs", TaskCompare.Less, 3)), C(Add("WorkingBulbs", 1), Add("OldBulbRemoved", -1)), true),
                        Rule("test_lights", "确认所有目标灯光正常点亮", "hand", R(Req("ha03_switch", "PowerOn", TaskCompare.GreaterOrEqual, 1), Req("", "WorkingBulbs", TaskCompare.GreaterOrEqual, 3), Req("", "DamagedBulbs", TaskCompare.LessOrEqual, 0), Req("", "LightsNormal", TaskCompare.Less, 1)), C(Set("LightsNormal", 1)))
                    });
                Obj(s, "ha03_switch", "吊灯电源开关", "Power switch", new Vector3(-.55f, 1.0f, .35f), new Vector3(.22f, .3f, .15f), cream,
                    new[] { F("PowerOn", 1, 0, 1) },
                    new[]
                    {
                        Rule("turn_off", "关闭吊灯电源", "hand", R(Req("", "PowerOn", TaskCompare.Greater, 0)), C(Set("PowerOn", 0))),
                        Rule("turn_on", "恢复吊灯供电", "hand", R(Req("", "PowerOn", TaskCompare.Less, 1), Req("ha03_chandelier", "WorkingBulbs", TaskCompare.GreaterOrEqual, 3), Req("ha03_chandelier", "DamagedBulbs", TaskCompare.LessOrEqual, 0)), C(Set("PowerOn", 1)))
                    });
                Visual(chandelier, "LightsNormal", 0, true, Hex("#FFE8A8"), new Vector3(0, .4f, 0), new Vector3(.5f, .12f, .5f), 1);
                Tool(s, "new_bulb", "新灯泡", new Vector3(.45f, .55f, .35f), Hex("#FFE8A8"), 2, new Vector3(.14f, .18f, .14f));
                Tool(s, "new_bulb", "新灯泡", new Vector3(.55f, .55f, .2f), Hex("#FFE8A8"), 2, new Vector3(.14f, .18f, .14f));
                s.Conditions.AddRange(new[]
                {
                    Cond("指定灯泡均已安装", "ha03_chandelier", "WorkingBulbs", TaskCompare.GreaterOrEqual, 3),
                    Cond("损坏灯泡已全部拆除", "ha03_chandelier", "DamagedBulbs", TaskCompare.LessOrEqual, 0),
                    Cond("吊灯供电已恢复", "ha03_switch", "PowerOn", TaskCompare.GreaterOrEqual, 1),
                    Cond("所有目标灯光正常点亮", "ha03_chandelier", "LightsNormal", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ha03_switch", "turn_off"), Step("ha03_chandelier", "position_ladder"), Step("ha03_chandelier", "remove_damaged_bulb"), Step("ha03_chandelier", "remove_damaged_bulb"),
                    Step("ha03_chandelier", "install_bulb", "new_bulb"), Step("ha03_chandelier", "install_bulb", "new_bulb"), Step("ha03_switch", "turn_on"), Step("ha03_chandelier", "test_lights")
                });
                all.Add(s);
            }
            {
                var s = Station("HA-04", "清洁大厅地板", "走廊与大厅", "用扫帚清理指定大理石地面区域，可用清洁剂配合，再用拖把清洁并擦干残余水分。", "清洁", "Entrance hall", 8.4f, 3.05f);
                var floor = Obj(s, "ha04_floor", "大厅大理石地板", "Marble floor station", new Vector3(0, .04f, 0), new Vector3(1.0f, .05f, .8f), Hex("#D9D4C8"),
                    new[] { F("DirtLevel", 100, 0, 100), F("RegionsRemaining", 4, 0, 4), F("WetnessLevel", 30, 0, 100), F("DetergentUsed", 0, 0, 1) },
                    new[]
                    {
                        Rule("sweep", "清扫指定地面区域", "broom", R(Req("", "DirtLevel", TaskCompare.Greater, 0)), C(Add("DirtLevel", -25), Add("RegionsRemaining", -1))),
                        Rule("apply_cleaner", "必要时使用清洁剂", "detergent", R(Req("", "DirtLevel", TaskCompare.LessOrEqual, 0), Req("", "DetergentUsed", TaskCompare.Less, 1)), C(Set("DetergentUsed", 1))),
                        Rule("mop", "用拖把清洁地面", "mop", R(Req("", "DirtLevel", TaskCompare.LessOrEqual, 0), Req("", "RegionsRemaining", TaskCompare.LessOrEqual, 0), Req("", "WetnessLevel", TaskCompare.Less, 50)), C(Add("WetnessLevel", 50))),
                        Rule("dry", "擦干残余水分", "cloth", R(Req("", "WetnessLevel", TaskCompare.Greater, 0)), C(Add("WetnessLevel", -70)))
                    });
                Visual(floor, "DirtLevel", 0, true, dirt, new Vector3(0, .03f, 0), new Vector3(.7f, .02f, .55f));
                Tool(s, "broom", "扫帚", new Vector3(-.5f, .2f, .35f), wood, 1, new Vector3(.08f, .7f, .08f));
                Tool(s, "mop", "拖把", new Vector3(-.5f, .2f, .15f), cloth, 1, new Vector3(.08f, .55f, .08f));
                Tool(s, "cloth", "干抹布", new Vector3(-.5f, .16f, -.05f), cloth, 0, new Vector3(.2f, .05f, .16f));
                Tool(s, "detergent", "清洁剂", new Vector3(-.5f, .2f, -.25f), Hex("#4E8FC4"), 1, new Vector3(.12f, .22f, .12f));
                s.Conditions.AddRange(new[]
                {
                    Cond("所有指定地板区域清洁度达标", "ha04_floor", "DirtLevel", TaskCompare.LessOrEqual, 0),
                    Cond("指定清洁区域全部完成", "ha04_floor", "RegionsRemaining", TaskCompare.LessOrEqual, 0),
                    Cond("地面无积水", "ha04_floor", "WetnessLevel", TaskCompare.LessOrEqual, 10)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ha04_floor", "sweep", "broom"), Step("ha04_floor", "sweep", "broom"), Step("ha04_floor", "sweep", "broom"), Step("ha04_floor", "sweep", "broom"),
                    Step("ha04_floor", "apply_cleaner", "detergent"), Step("ha04_floor", "mop", "mop"), Step("ha04_floor", "dry", "cloth")
                });
                all.Add(s);
            }
            {
                var s = Station("HA-05", "关闭窗户", "走廊与大厅", "抓住窗户把手推动窗户完全关闭，转动锁扣锁定并检查锁紧状态。", "设备操作", "Entrance hall", 9.4f, 5.05f);
                var window = Obj(s, "ha05_window", "大厅窗户", "Hall window", new Vector3(0, 1.18f, 0), new Vector3(.75f, .95f, .15f), Hex("#B3CBD4"),
                    new[] { F("WindowOpen", 1, 0, 1), F("WindowLocked", 0, 0, 1), F("HandleTurned", 0, 0, 1), F("Checked", 0, 0, 1) },
                    new[]
                    {
                        Rule("push_closed", "抓住把手推动窗户关闭", "hand", R(Req("", "WindowOpen", TaskCompare.Greater, 0)), C(Set("WindowOpen", 0))),
                        Rule("turn_lock", "转动锁扣锁定窗户", "hand", R(Req("", "WindowOpen", TaskCompare.LessOrEqual, 0), Req("", "HandleTurned", TaskCompare.Less, 1)), C(Set("HandleTurned", 1), Set("WindowLocked", 1))),
                        Rule("check_locked", "检查窗户是否锁紧", "hand", R(Req("", "WindowLocked", TaskCompare.GreaterOrEqual, 1), Req("", "Checked", TaskCompare.Less, 1)), C(Set("Checked", 1)))
                    });
                Visual(window, "WindowOpen", 0, true, Hex("#6C8FA1"), new Vector3(0, 0, -.08f), new Vector3(.62f, .8f, .02f));
                s.Conditions.AddRange(new[]
                {
                    Cond("窗户完全关闭", "ha05_window", "WindowOpen", TaskCompare.LessOrEqual, 0),
                    Cond("窗户已锁定", "ha05_window", "WindowLocked", TaskCompare.GreaterOrEqual, 1),
                    Cond("已检查锁紧状态", "ha05_window", "Checked", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[] { Step("ha05_window", "push_closed"), Step("ha05_window", "turn_lock"), Step("ha05_window", "check_locked") });
                all.Add(s);
            }
            {
                var s = Station("HA-06", "整理大厅装饰品", "走廊与大厅", "抓取偏移的花瓶和烛台，搬到装饰桌面目标位置并调整旋转角度，使其稳定摆放。", "位置调整", "Entrance hall", 9.4f, 1.55f);
                Movable(s, "ha06_vase", "装饰花瓶", new Vector3(-.1f, 0, .65f), 30f, new Vector3(.2f, 0, 0), 0f, new Vector3(.22f, .45f, .22f), porcelain, .3f, 20f);
                Movable(s, "ha06_candle", "装饰烛台", new Vector3(.35f, 0, .9f), -25f, new Vector3(-.15f, 0, 0), 0f, new Vector3(.18f, .55f, .18f), brass, .3f, 20f);
                s.Conditions.AddRange(new[]
                {
                    Cond("花瓶位置偏差小于阈值", "ha06_vase", "Distance", TaskCompare.LessOrEqual, .3f),
                    Cond("花瓶旋转角度偏差小于阈值", "ha06_vase", "Angle", TaskCompare.LessOrEqual, 20f),
                    Cond("烛台位置偏差小于阈值", "ha06_candle", "Distance", TaskCompare.LessOrEqual, .3f),
                    Cond("烛台旋转角度偏差小于阈值", "ha06_candle", "Angle", TaskCompare.LessOrEqual, 20f)
                });
                s.Steps.AddRange(new[] { MoveStep("ha06_vase"), MoveStep("ha06_candle") });
                all.Add(s);
            }
            {
                var s = Station("HA-07", "更换鲜花", "走廊与大厅", "取出枯萎花束放入废弃物收集点，给花瓶补水，插入新鲜花束并调整方向。", "组合", "Central salon", 7.2f, 16.2f);
                var vase = Obj(s, "ha07_vase", "花瓶", "Flower vase", new Vector3(0, .78f, 0), new Vector3(.3f, .5f, .3f), porcelain,
                    new[] { F("OldFlowerRemoved", 0, 0, 1), F("NewFlowerInstalled", 0, 0, 1), F("WaterLevel", 20, 0, 100), F("Aligned", 0, 0, 1) },
                    new[]
                    {
                        Rule("remove_old", "取出枯萎花束", "hand", R(Req("", "OldFlowerRemoved", TaskCompare.Less, 1)), C(Set("OldFlowerRemoved", 1))),
                        Rule("add_water", "补充花瓶中的水", "water_can", R(Req("", "OldFlowerRemoved", TaskCompare.GreaterOrEqual, 1), Req("", "WaterLevel", TaskCompare.Less, 60)), C(Add("WaterLevel", 80))),
                        Rule("insert_new", "将新鲜花束插入花瓶", "fresh_bouquet", R(Req("", "WaterLevel", TaskCompare.GreaterOrEqual, 60), Req("", "OldFlowerRemoved", TaskCompare.GreaterOrEqual, 1), Req("", "NewFlowerInstalled", TaskCompare.Less, 1)), C(Set("NewFlowerInstalled", 1)), true),
                        Rule("adjust_bouquet", "调整花束方向", "hand", R(Req("", "NewFlowerInstalled", TaskCompare.GreaterOrEqual, 1), Req("", "Aligned", TaskCompare.Less, 1)), C(Set("Aligned", 1)))
                    });
                Visual(vase, "NewFlowerInstalled", 0, true, leaf, new Vector3(0, .35f, 0), new Vector3(.22f, .35f, .22f), 2);
                Obj(s, "ha07_waste", "废弃物收集点", "Waste point", new Vector3(-.55f, .3f, .4f), new Vector3(.4f, .45f, .4f), Hex("#5A635D"),
                    new[] { F("OldFlowersDeposited", 0, 0, 1) },
                    new[] { Rule("deposit_old", "将枯萎花束放入废弃物收集点", "hand", R(Req("ha07_vase", "OldFlowerRemoved", TaskCompare.GreaterOrEqual, 1), Req("", "OldFlowersDeposited", TaskCompare.Less, 1)), C(Set("OldFlowersDeposited", 1))) });
                Tool(s, "water_can", "浇水壶", new Vector3(.45f, .4f, .3f), steel, 1, new Vector3(.2f, .24f, .2f));
                Tool(s, "fresh_bouquet", "新鲜花束", new Vector3(.45f, .38f, .1f), Hex("#C95A78"), 2, new Vector3(.18f, .32f, .18f));
                s.Conditions.AddRange(new[]
                {
                    Cond("枯萎花束已取出", "ha07_vase", "OldFlowerRemoved", TaskCompare.GreaterOrEqual, 1),
                    Cond("枯萎花束已放入废弃物收集点", "ha07_waste", "OldFlowersDeposited", TaskCompare.GreaterOrEqual, 1),
                    Cond("新鲜花束已安装", "ha07_vase", "NewFlowerInstalled", TaskCompare.GreaterOrEqual, 1),
                    Cond("花瓶水量充足", "ha07_vase", "WaterLevel", TaskCompare.GreaterOrEqual, 60),
                    Cond("花束位置和方向已调整", "ha07_vase", "Aligned", TaskCompare.GreaterOrEqual, 1)
                });
                s.Steps.AddRange(new[]
                {
                    Step("ha07_vase", "remove_old"), Step("ha07_waste", "deposit_old"), Step("ha07_vase", "add_water", "water_can"),
                    Step("ha07_vase", "insert_new", "fresh_bouquet"), Step("ha07_vase", "adjust_bouquet")
                });
                all.Add(s);
            }

            return all;
        }
    }
}
