# Palace 对局实现与验证

用户在本会话于 2026-12-03 授权替换 Palace runtime，明确移动增加怀疑值、十分钟成功且其他地图保留旧模式，并确认两个数值全队共享。权威定义见 [Glossary](../GLOSSARY.md) 的 PalaceRound 子树；本文记录实现与验证。

先将既有道具交互提交 `31fb5317922f3de4070807933a8fb8d0ff19a8b3` 推送，并创建 [PR #61](https://github.com/HPZ07-end/NatureCalls/pull/61)。新对局分支 `feat/palace-ten-minute-round` 从该提交继续，公共 dev 同步基线 `f841078b583527f33728e015b9bb89b3c9590e4a`。保留原有未跟踪 work 目录。

## 状态、故障和网络

采用 `PalaceRound`、`PalaceRoundPhase` 和 `PalaceRoundView`；复用 RepairPoint、RepairConfig、InteractionRegistry、Facilities 与 FacilitySync。没有重命名已有职责。旧 Match/MatchContext/Needs/Versus HUD 作为其他地图的 legacy 模式保留；Palace 入口直接进入 Playing，不启动身份揭晓、高峰、旧随机事件、旧需求自动失控或管路随机倒灌。主动如厕、清洁、物品操作与维修仍沿用现有入口。

PalaceRound 有 Waiting、Playing、Succeeded、Failed 四个技术阶段。离线在场景启动，联机在全员加载完成并生成设施/玩家后由服务器开始。计时上限 600 秒，结果界面保持到玩家选择返回准备房；联机保留房间并统一返回。终局冻结移动，停止新的场景操作和维修。其他地图继续使用原先 Match/LobbyRoom 流程。

初始所有已接入 RepairPoint 正常，每个点独立安排本局第一次随机故障。该点修好后清空磨损；此后只有正常使用累积磨损再损坏，不反复安排随机故障。水龙头、马桶三点、灯具及壁炉复用既有配置与功能绑定。故障本身不算玩家新增污物。这里只调度已经接入场景的维修点，不宣称整份道具图鉴全部有模型或维修点。

联机只由服务器运行计时、故障、磨损、全局观展人排程和两项团队数值。PalaceRound 复用共享设施状态的 8 个条目，客户端仅接收阶段、时间、两项数值、眼睛透明度、失败原因与访问次数。移动按服务器收到的各玩家水平位置变化计算，纯转头不累积怀疑值；限制每帧计入的距离以避免传送跳变放大。污物在成功新增时仅计一次，重复脏马桶不会重复加值。共享快照显示不会再次计算崩坏值。

## 界面与参数

右上角按实际房间地板边界绘制平面图，本机圆点青色、队友白色；损坏点红色 ×，维修中黄色 ×，恢复正常后隐藏。左上角两项全队百分比条，顶部十分钟倒计时。终局显示成功或失败及原因，并提供返回准备房。天花板巨眼使用原创程序化 URP 透明着色器与持久材质引用，避免构建裁剪 Shader.Find 资源；各有顶区域使用同一全局时序显示眼睛，出现不依赖玩家所在房间。

首轮可调参数（实现值，不是人类批准的固定平衡数值）：移动每米 +5 怀疑值，每次新增污物 +5 崩坏值；每次观展持续 14 秒、渐入/渐出各 2 秒；修后磨损阈值 8，12 秒内再次使用计 2，否则计 1。首次故障均匀安排在 20–555 秒；2–3 次观展分散在本局时间窗内，保持不重叠。没有增加清洁扣除崩坏值、怀疑值自然恢复或额外维修胜利门槛。

场景、MapCatalog、材质引用通过 Unity API 保存并保留 GUID。`palace-props` 同时配置新模式；生成工具清理此前重复生成的 Control 外观节点并复用已有节点，避免每次配置继续堆积。该清理造成场景文本有较多删除，未删除家具、房间或实际交互入口。

## 验证记录

Windows Unity 6000.3.26f1。PalaceRoundTests 检查随机首次损坏、修后使用次数与频率、巨眼渐入、实际移动与纯转头区别、两项失败、十分钟成功、客户端不模拟、地图标记和终局 UI。Palace Host 经过真实 RPC，并检查共享状态中的崩坏值、眼睛透明度、访问次数及返回原房间。原交互/维修、Gallery 和 Playground 流程继续回归。

首轮 4/4 通过：`Artifacts/20261202T185649Z-b2d076-test-playmode/`。综合 19/19 通过：`Artifacts/20261202T190838Z-023bfd-test-playmode/`。清理重复节点后的最终结果见下方追加记录。

最终生成/Validate：`Artifacts/20261202T191015Z-5aec18-palace-props/`；专项与其他地图回归 PlayMode **20/20**：`Artifacts/20261202T191055Z-799cc9-test-playmode/`；完整 EditMode **70/70**：`Artifacts/20261202T191221Z-564519-test-editmode/`；Python **48/48**，均核对退出码及非空 XML。仓库检查只报告原有 `work/pr50-merge/` 目录误报。公共 dev 提交前再次 fetch 并 ack，仍为上述 f841078b，无新增公共 Glossary 差异。

Windows Player 最终构建通过：`Artifacts/20261202T191636Z-95446e-build-windows/`，产物 `Builds/Windows/20261202T191636Z-95446e/NatureCalls.exe`。隐藏窗口普通后缓冲截图在 D3D12/D3D11 均为全黑，但地图、玩家与相机绑定日志正常；增加可选 `-map-shot-offscreen` 后，使用显式 RenderTexture 的同一 Player 相机正常输出真实场景和新 HUD。已实际查看 `Artifacts/PalaceRuntime/windows-offscreen.png`，时钟 09:57、玩家圆点和两项 0% 正常；退出码 0，日志无异常。该探针仅在显式命令行标记下运行，不改变正常游戏流程。未将普通后缓冲黑图标记为视觉通过，也未执行真人窗口交互验收。

截图 `Artifacts/PalaceRuntime/` 包括 map-faults、observer-eye、success、suspicion-failure 和 collapse-failure。已实际查看地图、巨眼与终局截图。单进程 Host 和只读快照测试不代表真实两客户端、跨设备 LAN、Relay 或专用服务器进程验收；本轮不部署课程服务器。

## Semantic Diff

Semantic-Diff: changed

Added:
- NatureCalls/Gameplay/GameFlow/PalaceRound
- NatureCalls/Gameplay/GameFlow/PalaceRound/Suspicion
- NatureCalls/Gameplay/GameFlow/PalaceRound/Collapse
- NatureCalls/Gameplay/GameFlow/PalaceRound/Observer

Changed:
- NatureCalls/Content/Map/Palace
- NatureCalls/Gameplay/Facility/RepairPoint

Removed:
- none

Reason:
- 按用户要求仅替换 Palace 的对局规则，增加实时地图、随机初次故障和修后使用磨损、全局观展人、团队怀疑/崩坏与胜负界面。

Human Approval:
- 2026-12-03 本会话用户五项明确要求及补充回复：怀疑从 0 开始、巨眼期间移动增加、100% 失败；撑过十分钟成功；仅替换 Palace，其他地图保留原模式；两项数值全队共享。具体速率与磨损参数仍为可调实现值。
