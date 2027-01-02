# 当前开发状态

## 2027-01-03 Palace 原物件交互与局部描边

- 吊灯维修对准灯体下缘，排除异地墙壁开关。供水阀与接头使用底座和原金属水龙头，冲水维修复用冲水按钮，检修入口板与扶手分别描边。立管 E 关阀、扳手 F 修调节器。浮球外侧和内侧分别在原立管和检修侧壁局部描边，不再生成球体或要求夹层中保持远处马桶的详情面板。旧场景的原型标记在运行时隐藏。螺丝刀复用原物件及碰撞体，更换可见网格。同步《厕纸上的文明史》扳手、螺丝刀图鉴及管网问答，教程金圈跟随实际操作点。Semantic-Diff: none。
- Windows Unity 6000.3.26f1 PlayMode（173519）41/41 通过。11 个构建场景中 Palace 注册 461 项，分批分配任务并排除不可操作状态后共检查 459 次。管网教程虚拟键盘 E、E、F 通过，验证两侧浮球维修、立管分流、吊灯维修和房间遮挡。脚本单测 51/51，仓库检查通过。未执行双端联机或独立构建。

## 2027-01-03 全地图 E 提示与白色描边

- 手形栏和描边共用显示条件与目标，隐藏站立准星时仍能指示起身、取纸等操作。整理衣柜时可单独描出抽屉，浮球内外检修点补上球体，AED 救援指向伤员。放下手中物品时以当前手槽白圈标示。同步《厕纸上的文明史》手册「两只手怎么换着用？」。未改变按键、拾取或任务条件。Semantic-Diff: none。
- Windows Unity 6000.3.26f1 PlayMode（165531）55 通过、1 失败、1 跳过。太空 D 舱第二根扶手被钢板挡住，已改为先核对钢板选中和拾取，再检查扶手。170527 复测拾取、起身、衣柜和 AED 教程通过，170740 全场景检查通过。合计去重 57 通过、Film 因需 Game View 跳过。未测双端联机。
- 11 个构建场景共 981 条注册记录。排除库存等不可操作状态并分批分配 35 项宫殿任务后，末次检查渲染器 905 次。10 张有交互的地图均有相机白边像素抽检，14 根太空扶手逐一通过。脚本单测 51/51，仓库检查通过。扫描和抽检范围见 TESTING。

## 2027-01-03 宫殿整理衣柜

- BE-02 抽屉面板和把手的判定范围随抽屉移动。短按 E 取消长按或抽屉暂无可用动作时，准星不再穿过抽屉关闭柜门。对准柜门仍可短按 E 开关。核对《厕纸上的文明史》整理衣柜及待挂、待叠衣物条目，按键、步骤和数量不变，无需重生成。Semantic-Diff: none。
- Windows Unity 6000.3.26f1 PlayMode 修复前复现短按误关（163839）。回归（164054）17/18 通过，虚拟键盘操作柜门、抽屉、放入四件衣物并结算成功，测试直接将衣物交到手中。投掷眩晕动画断言首次失败，和两项衣柜测试一起复测（164341）3/3 通过。未测双端联机。

## 2027-01-03 移除粪便上方绿色粒子

- 软便、稀便、硬便、失禁、倒灌和马桶污迹不再生成绿色粒子。复用曾显示水洼或呕吐物的对象时关闭原粒子。水洼、呕吐物及飞溅效果保留。已核对《厕纸上的文明史》，没有以绿色粒子为线索的条目，归属颜色、气味权重、清理与减速规则不变。Semantic-Diff: none。
- Windows Unity 6000.3.26f1 PlayMode（162837）中 StoolTests 和 PortionTests 共 13/13 通过。1500 处污迹压力测试从 14.5 ms 增至 31.9 ms，增量 17.4 ms，仍超过 12 ms 阈值。

## 2027-01-03 全场景交互目标可见性

- 检查 11 个构建场景的 981 个注册项（包含库存和未呈现任务）。旧 Playground 中同位置的洗手台共用一个可见模型，保留现有网络索引，避免再次生成重复设施。宫殿管网借用所属设施描边，靠近时显示旋转或维修图标。修复向下瞄准阀门时先命中接头、持扳手时不可操作的任务道具挡住故障管网、12 个吊灯故障标记被关闭的问题。同步《厕纸上的文明史》扳手和螺丝刀图鉴。
- Windows Unity 6000.3.26f1。无筛选 PlayMode 480 通过、4 失败、4 跳过（153832）。修复后定向 18/19（160343），Game View 和 Relay 补测 4/4（160757）。宫殿画面对比两轮出现厨房操作受干扰（160924、161521）。在测试中隔离自动排泄和由 PalaceRules 直接推进的钟声、磨损后，任务、操作及教学回归 35/35（162027）。按用例全名取最近结果汇总 487/488 通过。EditMode 150/150，脚本 51/51，仓库检查通过。日志位于 `Artifacts/20270102T*` 对应目录。未做多机 LAN 验收。
- 未通过的是 `PalaceBellTests.AFloorOfTrailsStaysPlayable`，1500 处污迹复测从 14.3 ms 增至 38.1 ms，增量超过 12 ms。此前 20261228T082326Z 的记录为 11.9 ms 至 32.9 ms。保留性能门槛，未改污迹玩法和渲染。
- Semantic-Diff: none。沿用已有设施、物品、按键和任务条件。维修测试改查独立进水接头，擦拭测试改查手栏的 F 图标。

## 2027-01-03 宫殿教学管网维修

- 练习从浴室洗手台前开始，扳手、供水阀和接头各有具名金圈。仅在练习中隔离同位置的 BA-05 任务交互，依次启用供水阀和进水接头，避免按 E 时误选任务或接头。同步《厕纸上的文明史》教学清单和扳手图鉴。
- Windows Unity 6000.3.26f1 PlayMode 3/3 通过（`TutorialPlayTests.Exercises(1)`、`PalaceInteractionFeedbackTests`）。虚拟键盘在原地依次按 E、E、F，实际完成关水和修复，未直接设置阀门状态或跳过计时。未执行独立客户端和联机测试。
- Semantic-Diff: none。沿用已有管网和维修规则。

## 2027-01-02 联机语音回归与修复

基于 dev 7fd5169，main 74c533f。Semantic-Diff: none。沿用 NatureCalls/Content/Audio/VoiceChat，未增删领域名称。核对《厕纸上的文明史》操作指南的语音问答，按键、距离、遮挡及静音规则未变，图鉴和履历不受影响。

旧代码在 20270102T122145Z-eb7174 的两项新增测试中未通过。修复 UGS 配置只检查键名的问题，按索引检查三项值。独立音轨解除静音、回到范围时重新检测遮挡并淡入，创建失败时每隔五秒重试，切换频道时清理重试记录。拒绝纯空白身份，移除离房成员的旧静音记录。输入静音异常时仍尝试静音输出。隔间离房测试显式走本地房间，核对离房后不再查到旧语音角色。

Windows 6000.3.26f1 本地开发版 20270102T123340Z-5dbd70 构建成功，未部署。localhost 双人 123526Z-c7ca23 和四人重连 123559Z-216abf、123613Z-0ddcfb、123625Z-c3c511 均通过，确认旧角色和静音记录清理、领队接任、频道标识轮换、服务端清房。静音 Vivox 探针 123638Z-139eb1 失败，两端均在登录前报告缺少服务配置。上述本地测试不覆盖真实通话、弱网重连、SDK 音轨重建或跨机器听感。

定向 PlayMode 19/19（123231Z-ebb82b）。扩展回归首轮 72/75，修正本地离房测试的建房方式和按钮就绪等待后复跑 74/75（123621Z-e89900），语音与离房均通过。GalleryIsClickableAfterWalkingIntoTheLocalToilet 未命中监狱按钮，单独复测 1/1（124153Z-dde29f），未修改选图逻辑。扩展回归的合成信号测得头盔滤音后 80、1000、7500 Hz 幅度比分别为 0.101、1.037、0.056。Windows 正常权限下脚本单测 51/51。
## 2027-01-02 语音版课程服部署与部署检查误判

基于 dev 7fd5169，main 74c533f。Semantic-Diff: none。未改游戏代码，《厕纸上的文明史》不受影响。首次部署 7fd5169 时，房间 1 秒内已监听，但 `deploy_server.py` 在 `pipefail` 下用 `journalctl | grep -q`，grep 提前退出使 journalctl 返回 141，误判失败并退回旧版。用当次日志重放 10 次均为 141。改为读完全部输出后，用同一构建部署成功，版本目录为 `7fd5169-dirty-20270102T074749Z-3b3ca6`，`dirty` 仅指部署脚本当时未提交。

脚本单测 51/51，仓库检查通过。macOS 客户端 20270102T064604Z-c03594 已含 Vivox 配置，本机双端静音登录并进入普通和空间频道（20270102T064656Z-bfb49a），四客户端重进通过。两个客户端经课程服建房、进宫殿和空房回收通过（20270102T075730Z-939e9f）。真人通话、音质、距离与遮挡听感、不经代理的网络及 Windows 语音包未验证。

待修：专服启动时 `ToiletRollInteraction.Build` 因没有着色器抛出 ArgumentNullException，未见影响建房和进图。

## 2027-01-02 语音遮挡与头盔滤音

Windows 本地开发版 20270102T044031Z-763b5e 构建成功，未部署。该版 Unity Services 配置仍未包含 Vivox server、domain 和 issuer。

基于已推送的 feat/audio-proximity-voice c18f472，dev 00a01f8，main 74c533f。Semantic-Diff: changed。用户在本次对话批准修改 NatureCalls/Content/Audio/VoiceChat 的隔墙规则并增加头盔滤音。没有新增或删除领域名称。空间频道由 VoiceAcoustics 对每个远端音轨单独处理。同步《厕纸上的文明史》新手入门操作指南的语音问答，图鉴和履历不受影响。

Unity 6000.3.26f1 定向 PlayMode 29/29（20270102T043902Z-136cfa）。覆盖宫殿门开关、宫殿和监狱墙体、准备房隔间、太空舱门、遮挡渐变、距离上限及静音。初测修正了宫殿开门后仍保留实体碰撞的测试条件及音频取样点。最终在监听器输出测得头盔滤音后 80、1000、7500 Hz 幅度分别约为参考信号的 0.099、1.028、0.056 倍。未连通 Vivox，不能据此判断真实通话音质、多人混音或 SDK 音轨重建。

## 2027-01-02 语音方向、声波与淡入

基于 356dceb，dev 00a01f8，main 74c533f。Semantic-Diff: none。沿用 VoiceChat 的距离和听者朝向规则，活动镜头决定方向，角色视点决定位置。用各参与者的 Vivox 音量更新声波，接入与解除静音时用 150 毫秒淡入，静音立即生效。同步《厕纸上的文明史》新手入门的语音问答，图鉴、履历不受影响。仍按直线距离计算。

Unity 6000.3.26f1 定向 PlayMode 26/26（20270102T041638Z-8bb12e），含准备房镜头方向和位置、模拟语音能量、音量过渡和收藏页。未使用真实语音，未验证云端听感、状态更新开销或本轮 Windows 构建。

## 2027-01-02 未连接 Vivox 时的语音回归

基于 feat/audio-proximity-voice 356dceb，dev 00a01f8，main 74c533f。Semantic-Diff: none。复用 VoiceChat，缓存频道名称和已生成角色，切房清理缓存，并在异步入会结束时检查房间和频道是否仍有效。未改变距离、按键、静音或玩法，复核《厕纸上的文明史》新手操作指南，无需改条目。

Unity 6000.3.26f1 定向 PlayMode 23/23（20270102T035820Z-88e980），含 F4 音量、自由麦保存和跨场景保留。脚本单测 51/51。首次重复运行时多进程写入同一测试标记发生冲突，已改为逐客户端独立标记。最终 Windows 构建 20270102T035954Z-b60ea9，localhost UDP 一台专服和四个客户端连续三轮通过（040116Z-3fca64、040143Z-0e0e0d、040151Z-536e63），双客户端回归通过（040200Z-3134d6）。验证同一测试身份主动断开再加入、旧角色失效、领队接任、语音频道标识轮换和清房。未接入 Vivox，不能据此判断音频质量、真实频道切换或弱网恢复情况。未部署。

## 2027-01-02 联机语音（待 Vivox 配置和双机验收）

最终定向 PlayMode 23/23（20270102T034408Z-0cb202），覆盖配置检查、开麦条件、距离与阶段、逐人静音、房主注册、声音面板、收藏页和房主转场。

基于 dev 00a01f8，main 74c533f。用户批准使用 Vivox 和方案一初值。Semantic-Diff: changed。新增 NatureCalls/Content/Audio/VoiceChat，未删除或重命名概念。F4 沿用声音面板，Esc 操作提示和《厕纸上的文明史》新手入门操作指南已同步，不涉及图鉴或履历。

Unity 6000.3.26f1，EditMode 150/150（20270102T032950Z-38fc02）。Windows 开发版 20270102T034159Z-f93a4d 构建成功，未部署。最初测试客户端在大厅创建 Session 之前访问它，已改用大厅加入流程。修复后 localhost 专服及两个独立客户端的语音成员映射、会合、领队退出换号与清房两次通过（20270102T033907Z-e28c12、20270102T034328Z-aaf867）。脚本单测 51/51，资源检查通过。

云端静音测试失败（20270102T033951Z-ddb66e）。两个客户端均报告 Vivox server 为空，构建中缺少 server、domain、issuer。加入配置检查后，20270102T034356Z-397446 明确报告缺少配置，跳过重复初始化。需在已登录的 Unity 项目中获取服务配置、重建客户端并复测。未实测真实麦克风、距离听感、云端重连、四人、跨机器、macOS 或公网课程服务器。配置与复测步骤见 [TESTING](TESTING.md)。

## 2026-12-29 双手栏文字避让

准备房去除重复引导，物品名和余量在对应的手上方显示。调整太空提示、进度、任务距离与角色标记的位置，同步《厕纸上的文明史》实操教学高亮框。按键、规则和物品信息未变，问答、图鉴、履历文案无需改动。Semantic-Diff: none。

基于 dev f9a4271，已核对 main 74c533f。Windows Unity 6000.3.26f1 GraphicHudTests 17/17（20261229T120901Z-67d577-test-playmode），覆盖全部十个带手栏的场景。脚本单测 51/51。原混合工作区清桌后餐具仍在手中的失败在独立分支未复现。未逐项实测宽屏和联机。

## 2026-12-29 PR #93 同步 dev 7169cb7

保留监狱新日程和太空配电、变轨、救援反馈。卷纸同步太空问答、设备说明、舱图、模拟器前提及制氧教学。自动抽吸不计入个人清理，制氧完成后记入履历。本次冲突处理 Semantic-Diff: none。

Unity 6000.3.26f1 PlayMode（ArchivePlayTests、SpaceEngineeringTests、SpaceMapV2CapsuleTests）51/51 通过，记录 20261229T102425Z-e95f11-test-playmode。脚本单测 51/51 和仓库检查通过。未跑全量或双端联机。

## 2026-12-27 清理旧资源和临时文件

基于 dev b8c7a1b，main e43122a。移除第三方示例场景和配套配置、旧换装间及 Nolant 材质、NolantPlayerSetup、PlaygroundDemoRepair、WCLayoutNolantResize 和 SpaceMapPrototypeBuilder 的 V1 构建入口。SpaceMapV2Builder 仍用原有世界、相机、灯光、出生点设置。保留构建场景、复用模型、按路径加载的资源与当前角色配置。删除 work 下 130 个快照和检查产物，历史补丁恢复方式见 [手部记录](records/hand-active-e.md)。

Windows Unity 6000.3.26f1。删除前检查 GUID 和 AssetDatabase 依赖。EditMode 141/141。PlayMode 筛选 DressingRoomTests、NatureCalls.Tests.SceneTests、PrisonSceneTests、SpaceMapV2CapsuleTests，62/65。CompartmentLeaveRestoresOfflineCamera 的两个参数与 CompartmentLobbyUsesCourseServerRoomCodesOnly 单独复测仍失败。未清理的 dev b8c7a1b 独立副本复现相同的房间对象为空和 NetworkManager 被销毁错误。脚本单测 51/51。未做完整打包、macOS 或双客户端验收。Semantic-Diff: none
## 2026-12-29 卷纸玩法问答

按用户确认稿改写画卷下方的开场白、玩法问答、任务和图鉴说明。沿用 HandwritingFont.Shared，任务地点与手记共用中文房间名。目录增加 12 条公开说明，收录仍为 123 项。Semantic-Diff: none。未改变对局规则或存档字段。

Unity 6000.3.26f1 EditMode 150/150（20261229T085154Z-13fab0-test-editmode）。随后润色监狱与太空详情，Game View ArchivePlayTests 13/13（20261229T085327Z-097f6d-test-playmode）。已看宫殿开篇、问答、如厕、换纸、准备茶水、喷壶、刑级、警报截图，未逐项检查全部条目。

## 2026-12-29 卷纸入口与分栏

DressingRoom 卷纸改为「E 查看玩法与图鉴」。首页说明身份和个人排名，每章说明职责，查阅页按[内容树](ANNALS.md#卷纸内容树)分栏。宫殿 35 项侍从任务与 53 件物品分别计数。沿用 ArchiveCatalog、ArchiveTracker 和原存档 ID。Semantic-Diff: none。本次只调整呈现与导航，未改正式规则、教学判定或收录条件。

Unity 6000.3.26f1 EditMode 149/149（20261229T082516Z-844473-test-editmode）。随后调整书签与履历分项。Game View 首次运行因 Package Manager 报 HTTP 400 中断一例（20261229T082703Z-a89045-test-playmode），带图形的批处理 ArchivePlayTests 13/13（20261229T082940Z-4f70a2-test-playmode）。Game View 重跑 13/13（20261229T083056Z-19d36d-test-playmode），已查看首页、宫殿、任务、物品和履历截图。

## 2026-12-29 大厅收藏图鉴外观

DressingRoom 墙上图鉴卷纸和展开纸面共用压花纹理。左右改为短纸签，悬停显示文字，当前章节、分类与状态保留提示。未改场内可拾取卷纸。Unity 6000.3.26f1 图形化 ArchivePlayTests 13/13 通过，记录见 Artifacts/20261228T155339Z-660eb9-test-playmode。已检查隔间、目录、章节和详情截图，未逐一点击所有纸签。

Semantic Diff　none。HEAD 2ec1d9ef，origin/dev 19ff4cdf，origin/main 74c533f5，公共分支 Glossary 与上次图鉴同步点一致。沿用 ToiletRollInteraction 和 ArchiveController，无领域名称增删。

## 2026-12-28 实景画卷

准备房卷纸新增四章主线和八项离线练习。Unity EditMode 148/148，图鉴与教学图形化 PlayMode 合并回归 26/26。沿用真实宫殿、PrisonDay 和太空练习场景。交付范围、操作、测试证据和限制见[实景画卷](TUTORIAL.md)。工作树未合并。

## 2026-12-28 准备房收藏与档案

feat/lobby-archive 基于 feat/prison-day 的 2ec1d9e。四个隔间已接入独立卷纸阅读、三图行为记录、本地档案、发现提示和结算清单。监狱使用 PrisonDay。详见[进入方式、Semantic Diff、扩展方法及验收记录](ANNALS.md)。工作树未合并，联机双方需同步更新。

Unity 6000.3.26f1 全量 EditMode 146/146，图鉴图形化 PlayMode 13/13。扩展 PlayMode 首轮 76/79，两项隔离复测通过，宫殿 1500 摊污物帧时增量仍超标。未完成独立客户端与正式服务器联调。

## 2026-12-23 监狱的一天

分支 feat/prison-day，本地将 origin/dev b8c7a1b 合入 94fada0，origin/main e43122a。合并后尚未在 Unity 验证。应弈劼批准把监狱从越狱改为「抢坑」：六段时间表、三种身份、一条地道、一个黑盒便桶、一把拖把。规则见[设计](design/prison-day.md)，操作、布局和代码位置见 [PRISON](PRISON.md)。

规则在 Core 的 PrisonDay，场景部分为 Prison、Prison.Waste、Prison.Shared。移除 PrisonState、PrisonModel、Drain、凿墙、碎石、警戒值、排污主管逃生和放风场。宫殿的手记纸、圆钟、结算卡和位置标记抽到 HudKit，两图共用；PalaceRoundView 和 PalaceTaskView 只改为调用它，外观不变。模型全部沿用已有资源，没有新增美术。

macOS Unity 6000.3.26f1。监狱场景重建与净空检查通过，EditMode 全量 145/145（113059Z-635f44），PlayMode 筛选 138/138（112548Z-671b2c：监狱、GraphicHud、PalaceRound、PalaceBell、太空、俯视碰撞、准备房选图、服装）。合入最新 dev 之前另跑过大厅、声音、宫殿全部与手部等 185 项，184 过，1 项为生成器把地图名写成英文，已修并复测通过。validate 和 macOS 打包（113147Z-416ce1）通过。本机双进程监狱联机通过：分配身份、挖通地道、查出、供人换身份、熄灯结算、回准备房。

用户首次试玩后：看不出自己是哪个犯人，且单人无法测死刑犯。手记标题改为「你是……」，开局和换身份时广播，地图上自己的点与名单同色并标「你」；单人离线按 1、2、3 换身份（Prison.Practise，多人时无效）。PlayMode 37/37（115818Z-c8ee0a），打包 115938Z-109daf，之后未重跑双进程联机。

未验证：PlayMode 全量、真人试玩、三至四个客户端、Relay、Windows。规则只由 agent 在文字模拟里玩过，定稿前去掉的冲水等待和新增的掂桶没有再模拟。第一人称看不到手里拿的物品，便桶也一样。地道头碰头只靠普通碰撞，没有单独测试。合并前要告诉 hpz：减免旧账属于清理奖励，HudKit 动了他负责的界面。

Semantic-Diff: changed，见 [GLOSSARY](../GLOSSARY.md)「2026-12-23 监狱的一天」。

## 太空交互与音频

基于 f6f590d。Semantic-Diff: none。复用公共描边、手栏与准星进度环，扶手及舱门匹配相邻模型。移除 StationHum 叠播，保留公共配乐和事件音效。专项 PlayMode 121750Z-664e25 通过 63/63，画面与双端听感待验。

## 太空界面与主动排尿门槛

基于 dev f6f590d。Semantic-Diff: changed。按用户要求主动排尿至少 30，主客端均校验，失禁不变。沿用公共免脱裤交互和手栏，太空退出移至左上，任务与状态依次下移。macOS PlayMode 114752Z-b8dd1a 通过 64/64，含 29 拒绝、30 允许及回房。双端和画面目视待验。
## 2026-12-23 大厅只用房间号联机

基于 origin/dev f6f590d。独立隔间的水面菜单固定走局域网模式，「创建房间」只在本机建房，看不到服务器房间。现在所有入口都连课程服务器：建房返回三位房间号，加入页列出现存房间，也可输入房间号或房间端口（8000–8099，8000 为常驻房间）。移除局域网发现、列表、IP 与 Relay 输入以及 `room_e2e.py --lan`。`PreferLan` 只供测试和探针在本机建房。

按用户要求未跑测试：新增的 CompartmentLobbyUsesCourseServerRoomCodesOnly 和修改过的大厅用例都没有执行结果，Windows 与双端联机未测。旧客户端没有这项修正，需要更新。

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/UI/Lobby
- NatureCalls/Gameplay/Network

Removed:
- none

Reason:
- 大厅取消局域网、IP 与 Relay 入口，只用课程服务器房间号。

Human Approval:
- 2026-12-23 用户在本会话要求「不要局域网只要房间号，房间号是课程服务器的那几个端口」，见 GLOSSARY 同日条目。

## 2026-12-23 奖励递进与宫殿 2 倍速度

基于 feat/palace-graphic-ui f6af24f，合入 origin/dev 1ce3003。奖励改为由弱到强：Scraper（1 次，干湿均可）、Sprayer（3 次）、Turtle、WideMop、Stamp，单人时第五件改发 Turtle。`Balance.json` 新增 `walk`，宫殿步行、下蹲和爬行为共用速度的 2 倍；喷射冲刺由 3.5 提到 5 m/s，转向相应加快，原地打转的面积不变（约 1.7 m²），不转向 8 秒约 12 m²。合并时太空定位图去掉 L 键，选中的任务直接显示距离与高度。步行变快后，动画中支撑脚的滑动也相应变大，未调整动画。

macOS Unity 6000.3.26f1，只跑受影响的测试（用户要求少跑）：两批共 112 项，110 项直接通过，步态测试在两批中各失败一次，原因是仍按旧速度判断，改为按 `walk` 计算后复测通过。本机双客户端宫殿检查通过（20261223T110603Z-900d95）。没有重跑全量 PlayMode，Windows 未测。

经 PR 86 合入 dev（f6f590d），课程服务器已更新到同一提交（发布目录 f6f590d-20261223T110927Z-932d8f）。ServerProbe 仍按「房主无需准备」的旧规则走，改为双方都准备后由房主开始；修正后两个 macOS 客户端经公网建房、加入、进入宫殿并互相可见（20261223T112709Z-3b3c56）。敲钟、奖励与整局结算未在公网验证。

Semantic-Diff: none（本段的探针修正）

## 2026-12-23 图形化交互提示

基于 origin/dev 26da0dd。准星目标由 TargetOutline 描白边，不可操作时变暗，描边在透明物体之前绘制，不盖住时钟和小地图。HandBar 在屏幕底部显示双手、所持物品图标和 E、F、Tab 图形说明，取代物品名与右下角操作说明。ItemIcons 在运行时用物品自身网格生成图标，无需逐件绘制。侍从手记的下一步改为图标加地点，并画出动作（取下、装入、擦抹、旋转、倾倒、查看、开、关、调整、按下）和是否需要空手，动作由 PalaceTaskHint.Gesture 按规则编号给出。手里拿着东西而下一步要求空手时，设施仍会描暗边，双手栏提示换到空手或放下。DI-06 的可瞄准范围由桌角一处扩大到整张桌布和垂边，准星和距离判定共用同一范围，联机两端须同版。Palace 道具的使用键由 G 改为 F。图形符号由 scripts/art/hud_icons.py 生成。未改场景、预制体或渲染管线资源。

部分任务补给共用同一模型（清洁剂与洗洁精，餐巾、抹布与桌布，餐盘、餐具与杯子等），图标无法区分，仍写名称，待各自有独立模型后可去掉。Prison 与 Space 的文字提示只上移避开手形图标，尚未图形化。

Unity 6000.3.26f1。EditMode 全量通过。PlayMode 全量 370 项：364 通过、4 失败、2 跳过（212416Z-58c49b）。IndependentToiletPoints、FullToiletingAndGaitWorkOnStandardStall、ToiletingHudShowsPromptTargetAndUnwipedWarning 三项在未改动的 dev 上同样失败。第四项 CaptureTheLobbyFromThePlayersScreen 是前一项地图测试遗留 Session 所致，已在测试 SetUp 修正；Palace 联机项的加载等待时限放宽到 40 秒。此后只改了门厅残留污渍大小和上述测试，再跑全量时因机器负载高在 1700 秒超时，没有结果；受影响的 123 项重跑为 122 通过、1 跳过（221514Z-1054a6）。仓库检查通过。加入任务动作图形之后未重新构建客户端。未做窗口内手动试玩、双客户端 LAN 和 Windows 验收。

任务反馈全量排查：逐步执行全部 34 项任务，对比每步前后画面，并检查目标能否瞄中。原先约一半步骤画面不变，不少污渍悬在半空，多个目标只有一小块能选中。现由 PalaceTaskProps 按任务字段在运行时生成各状态外观（旧桌布取下、污渍和泡沫随擦拭缩小、灶火熄灭、抽屉、窗扇、摆盘等），只读字段，不改规则。PalaceTaskObject.Cover 把可瞄准范围扩大到整件家具。目标前方的椅子和管件不再挡住任务，空手短按仍使用家具。完成一步时准星上方出现对勾。冲水任务接受真实冲水。橱柜在 Palace 的交互距离增至 2.1 米，联机两端须同版。上锁提示的开锁键由 G 更正为 F。未改场景或预制体。改掉的与没改的清单见[排查记录](records/palace-task-feedback-2026-12-23.md)。

同日合入 feat/lobby-water-loading 3c17bea（PR 83）供一起试玩，仅文档有冲突；描边宽度改为按实际渲染高度计算，不随其高分屏降采样变粗。合并后受影响的 159 项：157 通过、1 跳过、1 失败（045900Z-4c33d4）。失败项是硬便图标：PR 83 把气味改为整块网格，被图标和描边当成物品的一部分，现已排除（ItemIcons.IsEffect），GraphicHudTests 6/6 复测通过。StoolTests 紧接宫殿测试运行时会因残留场景在 SetUp 失败，单独运行 9/9 通过（050632Z-7c8e7e）。试玩构建 045753Z-17031e 不含此项修正。合并后未跑全量。

同日试玩后：用户看不懂只有图标的任务，手记补回一句当前步骤（PalaceTaskHint.Clue.Say）和「第几步，共几步」。大厅、宫殿、太空中需要长按的目标不再写「长按」，改为准星空圆环（Crosshair.AsksToHold）和进度条；操作说明页仍保留。拉下地图门把手后 LobbyController.FaceDoorMaps 用 0.35 秒把角色移到三张地图正前方并正视，移动即中断。

同日合入 feat/palace-compact abfecb0（PR 85，尚未进 dev）的新宫殿布局，仅文档有冲突。随后修正悬空小件和 HA-03：PalaceFittings 把灯开关、冲水按钮、厕纸架和门把手贴到支撑面（`python3 scripts/unity.py palace-fittings`，palace-layout 也会执行），PalaceTaskProps 的道具跟随任务点的新位置，灯泡损坏时灯开关仍可操作，开关被多按后手记退回对应步骤。改掉的与没改的见[排查记录](records/palace-task-feedback-2026-12-23.md)。EditMode 143/143（063104Z-c95219）。合并后 PlayMode 398 项：387 通过、9 失败、2 跳过（063159Z-d34523）；其中 6 项来自新布局（5 项测试仍写旧房间、坐标或座椅位置，1 项是「浇水」缺图标），修正后所在测试组重跑通过；另 3 项（IndependentToiletPoints、FullToileting、ToiletingHud）在 dev 上同样失败，未处理。双人联机与 Windows 未测。

任务奖励与刮铲：奖励道具加金色光束（RewardBeam）、中央弹出图片和手记图标，取代原来一行文字。新增 Scraper（鎏金刮铲），为第五项奖励，沿用 CleaningSync 的服务器校验清除干透粪便。`scripts/palace_items.py` 适配 Blender 5 的材质导出，否则重建后全部道具变白。hpz 负责清理奖励设计，合并前需告知。已知：第一人称看不到手里拿的物品（TryGetHeldItem 恒为 false，dev 上同样如此），未处理。联机与 Windows 未测。

敲钟喷射与清屎奖励（用户批准，见[设计](design/palace-bell.md)）：PalaceRound 在 2、4、6、8 分钟由服务器敲钟，任务不足者经 Avatar.SharedSpray 进入 Spray 的预兆、喷射、收尾；本人控制方向，服务器留痕、撞门、撞人。奖励改为 WideMop、Sprayer、Scraper、Turtle、Stamp，恶心按每拖一下计。新增顶部圆形钟圈、手记铃铛、肠道沸腾、边缘收缩、身后镜头、身体动作和 Bell、Rumble、Spray 三个音效；小地图改为增量绘制。受影响的 PlayMode：PalaceRoundTests、GameAudioTests、PalaceTaskAssignmentTests 与撞门共 30 项中 29 项通过，1 项小地图标记失败已修正（20261223T083202Z-ea163c）；随后 PalaceBellTests、GraphicHudTests、ActiveHandTests 与该项共 27/27 通过（20261223T083358Z-a283df）。双客户端检查扩展到喷射、印章和银龟，由此发现奖励落地会砸晕领奖人，已修正，回归 PalaceBellTests、PalaceTaskTests、PalaceInteractionRegressionTests 88 项中 86 项通过，余下 2 项（奖励挡住家具摆放）修正后通过（20261223T084745Z-6ba042、20261223T085039Z-80cbe1）。随后全量 EditMode 143/143（20261223T085340Z-1cdc8e），PlayMode 411 项：404 通过、3 跳过、4 失败（20261223T085412Z-44060f）。其中撞门是真实缺陷：朝喷射者开的门板会把人弹回；另查出每份粪便生成当帧在地图原点留有带碰撞的球，正好挡住入口大门。两处已修正，测试改为逐扇门双向检查。水渍测试改按实际经过时间计算。宫殿测试收尾时卸载场景，StoolTests 可紧接其后运行。受影响的 69 项重跑 68 通过（20261223T092140Z-0322e2），余下 ToiletingHud 与 IndependentToiletPoints 在 dev 上同样失败，未处理。修正后未再跑全量。双客户端检查重复运行时偶发失败，原因是客户端完成任务的消息晚于敲钟判定到达；现在钟响后 1 秒内到达的仍计入（Spray.Settle）。hpz 负责清理奖励设计与 UI，合并前需其意见。

同日再次试玩后：用户决定删除穿脱裤，移除 Clothing、HandsController、MapRules.Clothing、AvatarAppearance 的裤子状态与 TrousersDownSpeed，全部地图生效，联机双方须使用同一版本。规则资源里残留的 Clothing 键不再读取，下次由 Unity 保存时清除。按住 F 自动取纸并擦净，去掉 L 键并默认标出下一步位置，见 [Glossary 修订](../GLOSSARY.md#2026-12-23-删除脱裤擦拭与任务定位修订)。docs/PRISON.md 第 7、15 行和 docs/design/prison.md 仍写脱裤，用户正在主工作区改这些文件，待其提交后更新。受影响的 PlayMode 85 项通过 84 项，1 项查出左右键同按仍锁视角，已修复。随后全量 EditMode 143/143，PlayMode 397 项中 390 项通过、2 项跳过、5 项失败（20261223T072531Z-39c267）。KI-05 画面变化与 PuddleAddsDisgustOnlyNearby 单独重跑通过，全量时有试玩客户端同时运行。FullToiletingAndGaitWorkOnStandardStall 仍用鼠标右键擦拭，改按 F 后通过。IndependentToiletPoints 与 ToiletingHud 在 dev 上同样失败，未处理。未测联机与 Windows。

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/UI
- NatureCalls/Gameplay/PalaceTask
- NatureCalls/Gameplay/Facility/Item
- NatureCalls/Gameplay/Player

Removed:
- none

Reason:
- 用图形代替文字说明指向、手持和任务下一步，减少页面文字。

Human Approval:
- 2026-12-23 用户在 UI 与交互更新任务中的要求，见 GLOSSARY 同日图形化交互提示修订。

## 2026-12-23 大厅水声、马桶加载页与脱裤减速

Semantic-Diff: changed

基于 fix/lobby-hud-audio fbe9b4a，origin/dev 26da0dd。用户试玩后要求。大厅马桶水面与水中按钮统一播放重新合成的 Ripple 落水声。RoomLoading 改为俯视马桶，水位即真实加载进度，本地玩家可操作时冲水退场，联机显示等待队友，超过 4 秒才显示用时。PlayerNeeds.GetModifier 按外裤脱下程度减速，倍率 TrousersDownSpeed 暂定 0.5。PlayerMapShot 新增 -map-shot-perf，逐项关闭渲染开销并记录帧时间。

RenderBudget 把 3D 渲染限制在约 260 万像素，2940×1846 按约 69% 渲染，1920×1200 及以下不变，叠加界面保持原生分辨率。粪便堆积的绘制也已合并。同一玩家的沉积物与圈线共用着色材质，每处气味合成一个网格并在镜头外暂停，贴地的稀便、呕吐物和水渍不再投影。规则和联机数据不变。宫殿最大房间、120 处沉积物，显示与隐藏交替各 8 组，帧时间中位数的差由约 5.5 ms 降到约 1.8 ms，额外 SetPass 由约 430 降到约 8。该房间在机器有其他负载时，空场景仍约 25 ms，主要开销是灯具阴影和像素。

PalaceVisibility 按 Door apertures 的门洞逐间推视线，隐藏看不见房间里的固定布景，关掉光照不到可见房间的投影灯，隔墙镜子停止渲染。物品、可交互物、任务所用家具和无阴影灯不受管理，检修口打开时全部照画。新增或移动门洞须同步 Door apertures，PalaceVisibilityTests 会检出遗漏。

macOS 筛选 PlayMode 165/165（Palace 全部、镜子、LobbyWater、Stool、Portion、Gallery）。1176 个视角剔除前后对比，1 个有差异，为冬季花园望向 46 米外的窗略亮。四处帧时间中位数，中央大厅 33.7 到 26.7 ms，舞厅 23.6 到 22.5 ms，东走廊 35.1 到 32.6 ms，客房 27.9 到 22.4 ms，测量时有其他 Unity 运行。双客户端未验证。

macOS Unity 6000.3.26f1 筛选 PlayMode 42/42（LobbyWater、GameAudio、PalaceRound、HandFreedom、PrisonGameplay）。未验证双客户端、慢速网络下的加载页和真人听感。

## 2026-12-23 音频实现整理

Semantic-Diff: none

基于 fix/lobby-hud-audio 2cc0693，origin/dev 26da0dd。InteractionAudio 的逐类字典轮询改为通用 Watch，移除 Cue，音效名统一为 Sound。GameAudio 合并冷却与增益表，太空结束判断统一为 Hud.SpaceEnded。不改变触发条件、音量和网络协议。

macOS Unity 6000.3.26f1 EditMode 141/141，筛选 PlayMode 30/30，脚本测试 51/51，仓库检查通过。未验证双客户端和真人听感。

## 2026-12-23 建房返回与三图操作说明

Semantic-Diff: none

基于 feat/lobby-palace-ui 5748aaa，origin/dev 2f0cb49，origin/main e43122a。LobbyController 移除本地角色的一秒缓存，关闭面板时使用当前角色，断开后恢复准备房镜头。宫殿、监狱、太空共用 Hud.ControlsOpen，操作说明覆盖玩家界面，关闭后恢复。保留原有 Esc 取消优先级。

Windows Unity 6000.3.26f1 筛选 PlayMode 8/8 通过，覆盖建房返回、离房两种关闭时序、打断开场过渡与三图操作说明。未验证双客户端及其他平台。

## 2026-12-23 原创配乐与声音反馈

Semantic-Diff: none

任务起点 feat/lobby-palace-ui 5748aaa，已包含 origin/dev 2f0cb49，origin/main e43122a。同步确认 dev 的 Glossary 无新增差异。本次仅增加客户端表现与本地设置，未改术语树、判定或网络协议。沿用 InteractionAudio、SpaceAudio 和 PrisonView，新增 GameAudio，移除脚步及设施的临时合成和逐次创建声源。详见[音频清单与替换方式](AUDIO.md)。

新增 8 条音乐轨与 33 个短音效。F4 调节配乐、音效与静音。Unity 6000.3.26f1 Windows 初轮 EditMode 141/141，最终筛选 PlayMode 16/16（含 F4 按键、本机建房、四场景与音效音量为零时的配乐输出采样），脚本测试 51/51，仓库检查通过。切场空档提示未找到监听器，四个场景就绪日志均有启用的监听器。尚未完成双客户端听感、其他平台或长时间性能验收。

## 2026-12-22 Palace 出生与任务反馈

Semantic-Diff: changed

Playground 从房间地面抽取净空位置。PalaceTaskManager 按本地轮次种子指定花瓶、床和衣柜，保留恒定任务编号及原有家具交互。PalaceTaskStation 按实际补给位置生成短提示。Floristry.fbx 由 scripts/blender/palace_flowers.py 生成。Bowel 每两刻推进一次蠕动，PlayerInput 主动排便基础用时 5 秒。

## 2026-12-22 Palace 任务复用与场景校正

基于 feat/lobby-palace-ui dbf277c，已核对 origin/dev 2f0cb49。沿用 PalaceTask、FurnitureSeat、PlaceableItem、HingedContainer 和 FixtureSwitch。Palace 场景将 28 个固定目标和 6 个可移动目标绑定到原物件，移除 34 个任务 Model 子树。保留任务状态、交互范围、独立消耗品和任务编号。联机时共享设施仍由原交互链处理，客户端不强制复位共享开关或移动共享摆件。

餐厅两把餐椅以场景姿态为归位目标，地毯沿外露边缘放回。食材、餐具和饮品共用原餐厅柜，保留柜锁。门厅、舞厅、冬园盆栽及王座两侧烛台按实际碰撞范围调整。可用 `python scripts/unity.py palace-layout` 通过 Unity API 重新校正，重建任务时也应用同一绑定。

Unity 6000.3.26f1 PlayMode 相关回归 80/80 通过，覆盖 34 项任务、分配、原柜双门、坐卧、桌面物品、场景通行及盆栽与王座间距。脚本单测 51/51，仓库检查通过。未做双客户端联调或逐网格视觉验收。

Semantic-Diff: none

## 2026-12-22 投掷接触、选图与 Palace 任务

基于 feat/lobby-palace-ui dbf277c、dev a9f68c4。投掷检测使用人物胶囊与投掷物碰撞形状。选图时移动可退出并恢复走动。任务视觉模型在运行时绑定触发器，餐具与桌饰分开布置，手记按实测文字高度排版。未改场景文件、预制体或资源 GUID。

本轮调参采用 Palace 基础排便 8 秒，保留效果倍率。拖动清扫累计速度为普通按住 F 的 4 倍，完成时同时清理目标周围 1.5 米内可触及的有效污物。服务器单独校验、计时和清除，清扫 RPC 有变化，联机两端须同版。排出者以外的玩家在同层两倍半径内降至 55% 移速，重叠减速不叠加，内圈保留阻挡。范围按地面 Portion 计算。

Windows Unity 6000.3.26f1。首轮 PlayMode 136/140，修正餐具遮挡与旧计时预期。最终相关 PlayMode 143/143（112036Z-5d7563），包括 34 项任务准星和执行链路、任务视觉触发器、纸张长度、投掷命中、鼠标清扫、选图位移、主机与离线计时、减速与圈色。已查看站立选图截图。全量 EditMode 140/140（112859Z-3e545b），脚本单测 51/51，仓库检查通过。未做双客户端 LAN 或全图装饰材质逐像素验收。

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/Facility/Item
- NatureCalls/Gameplay/Player
- NatureCalls/Gameplay/Mess
- NatureCalls/Gameplay/PalaceTask
- NatureCalls/Gameplay/UI
- NatureCalls/Gameplay/UI/Lobby
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- 接触后才砸晕，选图可走动，增加拖把扫动和地面粪便减速范围，放慢 Palace 排便并修复任务交互与手记长度。

Human Approval:
- 2026-12-22 用户「投掷物砸晕」第 1–8 项，见 GLOSSARY 同日接触、清扫与侍从手记修订。

## 2026-12-22 大厅与 Palace 交互调整

基于 origin/dev a9f68c4。水面纵排、门上悬盖、进门镜头和跨场景进度使用运行时 UI。Movement.TravelMultiplier 默认 1.3，爬行不变。Palace 打乱现有四个出生点，地图标记按剩余面积缩放。移除 Collapse、FailureReason 和对应结算分支，共享状态只保留阶段和时钟，服务器和客户端须同版。对局中 Esc 开关操作页，联机计时继续。

Unity 6000.3.26f1 PlayMode 首轮 64 通过、3 失败、2 个可选截图用例跳过。更新门上点击投影、步幅预期、操作页和输入测试后，最终定向复测 10/10 通过，含四人模拟房间、离线进门与主机进入 Palace。未做独立双客户端实机验收。

同轮后续调整使用玩家身份色十字准星、物品名和右下角操作说明（后两项已由 2026-12-23 图形化交互提示替换）。地图门缩至原宽度 62%，移动或取消退出选图。两类拖把共用清理校验。Palace 任务目录、场景和生成器同步为 34 项，保留每人五项。Unity API 更新 Palace、Prison；Map2Repair 和 Drain 只保留 legacy 空组件以兼容既有场景，待旧场景迁移后删除。原 PlumbingNetwork、管段数据类与 PlumbingRules 是未接入运行时的 legacy 源文件，待共享源文件清理获准后移除。现有清水供应使用 PlumbingSystem，堵塞使用 Toilet.Blocked 和 AddBlockage。

EditMode 全量 140/140 通过。PlayMode 相关回归初测 104/108 通过，修正旧模型数量、清洁车卸载点和污物测试落点后，定向复测 36/36 通过，包含此前 4 个失败项、W 退出选图和任务拖把清理。

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/GameFlow/PalaceRound
- NatureCalls/Content/Map/Palace
- NatureCalls/Content/Map/MapSelection
- NatureCalls/Gameplay/UI
- NatureCalls/Gameplay/UI/Lobby
- NatureCalls/Gameplay/Player
- NatureCalls/Gameplay/PalaceTask
- NatureCalls/Gameplay/Facility/Toilet
- NatureCalls/Gameplay/Facility/Pipe
- NatureCalls/Gameplay/Facility/Toolbox
- NatureCalls/Gameplay/Incident/Backflow
- NatureCalls/Gameplay/GameFlow/RandomEvent
- NatureCalls/Content/Map/Prison
- NatureCalls/Content/Map/Map2
- NatureCalls/Infrastructure/Input

Removed:
- NatureCalls/Gameplay/GameFlow/PalaceRound/Collapse

Reason:
- 宫殿取消崩坏提前结算，入场随机分配出生点，更新地图门和操作提示，移除排水玩法及任务，保留马桶自身堵塞。

Human Approval:
- 2026-12-22 本次用户「按以下需求统一实现」第 2、5–7、9–11 条，以及后续「删除原来所有排水系统及相关任务」第 1–5 条，见 GLOSSARY 同日修订。
## 太空退出与回房

基于 1ce3003，远程 dev f6f590d。Semantic-Diff: none。离线太空结算与监狱一致，返回可走动的准备房；联机回房使用共用排名摘要并保留房间。PlayMode 112842Z-ae584d 通过 4/4，覆盖离线长按退出、自动返回、联机主机回房与大厅退出。双端和手动按钮待验。

## 2026-12-23 Palace 朝向与灶台接触复查

中央沙龙琴键对准琴凳。宴会厅两把高背椅向厅内，南椅与备餐桌、北椅与 DI-05 回收车留出间距。入口门廊、门厅、浴室和冬日花园共七张长凳调整入座方向。厨房抬高盘架并补足实体碰撞。KI-02 归位和准星放置按整组锅具的偏心碰撞盒贴合灶面，近距离释放先移出炉体，高速投掷使用预测式连续碰撞。

Unity 6000.3.26f1 重新保存场景并复拍。PlayMode 专项 16/16 通过（20261223T054840Z-8bfde3），含座位朝向和间距、准星放置、近距离投掷、8 m/s 下落、低位释放、KI-02 归位和重置、KI-05、DI-03 至 DI-07、WG-01 等。运行时检查可设置 PALACE_PASS=contacts 并运行 PalaceSeatDirections、CookwarePlacement 和 PalaceTask_KI_02。未重跑全量、构建或双进程联机。下方全量结果属于本次复查前版本。

Semantic-Diff: none（仅本次修复，沿用 FurnitureSeat、HandPlacement、KI-02、DI-05，无领域名称增删或任务规则变化）。

## 2026-12-23 Palace 北侧冬日花园

已在 feat/palace-compact 现有工作树重建 Palace。保留十二房间和东西两廊，北侧新增 36 × 7 m 冬日花园，入口双门连接门廊。四个花园入口、16 块地面、28 个开口、小地图和覆盖层已更新。任务池为原有 34 项加 WG-01，每局仍分配五项。花园复用原有安神露、手记和个人结算规则。详见[分区记录及 Semantic Diff](records/palace-garden.md)。

Windows 专项 PlayMode 10 项通过。首轮厨房实走和后续全量回归分别发现工作台挡路与锅具落入炉体的问题，已修正布局和投放边界。最终 Palace PlayMode 140 项全部通过，含 35 项任务。Windows 开发构建、本机双进程 NGO 探针、51 项脚本测试和仓库检查通过。两端以不同顺序浇水并各自结算一次。联机探针使用传送定位和加速结算，异机、Relay、真人对抗与性能仍待验证。

## 2026-12-23 Palace 十二房间改造

基线为 2cc0693，公共分支 dev 26da0dd、main e43122a。分支 feat/palace-compact 保留此前的界面和音频工作。沿用 Palace、PalaceTask、PalaceItem，移除对独立书房、客房和分散后勤区的场景依赖。入口标高、双弧梯、东廊检修夹层和单马桶供水链保留。布局及重建入口见 [Buckingham](Buckingham.md)，任务与道具逐项清单见[迁移基准](records/palace-compact-baseline.md)。

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Content/Map/Palace
- NatureCalls/Gameplay/PalaceTask
- NatureCalls/Gameplay/Facility/Item

Removed:
- none

Reason:
- 将 28 间和 5 廊整合为 12 间和 2 廊，集中补给并重定位操作点。任务数量、条件、道具效果与网络消息不变。

Human Approval:
- 2026-12-23 用户要求“按照你先前生成的地图设计提案”实施并优先保留机制，见 GLOSSARY.md 同日 Palace 紧凑布局修订。

验证见[逐项验收记录](records/palace-compact-results.md)。Palace PlayMode 137/137 通过，随后修正联机外观初始化与普通柜门测试选点，定向补测 8/8 通过。Windows 开发版已通过本机双进程加速对局，未验证跨机 Relay。
## 太空任务小地图

基于 f36eef6，远程刷新超时。Semantic-Diff: none。ObjectiveHud 按四舱地板范围和舱门绘制俯视图，标出朝向、队友、屏蔽舱和任务高差。PlayMode 58/58 通过（124842Z-7a08a6），含四舱三门场景检查。联机颜色和布局待目视。

## 太空漂浮粪便抽吸与定位

基于 35bacc4。Semantic-Diff: changed。用户确认 Space 抽吸装置兼容漂浮粪便，扣除对应面积，仅尿液回收制氧。附着后沿用刷洗。太空定位距离移至小地图下方。PlayMode 57/57 通过（111935Z-43c3cd），双端及布局目视待验。

## 太空状态栏与任务提示

基于 35bacc4。Semantic-Diff: none。太空状态栏移至任务列表下方，左下退出，保留右上定位图。清洁提示按污染物状态区分，AED 提示区分单人练习与队友状态。PlayMode 57/57 通过（110710Z-493b7a），宽屏目视与双端定位待验。

## 太空尿意倒计时与事件计时

基于 35bacc4，dev a9f68c4。Semantic-Diff: none。沿用三图个人面积排名，太空任务失败仍显示个人排名与胜者。尿意满值后由服务器同步剩余整秒。预警判定使用双精度剩余时间，保留四个预警时点测试。macOS Unity 专项 PlayMode 68/68 通过（104914Z-954603）。本轮未做双端实测。
## 2026-12-23 音频实现整理

Semantic-Diff: none

基于 fix/lobby-hud-audio 2cc0693，origin/dev 26da0dd。InteractionAudio 的逐类字典轮询改为通用 Watch，移除 Cue，音效名统一为 Sound。GameAudio 合并冷却与增益表，太空结束判断统一为 Hud.SpaceEnded。不改变触发条件、音量和网络协议。

macOS Unity 6000.3.26f1 EditMode 141/141，筛选 PlayMode 30/30，脚本测试 51/51，仓库检查通过。未验证双客户端和真人听感。

## 2026-12-23 建房返回与三图操作说明

Semantic-Diff: none

基于 feat/lobby-palace-ui 5748aaa，origin/dev 2f0cb49，origin/main e43122a。LobbyController 移除本地角色的一秒缓存，关闭面板时使用当前角色，断开后恢复准备房镜头。宫殿、监狱、太空共用 Hud.ControlsOpen，操作说明覆盖玩家界面，关闭后恢复。保留原有 Esc 取消优先级。

Windows Unity 6000.3.26f1 筛选 PlayMode 8/8 通过，覆盖建房返回、离房两种关闭时序、打断开场过渡与三图操作说明。未验证双客户端及其他平台。

## 2026-12-23 原创配乐与声音反馈

Semantic-Diff: none

任务起点 feat/lobby-palace-ui 5748aaa，已包含 origin/dev 2f0cb49，origin/main e43122a。同步确认 dev 的 Glossary 无新增差异。本次仅增加客户端表现与本地设置，未改术语树、判定或网络协议。沿用 InteractionAudio、SpaceAudio 和 PrisonView，新增 GameAudio，移除脚步及设施的临时合成和逐次创建声源。详见[音频清单与替换方式](AUDIO.md)。

新增 8 条音乐轨与 33 个短音效。F4 调节配乐、音效与静音。Unity 6000.3.26f1 Windows 初轮 EditMode 141/141，最终筛选 PlayMode 16/16（含 F4 按键、本机建房、四场景与音效音量为零时的配乐输出采样），脚本测试 51/51，仓库检查通过。切场空档提示未找到监听器，四个场景就绪日志均有启用的监听器。尚未完成双客户端听感、其他平台或长时间性能验收。

## 2026-12-22 Palace 出生与任务反馈

Semantic-Diff: changed

Playground 从房间地面抽取净空位置。PalaceTaskManager 按本地轮次种子指定花瓶、床和衣柜，保留恒定任务编号及原有家具交互。PalaceTaskStation 按实际补给位置生成短提示。Floristry.fbx 由 scripts/blender/palace_flowers.py 生成。Bowel 每两刻推进一次蠕动，PlayerInput 主动排便基础用时 5 秒。

## 2026-12-22 Palace 任务复用与场景校正

基于 feat/lobby-palace-ui dbf277c，已核对 origin/dev 2f0cb49。沿用 PalaceTask、FurnitureSeat、PlaceableItem、HingedContainer 和 FixtureSwitch。Palace 场景将 28 个固定目标和 6 个可移动目标绑定到原物件，移除 34 个任务 Model 子树。保留任务状态、交互范围、独立消耗品和任务编号。联机时共享设施仍由原交互链处理，客户端不强制复位共享开关或移动共享摆件。

餐厅两把餐椅以场景姿态为归位目标，地毯沿外露边缘放回。食材、餐具和饮品共用原餐厅柜，保留柜锁。门厅、舞厅、冬园盆栽及王座两侧烛台按实际碰撞范围调整。可用 `python scripts/unity.py palace-layout` 通过 Unity API 重新校正，重建任务时也应用同一绑定。

Unity 6000.3.26f1 PlayMode 相关回归 80/80 通过，覆盖 34 项任务、分配、原柜双门、坐卧、桌面物品、场景通行及盆栽与王座间距。脚本单测 51/51，仓库检查通过。未做双客户端联调或逐网格视觉验收。

Semantic-Diff: none

## 2026-12-22 投掷接触、选图与 Palace 任务

基于 feat/lobby-palace-ui dbf277c、dev a9f68c4。投掷检测使用人物胶囊与投掷物碰撞形状。选图时移动可退出并恢复走动。任务视觉模型在运行时绑定触发器，餐具与桌饰分开布置，手记按实测文字高度排版。未改场景文件、预制体或资源 GUID。

本轮调参采用 Palace 基础排便 8 秒，保留效果倍率。拖动清扫累计速度为普通按住 F 的 4 倍，完成时同时清理目标周围 1.5 米内可触及的有效污物。服务器单独校验、计时和清除，清扫 RPC 有变化，联机两端须同版。排出者以外的玩家在同层两倍半径内降至 55% 移速，重叠减速不叠加，内圈保留阻挡。范围按地面 Portion 计算。

Windows Unity 6000.3.26f1。首轮 PlayMode 136/140，修正餐具遮挡与旧计时预期。最终相关 PlayMode 143/143（112036Z-5d7563），包括 34 项任务准星和执行链路、任务视觉触发器、纸张长度、投掷命中、鼠标清扫、选图位移、主机与离线计时、减速与圈色。已查看站立选图截图。全量 EditMode 140/140（112859Z-3e545b），脚本单测 51/51，仓库检查通过。未做双客户端 LAN 或全图装饰材质逐像素验收。

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/Facility/Item
- NatureCalls/Gameplay/Player
- NatureCalls/Gameplay/Mess
- NatureCalls/Gameplay/PalaceTask
- NatureCalls/Gameplay/UI
- NatureCalls/Gameplay/UI/Lobby
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- 接触后才砸晕，选图可走动，增加拖把扫动和地面粪便减速范围，放慢 Palace 排便并修复任务交互与手记长度。

Human Approval:
- 2026-12-22 用户「投掷物砸晕」第 1–8 项，见 GLOSSARY 同日接触、清扫与侍从手记修订。

## 2026-12-22 大厅与 Palace 交互调整

基于 origin/dev a9f68c4。水面纵排、门上悬盖、进门镜头和跨场景进度使用运行时 UI。Movement.TravelMultiplier 默认 1.3，爬行不变。Palace 打乱现有四个出生点，地图标记按剩余面积缩放。移除 Collapse、FailureReason 和对应结算分支，共享状态只保留阶段和时钟，服务器和客户端须同版。对局中 Esc 开关操作页，联机计时继续。

Unity 6000.3.26f1 PlayMode 首轮 64 通过、3 失败、2 个可选截图用例跳过。更新门上点击投影、步幅预期、操作页和输入测试后，最终定向复测 10/10 通过，含四人模拟房间、离线进门与主机进入 Palace。未做独立双客户端实机验收。

同轮后续调整使用玩家身份色十字准星、物品名和右下角操作说明。地图门缩至原宽度 62%，移动或取消退出选图。两类拖把共用清理校验。Palace 任务目录、场景和生成器同步为 34 项，保留每人五项。Unity API 更新 Palace、Prison；Map2Repair 和 Drain 只保留 legacy 空组件以兼容既有场景，待旧场景迁移后删除。原 PlumbingNetwork、管段数据类与 PlumbingRules 是未接入运行时的 legacy 源文件，待共享源文件清理获准后移除。现有清水供应使用 PlumbingSystem，堵塞使用 Toilet.Blocked 和 AddBlockage。

EditMode 全量 140/140 通过。PlayMode 相关回归初测 104/108 通过，修正旧模型数量、清洁车卸载点和污物测试落点后，定向复测 36/36 通过，包含此前 4 个失败项、W 退出选图和任务拖把清理。

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/GameFlow/PalaceRound
- NatureCalls/Content/Map/Palace
- NatureCalls/Content/Map/MapSelection
- NatureCalls/Gameplay/UI
- NatureCalls/Gameplay/UI/Lobby
- NatureCalls/Gameplay/Player
- NatureCalls/Gameplay/PalaceTask
- NatureCalls/Gameplay/Facility/Toilet
- NatureCalls/Gameplay/Facility/Pipe
- NatureCalls/Gameplay/Facility/Toolbox
- NatureCalls/Gameplay/Incident/Backflow
- NatureCalls/Gameplay/GameFlow/RandomEvent
- NatureCalls/Content/Map/Prison
- NatureCalls/Content/Map/Map2
- NatureCalls/Infrastructure/Input

Removed:
- NatureCalls/Gameplay/GameFlow/PalaceRound/Collapse

Reason:
- 宫殿取消崩坏提前结算，入场随机分配出生点，更新地图门和操作提示，移除排水玩法及任务，保留马桶自身堵塞。

Human Approval:
- 2026-12-22 本次用户「按以下需求统一实现」第 2、5–7、9–11 条，以及后续「删除原来所有排水系统及相关任务」第 1–5 条，见 GLOSSARY 同日修订。

## 2026-12-22 太空个人排名与共用操作整合（#77）

基于 dev a9f68c4 与太空分支 41fe905。用户确认太空按个人剩余粪便面积排名，任务失败仍排名，同面积并列。保留 Ctrl 下降、Shift 憋便、F 维修、Esc 取消投掷和 Enter 回房。刷洗请求由服务器核对激活手。Semantic-Diff: changed，见 GLOSSARY 的 GameFlow 和 Space。

Windows Unity 6000.3.26f1 专项 PlayMode 首轮 64/67。两处胶囊测试在排尿后先提裤再验证排便限制，预警场景测试避开浮点取整并单独检查四个精确触发时点。复跑 Space、HandFreedomTests、PortionTests、ActiveHandTests 共 68/68 通过，全量 EditMode 146/146 通过。脚本单测 51/51 通过。未跑新版双端 LAN、构建或 macOS Unity。

## 2026-12-22 PR #80 同步 dev

在 f3a335b 上合入 dev 0543d0b。沿用 CameraZoom、AdjustCameraZoom 和 PalaceTaskStation.Arrange，移除 PalaceZoom、AdjustPalaceZoom 和 ApplyModels 的旧调用。任务手记按空手 E、持工具 F 提示。厨房工具按实际支撑面复位，浴缸状态层随模型移动。大厅地图门沿用[后续确认记录](records/lobby-2026-12-22.md)中的短按选图、长按出发。Semantic-Diff: changed，见 #80。

Windows Unity 6000.3.26f1 EditMode 146/146。PlayMode 首轮 ActiveHandTests、DressingRoomTests、PalaceInteractionRegressionTests 和 PalaceTaskTests 共 107/115 通过。修复后复跑八项失败用例及工具落地回归，9/9 通过。未重新运行全组、macOS Unity 或独立多客户端联测。

## 2026-12-22 Palace 交互提示

[Palace 拾取回归及 Semantic Diff](records/palace-pickup-2026-12-22.md)。短按 E 优先拾取支撑面上的物品，准星下显示物品、接收手和自动切换，双手已满时取消拾取高亮。门前物品按射线顺序处理，任务站保留长按。修复开柜动画挡住工具及任务工具释放位置问题。Unity PlayMode 专项 79/79，含选图和 37 项任务。此前 4 项旧鼠标手部测试失败另列，未跑双客户端。

## 2026-12-22 水面大厅与两次准备

[大厅验收及 Semantic Diff](records/lobby-2026-12-22.md)。初始隔间恢复水面首页，保留创建、加入和单人离线测试。单人本地与 2–4 人联机均经房间准备、开门、镜前确认、短按选图及长按开门。分配和换色禁止占用他人颜色，镜旁提供矮、中、高按钮和准备灯，滚轮沿用 Palace 缩放。选图界面仅显示白金汉宫、监狱和太空，其他场景保留供回归。沿用 Palace 黏土材质与管线，调整灯光与面板层级。

Unity 6000.3.26f1 大厅 EditMode 25/25，镜前及把手修改后 PlayMode 专项 6/6。四成员用例使用单进程测试成员，未验证四客户端、远程部署或持续帧率。

## 2026-12-21 宫殿、监狱与太空统一操作

基于 dev 19b3de5，main e43122a。三图常规时长共用 RoundClock.MapSeconds（600 秒）。保留宫殿崩坏、监狱警戒与逃脱、太空团队生存规则。地面空格跳跃，太空空格上升、Ctrl 下降。滚轮缩放、Tab 换手、E 拾放或投掷、F 使用工具。主动排便先检查脱裤完成，失禁沿用原判定。

任务沿用各图进度与胜负规则，J、数字、L 共用。宫殿保留手记与面积地图，监狱和太空显示相对位置。结算可按 Enter 或点击回房。清洁差异暂留。Semantic-Diff: changed，见 GLOSSARY 同日修订。Windows Unity 6000.3.26f1 EditMode 145 项通过。三图 PlayMode 132/133，唯一失败为目录测试误用场景清理逻辑。隔离后目录和相机复测 5/5。联机双端与画面验收步骤见 [TESTING](TESTING.md)。

## 2026-12-20 Palace 小地图面积与计时

基于 dev 84729a4。小地图按原排出者身份色显示 Footprint 网格，随移动、倒灌和清理更新。计时使用开局后的缩放游戏时间，联机按已过的整十分之一秒同步。保留崩坏 100% 提前结算和手动回房。Semantic-Diff: none

Windows Unity 6000.3.26f1 定向 PlayMode 8/8，脚本测试 51/51。2026-12-21 按 12 月 18 日手部操作简化修订更新监狱步态测试，三档难度均验证计步、平衡和摔倒状态，完整 EditMode 143/143。移除误跟踪的本地工作树引用，修复文档与历史快照链接。未验证 macOS 和 LAN 双端。

## 2026-12-20 Palace 道具与任务重置

`feat/palace-items` 在当前交互修复上接入六个 Blender 实体、柜锁与双次数钥匙、限时倍率、任务奖励及状态显示，复用既有疏通和眩晕。修复任务模型替换时状态层被隐藏和错位，单项重置限定关联对象。Windows Unity 6000.3.26f1 定向 PlayMode 26/26。另测坐姿取纸仍在既有第 897 行失败。本轮未测双端或真人平衡。详见[配置、日志、试玩与 Semantic Diff](records/palace-items-2026-12-20.md)。

## 2026-12-19 Palace 交互、任务指引、摆放与眩晕修复

修复分支 `fix/palace-interaction-controls` 从 `dev`/`origin/dev` `84729a4` 切出。修复下蹲 E 提示与操作、打开柜门后的关门/取物、任务下一步可执行提示和 Canvas 标记映射、厨房与柜顶花器贴合，并新增受击眩晕、恢复反馈和开门/拿取/放置/投掷手部姿态区分。沿用现有交互、任务、`Avatar`、`PlayerAppearance` 和 `Movement`，没有换模型或新建动画系统。新增 PlayMode 7/7、Windows 双进程本地 NGO 双向眩晕同步通过；完整 PlayMode 的余下 8 项失败在未修改 HEAD 上同样存在。详见[本次记录](records/palace-interaction-stun-2026-12-19.md)。

追加修复：投出物本身一直存在，遮挡来自本机第一人称投掷手臂过大；已将本机手臂限制为紧凑位移，第三人称/远端保留完整姿态，新增真实长按 E 投掷后渲染/落点可见断言，专项 PlayMode 8/8 通过。

Semantic-Diff: changed。用户本轮明确要求新增人物被物体砸晕与分动作肢体反馈；未改写 GLOSSARY 权威树，合回 dev 前仍需 Review 与语义审批。

## 2026-12-19 Palace 探索式收纳与任务手记

[物品盘点与逐项结果](records/palace-task-coverage.md#地点提示走查)。沿用 PalaceTask 和原任务步骤，仅显示本地五项相关陈设。复用马桶、水槽、镜子、浴缸、床、衣柜、水桶、扳手、疏通器、拖把、锅具与席面餐具。消耗品保留独立库存，没有新增场景物件。任务手记按 37 项任务分成 114 个子目标，J 或标题收放，数字或任务名查阅，L 手动定位。步骤划线不新增完成事件。

Unity 自带 Roslyn 编译五个程序集通过。独立 C# 模拟与备件复测各 37/37。Blender 复测已检查的工具与邻近家具，未发现检测范围内的网格相交。Unity 脚本在创建 Artifacts/unity.lock 时被拒绝，未运行引擎、真实输入或联机测试。远程 fetch 被拒，沿用本地 dev b0f0cc9 和 main e43122a。

Semantic-Diff: changed。按用户要求修订 PalaceTask 物品复用、探索提示与分项展示，沿用原名称和最终验收条件。

## 2026-12-19 Palace 任务模型、手动定位和滚轮缩放

沿用 PalaceTask、PalaceTaskStation 和 CameraController。用 Blender 4.5 执行 `scripts/blender/palace_tasks.py`，从既有宫殿模型和任务体积生成 `Assets/Resources/PalaceTaskModels.fbx`。115 个网格对应 91 种对象或工具、23 个状态和一个支架。加载时替换 123 个任务对象的显示网格，复用场景材质，调整 39 件工具的起点与复位点。未改场景文件或替换已有触发器。下方旧版隐藏床铺、衣柜与自动显示五个标记的说明已由本节取代。

数字键 1–5 选中，L 开关定位，同一数字或 Backspace 取消。滚轮缩放，Tab 换手，保留普通行走的角色转向。详见[操作](design/character-controls.md)与[覆盖表](records/palace-task-coverage.md#地点提示走查)。

Blender 回读、预览渲染和任务主体网格相交检查通过。Unity 自带 Roslyn 五个程序集编译通过。独立 C# 走查使用修正后的坐标，普通及双手占用两轮各 37/37 通过。独立输入模拟检查选中、取消、重选、完成、两份本地状态隔离、转向、缩放范围与换手。模拟不涉及真实输入设备、Unity 导入器、物理引擎、墙体或网络。项目锁检查被系统拒绝，未启动 Unity，未执行 PlayMode、EditMode 和双客户端测试。远程 fetch 受限，沿用本地 dev b0f0cc9 和 main e43122a。

Semantic-Diff: changed。按本次用户要求调整 PalaceTask 定位入口及 Palace 的滚轮、俯仰行为，未增加任务类型或变更完成条件。

### 2026-12-21 Palace 任务真实模型与交互（#75）

保留真实模型和 E 拾放、Tab 换手。修复工具从柜面释放时的刚体位置和镜头变化后的定位投影。Windows Unity 6000.3.26f1 [定向 PlayMode](TESTING.md#palace-任务模型与交互) 63/63，覆盖全部 37 项任务，未测 LAN 与 macOS Unity。

84f2a38 的 [PR 三平台仓库检查](https://github.com/HPZ07-end/NatureCalls/actions/runs/50792809210) 通过。原 PR 说明仍声明禁用 E 的旧方案，按已确认的交互更新后，[语义检查](https://github.com/HPZ07-end/NatureCalls/actions/runs/50792810433) 通过。Semantic-Diff: none

## 2026-12-18 Palace 地点提示

[逐项走查](records/palace-task-coverage.md#地点提示走查)覆盖 37 项轮换任务。当局五项目标复用 HUD 投影，显示距离、方向和下一操作，完成后收起。截图中的 BE-01 与 BE-02 是内置 Cube 网格，运行时仅隐藏床铺、衣柜、对应底座和床铺平整度覆盖层的立方体渲染。保留判定、衣物和场景引用。旧固定编号改为动态提示。

独立 C# 场景坐标模拟 37/37，双手已满、物品顺序反转及延迟等待复测 37/37。Unity 自带 Roslyn 五个程序集编译通过。系统拒绝锁检查，Unity 画面、物理、PlayMode、EditMode 和联机回归未执行。Semantic-Diff: none，复用 PalaceTask，未变更任务条件、分配或操作。

## 2026-12-18 Palace 任务交互核查

[37 项覆盖表与操作顺序](records/palace-task-coverage.md)。在已有双手改动上修复任务长按与投掷冲突、空手判定、重复开关、注水超限、搬放碰撞与跨局耗材复原。专用工具和搬放物随本地任务处理，不参与公共物品快照。沿用 PalaceTask、PalaceTaskTool 和 PalaceTaskMovable，未新增或移除领域名称。

本地 HEAD、origin/dev 和语义同步记录均为 b0f0cc9，origin/main 为 e43122a。远程 fetch 被拒绝，已核对工作区 Glossary 修订。Unity 6000.3.26f1 自带 Roslyn 按已有 Bee 参数编译 Core、Runtime、Editor、PlayMode、EditMode 成功。场景静态检查覆盖 123 个任务组件，数据模拟覆盖 206 次动作、6 次目标位姿和 2 次等待，满足 148 条条件。Unity 锁持有者检查受限，未启动 Editor，未运行 PlayMode、EditMode、双端回归或真人逐项验收。Semantic-Diff: none，沿用每局独立五项任务和既有验收条件。

## 2026-12-18 手部操作简化

用户批准移除放置预览、鼠标手部控制与步态失衡摔倒。E 和设施准星交互保留，鼠标双键滑动继续穿脱裤。物品释放进入已有重力与服务器物理模拟。已保留先前双槽改动。定向验证进行中，见 [手部操作简化修订](../GLOSSARY.md#2026-12-18-手部操作简化修订)。

## 2026-12-18 激活手与双手容量

分支 `feat/hand-active-e`，HEAD 与 origin/dev 均为 `b0f0cc9`，origin/main 为 `e43122a`。用户确认每手一件，E 与鼠标共用容量。已更新 GLOSSARY、激活手和工具箱请求、投掷预测与服务器物理、放置复核、提示和反馈。定向 PlayMode 26 通过、1 Relay 忽略。最终全量 PlayMode 312 通过、3 忽略，EditMode 140/140 通过，均无失败。独立客户端联机与真人键鼠未验收。Semantic-Diff: changed，见[记录](records/hand-active-e.md)。

## 2026-12-17 角色色板与换装镜

基于 dev aa3f3b1、main e43122a。Semantic-Diff: none。ClayImport 将 Blender 线性颜色编码为 sRGB，已有 35 色通过 Unity API 迁移，保留 GUID。客户端构建检查 Clay 的主贴图。换装镜增加局部补光，未启用 Clothing 的地图保留原模型裤腿。服装目录、房间身份色、HUD 和全局色彩空间保持原值。

Windows Unity 6000.3.26f1。PlayMode 035407Z-55c743 通过 49/49，补光后复测 035744Z-301f9b 通过 8/8。EditMode 035919Z-3f3f9d 通过 15/15。Windows 包 035831Z-50abe5 与修复前 035102Z-60ac27 各采集 48 张角色图，四场景、三体型、四种主色。新版与编辑器角色前景逐通道平均绝对差按换装间、宫殿、监狱、太空分别约为 0.52、0.56、0.50、3.08（0–255）。监狱 Swift 蓝色样本略暗，太空浮动姿态有偏移。双客户端 localhost 035931Z-691464 通过，双方身份色索引互为 0/1。未运行 macOS，未部署。

## 2026-12-17 监狱取纸与起身

基于 dev aa3f3b1，main e43122a，Semantic-Diff: none。按用户要求保留鼠标操作，无新增快捷键。排便结束后，坐稳且未擦净的玩家右手未选中其他物体时可选本座卷纸，沿用拾取校验和同步。空手短点空白起身，监狱 HUD 显示双手操作与阻挡状态。入座清除俯视镜头残留，日光灯不再随机骤暗。

PlayMode 20261217T035515Z-352f72，PrisonGameplayTests 17/17 通过。四个牢房马桶、三个蹲坑检查入座时身体层遮挡和退出路径。牢房用模拟键鼠验证两次 C、脱裤、入桶、取纸、按住擦净、空手起身和提裤，测试预置位置并推进便意。Mac 20261217T035621Z-e83ceb 构建通过，未验证多人联机或 Windows 实机。

## 2026-12-17 监狱操作、步速与自动入桶

基于 f97c35f，公共 dev 5151f72、main e43122a。Semantic-Diff: changed。应弈劼要求加快监狱移动、补齐操作并取消排便瞄准。PrisonSettings.WalkSpeedScale 暂取 1.2，其他地图与爬行不变。监狱和太空缺少预制退出按钮时复用 MatchExit。监狱增加双手提示和脱裤、坐下、排便反馈。TickLanding 取代 TickAim，移除 BowelAccuracy 和漂移修正。成功占用马桶后直接入桶，地面随身体移动，保留原 RPC 布局。

PlayMode 20261217T022939Z-baa7c7 通过 8 项。额外污桶测试通过，首次 Q 模拟未读到按键，改为手动更新测试设备后 20261217T023153Z-ec7f35 验证按住 Q 回准备房及双手脱裤通过。Mac 20261217T023217Z-4382af 构建成功，未部署，未验证联机或太空实机。

## 2026-12-17 Windows 准备房和宫殿灯光

基于 `codex/bowel-transit` 41ed40f，复核 dev 5151f72 与 main e43122a。Unity 6000.3.26f1 的场景依赖收集已包含 PalacePipeline，但仅在运行时切换仍会遗漏 Forward+ 灯光变体。通过 Unity API 复制 Ultra 为 Palace 画质档，显式引用 PalacePipeline，保留 Standalone 默认 Ultra、原有材质、灯光、曝光和色彩空间。构建检查新增目标平台画质管线校验。Semantic-Diff: none。

Windows 开发包 `20261217T022348Z-073f72` 构建成功，EditMode 140/140 通过。对照 `Artifacts/LightCompare` 下相同出生机位的 1280×720 离屏图像，中心区域 x=[220,1060)、y=[90,610) 的 8 位 RGB 加权均值（0.2126、0.7152、0.0722）在准备房由 117.35 恢复到 196.62，宫殿由 76.91 恢复到 109.66，均与编辑器一致。监狱和太空原有亮度保持不变。DX11、DX12 都已检查，未验证其他系统。

## 2026-12-17 大厅、宫殿和监狱实机回归

基于 `codex/bowel-transit` 4a69b45，复核 dev 5151f72、main e43122a。Semantic-Diff: none。沿用隔间面板、马桶水面菜单、任务工具、任务台和房间流程，未改任务条件、排名、回合时长或网络消息结构。

- 隔间面板按视点计算交互距离，标牌限当前隔间。水面建房时保持水面相机，关闭后把房间菜单恢复到屏幕，按当前玩家恢复输入。屏幕菜单区分普通建房与课程服务器建房。
- 俯视相机沿视点到目标位置检测墙面和近裁面，受阻时收近并向下看，离开墙面后恢复。宫殿 74 件工具按模型落地，43 个固定任务物件加底座，额外的拖把和水桶贴地。两图 8 个独立纸架不随拾取移动。修正投掷工具的碰撞、低帧率手臂回落和水箱盖材质。
- 宫殿增量更新只应用对应设施字段，全量快照保持有序重放。原来一次集中故障更新会反复刷新整图。旧包高负载双端结算记录相差 35.72 秒并发生回房超时。新版两次相差 0.13 和 0.21 秒，均回房成功。这是本机测试记录之差，受负载影响。
- Windows Development Build `20261216T204720Z-72ac7b` 成功。Unity EditMode 140/140、选定 PlayMode 163/163（205159Z-db5bd8）、Python 51/51 通过。早期多开并发时有离线计时、走入隔间和蓄力冲水三项失败，最终版单独运行整组通过。该包本机双客户端宫殿两局、监狱两局、太空一局均通过，截图见 `Artifacts/tour-20261217055015`。课程服务器双端 204835Z-6191ef（宫殿）与 204835Z-ac08fd（监狱）均验证建房、加入、准备、选图、进入、双人排名、回房、退出和空房回收。使用同机独立进程和诊断接口，未部署公共服务器，未验收跨设备真人对局。

## 2026-12-17 桌面窗口与隔间大厅

在 `codex/bowel-transit` 的 4a69b45 上启用桌面窗口缩放，修正大厅根画布的屏幕坐标。镜子和水面仍使用各自的世界空间画布。Unity PlayMode 4/4 通过，覆盖隔间菜单离线、创建、加入三处鼠标命中，水面建房与加入页，以及镜子菜单。Windows 开发包确认窗口具有缩放与最大化样式，实测调整到 1250×800，准备房离屏渲染未报 SSAO 错误。未验证公网联机、macOS 或 Linux 客户端。构建脚本单测 25/25 通过，本次 Windows 构建自动清理上一版。Semantic-Diff: none。

## 2026-12-17 Windows 启动时的 SSAO 资源裁剪

在 `codex/bowel-transit` 的 4a69b45 上修复。启用 URP 对构建场景引用管线的收集，保留未使用变体裁剪。新增客户端构建前检查，比较已启用场景依赖与 Unity 为目标平台收集的管线。Unity 6000.3.26f1 Windows Development Build 成功，构建日志列出 PlaygroundPipeline、PalacePipeline 和 SSAO 着色器。用同一组 Player 离屏截图参数对照，旧包 DressingRoom、Palace 分别出现 1、588 次 SSAO 资源缺失，新包均为 0 次。未验证其他平台。Semantic-Diff: none。

## 2026-12-17 课程服务器部署与公网联机

课程服务器已从 `93a1aef` 更新到 `codex/bowel-transit` 的 `4a69b45`（发布目录 `4a69b45-20261216T190142Z-a15b39`）。Unity 6000.3.26f1 Linux Dedicated Server 构建和 macOS Player 目标恢复通过。常驻 UDP 8000 和两个新建动态房间的进程均指向新版本。broker 重启后首次连接失败，重试成功，Mac 和 Windows 均可访问 TCP 8100 的健康接口。

同一台 Mac 上两个开发版客户端通过公网三位房间号联机。默认探针选择目录索引 0（Playground，当前大厅不开放），两端进房后等待选图超时。两个客户端显式传入 `-probe-map 6`（Palace）和 `-probe-confirm-map` 后，建房、加入、两人进图、互相可见和外观检查均通过。未验证 Windows 游戏客户端、完整对局及空房回收。部署与成功探针记录分别在 `Artifacts/20261216T190330Z-deploy-server/` 和 `Artifacts/4a69b45-room-6b3985/`。

本次部署记录的 Semantic-Diff 为 none。下方整合记录的验证范围截至本次部署前。

## 2026-12-17 肠道外观调整

Semantic-Diff: changed。按应弈劼反馈，IntestineGauge 改为紧密盘叠的粉色黏土，移除环纹和身份色内芯。带暖褐的豆沙粉鼓包显示占用，归属色仍见于便意色点和实际排出物。分段、推进和大厅选图边框保持原样。监狱 PlayMode 固定状态截图通过（20261217T020832Z-d9aaeb），Mac 构建 20261217T020901Z-e008ca 通过。随后仅微调鼓包颜色（Semantic-Diff: none），监狱截图测试 20261217T021024Z-613a6f 与 Mac 构建 20261217T021052Z-e5083e 通过。

## 2026-12-17 监狱优先的地图界面与归属色

基于本地 7e733c8、dev 5151f72、main e43122a。Semantic-Diff: changed。按应弈劼要求，以贴近肠道的收缩弧光替换蠕动文字，剧烈腹痛单独放在上方中央。IntestineGauge 保留分段模拟和阈值。LobbyPalette 统一肠道色点、下落、桶内、地面、倒灌与联机排名姓名的身份色。未更改面积、胜负、移动和交互。桶内颜色需新版服务端，详见[排便记录](records/toileting-2026-12-16.md)。

HudTheme 管理共用界面与地图选项。监狱使用钢灰铆钉和橙色警戒条，宫殿酒红黄铜，画廊靛紫粉金，Map1 蓝瓷、Map2 绿锈、Map3 黄褐，布局原型蓝绿、Playground 青瓷、准备房青铜。太空专属界面暂缓。

PlayMode 6/6（20261216T200740Z-684f6b），含监狱固定状态截图、PortionTests、准备房进 Palace 和 Palace 开局。随后补水路冲水清色、联机排名姓名颜色、水花字幕和宫殿小地图避让，最终 macOS arm64 构建 20261216T200909Z-5d0675 通过。未做全图视觉验收、双端复测或部署。

## 2026-12-17 监狱与分段排便整合

基于 dev 5151f72 和 main e43122a，恢复排便分支及其未提交的共用操作适配。监狱牙刷与拖把车使用同一份粪便归属、干燥和清洁完成事件。干透后不能踢进地漏，踢动时保留原主和落地时间。保留 #73 侍从任务和 #72 太空制氧及救援。只有太空按团队生存结算，其他地图按剩余面积排名。

EditMode 140/140。监狱双进程 LAN 通过挖墙、碎石、点名与回房。随后增加清洁适配，PrisonGameplayTests、PortionTests 和两项 Palace 结算测试合计 18/18。最终 Mac 版重新验证监狱双端成功，两端均记录墙体 5 次、碎石 1 份、警戒 70 并回房。太空双端通过排便、制氧和维修，陨石 impact 断言失败。为隔离加速后的强排影响，测试在清理完后暂停需求模拟，复测按监狱优先安排中止，尚未确认原因。未部署服务器。

Semantic-Diff: changed。应弈劼确认太空团队胜负例外，其余沿用[跨地图排便规则](records/toileting-2026-12-16.md)。

## 2026-12-16 合入共用操作与太空例外

排便分支同步 `origin/dev def0bf0`（#69、#70、#71），`origin/main e43122a`。沿用 hpz 的 InputReader、GaitControls、HandsController、换装与大厅流程。地面使用 WASD 连续移动和自动交替步态，左右手可同时操作。右侧分段肠道和个人面积结算保留。太空地图按用户确认保留小便、回收和制氧，单独维护尿量，使用共用肠道推进排便。未引入 #72。

## 2026-12-17 Palace 普通客户端任务初始化（#73）

基线 dev 58df93f、main e43122a、PR 10ae6d6。普通客户端收到首个开局阶段切换时调用 PalaceTaskManager.BeginNewRound。重复设施状态不会重抽，各端只记录自己的任务。保留新版四项 PalaceRound 布局，要求同版客户端与服务器。

macOS Palace PlayMode 91/91、脚本单测 48/48、仓库检查通过。双进程 LAN 在两端核对玩家归属、五项任务和重复同步后的 UI 行内容，见 Artifacts/20261216T181203Z-0d6273-multiplayer。未部署或验证课程专服。Semantic-Diff: changed（沿用 #73 已批准的 PalaceTask 与 PalaceRound 规则）。

## 2026-12-17 Palace 观展人清理与五项随机任务 HUD（分支 feat/palace-tasks）

删除 Palace 观展人：移除 `Assets/Modules/Watch/Observer.cs`、`ObserverEye` 材质/着色器、`PalaceRound` 观察者调度/怀疑值/巨眼透明度/访问计数、`PalaceRoundView` 巨眼与左上角旧状态条、`InteractionAudio` 观展人/低语音效。`PalaceRound` 共享条目缩减为 4 项（Phase、Elapsed、Collapse、FailureReason），保留十分钟计时、维修磨损与崩坏失败。移除 `PalaceTaskBoard` 及场景旧任务板。

任务系统改为每位玩家每局随机五项（不放回、可注入种子），`PalaceTaskAssignment` 以 `PlayerId` 归属；`PalaceTaskManager` 同时追踪五项并按原 `Conditions` 自动验收，完成事件每项一次；`PalaceTaskView` 改为左上角五项任务栏（手写字体、空心复选框、打勾与从左到右划线动画，Runtime 持久化且动画只播放一次）。未接入多人联机同步。

验证：`palace-tasks` 生成通过；`PalaceTask` 过滤 PlayMode 44/44、`Palace` 过滤 90/90、EditMode 130/130 通过。PlayMode 全量 296/299 通过、0 失败、3 忽略（`Artifacts/20261216T171825Z-52f91f-test-playmode`）。说明见 `PALACE_TASK_IMPLEMENTATION_REPORT.md` 顶部改造章节。Semantic-Diff: changed（移除 Palace Observer/Suspicion 相关实现并改为每玩家五项任务，集成时已同步 Glossary 及运行文档）。

## 2026-12-17 白金汉宫 37 项侍从任务（分支 feat/palace-tasks）

从远程最新 `origin/dev` `58df93f` 创建分支 `feat/palace-tasks`。在 Palace 场景新增可复用任务配置、状态对象、物品工具、可搬运物体、任务板与任务 HUD，按用户提供的《白金汉宫侍从任务系统设计与实现规格.md》实现 BA-01～BA-10、KI-01～KI-07、DI-01～DI-07、BE-01～BE-06、HA-01～HA-07 共 37 项，按最终物品状态组合验收，不含奖励、Bonus、积分或结算。

PalaceTaskTests 39/39（37 项各覆盖正常完成、未完成、错误操作、重置、重复触发，另含定义绑定与 BA-01 现有输入链路）、Palace 回归过滤 87/87、EditMode 130/130 通过。PlayMode 全量 293/296 通过、0 失败、3 忽略（`Artifacts/20261216T163722Z-aa22bb-test-playmode`）。详细记录见 `PALACE_TASK_IMPLEMENTATION_REPORT.md`。未接入多人任务状态同步，未做真人 37 项完整手部操作与正式美术验收。Semantic-Diff: changed（新增任务语义与 Palace 场景任务站点；未改 Glossary）。

## 2026-12-17 太空联机整合（[#72](https://github.com/HPZ07-end/NatureCalls/pull/72)）

基线为 dev def0bf0、main e43122a、太空分支 e11e2e0。应弈劼已审阅并批准太空合作规则，冲突按 dev 大厅处理。沿用 Space 规则资源的 GUID 和「太空」中文名，注册入口统一为 SpaceLobbyIntegration.Register。全员会合准备后手动选图并长按门把手确认，随机池跳过太空。正式联机 600 秒，离线保留练习模式。

EditMode 130/130、相关 PlayMode 55/55、脚本单测 48/48 通过。飞行测试改用 0.6 秒采样，避免只检查四帧。双端测试由房主等待地图门解锁，客户端直接等待进图。macOS 开发版同机双进程 LAN 通过，覆盖制氧、维修、灾难、AED、78 秒缩短局胜利和两人留房返回。未部署课程服务器，跨设备、四人和完整十分钟真人局待验收。

Semantic-Diff: changed。新增 Space，更新 MapSelection、Facility、Incident、UI、Input、Network，详见 PR 审批记录。

### 太空地图早期开发记录

太空 AED 复苏监护。服务端确认后约 4.2 秒渐进扫描、分项读数、轻颤与本地心跳呼吸音，成功后手动退出。Mac 构建与同机双端 space 通过，覆盖稳定状态、按钮退出和结算返回。Esc、画面与听感待人工验收。HEAD 0ac08fd、dev 93a1aef、main e43122a。Semantic-Diff: none（表现）。

太空 AED 第一阶段。新增动态模拟心电图、恢复读数、编号高亮和三种本地电极片音效。Mac 构建、同机双端 space 通过，覆盖错放、连接、等待确认与复活。未人工验收画面及听感。HEAD 0ac08fd、dev 93a1aef、main e43122a，Glossary 未变化。Semantic-Diff: none（表现）。

太空门和工具放下音效。胶囊与应急舱、工具柜与 AED 柜按开关状态在门边播放。切舱和成功放下只在操作者端播放。PlayMode 37/37，补测 SpaceShelterTests 7/7（含六向切舱），Mac 开发版与同机双端 space 通过。未人工试听或跨机测试。HEAD 0ac08fd、dev 93a1aef、main e43122a，Glossary 未变化。Semantic-Diff: none（声音反馈）。

太空工具音画反馈。维修四角锤击与火花、吸取气流与液体音、制氧气泡与进度灯、抓握与拾取提示、扶手和工具蓄力声。PlayMode 37/37、Mac 开发版和同机双进程 space 通过。双端验证制氧动画启停及维修敲击触发，真人听感与画面待验。HEAD 0ac08fd、dev 93a1aef、main e43122a，Glossary 未变化。Semantic-Diff: none（音画表现）。

太空灾难特效。四舱顶部警报灯、辐射边缘干扰、撞击震动和火花、破洞气流与屏蔽舱安全灯根据现有事件和本地保护状态呈现。PlayMode 29/29，Mac 开发版和同机双进程 space 通过，覆盖预警、开关门、保护差异、撞击、气流启停、救援、结算和返回。未人工验收画面与听感，未测跨机及课程服务器。HEAD 0ac08fd、dev 93a1aef、main e43122a，Glossary 未变化。Semantic-Diff: none（音画表现）。

太空喷气反馈。仅本地实际推进时播放合成喷气声并轻微扰动第一人称镜头，未改移动和交互射线。PlayMode 13/13，覆盖上下推进音量、镜头目标与停止回稳。真人听感和双端体验待验。远程获取超时，HEAD 0ac08fd、缓存 dev 93a1aef、main e43122a。Semantic-Diff: none（音画表现）。

太空音效第一批。保留 StationHum.mp3，七段合成音效由太空客户端根据现有状态播放。PlayMode 26/26，验证导入、阶段切换和漏气定位。未验证真人听感、双端声音或发布构建。远程同步超时，本地 HEAD 0ac08fd、dev 93a1aef、main e43122a。Semantic-Diff: none（仅音频表现）。

2026-12-15 太空团队结算（Proposed Change）。空气耗尽、全员倒地立即失败，超时时仍有人倒地失败，否则全员获胜。任务报告显示 8 秒后返回准备房。PlayMode 33/33、Mac 开发版和双进程 space 通过。覆盖胜负边界、离线单人倒地、双端救援后胜利和留房返回。未实测完整十分钟、双端失败、跨机或课程服务器。HEAD 33e6aba，dev 93a1aef，main e43122a，Glossary 未变化。Semantic-Diff: changed（太空结算规则待团队确认）。

2026-12-15 太空集体事件自动调度（Proposed Change）。离线及联机服务器共用时间表，暂定开局后 90、390、510 秒辐射，240 秒陨石，自动预警间隔至少 60 秒。保留手动测试。PlayMode 23/23、Mac 开发版和双进程 space 通过。离线加速验证四个时点，局域网模拟时间验证前两个时点和后续维修、救援及返回。未实测完整十分钟、跨机或课程服务器。HEAD 33e6aba，dev 93a1aef，main e43122a，Glossary 未变化。Semantic-Diff: changed（自动事件时间表待团队确认）。

2026-12-15 太空 AED 救援（Proposed Change）。客户端完成两片拖放并点击「确认电击」，服务器检查对局、持有人、距离、遮挡和本次倒地状态，恢复 30% 生命。Mac 开发版与双进程 space 通过，覆盖拖错、单片、两片等待确认、确认后双方恢复状态、标记清除及返回。自动测试直接调用拖放逻辑，实际鼠标、取消、跨机和课程服务器待验。HEAD 33e6aba，dev 93a1aef，main e43122a，Glossary 未变化。Semantic-Diff: changed（太空救援规则待团队确认）。

2026-12-15 太空 AED 目标提示（Proposed Change）。准星识别近处倒地队友，持 AED 按 E 本地确认，不复苏。初测站位隔墙被拦截，改为同舱后 Mac 构建和双进程 space 通过，覆盖房主确认目标和返回。真人按键和画面待验。远端获取超时，本地 HEAD 33e6aba、dev 93a1aef、main e43122a。Semantic-Diff: changed（救援交互待确认）。

2026-12-15 太空局域网开发测试沿用离线 F6。Mac 开发版及双进程 space 通过，客户端请求自身倒地，两端确认该玩家生命归零、禁止移动且房主生命未变。未模拟实际按键。HEAD 33e6aba，dev 93a1aef，main e43122a，Glossary 无更新。Semantic-Diff: none（仅此测试键）。

2026-12-15 太空 AED 联机交接（Proposed Change）。复用 B 舱柜门和物品同步，服务器校验拾取与静止放下。Unity 许可超时后重试，PlayMode 20/20，Mac 开发版及同机双进程 space 通过，验证关柜限制、客户端开柜取出、放下和房主接手。未测真人按键、同时争抢、跨机与课程服务器，未接复苏。HEAD 33e6aba，远端获取失败，本地记录 dev 93a1aef、main e43122a，集成前需重查。Semantic-Diff: changed（太空 AED 联机交接待团队确认）。

2026-12-15 太空集体事件联机试验（Proposed Change）。局域网开发版房主 F9/F10 手动触发，服务器统一预警、按关门和位置判定保护、计算伤害、撞击结束后再破损漏气。Unity PlayMode 31/31（含宫殿选图），Mac 开发版构建和 space 双进程 LAN 通过。双进程直接触发事件，覆盖中途开关门、伤害、播报、漏气、合作维修和返回。真人按键、跨机和课程服务器未测。未接自动排程。Semantic-Diff: changed（太空专属联机事件待团队确认）。

2026-12-15 太空联机合作维修试验（Proposed Change）。服务器处理钢板安装、锤子持续维修、破洞耗气和工具投掷。开发版局域网房主可按 F8 触发随机破洞。首次编译发现 HUD 声明顺序错误，修正后 Unity PlayMode 30/30，Mac 开发版构建、space 和 prison 双进程 LAN 通过。双人验证房主安装、客户端中断后重修、漏气停止及抽吸装置投掷。真人键鼠、其他工具投掷、跨机和课程服务器待验证。Semantic-Diff: changed（太空联机维修待团队确认）。

2026-12-15 太空联机污染与制氧试验（Proposed Change）。服务器统一模拟漂浮、按颗耗气、清理和库存，局域网客户端可开工具柜、拿吸取装置、长按 F 清理、按 R 静置、在 D 舱确认制氧。复用离线制氧计算。基于 33e6aba，同步记录 dev 93a1aef，main e43122a。Unity PlayMode 28/28，Mac 开发版构建、space 和 prison 两进程 LAN 通过。自动测试直接请求开柜和制氧，未实测键鼠、R 放下、跨机与专服。Semantic-Diff: changed（太空专属规则待团队确认）。

2026-12-15 太空联机如厕试验（Proposed Change）。服务器推进各玩家便意和尿意，校验主动排泄、胶囊内外和满值时间，复用共享 Door 与本地需求条。同步排泄事件和种类，漂浮轨迹仍在各端独立模拟，清理、污染耗气和收集未接入。Unity PlayMode 16/16（含宫殿、胶囊和房主），首次双进程连续排便排尿发现共用冷却拦截，去除后 macOS 构建及 space、prison 双进程 LAN 均通过。未测跨机、课程服务器和真人键鼠。Semantic-Diff: changed（太空联机规则待团队确认）。

2026-12-15 太空联机测试更新（Proposed Change）。选图改为 space，三秒未确认提示改试局域网。服务器按原型基础速率发布空气，按角色同步生命值，事故扣血和救援还未接入。PlayMode 11/11，含右隔间布局下的局域网房主点击、冲水与宫殿回归。Mac 开发版构建及双进程 LAN 通过，双方均观察到空气下降和仅客户端角色损失 10 点测试生命值。未部署或验证课程服务器。重新 fetch 成功，dev 仍为 93a1aef。Semantic-Diff: changed（太空预览，待团队确认）。

2026-12-15 太空大厅移动预览（Proposed Change）。基于 33e6aba，已知 origin/dev 为 93a1aef，origin/main 为 e43122a，后续 fetch 超时。新增手选「太空测试」，随机选图跳过该项。离线保留练习，联机复用房间出生和玩家位置同步，支持失重移动、扶手、换舱与服务器计时返回，不启动对抗、需求或本地事故。尚无共享空气、工具、故障、救援与生存结算。Unity 6000.3.26f1 PlayMode 11/11（含宫殿房主与离线太空），macOS 开发版构建通过。双进程测试首次在淡入时过早检查控制权，改为等待淡入结束后太空与监狱 localhost 测试均通过。太空验证双方垂直位移及留房返回，扶手和换舱仅测单进程。未测跨设备、专服、Relay 和真人观感。Semantic-Diff: changed（选图范围和计时预览待团队审阅）。

2026-12-15 应急舱外观更新：三个舱门符号调为暗红；应急舱替换旧的内外文字图案，使用工业金属材质并在门上添加独立 EMERGENCY SHELTER 标识。macOS Unity 6000.3.26f1 太空工程、移动和胶囊 PlayMode 29/29；实际颜色、文字朝向及画面待用户验收。Semantic-Diff: none（美术表现调整）。

2026-12-15 太空舱门修订：按照用户纠正，将 B 舱三个红色图形移至各自圆形舱门中央；门面使用独立暖灰金属材质，色调与墙协调但不复用墙面板纹理。macOS Unity 6000.3.26f1 太空工程和移动 PlayMode 21/21；实际贴合、色调和观感待人工验收。Semantic-Diff: none（场景表现调整）。

2026-12-15 太空设备标识调整：使用大号英文贴图替换设备小字；B 舱三个门按 A 圆圈、C 叉、D 三角形放置红色图案。macOS Unity 6000.3.26f1 太空工程和移动 PlayMode 21/21；贴图实际朝向、大小和观感待人工验收。Semantic-Diff: none（场景标识与表现调整）。

2026-12-14 太空设备文字与舱门配色：移除 AED 柜门和设备十字，柜门标注 AED；制氧设备添加 URINE TANK、WATER FILTER 和 OXYGEN 标识，舱门蓝色部件调整为暖灰金属。macOS Unity 6000.3.26f1 太空工程和移动 PlayMode 21/21；文字实际可读性和朝向待人工验收。Semantic-Diff: none（场景表现调整）。

2026-12-14 太空工业风材质统一：地面调整为与墙面协调的暖灰防滑纹理；胶囊、舱门、床、桌椅、扶手、工具柜、AED 及制氧设备应用金属或织物纹理，对缺少 UV 的网格生成独立副本；保留镜面及应急舱专用图像。macOS Unity 6000.3.26f1 太空交互及镜面 PlayMode 34/34；实际材质清晰度、UV 接缝和色调仍需人工验收。Semantic-Diff: none（美术表现调整）。

2026-12-14 太空工业风贴图第一轮：按用户选择生成略有磨损的工业空间站墙面、地面和设备金属纹理，通过 Unity 应用到舱体及制氧设备，原素材保留。macOS Unity 6000.3.26f1 太空交互 PlayMode 32/32；真实画面与其他家具风格仍待人工验收。Semantic-Diff: none（美术表现调整）。

2026-12-14 太空制氧显示修订：可制取量只随尿量变化；空气有足够空间时处理本次全部尿量，达到上限时保留剩余。macOS Unity 6000.3.26f1 太空工程和收集 PlayMode 23/23；人工 UI 待验收。Semantic-Diff: changed（本地玩法提案，正式规则待团队确认）。

2026-12-14 太空本地制氧试验：D 舱增加储尿罐及过滤设备占位，对准按钮按 E 查看并确认，临时 1 尿量换 0.2 空气，3 秒完成并受剩余空间限制。单人本地，不含联机同步。macOS Unity 6000.3.26f1 太空 PlayMode 26/26；设备与床、扶手、厕所碰撞检查及单项交互通过，实际体验待验收。Semantic-Diff: changed（本地玩法提案，正式规则待团队确认）。

2026-12-14 太空本地尿量收集：胶囊排尿按实际尿意累计；舱外尿滴按 1/4、1/4、1/2 保存并在吸取时各计一次，粪便不增加库存，UI 显示当前库存。仅单人本地，规则待团队确认。macOS Unity 6000.3.26f1 太空交互 PlayMode 25/25，补充失禁份额胶囊 PlayMode 8/8；实际 UI 待验收。Semantic-Diff: changed（本地玩法提案）。

2026-12-14 太空 AED 柜门与拾取：红柜默认关闭，E 开关柜门，打开后可用 E 拾取 AED，R 放下；仅本地占位，尚无救援流程。macOS Unity 6000.3.26f1 太空工具和维修 PlayMode 17/17，另通过柜门开、取、关单项测试；真人交互待验收。Semantic-Diff: changed（本地交互提案，正式语义待确认）。

2026-12-14 太空 AED 场景占位：B 舱墙上新增红色小柜、黄色 AED 方盒和提手，纯色材质可后续替换贴图。macOS Unity 6000.3.26f1 太空工具相关 PlayMode 13/13，含与扶手、应急舱不相交的检测；实际位置和观感待用户验收。Semantic-Diff: none（场景外观）。

2026-12-14 太空失能标识修订：提示改为呼吸心跳停止、等待救援，本地失能人物头顶显示红色标记；AED 和多人同步未接。macOS Unity 6000.3.26f1 工具和镜面 PlayMode 14/14，镜中实际观感待验收。Semantic-Diff: changed（本地玩法提案，正式语义待确认）。

2026-12-14 太空失能本地试验：生命值归零停止移动交互、退出扶手、提示等待救援，人物模型轻微倾斜摆动；F6 本地测试。AED、恢复及多人同步未实现。macOS Unity 6000.3.26f1 工具、维修及扶手 PlayMode 20/20，实际观感待验收。Semantic-Diff: changed（本地玩法提案，正式语义待确认）。

2026-12-14 太空陨石本地试验：F10 触发 15 秒预警、5 秒撞击；未进入并关门的玩家暂定每秒受伤 3 点，撞击结束后随机生成 A/C/D 舱破洞并显示文字通告，之后开始额外漏气。仅单机测试，自动排程、语音、联机同步未接；已耗用钢板须重进才能再测试。macOS Unity 6000.3.26f1 太空相关 PlayMode 21/21；人工体验待验收。Semantic-Diff: changed（本地玩法提案，正式语义待确认）。

2026-12-14 太空辐射风暴本地试验：F9 触发 15 秒预警和 10 秒风暴，玩家必须进入 B 舱屏蔽舱并关门才免受临时每秒 2 点伤害；屏幕提示各阶段。未接自动排程、倒地或多人同步；正式语义待团队确认。macOS Unity 6000.3.26f1 太空工具、维修及胶囊 PlayMode 20/20；真人体验待验收。Semantic-Diff: changed（本地玩法提案）。

2026-12-13 太空工具摆放调整：柜体缩至上次尺寸的 75%，大钢板保持尺寸并放置在柜外无重叠位置，锤子和吸取装置留在柜内。macOS Unity 6000.3.26f1 太空工具、维修与胶囊 PlayMode 19/19；另通过柜门关闭时可取钢板的单项测试；实际观感待人工验收。Semantic-Diff: none（场景摆放调整）。

2026-12-13 太空工具位置修订：钢板放大到最初三倍，补片再放大；调整锤子的竖直轴朝向，吸取装置在柜内寻找无碰撞位置。macOS Unity 6000.3.26f1 太空工具、维修与胶囊 PlayMode 19/19；实际方向和摆放待人工验收。Semantic-Diff: none（场景及表现调整）。

2026-12-13 太空本地工具与场景调整：放大加深柜体、放大钢板及补片并应用现有纹理；调整锤子朝向、持物靠墙收回及吸取装置初始位置。macOS Unity 6000.3.26f1 太空工具、维修与胶囊 PlayMode 19/19；实际尺寸、动画、贴图和靠墙观感仍需人工验收。Semantic-Diff: none（场景及表现调整）。

2026-12-13 太空本地维修修订：手持钢板在破洞按 E 固定后，拿锤子长按 E 维修；第一人称显示四处敲击，钢板持有朝向调整。工具放下前检测实体重叠并提示调整位置；持物显示仍是视觉副本，不具完整物理约束。macOS Unity 6000.3.26f1 太空工具及维修 PlayMode 11/11；实际画面、柜内摆放和手持防穿模待人工检查。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地工具交互：吸取装置支持与维修工具相同的 R 键蓄力投掷，短按 R 按第一人称持物显示的位置和朝向放下；投掷前同步物理坐标。macOS Unity 6000.3.26f1 太空工具 PlayMode 7/7；实际手感待验证，本次 fetch 超时。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地持物显示：本地第一人称显示锤子、钢板与吸取装置，放下后隐藏持物副本；其他地图沿用原显示。macOS Unity 6000.3.26f1 太空工具及胶囊 PlayMode 13/13；第一人称画面和工具碰撞待人工确认。Semantic-Diff: none（表现调整）。

2026-12-13 太空本地生命值试验（起点 `068402d`；本次 fetch 超时）：生命值初始 100，胶囊外失禁暂定扣 10，胶囊内安全处理及主动排泄不扣血；HUD 显示生命值。倒地、AED 和联机尚未实现。macOS Unity 6000.3.26f1 胶囊、污物和维修 PlayMode 10/10；实际界面待验证。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地污染试验（起点 `068402d`，已 fetch 的 dev 为 `75a02f6`）：未清理污物每件每秒额外消耗 0.1 空气，吸取时立即停止该件消耗，与基础消耗和漏气叠加；HUD 显示污染状态。仅本地太空原型，数值暂定，不含联机同步。macOS Unity 6000.3.26f1 胶囊、污物和舱壁维修 PlayMode 10/10；实际观感待验证。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地清理试验（起点 `068402d`）：新增工具柜附近的吸取装置占位模型；持有时长按 F 瞄准并逐个吸取漂浮污物，带缩小动画，仅限本地太空原型。macOS Unity 6000.3.26f1 胶囊及污物 PlayMode 6/6；实际手感待验证。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地如厕表现试验（起点 `068402d`；本次 fetch 超时）：按用户要求，胶囊内 C/V 触发短暂抽吸效果，胶囊外可主动 C/V 或满值失禁；尿液、稀便生成三个无重力小球，硬便和软便使用既有模型。macOS Unity 6000.3.26f1 胶囊及污物 PlayMode 4/4，先前移动和维修相关 11/11；实际观感未验证。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空投掷及本地 UI 修订（起点 `068402d`；公共 dev fetch 成功）：按用户要求，轻蓄力投掷不再持续飞到墙壁；暂定距离随蓄力在 0.6–7 米变化，遇到碰撞提前停止，短按仍原地放下。倒计时移至上方居中并增大，通知下移；空气下方增加不代表真实生命值的空占位条。macOS Unity 6000.3.26f1 太空道具和维修 PlayMode 8/8 通过；画面及手感待用户确认。Semantic-Diff: changed（离线原型投掷范围为测试值，正式规则待团队确认）。

2026-12-13 太空本地 UI 排版（起点 `068402d`；本次 fetch 超时）：集中本地状态、事件和互动提示，取消扶手与维修重复提示，放大文字并按分辨率缩放；仅太空本地场景启用。macOS Unity 6000.3.26f1 太空移动、胶囊、扶手及维修 PlayMode 13/13 和原对抗 HUD 1/1 通过；实际分辨率与画面观感待用户确认。Semantic-Diff: none（仅调整表现）。


## 2026-12-16 跨地图排便实施

已整理[跨地图排便玩法与执行计划](records/toileting-2026-12-16.md)。应弈劼主负责排便玩法，hpz 主负责 UI 与清理他人的奖励设计。已确认出口到达后计便意、阈值允许主动排便、允许跨玩家清洁、倒灌归原排出者、所有玩法地图按个人剩余面积判胜。局末触发时机、重叠与并列处理仍待确认。

已实现纯 C# 的 Bowel、BowelState 与 BowelContext。每格为 1/64 容量，固定步长 0.05 秒，便意阈值暂取 40，蠕动 12 步，擦拭保护与满载腹痛倒计时各暂取 5 秒。上述为试玩参数。Mac Unity 6000.3.26f1 的 BowelTests 首轮 EditMode 5/5 通过。

PlayerNeeds 负责模拟，NeedsSync 向本人复制 BowelState。简易与完整入口均接入。移除 V、憋尿、膀胱状态和旧尿流，保留场景供排水模型。右侧 IntestineGauge 直接读取真实占用、蠕动和标签。太空舱沿用本地专用入口。

Bowl、Portion、Author 处理冲水、倒灌、堵塞和归属。移动排出分配到轨迹，Mess 处理干燥与清洁，Playground.Cleaned 供 hpz 接入奖励。Standings 统一显示个人剩余面积排名。暂沿用原地图结束条件，5 cm 网格按人去重，等面积并列。

本次公共分支复核为 dev `93a1aef`、main `e43122a`。Mac Unity 6000.3.26f1 在 `72b2802` 全量 PlayMode 216 通过、0 失败、1 跳过（Unity Cloud Relay 默认关闭）。随后合并减速判断，删除无消费方的双需求按键掩码，污物按稳定索引增量更新。全量 EditMode 118/118。脚本单测 48/48，仓库检查与 Semantic Diff 格式检查通过。

本机 macOS 构建 `20261216T105639Z-546b0e` 未部署。Playground 本机 UDP 双客户端和专服加两客户端均通过。前者覆盖两名玩家各自排出、双方核对原主、清洁和退出；后者覆盖坐厕及室外排出、房主交接、回房和清空。测试日志在 Artifacts 下的 `20261216T104925Z-745d78-test-playmode`、`20261216T105614Z-e4b522-test-editmode`、`20261216T105718Z-31f578-multiplayer`、`20261216T105840Z-cdb7ba-server`。跨玩家清洁、倒灌及疏通由 PortionTests 验证。Windows、跨设备、同时冲水、断线重连、全地图多人排名与真人调参尚未专项验证。

增量同步后按指定组合复测发现 PortionTests 未卸载已停止的 Playground，影响紧随的用例。改为附加加载并按场景实例卸载，原组合 38/38 通过（`20261216T110155Z-fd86cb-test-playmode`）。全量 PlayMode 数字对应上面的较早提交。

## 2026-12-16 WASD 按住平滑持续行走

按住方向键不再“迈一步停一下”：`GaitControls.Step` 改为身体每帧以连续速度前进（起步 0.8 m/s，12 m/s² 加速约 92 ms 至 1.9 m/s；后退 75% 为 1.425 m/s；松键下一输入更新停止，改向立即生效），同时左右脚自动交替摆腿（0.24 s）、落脚（0.10 s）与重心转移（0.04 s），步态采样、脚步声、失衡节奏与既有碰撞约束保留；修正松键后落地过渡期内再按方向键时起步速度未初始化的问题。虚拟键盘 100 Hz 实测：短按 60 ms 前进 0.073 m，按住 260 ms 前进 0.449 m，后退 0.357 m，持续按住 1.2 s 前进 2.235 m，且按住期间每帧位移均大于 0（无停顿帧）。更新 GLOSSARY《WASD 方向移动修订》与技术文档。EditMode 130/130（`Artifacts/20261216T131900Z-6722ee-test-editmode`），PlayMode 全量 230/233 通过、0 失败、3 忽略（`Artifacts/20261216T131919Z-3f43d5-test-playmode`）。Semantic-Diff: changed（GLOSSARY 移动修订更新为平滑持续行走）。

## 2026-12-16 左右手与物品交互自由化

保留鼠标左右键控制对应手、WASD 移动与全部既有键位。修复并检查了多个情境：双键同时按下曾被脱裤手势整段吞掉（现在双手可同时移动/分别点按两个目标，仅双键竖向拉动超过阈值才脱裤/提裤，水平拖动与长按进行中不误触）；长按充水/冲水/拖把清洁/接触式长按改为以按下位置 3.5 cm 位移判定稳定，鼠标微抖不再打断，明显拖走才取消；轻点判定放宽至 9 px 与 0.32 秒，抓取/选中射线半径 0.085 m、伸展容错 +0.15 m，投掷前挥窗口 0.20 秒/9 px/1.2 m/s；未擦净时持纸手仍可指向并使用门、扶手和设施，空指向恢复自动擦拭且不会误丢纸；拾取后的短暂锁定 0.5 s→0.2 s。新增 HandFreedomTests（3 项）；文档 character-controls.md、TESTING.md 同步。EditMode 130/130（`Artifacts/20261216T110738Z-13d8ae-test-editmode`），PlayMode 全量 230/233 通过、0 失败、3 忽略（`Artifacts/20261216T110754Z-5b1b3b-test-playmode`）。未修改任何环境变量，仅改人物交互代码与相关测试/技术文档。Semantic-Diff: none（操作细节与容错调整，未增删领域概念）。

## 2026-12-16 人物移动统一为 WASD 前后左右

按用户指令，所有地图的人物移动统一改为 WASD 前后左右（W 前进、S 后退、A 左横移、D 右横移，斜向归一化），保留鼠标转向、低头俯视与全部手部操作（左右鼠标键伸手抓放/拖动/自动擦拭、E/F/R、空格/左 Shift 忍耐、C/V、Esc 等）。步态系统（`GaitControls`/`Gait`/`GaitState`）改为按住方向键自动左右交替迈步并落脚：步幅曲线与上限 0.70 m、后退 75%、松键下一输入更新停止推进、至少 280 ms 步周期、碰撞与失衡/摔倒/同步机制保留；键盘不再以 A/D 不均衡节奏触发失衡。`InputReader` 移除四方向键字段改用 WASD 向量；HUD/文档同步更新；GLOSSARY 新增 2026-12-16《WASD 方向移动修订》，Palace 步态、角色操作、PLAYGROUND/PRISON/README/REUSE_GUIDE/TESTING 等文档已更新。真实虚拟键盘 100 Hz 实测：短按 0.070 m、按住 0.700 m、后退 0.525 m、持续 1 秒 2.100 m。EditMode 130/130（`Artifacts/20261216T103245Z-b8a045-test-editmode`），PlayMode 全量 227/230 通过、0 失败、3 忽略（`Artifacts/20261216T103306Z-094d78-test-playmode`）。Semantic-Diff: changed（GLOSSARY PC-1 移动操作修订）。

## 2026-12-16 大厅完整流程与 Palace 黏土统一（Proposed）

单一 agent 按 `LOBBY-FLOW-CONTRACT@1.0.0`（[契约](contracts/lobby-flow-v1.md)，仍为 Proposed Change，未入 Glossary）完成大厅全流程：初始隔间（马桶 + 房间面板）→ 创建/加入房间 → 房间内准备 → 隔间门解锁 → 汇合区四面镜子（点按色块换色 + 镜前长按 1 s 准备）→ 地图门长按拧把手选图（白金汉宫/监狱/太空 + 随机）→ 长按开门进入地图。新增 7 阶段纯状态机 `Assets/Core/Lobby/LobbyFlow.cs` 与 `Assets/Modules/Lobby/Flow/` 交互组件（一文件一 MonoBehaviour）；`LobbyRoom` 为权威（两道准备、颜色交换、定向 Feedback、房主继任、20 s 地图加载超时兜底）；`Session.Approve` 按 `LobbySpawnPoint.ForSlot` 生成大厅 avatar。`DressingRoom.unity` 为附加式大厅（旧房间与水面试衣大厅 GUID 不动）；`MapCatalog` 三图显示名改中文并新增 Space Rules 资产，其余 6 图保留供回归。

视觉统一为 Palace 哑光聚合物粘土：大厅材质族（`Assets/Materials/Lobby/`）采用 Palace 黏土配方（PressedClay 颗粒 + ClayImprint 法线、smoothness ≤ 0.14–0.32 非金属），`LobbyLighting` 挂 PalacePipeline（MSAA 4、附加光阴影）与全局 `PalaceVolume`，镜墙补暖光；每面镜子独立 `PlanarMirror` 真实反射（含玩家反射，游戏内截图验证）。世界空间牌子朝向与动态字体一致性修复（`HandwritingFont.ApplyAll` 重建 TextMesh）。

验证：EditMode 全量 130/130；PlayMode 大厅回归 `DressingRoomTests` 37/37（创建/开始/两道准备/地图加载/Palace/修理/道具/返回）；最终全量见下方补充记录。视觉证据：编辑器审查 `Artifacts/LobbyReview/{before,clay,final3}`（8 机位亮度/裁剪/±3° 旋转闪烁）与游戏内采集 `Artifacts/LobbyCapture/host/`。验收报告与决策日志见 `Artifacts/LobbyAcceptance/`。限制：真实双客户端联机未在本机验证（单进程 fixture 覆盖）；新大厅与旧房间物理不连通，流程经隔间面板（按 E）或联网出生进入；报告与提交材料：应弈劼 2024012833。Semantic-Diff: none（实现按已冻结契约，无契约外语义；契约本身仍为 Proposed）。

## 2026-12-15 十二套黏土角色接入

Swift、Balanced、Tall 的视觉预制体已接入常服、宫廷服、囚服和航天服。MapOutfit 持有每种体型的四套网格，PlayerAppearance 和 Uniform 使用现有 SkinnedMeshRenderer、15 骨 Generic 骨架和动画控制器。服装切换沿用玩家对象与换装间颜色，Unity 使用 URP Lit 色板与透明面罩。Blender 程序化凹凸和独立眼球控制未移植。

Windows Unity 6000.3.26f1，基线 ea85f5b。Artifacts/clay-import.log 记录 12 套网格的绑定校验。筛选 PlayMode 13/13 通过（20261215T072107Z-ddbf3d-test-playmode），EditMode 12/12 通过（20261215T072349Z-d2f1a6-test-editmode），含每套网格的 Jump、SquatHold、Crawl 采样与 BakeMesh。未做双设备联机和独立构建。Semantic-Diff: none

## 2026-12-15 换装间镜前换色与地图服装

准备房两面镜子可按住任一鼠标键向上拖动，伸手摸到领口或头后松开，预览下一种颜色。确认保存体型和颜色，取消恢复。宫廷服与太空服按当前肩宽和躯干长度定位，囚服保留体型网格、编号和接缝。沿用 LocalProfile、LobbyRoom 和 AvatarAppearance。详细验证见 [换装记录](mirror-outfits.md)。

## 2026-12-15 Buckingham Palace 弧顶和黏土表面

[高度和材质说明](Buckingham.md)。33 个区域新增带碰撞的弧顶，舞厅顶心 13.5 m。保留已有房间平面和吊灯维修点。Windows Unity 6000.3.26f1 生成和 Validate 通过，证据见 Artifacts/20261214T171146Z-1713cd-palace。首轮 Palace PlayMode 46/47，短按步幅断言失败。将该段虚拟输入测试改为项目已有的 100 Hz 模拟时钟，保留原断言和运行时步态。重新执行 Palace PlayMode 47/47、Palace|ProjectTests EditMode 22/22，结果见 Artifacts/20261214T172025Z-ff8440-test-playmode 和 Artifacts/20261214T172449Z-603e63-test-editmode。未验收独立构建、双设备及实际帧率。此次美术修订 Semantic-Diff: none。

## 2026-12-15 Buckingham Palace

[重构、操作与 Semantic Diff](Buckingham.md)。Unity 6000.3.26f1 已重建 Palace 场景，33 个区域、51 个门洞、双弧梯、四处取物展示架，选图显示 Buckingham Palace。原有供排水、检修夹层和十分钟对局保留。Windows 场景生成与 Validate 通过。PlayMode 过滤 Palace，47/47 通过，覆盖离线选图、单进程 Host、双弧梯与路线、手部扫掠、按钮回弹、花瓶衰减和移桌后茶杯下落。EditMode 过滤 Palace|ProjectTests，22/22 通过。证据目录为 Artifacts/20261214T161322Z-9ea269-palace、20261214T161358Z-1aba2a-test-playmode、20261214T161815Z-ea8a05-test-editmode。尚未进行真人、双设备、独立构建和性能验收。

## 2026-12-14 三体型低面数角色模型

Blender 4.5 美术源文件位于 `ArtSource/CharacterStudies`（未纳入本仓库），按 Swift、Balanced、Tall 分为三个可编辑集合，每套 3,144 个三角面。建模展示高度为 1.64、2.00 和 2.30 米。手与手臂、脚与腿分别使用连续的低面数网格，已查看肩、肘、膝和踝的正面、侧面及后侧预览。模型为静态分件，骨骼、蒙皮与 Unity 导入留待后续。生成脚本为 `scripts/blender/character_studies.py`，顺序传入源文件和预览输出目录。Semantic-Diff: none

## 2026-12-14 E 三体型对照

同机位、单位缩放渲染 Swift、Balanced、Tall 原预制体，新增 E-lineup 和三张单人图，保留 E-player。Windows Unity 6000.3.26f1 art-preview 通过，已检查正面合照，记录见 `Artifacts/20261214T115530Z-13e81d-art-preview`。仅静态样板。Semantic-Diff: none

## 2026-12-14 原人物光影样板 E

菜单 `NatureCalls/Preview Art ABCDE` 或 `python scripts/unity.py art-preview`。E 复用 Characters-Balanced 原预制体与贴图，展示三种试色、暖光和冷色阴影。已检查 `Artifacts/ArtStudy/E-player.png` 和 `E-room.png`。Windows Unity 6000.3.26f1 预览通过，记录在 `Artifacts/20261214T114717Z-d7ed92-art-preview`。独立静态预览，场景为简化模型，未验证运行时镜头、动作与实时反射。Semantic-Diff: none

## 2026-12-14 圆润清洁员样板 D

在 ABC 基础上加入独立的静态造型和俯视卫生间。菜单更新为 `NatureCalls/Preview Art ABCD`，原命令 `python scripts/unity.py art-preview` 输出八张图。Windows Unity 6000.3.26f1 渲染通过，已检查 `Artifacts/ArtStudy/D-player.png` 和 `D-room.png`，日志见 `Artifacts/20261214T113751Z-627a28-art-preview`。人物由预览几何体搭建，未绑定骨骼，未验证动作和可玩场景。Semantic-Diff: none

## 2026-12-14 人物与卫生间美术样板

基于 dev `93a1aef`。Unity 菜单 `NatureCalls/Preview Art ABC` 或关闭 GUI 后运行 `python scripts/unity.py art-preview`，在独立预览场景中渲染均衡型人物及卫生间。A 细线分色、B 保留贴图、C 粗线高饱和。六张 PNG 输出到 `Artifacts/ArtStudy/`。描边在截图阶段处理，投影使用平面投射，镜面为静态示意。未修改正式场景或玩家资源。

Windows Unity 6000.3.26f1 预览成功，已查看六图对比。记录位于 `Artifacts/20261214T104649Z-ab30f7-art-preview`。Python 单测 48/48 通过。未执行 EditMode、PlayMode、构建或联机测试。Semantic-Diff: none

## 2026-12-14 同步 #68 与 dev

`feat/prison-gameplay` 从 `ce43fe4` 同步已包含 #67 的 `origin/dev`（`250e9a2`），`origin/main` 为 `e43122a`。监狱沿用 PrisonHud 管理警戒、越狱进度和结算，VersusHud 只显示身体面板与边缘提示。太空离线练习和 Palace 保留各自的身体面板。同步本身未改动 Glossary，#68 整体仅更新 Prison 实现状态，数值仍待试玩。

Windows Unity 6000.3.26f1 完整 EditMode 108/108、专项 PlayMode 45/45 通过，结果见 `Artifacts/20261214T091749Z-55c104-test-editmode` 和 `Artifacts/20261214T091632Z-cef79d-test-playmode`。专项包含监狱 18 项、太空 24 项、Map3、Palace 和对抗 HUD 各 1 项。新增监狱 HUD 回归，确认身体面板与边缘提示存在且没有重复的身份牌、干净值和结算卡。已查看监狱开局截图。Python 48/48 通过，仓库检查排除未跟踪的旧工作树后通过。此次未运行全量 PlayMode、联机探针、构建或部署。

## #68 原分支记录

2026-12-14，`feat/prison-gameplay`，美术基线 `3af3ff3`，公共分支 `origin/dev` 为 `75a02f6`，`origin/main` 为 `e43122a`。范围为 Stage 1 与获批 M1，语义变更见 [Glossary](../GLOSSARY.md) 的 PC-1、PC-6 和 Prison。以下为同步 #67 之前的记录。

## 地图与运行时

- MapCatalog 按路径选取 MapRules。8 张目录地图、DressingRoom、Default 共 10 份配置均启用 Gait 和低头俯视。Palace 保持原衣物、完整如厕、供排水和专属对局。Map3 启用衣物、入座、自动擦拭并保留对抗与原管路。Prison 启用完整如厕、统一管网、步态难度 2 和玩家推挤。其他地图沿用简易如厕与原管路。
- PlayerInput 分发 Intent。玩家预制体上的 7 个同步组件分别处理物品、门和设施、如厕、用水、步态、清洁和越狱请求。工具箱在建立物品索引前完成初始化。Match 选择对局规则，Hud 管理显示条件。模块接入和保留的兼容代码见[架构](ARCHITECTURE.md)、[复用指南](REUSE_GUIDE.md)和[名称对照](design/module-architecture.md#名称对照)。
- Map1 双向风道、Map2 竖井与五步维修、Map3 携纸穿过接缝和入座排便有 PlayMode 回归。接缝测试使用步态位移后显式调用触发回调。本次没有改名或修改 Palace 场景与美术。基线 248 份脚本的 GUID 均保留。

- [Prison](PRISON.md) 按出生槽分配牢房与囚服编号。Match 通过 PrisonRules 启动 8 分钟合作局。点名、封锁、越狱、清洁和体型参数在 Prison.asset，数值待真人试玩。HUD 视图与只读模型分离。广播采用提示音和屏幕文字。

## 监狱验证

2026-12-14，macOS Apple Silicon，Unity 6000.3.26f1，代码 `d03b3cb`。目录均相对 `Artifacts/`，时间戳为 UTC。未推送、未部署。

| 检查 | 结果 | 运行目录 |
| --- | --- | --- |
| prison | 通过，七个坑位与两个地漏 | 20261213T213528Z-078cbc-prison |
| validate | 通过 | 20261213T214303Z-e1a0d6-validate |
| EditMode 全量 | 108 通过，含 Prison 18、Palace 16 | 20261213T214325Z-005118-test-editmode |
| PlayMode Prison | 17 通过，含场景 6、玩法 11 | 20261213T214347Z-a5de96-test-playmode |
| PlayMode 全量 | 196 通过、0 失败、1 跳过（RelayHostConnectsOverWebSockets），含 Palace 45/45、Prison 17/17 | 20261213T214701Z-2b25a1-test-playmode |
| macOS | 通过，--no-deploy | 20261213T214411Z-778e52-build-macos |
| 监狱 Host + Client | 两端均观察到警戒 70、墙 5、碎石 1，随后封锁回房通过 | 20261213T214435Z-3b5dad-multiplayer |
| 默认 Host + Client | 两端通过 | 20261213T214453Z-939d97-multiplayer |
| Linux Server | 构建与平台恢复通过，未运行二进制 | 20261213T214543Z-3813da-build-server |

`python3 scripts/check.py` 通过，Python 单测 48/48。

`PrisonPreview/gameplay-{hud,dig,roll-call,crawl}.png` 为真实场景相机和 HUD 画布输出。探针通过本机 UnityTransport 连入大厅，使用脚本移动、请求和加速点名。单人胜利由 PlayMode 的出口测试验证。未做真人 2–4 人整局、跨机或 Relay 验收。外观接缝、体型平衡和难度待真人试玩。

Semantic-Diff: changed

- Changed `NatureCalls/Content/Map/Prison`，按 2026-12-14 用户「监狱玩法」任务只补实现状态，未增删或改名。全部数值待试玩。

## 2026-12-14 同步 #66 与 #67

`refactor/modules` 从 `9ddfe95` 同步 `origin/dev` 的 `da28db1`，公共 `main` 为 `e43122a`。保留 #67 的 InputReader、BodyController、InteractionController 和 Hud 注册入口。#66 的太空原型仅在直接打开场景离线练习时使用独立运行时配置，保留零重力飞行、扶手、维修、投掷和需求显示。8 个脚本通过 Unity 移至 `Assets/Maps/Space`，脚本和元数据与 #66 逐一比对一致。冲突解决本身的 Semantic-Diff 为 none，#67 整体仍为 changed。

Windows Unity 6000.3.26f1 Validate 通过。首轮专项 PlayMode 27/29，太空场景残留影响后续叠加加载的隔间与 HUD 测试。补充场景卸载后原组 29/29 通过，含虚拟键盘升降及悬停、Palace 操作和 Map3 HUD。完整 EditMode 90/90 通过。结果分别见 `Artifacts/20261214T090713Z-2b56f1-test-playmode` 与 `Artifacts/20261214T090838Z-e6c495-test-editmode`。Python 48/48 通过，仓库检查排除本机未跟踪的旧工作树后通过。未执行全量 PlayMode、跨设备联机、构建或部署。

## #66 原型记录

2026-12-12 太空本地测试原型（起点 `75a02f6`；公共 dev `75a02f6` 已 fetch）：用户要求试验空气储备、10 分钟倒计时与破洞维修；仅 `SpaceMapV2Prototype` 本地直接测试启用，不接入联机和正式结算。空气初值 100、每秒基础损耗 0.1、每处破洞额外损耗 0.5 为临时测试数值，维修停止额外漏气；时间到停止计时，不判胜负。macOS Unity 6000.3.26f1 相关 PlayMode 5/5 通过；真人画面、联机、正式结算和完整测试未执行。Semantic-Diff: changed（试验性提案，正式规则及权威术语须团队确认）。[提案](design/space-air-prototype.md)

## #67 原分支验证记录

2026-12-14，`refactor/modules`，任务基线 `9334ee3`，公共分支 `origin/dev` 为 `75a02f6`，`origin/main` 为 `e43122a`。范围为 Stage 1 与获批 M1，语义变更见 [Glossary](../GLOSSARY.md) 的 PC-1 和 PC-6。以下为同步 #66 之前的验证记录。

### 地图与运行时

- MapCatalog 按路径选取 MapRules。7 张目录地图、DressingRoom、Default 共 9 份配置均启用 Gait 和低头俯视。Palace 保持原衣物、完整如厕、供排水和专属对局。Map3 启用衣物、入座、自动擦拭并保留对抗与原管路。其他地图沿用简易如厕与原管路。
- PlayerInput 分发 Intent。玩家预制体上的 6 个同步组件分别处理物品、门和设施、如厕、用水、步态、清洁。工具箱在建立物品索引前完成初始化。Match 选择对局规则，Hud 管理显示条件。模块接入和保留的兼容代码见[架构](ARCHITECTURE.md)、[复用指南](REUSE_GUIDE.md)和[名称对照](design/module-architecture.md#名称对照)。
- Map1 双向风道、Map2 竖井与五步维修、Map3 携纸穿过接缝和入座排便有 PlayMode 回归。接缝测试使用步态位移后显式调用触发回调。没有做监狱玩法、地图改名或 Palace 美术与布局修改。基线 248 份脚本的 GUID 均保留。

### 本地验证

Unity 6000.3.26f1。以下目录均相对 `Artifacts/`，日期按 UTC 记录。

| 检查 | 结果 | 运行目录 |
| --- | --- | --- |
| validate | 通过 | 20261213T205633Z-5dd1de-validate |
| EditMode | 90 通过 | 20261213T205647Z-e1e3b7-test-editmode |
| PlayMode 全量 | 179 通过、0 失败、1 跳过，含 45 项名称含 Palace 的用例 | 20261213T210430Z-86e814-test-playmode |
| macOS 构建 | 通过，使用 --no-deploy | 20261213T210322Z-5d5387-build-macos |
| 双客户端 | Host、Client 均通过 | 20261213T210348Z-52227e-multiplayer |
| 三进程专服 | Server、Leader、Follower 均通过 | 20261213T210439Z-340c30-server |
| Linux Server | 构建及恢复玩家平台通过 | 20261213T205504Z-b39429-build-server |

`scripts/check.py --require-generated` 通过，覆盖 2,807 个文件、1,416 个资源 GUID。脚本单测 48 项全部通过。

默认跳过的 RelayHostConnectsOverWebSockets 需要启用 Unity Cloud 测试。进程探针走本机 UnityTransport。没有验证外网 Relay、跨机器连接或远端部署。
太空失去行动能力后的尿意更新已调整为继续由服务器推进。同机双端 space 流程通过，验证尿意增长和后续 AED 救援。语义变化依照用户太空 V2 方案，Semantic-Diff: changed。

太空漂浮粪便记录公共 Portion 的排出者、类型和排出量，并通过事件传递到客户端。胶囊 PlayMode 8/8、Mac 构建及同机双端流程通过。部分清理、身份颜色、面积排名及联机归属断言尚未完成。Semantic-Diff: changed（太空污染归属）。

太空漂浮粪便复用公共身份配色。胶囊 PlayMode 8/8、Mac 构建和同机双端归属检查通过。颜色视觉效果待人工验收，分块清理和排名尚未接入。

太空漂浮粪便按块记录剩余等效面积，清理时只扣除对应份额。胶囊 PlayMode 9/9；尚未接入最终排名和墙面附着，双端逐块清理待验证。Semantic-Diff: changed（太空污染计算）。

太空污染表面附着初版：舱体碰撞后固定并同步位置，使用公共干燥时间，附着尿液不进入储尿罐。胶囊 PlayMode 10/10，Mac 构建和同机双端原有流程通过；实际碰撞附着及跨端附着一致性、空气衰减和排名仍待验证实现。Semantic-Diff: changed（太空污染附着与清理）。

太空表面污渍采用公共 MessArt 模型和身份配色。抽吸装置入口限制为空中尿液，墙面清理工具待开发。胶囊 PlayMode 10/10，Mac 构建通过。本机双端流程两次失败，分别在 impact 和 suction-0，尚未确认根因，联机清理未验收。Semantic-Diff: changed。

太空抽吸只处理漂浮尿液，可跳过路径上的其他污染物。Mac 构建与同机双端流程通过，覆盖尿液吸取、制氧、维修及救援。墙面刷子尚未实现，附着污渍目前无法由玩家清理。

太空墙面刷子初版在工具柜旁生成，E 拾取、F 持续清理、R 放下，清理时间采用监狱刷子倍率。太空胶囊及工具 PlayMode 26/26、Mac 构建与本机双端原有流程通过。刷子在场景中的位置与跨端清理尚待真人验证，个人排名尚未接入。Semantic-Diff: changed。

太空刷子复用污渍归属与干燥提示，瞄准时显示长按 F 或干透提示，手持工具栏显示清理键位。PlayMode 26/26 通过；联网画面和清理进度显示仍待验证和完善。Semantic-Diff: none（界面提示）。

太空刷洗反馈（基于 dev 84729a4）：SpaceBrush 提示与执行共用目标检测，贴墙后按污渍尺寸检测。沿用 Portion.CleaningTime，联机显示服务器确认的进度。双端实测待完成。本次反馈修正 Semantic-Diff: none。

太空表面附着：补齐可维修墙、应急舱壳体。每块沿用原面积份额，附着从漂浮转入附着，不改变总面积。SpaceMapV2CapsuleTests 12/12 通过，未测双端。Semantic-Diff: changed（太空污染附着及面积规则）。

太空工具按键（dev 84729a4）：复用 Item 双手槽、SetActiveHand 和拾取同步。Tab 换手，空处短按 E 放下、长按松开投掷，Esc 取消，取代太空 R；AED 仅放下，F 清理与失重飞行保留。SpaceEngineeringTests、SpaceMapV2CapsuleTests、SpaceWallRepairTests、SpaceHandrailTests 共 34/34 通过；双端与实际键鼠待测。Semantic-Diff: changed。

太空个人排名（基于 dev 84729a4）。按用户确认与 Palace、Prison 统一，正常到时和任务提前失败均发布个人排名。移除 RescueIncomplete，沿用 Standings、Standing、LobbyRoom.Results，太空按每人剩余份额汇总，精度 0.0001 m²，其他地图保持 Footprint 网格。Unity PlayMode 23/23 通过（20261221T073617Z-9c5f16），含房主结算返回，双端未复测。Semantic-Diff: changed。

太空 HUD 统一（dev 84729a4）。复用 HudTheme 金属框、手写字体和 Standings 排名，调整状态栏、提示、AED 外框和结算层级。专项 PlayMode 36/36 通过（20261221T075907Z-3893b4），未人工验收四人画面。本次 UI Semantic-Diff: none。

太空衣物（本地 dev 84729a4，远程 fetch 两次超时）。复用 PantsGesture、Clothing、AvatarAppearance。主动 C/V 须完成下拉，自动失禁不受影响。专项 PlayMode 21/21 通过（20261221T090117Z-d147fb），双端待验。Semantic-Diff: changed。

太空清洁工具外观（dev 84729a4）：SpaceWaste.cs 内以运行时网格替换原刷子与抽吸装置占位形状。沿用现有碰撞、手持和维修规则。Unity Roslyn 编译通过，编辑器持锁，未运行 PlayMode。Semantic-Diff: none。

太空工具反馈与污染耗气（本地 dev 84729a4，fetch 超时）。复用 HeldItemVisual、SpaceAudio 淡入淡出；清洁反馈仅操作端，维修步骤不变。污染权重暂按满膀胱或满量软便为 3，附着初始减半后线性衰减。联机状态新增权重字段，须同版本。专项 PlayMode 33/33 通过（20261221T101939Z-10edf1），未做双端实测。Semantic-Diff: changed。

太空 HUD（dev 84729a4）：生命值下方新增个人尿意百分比条，公共储尿量独立显示。Unity Roslyn 编译通过，未实测画面。Semantic-Diff: none。

太空喷气耗气（本地 dev 84729a4，fetch 超时）。复用 Thrusting，服务器按玩家上报的推进状态计时，0.6 秒无更新失效；每人暂定每秒 0.02 点。HUD 展示喷气人数与总耗气。专项 PlayMode 31/31 通过（20261221T104558Z-b9c661），多人实机未验。Semantic-Diff: changed。

## Space 变轨

按对局时钟触发三轮预警和推移，复用扶手、胶囊和污染附着判定。联机由本机控制自身位移，服务端处理污染物与工具并通过已有快照同步。双人实机验证待完成。

进入 Space 时切换至 StationHum，停止大厅配乐与冲刺鼓点。变轨提前 10 秒提示，提前 5 秒播放语音，辐射和陨石提前 15 秒播放英文广播。高速撞墙由本机检测，联机服务端按变轨时段去重并扣血。

## Space 驾驶台配电

B 舱运行时生成待机终端和带风扇的净化器，按 E 在本机掀盖后通过准星操作实体开关。离线与服务端共用 SpacePower，通过 ItemSync 请求换电，Facilities 的太空状态快照同步供电与冷却。地面地图不安装控制台。配电规则已通过独立 NUnit 方法验证，场景与双人效果待验证。

胶囊以局部光照区分供电，保留独立占用图标。配电箱复用 IndustrialHatchMetal 纹理，采用无字盖板和转轴拨杆。回电由离线对局或服务器逐颗核对来源和位置，复用抽吸结算并向客户端同步移除。场景与双人测试待验证。

### 太空生命值、空气与漏气

太空地图已接入本地低生命值反馈、共享空气分级提示与离线及服务端漏气牵引。C# 编译与独立规则检查通过，Unity 实机和双端表现待验证。

### 太空状态图形与医疗终端

空气、生命和尿意采用动态图形及数值。AED 加入终端过渡和局部镜头反馈，D 舱制氧机在运行时增加装饰及供电指示。沿用既有交互与同步数据。独立 C# 编译通过，Unity 定向 PlayMode 运行 100 秒超时，未取得用例结果，双端画面待验。

太空房间兼容性。保留六参数 SpaceStatusRpc，新增 SpacePowerRpc 单独发布配电。旧服不启用配电与变轨，沿用原制氧。全部房间服务更新后可移除 HasSpacePower 兼容判断。Mac 开发版和 Editor 程序集均已核对接收方法 1579972538。

太空 F6 测试请求支持开发版专用服务器和 Host。请求限玩家自己的角色，沿用原 RPC。课程服务器需更新后再做双端验收。

太空变轨撞击通过角色碰撞法线判断，固定舱体构件无需支持污渍附着。离线 PlayMode 测试 ManeuverHitsSolidFittingOnlyOnce 通过。

太空第 03 章已校正移动、舱室和避险说明，增补配电、净化和变轨记录。清洁刷移入 D 舱工具柜，太空练习改为开柜取用。收藏及教程 EditMode 7/7、定向 PlayMode 3/3 通过，完整画卷交互待实机验证。

太空 HUD 复用 RoundDial 及铃铛，只标注辐射和陨石，变轨保留预警。船员日志从实时状态生成四项建议，小地图随选中步骤定位。生存指南的警报条目已同步，未变更计时、网络或结算规则。
