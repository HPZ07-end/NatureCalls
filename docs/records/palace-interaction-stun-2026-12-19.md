# Palace 交互、任务指引、摆放与眩晕修复（2026-12-19）

## 分支基线

- 任务开始：`feat/hand-active-e`、`dev`、`origin/dev` 同为 `84729a499c3fa51e56689525f2a56acf33480bbb`，工作区干净，因此当前分支没有额外可提交内容，也无需重复合并 dev。
- 从 `dev` 创建 `fix/palace-interaction-controls`。未重写历史、未强推、未覆盖他人改动。
- `Semantic-Diff: changed`。按用户本轮要求新增人物受击眩晕表现和分动作手部反馈；未改 GLOSSARY 权威树，合回 dev 的 PR 仍需其他成员 Review 和语义审批。

## 改动要点

- 行走下蹲仍使用第一人称准星，空手 E 和提示恢复。柜体关闭时实心；打开时壳体变为触发器，门板保留射线命中区域，因此可再次 E 关门，也能穿过打开柜门拾取内部工具。所有 Hinge 都补齐无物理阻挡的交互区域，不新建交互系统。
- 打开柜门的 `HandPlacement.Trace` 不再被旧柜壳打断；任务提示按当前步骤显示“下一步”、实际按键/交互句和探索线索，选中展开、J 收起；定位提示改为按 Canvas 缩放直接映射屏幕点，不依赖 Canvas 渲染变换已刷新。
- Palace 场景 16 个装饰花器经 Unity API 按真实台面/柜顶贴合；运行时只对 `KI-*` 厨房任务工具按真实台面贴合，避免固定高度过期导致沉入桌面。厨房锅具起点放到灶台上，`ki04_sink` 抬回 Palace 楼板面；没有新增或改换场景道具模型，也未移动功能性的纸卷、工具或其他房间任务工具。
- 投掷/掉落的非 kinematic `Item` 以实际 Rigidbody 速度计算命中；速度阈值 2.6 m/s，命中距离按角色胶囊与物体包围盒相交判断。眩晕持续 1.35–3.0 秒随速度变化，恢复后 0.35 秒内不重复触发。服务器持有倒计时并写入 `Avatar.SharedStunRemaining`；自身物理碰撞走 Owner→Server RPC，其他客户端的运动模拟器对同步角色姿态命中走 Everyone→Server RPC，服务端再广播。
- 眩晕期间 `PlayerInput` 取消当前手部/瞄准输入并停止移动；保留手持物，位移、转向、下蹲、拾取、放置、投掷和设施操作不可用。客户端仍可在恢复后正常移动。HUD 显示剩余秒数，人物有左右摇晃、抬臂失衡的程序化反馈，并播放一次合成的下行“眩晕”音调。
- 复用现有 `PlayerAppearance` 肢体骨骼和闲置的 `Reach` Animator 触发，新增枚举式短时姿态：开门前推、拾取前下探手、放置压低前伸、投掷先后摆再前送；被击眩晕覆盖手部姿态。每次短时姿态自带结束时间，眩晕单独衰减回零，不新增 Animator Controller 或状态机。

## 实跑证据

- 新增 PlayMode：`PalaceInteractionRegressionTests` 7/7 通过（最终定向复跑 `Artifacts/20261219T095246Z-f69d7b-test-playmode`）。
  - 真实 Input System 键盘下蹲并 E 开柜、显示 E 提示、E 关柜；
  - 开柜后准星拾取提示、真实 E 取扳手；
  - 真实 E 开房间门、拿取散件；
  - 任务提示下一步/按键/线索、选中展开、J 折叠；
  - 厨房工具落在真实台面、锅具在灶台、`ki04_sink` 不穿楼板、装饰花器不沉入柜顶；
  - 开门/拿取/放置/投掷四姿态手臂位置各异、超时回休；
  - 实际动态物体命中静止角色、HUD 状态、真实 W 输入封锁与恢复、重复命中和恢复宽限、动画回落。
- 最终 Windows Development Build：`Artifacts/20261219T093117Z-9b3dcc-build-windows` 通过（Unity 6000.3.26f1）。
- 最终真实双进程本地 NGO：`Artifacts/20261219T093331Z-efa0e8-multiplayer`，Host/Client 均 `passed`，`clientStunSynced=true`、`hostStunSynced=true`，两端的 Host 与 Client `StunEvents` 各为 1，且任务分配、结算和回房原回归保持通过。测试通过公开 `ReportIncomingImpact` 驱动服务端路径，物理命中由离线 PlayMode 实际 Rigidbody 验证；没有宣称公网 Relay 或跨机器人工手感验收。
- 全量 PlayMode：`Artifacts/20261219T093518Z-a3600d-test-playmode`，328 用例中 316 通过、3 忽略、9 失败。新增测试中有 1 项因全量枚举顺序选中远处花器而失败，已改为固定选择可达的茶几花器并最终复跑 7/7。余下 8 项在未修改的 HEAD `84729a4` 隔离 worktree 的相同筛选对照中同样全部失败（`.utmp/baseline-verify/Artifacts/20261219T092953Z-d92ec9-test-playmode`），涉及既有 PalaceRound 纸巾/工具手部定位、任务站底座/放置和 Playground 擦拭门槛。本次范围不修改这些既有测试预期；此前全量中过宽门板触发区域导致的 Space AED 失败已收窄修复并单独复跑通过。
- EditMode 全量：`Artifacts/20261219T093412Z-8a2f93-test-editmode`，140 项中 139 通过，唯一失败的 `TimingTolerance` 在未修改 HEAD 隔离 worktree（`.utmp/baseline-verify/Artifacts/20261219T093448Z-495ef6-test-editmode`）同样失败，属于既有计时敏感测试。公网 Relay 未执行。

## 已知边界

- 眩晕只针对未处于 Match Frozen、未在下落中的人物；太空零重力模式明确跳过，倒地/转场也保持不接。多人场景中远程角色本机不启用 CharacterController，所以由移动物体的本机模拟器按同步姿态做胶囊近似命中，再由服务器计时去重；不新增寻路或刚体代理。
- 本次真实验证范围为 Windows 编辑器 PlayMode 与同机 Windows 开发包双进程；未跑 macOS、公网 Relay 或人工听感验收。

## 追加修复：投出物被第一人称手臂遮挡

- 复现：真实键盘长按 E 投出茶几花器，投出瞬间与落地后原 `Renderer`、可见层、激活状态、坐标和碰撞均正常；但投掷中间帧里第一人称手臂被第三人身幅度的大幅抬臂姿态放大，几乎铺满画面，遮住飞行中的物品。
- 修复：`PlayerAppearance.AnimateFeedback` 区分本机第一人称手臂与远端/第三人称人物；本机仅围绕静止手位做紧凑偏移，保留开门/拿取/放置/投掷差异，远端继续使用完整肢体幅度。眩晕局部手臂同样收窄，保留 HUD 与身体摇晃反馈。
- 回归：`Artifacts/20261219T104640Z-e6acbd-test-playmode`，`PalaceInteractionRegressionTests` 8/8 通过。新增长按 E 投出后原渲染器启用、相机可见层、激活、非存储、非跟随、飞行距离、落地位置有效及落地可见断言；四姿态测试增加本机偏移上限。修复后同机位截图 `Artifacts/ThrowRepro/throw-fixed.png` 中花器仍在视野飞行，手臂只占画面右下边缘。
