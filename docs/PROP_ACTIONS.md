# Palace 道具动作与人物状态

当前 Palace 擦拭操作见 [按住自动擦拭](design/palace-auto-wiping.md)：每 0.8 秒一次，无需手动定位和来回拖动；历史手势说明已由该规则替换。

当前 Palace 坐姿与两次 C 入座/排便流程见 [坐姿与马桶入座](design/palace-seating.md)；此前下蹲开始方式已由新规则替换。

当前水量、三档冲水、疏通器压拔、溢出预冲洗与拖地的操作和验证见 [水量与清洁阶段](design/palace-water-and-cleanup.md)。

语义仅以 [GLOSSARY](../GLOSSARY.md) 为准。本轮范围为当前 Palace 场景中的可交互道具；用户明确选择浴缸可坐入、大型桌架可搬放，不增加洗澡、睡眠或属性收益。已有纯装饰及仅可损坏对象保留其分类。

## 使用方式

拖动左键或右键，用对应的手伸向家具、物品或设施，显示当前可执行的动作，再短点同一只手确认。门、柜门和拾取也等待确认，拖动结束不会自动操作。坐躺期间可用空手短点起身，站位被挡时等待净空。持物手能选择设施并使用工具；没有设施目标时短点放下，挥手时松开可抛出小件，大型家具保留空地摆放。一次只携带一件物品。完整键位见 [Palace 角色操作试玩](design/character-controls.md)。

用手预选水箱拉手后按住蓄力、松开冲水，按实际水量与力度决定清污、堵塞和溢出，并播放旋流。水龙头开启且无故障时，洗手台可继续洗手或给水桶接水。各维修点初始正常，首次随机故障时先按维修规则修好，再开启正常水流。[Palace 对局](PALACE_RUNTIME.md)

2026-12-09 伸手选择修订：持桶的手可以按住洗手台接水，短点打开水箱盖后按住注水；桶中至少 1 升时选择可达地面后短点倒水，余水保留；服务器重新验证选点距离、地面和遮挡。浴室水桶旁补齐拖把，持拖把伸向污物后重新按住对应键清洁并显示进度，松开、移开或丢失工具中断。污物沿用无碰撞体对象，以清洁范围选取，不新增阻挡行走的碰撞。持维修工具的手可选择故障点并短点开始原有维修，工具不匹配时只显示条件；原有工具要求、计时、中断和共享状态保留。镜子沿用真实反射，未增加睡眠或洗澡收益。后续获批的如厕第一阶段恢复脱裤并身体对准后 C 大便、V 小便，开始入口不经手选；每卷 12 份，逐次有效擦拭，当时采用固定正常冲水清空碗内纸和污物，详见 [如厕闭环第一阶段](design/palace-toileting-flow.md)。

现有模型的操作覆盖：Chair、Armchair、Sofa、Bench、Bed、Bath 使用家具姿态；Cabinet、Wardrobe 使用双柜门；CoffeeTable、DiningTable、Desk、Worktable、Bookcase、StorageRack、Flowers、Barrel、Crate、Candelabrum 使用单件搬放；Window 的布面使用 Curtain/ScreenSlide；Sconce、Chandelier、Fireplace 使用开关；Mirror 真实反射；Sink、Toilet、Cistern 使用水设施与如厕交互。原 Palace Door 保持开关。缺失的图鉴物品没有凭空补模；建筑地板、墙板、门框等不变成拾取物。

## 状态与实现

`PostureState` 保留 Standing=0、Squatting=1、Crawling=2，新增 Seated=3 和 Lying=4。`FurnitureSeat` 负责距离校验和服务器独占，通过现有设施状态表共享占用；`FurniturePose` 负责角色位置、骨骼坐躺、约 0.4 秒过渡、镜头眼位和退出还原。坐躺不启动 PlayerInput 如厕阶段，不累计如厕结算；移动、跳跃、C/V 开始如厕和普通场景操作受到姿态约束。持物和观察保留。动作同步沿用已有 Posture 和 NetworkTransform，没有在 Avatar 加入新设施职责。

角色现有三个 Animator 使用 Generic 骨骼，新增 `PlayerAppearance.FindBone` 统一处理骨骼查询。Humanoid 可用标准骨骼索引；compat 路径按现有 Pelvis、Thigh、Calf、UpperArm、Forearm、Hand 等名称取骨骼。未来仅在三款资源均完成 Humanoid 迁移并通过同等测试后，才可移除 Generic 名称兼容。坐姿实际弯曲大腿和膝盖，躺姿实际旋转身体并定位骨盆，不以缩放胶囊冒充姿势。支持 Swift、Balanced、Tall。

`Item` 的物理实体归地图保存，携带时隐藏，避免玩家销毁时一并销毁物品。`HeldItemVisual` 复制同一 Mesh 和材质作为持物外观。Palace 本地试玩按抓取的手展示物品，远端沿用右手显示。大型展示模型的最大尺寸约为 0.65 m，放回场景仍使用原尺寸。切换体型后重新绑定手骨，放置、丢掷或销毁时清理展示模型。

`HingedContainer` 负责开合状态。原 Blender 家具按材质合并了门和柜体，Editor 通过 Unity Mesh API 将门面三角形拆成左右独立网格并建立铰链，原柜体保留主体部分。未改原 FBX 或 Blender 源文件。`FixtureSwitch` 复用通用共享设施状态，控制正常水流、光源和火焰网格；维修故障保持优先，不因开灯/开水绕过损坏状态。

`InteractionRegistry` 对同一命中点选择更具体的子目标，解决手持水桶时水龙头子控件被洗手台父目标抢走的问题。同等层级再按既有优先级。`Facilities.PerformShared` 从服务器的实际坐躺状态推导 busy，客户端不能靠请求标记绕过状态限制。

采用 FurnitureSeat、FurniturePose、HingedContainer、FixtureSwitch、HeldItemVisual、PalacePropSetup；复用 Item、PlaceableItem、Curtain、ScreenSlide、PlanarMirror、Toilet、Sink、InteractionRegistry、PlayerSync 子类、Facilities。没有移除或重命名既有运行时职责，原地图保留原接线和默认行为。

2026-12-09 输入修订继续使用 GaitControls 和 PlayerInput，移除 Palace 专用的 ActivatesOnContact 自动触发分支；设施仍执行原 IInteractable.Perform，持续动作沿用 IHoldInteractable，维修进度 UI 改读手选目标。其他地图保留既有输入入口。选点倒水沿用 PlayerSync 子类/Facilities 的服务器校验与共享状态，RPC 增加选点参数，联机两端需使用同版本代码。没有新增替代设施协议或领域概念。

## 生成与验证

Unity 6000.3.26f1 / Windows x86_64。先保存并关闭同工程 GUI，运行 `py -3 scripts/unity.py palace-props` 增量更新既有场景；完整 `palace` 生成入口也调用同一动作接线。所有场景、网格和引用均由 Unity API 保存，保留已有场景/资源 GUID；派生网格位于 `Assets/Art/Palace/InteractionMeshes`。不要手工拼 YAML。后续若单独重建维修布局，需再运行 palace-props 接上新生成水龙头的开关引用。

任务起点 `516b4be90b3d95f51c1f598351871c26ac0e9c69`，任务开始公共 `origin/dev` 为 `f841078b583527f33728e015b9bb89b3c9590e4a`，分支 `feat/palace-prop-actions`。保留已有未跟踪 work 目录。

动作专项覆盖每一件 PlaceableItem 的拾取和可用空地摆放、单件限制、柜门实际网格与角度、窗帘与灯具、打开水龙头后水桶接水、C 如厕和 E 冲水、坐躺状态约束与恢复、三体型骨骼和镜中持物。HostUsesPalacePropsThroughServerRequests 经过真实 PlayerSync 子类 RPC，检查家具占用、共享姿态、起身、柜门共享及拾取后的可见手持模型。保留维修、Palace 门/楼梯/路线、旧门/卷纸/管路及 Gallery 水桶回归。

截图位于 `Artifacts/PalaceActions/`：三体型的 Armchair、Bed、Bath 动作，mirror-held-flower 反射贴图和 mirror-first-person 玩家画面。已实际打开检查均衡型坐姿、躺姿、浴缸坐姿、高伸型躺姿与镜中花束。截图相机机位仅用于测试，不保存进场景。

中间失败及修复：Unity 原生组件的 fake-null 不能用普通空合并运算符判断，改为显式 Unity null 判定；骨骼资源为 Generic，改用统一查询；低层大厅柜子的测试站位按实际层高修正；新补给移至侧边避开原路线；漏水线以外允许正常水流线效果；镜前测试站位移出柜体、浴缸机位移入房间。综合一轮 14/15 时，旧 Host 断言误将新对抗模式套用旧匀速急迫值公式；改为验证双需求最大值和合法范围，未改生产游戏数值。

完整功能回归曾于 `Artifacts/20261202T180620Z-71bdf7-test-playmode/` 达到 15/15，ProjectTests EditMode 6/6（`Artifacts/20261202T180717Z-51b0ff-test-editmode/`）；最后核对保留自由如厕摆位后再次验证，最终生成/Validate 为 `Artifacts/20261202T180822Z-510b4e-palace-props/`，PlayMode 15/15 为 `Artifacts/20261202T180843Z-b52821-test-playmode/`，ProjectTests EditMode 6/6 为 `Artifacts/20261202T180937Z-3a335b-test-editmode/`，均已核对非空 XML、通过项和退出码 0。Python 48/48 通过；仓库检查仅既有 `work/pr50-merge/` 被当成缺失文件，未改该目录或检查器。

单进程 Host 不代替真实第二客户端或专用服务器进程。未执行新构建、部署、双设备 LAN/Relay 或真人键鼠手感验收。

## Semantic Diff

Semantic-Diff: changed

Added:
- NatureCalls/Gameplay/Player/Posture/Seated
- NatureCalls/Gameplay/Player/Posture/Lying
- NatureCalls/Gameplay/Facility/Item

Changed:
- NatureCalls/Content/Map/Palace
- NatureCalls/Gameplay/Facility/Sink
- NatureCalls/Infrastructure/Input

Removed:
- none

Reason:
- 按用户要求接通 Palace 现有可交互道具、独立坐躺姿态和镜中持物，并落实单件手持与动作后的控制/占用恢复。

Human Approval:
- 2026-12-03 本会话用户要求所有场景道具交互，列出如厕、坐椅、躺床、柜门、水龙头、冲水、单件拾取和镜中持物；随后明确选择浴缸可坐入、大型桌架可搬放且无洗澡/睡眠/属性收益。
