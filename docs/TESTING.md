## 交互目标可见性

- Palace 原物件回归使用 `PalaceContactAudit;PalaceFloatAndRiserContactsResolveOnTheActualSurfaces;RepairToolsAreInsideSeparateCabinetsAndRequireOpening;InvisibleTargetsHaveSelectableTextAndSharedStateSoundsPlayOnce;TutorialPlayTests.Exercises`。检查维修点没有可见的原型球或圆柱、螺丝刀沿用原拾取碰撞体、吊灯白边不包含墙壁开关、冲水维修指向按钮。逐条立管检查 E 关阀和扳手 F 维修目标，分别从立管和检修夹层侧壁验证浮球局部白边与维修。全场景跨房间扫描临时关闭宫殿房间剔除，单独的物件测试和 `PalaceVisibilityTests` 保持正常剔除。

- 使用图形设备运行 `python scripts/unity.py test-playmode --test-filter "InteractionVisibilityTests;GraphicHudTests;WardrobeDrawerDoesNotToggleDoorAndClothesCanBePutAway;TheDetainedTakesTheMopOutOfOtherHands;SpaceHandrailTests;PalaceTaskFeedbackTests;TutorialPlayTests"`。查看日志中的 `AUDIT` 注册数量、`OUTLINES` 检查次数与 `EDGE` 新增白色像素数。Smoke 可为零。
- `BuildScenes` 加载构建列表中的项目场景。排除库存、已拾取物品、未呈现的任务、没有持有人时的夺取操作及已禁用的维修区域。逐批分配宫殿任务，模拟维修故障与垃圾袋露出，检查目标附近的有效渲染器，包括内外浮球。每张有交互的地图至少抽取一个目标，太空扶手逐个检查，在同一帧比较主相机启用与关闭描边的图像。模型检查与抽样渲染不代表所有角度、状态及实际按键路径都已测试。
- 宫殿 WC 洗手台前向下看供水阀，核对图形提示、准星焦点、描边与实际关水一致。转身后提示消失。扳手 F 应维修进水接头，不得再次开阀。任务步骤另看 `EveryTargetAnswersWhereItLooksLikeIt` 的 `AIM` 和 `UNSEEN` 日志。

## 2027-01-02 联机语音

- 在启用音频的 Windows 环境运行 `python scripts/unity.py test-playmode --test-filter "VoiceChatTests|GameAudioTests|DressingRoomTests|ArchivePlayTests"`。核对 UGS 配置的 Keys 与 Values 一一对应，缺项、截断及空白值都应拒绝。单独静音期间移到墙后，在上次射线检测后 0.1 秒内解除静音，首帧即应用低通，30 毫秒时音轨音量约 0.064，淡入完成后约 0.32。
- 四人重连探针让前三人保持对第四人的静音，直到第四人离开。移除旧身份时应同时移除静音记录。真实 Vivox 验收还需检查音轨创建失败时保留原生混音，恢复后重建独立音轨，无双声，换房后不再重试旧音轨。

- 语音遮挡回归包含在 `GameAudioTests` 和 `VoiceChatTests`。检查宫殿及监狱的墙、宫殿门、准备房隔间和太空舱门。地图生成器若更换墙体名称、门层级或碰撞层，同步复核 `VoiceAcoustics.Barrier`。在启用音频的机器上核对日志 `VOICE_FILTERS`，用非语音测试信号比较 80、1000 和 7500 Hz 在头盔及遮挡滤波前后的幅度。音频设备未运行时不可将该项计为通过。
- 联网验收时确认 `--voice live` 双端已建立远端音轨。双机实听关门、开门、隔间内外、进出太空舱及 12 米外返回，检查无双声、无音量跳变，F4 逐人静音与全局静音仍然有效。太空结算时应恢复普通全房语音。

- 无需 Vivox 的满房回归使用 `python scripts/server.py <exe> --voice rejoin`。一个本地专服和四个独立客户端按序进房，检查各端的身份映射与第四人的角色，测试逐人静音开关。第四人断开后，其他三人确认旧身份、旧角色已失效，第四人用同一测试身份再次加入。全员进入会合，再让领队离开，检查下一名玩家接任、其余三端换号和服务端清房。每个进程只写自己的完成标记。检查 Artifacts 对应目录的 summary.json 和各自日志。建议连续运行三次。此测试使用真实 NGO 连接，但不登录语音服务，不发送音频。

- 依赖使用 Unity 官方注册表的 `com.unity.services.vivox@16.14.0`，许可见包内 LICENSE.md（Unity Terms of Service）。登录有该项目权限的 Unity 账号，在 Project Settings → Services → Vivox 核对生产环境的 Server、Domain、Issuer。使用 Unity Authentication，关闭 Test Mode，不提交本地 Settings.json 或签名密钥。更改配置后重新构建。游戏服务器与客户端都需要包含新的 LobbyRoom RPC。
- 运行 `python scripts/unity.py test-playmode --test-filter "VoiceChatTests;VoiceListenerFollowsCameraRotationButKeepsPlayerPosition;VoiceRoomBindsTheSenderOnlyOnce;GameAudioTests;ArchivePlayTests;HostRoomWaitsForPlayersThenSpawnsTheOutfitOnTheChosenMap"`。这些测试不打开麦克风。用两组模拟能量验证声波历史隔离、衰减与输出淡入，用准备房相机验证转头改变方向、镜头拉远不改变听者位置。云端接通后另测两人交替轻声和大声说话、第三人称转身、切换频道及解除静音时的实际听感。
- 用 `python scripts/unity.py build-windows --no-deploy` 构建本地开发版。执行 `python scripts/server.py <exe> --voice room`，专服和两个客户端通过 localhost UDP 验证成员映射、会合、领队退出换号和清房，使用测试身份，不调用 Vivox。改用 `--voice live` 让两端静音登录 Vivox，验证两人进入普通频道和空间频道。核对三个进程的报告及日志。云端测试仍不能证明真实音频质量。
- 双机戴耳机实测。联机准备时按住 T，松手、失焦、进入输入框均应停止发声。进入会合后在 2、6、12 米与不同楼层对比响度，转头核对左右声道和远端声波。检查 F4 语音音量、全局静音、自由麦、关麦及逐人静音。换图和结算后再进房，确认没有残留语音。验证拒绝麦克风权限、网络中断与恢复、跨房间隔离。断开语音不应中止对局。

## 2026-12-23 图形化交互提示

- 双手栏回归用 `GraphicHudTests`。核对准备房、宫殿、监狱、太空及其余带手栏的场景截图。对照 `shared-model.png` 和 `remaining-uses.png`，确认共用模型的名称、卷纸余量分别在对应的手上方。另在宽屏中检查准备房长按进度、太空扶手蓄力和任务距离，不应覆盖手或键帽。

- 关闭同工程 Editor，执行 `UNITY_NOGRAPHICS=0 NATURECALLS_CAPTURE_PATH=$PWD/Artifacts/GraphicHud python3 scripts/unity.py test-playmode --test-filter 'GraphicHudTests;PalaceTaskFeedbackTests;ActiveHandTests;PalaceInteractionRegressionTests;PalaceTaskTests'`。查看 `Artifacts/GraphicHud`：`icons.png` 是全部物品图标（`icons.txt` 按行列给出名称），其余为指向、持物和手记画面。
- 手测：指向物品、柜门、马桶、任务设施，应出现白色描边且模型不变色。双手已满或缺工具时描边变淡，此时按 E 双手栏抖动变红。指向物品时，将要接住它的那只手出现半透明预览。
- 按 Tab，键帽跟随当前手移动。按住 E，键帽外圈逐渐填满后进入投掷瞄准，此时显示 Esc 取消。长按任务设施或清扫时，准星外圈显示进度。
- 任务动作：手记从左到右显示空手或工具、动作、对象。「更换桌布」依次为拿餐具、空手取下、铺设、空手抹平、空手调整。瞄准长餐桌任一侧的桌布垂边都应选中桌布，桌上杯盘仍优先拾取。手里拿着别的东西时桌布描边变淡，空着的手旁出现动作图标，Tab 键帽跳动；双手都占用时放下（E）跳动。
- 需要长按的 E、F 键帽外有圆环，按住时填满；短按的没有圆环。准星对准需要长按的目标时出现淡色空圆环，画面上不应出现「长按」「按住」字样（操作说明页除外）。
- 手记选中任务后应有一句当前步骤和「第几步，共几步」，下一步的位置默认标出菱形和距离，转身后改为准星旁的箭头；完成一项后自动转到下一项，Backspace 收起。
- 大厅地图门：瞄准把手短按 E，镜头应转到三张地图正前方；途中按 WASD 立即恢复行走。
- Palace 道具按 F 使用。万能钥匙图标旁的锁和开锁标记随剩余次数消失。
- 任务反馈：`PalaceTaskFeedbackTests` 逐步执行全部任务，要求每一步画面有变化，并从站位向目标投射视线，要求至少一半落在可见模型上的视线能选中目标。每步前后画面写入 `Artifacts/GraphicHud/steps/<任务>.png`，改任务外观后须看图。
- 悬空检查：`python3 scripts/unity.py test-editmode --test-filter PalaceFittingsTests`，要求每个灯开关、冲水按钮、厕纸架和门把手都贴着支撑面。移动墙、门或柜子后先运行 `python3 scripts/unity.py palace-fittings`。
- 修理吊灯：中途多按几次开关，手记应退回「关闭吊灯电源」或「恢复吊灯供电」，仍能做完（`ChandelierCanBeFinishedAfterStraySwitchPresses`）。
- 手测短按与长按：任务期间对床、窗帘、椅子短按 E 使用家具，长按 E 执行任务；完成一步时准星上方出现对勾。
- 任务奖励：完成一项任务，中央弹出带金色放射光的道具图片并飞向落点，道具上方有金色光束和地面光晕；拾起后光束熄灭，再放下不会重新亮起。手记已完成任务旁显示所得道具。看 `reward-gift.png`、`reward-beam.png`。
- 鎏金刮铲：第一项任务的奖励，对准粪便按住 F，清掉 1 米内的干湿粪便，用一次就消失（`ScraperClearsOneSpotWetOrDryAndIsSpent`）。联机时确认双方都看到粪便消失、次数一致。
- 敲钟与喷射：`PalaceBellTests` 检查每次敲钟的应做数量和时长、预兆可走动、喷射留痕、原地打转、从马桶上顶飞、撞门、撞人、眩晕、五件奖励和 1500 份粪便的帧时间，画面写入 `Artifacts/PalaceBell`。手测：不做任务等到 8:00，听到钟声后肠道沸腾、画面四周收缩，3 秒后镜头拉到身后开始冲；鼠标和 A、D 只能转向。
- 清屎奖励手测：宽头拖把一下清一片；喷壶只在面前有干粪便时可用；银龟放下后自己爬；印章需两人，盖完颜色变成对方的，小地图同步变色。
- 本机双客户端：`python3 scripts/multiplayer.py <player> --palace` 除任务、眩晕、结算外，还检查双方同时喷射、喷痕份数一致、客户端领取四件奖励并使用印章和银龟。
- 联机手测：双方同时听到钟声，各自只因自己欠任务而喷；对方看到的喷射者位置、喷痕、银龟和次数与本人一致；喷射途中有人退出不影响其他人。
- 太空、监狱检查底部提示不与双手栏重叠。

## 2026-12-23 建房返回与三图操作说明

关闭同工程 Editor，运行 `$env:UNITY_NOGRAPHICS='0'; python scripts/unity.py test-playmode --test-filter 'ControlsOverlayTests;CompartmentLeaveRestoresOfflineCamera;CompartmentCreateOpensRoom;ToiletLobbyCreateOpensRoomPageWithCodeAndPlayers;LobbyExitInterruptsOpening' --timeout 1200`。

建房后直接关闭面板应保留房间并控制联机角色。离房后立即关闭或回到入口再关闭，均应恢复原隔间视角和移动。宫殿、监狱、太空各按两次 Esc，检查操作说明完全遮挡玩家 UI，收起后恢复。手测时同时检查持物栏、任务提示和维修进度。

## 2026-12-23 乐池与声音反馈

关闭同工程 Editor。在有图形环境的 PowerShell 运行 `$env:UNITY_NOGRAPHICS='0'; python scripts/unity.py test-playmode --test-filter 'GameAudioTests;ToiletLobbyCreateOpensRoomPageWithCodeAndPlayers;ToiletingViewTests;ToiletLobbyLooksBlendToWaterAndReturnWithoutConnecting;PalaceInteractionFeedbackTests;SpaceAudioFollowsWarningsStormImpactAndBreach;EachCabinPlaysTransitInBothDirections' --timeout 1800`。

- 核对资源解码、波形峰值与循环接缝，检查 ORCHESTRA_OUTPUT 记录。控制音效至零时仍应采到配乐。测试暂存并恢复本机音量偏好。
- 按[清单](AUDIO.md)逐场试听。F4 面板不应解锁镜头或暂停，重启客户端后复查音量。按住移动、清扫并连续切换菜单，检查是否有堆音和爆音。
- 双端分别准备、开门、拾物、冲水并重开两轮。检查本人操作只播一次，远处不放大，离房后不重复播放。检查并列第一和不同面积时各端选曲，太空提前结束也应等排名。测试点名、疼痛、末十秒和结算间的过渡。

## 2026-12-22 Palace 出生、补给和反馈

- 关闭同工程 Editor，执行 `python scripts/unity.py test-editmode --timeout 1200`。在有图形环境的 PowerShell 执行 `$env:UNITY_NOGRAPHICS='0'; python scripts/unity.py test-playmode --test-filter 'PalaceTaskTests;PalaceInteractionRegressionTests;PalaceTaskAssignmentTests;PalaceControlsToggleOncePerEscapeAndBlockWalking;PortionTests;PalaceTests;PalaceRoundTests;PalaceActionTests' --timeout 1800`。
- 在单人和双端分别重开多轮，检查出生点分散、净空、主客端位置一致。检查床、衣柜和花瓶跨轮变化，重置单项时目标保持。核对冬园鲜花、杂物间架上水壶和浴室柜内卷纸，移走物品后复核定位。检查枯花移除、废物点出现花束、换花与摆正状态。
- 无道具影响时主动排便计时 5 秒。观察单次蠕动波用时 1.2 秒，服用道具后核对原倍率。

## 2026-12-22 Palace 原物件与任务复用

- 关闭同工程 Editor，执行 `python scripts/unity.py test-playmode --test-filter "PalaceTaskTests;PalaceTaskAssignmentTests;PalaceInteractionRegressionTests;PalacePlantersAndThronesClearTheirNeighbours;CabinetsMoveActualPanelsAndTapControlsWater;PalaceTests" --timeout 1800`，需图形环境，PowerShell 先设 `$env:UNITY_NOGRAPHICS='0'`。
- 检查 DI-03 椅面与椅背、占用、原位恢复，检查同局 KI-03、DI-04、DI-07 的柜锁、左右门扇、开关状态和提前关门后的提示。HA-06 需等实际摆件停止运动。地毯以露出家具的边缘为操作点。
- 双端手测一人开关餐厅柜、操作吊灯和水龙头，另一人确认状态同步。分别重置本地任务，检查另一端持有的共享物品及占用座位不被移走。沿入口、冬园和王座两侧步行检查通道。

## 2026-12-22 投掷接触、选图与 Palace 任务回归

- 在 DressingRoom 执行 OfflineCompartmentToPalace。选图时按 W，检查角色沿前方发生位移。核对 door-maps.png 和 door-selected.png，三个翻盖都要入镜。补测贴门时后退、左右平移与选定后重新行走。
- PalaceInteractionRegressionTests 检查同高度远处玩家、接触后的眩晕与去重。双端手测还需交换投手和被击者，分别从侧边掠过和正面命中。
- PalaceTaskTests 按 34 个任务逐步选择工具、可移动道具与目标。检查视觉提示对应的触发器，验证不同纸张高度和定位标记层级。TaskKeyboardPicksUpAndUsesDetergent 用模拟键盘执行短按 E 拾取与长按 F 使用。
- PalaceRoundTests 和 PortionTests 验证四向拖动、远近污物、停止和切手、跨楼层、作者豁免、减速倍率、圈色及清理回收。联机双端补测另一玩家观察清扫结果，检查不同身份色与断开后状态。
- PalaceReliefRequiresPantsAndBodyAlignmentAndFinishesOnItsTimer 与 HostUsesPalacePropsThroughServerRequests 检查离线和主机计时。保留提前提交拒绝和道具倍率检查。

## 2026-12-22 大厅、清理与马桶回归

- 短按 E 选图，检查门上三个小方盖，WASD 离开或 Esc 取消，重选后长按 E 出发。检查十字准星、指向物品的白色描边和底部双手栏。
- 分别用普通拖把、任务拖把长按 F 清理。中断、切手、清理后重复按键，检查清理结果与手中工具。联机复核主机验证。
- 检查任务池共有 34 项，每人抽 5 项。验证浴缸清洁后可直接注水、马桶堵塞不影响其他设备、Map2 可往返竖井。本文早期排水管网和维修用例仅作历史记录。

## 三图统一交互回归

1. 分别进 Palace、Prison 和 Space。确认初始倒计时为 10:00，监狱 08:00 已过仍能继续。暂停后恢复，切图重开，检查结算只出现一次。另测 Palace 多次排污仍持续至计时结束、监狱警戒、逃出、缺氧和全员倒地等原有提前结束条件。
2. 地面按空格起跳，空中再按不连跳，坐下后不能跳。太空空格上升、Ctrl 下降，扶手保留蓄力。滚轮缩放，Tab 切手，短按 E 拾放，持可投物长按 E 再松开，Esc 取消。F 使用工具，松开中断清洁。
3. 满足便意后按 C 入座，坐稳前再按 C 不排便。地面验证入桶、按住 F 取纸并擦净、E 起身。离开马桶按 C 直接就地排便。太空验证胶囊内外、V 排尿与制氧。
4. 检查 J 收放、数字选择、选中项的位置标记、任务进度、左右手、风险与生理提示。联机两端各操作一次，尤其复核结算前拒绝回房请求，结束后 Enter 和按钮都可回房。

## Palace 任务模型与交互

运行 `python scripts/unity.py test-playmode --test-filter "PalaceTask;HandFreedomTests;ActiveHandTests" --timeout 1800`。检查未分配道具隐藏、复位后子模型和材质可用、过道投放与地面接触、F 使用工具、空手 E 操作设施、Tab 换手、L 定位及 34 项任务验收。

## 宫殿、监狱与房间回归

使用同一份 Development Build。Windows 的 `<player>` 为 NatureCalls.exe 绝对路径。Unity Editor 串行运行，构建使用 `--no-deploy`，公网测试使用现有课程服务器。

```text
python scripts/unity.py test-playmode --test-filter "Palace;Prison;DressingRoomTests;ToiletingViewTests;HandFreedomTests;OverviewCollisionTests" --timeout 2400
python scripts/multiplayer.py <player> --palace
python scripts/multiplayer.py <player> --prison
python scripts/room_e2e.py <player> --broker <host:port> --scene Palace --full-round
python scripts/room_e2e.py <player> --broker <host:port> --scene Prison --full-round
```

本机宫殿双端检查五项任务分配和计时后，由主机推进至结算，客机请求回房。公网模式从 MapCatalog 读取场景编号，等待真实时钟、双方排名、客机请求返回、两人同处原房间、退出与空房回收。省略 `--full-round` 仅验证进图、外观与退出。遇到超时对照两端日志中的 `ROUND_SAMPLE` 和对应阶段的 marker，不能把进图成功记作整局通过。

帧率诊断在真实窗口下追加 `-map-shot-perf`，约 45 秒后退出，日志 MAP_SHOT_PERF 依次给出默认设置（含渲染上限）、原生分辨率，以及关闭抗锯齿、灯具阴影、全部阴影、降低渲染比例后的帧时间。宫殿出生点随机，诊断固定站在最大房间。追加 `-map-shot-mess 120` 改测粪便堆积，约 65 秒，看交替的 shown 与 hidden 之差，并把画面存到 `-map-shot-out`。宫殿遮挡剔除用 `-map-shot-cull`，约 4 分钟，逐房间和门洞对比剔除前后的画面，差异图存为 `*-cullNN-a/b.png`，随后交替测四处帧时间。测前关掉其他 Unity 进程，首尾两次 baseline 接近才可信。宫殿与监狱离屏截图可追加 `-map-shot-tour`，复核出生点、俯视和卷纸支架。检查镜头靠墙收回、转角与离墙恢复，工具初始位置、投掷落地、任务恢复和卷纸移走后的纸架。隔间测试用输入事件按 E 和点击，另查 `compartment-entry.png`、`compartment-room-overlay.png` 和 `toilet-lobby-room-page.png`。

## 2026-12-23 Palace 冬日花园回归

沿用下列紧凑版命令。新基准为 16 块地面、28 个开口、13 扇可操作门扇、35 项任务、41 个固定目标、69 件工具和 6 个搬放目标。重建检查门把手和门扇扫掠。查看 Artifacts/PalacePreview 下的 plan-*、swing-*、garden* 和 watering。旧版数量仅用于迁移对照。

- GardenLoopAndTwoWayTraffic 使用角色控制器按固定时间步走环路，另测双向交错和浇水区旁通行。该项只模拟身体占位。联机需另跑双进程探针。
- GardenWateringIsUnorderedLocalAndOncePerPlant 检查逆序、超距、实体遮挡、重复、手记计数及重置。PalaceTask_WG_01_CompletesAndPassesFiveChecks 走实际任务交互、HUD 和结算。
- Windows Development Player 的 `python scripts/multiplayer.py <NatureCalls.exe路径> --palace` 先核对随机五项和双方眩晕恢复，再显式为两端分配 WG-01。房主按西、中、东操作，客户端按东、西、中操作。逐步检查远端位置、个人进度、重复操作、完成事件和手记勾选。探针传送到操作点，并调用交互组件，真实输入、连续对抗和网络延迟需另行实测。

## 2026-12-23 Palace 紧凑布局回归（扩展前）

在 Windows 关闭当前项目的 Editor，使用 PowerShell。重建命令会通过 Unity API 保存场景，已有场景可直接从第二步验证。

1. `$env:UNITY_NOGRAPHICS='0'; python scripts/unity.py palace --timeout 1800`。检查 14 个地面、23 个开口、34 个任务、38 个固定对象、69 件工具、6 个搬放目标，复核 Artifacts/PalacePreview 下的平面和各室图。
2. `$env:UNITY_NOGRAPHICS='0'; python scripts/unity.py test-playmode --test-filter 'Palace' --timeout 1800`。CompactPalaceHasConnectedApproaches 用角色胶囊沿 0.25 m 网格分别检查两层可达范围，双梯另用实际角色走查。东廊检修口使用分段实体，允许通行，出生采样只用完整地板。CompactPalaceSupplyAndFixtureViews 生成 stock、parts、faucet 和 flush 图片。
3. 按[基准](records/palace-compact-baseline.md)核对每个 PalaceTask_*_CompletesAndPassesFiveChecks 结果。用例在操作点附近摆放测试角色并调用真实交互和判定。路径检查和交互检查互补，不能据此声称每条路线均以人工第一人称走完。
4. 以同一工作树构建 Windows Development Player 后执行 `python scripts/multiplayer.py <NatureCalls.exe路径> --palace`。核对两个进程的独立任务、砸晕与恢复、双人结算、返回大厅及清理报告。探针使用回环网络和加速结算，不能代替异机、Relay 或真实时长验收。

## 2026-12-23 建房返回与三图操作说明

关闭同工程 Editor，运行 `$env:UNITY_NOGRAPHICS='0'; python scripts/unity.py test-playmode --test-filter 'ControlsOverlayTests;CompartmentLeaveRestoresOfflineCamera;CompartmentCreateOpensRoom;ToiletLobbyCreateOpensRoomPageWithCodeAndPlayers;LobbyExitInterruptsOpening' --timeout 1200`。

建房后直接关闭面板应保留房间并控制联机角色。离房后立即关闭或回到入口再关闭，均应恢复原隔间视角和移动。宫殿、监狱、太空各按两次 Esc，检查操作说明完全遮挡玩家 UI，收起后恢复。手测时同时检查持物栏、任务提示和维修进度。

## 2026-12-23 乐池与声音反馈

关闭同工程 Editor。在有图形环境的 PowerShell 运行 `$env:UNITY_NOGRAPHICS='0'; python scripts/unity.py test-playmode --test-filter 'GameAudioTests;ToiletLobbyCreateOpensRoomPageWithCodeAndPlayers;ToiletingViewTests;ToiletLobbyLooksBlendToWaterAndReturnWithoutConnecting;PalaceInteractionFeedbackTests;SpaceAudioFollowsWarningsStormImpactAndBreach;EachCabinPlaysTransitInBothDirections' --timeout 1800`。

- 核对资源解码、波形峰值与循环接缝，检查 ORCHESTRA_OUTPUT 记录。控制音效至零时仍应采到配乐。测试暂存并恢复本机音量偏好。
- 按[清单](AUDIO.md)逐场试听。F4 面板不应解锁镜头或暂停，重启客户端后复查音量。按住移动、清扫并连续切换菜单，检查是否有堆音和爆音。
- 双端分别准备、开门、拾物、冲水并重开两轮。检查本人操作只播一次，远处不放大，离房后不重复播放。检查并列第一和不同面积时各端选曲，太空提前结束也应等排名。测试点名、疼痛、末十秒和结算间的过渡。

## 2026-12-22 Palace 出生、补给和反馈

- 关闭同工程 Editor，执行 `python scripts/unity.py test-editmode --timeout 1200`。在有图形环境的 PowerShell 执行 `$env:UNITY_NOGRAPHICS='0'; python scripts/unity.py test-playmode --test-filter 'PalaceTaskTests;PalaceInteractionRegressionTests;PalaceTaskAssignmentTests;PalaceControlsToggleOncePerEscapeAndBlockWalking;PortionTests;PalaceTests;PalaceRoundTests;PalaceActionTests' --timeout 1800`。
- 在单人和双端分别重开多轮，检查出生点分散、净空、主客端位置一致。检查床、衣柜和花瓶跨轮变化，重置单项时目标保持。核对冬园鲜花、杂物间架上水壶和浴室柜内卷纸，移走物品后复核定位。检查枯花移除、废物点出现花束、换花与摆正状态。
- 无道具影响时主动排便计时 5 秒。观察单次蠕动波用时 1.2 秒，服用道具后核对原倍率。

## 2026-12-22 Palace 原物件与任务复用

- 关闭同工程 Editor，执行 `python scripts/unity.py test-playmode --test-filter "PalaceTaskTests;PalaceTaskAssignmentTests;PalaceInteractionRegressionTests;PalacePlantersAndThronesClearTheirNeighbours;CabinetsMoveActualPanelsAndTapControlsWater;PalaceTests" --timeout 1800`，需图形环境，PowerShell 先设 `$env:UNITY_NOGRAPHICS='0'`。
- 检查 DI-03 椅面与椅背、占用、原位恢复，检查同局 KI-03、DI-04、DI-07 的柜锁、左右门扇、开关状态和提前关门后的提示。HA-06 需等实际摆件停止运动。地毯以露出家具的边缘为操作点。
- 双端手测一人开关餐厅柜、操作吊灯和水龙头，另一人确认状态同步。分别重置本地任务，检查另一端持有的共享物品及占用座位不被移走。沿入口、冬园和王座两侧步行检查通道。

## 2026-12-22 投掷接触、选图与 Palace 任务回归

- 在 DressingRoom 执行 OfflineCompartmentToPalace。选图时按 W，检查角色沿前方发生位移。核对 door-maps.png 和 door-selected.png，三个翻盖都要入镜。补测贴门时后退、左右平移与选定后重新行走。
- PalaceInteractionRegressionTests 检查同高度远处玩家、接触后的眩晕与去重。双端手测还需交换投手和被击者，分别从侧边掠过和正面命中。
- PalaceTaskTests 按 34 个任务逐步选择工具、可移动道具与目标。检查视觉提示对应的触发器，验证不同纸张高度和定位标记层级。TaskKeyboardPicksUpAndUsesDetergent 用模拟键盘执行短按 E 拾取与长按 F 使用。
- PalaceRoundTests 和 PortionTests 验证四向拖动、远近污物、停止和切手、跨楼层、作者豁免、减速倍率、圈色及清理回收。联机双端补测另一玩家观察清扫结果，检查不同身份色与断开后状态。
- PalaceReliefRequiresPantsAndBodyAlignmentAndFinishesOnItsTimer 与 HostUsesPalacePropsThroughServerRequests 检查离线和主机计时。保留提前提交拒绝和道具倍率检查。

## 2026-12-22 大厅、清理与马桶回归

- 短按 E 选图，检查门上三个小方盖，WASD 离开或 Esc 取消，重选后长按 E 出发。检查十字准星、物品名、左右手框和右下角操作说明。
- 分别用普通拖把、任务拖把长按 F 清理。中断、切手、清理后重复按键，检查清理结果与手中工具。联机复核主机验证。
- 检查任务池共有 34 项，每人抽 5 项。验证浴缸清洁后可直接注水、马桶堵塞不影响其他设备、Map2 可往返竖井。本文早期排水管网和维修用例仅作历史记录。

## 三图统一交互回归

1. 分别进 Palace、Prison 和 Space。确认初始倒计时为 10:00，监狱 08:00 已过仍能继续。暂停后恢复，切图重开，检查结算只出现一次。另测 Palace 多次排污仍持续至计时结束、监狱警戒、逃出、缺氧和全员倒地等原有提前结束条件。
2. 地面按空格起跳，空中再按不连跳，坐下后不能跳。太空空格上升、Ctrl 下降，扶手保留蓄力。滚轮缩放，Tab 切手，短按 E 拾放，持可投物长按 E 再松开，Esc 取消。F 使用工具，松开中断清洁。
3. 满足便意后按 C 入座，坐稳前再按 C 不排便。地面验证入桶、按住 F 取纸并擦净、E 起身。离开马桶按 C 直接就地排便。太空验证胶囊内外、V 排尿与制氧。
4. 检查 J 收放、数字选择、选中项的位置标记、任务进度、左右手、风险与生理提示。联机两端各操作一次，尤其复核结算前拒绝回房请求，结束后 Enter 和按钮都可回房。

## Palace 任务模型与交互

运行 `python scripts/unity.py test-playmode --test-filter "PalaceTask;HandFreedomTests;ActiveHandTests" --timeout 1800`。检查未分配道具隐藏、复位后子模型和材质可用、过道投放与地面接触、F 使用工具、空手 E 操作设施、Tab 换手、L 定位及 34 项任务验收。

## 宫殿、监狱与房间回归

使用同一份 Development Build。Windows 的 `<player>` 为 NatureCalls.exe 绝对路径。Unity Editor 串行运行，构建使用 `--no-deploy`，公网测试使用现有课程服务器。

```text
python scripts/unity.py test-playmode --test-filter "Palace;Prison;DressingRoomTests;ToiletingViewTests;HandFreedomTests;OverviewCollisionTests" --timeout 2400
python scripts/multiplayer.py <player> --palace
python scripts/multiplayer.py <player> --prison
python scripts/room_e2e.py <player> --broker <host:port> --scene Palace --full-round
python scripts/room_e2e.py <player> --broker <host:port> --scene Prison --full-round
```

本机宫殿双端检查五项任务分配和计时后，由主机推进至结算，客机请求回房。公网模式从 MapCatalog 读取场景编号，等待真实时钟、双方排名、客机请求返回、两人同处原房间、退出与空房回收。省略 `--full-round` 仅验证进图、外观与退出。遇到超时对照两端日志中的 `ROUND_SAMPLE` 和对应阶段的 marker，不能把进图成功记作整局通过。

宫殿与监狱离屏截图可追加 `-map-shot-tour`，复核出生点、俯视和卷纸支架。检查镜头靠墙收回、转角与离墙恢复，工具初始位置、投掷落地、任务恢复和卷纸移走后的纸架。隔间测试用输入事件按 E 和点击，另查 `compartment-entry.png`、`compartment-room-overlay.png` 和 `toilet-lobby-room-page.png`。

## 客户端渲染管线与启动检查

手动打包和脚本打包都会运行 `ScenePipelineBuildCheck`。准备房和宫殿通过 `LobbyLighting` 在运行时切换管线。若构建提示遗漏场景引用的 URP 资产，执行 Unity 菜单 `NatureCalls/Rendering/Include Scene Pipelines`，核对 Build Settings 中已启用的场景，再打包。构建日志应同时列出 `PlaygroundPipeline` 和 `PalacePipeline`，并包含 `ScreenSpaceAmbientOcclusion.shader`。

Unity 6000.3.26f1 的场景依赖收集可以保留 SSAO 资源，但仍可能裁掉 Forward+ 灯光变体。请在 Project Settings > Quality 保留目标平台可用的 Palace 画质档并绑定 PalacePipeline，默认 Standalone 仍为 Ultra。构建检查同时核对管线收集和画质引用。验证时用相同机位、分辨率与相机离屏渲染对照编辑器，检查宫殿楼梯、壁灯和准备房墙面照明。分别追加 `-force-d3d11` 和 `-force-d3d12` 可对照图形后端。

在 Windows 上用新包分别运行以下参数，将 `<scene>` 替换为 `DressingRoom` 和 `Palace`，输出文件使用不同的绝对路径。

```text
-map-shot Assets/Scenes/<scene>.unity -map-shot-out <png> -map-shot-offscreen -logFile <log>
```

确认进程正常退出、PNG 已生成、日志有 `MAP_SHOT_OFFSCREEN` 且无 SSAO 资源缺失或异常。隐藏窗口可能跳过绘制，仅启动进程不足以验证渲染。

## 共用操作与太空例外

太空小地图：依次从 B 舱进入 A、C、D，确认高亮舱室和白色朝向箭头跟随玩家，转向时舱室不旋转。检查蓝色盾标、队友身份色及漏气高亮。选中任务后上下移动，核对距离和高度提示。

太空 HUD：在 16:9 和宽屏下按 J 展开或收起任务，检查状态栏在任务下方，右上定位图无遮挡，左上长按 Q 有效。单人第 4 项显示练习状态。双端让另一人失去行动能力，按 4 检查定位指向伤员，复苏后标记消失。第 3 项按漂浮尿液、漂浮粪便、附着及干燥状态提示清理方式。选择任务后距离应固定在右上小地图下方，转身不移动。长按 F 吸取漂浮粪便，核对原排出者面积减少且储尿量不变，附着后只能刷洗。

太空尿意提示：离线和联机分别在尿意 29 时按 V，应显示“尿意不足”，不排出、不回收；达到 30 后按 V 应直接排尿，无需脱裤。主机和客机分别等自己的尿意满值，确认左侧尿意条显示 10 至 1 秒，自动排尿后清除倒计时。再试满值期间在胶囊内按 V，确认立即恢复常规提示，原倒计时到点不会再排一次。

用 `python3 scripts/unity.py test-playmode --test-filter 'HandFreedomTests;PalaceRoundTests.PalaceWasd;PalaceRoundTests.PalaceRelief;SpaceMapV2FlightTests;SpaceMapV2CapsuleTests;SpaceEngineeringTests'` 联测左右手、WASD、如厕门槛、太空 V 键和制氧。太空回收量只来自尿液，排便和吸取漂浮粪便不能增加制氧资源。宫殿按 V 不应改变如厕状态。

## 分段排便

用 `UNITY_NOGRAPHICS=0 python3 scripts/unity.py test-playmode --test-filter 'PrisonGameplayTests.SegmentsAndPain;PortionTests'` 检查身体面板与倒灌颜色。监狱用固定状态渲染 `Artifacts/PrisonPreview/gameplay-bowel.png` 和 `gameplay-pain.png`。核对弧光、出口圈和腹痛横幅，确认不挡点名与越狱进度。三份倒灌用例检查配色编码、冲后清零及两名原主的渲染颜色。双端人工验证时让两位不同颜色的玩家依次使用同一马桶，对照落地、桶内和结算颜色。

运行 `python3 scripts/unity.py test-editmode --test-filter 'BowelTests;BowlTests'` 验证生成批次、蠕动、便意、擦拭、强排、双栈与面积。

运行 `python3 scripts/unity.py test-playmode --test-filter 'PortionTests;ToiletingTests;ToiletingViewTests;BowlViewTests;VersusHudTests'` 验证真实输入门槛、移动排出守恒、倒灌归属、疏通、干燥和跨玩家清洁。Transit 测试助手推进真实模拟，Host 结算测试使用真实时长。

## Palace 联机任务回归

使用同一份 macOS 开发版执行 `python3 scripts/multiplayer.py Builds/macOS/<build-id>/NatureCalls.app --palace`。房主和普通客户端从大厅进入白金汉宫，检查双方均已生成两个玩家，各自的五行任务 ID 与本地玩家分配一致，计时同步推进后分配不变。两端列表允许不同。报告见 Artifacts 对应目录的 summary.json。PlayMode 的 ClientStartsTasksOnceWhenSharedRoundBegins 另行验证重复 Playing 快照不会重置任务。

## Palace 观展人清理与五项随机任务测试（2026-12-17）

原始 PR 验证（新增客户端回归之前）：`PalaceTaskTests`（37 项任务逐项正常完成、未完成拒绝、错误操作、重置、重复触发，另含定义绑定与 BA-01 现有输入链路）和 `PalaceTaskAssignmentTests`（固定种子随机五项不重复、相同种子复现、新一局重抽、UI 刷新/重生不重抽、五项同时任意顺序自动验收、任务栏手写字体/左上布局/复选框/划线动画只播放一次/刷新持久化、场景无观展人与旧任务板残留）合计 44/44 通过。`PalaceTask` 最终 44/44、`Palace` 过滤 PlayMode 90/90、EditMode 130/130、PlayMode 全量 296/299（3 项既有忽略）通过。观展人清理删除 `Observer`、`ObserverEye` 资源、巨眼/怀疑值 UI、观展人音效和旧任务板；任务栏为左上角五项清单。未接入多人任务同步，未人工验收动画观感与完整手部操作。

## 太空大厅、移动与如厕测试（2026-12-15）

太空 AED 监护界面。联机救援时检查左侧网格和扫描线刷新，未恢复时四项数值为 --。故意将 01 拖至 02，听低音且进度不变。依次正确贴好两片，听单音和双音，确认前队友仍无法行动。点击确认，收到恢复状态后检查宇航员轻颤、心跳与吸气声。旧波形随扫描线替换，约 4.2 秒内逐项显示模拟读数。保持界面打开，确认队友可行动且监护不会自动关闭。点击退出监护，另一次按 Esc，检查视角恢复、音效停止。监护数据仅为游戏表现。

太空门与放下工具。B 舱分别往返 A、C、D，成功切换时本人听到一次气流声。开关胶囊门、应急舱门、工具柜和 AED 柜，听两组不同的开关声，联机让队友在近处和远处对比音量。停留不操作时应保持安静。拾取工具后在空旷处短按 E，成功放下与拾取的音效相同，仅本人听见。空间不足被拒、蓄力投掷、撞墙停止和安装钢板均不应播放放下声。

太空工具反馈。拾取工具、抓住扶手时应各响一次吸盘声，长按 E 投掷蓄力或抓握后按住空格应逐渐升调，释放后停止。持吸取装置按住 F 听吸气底声，吸到污染物时叠加液体声。启动 D 舱制氧，观察储罐气泡和面板分段指示灯随制氧结束而消失。F8 后安装钢板并持锤长按 E，检查四角各两次火花和敲击声，松手中断时不再触发新敲击。联机双方检查制氧动画与维修敲击，本地拾取、吸取及蓄力声只在操作者端播放。

太空灾难特效。F9 预警时查看四舱顶部红灯，辐射开始后观察紫色边缘噪点。进入 B 舱屏蔽舱并关门，绿灯应亮起且干扰减弱，开门后恢复。F10 在预警结束后轻微震动，舱顶落出两拨火花。撞击结束出现破洞，白色气流应朝洞口汇聚，维修完成后消失。F8 也可单测破洞。检查结算后停止、回到大厅无残留。双进程脚本检查警报状态、舱内外保护差异、震动和漏气启停，实际画面及听感需在窗口中验收。

太空推进反馈。用 WASD、空格和 Ctrl 飞行，Shift 不下降，检查本地喷气声和轻微视角扰动。松键约 0.25 秒后应静音并回稳，扶手借力、静止和队友移动不触发本机喷气。

太空交互：离线与联机分别瞄准扶手、舱门与工具，核对仅目标描边，手栏提示操作，维修与刷洗观察准星进度环。

太空音效试听。进入太空地图后确认背景音淡入。F9 检查预警、辐射声、关门避险时的衰减以及解除提示。F10 检查预警、撞击、金属震动、破裂和漏气顺序。靠近破洞时气流声增强，修好后停止。结算和返回准备房后确认无残留。联机开发版由局域网房主触发，另一端也应听到一次。背景音乐由 GameAudio 播放 Orchestra/Space，不叠加 StationHum.mp3，其余七段效果在 Assets/Resources/Audio/Space/Generated 中。自动测试覆盖导入和状态切换，听感另行手测。

太空结算验收。单人练习按 F6，或局域网两人分别按 F6，全员倒地应立即结束任务。有队友能行动时继续对局。时间归零且空气大于零、至少一人可行动时，含倒地者在内按剩余粪便面积升序排名，并列第一共同获胜。空气耗尽或全员倒地时任务失败，仍按同一规则公布个人排名与胜者。核对任务报告的原因、时间、空气和可行动人数。8 秒后返回准备房，联机保留房间并清除准备状态。双进程脚本缩短对局，验证双端收到两行升序排名并返回。离线单人倒地没有队友可救，会直接结算。

太空开发版倒地测试。分别使用局域网 Host 和已更新的开发版专用服务器（三位数房间号）验证。让两人进入对局，聚焦要测试的玩家窗口（编辑器点 Game），按 F6（Mac 可用 Fn + F6）。两端确认只有该玩家生命归零、停止移动并显示求救标记。重复按键不会复活。双进程脚本直接请求客户端倒地，键盘焦点另行手测。

太空救援手测。对准近处倒地队友身体，空手应提示去 B 舱拿 AED，持 AED 应显示「E 使用 AED 救援」。移开准星、隔墙或远离后提示应消失。按 E 后鼠标解锁，拖错编号应回弹。放好一片或两片均不应恢复生命，只有两片都放好后「确认电击」才亮起。按 Esc 取消再打开应重新开始。点击「确认电击」后，两端应看到目标生命为 30、标记消失，目标能移动，救援者能恢复视角控制。交换房主与加入者再测。此界面为虚构游戏交互。

B 舱 AED 手动验收（太空联机试验）。两人空手靠近红柜。关门时不能取走黄色 AED。客户端对准柜门按 E，双方都应看到门打开。两人同时对准 AED 按 E，只应有一人持有。持有人在空旷处按 E，确认物品停在视野前方，另一人可按 E 接手。再交换角色验证。此步不含复苏。双进程脚本直接调用交互请求，未模拟键鼠或同时争抢。

使用同一版本启动各端。全员完成会合准备后，由房主在地图门手选「太空」，长按门把手确认。随机地图应跳过该项。单人离线保留练习玩法。三位房间号需要课程服务器也部署含此地图的版本，再新开房间。

```sh
python3 scripts/unity.py test-playmode --test-filter 'HostLoadsSpacePreviewAndReturns|SpaceEngineeringTests|SpaceWallRepairTests|SpaceMapV2CapsuleTests|HostClicksPalaceInRemoteWaterMenu'
python3 scripts/unity.py build-macos --no-deploy
python3 scripts/multiplayer.py Builds/macOS/<build-id>/NatureCalls.app --space
```

PlayMode 的房主测试在右隔间布局下使用局域网房主，验证会合准备、地图门解锁、点击「太空」及选图确认，长按门把手需手动复测。用临时成员满足准备条件，转场后只生成一个玩家，计时缩短至 6 秒。双进程测试以本机 LAN 连接两个开发版，房主测试进程将本局缩短至 78 秒，检查出生位置、输入归属、相机、双方垂直位移、空气下降、胶囊外只有失禁的客户端角色扣 10 点生命、主动排便、胶囊开关门、胶囊内排尿与抽吸动画和留房返回。实际按键、扶手发射、舱门传送的远端观感及跨设备连接另行验收。正常启动时为 600 秒。

手动复测时，两端分别观察自己的便意和尿意。C 排便，V 排尿，E 开关胶囊门。胶囊内无需瞄准马桶。双进程测试直接发送玩家请求，使用测试初值与时间步加速失禁，另由房主 PlayMode 测试覆盖满值 9.9 秒及超过 10 秒、瞄准开门、胶囊内失禁不扣血。双进程客户端开柜、拾取装置，根据本端漂浮物瞄准并向服务器请求吸取。两端检查耗气加快、逐颗移除、回收量、清空后的耗气、制氧过程和剩余库存。另需手动验收长按 F、R 静置和 D 舱按钮两次 E 确认。

双进程还会投掷抽吸装置，分别触发辐射和陨石，检查舱内开门受伤、关门恢复保护、舱外总伤害、撞击期间未漏气和结束后受损舱播报。随后测试合作维修，由房主装板、客户端中断一次再持续维修，验证两端补丁和耗气恢复。手动测试时，局域网房主在开发版按 F8，按 HUD 指引找破洞。拿钢板按 F 对准，再由持锤者按住 F 三秒。短按 E 放下，长按 E 松开投掷，Esc 取消。钢板用完需重开一局。

太空自动事件试排。完整局不按测试键，倒计时 08:30、03:30、01:30 应开始辐射预警，06:00 开始陨石预警。预警均为 15 秒，辐射持续 10 秒，撞击持续 5 秒，撞击结束才随机损坏 A/C/D 中一舱。已有破洞或钢板已消耗时跳过陨石。自动预警距前一次成功触发不足 60 秒则跳过该次，不补发。双进程脚本只在测试房主上调整模拟开局时间，分别推进至前两次预警前半秒，不改变测试截止时间。后两次预警由离线 PlayMode 加速验证。

联机开发版仅局域网房主可按 F9 触发辐射、F10 触发陨石。两者都预警 15 秒。进入 B 舱应急屏蔽舱并关门，观察保护提示。建议先测 F9 再测 F10。已有破洞或钢板已消耗时需重开一局才能触发陨石。F8 单独测试维修时使用，事件期间禁用。

## 监狱回归（2026-12-14）

同机串行执行 Editor 命令。改生成器后先执行 `python3 scripts/unity.py prison`，验证目录中的规则引用、构建场景和七个坑位。单独复查可运行以下命令。

```sh
python3 scripts/unity.py test-editmode --test-filter PrisonTests
python3 scripts/unity.py test-playmode --test-filter Prison
python3 scripts/multiplayer.py Builds/macOS/<build-id>/NatureCalls.app --prison
```

PrisonTests 覆盖五种警戒来源、封锁、计次、裤腿、脏水、体型、步态容错、拉稀概率和结算。PrisonSceneTests 验证通路。PrisonGameplayTests 在真实场景中设置起点，以实际玩家请求、可控时间步和步态输入验证取勺、海报、破口、抖落、缺席、检查区域、实际入座与排便结算、冲石、踢入地漏、管网堵塞、清洁、推挤与逃出。截图由游戏相机和全部根 HUD Canvas（监狱 HUD 加通用身体面板）直接渲染到 `Artifacts/PrisonPreview/gameplay-{hud,roll-call,dig,crawl}.png`。

`--prison` 使用开发构建，两进程通过 localhost 大厅进入监狱。Client 请求取勺、揭海报并持续凿五下，Host 推进到首次点名结算。两端分别核对墙进度 5、碎石 1、警戒 70（两人缺席、海报揭开、一个牢房碎石）。再推进到下一次点名触发封锁，Client 请求回房，两端检查成员所在阶段与场景清理。同步标记仅协调检查时机。结果在 `Artifacts/*-multiplayer/{host,client,summary}.json`。默认探针仍走 Playground。两者均不覆盖 Relay 或真人整局操作。

## 模块回归（2026-12-14）

使用 ProjectVersion 指定的 Unity 6000.3.26f1，依次运行以下命令。不要在同一工程打开 GUI。构建后的两个进程测试均在本机执行。外部 Relay 不在默认测试中。

```sh
python3 scripts/unity.py validate
python3 scripts/unity.py test-editmode
python3 scripts/unity.py test-playmode
python3 scripts/check.py --require-generated
python3 -m unittest discover -s scripts/tests
python3 scripts/unity.py build-macos --no-deploy
python3 scripts/multiplayer.py "$app"
python3 scripts/server.py "$app"
python3 scripts/unity.py build-server
```

将 app 设为本次 macOS summary.json 的 build 路径。双客户端等待各自达到便意门槛，验证排出、归属和清洁。三进程专服使用软便固定样本，等入座授权后再发第二次 C。回房等待覆盖揭晓、测试回合、收尾及结算。日志位于各次 Artifacts 目录。

- FullToiletingAndGaitWorkOnStandardStall 在标准隔间替换配置并验证完整动作。
- BothDuctsAllowTravelInBothDirectionsAndRestoreStanding 和 LobbyLoadsMap2AndAllowsSewerRoundTrip 分别验证风道、竖井和连续维修。
- PortalTeleportsPlayerAndCarriedPaperExactly 在接缝处输入步幅，再调用触发回调核对人物与携带物位移。Map3Bowl 验证完整排便入盆。

2026-12-10 检修镜头/手写字体/选中状态/观察者低语：新增 PalacePresentationTests 检查低头后进入检修夹层的实际输出镜头及返回、全部 UGUI 共用字库、中文关键字形、状态必须选择及取纸自动收起、低语单次触发与非静音 PCM。完整 EditMode 90/90、Palace/维修/Host/大厅文字 PlayMode 41/41、Python 48/48、生成/Validate 通过；已检查换装和大厅手写字体截图。[证据与限制](design/palace-presentation.md)。

2026-12-10 Palace 下蹲与反馈：真实 Ctrl/A 输入覆盖三体型下蹲开柜后起身、低顶受阻可移动及移除后起身；验证无可见交互标记、文字切换及实际维修；柜门、冲水、拾取、观察者音效各触发一次、重复状态不重播且 PCM 非静音。完整 EditMode 90/90、相关 PlayMode 36/36、Python 48/48、生成/Validate 通过。[验证记录](design/palace-interaction-feedback.md)。

2026-12-10 Palace 夹层截图修复：新增单入口、关板拒绝穿越、开板后内外可达扶手、返回关板、六方向实体封闭和结构灰盒 Renderer 隐藏断言；复查原楼梯和巡逻/服务路线。生成/Validate、完整 EditMode 90/90、Palace/维修/Host PlayMode 34/34 通过，实际木地板和墙板渲染已检查。详见 [夹层修复验收](design/palace-plumbing.md)。

2026-12-10 Palace 统一供排水：新增守恒、下游容量、分级隔离、关水余水冲洗、独占维修与中断、只读客户端、Swift 入井/返回及其他体型拒绝；更新原有水桶回归为实际供水步进。完整 EditMode 90/90、Palace/维修/Host PlayMode 33/33、生成/Validate、Python 48/48 通过。详见 [供排水实现与证据](design/palace-plumbing.md)，真人与双设备未验收。

2026-12-10 步态修订：失衡改为有效起步间隔，撤销按住时长和单脚超时判定。规则检查等间隔但不等按住时长、长按不摔、绝对/比例容错、连续节奏失衡、停步重置与恢复。真实虚拟键鼠和 Host RPC 使用 0.30/0.70 秒起步间隔，详见 [步态失衡](design/palace-gait-balance.md)。

2026-12-10 Palace 步态失衡：GaitTests 覆盖时差容错、偏移/反向抵消、停稳恢复、单脚警告与倒地/净空/保护；PlayMode 通过虚拟 WASD 输入验证四方向移动、自动交替步伐保持平衡、失衡摔倒阻止移动与净空恢复（2026-12-16 起移动统一为 WASD），并保留倒地停止、持纸保留、三体型与净空等待覆盖。Host 经真实 同步组件 RPC 验证服务器长按计时、倒地拒绝坐椅及恢复。完整 EditMode 85/85，Palace/Host 最终 PlayMode 25/25，Python 48/48；证据和未验收项见 [步态失衡](design/palace-gait-balance.md)。

2026-12-09 Palace 如厕闭环第一阶段：PalaceReliefRequiresPantsAndBodyAlignmentAndFinishesOnItsTimer 覆盖真实 C/V 输入、脱裤及身体对准、固定时长、需求分别清空、污染分支、逐次擦拭、碗内纸、提裤冲水和蹲姿起身；HostUsesPalacePropsThroughServerRequests 增查有裤开始、提前完成、重复擦拭和提裤擦拭的服务器拒绝与结果共享。AccuracyTests 增加后续缺水冲水比例边界。PlayMode 65 通过、Relay 1 忽略，EditMode 74/74、Validate、Python 48/48；详细证据与未验收项见 [如厕闭环第一阶段](design/palace-toileting-flow.md)。

2026-12-16 WASD 修订后：PalaceWasdKeyboardWalksInFourDirectionsAndFallRecovers 与 PalaceWasdStrideCadenceAndLanding 用固定 100 Hz 虚拟输入验证 W/A/S/D 前后左右、斜向、自动交替迈步与左右脚抬起、按住时逐帧连续前进无停顿、短按与按住的行走距离、后退约 75% 速度、松键下一帧停止、落脚、墙体碰撞与下蹲；旧 A/D 交替节奏回归已由该组替换。2026-12-16 手部自由操作：HandFreedomTests 验证双键同时点按左右两个目标、双键水平拖动不触发脱裤且竖向拉动仍脱裤/提裤、长按充水容忍 4 px 抖动并在 60 px 拖动时取消、未擦净的持纸手仍可开门且不丢纸。PalaceKeyboardAndMouseUseStepsAndSeparateDragFromGrab 检查门和卷纸在拖动结束后仍等待短点确认，并测量松手后的前进位移与重力降速。PalaceHeldToolsConfirmRepairWaterAndCleaningWithoutDropping 覆盖持物手开水、接水、倒回、选点倒水、维修及清洁中断/完成；HostUsesPalacePropsThroughServerRequests 增查真实 RPC 的投掷共享、选点倒水和越距拒绝。实际结果见 [角色操作试玩](design/character-controls.md)，虚拟输入与单进程 Host 不代替真人或双设备验收。

历史记录（#73 之前）：2026-12-03 PalaceRoundTests 覆盖十分钟成功、初次随机故障、修后频率磨损、巨眼渐入、实际移动累积怀疑值、污物累积崩坏值、失败停止输入及客户端只读；Host Palace 回归检查实际共享计时/数值/眼睛状态和返回准备房。其他地图 Host 与原离线计时同时回归。实际结果见 [Palace 对局](PALACE_RUNTIME.md)。

2026-12-03 PalaceActionTests 覆盖三体型坐椅/躺床/浴缸姿态及控制恢复、如厕冲水、全部可搬物拾放和单件限制、柜门/窗帘/灯/龙头、镜面持物。HostUsesPalacePropsThroughServerRequests 验证真实家具占用/起身、姿态、柜门和拾取请求；附维修及旧设施回归。最终 PlayMode 15/15、ProjectTests EditMode 6/6，截图、失败修复和未验收项见 [道具动作](PROP_ACTIONS.md)。

2026-12-03 通用维修点：RepairPointTests 覆盖水龙头工具、状态/进度、中断、独占和独立点；HostRepairsPalaceFaucetThroughServerRequests 走真实 同步组件 RPC 并检查服务器共享完成计数。最终综合 10/10、ProjectTests EditMode 6/6，附原 Palace 路线和门回归；日志与范围见 [维修实现](REPAIR.md)。

2026-12-03 Palace 门：新增 `PalaceDoorsCanBeTargetedOpenedAndClosedFromBothSides`，检查每扇门两侧准星、反复开关、超距拒绝和共享快照恢复。Palace PlayMode 6/6、ProjectTests EditMode 6/6，日志与未验收项见 [Palace](PALACE.md)。

# 测试与跨平台验证

2026-12-02 Palace 美术版：`PalaceHasCoveredZonesAndThePlayerCanWalkBothRoutes` 使用测试坐标覆盖家具摆放后原规划路线通行及标高，断言场景无路线节点或 LineRenderer。保留三梯上下、离线点击 Palace、现有离线与单进程 LAN Host 加载回归。Windows Unity 6000.3.26f1 PlayMode 5/5、ProjectTests EditMode 6/6，场景生成与 Validate 通过。Blender 源文件重开核对 33 个 FBX。见 [Palace 技术和验证记录](PALACE.md)。


2026-12-02 Palace 选图与楼梯：新增 `PalaceThreeStairsConnectLowerFoyerToSalonLibraryAndDining`，使用 Movement.Move 走完三梯上下与平台门洞，并验证标高。原 Palace 巡逻测试增加沿途高度断言。大厅新增 Palace 离线加载、单进程 LAN Host 加载与返回，以及走入实际本地隔间后点击 Palace、冲水确认的回归；与 Gallery 共享水面选项边界/射线检查，现为八图加随机项。Windows Unity 6000.3.26f1 PlayMode 6/6、ProjectTests EditMode 6/6 通过，XML 与日志见 [Palace](PALACE.md)。没有以单进程 Host 结果代替双设备联机，未执行构建与真人键鼠验收。


2026-12-02 Palace：`PalaceHasCoveredZonesAndThePlayerCanWalkBothRoutes` 加载独立 Palace 场景，检查 15 个有效天花板与地面、四个出生点、实际玩家 CharacterController 沿两条路线穿越门洞，以及外墙阻挡。`python scripts/unity.py palace` 在 Unity API 生成后检查各门洞胶囊净空与路线逐段胶囊扫描，输出去顶棚平面与含顶棚第一人称截图至 `Artifacts/PalacePreview/`。专项 PlayMode 1/1、Python 单测 48/48 通过；全仓库检查失败于任务前已有 `work/pr50-merge/` 目录被当作缺失文件。记录见 [Palace](PALACE.md)。这是空间验收，不代表 NPC、物品交互或联机通过。


2026-12-02 Gallery 宫廷房盥洗区、马桶间和油画表现。原有宫廷房测试增查洗手盆深度与排水口、门扇宽度和两侧拉手，并走进隔间按 E 拿纸。`GalleryPalaceUsesLocalPigmentMaterialsForDryDirtAndWetTraces` 验证干污、湿污与水痕使用各自的调色材质，以及宫廷房以外的水痕仍使用通用材质。测试生成洗手盆、隔间门开关和污痕近景。

2026-12-02 Gallery 宫廷房重排。`GalleryPalaceHasCollectibleVanityPropsAndAnAccessibleDressingRoom` 检查方形主厅、浴缸与壁龛贴合、盆沿高度、均衡型视线范围内的镜面、五件摆件拾取、步行进入换装间及拿取扳手。`GalleryPalaceDoorwayAndBathScreensSlideAndTheDoorwayCanBeFastened` 检查布面屏风位于门口、布条绑扎和取回、浴缸屏风的双向平移中间帧与开合终点。`GalleryToiletsCanBeReachedUsedAndFlushed` 检查宫廷小门从关闭到打开后能走进马桶间。布局、盥洗台、均衡型镜面和浴缸画面见 `Artifacts/GalleryPreview/`。

2026-12-02 Gallery 道具回归：`GalleryClothCanFastenTheCurtainAndTheScreenCanBeMoved` 通过实际拾取、绑扎、解开、开合及放置操作检查单件手持约束。`GalleryValveIsolatesItsRoomAndBucketCanFillAndPour` 检查马赛克阀门、对应洗手台和马桶的同支路接线、其他房间供水，以及接水、倾倒和空桶落地。高处取物回归覆盖高伸型直接拾取、矮快型在地面和跳起时均够不到、搬凳放下并跳上去后拾取。场景测试生成四张去顶棚布局图和四张第一人称截图，单进程测试不代替跨电脑联机。

2026-12-02 Gallery 离线入口：`GalleryIsClickableAfterWalkingIntoTheLocalToilet` 通过角色碰撞体走入本地隔间，低头触发水面大厅，验证「单人离线测试」和六张地图、随机地图都可被指针命中，冲水后进入 `gallery` 并恢复操作。`GalleryToiletsCanBeReachedUsedAndFlushed` 验证五个马桶可走近、入座、离座和使用实体按钮冲水，含马赛克房的开放式马桶。按键手感、跨设备与真实 Relay 联机须另行验收。

2026-11-26 准备房扩容与转场：新增退出用例检查打开途中取消、恢复移动和防止立即重新俯视，原 LAN 建房用例验证关闭界面保留连接。四地图离线用例检查最终冲水后暂不加载、人物缩小，再等待地图相机绑定、淡入结束及本地操作恢复。当前 PlayMode 52 Passed + 1 Relay Ignored、EditMode 34/34；但截图发现新俯视取景裁切底部状态文字，按用户要求暂停，不能以自动测试通过替代视觉验收。详见 [转场记录](records/lobby-departure-2026-11-26.md)。

2026-11-26 水面视图 E 冲水回归：#40 改用准星交互后，水面视图（角色停住、鼠标放开）按 E 无人处理，真实 Build 无法创建或加入房间；原测试直接调用 `TryFlush(ray)`，未经过按键。修复后 E 对鼠标指针下的冲水按钮生效，新用例 `ToiletLobbyEKeyFlushesButtonUnderPointer` 用虚拟鼠标（临时忽略窗口焦点，批处理模式下 `Application.isFocused` 恒为 false、设备事件会被丢弃）验证指针偏离时不冲水、指向按钮时冲水并建房。按键本身在批处理下无法驱动，需在真实窗口手动确认。

2026-11-26 四项修复：门与吊牌用例验证房外 lettering 关闭、两个已有 StallDoor 可开、材质关联两张正确文字贴图，并保存闭门正面截图；离线地图用例断言点击选图后目标地图未加载，再经真实物理射线操作冲水按钮加载。Host 单进程用准备完成的第二成员数据通过原准备条件，确认后移除无传输端的测试成员；该测试不能替代真实双客户端。新增准备条件被撤销后拒绝确认的用例。Host 需求值断言按实际经过时间计算增长上界，不改变初值与增长规则。最终结果与截图见 [记录](records/lobby-four-fixes-2026-11-26.md)。

2026-11-26 实体冲水：双隔间测试不再点击冲水字幕，改用屏幕投射的物理射线命中当前马桶的 LobbyFlushButton，验证输入编辑时拒绝、结束编辑后按头可操作、原 LAN 建房和空输入处理保持。检查场景无 Flush Confirm UI 对象且实体按头在俯视画面中。按键入口复用 PlayerInput 的既有 E；人工键鼠手感与跨设备联机未执行。详情见 [实体冲水记录](records/physical-flush-2026-11-26.md)。

2026-11-26 双隔间大厅回归：`ToiletLobbyLooksBlendToWaterAndReturnWithoutConnecting` 检查两种联机入口的真实视线触发、持续镜头过渡、水面世界空间 UI、文字按钮射线点击、空输入拒绝、反向恢复和返回换装间；`ToiletLobbyFlushCreatesLanRoomUsingExistingController` 检查选择创建不会连接、冲水才通过旧接口建 LAN 房间、单人不满足开始条件。保留离线地图和原联机回归。生成入口 `scripts/unity.py toilet-lobby`，结果见 [双隔间大厅记录](records/toilet-lobby-2026-11-26.md)。

2026-11-25 漂浮换装 UI：`FloatingOutfitTextChecksPreviewChoicesAndReceivesMouseClicks` 验证世界空间文字无面板底图，体型／颜色各有一个勾选，EventSystem 射线命中实际可见行，点击切换预览、取消恢复、重新打开及确认保存，并保存 `floating-outfit-ui.png` 检查布局和倒影。重建 UI 使用 `scripts/unity.py dressing-room-ui`；实际结果见 [UI 记录](records/floating-outfit-ui-2026-11-25.md)。

2026-11-25 换装间覆盖：`scripts/unity.py dressing-room` 通过 Unity API 在原场景路径重建并检查 GUID。EditMode 验证镜面投影、完整 UV、门牌朝向及资产引用；PlayMode 验证天花板、双镜预览与确认取消、E/F 搬放凳子、实际跳跃落在凳子上、两镜三模型两高度反射，以及现有大厅、地图和返回流程。当前工程的凳子、镜子、大厅门和冲水按钮均走统一 `IInteractable`/`InteractionRegistry`；水面视图中角色不受控、鼠标放开，冲水按钮改由 E 对鼠标指针下的按钮触发（`PlayerInput.TryFlushLobbyFromPointer`）；不以独立 worktree 的测试结果代替当前工程结果。实际结果见 [移植记录](records/dressing-room-adoption-2026-11-25.md)。

地图接入回归（2026-11-16）：`DressingRoomTests` 新增从大厅离线及 Host 选择 MapLayoutPrototype 的用例，检查外观、本地第一人称绑定、设施生成和结束返回原房间；`MapLayoutTests` 检查四个出生点的地板与胶囊空间、三扇门、隔间归属、马桶占用以及卷纸和唯一拖把的拾取/归还。`scripts/server.py <Development Player> --map-index 1` 复用原三进程探针验证新地图；默认 0 继续验证原 Playground。运行结果以开发记录为准。

大厅回归与 ServerProbe 客户端的屏幕相机检查仅统计已启用且 `targetTexture == null` 的相机，要求唯一且为地图的 Output，并跟随该端本地玩家；镜面 RenderTexture 相机不计入玩家视角。纯服务器的零相机检查仍统计全部启用相机。

Unity **6000.3.26f1**。Mac 使用 `python3`，Windows PowerShell 使用 `py -3`；Python 3.10+ 标准库即可。安装/路径说明见 [development](DEVELOPMENT.md)。

## 本地命令

先保存并关闭同一项目的 Unity GUI，再依次运行，不能并行启动这些 Editor 命令：

```sh
python3 scripts/unity.py detect
python3 scripts/unity.py validate
python3 scripts/unity.py test-editmode
python3 scripts/unity.py test-playmode
python3 scripts/unity.py build-macos
python3 scripts/check.py --require-generated
python3 -m unittest discover -s scripts/tests -v
```

`camera` 仅通过 Editor API 将已有 Playground 的镜头设为当前居中近景参数，不生成其他资产；参数和使用时机见 [PLAYGROUND](PLAYGROUND.md)。

`setup` 只用于显式初始化/修复配置，不是每人首次启动的必需步骤。`detect` 验证实际 Editor 路径与补丁版本；`validate` 导入、编译并调用 Editor 验证方法。可用 `--timeout 3600` 延长默认 1800 秒限制。

每次 Editor 命令生成独立 `Artifacts/<UTC时间-标识-命令>/`，保存 `editor.log`、`process.log`、`summary.json`；测试生成 `results.xml`。必须检查进程退出、完成回执和非空 XML，至少有一项 Passed，且其余用例仅允许明确标记 `Skipped` + `Ignored`；输出与 summary.json 分别列出 total/passed/ignored。Ignored 不算失败，也不算通过或已验收；缺失结果、零通过、Failed、Inconclusive、未标记 Ignored 的跳过、套件失败或许可失败仍判失败。PlayMode/构建使用图形设备，需要可用桌面环境；不要给测试额外加 `-quit` 造成提前退出。

`Artifacts/unity.lock` 存在时脚本拒绝运行。`Temp/UnityLockfile` 经脚本确认没有 Unity Editor 或文件持有者后，才作为残锁清理，结果记入 `Artifacts/stale-lock.txt`。Windows 通过 Restart Manager 检查持有者，并用独占句柄执行清理。只要有进程占用或无法确认，脚本就停止。先保存并关闭 GUI，再重试。

## 基础覆盖范围

以下保留基础用例说明（计数为 2026-11-03 历史运行）；本次新增用例和最新实际计数见文末及 [开发记录](records/status-log.md)。

- EditMode（13 项）：Force Text、Visible Meta Files、`Assets/Scenes` 下项目场景及所有 Prefab 的序列化引用/缺失脚本检查（第三方演示场景不在范围内）、DressingRoomPlayer 使用共享 Player 契约且不带网络组件、Lobby 资源接线（LobbyRoom 已注册、Network Prefab、启动场景与地图均在构建列表）；`OutfitSelection` 循环切换与取消恢复；`LobbyRules` 2–4 人与准备条件、`MapSelection` 随机地图；局域网房间号跳过 `169.254.x.x` 自分配地址；`RoundClock` 倒计时与显示格式；`NeedsRules` 急迫值 1 分钟涨满、如厕中不涨、隔间外 +10 恶心值与判负阈值。
- PlayMode（17 项，其中 1 项需要设置环境变量才运行）：DressingRoom 镜子换装改变外观并记住；门打开虚化 Lobby、单人离线测试选地图后加载 Playground 并穿着外观；Host 建房后单人不能开始、Lobby 中不生成角色、选图后加载地图并同步外观，全局计时在 HUD 显示，房主驱动玩家急迫值，任一玩家急迫值满后全队失败、所有人回到准备房并留在原房间、房间显示失败原因；单人离线对局到点后回到准备房；Smoke 加载；Playground 四个出生点都站在房间内空地上（脚下有地板、站立胶囊不碰撞、不在隔间内、与 Spawn 1 同一房间）；墙体碰撞/高帧率位移/姿态停步；站立模型脚底接触地图地面；Cinemachine 多帧 Blend、近距离正后方居中与朝向、马桶内部无遮挡、角色完整入镜与返回朝向；Host 所有权/唯一镜头/退出清理；Host 开门、拾取和丢掷卷纸后发布共享状态；空 Join Code 与未关联 Cloud 的失败反馈及离线练习保留。Playground 测试从场景读取墙体位置与隔间马桶，只统计渲染到屏幕的摄像机（镜面摄像机渲染到贴图）；马桶测试先从门外开门再进入隔间，验证：隔间外 C 原地如厕、再按 C 无效、5 秒后自动站起，E 不再坐下；每个隔间从门内到座位、左右两侧的位置都判定为本隔间，第一次 C 对位、第二次 C 在当前位置蹲下并占用；坐着时 E 关门、上锁、开门；5 秒后自动站起并释放马桶。急迫值按 1 分钟涨满的速度上涨、如厕中不涨、结束后清零，隔间外如厕 +10 恶心值并留下一个黑色小球，隔间内完美结算不加。另有占用中的马桶拒绝第二名玩家，以及联机 Host 两次 C 请求坐下后由服务器授予并共享占用、5 秒后站起并释放。坐在马桶上时验证俯视镜头位于角色上方、看得到马桶开口且不被角色网格遮挡；站起后回到坐下前的位置并能走出隔间。Host 建房用例通过 `LobbyController.PreferLan` 固定走本机局域网房间，不依赖 Relay 和外网；Relay 建房的自动用例 `RelayHostConnectsOverWebSockets` 只在设置 `NATURECALLS_RELAY_TESTS=1` 时运行，用真实 Unity Cloud 以 WebSocket 建房并取得 Join Code，否则标记为 Ignored；两台机器经 Relay 联机仍需人工验收。2026-11-04 batchmode 全部通过。
- 仓库检查：路径大小写、JSON/asmdef、`.meta` 成对与 GUID 唯一性、生成目录忽略、包约束、相对 Markdown 文件链接；不请求外部链接，也不验证页面锚点。
- 脚本单测：并发锁、虚假测试成功、Semantic Diff 格式及 baseline 边界。
- 双 Player 验证：Development 构建通过 `scripts/multiplayer.py` 启动两个独立进程，在 localhost UnityTransport 上检查位置/朝向/姿态、所有权、独立镜头、可见远端角色、出生点与退出清理。开发探针只在显式 `-m1-probe` 参数下运行；普通游戏不自动操作角色，Release 不包含探针。
- 自动运动调用实际 Movement/Posture 能力，不等于人工键鼠手感验收。镜头截图只覆盖固定马桶 Anchor，未穷举任意墙角和 Inspector 配置。
- 未实现完整玩法规则，因此当前测试不是完整 Gameplay 验收。

## 双客户端与手工回归

### 房间号双客户端与 broker 生命周期

macOS 构建完成后，可在本机用假的 launcher 替代 `systemctl`，启动真实专用服务器进程；leader 通过 `LobbyView.CodeInput` 的真实 UI 路径创建房间，follower 通过同一路径输入三位房间号加入：

```sh
python3 scripts/room_e2e.py Builds/macOS/<build-id>/NatureCalls.app --broker 127.0.0.1:18100 --local
```

该探针使用 `-server -port <动态端口> -idle-exit 20 -logFile <日志>`，断言两个客户端进入同一房间、成员数为 2、领队顺序、外观和双方可见玩家，双方离开后轮询房间号直到 404。它不连接课程服务器。部署后可使用同一脚本但省略 `--local`，例如 `--broker 49.233.132.244:8100`；线上房间空置 300 秒才关闭，远程模式默认等待 360 秒（`--close-timeout` 可调）。

构建后运行（路径以当次输出为准）：

```sh
python3 scripts/multiplayer.py Builds/macOS/<build-id>/NatureCalls.app
```

Windows 使用 `py -3 scripts/multiplayer.py Builds/Windows/NatureCalls.exe`，必须勾选 Development Build；Release 没有探针，不能用于此命令。脚本为两个自身创建的进程收集 JSON、PNG 和 Player 日志，超时失败会结束这两个进程，不操作 Editor。每端断言和退出码必须同时通过。测试使用短暂分配的本机 UDP 端口，不配置 Cloud。

双进程探针还依次由 Host、Client 发起门开/关/锁/解锁，以及卷纸拾取、丢掷；两端各自检查实际场景的门状态、卷纸携带者、Renderer/Collider 显隐及落点（位置差小于 0.15m）。同一运行目录内的标记文件只协调测试步骤，不写入游戏设施状态；实际交互走 同步组件 请求/RPC。测试会临时设置自己角色的位置，不代表人工键鼠路径或大厅/Relay 验收。

MPPM GUI、2–4 人、真实 LAN、Relay、Mac/Windows 互联分别人工记录。按 [PLAYGROUND](PLAYGROUND.md) 启动，逐端验证 WASD 前后左右移动、鼠标、C、E 和 Esc（V 仅在太空生效），观察远端移动和蹲下，确认 A 的镜头变化不影响 B；大厅中验证准备/开始按键、人数不足时不能开始、选图与随机地图、对局中双方外观一致；Client 点左上角「退出」后 Host 只剩自己的角色，Host 退出后 Client 回到准备房并看到原因。再测试重新加入、游戏开始后加入被拒、无效地址或 Join Code、房间满员与端口不可达。未执行项不能因脚本通过而勾选。

## Semantic Diff

本地检查实际提交（未提交的 Glossary 变化不包含在 HEAD 检查中）：

```sh
python3 scripts/semantic.py check --base origin/dev --head HEAD --body-file Artifacts/pr-body.md
```

PR 正文从 GitHub 事件 JSON 读取，CI 使用实际 base/head，防止 shell 插值正文。`none` 不能隐藏任何 Glossary 文本变化，`baseline` 只能首次进入 dev；changed 的三个路径列表、Reason、Human Approval 必须填写。无 Glossary diff 的代码也可能有语义变化，必须人工检查。

同步工具及人工阅读/确认流程见 [CONTRIBUTING](CONTRIBUTING.md)。格式检查不能验证人类审批真实性；Review 必须核查所引讨论与实际代码。

## 构建与平台记录

打包后的程序可用 `-map-shot <场景路径> -map-shot-out <png>` 直接加载地图、等待 4 秒并截取真实 Player 画面后退出（`Map/PlayerMapShot`，不带参数时不启用），用于检查编辑器里看不出的问题（如 2026-11-30 Map3 玩家相机在场景中被存为关闭导致 Player 全黑）。再加 `-map-shot-tour` 时改为巡检：依次站到每个出生点、抬头看天花板、打开最近的隔间看马桶、看镜子、看传送门房间和 M 段走廊，每张存为 `<png 名>-NN-<标签>.png`，日志里 `MAP_SHOT_VIEW`/`MAP_SHOT_FLUSH`/`MAP_SHOT_COUNTS` 记录机位与数量（目前按 Map3 布局编写）。

macOS `build-macos` 使用 ARM64 Development `.app`，检查 BuildReport、成功回执及新产物，输出到 `Builds/macOS/<时间-标识>/NatureCalls.app`。这不是签名、公证或发布验收；构建成功也不等于人工启动通过。在 `dev`/`main` 的干净工作区上，构建成功后还会自动部署课程服务器（见 DEVELOPMENT「打包后自动部署」）；只想验证构建时加 `--no-deploy`。

Windows 可以在关闭同工程 GUI 后运行 `py -3 scripts/unity.py build-windows`，生成 Windows x86_64 Development Player，路径为 `Builds/Windows/<build-id>/NatureCalls.exe`，检查 BuildReport、完成回执及 Player 产物。也可在 File → Build Profiles 手动构建；需要的模块通过 Hub 安装。Windows 不运行 `build-macos`。

每次验收记录 Commit、OS/架构、Editor、用例数、产物、日志位置、结果。Mac/Windows 尽量测试同一 SHA；Network 修改记录 Host OS/SHA、Client OS/SHA、连接和状态同步的真实结果。没运行就明确写未验证。

Actions 的 `repository` 在 Linux/macOS/Windows 运行仓库检查与 Python 单测；`semantic-diff` 检查 PR 语义记录。没有 Unity runner/许可配置，绿色 Actions 不表示 Unity 跨平台通过。实际执行结果见 [治理记录](records/governance-2026-10-19.md) 与 [开发状态](DEVELOPMENT_STATUS.md)。

## 专用服务器改造回归（2026-11-07）

`python3 scripts/unity.py facilities` 通过 Unity API 生成/注册服务器拥有的 `Facilities.prefab`，并接线 Network Prefab 与 Playground。设施共享状态断言改读 `Facilities.Current`；玩家交互仍经 `PlayerSync` 子类。新增 PlayMode 用例检查纯服务器不占房间成员名额、按进入顺序选领队、非领队服务器不能开始，以及继任者的准备状态不计入其他成员人数。此单进程用例不替代服务器与两个真实客户端的联机验收。

可用 `--test-filter` 向 Unity 传入明确测试方法名（多个名字以分号分隔）；实际参数记入 summary.json。不要用能匹配父套件的正则排除单个测试。默认不设置 `NATURECALLS_RELAY_TESTS` 时，未筛选运行会明确记录 Relay 用例为 Ignored，不连接 Relay；本地完整回归应不带过滤，预期 18 项中 17 Passed + 1 Ignored。只有单独授权的云验收才设置该变量。


## 服务器与两客户端

`python3 scripts/server.py Builds/macOS/<build-id>/NatureCalls.app` 启动三个自身拥有的进程：同代码无画面服务器、首位玩家和第二位玩家。使用 localhost UDP 随机端口，不调用 Unity Cloud。检查无服务器成员/本地玩家/镜头、30 FPS、首位领队、非领队开始请求被拒、准备后领队开始和选图、门/卷纸/马桶/黑色小球共享、领队退出后接任、计时结束返回房间、最后成员退出后服务器继续等待。JSON 与进程日志保存到独立 Artifacts 目录，任何端缺报告、退出码非零或断言失败均失败；仅结束脚本自己启动的进程。此验证不等于 Linux 二进制执行、公网 UDP 或真人手感验收。

`python3 scripts/unity.py build-server` 构建 Linux x86_64 专用服务器，检查完成回执、进程退出和 Player/数据目录；不执行 Linux 二进制。部署前还需本机 EditMode、本地 PlayMode、既有 `multiplayer.py` 和 `server.py` 全部通过。Relay 云测试必须另行授权并执行，不可把筛选后的本地测试写成 Relay 通过。


## 构建目标隔离（2026-11-08）

所有非服务器 Editor 动作（包括 test、validate、setup 和桌面构建）启动时显式传入 `-standaloneBuildSubtarget Player`；普通动作按主机选择 macOS 的 `osxuniversal`、Windows 的 `Win64`（Linux 为 `Linux64`），桌面构建按其目标选择。无需组员手工切回 Build Profiles。

`build-server` 仍用 Linux64/Server 编译。在其进程结束后，无论构建成功或失败，Python 的 finally 都在同一项目锁内用独立 Editor 进程恢复本机桌面 Player，并调用 `Automation.ValidatePlayer` 检查 activeBuildTarget、Player 子目标与 `UNITY_SERVER` 已关闭。恢复日志位于当次 Artifacts 的 `restore/`，完成回执为 `restore/validate.ok`，summary.json 记录恢复命令、退出码和状态；只有构建及恢复都成功才报告通过。使用独立进程是为了让启动时完成目标切换和重编译，避免在 batchmode executeMethod 中切换目标。恢复失败会报告失败。若崩溃残留 UnityLockfile，恢复步骤按前述锁规则检查，确认无占用后方可继续。强制终止 Python/断电不保证 finally 执行，下次非服务器命令仍会显式选择 Player。

回归顺序：`build-server` → 无过滤 `test-playmode` → `test-editmode` → `build-macos`（Windows 为 `build-windows`）→ `server.py <当次构建>` → `multiplayer.py <同一构建>`。每一步读取自己的完成回执、XML/JSON 与退出码，不以构建前的测试结果代表构建后的验证。

## 如厕对准与清洁回归（2026-11-13）

ToiletingTests 在 Playground 验证平视及低头转身时均自动入桶、卷纸、未擦拭、拖把及 Host 共享设施。TickLanding 只跟踪目的地与经过时间。PrisonGameplayTests.Controls 验证双手、坐下与排便，HoldQReturnsToDressingRoom 验证 Q 退出。

multiplayer.py 与 server.py 仅验证本机 UDP，多设备、Relay 和真人操作需另测。

简易流程覆盖阈值前拒绝、C 蹲下、无需瞄准、第二次 C 确认，以及对准冲水按钮按 E。完整流程另测坐稳及 V 无效。
太空失去行动能力测试。在至少两人对局中使用 F6 使一名玩家失去行动能力，确认该玩家尿意继续增长且无法主动操作，再由队友使用 AED 救援。全员失去行动能力仍会结束对局。

太空污染归属初步测试：胶囊外失禁的粪便应记录原玩家及公共肠道实际排出量。联机逐块清理及排名仍需补测。

太空刷洗回归：分别用房主和加入者拿刷子瞄准墙面污渍边缘，长按 F 观察清洁百分比，移开超过半秒后重试。确认墙后污渍无法刷到，清完两端同时消失，附着尿液不增加储量。

太空附着：检查普通舱壁、维修墙、地板、天花板及应急舱内壁。确认粪便贴面后漂浮份额转入附着份额，总面积不变，刷掉后只扣该份。

太空双手测试：右手拿锤，E 取钢板应自动切左手。Tab 换手后朝空处短按 E 放下，另一件仍在手中。长按 E 时 Tab 不换手，Esc 取消，松开 E 投掷。对门、扶手和维修点按 E 不掉工具。联机检查两端手别和漂浮位置。

太空排名：同一玩家在胶囊外排出两份粪便，另一玩家只排尿。核对后者面积为零；漂浮转附着不增分，刷掉一块仅扣原排出者的份额。比对双方结算顺序、面积、并列名次和本人提示。

太空 HUD 人工验收：单机 F6 检查结算排名和倒计时，四人检查彩色排名不裁切；检查换手、刷洗、事件提示及 AED 拖放位置。

太空排泄：便意或尿意达标后按 C、V 直接生效，舱内外分别验证。各图中左右键同时拖动只转视角，角色外观不变。

太空工具：检查锤头与握柄，吸取时枪身微动。刷洗附着污物时观察旋转与往复，松开 F 后电机声淡出。两端对比尿量、刷除和干燥前后耗气速度。

太空喷气：无污染、无漏气时，悬停基础耗气 0.10，单人移动 0.12，两人移动 0.14，松键恢复。扶手蓄力与发射不增加喷气人数，双端对照 HUD。

## Space 变轨

- 跑 PlayMode 的 SpaceEngineeringTests、SpaceMapV2FlightTests、SpaceMapV2CapsuleTests。
- 双人进入 Space，倒计时 09:25 听提示并看倒计时，09:20 听英文广播，一人抓扶手，一人悬停。09:15 至 09:12 只推移悬停者，高速撞墙扣 5 点，持续贴墙不重复扣血。06:55 和 04:35 再次变轨，换人测试胶囊保护和中途松手。
- 事先放下工具，观察两端位置和拾取。漂浮排泄物应移向同侧，粘墙后不能再次移动，柜内未取出的工具与已安装钢板保持原位。

## Space 驾驶台配电

- 运行 SpaceEngineeringTests 和 SpaceMapV2CapsuleTests。双人测试需客户端及服务端均更新。待机时金属盖板无文字和铭牌，按 E 掀开后检查三座厕所通电、其余断电。选中后按 Esc、对准边框按 E 或离开应取消选择并合盖，始终可转动视角。
- 一人在 A 舱胶囊内，另一人在 B 舱掀盖后对准 A 和净化器依次按 E，应拒绝且无冷却。离开胶囊后再试，净化风扇应转动，两端均显示 15 秒冷却。反复按同一键只取消选择。
- 在断电胶囊排尿，确认产生漂浮物且未增加储尿量。净化只降低污染耗气，基础耗气、喷气、漏气和排名不变。等冷却结束，将 C 换给制氧机，前往 D 舱按 E 查看、再次确认制氧。保持 D 舱厕所可用。
- 联机自动探针 SpaceCleaningProbe 在回收后先到驾驶台给制氧机供电，再前往 D 舱。

- 检查胶囊无实体灯带，通电时青白光照亮外壳，断电时渐变为较暗的琥珀光。开关应绕轴拨动，盖板合上后没有穿模。门顶空闲为绿圈、有人为红色人形。保持开门让一人进出，检查另一端门顶和配电箱占用灯，确认与开门状态无关。
- 运行 RestoringPowerDrainsOnlyWasteStillInThatCapsule。双人将 A 断电，一人在 A 内排泄，另一人在 15 秒后恢复 A 供电，核对留在内部的漂浮物缩小消失、储尿量及面积变化，外部和附着物保持不变。

### 太空生命值、空气与漏气

双端进入太空，单人受伤至 39、19、0，检查仅该玩家听到心跳、增加喘息暗角、再停止。空气降到 29% 时检查英文广播，14% 时观察红灯缓闪，制氧至 35% 后再次下降验证重播。主机按 F8 触发漏气，在洞口 2 米和 6 米处放下工具并生成漂浮物，检查只有近处物体被吸引，手持物与已附着污渍不动。双端对比位置，修好后检查牵引消失，漂浮物保留自身漂移。

### 太空状态图形与医疗终端

- 在 16:9 和 16:10 下观察空气瓶、心脏和膀胱。移动时检查液面，排尿时观察回落，检查失禁倒计时和公共肠道标签互不遮挡。
- 双人救援时检查仅救援者看到终端。依次验证升起、拖错后重试、两片连接、按下和松开确认键、心电恢复、主动退出。再次进入并用 Esc 取消，检查镜头、景深、光标和肠道显示恢复。
- D 舱检查储罐标签与金属箍位置，检查配电前后状态灯和制氧过程气泡。对准原按钮两次按 E，核对储尿消耗和空气变化。

用房间号双端连接旧服，观察空气和污染正常同步，确认无 1579972538 报错，检查制氧和 AED。新版服务器另验配电与变轨同步。

太空变轨回归。SpaceEngineeringTests.ManeuverHitsSolidFittingOnlyOnce 验证第一次变轨撞击固定面板后生命值只减少 5 点。另在 B 舱手测门、扶手和普通舱壁。

离线打开第 03 章空间站船员，选主线、舱壁泄漏或 AED 救援。主线验证 B 舱送电、D 舱制氧、开柜取两件清洁工具。正式对局另验配电箱、空气净化器使用记录与变轨经历。

太空 HUD 验收。离线和联机均核对圆钟四个铃铛，变轨仅保留原预警。按 1–4 选择步骤，J 收放日志，检查工具拾取、换手、钢板对齐后定位更新，进入 AED、教学和结算时隐藏时钟。
