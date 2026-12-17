# 玩法模块化

2026-12-14。第 1–7 节保留提案基线（`origin/dev` 的 `75a02f6`）和待议范围。旧名称与并存实现描述迁移前的状态。现行语义以 [Glossary](../../GLOSSARY.md) 为准。

## 实施状态

A1 已由 MapCatalog 加载 MapRules。A3 按物品、设施、如厕、用水、步态、清洁拆分请求。A5 每帧读取 Intent。A7 归 Body/Camera，A10 通过 Hud 注册，A12 在 Diagnostics。B1–B12 已按职责归档，原 B13 观察者已由 #73 移除。Palace 保留崩坏值和结算，任务由 PalaceTaskManager 负责。具体接入见[架构](../ARCHITECTURE.md)与[复用指南](../REUSE_GUIDE.md)。

已批准 PC-1 和 PC-6 的范围见 Glossary。所有地图启用 Gait 与 OverviewCamera。Map3、Palace、Prison 启用 Clothing、Full，Palace 与 Prison 使用 Network。Palace 对局、多选和音效仍为 Palace 专属。PC-4 已按用户授权实现，见 [监狱](../PRISON.md)。

## 名称对照

| 采用的名称 | 移除或保留的旧名称 | 处理方式及删除阶段 |
| --- | --- | --- |
| MapRules | PalaceTrial、按场景名切换 | 读取规则字段 |
| GaitControls、Gait、GaitState | PalaceControls、PalaceGait、PalaceGaitState | 去掉地图前缀 |
| Clothing、ArmMeshes | PalaceClothing、PalaceArmMeshes | 由玩家外观驱动 |
| InteractionChoices、InteractionAudio、ToiletDetails | PalaceInteractionChoices、PalaceInteractionAudio、PalaceToiletDetails | 由能力开关控制 |
| Toilet.Seat、Toilet.Water | Toilet.PalaceSeat、Toilet.PalaceWater | 标准设施共用 |
| FlushState、PipeState、ToiletRules | PalaceFlushState、PalacePipeState、PalaceToiletRules | 纯规则留在 Core |
| PipeNode、PlumbingSystem、PipeControl、PipeView | PalacePipe、PalacePlumbing、PalacePipeControl、PalacePipeView | 统一交给 PlumbingNetwork 计算 |
| WaterAction、WaterView | PalaceWaterAction、PalaceWaterView | 用水与表现 |
| ISharedState、ISharedStateAuthority | ISharedFacilityState、ISharedFacilityAuthority | 所有设施共用 |
| ItemSync、DoorSync、ToiletingSync、WaterSync、GaitSync、CleaningSync | FacilitySync | 已移除，原脚本 GUID 给 DoorSync |
| InputReader、BodyController、HandsController、InteractionController、WaterController、ToiletingController | PlayerInput.Palace* | PlayerInput 保留 Prefab 入口，状态结算和擦拭位于 Toileting |
| Stage.Squatting（compat） | Full 过程沿用的排便阶段标签 | 实际坐姿由 FurniturePose 表示。待表现与同步改用独立流程状态后删除复用标签 |
| PipeNode.Water（legacy 镜像） | 旧设备直接写入的水量与堵塞 | PlumbingSystem 吸收设备差量。全部设备通过网络入口写入后移除差量适配 |
| PlumbingNetwork | Pipe（legacy） | 旧地图依赖整数堵塞快照和设施引用。完成旧地图管段配置及快照迁移后删除适配器 |
| RepairPoint | Map2Repair | 保留地图节点、提示和动画，移除独立五步状态机 |
| RepairPoint | Breakable（legacy） | 对抗破坏冷却、即时扳手修复及单槽快照。配置与同步迁移并通过对抗回归后删除 |
| Match、IRoundRules、VersusRules、PalaceRules | 两套独立启动和计时入口 | PalaceRound、PalaceRoundView 和 PalaceMaintenance 系列保留地图职责 |
| Gait | Classic（compat） | 保留配置枚举及输入路径，待旧配置迁移且辅助模式决定后移除 |

目标：以后做新地图（下一张是监狱）时，大部分玩法可以直接打开使用，不再按地图复制一套。

## 1. 现状问题（迁移前）

原来共享代码通过对局实例是否存在来判断地图，一起切换操作、相机、衣物、如厕和水路。对抗地图无法独立采用其中一项。管路、维修和胜负各自有两条执行路径，输入组件负责读取设备、处理动作和结算，玩家设施同步组件集中处理 28 个 RPC。地图增加时，输入、设施、HUD 和联机校验都要修改。迁移后的对应关系见上表。

## 2. 用户已做的决定（2026-12-14 本会话）

以下是用户在讨论中给出的方向，仍需按流程写入 GLOSSARY 才算批准：

- **步态控制贯穿所有地图**，参考《人类一败涂地》，现在的自动迈步节奏可能还太简单。
- **新地图：监狱。** 空间狭小；设定上食物中毒，拉屎撒尿频率高；玩家之间有碰撞和阻挡；步态更难。
- **一二三木头人只属于 Palace。**
- **Palace 改名为 Gallery**，并加入真实的“天花板”，即物理上的画廊内部，会出现观察者的眼睛、馆长的手电筒等。
- **现有 `gallery` 地图并入新 Gallery**：12-02 的四间风格厕所（洛可可宫廷、印象派室外公厕、表现主义扭曲、波普马赛克）成为新 Gallery 的区域。
- **相机保留现在的手感**：低头拖动即拉到身后、第一/第三人称切换自由。
- **重构不受时间限制**，以“以后做新地图能直接用的东西多”为准。

2026-12-14 晚，用户进一步决定：

- 项目按**四类玩法**组织：胡丹阳的 Gallery（现名 Palace）、Songyf24 的宇宙飞船（PR #66）、用户的后室（Map3）和监狱。
- 先做一个重构 PR：把公用模块拎出来，修掉本文第 1 节列出的问题。
- **不再改胡丹阳的地图**：Palace/Gallery 的场景与资源不动，改名与合并旧 gallery（PC-2）推迟，由胡丹阳决定时机。重构只移动、改名和通用化她的代码，Palace 的玩法行为保持不变。
- 监狱由 Claude 按自己的设计先做出来，设计见 [监狱](prison.md)。

## 3. 需要批准的语义变化

| 编号 | 变化 | 影响的 GLOSSARY 条目 |
| --- | --- | --- |
| PC-1（已实施） | 步态与平衡从“仅 Palace”改为所有地图通用；经典 WASD 移动退出正式玩法（是否保留为调试或辅助模式待定） | Player/Posture、Slipping 的 Palace 扩展、Palace 角色操作 |
| PC-2 | 地图名 `Palace` 改为 `Gallery`；旧 `gallery` 四间房并入，成为其区域；`PalaceRound` 等名称随之改名（**推迟**：2026-12-14 用户决定暂不改胡丹阳的地图） | Content/Map/Gallery、Content/Map/Palace、GameFlow/PalaceRound |
| PC-3 | Observer 扩展：画廊内部空间、天花板眼睛、馆长手电筒（移动、锥形视野、被墙遮挡） | GameFlow/PalaceRound/Observer |
| PC-4（已实现，数值待试玩） | 新增监狱地图：狭小空间、高频便意、玩家互相阻挡与推挤、步态难度更高 | Content/Map（新增）、Player/Urgency 的地图参数 |
| PC-5 | 新增玩家之间的推挤与外力（被推、被撞会失衡或摔倒） | Player/Posture、Slipping |
| PC-6（部分范围获批） | 原“仅 Palace”的规则改为可由地图开启：衣物、完整如厕、自动擦拭、统一供排水、水桶、交互多选和交互音效。原提案中的检修通道不在本轮批准范围内 | Facility/Pipe 的 Palace 修订、Toilet、Sink、RepairPoint |
| PC-7 | 对局流程统一，胜负条件按地图组合（活过时限、怀疑值满、崩坏值满、干净值归零等） | GameFlow、PalaceRound、Tidiness、Role |

改名只换名称、不改规则的部分（如 `PalaceGait` → 通用步态名）按 [CONTRIBUTING](../CONTRIBUTING.md) 记录采用与移除的名称；旧名称保留期间标 `legacy`/`compat`。

## 4. 模块划分

每个模块由四部分组成：**规则**（纯 C#，放 Core，可单测）、**组件**（MonoBehaviour，连接场景）、**同步**（服务器权威的共享状态和请求）、**表现**（视图、音效、HUD 元素）。地图不写模块逻辑，只声明开哪些模块和参数。模块名称优先沿用 GLOSSARY 已有概念（GameFlow、Player、Facility、Mess、Incident）。

### A. 运行底座

| # | 模块 | 现在在哪 | 职责 |
| --- | --- | --- | --- |
| A1 | 地图规则配置 | `MapRules` 与 `MapCatalog` | 每张地图一份配置：开启哪些模块、模块参数（如监狱的便意倍率、步态难度）。替换所有按地图写死的分支 |
| A2 | 玩家生命周期 | `Playground`、`Avatar`、`Match` | 出生点、加入与离开、断线、淘汰后观战、重生 |
| A3 | 权威与同步框架 | `PlayerSync` 与模块同步组件 | 统一的“共享状态 + 请求 + 服务器校验”写法，各模块自带同步。以现有 `ISharedFacilityState` 为起点 |
| A4 | 物理与外力 | 不存在 | 玩家间碰撞、推挤、冲量、碰撞层。移动目前是 Owner 权威（Player 预制体 `AuthorityMode: 1`），推挤需由服务器判定后把冲量发给被推者的客户端执行 |
| A5 | 输入与操作方案 | `InputReader`、`PlayerInput` 与控制器 | 按键映射、鼠标锁定、失焦处理、改键。只产出“意图”，不直接驱动身体 |
| A6 | 交互框架 | 各设施分散实现，`InteractionChoices` | 选目标（准星、锥形、距离）、提示、滚轮多选、按住进度、设施占用 |
| A7 | 相机 | `CameraController` | 保留 Palace 现有的低头拉远俯视作为所有地图的默认镜头，手感参数不变；如厕低头、爬行、检修、被盯住特写改成按优先级叠加的镜头模式，代替现在的 `if (PalaceTrial)` 分支 |
| A8 | 调度与随机 | 各功能各自计时 | 眼睛循环、设施故障、便意高峰、随机事件由服务器统一调度和抽随机，客户端只收结果 |
| A9 | 音频 | `InteractionAudio`（配置开启） | 脚步、冲水、开门、环境声，按共享状态变化播放并去重 |
| A10 | HUD 框架 | `VersusHud`、`PalaceRoundView` | 各模块注册自己的界面元素，地图配置决定显示哪些 |
| A11 | 设置与存档 | 仅外观存本机 | 灵敏度、音量、改键、外观 |
| A12 | 调试与验收工具 | `Probe`、`ServerProbe`、`PlayerMapShot` 在运行时程序集中（700 多行） | 移到独立位置，正式包不带 |

### B. 玩法模块

| # | 模块 | 来源 | 职责 |
| --- | --- | --- | --- |
| B1 | 步态与平衡 | `GaitControls`、`Gait`、`GaitState` | 所有地图通用。迈步节奏、重心与支撑、外力导致的失衡、摔倒与爬起；GLOSSARY 已批准未实现的滑倒在此实现。地图可调难度 |
| B2 | 姿态与双手 | `Posture`、`Movement`、`ArmMeshes`、手部输入 | 站、蹲、坐、躺、爬；左右手持物与抓握；瞄准 |
| B3 | 身体状态 | `PlayerNeeds`、`NeedsRules` | 急迫值、忍耐与失控、镇定值与呕吐、舒爽度、角色参数。增长速度可由地图覆盖 |
| B4 | 衣物 | `Clothing` | 脱裤、穿回等玩法状态（与外观换装分开） |
| B5 | 如厕 | `ToiletingView`、`ToiletingController`、`PlayerInput.Seat`、`Toilet.Seat`、`Toilet.Water`、`StoolOutput` | 入座或蹲下、对准、排出（粪便种类）、擦拭（卷纸）、冲水。两套合一 |
| B6 | 污物与清洁 | `Mess`、`MessLook`、拖把、`PuddleTrails` | 粪便、积水、呕吐物；清洁工具；对干净值或崩坏值的影响 |
| B7 | 管路与水 | `Pipe`、`PipeNode`、`PlumbingSystem`、`PlumbingNetwork` | 三套合一：供排水、水量账本、堵塞、倒灌、阀门、水桶 |
| B8 | 设施与物品 | `Door`、`StallDoor`、`HingedContainer`、`Item` | 门、柜、开关、拾取、单件携带、丢掷 |
| B9 | 维修 | `RepairPoint`、`Map2Repair`、`Breakable` | 以 `RepairPoint` 为准，迁入 Map2 五步维修 |
| B10 | 事故与事件 | `MatchDirector`、倒灌 | GLOSSARY 的 Incident：倒灌、停电、随机事件，由 A8 调度 |
| B11 | 对局流程与胜负 | `Match`、`PalaceRound`、`MatchContext` | 一个流程，胜负条件可插拔（见 PC-7）；计时、开局、结算、统计 |
| B12 | 身份与阵营 | `RoleRegistry`、`Roles` | 捣蛋者与保洁队，地图选择开或不开 |
| B13 | 监视与 NPC | `Observer` 与 `PalaceRound` | Gallery 专用玩法，但部件通用：全局视线（天花板眼睛）、锥形视线加遮挡（手电筒）、巡逻寻路、怀疑值。寻路和 NPC 目前完全没有 |

### C. 外围

| 模块 | 现在在哪 | 说明 |
| --- | --- | --- |
| 大厅、准备房与换装 | `LobbyController`、`ToiletLobby`、`PlayerAppearance` | 相对独立，保持 |
| 地图内容与生成工具 | `Assets/Editor`（约 1.1 万行） | 每张地图的场景、资源和生成脚本 |
| 联机会话与服务器 | `Session`、`LobbyRoom`、broker、`scripts/deploy_server.py` | 建房、连接、部署 |

## 5. 各地图的配置示例（原提案，实际取值见实施状态）

四类玩法各自一份地图配置，共用 A、B 两组模块：

| 玩法 | 负责人 | 操作与身体 | 如厕与水 | 对局 | 特有 |
| --- | --- | --- | --- | --- | --- |
| Gallery（现名 Palace） | 胡丹阳 | B1 标准难度 | B4、B5、B7 全开 | 活过时限；怀疑值或崩坏值满即失败 | B13 天花板眼睛（以后加馆长手电筒） |
| 宇宙飞船（PR #66） | Songyf24 | 待定 | 待定 | 空气储备、破洞维修、十分钟 | 建议改为“地图配置 + 自己的组件”再合入 |
| 后室（Map3） | 用户 | B1 标准难度 | B4、B5 | 待定 | 传送接缝、镜面 |
| 监狱 | 用户（Claude 先做） | B1 高难度；A4 推挤开启 | B3 便意倍率高；B7 堵塞 | 合作越狱，见 [监狱](prison.md) | 点名、挖洞、碎石处理 |

Map1、Map2、Playground 与旧 gallery 保留为对抗模式（B12 身份、干净值），沿用同一套模块。

## 6. 迁移顺序

本轮按一个 PR 的范围拆分本地提交。先引入 MapRules 并移动目录，再泛化标准设施和操作。随后拆分 RPC 和输入，统一管路、维修、对局与 HUD，整理诊断和批处理入口。最后用独立提交打开全地图步态，并更新语义和回归证据。未改动 Palace 场景、美术资源或布局。

## 7. 待定问题

- B1 平衡模型做到什么程度：继续用 CharacterController 作根节点、只在摔倒时切布娃娃（联机风险小，推荐）；还是整套换成物理驱动的主动布娃娃（手感更像《人类一败涂地》，联机同步要大改）。
- 经典 WASD 移动是否保留为调试或辅助模式。
- 监狱的对局目标与胜负条件。
- 馆长是 NPC 还是由玩家扮演；被手电筒照到的后果。
- 合并后 Gallery 的空间布局：四间风格房放在画廊的哪里，天花板内部怎么连通。
- PR #66 太空地图是否按本提案的写法调整后再合入。
- 本提案涉及路线图的 Stage 2（提取 Core 规则）；按 [ROADMAP](../ROADMAP.md) 需用户确认后推进。

## Semantic Diff

Semantic-Diff: changed

- Added / Removed 均为 none。
- Changed 涉及 Gameplay / Player / Posture（含 Slipping）、Input 以及 Facility 下的如厕、衣物与供排水能力适用范围。原地图名称与 Palace 胜负规则保留。
- Reason 为各地图共用同一套身体操作，并按地图配置复用原有能力。
- Human Approval 见用户 2026-12-14 的 PC-1、PC-6 任务说明及 [Glossary](../../GLOSSARY.md)。PC-2 和其他待议提案不在本次变更内。
