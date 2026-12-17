# 白金汉宫侍从任务系统实现与测试报告

## 2026-12-17 任务物品改真实模型与纯手部交互

- 去掉任务站点所有方块/占位几何：`Assets/Editor/PalaceTaskSetup.cs` 不再调用 `GameObject.CreatePrimitive`，删除 `Assets/Materials/Palace/Tasks` 占位材质目录；43 个任务对象、74 个工具、6 个可搬运物体全部改用工程现有模型资产（Palace 家具/FBX、Gallery 道具、WC 刷子、模型桌椅/地毯/烛台等），统一缩放、落地/靠墙定位并剥离副本上的既有交互脚本与碰撞体，交互碰撞仅使用不可见 trigger。
- 任务站点不再生成方块底座（移除 `PropSupportReview.SupportStation` 对任务站点的调用）与任务 ID TextMesh 标签；状态可视化（污渍/水渍/漏水等）若存在也改用工程现有 Mess/污迹 FBX 模型。
- 任务交互改为纯左右手：
  - `PalaceTaskObject` / `PalaceTaskTool` / `PalaceTaskMovable` 的 `Prompt` 返回空，不再显示 E 选项文案；
  - `PlayerInput.RefreshFocus` 将任务对象/工具/可搬运道具从 E 准星焦点排除，`TryInteract` 不会通过 E 操作它们；
  - 任务对象保留手部接触式长按/短点机制（`IHoldInteractable`，`HoldDuration=.45`），必须由左右手选中并完成任务动作；工具仅通过左右手拾取/搬运/使用。
- 适配团队在 dev 上新增的落地测试：工具根节点以地面为轴、模型底部贴地；`ReleaseTo` 落到 `FloorY`；`ApplySharedThrow` 保留非 trigger 落地碰撞；`PalaceStationFixturesUseModelVisualsInsteadOfBlocks` 检查每个任务对象有真实网格、无 Cube、可见渲染器且无底座方块；新增 `TaskStationsUseModelVisualsWithNoPrimitiveBlocksOrTaskMaterials` 检查任务对象/工具/可搬运物体模型、材质 URP、无占位材质目录与无 CreatePrimitive 生成逻辑。
- 测试：`PalaceTask` 过滤 49/49 通过（含 37 项任务、五项随机分配/同时验收/UI 动画、手部-only BA-01、模型视觉检查、团队新增落地测试），`Palace` 过滤 97/97 通过，EditMode 140/140 通过；PlayMode 全量（`Artifacts/20261217T135722Z-274070-test-playmode`）311 项中 307 通过、3 项既有忽略；唯一的 `PuddleAddsDisgustOnlyNearby`（Playground 场景时序测试，与 Palace 任务无关）在批量运行中抖动失败，单独重跑通过（`Artifacts/20261217T140847Z-1927a7-test-playmode` 1/1）。
- 仍限制：队友/美术资源中个别 FBX 主网格名可能为 `Cylinder` 等通用名（例如 WC 刷子），但均为工程已有真实模型而非方块占位；正式美术位置、材质观感及真人双手操作手感仍需 GUI 人工验收。

## 2026-12-17 改造：清理观展人、左上角五项随机任务栏

> 本节记录本轮改造；下方保留上一轮 37 项任务实现的历史记录，凡与本节的“单任务/任务板切换”描述冲突处，以本节为准。

### 1. 删除的观展人相关内容

- 删除脚本与目录：`Assets/Modules/Watch/Observer.cs`、`Observer.cs.meta`、`Assets/Modules/Watch.meta`（`Assets/Modules/Watch/` 目录已移除）。
- 删除专属资源：`Assets/Materials/Palace/ObserverEye.mat(.meta)`、`Assets/Materials/Palace/ObserverEye.shader(.meta)`。
- `Assets/Maps/Palace/PalaceRound.cs`：移除 `Observer` 调度器、`ObserverStarts`/`ObserverDurations`、`PlannedVisits`/`VisitsStarted`、`EyeAlpha`、`Suspicion`/`SuspicionPerMeter`、`RecordTravel` 与位置追踪、观察者导致的失败分支与共享字段；保留十分钟计时、维修故障/磨损、`Collapse` 崩坏值、终局结果和共享状态（共享条目缩减为 4 项）。
- `Assets/Maps/Palace/PalaceRoundView.cs`：移除 `ObserverMaterial`、`BuildEyes`/巨眼、观展人提示、左上角怀疑值/崩坏值面板；保留计时器、右上地图、底部手部提示与结算返回界面。
- `Assets/Modules/Audio/InteractionAudio.cs`：移除 `Cue.Observer`、`Cue.Murmur`、2D 观展人/低语播放逻辑与 `CreateMurmur` 音频合成；保留柜门、门、冲水、拾取音效。
- `Assets/Editor/PalacePropSetup.cs` 不再创建/绑定 `ObserverEye.mat`；`Assets/Editor/PalaceBuilder.cs` 与 `Assets/Maps/Palace/PalaceRules.cs` 的观展人注释清理。
- `Assets/Scenes/Palace.unity` 已通过 Unity API 重新保存：不再包含 `ObserverMaterial`、`SuspicionPerMeter`、旧任务板对象等序列化数据；自动化测试确认场景无 Missing Script/Missing Prefab 组件、无 Observer eye 对象、ObserverEye 资源不存在。
- 同步更新了 `PalaceRoundTests`、`PalaceInteractionFeedbackTests`、`PalacePresentationTests`、`DressingRoomTests` 中依赖观展人/旧共享字段的测试，不降低其他验收标准。

### 2. 左上角五项任务栏（UI 与动画）

- `Assets/Modules/Tasks/PalaceTaskView.cs` 重写为左上角简洁清单：
  - 锚点固定在屏幕左上角（`anchorMin/Max=(0,1)`，`anchoredPosition=(12,-12)`），面板 316×238，深色半透明背景与既有 Palace HUD 风格一致，不占主要视野。
  - 标题 `PALACE DUTIES`；五行来自当前玩家 `PalaceTaskAssignment.Tasks` 的真实 `TaskName`/`TaskArea`，不写死任务数据。
  - 每一行包含自绘空心方框、任务名称、区域；所有 UGUI `Text` 均使用 `HandwritingFont.Shared`（与 Palace 现有手写字体一致）。
  - 完成动画：空心框切换为勾选精灵（0.18 秒淡入/轻微放大）；名称上的划线使用独立 `Image`，宽度从 0 按 ease-out 在 0.38 秒内延伸至文字宽度（从左向右）；动画结束保持打勾与划线；每行独立动画，不影响其他四项。
  - 完成状态来自 `PalaceTaskRuntime.Completed`，`CompletionAnimationPlayed` 与 `CompletionAnimationPlays` 保存在 Runtime 层；UI 刷新或 `Rebuild()` 后显示最终状态且不重复播放动画。
  - 测试接口：`Rows`（`PalaceTaskRow` 的 `TaskId/TaskName/TaskArea/Completed/Checked/Animating/StrikethroughProgress/StrikethroughWidth/AnimationPlays`）、`AdvanceAnimations`、`Refresh`、`Rebuild`。
- 旧左上角 UI（怀疑值/崩坏值/观展人提示）已从 `PalaceRoundView` 移除，不保留两套重叠左上角 HUD。

### 3. 随机任务分配系统

- 数据结构按玩家归属：`PalaceTaskManager` 维护 `Dictionary<ulong, PalaceTaskAssignment>`，每个 `PalaceTaskAssignment` 保存 `PlayerId`、`Owner (Movement)`、`Seed`、`RoundSerial` 与 5 个独立 `PalaceTaskRuntime`；本地玩家当前使用 `LocalPlayerId = 0`，没有全局共享任务列表。
- 抽样规则：
  - 从通过场景绑定校验的 `PalaceTaskCatalog` 任务定义中抽样；默认 37 项全部有效，缺失对象/字段/规则/步骤的任务会被过滤。
  - 使用可注入种子的 `System.Random(seed)` 做 Fisher-Yates 无放回抽样，取前 5 项，保证五项互不重复且均匀随机，不按目录顺序取前五项。
  - `seed == 0` 使用正常随机种子；测试可向 `BeginNewRound(seed)`、`AssignPlayerTasks(playerId, owner, seed)` 传入固定种子复现结果；`BeginRoundWithTasks(...)` 为测试/自定义提供确定性五任务集合。
- 时机与稳定性：
  - `PalaceRound.BeginRound()` 在每局开始调用 `PalaceTaskManager.BeginNewRound(seed)`，清除玩家分配、恢复全部任务对象初始状态并分配一次五项任务。
  - 同一局中 `EnsureLocalAssignment()`、`AssignPlayerTasks` 重复调用、UI `Refresh`/`Rebuild`、玩家对象引用变化都不会重新抽取；`Owner` 仅更新引用，`RoundSerial` 与 Runtime 保持不变。
  - 新一局（新场景或再次 `BeginNewRound`/`BeginRoundWithTasks`）产生新分配。

### 4. 五项任务同时追踪与自动验收

- `PalaceTaskManager.EvaluateAll()` 遍历所有玩家 `PalaceTaskAssignment` 的 5 个 `PalaceTaskRuntime`，对每个未完成任务调用既有 `AllConditionsMet` 检查原始 `TaskDefinitionData.Conditions`；没有“当前任务”概念，不需要任务板切换或手动提交。
- 每项任务仍使用原有 `TaskId`、`ObjectId`、`Conditions`、`Steps`、`TaskRule`、`TaskRuntime` 与真实场景对象状态；动作规则仍先改变物品状态，再由完整条件组合验收。
- 完成时更新对应 Runtime 的 `Completed/CompletionEvents/CompletionAnimationPlayed`，只向订阅者发送一次 `TaskCompleted(assignment, runtime)`；完成一项不会改变其他四项的 Runtime 或完成状态。
- 旧 `PalaceTaskBoard` 及 Scene 中两块任务板已移除；`PalaceTaskManager` 移除全局 `CurrentTaskId/SelectTask/NextTask/CycleBoard` 切换接口，避免两套矛盾状态。
- 新增 `Assets/Tests/PlayMode/PalaceTaskAssignmentTests.cs`：覆盖随机分配、相同种子复现、新一局重新分配、UI 刷新/重复分配不重抽、五项同时追踪及任意顺序完成、完成后不重复事件、UI 五项显示/手写字体/左上位置/复选框/划线动画只播放一次/刷新与重建持久化、观展人与旧任务板清理检查。
- 原有 `PalaceTaskTests` 的 37 项逐项五类验收全部保留，调整为使用每局五项集合中的确定性任务集合进行验证，未降低原验收条件。

### 5. 修改、新增、删除文件清单

- 新增/更新实现：
  - `Assets/Modules/Tasks/PalaceTaskManager.cs`（每玩家五项分配、随机种子、同时追踪与自动验收）
  - `Assets/Modules/Tasks/PalaceTaskView.cs`（左上角五项任务栏、复选框与划线动画）
  - `Assets/Editor/PalaceTaskSetup.cs`（刷新 37 项任务站点时不创建旧任务板）
  - `Assets/Scenes/Palace.unity`（清理观展人/任务板序列化内容；保留 37 项任务站点、对象、工具、可搬运物体、HUD）
  - `Assets/Tests/PlayMode/PalaceTaskTests.cs`、`Assets/Tests/PlayMode/PalaceTaskAssignmentTests.cs`
  - `Assets/Maps/Palace/PalaceRound.cs`、`Assets/Maps/Palace/PalaceRoundView.cs`、`Assets/Maps/Palace/PalaceRules.cs`
  - `Assets/Modules/Audio/InteractionAudio.cs`
  - `Assets/Editor/PalaceBuilder.cs`、`Assets/Editor/PalacePropSetup.cs`
  - `Assets/Tests/PlayMode/PalaceRoundTests.cs`、`DressingRoomTests.cs`、`PalaceInteractionFeedbackTests.cs`、`PalacePresentationTests.cs`
  - `docs/DEVELOPMENT_STATUS.md`
  - `PALACE_TASK_IMPLEMENTATION_REPORT.md`
- 删除：
  - `Assets/Modules/Watch/Observer.cs`、`Assets/Modules/Watch/Observer.cs.meta`、`Assets/Modules/Watch.meta`（目录 `Assets/Modules/Watch/`）
  - `Assets/Materials/Palace/ObserverEye.mat(.meta)`、`Assets/Materials/Palace/ObserverEye.shader(.meta)`
  - `Assets/Modules/Tasks/PalaceTaskBoard.cs(.meta)`（上一轮新增、未跟踪；旧任务板移除）
- 保留未改动的既有通用玩家/交互/联机基础设施（`Movement`、`HandsController`、`InteractionRegistry`、`Item`、`HingedContainer`、`RepairPoint`、`Facilities` 等）。

### 6. Unity 自动化测试结果

| 检查 | 结果 | 证据目录 |
| --- | --- | --- |
| `PalaceTaskTests` + `PalaceTaskAssignmentTests`（过滤 `PalaceTask`） | 44 / 44 通过 | `Artifacts/20261216T172802Z-6b9250-test-playmode` |
| `Palace` 过滤回归（既有 Palace + 新任务测试） | 90 / 90 通过 | `Artifacts/20261216T171243Z-177931-test-playmode` |
| `test-editmode` | 130 / 130 通过 | `Artifacts/20261216T171750Z-155937-test-editmode` |
| `test-playmode` 全量 | 296 通过、0 失败、3 既有忽略（共 299；含 PalaceTask 44） | `Artifacts/20261216T171825Z-52f91f-test-playmode` |
| `palace-tasks` 生成/清理 | 通过；37 tasks / 37 definitions / 43 objects / 74 tools / 6 movables，无旧任务板 | `Artifacts/20261216T170912Z-65c58d-palace-tasks` |

### 7. 当前仍然存在的问题

1. 按本轮要求未实现 NGO/服务器权威同步、玩家间任务共享、晚加入同步；当前只有本地玩家 `PlayerId=0` 实际运行五任务闭环。
2. `PalaceRound` 共享状态条目由 8 项缩减为 4 项，旧版本联机客户端与当前版本共享布局不兼容；同版本房主及普通客户端按各自本地角色分配任务。课程专服需同步更新构建。
3. 任务 HUD 动画已通过自动化状态/进度测试，未进行人工视觉与手感验收；占位道具与正式美术位置仍待人工走查。
4. 37 项任务现有测试通过 `BeginRoundWithTasks` 注入包含目标任务的五项集合来保持逐项覆盖；正式随机开局的组合体验需在 Unity GUI 中人工试玩确认。
5. 现行任务及胜负规则见 `GLOSSARY.md` 的 PalaceTask 和 PalaceRound。

### 8. 后续多人联机同步需要修改的接口

- `PalaceTaskManager.BeginNewRound(int seed)`：应由服务器在每局开始时生成/广播种子与每名玩家 `PalaceTaskAssignment`（或由服务器下发每人五任务集合），客户端只接收分配结果，不自行随机。
- `PalaceTaskManager.AssignPlayerTasks(ulong playerId, Movement owner, int seed)` 与 `PalaceTaskAssignment`：已将归属键设计为 `PlayerId`，后续可将 `PlayerId` 绑定到 NGO 的 `ClientId/OwnerClientId`，按玩家下发独立五项任务。
- `PalaceTaskManager.EvaluateAll()` / `TaskCompleted`：需要改为服务器权威检查（或同步任务目标字段快照后由服务器验收），并通过 RPC/NetworkList 广播 `Completed`、`CompletionEvents`、`CompletionAnimationPlayed/Plays` 与结算状态。
- `PalaceTaskObject` / `PalaceTaskMovable` 的状态字段（DirtLevel、IsOpen、Position/Rotation 等）目前只存在本地场景对象；接入联机时需在现有 `Facilities` 共享状态或专用任务状态列表中增加按 `ObjectId + Field` 同步，服务器校验任务动作与工具条件，客户端只应用快照并保留本地动画状态。
- `PalaceTaskView` 已只读取 `PalaceTaskAssignment`/`PalaceTaskRuntime`，联机时保持 UI 只读，不本地触发完成事件或随机分配。

## 工程审查与同步记录

- 任务开始基线：`feat/space-multiplayer`（`e11e2e0`）。用户要求拉取远程最新代码并切换任务实现分支后，已执行 `git fetch origin`，远程公共分支最新为：
  - `origin/dev` = `58df93f51828aeaf5307745a9ce947e8c0ce3550`（2026-12-17，「Merge pull request #72 from HPZ07-end/feat/space-multiplayer」）
  - `origin/main` = `e43122a`
- 已创建并切换到分支 `feat/palace-tasks`（基于 `origin/dev` `58df93f`）。原分支 `feat/space-multiplayer` 未改写。切换前本地未提交的旧版 13 文件差异已备份为 `pre-existing-uncommitted-13.patch`（临时目录），未带入新分支，新分支采用远程 `origin/dev` 最新版本。
- 自上次同步（`e11e2e0`）检查了 `GLOSSARY.md`：新增/更新了 WASD 方向移动修订、Lobby 会合与地图门流程、Palace 双弧梯/服装规则、Space 联机规则；本任务未擅自新增或改写 GLOSSARY 概念。任务配置数据与状态机按用户提供的《白金汉宫侍从任务系统设计与实现规格.md》落地，Semantic-Diff 声明见文末。
- 已复用且未重写的现有系统：
  - `Palace` 场景（33 个区域、双弧梯、现有家具、照明、供排水、维修点、PalaceRound、镜面反射、HUD 骨架与手写字体）。
  - 输入与交互：`InputReader`/`PlayerInput`、`InteractionRegistry`/`InteractableComponent`、`GaitControls` 左右手、`Item`/`PlaceableItem`、`HeldItemVisual`、`HingedContainer`、`RepairPoint`、`FixtureSwitch`、`ToiletFlushButton` 等。
  - 联机与状态同步：`Facilities`、`DoorSync`、`ItemSync` 等保持不变；本轮新任务状态目前为单场景本地权威状态，未接入多人共享同步。
- 现有工程缺口：没有通用任务配置/实例/验收/UI；没有绑定到场景的 37 项任务对象与工具；没有任务状态字段、条件组合与任务重置/重复触发保护。
- 新增/修改文件：
  - 新增 `Assets/Modules/Tasks/`：`PalaceTaskData.cs`、`PalaceTaskCatalog.cs`、`PalaceTaskStation.cs`、`PalaceTaskObject.cs`、`PalaceTaskTool.cs`、`PalaceTaskMovable.cs`、`PalaceTaskManager.cs`、`PalaceTaskView.cs`、`PalaceTaskBoard.cs`、`PalaceTaskSpecs.cs`。
  - 新增 `Assets/Editor/PalaceTaskSetup.cs`（Unity API 生成/更新任务站点、材质与目录资源，不覆盖既有对象）。
  - 新增资源：`Assets/Settings/PalaceTasks/PalaceTaskCatalog.asset`、`Assets/Materials/Palace/Tasks/*.mat`。
  - 修改 `Assets/Scenes/Palace.unity`（新增 `Palace task stations` 根节点、37 个任务站点、43 个任务状态对象、74 个工具、6 个可搬运物体、2 块任务板、任务管理器与任务 HUD 组件）。
  - 修改 `Assets/Editor/Automation.cs` 增加 `PalaceTasks`，`scripts/unity.py` 增加 `palace-tasks` 入口。
  - 新增 `Assets/Tests/PlayMode/PalaceTaskTests.cs`（37 项任务各 1 个五类验收用例 + 1 个定义绑定校验 + 1 个 BA-01 现有输入链路用例）。

## 架构与运行方式

- 任务系统采用“静态配置 + 场景对象状态 + 条件验收”：
  - `PalaceTaskCatalog`：37 条 `TaskDefinitionData`（TaskId/名称/区域/描述/任务类型/目标对象/条件/操作步骤）。
  - `PalaceTaskObject`：可复用状态对象，保存按需字段（DirtLevel、IsOpen、WaterLevel 等），每个玩家动作由可配置 `TaskRule` 驱动，动作可要求手持工具、跨对象前置条件和消耗/释放工具；自动变化支持加热与注水。
  - `PalaceTaskTool`：继承现有 `Item`，可被现有左右手/拾取系统拿取、放下、投掷；规则校验 ToolId，安装时离开手持槽并隐藏。
  - `PalaceTaskMovable`：继承现有 `Item` 并实现 `IPlaceableItem`，任务读取真实 Transform 位置与旋转，支持搬起、放下和大型/平面物体摆放。
  - `PalaceTaskManager`：按 `ObjectId` 绑定场景对象，计算全部必要条件；完成事件每局每任务只触发一次；支持任务切换、重置单项/全部、定义完整性校验与场景恢复。
  - `PalaceTaskView`：Palace 专用 HUD（手写字体），显示当前任务、区域、描述、条件实时值与完成状态。
  - `PalaceTaskBoard`：入口大厅两块实体任务板，E 切换当前任务/重置已完成任务；不提供直接完成任务按钮。
- 玩家操作路径：沿用既有 E 准星/长按交互和左右手抓取放置；任务板只负责切换与重置，所有任务完成均由物品最终状态判定。没有实现奖励、Bonus、积分或奖励结算。
- 复现命令（Windows Unity 6000.3.26f1，先关闭 GUI 保存工程）：
  - `set UNITY_EDITOR=D:/NewApp/Unity/Unity/Editors/6000.3.26f1/Editor/Unity.exe`
  - `python scripts/unity.py palace-tasks`（生成/刷新任务站点与目录资源）
  - `python scripts/unity.py test-playmode --test-filter PalaceTaskTests`
  - `python scripts/unity.py test-playmode --test-filter Palace`
  - `python scripts/unity.py test-editmode`

## 测试汇总与总体状态

| 检查 | 结果 | 证据目录 |
| --- | --- | --- |
| 任务站点/资源生成（palace-tasks） | 通过；37 tasks / 37 definitions / 43 objects / 74 tools / 6 movables | `Artifacts/20261216T161901Z-d28d4b-palace-tasks` |
| PalaceTaskTests（37 项五类验收 + 定义绑定 + BA-01 输入链路） | 39 / 39 通过 | `Artifacts/20261216T163003Z-a24cc8-test-playmode` |
| Palace 回归过滤（含既有 Palace 测试与本任务测试） | 87 / 87 通过 | `Artifacts/20261216T163147Z-0b2f1d-test-playmode` |
| EditMode 全量 | 130 / 130 通过 | `Artifacts/20261216T163658Z-1a4884-test-editmode` |
| PlayMode 全量 | 293 通过、0 失败、3 既有忽略（共 296；含 PalaceTaskTests 39） | `Artifacts/20261216T163722Z-aa22bb-test-playmode` |
| 手工真人操作/多人联机同步 | 未执行（脚本测试与交互规则验收已做，真人体感、双设备和网络共享状态未验证） | — |

- 已完成任务：37 / 37（自动验收状态 `PASSED`）。
- 未完成任务：0。
- 阻塞任务：0。
- 总体限制（每项任务共同遗留）：
  1. 新任务状态未接入 NGO/服务器权威同步与晚加入同步；联机客户端目前不会共享 37 项任务状态（仅单机/本地交互闭环）。
  2. 任务道具为程序化占位体与状态可视化子物体，正式美术与真人手部动画/视线可达性待人工验收。
  3. 数值阈值、清洁区域数、湿度/水位/温度速率为第一版可调实现值；布料使用离散状态而非真实布料物理；液体使用数值与缩放可视化而非真实流体。
  4. 每项任务五类测试由 PlayMode 测试直接通过现有 Item 拾取/释放接口和场景规则执行，BA-01 额外经 `PlayerInput.TryInteract()`/`InteractionRegistry` 实走；其余任务的完整鼠标手部操作手感未逐一人工录制验收。
  5. 任务验收后仍可对同一场景对象执行规则（完成任务状态保持已完成，不重复触发事件），符合“完成后物品保持正常状态/只触发一次”的自动化验收；如需完成后锁定交互可在后续配置层增加。

## 37 项任务详情

## BA-01 清洁马桶

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
马桶、清洁剂、马桶刷、冲水按钮；场景区域：WC；任务站点位于 `Palace task stations/WC/BA-01 清洁马桶 station`。
额外实现对象：ba01_toilet（污渍可视化子物体随 DirtLevel 隐藏）、detergent、toilet_brush、冲水规则。

### 操作流程
E/手持拿取清洁剂 → 对准马桶涂抹（AgentApplied=1）→ 换马桶刷，分 3 次擦洗（DirtLevel 100→66→32→0，RegionsRemaining 3→0）→ 空手按冲水按钮（FlushSucceeded=1）。

### 状态变化
DirtLevel 100→0；RegionsRemaining 3→0；AgentApplied 0→1；FlushSucceeded 0→1；Usable 始终 1，全部条件满足后任务完成。

### 验收条件
DirtLevel <= 0；RegionsRemaining <= 0；FlushSucceeded >= 1；Usable >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_01_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-02 疏通马桶

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
堵塞马桶、皮搋子、排水口/冲水按钮；场景区域：WC；任务站点位于 `Palace task stations/WC/BA-02 疏通马桶 station`。
额外实现对象：ba02_toilet（水位可视化子物体）、plunger；堵塞时冲水测试被规则拒绝。

### 操作流程
拿取皮搋子 → 对准堵塞马桶按压 4 次（PressCount 0→4）→ 用皮搋子清除堵塞物（IsBlocked 1→0，BlockageCount 1→0，WaterLevel 100→15）→ 空手冲水测试（FlushSucceeded=1）。

### 状态变化
IsBlocked 1→0；BlockageCount 1→0；WaterLevel 100→15；PressCount 0→4；FlushSucceeded 0→1。

### 验收条件
IsBlocked <= 0；BlockageCount <= 0；WaterLevel <= 40；FlushSucceeded >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_02_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-03 更换厕纸

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
厕纸架、空纸芯、新厕纸卷；场景区域：WC；任务站点位于 `Palace task stations/WC/BA-03 更换厕纸 station`。
额外实现对象：ba03_holder（旧纸芯子物体随 OldRemoved 隐藏）、paper_roll。

### 操作流程
空手取下空纸芯（OldRemoved=1）→ 拿新厕纸卷安装到纸架（Installed=1，PaperRemaining=40，工具被安装消耗）→ 空手调整方向（SlotAligned=1）。

### 状态变化
Installed 0→1；PaperRemaining 0→40；OldRemoved 0→1；SlotAligned 0→1；HolderNormal 始终 1。

### 验收条件
Installed >= 1；SlotAligned >= 1；PaperRemaining >= 20；HolderNormal >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_03_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-04 清理地面积水

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
地面积水、拖把、拖把桶；场景区域：Bathroom；任务站点位于 `Palace task stations/Bathroom/BA-04 清理地面积水 station`。
额外实现对象：ba04_bucket、ba04_floor（积水可视化子物体）、mop；未浸湿拖把时拖地规则拒绝。

### 操作流程
拿拖把 → 对准拖把桶浸湿（ba04_bucket.MopWet=1）→ 对准积水地面拖 3 次（PuddleCount 3→0，WetnessLevel 100→0，RegionsRemaining 3→0）。

### 状态变化
MopWet 0→1；PuddleCount 3→0；WetnessLevel 100→0；RegionsRemaining 3→0。

### 验收条件
PuddleCount <= 0；WetnessLevel <= 10；RegionsRemaining <= 0；ba04_bucket.MopWet >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_04_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-05 修理水龙头

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
水龙头、供水阀门、管道连接处、扳手、密封圈；场景区域：Bathroom；任务站点位于 `Palace task stations/Bathroom/BA-05 修理水龙头 station`。
额外实现对象：ba05_valve、ba05_faucet（漏水可视化子物体）、wrench、seal_ring；未关阀拆卸会被拒绝。

### 操作流程
空手关闭供水阀门（ValveOpen 1→0）→ 需阀门已关：扳手拆旧件（OldSealRemoved=1）→ 安装新密封圈（SealInstalled=1，LeakRate=0，消耗密封圈）→ 扳手拧紧接头（JointFixed=1）→ 空手恢复供水（ValveOpen=1）→ 空手开水测试（WaterFlowTestPassed=1）。

### 状态变化
ValveOpen 1→0→1；OldSealRemoved 0→1；SealInstalled 0→1；JointFixed 0→1；LeakRate 100→0；WaterFlowTestPassed 0→1。

### 验收条件
SealInstalled >= 1；JointFixed >= 1；ValveOpen >= 1；LeakRate <= 0；WaterFlowTestPassed >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_05_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-06 补充洗手液

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
洗手液瓶、补充罐、洗手液架；场景区域：Bathroom；任务站点位于 `Palace task stations/Bathroom/BA-06 补充洗手液 station`。
额外实现对象：ba06_bottle、soap_refill；容量不足或未盖盖时无法安装/测试。

### 操作流程
空手取下空瓶（BottleInstalled 1→0）→ 开盖（CapOpen=1）→ 拿补充罐倒入（SoapAmount 0→100）→ 盖盖（CapOpen=0）→ 装回架上（BottleInstalled=1）→ 空手按压泵头测试（PumpDispenseTestPassed=1）。

### 状态变化
BottleInstalled 1→0→1；CapOpen 0→1→0；SoapAmount 0→100；PumpDispenseTestPassed 0→1；Overflow 始终 0。

### 验收条件
SoapAmount >= 80；BottleInstalled >= 1；PumpDispenseTestPassed >= 1；Overflow <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_06_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-07 清洁镜子

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
浴室镜、喷雾清洁剂、抹布；场景区域：Bathroom；任务站点位于 `Palace task stations/Bathroom/BA-07 清洁镜子 station`。
额外实现对象：ba07_mirror（水渍可视化子物体）、spray_bottle、cloth；未喷洒时擦拭规则拒绝。

### 操作流程
拿喷雾对准镜面喷洒（Sprayed=1）→ 换抹布分 3 次擦拭镜面区域（DirtLevel 100→0，RegionsRemaining 3→0）。

### 状态变化
Sprayed 0→1；DirtLevel 100→0；RegionsRemaining 3→0。

### 验收条件
DirtLevel <= 0；RegionsRemaining <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_07_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-08 清理垃圾桶

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
垃圾桶、垃圾袋、垃圾、备用垃圾袋、垃圾收集点；场景区域：Bathroom；任务站点位于 `Palace task stations/Bathroom/BA-08 清理垃圾桶 station`。
额外实现对象：ba08_bin、ba08_disposal、bag_full、new_bag。

### 操作流程
空手打开垃圾桶（BinOpen=1）→ 拿满垃圾袋对准垃圾桶取出（BagRemoved=1，TrashCount 10→0）→ 带满袋到垃圾收集点投放（BagsDeposited=1，工具被消耗）→ 拿新垃圾袋安装（NewBagInstalled=1）→ 空手关闭垃圾桶（BinOpen=0）。

### 状态变化
BinOpen 0→1→0；TrashCount 10→0；BagRemoved 0→1；BagsDeposited 0→1；NewBagInstalled 0→1。

### 验收条件
TrashCount <= 0；NewBagInstalled >= 1；BinOpen <= 0；BagsDeposited >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_08_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-09 清洁并准备浴缸

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
浴缸、浴缸塞、浴缸龙头、清洁刷、清洁剂；场景区域：Bathroom；任务站点位于 `Palace task stations/Bathroom/BA-09 清洁并准备浴缸 station`。
额外实现对象：ba09_tub（污渍可视化子物体）、detergent、bathtub_brush、drain_plug；自动注水需同时满足开阀且塞子已装。

### 操作流程
拿清洁剂涂抹（AgentApplied=1）→ 换清洁刷擦洗 4 次（DirtLevel 100→0，RegionsRemaining 4→0）→ 空手冲掉残留（Rinsed=1）→ 安装浴缸塞（DrainPlugInstalled=1，消耗）→ 空手打开龙头（TapOpen=1）→ 等待自动注水（20/s）到 40–80 → 关闭龙头（TapOpen=0）。

### 状态变化
DirtLevel 100→0；RegionsRemaining 4→0；AgentApplied 0→1；Rinsed 0→1；DrainPlugInstalled 0→1；TapOpen 0→1→0；WaterLevel 0→60（自动）。

### 验收条件
DirtLevel <= 0；RegionsRemaining <= 0；DrainPlugInstalled >= 1；WaterLevel >= 40 且 <= 80；TapOpen <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_09_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BA-10 清理排水口

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
排水口、排水盖、毛发杂物、清洁工具、测试水龙头；场景区域：Bathroom；任务站点位于 `Palace task stations/Bathroom/BA-10 清理排水口 station`。
额外实现对象：ba10_drain（堵塞可视化子物体）、ba10_tap、drain_tool；未装回盖或未开测试水龙头时测试规则拒绝。

### 操作流程
空手取下排水盖（CoverInstalled 1→0）→ 拿清洁夹取出杂物 3 次（BlockageCount 3→0，DrainageEfficiency 20→100）→ 空手装回排水盖（CoverInstalled=1）→ 打开测试水龙头（TapOpen=1）→ 空手进行排水测试（TestPassed=1）。

### 状态变化
CoverInstalled 1→0→1；BlockageCount 3→0；DrainageEfficiency 20→100；ba10_tap.TapOpen 0→1；TestPassed 0→1。

### 验收条件
BlockageCount <= 0；CoverInstalled >= 1；DrainageEfficiency >= 100；TestPassed >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BA_10_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## KI-01 清洗餐具

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
脏盘子、碗、杯子、刀叉（合并为餐具状态）、水槽、海绵、洗洁精、沥水架；场景区域：Kitchen；任务站点位于 `Palace task stations/Kitchen/KI-01 清洗餐具 station`。
额外实现对象：ki01_dishes（污渍可视化子物体）、ki01_sink、dish_soap、sponge；详规中多件餐具被聚合为可计数状态，保留分类与数量语义。

### 操作流程
空手把散落餐具放入水槽（InSink=1）→ 拿洗洁精（SoapApplied=1）→ 拿海绵擦洗 4 次（DirtyCount 4→0，CleanCount 0→4）→ 空手打开水槽水龙头（TapOpen=1）→ 空手冲洗（Rinsed=1）→ 分 4 次放入沥水架（RackCount 0→4）。

### 状态变化
DirtyCount 4→0；CleanCount 0→4；InSink 0→1；SoapApplied 0→1；Rinsed 0→1；RackCount 0→4；ki01_sink.TapOpen 0→1。

### 验收条件
CleanCount >= 4；RackCount >= 4；DirtyCount <= 0；InSink >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_KI_01_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## KI-02 清理灶台

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
灶台、锅具、油污、抹布、清洁剂；场景区域：Kitchen；任务站点位于 `Palace task stations/Kitchen/KI-02 清理灶台 station`。
额外实现对象：ki02_stove（油污可视化子物体）、pot、detergent、cloth。

### 操作流程
拿锅具移开（PotAside=1，工具释放到身旁）→ 空手确认灶台关闭冷却（Checked=1）→ 拿清洁剂喷洒（AgentApplied=1）→ 换抹布擦拭 3 次（DirtLevel 100→0，RegionsRemaining 3→0）→ 再拿锅具放回（PotReturned=1，释放）。

### 状态变化
StoveOn 始终 0；PotAside 0→1；Checked 0→1；AgentApplied 0→1；DirtLevel 100→0；RegionsRemaining 3→0；PotReturned 0→1。

### 验收条件
StoveOn <= 0；DirtLevel <= 0；RegionsRemaining <= 0；PotReturned >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_KI_02_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## KI-03 补充食材

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
食材储物柜、面粉、糖、储物格（仓储区在 Pantry）；场景区域：Pantry；任务站点位于 `Palace task stations/Pantry/KI-03 补充食材 station`。
额外实现对象：ki03_cabinet、ingredient_flour、ingredient_sugar；食材按种类拆分工具对象，需按顺序/类别放入。

### 操作流程
空手打开储物柜（CabinetOpen=1）→ 检查缺少食材（Checked=1）→ 拿面粉放入（IngredientCount=1，消耗）→ 拿糖放入（IngredientCount=2，消耗）→ 空手整理匹配储物格（MatchedSlots=1）→ 关闭储物柜（CabinetOpen=0）。

### 状态变化
CabinetOpen 0→1→0；Checked 0→1；IngredientCount 0→2；MatchedSlots 0→1。

### 验收条件
IngredientCount >= 2；MatchedSlots >= 1；CabinetOpen <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_KI_03_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## KI-04 修理水槽

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
厨房水槽、水龙头、排水管、管道接头、扳手、疏通器；场景区域：Kitchen；任务站点位于 `Palace task stations/Kitchen/KI-04 修理水槽 station`。
额外实现对象：ki04_valve、ki04_sink（漏水可视化子物体）、wrench、drain_auger；未关阀清堵/修接头会被拒绝。

### 操作流程
空手关闭供水阀（ValveOpen=0）→ 打开柜门（CabinetOpen=1）→ 检查排水管（Inspected=1）→ 需阀门关闭：疏通器清堵（BlockageRemoved=1，DrainBlocked=0）→ 扳手固定接头（JointFixed=1，LeakRate=0）→ 关闭柜门（CabinetOpen=0）→ 空手恢复供水（ValveOpen=1）→ 空手排水测试（DrainageTestPassed=1）。

### 状态变化
ValveOpen 1→0→1；CabinetOpen 0→1→0；Inspected 0→1；DrainBlocked 1→0；BlockageRemoved 0→1；JointFixed 0→1；LeakRate 100→0；DrainageTestPassed 0→1。

### 验收条件
DrainBlocked <= 0；JointFixed >= 1；DrainageTestPassed >= 1；LeakRate <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_KI_04_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## KI-05 熄灭炉火

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
灶台、燃气旋钮、火焰；场景区域：Kitchen；任务站点位于 `Palace task stations/Kitchen/KI-05 熄灭炉火 station`。
额外实现对象：ki05_stove（火焰可视化子物体）；未熄火前确认规则拒绝。

### 操作流程
空手将左侧旋钮关闭（Burner1 1→0，Flames 2→1）→ 将右侧旋钮关闭（Burner2 1→0，Flames 1→0）→ 空手确认火焰熄灭（Confirmed=1）。

### 状态变化
Burner1 1→0；Burner2 1→0；Flames 2→0；Confirmed 0→1。

### 验收条件
Burner1 <= 0；Burner2 <= 0；Flames <= 0；Confirmed >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_KI_05_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## KI-06 清理厨房地面

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
厨房地面、食物残渣、面粉、扫帚、拖把、抹布；场景区域：Kitchen；任务站点位于 `Palace task stations/Kitchen/KI-06 清理厨房地面 station`。
额外实现对象：ki06_floor（残渣可视化子物体）、broom、mop、cloth；拖地先增湿再擦干。

### 操作流程
拿扫帚清扫 3 次（DebrisCount 3→0）→ 拿拖把拖地 2 次（DirtLevel 100→0，RegionsRemaining 2→0，WetnessLevel 40→100）→ 换干布擦干 2 次（WetnessLevel 100→0）。

### 状态变化
DebrisCount 3→0；DirtLevel 100→0；RegionsRemaining 2→0；WetnessLevel 40→100→0。

### 验收条件
DebrisCount <= 0；DirtLevel <= 0；WetnessLevel <= 10；RegionsRemaining <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_KI_06_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## KI-07 准备茶水

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
茶壶、水壶、茶叶、茶杯、托盘、加热底座（合并为茶具组状态对象）；场景区域：Pantry；任务站点位于 `Palace task stations/Pantry/KI-07 准备茶水 station`。
额外实现对象：ki07_tea（加热可视化子物体）、kettle、tea_leaves；加热温度自动累积，水温不足时倒水规则拒绝。

### 操作流程
拿水壶装水（KettleFilled=1）→ 放上加热底座（KettleOnHeater=1，水壶释放）→ 空手启动加热（HeaterOn=1，水温 20→100 自动 30/s）→ 拿茶叶放入茶壶（TeaLeavesInPot=1，消耗）→ 等待烧开 → 空手倒入热水（HotWaterInPot=1）→ 空手摆茶壶上托盘（TeapotOnTray=1）→ 分 2 次摆茶杯（CupsPlaced 0→2）→ 空手交付托盘（TrayDelivered=1）→ 空手关闭加热（HeaterOn=0，需已交付且水温达标）。

### 状态变化
KettleFilled 0→1；KettleOnHeater 0→1；HeaterOn 0→1→0；WaterTemperature 20→100；TeaLeavesInPot 0→1；HotWaterInPot 0→1；TeapotOnTray 0→1；CupsPlaced 0→2；TrayDelivered 0→1。

### 验收条件
WaterTemperature >= 90；TeaLeavesInPot >= 1；HotWaterInPot >= 1；CupsPlaced >= 2；TeapotOnTray >= 1；TrayDelivered >= 1；HeaterOn <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_KI_07_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## DI-01 布置餐桌

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
餐桌、餐盘、刀叉、酒杯、餐巾（2 个指定座位）；场景区域：Dining room；任务站点位于 `Palace task stations/Dining room/DI-01 布置餐桌 station`。
额外实现对象：di01_table、plate×2、cutlery×2、glass×2、napkin×2；按 2 人桌配置座位数量，可扩展配置。

### 操作流程
拿 2 个餐盘放置（Plates 0→2，逐一消耗）→ 拿 2 组刀叉摆放（Cutlery 0→2）→ 拿 2 个酒杯摆放（Glasses 0→2）→ 拿 2 张餐巾放置（Napkins 0→2）→ 空手调整对齐（Aligned=1）。

### 状态变化
Plates/Cutlery/Glasses/Napkins 0→2；Aligned 0→1。

### 验收条件
Plates >= 2；Cutlery >= 2；Glasses >= 2；Napkins >= 2；Aligned >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_DI_01_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## DI-02 擦拭餐桌

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
餐桌、桌面餐具、食物残渣、污渍、抹布；场景区域：Dining room；任务站点位于 `Palace task stations/Dining room/DI-02 擦拭餐桌 station`。
额外实现对象：di02_table（污渍可视化子物体）、crockery、cloth；未移走桌面物品时无法擦拭。

### 操作流程
拿桌面餐具移走（ItemsCleared=1，释放）→ 换抹布擦拭 3 个区域（DirtLevel 100→0，RegionsRemaining 3→0）→ 抹布放回指定位置（ClothReturned=1，释放）。

### 状态变化
ItemsCleared 0→1；DirtLevel 100→0；RegionsRemaining 3→0；ClothReturned 0→1。

### 验收条件
DirtLevel <= 0；RegionsRemaining <= 0；ItemsCleared >= 1；ClothReturned >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_DI_02_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## DI-03 摆正座椅

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
两把餐椅、餐桌；场景区域：Dining room；任务站点位于 `Palace task stations/Dining room/DI-03 摆正座椅 station`。
额外实现对象：di03_chair_a、di03_chair_b（PalaceTaskMovable，真实可搬运 Transform 状态）。

### 操作流程
抓住/搬起餐椅 A（Item.Pickup）→ 搬到目标位置并调整朝向（放下/ApplySharedRest）→ 同样处理餐椅 B；系统根据实际 Transform 计算 Distance 与 Angle。

### 状态变化
chair A/B 位置偏差 1.34→0，朝向偏差 25°/30°→0；任务条件读取实时 Distance/Angle。

### 验收条件
di03_chair_a.Distance <= 0.38 且 Angle <= 22；di03_chair_b.Distance <= 0.38 且 Angle <= 22。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_DI_03_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## DI-04 补充餐具

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
餐具柜、盘子、杯子、刀叉、餐桌；场景区域：State dining；任务站点位于 `Palace task stations/State dining/DI-04 补充餐具 station`。
额外实现对象：di04_cabinet、di04_table、plate×2、cup×2、cutlery×2；餐具柜关闭后仍可完成最后整理。

### 操作流程
空手打开餐具柜（IsOpen=1）→ 拿 2 个盘子放置（Plates 0→2）→ 拿 2 个杯子放置（Cups 0→2）→ 拿 2 组刀叉放置（Cutlery 0→2）→ 关闭餐具柜 → 空手整理匹配（Matched=1）。

### 状态变化
di04_cabinet.IsOpen 0→1→0；Plates/Cups/Cutlery 0→2；Matched 0→1。

### 验收条件
Plates >= 2；Cups >= 2；Cutlery >= 2；Matched >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_DI_04_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## DI-05 清理餐盘

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
用过的餐盘、餐具、托盘、餐具回收车；场景区域：State dining；任务站点位于 `Palace task stations/State dining/DI-05 清理餐盘 station`。
额外实现对象：di05_cart、dirty_plate×4、dirty_cutlery×4；回收后工具隐藏并进入收容状态。

### 操作流程
逐一拿取 4 个脏餐盘对准回收车放入（PlatesInCart 0→4，每个餐盘工具被消耗）→ 逐一拿取 4 件脏餐具放入（CutleryInCart 0→4）。

### 状态变化
PlatesInCart 0→4；CutleryInCart 0→4；8 件工具全部安装回收（不再留在桌面/地面）。

### 验收条件
PlatesInCart >= 4；CutleryInCart >= 4。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_DI_05_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## DI-06 更换桌布

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
餐桌、旧桌布、新桌布、桌面餐具；场景区域：State dining；任务站点位于 `Palace task stations/State dining/DI-06 更换桌布 station`。
额外实现对象：di06_table、tableware_set、new_tablecloth；桌布覆盖/平整/对齐以状态数值验收。

### 操作流程
拿桌面餐具移走（ItemsCleared=1）→ 空手取下旧桌布（OldClothRemoved=1）→ 拿新桌布铺设（NewClothInstalled=1，Coverage=100，消耗）→ 空手铺平（Flatness=100）→ 空手调整边缘对齐（Aligned=1）。

### 状态变化
ItemsCleared 0→1；OldClothRemoved 0→1；NewClothInstalled 0→1；Coverage 0→100；Flatness 0→100；Aligned 0→1。

### 验收条件
OldClothRemoved >= 1；NewClothInstalled >= 1；Coverage >= 90；Flatness >= 90；Aligned >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_DI_06_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## DI-07 补充饮品

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
饮品瓶、酒壶/水壶、酒杯、饮品储藏柜；场景区域：State dining；任务站点位于 `Palace task stations/State dining/DI-07 补充饮品 station`。
额外实现对象：di07_cabinet、di07_table、bottle；储藏柜未打开时无法取出饮品。

### 操作流程
空手打开储藏柜（IsOpen=1）→ 拿饮品瓶搬到餐桌（BottlesPlaced=1，释放）→ 再拿饮品瓶分 2 次倒入酒杯（GlassesFilled 0→2）→ 将饮品瓶放回指定位置（ContainersReturned=1，ContainerInPlace=1，释放）。

### 状态变化
di07_cabinet.IsOpen 0→1；BottlesPlaced 0→1；GlassesFilled 0→2；ContainersReturned 0→1；ContainerInPlace 0→1；Spill 始终 0。

### 验收条件
BottlesPlaced >= 1；GlassesFilled >= 2；ContainersReturned >= 1；ContainerInPlace >= 1；Spill <= 5。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_DI_07_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BE-01 整理床铺

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
床、床单、被子、枕头；场景区域：Bedchamber；任务站点位于 `Palace task stations/Bedchamber/BE-01 整理床铺 station`。
额外实现对象：be01_bed（布料平整可视化子物体）；采用离散预设状态而非真实布料物理。

### 操作流程
空手拉平床单（SheetFlat=1，Flatness 20→55）→ 铺平被子（QuiltSpread=1，Flatness 55→90）→ 分 2 次放好枕头（PillowCount 0→2）→ 空手整理排列（PillowsAligned=1）。

### 状态变化
SheetFlat 0→1；QuiltSpread 0→1；PillowCount 0→2；Flatness 20→90；PillowsAligned 0→1。

### 验收条件
SheetFlat >= 1；QuiltSpread >= 1；PillowCount >= 2；PillowsAligned >= 1；Flatness >= 90。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BE_01_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BE-02 整理衣柜

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
衣柜、衣架、衣物、抽屉；场景区域：Bedchamber；任务站点位于 `Palace task stations/Bedchamber/BE-02 整理衣柜 station`。
额外实现对象：be02_wardrobe、hanging_clothes×2、folded_clothes×2；类型分别对应悬挂与折叠收纳区。

### 操作流程
空手打开衣柜（ClosetOpen=1）→ 打开抽屉（DrawerOpen=1）→ 拿 2 件待挂衣物挂上衣架（HangingClothes 0→2，消耗）→ 拿 2 件待叠衣物放入抽屉（FoldedClothes 0→2，消耗）→ 关闭抽屉（DrawerOpen=0）→ 关闭衣柜（ClosetOpen=0）。

### 状态变化
ClosetOpen 0→1→0；DrawerOpen 0→1→0；HangingClothes 0→2；FoldedClothes 0→2。

### 验收条件
HangingClothes >= 2；FoldedClothes >= 2；DrawerOpen <= 0；ClosetOpen <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BE_02_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BE-03 擦拭梳妆镜

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
梳妆镜、抹布、清洁剂；场景区域：Bedchamber；任务站点位于 `Palace task stations/Bedchamber/BE-03 擦拭梳妆镜 station`。
额外实现对象：be03_mirror（污渍可视化子物体）、spray_bottle、cloth。

### 操作流程
拿清洁剂喷洒镜面（Sprayed=1）→ 换抹布分 3 次擦拭（DirtLevel 100→0，RegionsRemaining 3→0）。

### 状态变化
Sprayed 0→1；DirtLevel 100→0；RegionsRemaining 3→0。

### 验收条件
DirtLevel <= 0；RegionsRemaining <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BE_03_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BE-04 整理窗帘

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
左右窗帘、窗帘轨道、绑带；场景区域：Royal suite；任务站点位于 `Palace task stations/Royal suite/BE-04 整理窗帘 station`。
额外实现对象：be04_curtain、tieback；目标状态与是否需要绑带为可配置字段，本配置为打开并绑扎。

### 操作流程
空手抓住左窗帘沿轨道移动 2 次（LeftPosition 0→1）→ 右窗帘移动 2 次（RightPosition 0→1）→ 拿绑带固定（TiebackInstalled=1，消耗）；目标配置为 Open 且需绑扎。

### 状态变化
LeftPosition 0→1；RightPosition 0→1；OnTrack 始终 1；TiebackRequired 始终 1；TiebackInstalled 0→1。

### 验收条件
LeftPosition >= 0.99；RightPosition >= 0.99；OnTrack >= 1；TiebackInstalled >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BE_04_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BE-05 补充壁炉燃料

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
壁炉、木柴、火钳、防护门；场景区域：Royal suite；任务站点位于 `Palace task stations/Royal suite/BE-05 补充壁炉燃料 station`。
额外实现对象：be05_fireplace（火焰可视化子物体随 FireIntensity 显示）、fire_tongs；火焰强度为数值模拟。

### 操作流程
空手打开壁炉防护门（DoorOpen=1）→ 拿火钳分 3 次放入木柴（WoodCount 0→3，FireIntensity 20→100）→ 用火钳调整木柴位置（WoodAdjusted=1）→ 空手关闭防护门（DoorOpen=0）。

### 状态变化
DoorOpen 0→1→0；WoodCount 0→3；FireIntensity 20→100；WoodAdjusted 0→1。

### 验收条件
WoodCount >= 3；WoodAdjusted >= 1；FireIntensity >= 90；DoorOpen <= 0。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BE_05_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## BE-06 整理卧室地毯

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
卧室地毯、地毯边缘、周围家具；场景区域：Royal suite；任务站点位于 `Palace task stations/Royal suite/BE-06 整理卧室地毯 station`。
额外实现对象：be06_carpet（PalaceTaskMovable，真实位置/旋转状态）；FoldLevel 与摆放精度联动。

### 操作流程
抓住地毯并搬起（真实 Item.Pickup）→ 拖到目标区域并调整旋转（真实 Transform），位置与朝向均达标时 FoldLevel 自动视为铺平。

### 状态变化
距离 1.34→0；旋转角 25°→0°；FoldLevel 60→0；PickedUp 1→0。

### 验收条件
Distance <= 0.35；Angle <= 20；FoldLevel <= 5。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_BE_06_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## HA-01 清洁墙上画像

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
肖像画、画框、抹布；场景区域：Entrance hall；任务站点位于 `Palace task stations/Entrance hall/HA-01 清洁墙上画像 station`。
额外实现对象：ha01_painting（污渍可视化子物体）、cloth；画像偏移与悬挂状态纳入验收。

### 操作流程
拿抹布分别清洁画像表面 2 次（PaintingDirtLevel 100→0）、擦拭画框 2 次（FrameDirtLevel 100→0）、清理边缘 2 次（EdgeDirtLevel 100→0）。

### 状态变化
PaintingDirtLevel 100→0；FrameDirtLevel 100→0；EdgeDirtLevel 100→0；PaintingOffset 始终 0；Mounted 始终 1。

### 验收条件
PaintingDirtLevel <= 0；FrameDirtLevel <= 0；EdgeDirtLevel <= 0；PaintingOffset <= 5；Mounted >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_HA_01_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## HA-02 整理大厅地毯

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
大厅长条地毯、地毯边缘、地面；场景区域：Entrance hall；任务站点位于 `Palace task stations/Entrance hall/HA-02 整理大厅地毯 station`。
额外实现对象：ha02_carpet（PalaceTaskMovable，真实位置/旋转状态）。

### 操作流程
抓住长条地毯搬起 → 拖动到目标位置并旋转到对齐方向（真实 Transform 验收）。

### 状态变化
距离 1.12→0；旋转角 25°→0°；FoldLevel 60→0。

### 验收条件
Distance <= 0.4；Angle <= 20；FoldLevel <= 5。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_HA_02_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## HA-03 修理吊灯

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
吊灯、灯泡、灯具维修组件、电源开关、梯子；场景区域：Central salon；任务站点位于 `Palace task stations/Central salon/HA-03 修理吊灯 station`。
额外实现对象：ha03_chandelier（灯光可视化子物体）、ha03_switch、new_bulb×2；未断电时拆装规则拒绝。

### 操作流程
空手关闭吊灯电源（PowerOn=0）→ 空手使用梯子就位（LadderUsed=1）→ 空手拆下 2 个损坏灯泡（DamagedBulbs 2→0，OldBulbRemoved 0→2）→ 拿 2 个新灯泡安装（WorkingBulbs 1→3，OldBulbRemoved 2→0，消耗）→ 空手恢复供电（需灯泡已修好，PowerOn=1）→ 空手确认照明（LightsNormal=1）。

### 状态变化
ha03_switch.PowerOn 1→0→1；LadderUsed 0→1；DamagedBulbs 2→0；OldBulbRemoved 0→2→0；WorkingBulbs 1→3；LightsNormal 0→1。

### 验收条件
WorkingBulbs >= 3；DamagedBulbs <= 0；PowerOn >= 1；LightsNormal >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_HA_03_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## HA-04 清洁大厅地板

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
大理石地板、脚印、灰尘、拖把、清洁剂；场景区域：Entrance hall；任务站点位于 `Palace task stations/Entrance hall/HA-04 清洁大厅地板 station`。
额外实现对象：ha04_floor（污渍可视化子物体）、broom、mop、cloth、detergent；初始残留湿度避免清扫中途误判完成。

### 操作流程
拿扫帚清扫 4 个区域（DirtLevel 100→0，RegionsRemaining 4→0）→ 拿清洁剂使用（DetergentUsed=1）→ 换拖把拖地（WetnessLevel 30→80）→ 换干布擦干（WetnessLevel 80→10）。

### 状态变化
DirtLevel 100→0；RegionsRemaining 4→0；DetergentUsed 0→1；WetnessLevel 30→80→10。

### 验收条件
DirtLevel <= 0；RegionsRemaining <= 0；WetnessLevel <= 10。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_HA_04_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## HA-05 关闭窗户

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
窗户、窗户把手、锁定装置、窗帘；场景区域：Entrance hall；任务站点位于 `Palace task stations/Entrance hall/HA-05 关闭窗户 station`。
额外实现对象：ha05_window（窗扇可视化子物体）；未关窗时锁扣规则拒绝。

### 操作流程
空手推动窗户关闭（WindowOpen 1→0）→ 空手转动锁扣锁定（HandleTurned=1，WindowLocked=1）→ 空手检查锁紧（Checked=1）。

### 状态变化
WindowOpen 1→0；HandleTurned 0→1；WindowLocked 0→1；Checked 0→1。

### 验收条件
WindowOpen <= 0；WindowLocked >= 1；Checked >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_HA_05_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## HA-06 整理大厅装饰品

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
花瓶、雕像/烛台、装饰架或桌面；场景区域：Entrance hall；任务站点位于 `Palace task stations/Entrance hall/HA-06 整理大厅装饰品 station`。
额外实现对象：ha06_vase、ha06_candle（PalaceTaskMovable，真实位置/旋转状态）。

### 操作流程
搬起偏移的花瓶放到桌面目标位置并调整朝向（真实 Transform）→ 搬起偏移的烛台放到目标位置并调整朝向。

### 状态变化
花瓶/烛台位置偏差 1.2→0，旋转角 ±30°/25°→0°；PickedUp 1→0。

### 验收条件
ha06_vase.Distance <= 0.3 且 Angle <= 20；ha06_candle.Distance <= 0.3 且 Angle <= 20。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_HA_06_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。

## HA-07 更换鲜花

### 实现进度
- [x] 任务触发
- [x] 场景初始化
- [x] 玩家交互
- [x] 物品状态变化
- [x] 系统验收
- [x] 完成反馈

### 涉及对象
花瓶、枯萎鲜花、新鲜花束、水、废弃物收集点；场景区域：Central salon；任务站点位于 `Palace task stations/Central salon/HA-07 更换鲜花 station`。
额外实现对象：ha07_vase（鲜花可视化子物体）、ha07_waste、water_can、fresh_bouquet；废弃物需先取出再投放。

### 操作流程
空手取出枯萎花束（OldFlowerRemoved=1）→ 到废弃物收集点丢弃（OldFlowersDeposited=1）→ 拿浇水壶补水（WaterLevel 20→100）→ 拿新鲜花束插入（NewFlowerInstalled=1，消耗）→ 空手调整方向（Aligned=1）。

### 状态变化
OldFlowerRemoved 0→1；OldFlowersDeposited 0→1；WaterLevel 20→100；NewFlowerInstalled 0→1；Aligned 0→1。

### 验收条件
OldFlowerRemoved >= 1；OldFlowersDeposited >= 1；NewFlowerInstalled >= 1；WaterLevel >= 60；Aligned >= 1。

### 测试结果
- 正常完成：通过（`PalaceTaskTests.PalaceTask_HA_07_CompletesAndPassesFiveChecks`；实际通过场景站点/工具/状态规则完成，条件全满足，UI 显示已完成）。
- 未完成状态：通过（重置后执行至最后一步之前，条件不满足且任务不完成、不触发事件）。
- 错误操作：通过（错误工具或非手部/越序操作被规则拒绝且状态不变；可搬运任务以错误位置/旋转验证不完成）。
- 任务重置：通过（`ResetTask` 恢复全部字段初值、工具归位并重新可见、可搬运物体回原位，重新执行可再次通过）。
- 重复触发：通过（完成后重复 `Refresh`/推进时间/等待帧，完成事件计数保持 1 次）。

### 修改文件
- `Assets/Modules/Tasks/PalaceTaskSpecs.cs`（任务配置与条件/步骤）
- `Assets/Scenes/Palace.unity`（任务站点、对象、工具、任务板与组件）
- `Assets/Modules/Tasks/*.cs`（通用任务组件/状态/HUD）
- `Assets/Tests/PlayMode/PalaceTaskTests.cs`（自动验收测试）

### 遗留问题
无任务逻辑遗留阻塞；多人共享同步、正式美术/动画与真人手部手感待后续人工与联机验收（详见总体限制）。


## 最终 Semantic Diff 与人工确认事项

```text
Semantic-Diff: changed

Added:
- NatureCalls/Gameplay/PalaceTask（37 项侍从任务配置、任务状态对象、任务工具、可搬运道具、验收与 HUD）
- 场景任务站点与任务板（Palace task stations）

Changed:
- NatureCalls/Content/Map/Palace（新增任务目标物体与交互站点，保留既有设施与对局规则）

Removed:
- none

Reason:
- 用户提供《白金汉宫侍从任务系统设计与实现规格.md》，要求在 Palace 实现 37 项可交互、按最终物品状态验收的任务，不实现奖励/Bonus。

Human Approval:
- 本次会话用户直接提供任务规格并要求实现全部 37 项、逐项测试。
```

需人工确认事项：
1. 多人任务状态是否需要在现有 Facilities 共享通道中同步（任务进度只在本地记录，PalaceRound 已采用四项布局）。
2. 是否接受占位道具/简化布料与液体数值表现，以及各任务清洁区域数、阈值、自动速率等第一版参数。
3. 是否需要在任务完成后锁定目标对象交互（当前保持完成状态与单次完成事件，但允许继续操作场景）。
4. 美术位置与手部可达性需在 Unity GUI 中实际走查后微调（本轮已通过自动化与 BA-01 输入链路验证，但未人工完整操作 37 项）。
