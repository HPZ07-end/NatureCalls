# 厕纸上的文明史 · 实景画卷

## 进入与恢复

在准备房对准隔间卷纸按 E。滚到 00–03，点画面或按 Enter。默认主线，画面下方可选进阶。右侧可以从头开始，或点「查阅本章」查看玩法与分类记录。进入房间后仍可查阅，必须先主动离开房间才能进入教学。04 仍是个人履历。

|操作|作用|
|---|---|
|Space|转场时缩短动画，异步加载仍需完成。太空中按原规则上升或蓄力|
|H|折叠教学清单，保留当前操作提示|
|Esc|中断并回卷。AED 面板打开时先关闭面板|
|F2|从最近可靠阶段重新加载。工具丢失、污物变干、错过条件、误用物品时可用|
|F3|记录当前步骤跳过，离开该练习，不颁发完成印章|
|F4|直接回准备房，不打开卷纸|

## 实际推进条件

每行从左到右按顺序执行。照片、身体展示和倒计时有短暂自动推进。其余步骤看角色、设施和真实行为结果。由 TutorialDirector.BeginStep 准备，LateUpdate 判定，Complete 落盘。共四条主线、八条独立练习。

|入口与 ID|操作与成功依据|恢复粒度|
|---|---|---|
|00 自然的召唤 call|走近圈且改变朝向；指定拖把被本人拿起、换手、切回、放下；PlayerNeeds.Advance 至 CanRelease；马桶 Occupant 是自己、碗内有排泄物且需要擦拭、取纸擦净、起身、FlushCount 变化；本人污物退出对象池活动列表且有清洁回执、Standings 面积降低。示范对手只用于展示名次|五个主要步骤分别重建|
|01 王室侍从的一天 court|数字 2 选择 BA-03；PalaceTaskManager 实际完成换卷；拾取 LastReward；PalaceRound 前进至检查，观察 Spray 进入喷射再退出；清除指定本人残留。额外完成委托时仍用真实欠数，全部达标不会强制喷射|委托从开头，钟声和善后从已领赏的检查段恢复，重建已验证任务的完成标记，不补发赏物|
|01 pipe / clog|在洗手台前按 E 拿起扳手，对准洗手台底座的「供水阀」金圈轻按 E，等关水完成。对准金属水龙头上的「接头」按 F，保持靠近直至修好。RepairPoint 完成计数增加且恢复 Normal。疏通器练习需实际解除堵塞|各练习从头|
|01 drink / key|拾取咖啡壶后 PalaceItem.Use 成功；钥匙对关闭的门依次上锁、解锁，检查门锁与两种次数消耗|各练习从头|
|02 高墙之内 life|终身监禁登记照；OnPost 在黄线上通过查人；与登记进 PrisonDay 的本地占用者争坑，坐稳、起身；空手刮干污，Served 增加并收到 labor，经过验收；最后放茅入座、排完并推进至实际熄灯，显示床铺面积增量|查人从登记开始，其后分抢坑、劳务、熄灯|
|02 short / death|拘役岗亭通过查人、拿拖把、Mopped 且本人有清洁回执。死刑便桶接到排泄物、提起、倒空、拉绳堵二号坑、挖通地道、查人后供人并变为终身监禁|各练习从头|
|03 人类最后的文明 orbit|水平位移、升降、抓杆、蓄力并离杆产生位移；InsideCapsule 内 V 排尿使尿量转入公共储存，C 安全排便；B 舱按 E 开配电箱，选择空闲绿灯厕所再选制氧机；D 舱 E 查看再 E 确认，制氧结束且空气上升；D 舱开柜取得吸尘器与清洁刷，吸取漂浮物、刷洗附着物分别取得回执；B 舱 IsSheltered 成立且辐射结束|飞行、循环、清污、屏蔽分段|
|03 patch / aed|取得工程工具、钢板对齐后持锤维修，确认不再泄漏和锤击回执；B 舱 AED 持有、进入 SpaceRescuePanel，正确连接两极并确认，伤员恢复且面板已关|各练习从头|

## 技术边界与扩展

- Assets/Modules/Archive/ArchiveController.Lessons.cs 在原纸面虚拟行内绘制，保留原滚动、书签和浏览。ModelPreviewRenderer.Stage.cs 和 .Rig.cs 共用预览相机与 RenderTexture，按当前可见章节搭小型布景、复制角色皮肤和骨架并驱动约六秒循环。完成后切换姿态。无额外地图副本。
- TutorialJourney.Enter / Travel 仅允许离线，检查房间、Match、Session、NGO。进入时把动态纹理从纸面画框放大，加载时保留一帧，再淡入游戏视角。退出捕获实际画面并缩回同位置。批处理无图形时跳过读取。Space 可跳过动画，无法取消已经开始的 Unity 单场景加载。
- Playground.Awake 对目标教学场景挂 TutorialDirector，替代正常 ArchiveTracker。ArchiveTracker.Report 仅将本人的成功标识投递到当前步骤，不写正式收集。Peer 是断开输入的离线角色，不生成网络玩家。SpacePracticeNeeds.LocalPatient 和 SpaceRescuePanel 共用电极判定。正式计时、奖励和服务器结算无需读取教学存档。
- 存档仍为 Application.persistentDataPath/annals.json。ArchiveProgress.lessons 可缺省，Lesson.Progress 延迟补齐。每项含 id、version、visits、done、skipped、checkpoint、completions。重复体验保留已有印章。检查点保存阶段而非物理世界快照。历史、收藏、成就继续使用原字段与写入备份机制。
- 新增步骤在 TutorialProgress.cs 的 Lesson.Book 中分配稳定的练习 ID 和步骤后缀。按地图扩展 TutorialDirector 的 Setup、Prepare、判定及 Checkpoint，补回归测试。插入或改动先决条件时迁移旧 checkpoint，不复用旧 ID。新增章节还需扩展纸面插画行、主题、模型舞台和 Journey 的场景映射。
- 调演示时钟在 TutorialDirector.Palace 的 PreparePalace、Court，.Prison 的 JumpDay、CheckedIn 和 .Orbit 的 PrepareOrbit 以及 SpacePracticeRound.LateUpdate 的教学分支。改动仅限教学上下文。沿用实际喷射、查人、气体和屏蔽计算，不写资产，不改 timeScale。

## Semantic Diff

采用用户指定的实景画卷、教学步骤、独立练习、教学检查点和已亲历印章。仅在本地教学生命周期有效。沿用现有 Archive、PalaceTask、PrisonDay、SpacePractice 身份与职责，不替换、移除或改名正式领域概念。未改 GLOSSARY.md，未自行批准语义或合并分支。基线 2ec1d9e，交付前复核 origin/dev 19ff4cd、origin/main 74c533f 与开始时相同。

## 验收记录

管网维修练习复用浴室洗手台。仅在该练习中停用重叠的 BA-05 阀门和水龙头任务交互，保留外观。关水前后分别启用同一支管上的阀门和进水接头，避免准星先选中另一项。正式宫殿任务仍按原规则操作。

`TutorialPlayTests.Exercises(1)` 使用虚拟键盘在出生位置依次按 E、E、F，校验拾取、断水、维修完成计数与练习完成记录。测试不直接改阀门状态或推进维修计时。

Unity 6000.3.26f1。以下为工作区相对路径，Artifacts 由 Git 忽略。每个测试目录包含 results.xml、summary.json 和 editor.log。

|范围|证据|
|---|---|
|全量 EditMode 148/148，含 v1 JSON 往返、跳过与稳定 ID|Artifacts/20261228T101848Z-c6efbb-test-editmode/|
|图形化 PlayMode 26/26，ArchivePlayTests 与 TutorialPlayTests 各 13 项|Artifacts/20261228T102402Z-cecf94-test-playmode/|
|最后两处视觉调整后定向复测 2/2，四隔间和太空主线|Artifacts/20261228T102946Z-8bdd17-test-playmode/|
|前一轮图形采集的短片，按帧间实际时间合成，约 6.96 秒，无音轨|Artifacts/20261228T100859Z-b84289-test-playmode/tutorial.mp4|
|仓库验证|python -m unittest discover -s scripts/tests 共 51 项通过。python scripts/check.py --require-generated 通过，5287 文件及 2217 个资源 GUID。git diff --check 通过|

合并回归目录共 90 张截图。02-prompt、03-index 是原入口和目录。教学图以 tutorial- 为前缀，page-、cross-、world- 分别为入口、过渡、进入场景。四章使用 call、court、life、orbit，后缀 -result、-return、-stamp 分别为总结、回卷和盖章。hands、transit、sweep、reward、bell、spray、check、labor、flight、oxygen、brush、shelter、pads 为关键步骤。paper-size- 和 hud-size- 覆盖 1280×720、1600×900、1920×1080、2560×1440、1920×1200 和 2520×1080。短片记录太空插画和入场，不能代表全程通关。

### 验证边界

- 测试使用内存档案沙箱。PlayMode 运行真实场景、设施、任务、HUD 和结算函数，部分步骤使用定位、装备、受控时钟和直接调用玩法接口。例如疏通测试调用 Plunge，手动操作还支持持续 F 清堵。没有从头到尾纯键鼠逐项通关或做新人计时实验。
- 原入口覆盖四隔间和 20 次开合。教学测试覆盖多次加载与回卷、序章中断恢复以及临时对象清理。没有做长时内存剖析、独立构建、真实多机和公网断线验证。联机兼容证据为本机 NGO 房主开局、离房、禁止进入教学。既有宫殿 1500 摊污物压力测试不在此次回归范围。
- 序章借用离线宫殿卫生间。进出使用画框推拉与交叉淡化，加载期间保留静帧，未做漫游机位逐帧匹配。图示采用微缩布景、骨架动作和按键动画，不含玩家动作回放。进阶教学中钥匙示范用门，拘役教学用岗亭与清洁，未单独做柜门或拘役换级挑战。收集反馈仅写练习印章，没有额外正式成就。
- 可靠阶段重建不保留随意丢弃的物品、任意站位和正在进行的交互。走错路、提前消耗、误操作或污物变干时可用 F2，有些练习要从头开始。尚未穷举所有偏离指定路线的情况。
