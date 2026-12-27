# Palace 准星与拾取回归

分支 `feat/palace-items`，任务 HEAD `0b31f31860d678f90cf95876b1620f451677f77a`。同步后 origin/dev 为 `19b3de55004b94e4503051f19bb221c77d9f897c`，origin/main 为 `e43122a22c61623e57930c34932912bbcdca4a9a`。公共分支 Glossary 自上次确认以来无变化。工作区已经包含本轮批准的 Palace 拾取修订。

沿用 Item、HandPlacement、ActiveHandController 和 ItemSync。客户端短按决策与服务器放置复核共用 HandPlacement.PickupTakesPriority。保留 Both 作为射线命中结果，其他地图仍按原规则处理。准星下方显示操作，手槽显示持有物。没有增加或移除领域名称。

## Unity 6000.3.26f1 · Windows

最终 `20261222T043811Z-04287e-test-playmode` 79/79 通过，未跳过。覆盖离线和房主选图、开柜取物、门前优先级、目标移走取消、空手及单手与满手、放置与投掷、三种体型手臂、37 项任务完成检查及对局规则。

- `20261222T042527Z-8b778e-test-playmode` 首轮 74/78。门槛抬升角色视点 8 cm，射线越过了 12 cm 小物。改为站稳后再摆放，并输出实际命中顺序。餐巾改在已确认无支撑物的空地上方落下。任务底座按分配后的实际可见性检查，复用家具检查旧底座的 forceRenderingOff。
- `20261222T042935Z-72c530-test-playmode` 诊断 2/4。发现工具预制体自带「拿取」前缀，统一清理拾取动词并翻译 Palace 陈设的模型名。随后 `20261222T043103Z-3abdb8-test-playmode` 13/13。
- `Artifacts/PalaceHints24/wrench.png` 显示开柜后手臂仍遮住扳手。第一人称保留 AnimateFeedback 的短手势，避免再触发完整 Reach 动画。同机位 `Artifacts/PalaceHints25/wrench.png` 显示扳手及两侧柜门，`flower.png` 显示桌面鲜花高亮。相机渲染不含屏幕叠加准星和 IMGUI，提示内容和高亮状态由测试断言检查。未运行双客户端或真人整局。

- `20261222T043240Z-ff89cd-test-playmode` 78/79。餐巾仍停在 3.033 m，明确分配任务后 `20261222T043630Z-714de8-test-playmode` 仍失败。PalaceTaskTool 在切换到物理模拟时显式设置刚体的释放坐标和旋转，避免沿用架上的姿态。`20261222T043729Z-4c0bd1-test-playmode` 4/4。

此前 `20261222T032851Z-602801-test-playmode` 的 PalaceRoundTests 有 4 项失败。PalaceKeyboardAndMouseUseStepsAndSeparateDragFromGrab、PalaceHeldToolsConfirmRepairWaterAndCleaningWithoutDropping、PalaceReliefRequiresPantsAndBodyAlignmentAndFinishesOnItsTimer、PalaceHeldPaperSurvivesEscapeAndBothHandsRemainControllable 分别在第 456、694、897、981 行依赖已移除的鼠标伸手或 HandTarget。保留用例与失败记录，当前 E 键专项不能替代这些用例的其他覆盖。

## Semantic Diff

```text
Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Infrastructure/Input
- NatureCalls/Gameplay/Facility/Item
- NatureCalls/Gameplay/UI
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- Palace 物品与支撑面同时命中时，短按 E 优先拾取，提示显示目标和接收手。双手满时不放下现有物品。

Human Approval:
- 2026-12-22 用户在「继续解决准星同时命中物品和表面」中明确答复「空手直接拾取，持物也优先拾取到空闲手」。合并前仍需独立 Review。
```
