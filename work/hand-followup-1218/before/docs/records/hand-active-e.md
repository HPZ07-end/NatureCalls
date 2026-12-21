# 激活手 E 状态机（2026-12-17）

分支 `feat/hand-active-e`，起点 `b0f0cc9`。保留工作区原有的 `Item.cs`/`PalaceTaskTool.cs` 未提交改动。

## 实现

- `Movement.ActiveHand` 是每个玩家独立的激活手，默认右手；`PlayerInput` 提供左右手持物槽位，槽位状态由实际物品推导（`Item.FindInSlot`），不再维护第二套 Empty/Holding 布尔状态。
- E 短按/长按由 `ActiveHandController` 共用一套状态机处理：短按按 Both > Pickable > PlaceableSurface > None 判定；达到 0.35 秒且激活手有物品进入投掷瞄准，锁定 `throwHand`，松开 E 或 R 投出，Esc/失焦取消并保留物品。
- 滚轮和 Tab 切换激活手；瞄准中禁止切换。滚轮在原 `InteractionChoices` 选中设施操作时继续用于选项切换。
- 放置由 `HandPlacement` 统一计算：准星命中表面时按实际 Collider 尺寸与法线吸附，否则在准星前方固定距离放置；本地预览与服务器复核共用该计算。保留 `PlaceableItem.FloorOnly`/`StepStool` 只能平放地面的既有规则。
- 本地新增 `HandHud`（左右槽位、Empty/Holding、激活手边框、拾取/放置/不可操作原因）和激活手线圈高亮；投掷轨迹与放置预览是本地表现。

## 兼容约定

- 原有左右鼠标手交互（设施、扶手、擦拭等）保留；鼠标拾取仍沿用全局单件容量，E 激活手槽位允许左右各一件。
- E 命中既有非物品设施时继续由 `InteractionController` 处理；因此持物时瞄准设施会优先执行原设施交互，而不是进入投掷瞄准。
- 太空地图的独立失重控制、E/R/F 和 `RequestSpaceRepair` 不改。

## 同步

- `Avatar.SharedActiveHand`：激活手（0 左 / 1 右）。
- `Avatar.SharedThrowAim`：投掷瞄准与投掷手（0 无 / 1 左手 / 2 右手）。
- `ItemSnapshot.Hand`：携带物品所在手侧；`Facilities`/`ItemSync` 原有服务器快照与请求链路复用。
- `ItemSync.PlaceItemAtRpc` 由服务器校验位置、旋转、物品归属后再提交；`RequestThrowWithVelocity` 由所有者本地预测飞行并由服务器校验速度/位置后发布。
- `crosshairTargetType`、`crosshairHighlight`、HUD、放置预览和投掷轨迹不联网。

## 验证状态

新增 `Assets/Tests/PlayMode/ActiveHandTests.cs`（槽位/滚轮/Tab、短按拾取与双手已满、长按瞄准/取消/投掷、表面吸附与默认距离放置）。

- Validate 通过：`Artifacts/20261217T155712Z-e51a9c-validate`。后续修复在已启动的 Unity Editor 中编译通过（Editor.log 无 `error CS`）。
- 批处理完整 PlayMode：`Artifacts/20261217T160051Z-b4580c-test-playmode`，313 项中 305 通过、5 失败、3 忽略。当时的五项失败均已修复，并在之后的全量运行中确认其中四项通过。
- 通过用户已启动的 Unity Editor 全量 PlayMode（2026-12-18 13:54:18，`TestResults.xml`）：313 项中 308 通过、2 失败、3 忽略。两项失败分别是新增 `ActiveHandTests.ShortPressPicksIntoTheActiveSlotLongPressAimsAndThrowOrCancelReleasesCorrectly` 的输入隔离问题，以及 `ToiletingTests.PuddleAddsDisgustOnlyNearby` 的计时容差（2.0236 vs 2.0±0.02）。前一项已通过虚拟鼠标、关闭测试视角鼠标灵敏度和轮询手势状态修复，随后 `ActiveHandTests` 3/3 通过（2026-12-18 13:55:28）；后一项与本任务无关，在同一进程的交互式 Editor 中因帧时序超出容差，批处理全量中通过。最终测试修复后未再跑一次全量。
- 未验证：多人同步、双客户端物品归属和真人键鼠手感；UnityLockfile/Editor 进程由用户管理，DSH 未启动或清理锁。

Semantic Diff: proposed change。现有 `GLOSSARY.md` 的 Item 条目仍写“同时最多手持一件物品”，本次按用户要求实现左右手各一件，需人工确认后更新权威语义。
