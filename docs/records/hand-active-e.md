# 激活手 E 状态机（2026-12-17）

分支 `feat/hand-active-e`，起点 `b0f0cc9`。保留工作区原有的 `Item.cs`/`PalaceTaskTool.cs` 未提交改动。

## 实现

- `Movement.ActiveHand` 是每个玩家独立的激活手，默认右手；`PlayerInput` 提供左右手持物槽位，槽位状态由实际物品推导（`Item.FindInSlot`），不再维护第二套 Empty/Holding 布尔状态。
- E 短按/长按由 `ActiveHandController` 共用一套状态机处理：短按按 Both > Pickable > PlaceableSurface > None 判定；达到 0.35 秒且激活手有物品进入投掷瞄准，锁定 `throwHand`，松开 E 或 R 投出，Esc/失焦取消并保留物品。
- 滚轮和 Tab 切换激活手；瞄准中禁止切换。滚轮在原 `InteractionChoices` 选中设施操作时继续用于选项切换。
- 放置由 `HandPlacement` 统一计算：准星命中表面时按实际 Collider 尺寸与法线吸附，否则在准星前方固定距离放置；本地预览与服务器复核共用该计算。保留 `PlaceableItem.FloorOnly`/`StepStool` 只能平放地面的既有规则。
- 本地新增 `HandHud`（左右槽位、Empty/Holding、激活手边框、拾取/放置/不可操作原因）和激活手线圈高亮；投掷轨迹与放置预览是本地表现。
- 左右手持物挂点、投掷起点和伸手动作统一使用 `PlayerAppearance` 按角色实际左右排序后的臂链，避免骨骼命名相反的角色把左右手显示反。

## 容量与兼容

- 2026-12-18 用户确认左右手各一件。鼠标通过 InteractionContext.Hand 选择槽位，E 使用激活手，仅在拾取且另一手空闲时自动换手。两者共用 Item.Pickup 和 FindInSlot，移除并行的 PickupForSlot、RequestPickupToSlot 及 perSlot 参数。
- 对已有 E 设施，持物短按在松开时交还设施，长按进入投掷。太空保留失重专用操作。放置时只读禁用碰撞体的本地几何，对复合碰撞体采用包围盒近似。
- 黄色准星及目标着色、双槽 HUD、手至放置预览的指示线和瞄准轨迹均在本机绘制。按地图音效配置播放拾取、放置、投掷与取消或受阻反馈。

## 同步

- `Avatar.SharedActiveHand`：激活手（0 左 / 1 右）。
- `Avatar.SharedThrowAim`：投掷瞄准与投掷手（0 无 / 1 左手 / 2 右手）。
- `ItemSnapshot.Hand`：携带物品所在手侧；`Facilities`/`ItemSync` 原有服务器快照与请求链路复用。
- `ItemSync.PlaceItemAtRpc` 从服务器眼位按上报方向重新追踪并重新计算位置与旋转。投掷从本地预测开始，服务器校验后由 `Facilities.TrackFallingItem` 接管物理、以原有 0.1 秒间隔发布快照，休眠时发布最终落点。踢动物体保留原有客户端模拟。客户端与服务器须使用同一版本。
- 每只手最多有一个待确认请求，同一物品不能重复提交。拒绝或超过 4 秒未收到回执时重新应用共享状态。回执按手和序号匹配，过期回执不覆盖新请求。
- `crosshairTargetType`、`crosshairHighlight`、HUD、放置预览和投掷轨迹不联网。

## 2026-12-18 本轮验证

Windows Unity 6000.3.26f1。下表各行独立统计，目录相对于 Artifacts，核对了 summary.json 与 results.xml。

| 范围 | 通过 | 失败 | 忽略 | 目录 |
|---|---:|---:|---:|---|
| 最终定向 PlayMode | 26 | 0 | 1 | 20261218T081544Z-f73fdf-test-playmode |
| 全量 PlayMode | 312 | 0 | 3 | 20261218T081746Z-43c13c-test-playmode |
| 全量 EditMode | 140 | 0 | 0 | 20261218T082928Z-652b3e-test-editmode |

- 中间轮次一次拾取测试未拿到期望物品，改为固定尺寸与间距的三件测试物品。首次全量 PlayMode 唯一失败是 PalaceTaskAssignmentTests 的旧音效列表。已更新完整枚举预期，并在 PalaceInteractionFeedbackTests 中检查各音效数据及单次触发。最终回归覆盖上述修订。
- ActiveHandTests 5/5。覆盖输入切换、满手与自动换手、重复和越距拒绝、Both 与阻挡、实际放置释放、倾斜面与默认位置、阈值及方向、取消和投出。Host 用例覆盖拒绝异常投放后的持物恢复、服务器飞行和落地。
- 2026-12-18 23:29 左右手挂点修复后复测：用户启动的 Unity Editor 中 `ActiveHandTests`（含新增 `HeldItemsUseTheCharactersActualLeftAndRightHands`，逐体型验证左右槽位跟随实际手骨）、`PalaceActionTests.OneHeldItemIsAttachedToHandAndRenderedInTheMirror`、`PalaceRoundTests.PalaceFirstPersonArmsFollowEachCharacterRig` 共 8 项全部通过（`TestResults.xml`，2026-12-18 23:29:16）。本次修复后未再跑全量回归；多人同步仍未验证。
- 忽略项为 CaptureTheLobbyFromThePlayersScreen、ProbeWorldTextRecipes 和 RelayHostConnectsOverWebSockets，各自需要额外环境配置。未执行双客户端及独立服务器、网络延迟或丢包、真人手感、复杂曲面贴合与动画穿模检查。抛物线预览采用点轨迹和射线，实际刚体体积及碰撞反弹可能导致偏差。

## 早期验证记录（双手容量统一之前）

新增 `Assets/Tests/PlayMode/ActiveHandTests.cs`（槽位/滚轮/Tab、短按拾取与双手已满、长按瞄准/取消/投掷、表面吸附与默认距离放置）。

- Validate 通过：`Artifacts/20261217T155712Z-e51a9c-validate`。后续修复在已启动的 Unity Editor 中编译通过（Editor.log 无 `error CS`）。
- 批处理完整 PlayMode：`Artifacts/20261217T160051Z-b4580c-test-playmode`，313 项中 305 通过、5 失败、3 忽略。当时的五项失败均已修复，并在之后的全量运行中确认其中四项通过。
- 通过用户已启动的 Unity Editor 全量 PlayMode（2026-12-18 13:54:18，`TestResults.xml`）：313 项中 308 通过、2 失败、3 忽略。两项失败分别是新增 `ActiveHandTests.ShortPressPicksIntoTheActiveSlotLongPressAimsAndThrowOrCancelReleasesCorrectly` 的输入隔离问题，以及 `ToiletingTests.PuddleAddsDisgustOnlyNearby` 的计时容差（2.0236 vs 2.0±0.02）。前一项已通过虚拟鼠标、关闭测试视角鼠标灵敏度和轮询手势状态修复，随后 `ActiveHandTests` 3/3 通过（2026-12-18 13:55:28）；后一项与本任务无关，在同一进程的交互式 Editor 中因帧时序超出容差，批处理全量中通过。最终测试修复后未再跑一次全量。
- 未验证：多人同步、双客户端物品归属和真人键鼠手感；UnityLockfile/Editor 进程由用户管理，DSH 未启动或清理锁。

## 本轮语义记录

```text
Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/Facility/Item
- NatureCalls/Gameplay/Facility/Toolbox
- NatureCalls/Gameplay/Facility/PaperRoll
- NatureCalls/Gameplay/Facility/PaperVendingMachine
- NatureCalls/Gameplay/Facility/RepairPoint
- NatureCalls/Infrastructure/Input
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- 单件总容量改为每手一件，E 和鼠标共享槽位。

Human Approval:
- 2026-12-18 本任务用户明确指示“确认左右手各允许持有一件物品，统一 E 键和鼠标的持物容量规则，同步更新 GLOSSARY.md”。
```

## 回滚

本轮以工作区原始内容为基线，包含当时尚未跟踪的文件。历史补丁可用 git restore --source=b8c7a1b --worktree -- work/hand-followup-1218/rollback.patch 恢复到本地（先确认该路径没有本地副本），先运行 git apply --check，再对同一补丁执行 git apply。若检查失败，按冲突片段人工核对，保留后续修改。不要对整个工作区执行还原。
