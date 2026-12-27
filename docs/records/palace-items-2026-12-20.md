# Palace 道具与任务重置验证

Windows · Unity 6000.3.26f1 · Blender 4.5.0。工作分支 `feat/palace-items` 从 dev 快进至任务 HEAD，保留已有投掷和第一人称交互修复。

| 同步点 | SHA |
|---|---|
| HEAD | 0b31f31860d678f90cf95876b1620f451677f77a |
| origin/dev | 84729a499c3fa51e56689525f2a56acf33480bbb |
| origin/main | e43122a22c61623e57930c34932912bbcdca4a9a |

## 配置与试玩检查

`Assets/Resources/PalaceItems/Balance.json` 配置数值和投放。用 `blender --background --factory-startup --python scripts/palace_items.py` 重建同目录的 `PalaceItems.fbx`。十一个独立网格（2026-12-23 增加刮铲、宽头拖把、喷壶、银龟和印章）使用黄铜滚边、象牙白与彩釉。运行时按柜名及房间匹配，底面贴合 0.18 m 搁板，按最大尺寸等比缩放。每件包含 MeshRenderer、BoxCollider、Rigidbody 和继承 Item 的 PalaceItem。初始和手持时刚体为运动学，投掷后恢复重力和连续碰撞。疏通器沿用 `Assets/Art/Gallery/Props/Tools-DrainAuger.prefab` 和 Plunger。

| 模型 | 柜位 | 最大尺寸 / 质量 | 默认效果 | 第几项奖励 |
|---|---|---|---|---|
| Key 黄铜钥匙 | 门厅，无锁 | 23 cm / 120 g | 一锁一开，顺序任意 | —（2026-12-23 前为 1） |
| Coffee 咖啡壶 | 餐厅，锁 | 26 cm / 450 g | 移速 ×1.20，12 s | —（同上，原为 2） |
| Relief 缓释露 | 浴室，无锁 | 22 cm / 240 g | 排泄 ×0.75，12 s | —（2026-12-23 前为 5） |
| Weight 镇纸 | 书房，无锁 | 17 cm / 650 g | 投速 5 m/s，上抛 1.5 m/s | —（同上，原为 4） |
| Laxative 泻剂 | 中央会客厅，锁 | 20 cm / 200 g | 排泄 ×1.30，10 s | —（同上，原为 3） |
| Calm 安神露 | 寝宫，无锁 | 21 cm / 220 g | 移速 ×0.85，8 s | — |
| WideMop 宽头拖把 | 只作奖励，不在柜中 | 105 cm / 700 g | 每下清掉 2.5 m 内的未干粪便，不限次数 | 4 |
| Sprayer 玫瑰水喷壶 | 只作奖励 | 26 cm / 400 g | 弄湿面前 2 m 内的干粪便，3 次 | 2 |
| Scraper 鎏金刮铲 | 只作奖励 | 28 cm / 300 g | 按住 F 清掉 1 m 内的粪便，干湿均可（干的需 2.5 s），1 次 | 1 |
| Turtle 发条银龟 | 只作奖励 | 30 cm / 600 g | 自行清理主人的粪便 20 s，1 次 | 3 |
| Stamp 王室印章 | 只作奖励 | 20 cm / 400 g | 2 m 内自己的粪便算到最近的人名下，1 次；单人时改发银龟 | 5 |
| Plunger 疏通器 | 更衣室，无锁 | 现有模型 | 4 次，间隔至少 0.65 s | — |

1. 用 E 开柜、取物，Tab 换手，F 服用（2026-12-23 前为 G）。与同角色匀速行走相比，咖啡在 12 秒窗口最多多走相当于 2.4 秒的路程。安神露少走 1.2 秒。同向刷新、反向抵消，倍率限 0.65–1.40。排泄开始时取倍率，5 秒基准分别变为 3.85、6.67 秒。缓释延长排泄，不降低便意。据此将 A 阶段的缓释露与泻剂对调，按直接节省时间分级，锁柜额外需要一次跨房间取钥匙，实际价值需多人试玩。
2. 检查门和柜的 E 普通开关。持钥匙对准关上的门按 F，测试跨门使用、锁定时普通开门失败、过远及重复请求不扣次数。隔间门保留原有内侧开门。试验双端同时操作和晚加入时状态一致。
3. 持镇纸长按 E，瞄准另一人松开。2.6–8 m/s 对应 1.35–3 秒，恢复后保护 0.35 秒。检查恢复控制及落地重拾。堵塞时用疏通器压拔，确认空压、连续过快和清洁地面不会替代疏通。
4. 每项首次完成在脚前生成实体。检查双手已满、手记重绘、重新绑定及重做同一任务。联机沿用个人任务，服务器限制顺序和数量，无法独立证明客户端确实完成任务。
5. 执行 BA-09 后两次调用 `ResetTask("BA-09")`，检查污渍、污垢 100、四区待刷、空水位与工具归位，BA-03 仍完成。普通 Refresh 仅评估，开始新局仍按原约定重置全局。

## 自动化日志

在仓库根目录串行运行，退出 Editor 后再启动下一条。

```powershell
python scripts/unity.py test-playmode --test-filter "PalaceItems;PalaceTask_BA_09;PalaceWaterConserves;PalaceInteractionRegressionTests;PalaceTaskAssignmentTests;NewRoundRestoresConsumedTools;LateBathShutoff" --timeout 1800
python scripts/unity.py test-playmode --test-filter "PalaceReliefRequiresPantsAndBodyAlignmentAndFinishesOnItsTimer" --timeout 1800
```

| Artifacts 下的运行目录 | 结果 |
|---|---|
| 20261219T194614Z-e06bcf-test-playmode | 交互、任务分配 14/14 |
| 20261219T194931Z-b75d43-test-playmode | 8/9。坐姿取纸时 HandTarget 为空，PalaceRoundTests.cs 第 897 行，与隔离基线 84729a4 的 20261219T092953Z-d92ec9-test-playmode 同一断言。排泄计时及入桶断言已通过 |
| 20261219T195147Z-479c74-test-playmode | 调柜前 25/25，含两种实际排泄时长、隔间门跨柜、BA-09 重置和再次完成 |
| 20261219T195343Z-159545-test-playmode | 24/26。实投镇纸暴露同帧取放仍沿用旧刚体位置，改为释放前同步刚体姿态。修正测试中跨门用完两次仍期望剩一次的错误断言 |
| 20261219T195538Z-eed0fe-test-playmode | 最终定向 26/26，零忽略。镇纸实投初速合量 5.22 m/s，命中、恢复、保护期通过。两种排泄计时、跨门消耗、柜位、疏通和任务重置通过 |

结果取自各目录 results.xml。未运行完整套件、本轮双端联机、Mac 或真人手感验收。钥匙和药剂需通过玩家 ItemSync 在线请求，沿用 Facilities 的物品快照和设施状态。客户端与服务器需使用同一构建。现有任务按本机验收，服务端只接收完成序号，不具备独立任务防作弊校验。

## Semantic Diff

```text
Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/Facility/Item
- NatureCalls/Gameplay/PalaceTask
- NatureCalls/Gameplay/Player
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- Palace 实体道具、锁钥、限时效果、命中眩晕、任务奖励与定向重置。

Human Approval:
- Codex 会话 01a28fd2-8bd0-7770-97ae-35d71961c4bc，用户「实现道具系统并修复任务刷新状态问题」及同轮房门、柜门、隔间门各共用一锁一开确认。合入前仍需语义审批和其他成员 Review。
```
