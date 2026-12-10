# Palace 统一供排水与检修

批准：2026-12-10 当前会话用户确认完整供排水方案，并要求完成引用的五步实现顺序、上传 GitHub。规范见 GLOSSARY 的 Pipe/Palace 修订；本文记录技术实现与验收，不替代语义权威。

## 接线与操作

清水和排污分别计算。浴室/厕所接一支路、厨房接另一支路，共用主管。供水阀按连接范围隔离进水；进水故障不禁用入座、已有水箱余水或排水。马桶局部堵塞共用 PalacePipe 的堵塞值，原 DrainPipePoint 绑定同一状态，不再修两次。

沿用伸手显示目标、短点确认。设备侧面有局部供水阀、进水接头检修与滤网/排水塞操作点；公共管段有内外检修口。先关对应供水，再持匹配工具开始维修。维修计时由服务器推进，内部/外部端口竞争同一管段；离开、失去工具、如厕/呕吐、倒地、断线会中断，已关阀与已开盖保留。普通维修点仍用于故障发生、磨损和成功计数。

马桶浮球：矮人从内部调整 2 秒；外侧需扳手开盖 4 秒再调整 2 秒。支管疏通 8 秒、主管 12 秒，先开检修盖并持疏通器。高处阀门/调节器按触及高度检查，矮人与均衡型可使用固定检修梯。

2026-12-10 截图反馈修订：维修区仍位于楼板下，但为实体墙、顶板、地板围成的封闭夹层。仅保留厕所东侧墙面（约 x=8、z=26.2）的一块可打开入口板，取消更衣室与走廊地面入口。Swift 伸手短点开板，再选择扶手进入；在里面选择扶手返回厕所，穿越完毕后关板。高人继续使用外侧检修口。

下层地板 +0.80 m、低通道净高 0.60 m；入口井有封闭的高顶过渡。Swift 爬行碰撞高 0.50 m、半径 0.18 m、视点 0.38 m；其他体型不能通过入口。原入口生成曾启用隐藏灰盒地板并反复切分，造成灰面与美术地板共面闪烁；现按原布局恢复完整结构地板且保持隐藏，仅在封闭入口井和墙板处对美术网格/碰撞做真实开口。通过备份原始网格与稳定资源键，每次重新生成均从原表面开始，保留 UV、法线、材质和旧资源 GUID。

环路按非重叠单元构建，边界全部封闭，墙面入口只有一处。检修梯默认折叠显示，不再悬空显示台板与梯级。截图证据：`Artifacts/PalacePlumbing/corridor-floor.png`、`toilet-panel.png`、`maintenance-layout.png`。


## 状态与水量

PlumbingNetwork/Fixture/LocalPipe/PipeSegment 构成统一供排水数据层，含升数账本、分级容量和堵塞规则；PalacePlumbing 从场景 PalacePipe 建网，按 0.05 秒步进，再镜像共享表现字段。PalacePipeState 与 StepLegacy 标为 compat 退路，替代项为 PlumbingNetwork，待所有旧设备迁移后删除。供水按支路/总量限额分配，先更新下游再转移上游水。修复只清堵塞，不删除积水；溢出按连接子树的最低配置溢出口产生场景污物，并记录累计溢出升数。水量视图读取共享状态，维修点把手摆动表现当前动作，强冲继续沿用房间震动且不旋转视角。

洗手台和浴缸的排水塞可蓄水，水面随升数更新。水桶从洗手台取得真实储水，不凭空生成水。洗手产生滤网负荷；浴缸坐入后离开使现存水变脏并产生毛发负荷，不新增洗澡收益。马桶冲水将排出的水转入支管，强冲只处理局部堵塞。地面清洁仍沿用预洗、拖把和单件手持。

容量、流量、故障、堵塞阈值以 GLOSSARY 中本次批准参数为准。普通旧地图保留 Pipe/WaterValve 的 compat 行为；替代项为 PalacePipe，删除阶段是新操作获批推广到所有地图时，本次不删除旧地图路径。

## 联机与工程

共享升数、堵塞、阀门/盖板、维修进度/占用使用现有 ISharedFacilityState 与 Facilities。客户端不推进水量。新入口沿用 FacilitySync 的服务器授权穿越，修正穿越设施发现范围为整个当前地图场景，避免漏掉 Playground 根对象外的设施。场景与资源经 Unity API 生成，命令：`python scripts/unity.py palace-plumbing`；保留场景 GUID。

任务起点 a96a0b9；公共 dev eed85bf5dec793134f7d22bf3493bd02654838d4 已 fetch/sync/ack。本次沿用已有如厕/步态工作链，推送独立 codex/palace-plumbing 分支，不合并 dev。

## 验证记录

- 首次生成已编译成功，但缺少 validate 回执，补接 Automation.Validate 后生成通过。
- 完整 EditMode：90/90，通过；Artifacts/20261210T071056Z-d92704-test-editmode。
- 首轮 PlayMode 暴露旧场景维修引用迁移丢失；已修复。第二轮发现入井后无移动输入时未刷新爬行姿态，以及 Host 测试旧站位落入地板；已回归修正。
- 最终生成/Validate 通过：Artifacts/20261210T090859Z-c9f734-palace-plumbing；完整 EditMode 90/90：Artifacts/20261210T090922Z-411ed9-test-editmode；最终 Palace/维修/单进程 Host PlayMode 33/33：Artifacts/20261210T090937Z-a99470-test-playmode；Python 48/48。另修正通道爬行往返、交互控制点阻挡入座、供水预算测试和溢出污物浮空预洗失败。布局预览已检查。测试期间工作区另有工具准星拾取改动（PalaceControls、PlayerInput 的工具查询入口及 PalaceToolPickupTests），不属于本任务，未纳入本分支提交。真人手感、双设备 LAN/Relay、macOS、新构建均未执行；不得以单进程 Host 代替双设备验收。

## Semantic Diff

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/Facility/Pipe
- NatureCalls/Gameplay/Facility/WaterValve
- NatureCalls/Gameplay/Facility/Sink
- NatureCalls/Gameplay/Facility/RepairPoint
- NatureCalls/Gameplay/Player/Posture

Removed:
- none

Reason:
- 按批准方案统一 Palace 的清水供给、分级排污、功能独立维修及体型检修路径；保留其他地图兼容行为。

Human Approval:
- 当前会话 2026-12-10，用户引用完整五步实现顺序后明确“没问题，完成这个部分，完成传github”，随后要求“继续”；对应批注 8f5ea5dd-0354-4ffb-8ff8-900abbf2bb67。

## 夹层灰面与入口修复验收（本次）

起点 a4291de，公共 dev eed85bf5dec793134f7d22bf3493bd02654838d4 已 sync/ack。新增断言：只有一个矮人入口、关板不能穿越、开板前后两侧有可达目标、穿越返回后关板；通道六方向射线都有实体边界；灰盒结构地板 Renderer 均关闭；原楼梯与两条路线通行。专项 PlayMode 8/8、最终完整 EditMode 90/90、扩大 Palace/维修/Host PlayMode 34/34 均通过。生成/Validate：Artifacts/20261210T093223Z-6ca158-palace-plumbing；EditMode：Artifacts/20261210T093245Z-0e0ed6-test-editmode；PlayMode：Artifacts/20261210T093259Z-2932bb-test-playmode。实际渲染已确认走廊木地板恢复、墙板嵌入厕所墙面；真人与双设备未执行。

Semantic Diff 补充 Changed：NatureCalls/Gameplay/Facility/Pipe（检修夹层由多入口原型改为厕所旁单入口封闭空间）；批准来自用户 2026-12-10 当前截图修复请求。原规范路径和本任务累计 Semantic-Diff: changed 声明继续有效。
