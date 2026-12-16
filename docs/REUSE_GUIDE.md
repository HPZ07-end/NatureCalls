# 地图与玩法复用指南

语义以 [Glossary](../GLOSSARY.md) 为准。先选配置，再接场景，最后验证单机与联机。运行时目录与请求约定见[架构](ARCHITECTURE.md)。

## 地图配置

每张地图在 `Assets/Map/Rules` 放一份 MapRules，使用 Unity Editor API 创建并保存。将其引用写入 `Assets/Resources/MapCatalog.asset` 对应条目的 Rules，保留 DisplayName、ScenePath、RoundSeconds 和既有条目次序。准备房使用 DressingRoom 引用，未登记场景使用 Default。脚本入口 `python3 scripts/unity.py rules` 补齐缺失资源；`gait` 用于迁移既有操作默认值。不要把一次性迁移当作每次启动的步骤。

| 选择 | 效果 |
| --- | --- |
| BodyControl、GaitDifficulty、OverviewCamera | Gait 自动交替迈步，难度 1 采用原步态参数。低头俯视可单独控制 |
| Clothing、Toileting | Full 使用坐姿与自动擦拭，启用衣物后检查脱裤。Simple 使用蹲姿和瞄准 |
| Plumbing | Network 使用供排水和桶，Legacy 使用原场景 Pipe 的整数规则 |
| InteractionChoices、InteractionAudio | 多目标选择与动作音效 |
| Round、Roles、UrgeWaves、RandomEvents | Versus 负责对抗，Palace 需要专属 PalaceRound，Prison 由 PrisonRules 驱动，None 不开局。身份、高峰、随机事件各有开关 |
| PlayerPush | 默认关闭，监狱开启，难度和体型倍率见 [Prison](PRISON.md) |
| NeedsRateScale | 生理需求增长倍率，1 为原速 |

地面地图共用 InputReader、GaitControls 和 HandsController。太空沿用独立失重控制，只有太空响应 V，尿量不写入共用 PlayerNeeds。

WASD 前后左右移动，左 Ctrl 下蹲，鼠标转向，低头拉远俯视。Palace、Map3 与 Prison 使用衣物和完整如厕。靠近并看向马桶，第一次 C 入座，双键下拉脱裤，坐稳且右侧出现「可排便」后第二次 C 排便，持纸按住对应鼠标键自动擦拭。简易流程在便意达标后按 C 蹲下、再按 C 排便。对抗地图保留 E 交互、F 使用和 R 投掷。

## 场景接线

1. 复用 Playground 的出生点、玩家 Prefab、本地镜头、HUD 和 Session。注册构建场景与目录路径，保留资源 GUID。加载后先确认 MapRules.Current 与预期资源一致。
2. 设施提供 IInteractable，多个动作通过 IInteractableProvider 暴露。标准 Toilet 配 Anchor、Interior、隔间或开放使用区，保证马桶前有站立空间和可达入座路径。Urinal 保留前方区域，Sink 接供水开关，门柜保留碰撞和转轴。网络地图可预设 PlumbingSystem、PipeNode，未布置时 FixtureSetup 为标准马桶和洗手台建立网络。旧 Pipe 保留关联设施列表。
3. 维修用 RepairPoint。单点作业接 Config 和 HitArea，多工位按序传入 Step 的动作、位置与可选工具类型，StepChanged 更新表现。只由权威端推进。地图回调不得再次维护一套进度。
4. 离线通过 InteractionContext 调用 Perform。联网由 Owner 提交模块请求，服务器重查条件并发布 ISharedState。所有端按相同顺序完成装配，保持索引稳定。道具位姿、污物列表与普通状态的分工见[同步约定](ARCHITECTURE.md#模块的共享状态与请求)。
5. HUD 按类型注册创建方法或可见条件，读取 Hud.World。把地图独有的视图和接线放入 Assets/Maps，通用代码不得根据场景名称猜测功能。

## 验收

用 FullToiletingAndGaitWorkOnStandardStall 检查标准设施复用，用 Map1、Map2、Map3 测试检查特殊通路，再按 [TESTING](TESTING.md) 跑完整测试、构建与进程探针。服务器和客户端必须来自相同的 NetworkBehaviour 布局。实机 Relay 需要另行验证。
