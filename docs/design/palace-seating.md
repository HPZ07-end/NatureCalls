# Palace 坐姿与马桶入座

语义仅以 [Glossary](../../GLOSSARY.md) 为准。2026-12-10 用户批准本会话“统一入座和起身、马桶两次 C、坐姿衣物与擦拭、体型遮挡占用同步验证”，要求完成后推送。起点 `3acdf4ae91bf5f9d94b102b3730808fa3f8a852f`，继续 `codex/palace-toileting-flow`；公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已同步。

## 当前操作

仅 Palace。椅子、沙发、长凳、浴缸沿用伸手预选、短点坐入；床沿新增坐下目标，床面保留躺下。同一张床的两个目标互斥占用。

马桶不用手选，站到开口 1.2 米内，看向马桶后第一次 C 入座。入座不要求脱裤、不启动排泄；等待约 0.75 秒坐稳，双鼠标键下拉脱裤，衣物动画完成后第二次 C 开始约 5 秒大便。开始解除对应忍耐，Ctrl 不改变坐姿，A/D 不再推动身体。坐姿 V 约 3 秒小便，站立小便原有方向校验保留。

完成后继续坐着拿纸、来回擦拭。空手在没有设施目标或扶手的位置短点起身；排泄过程和未坐稳时不能起身。起身约 0.65 秒，站稳后双鼠标键上拉提裤，再冲水。坐姿上拉不提裤；起身不自动清除污染、纸量或未擦净状态。

## 动画与空间

入座分为约 0.25 秒转向、0.20 秒就位、0.30 秒屈膝落座；起身平滑恢复站姿和位置。臀部贴合座位，三种体型保持自身骨骼长度；高人膝部适量抬起避免脚穿地，矮人脚不够地时自然悬垂。没有整体缩放人物。眼位跟随入座和起身平滑过渡，坐着仍可独立观察。

入座检查路线；起身依次检查原站位、前方和左右候选位置，要求有地板、站立净空和畅通路线。出口被挡时保持原位与占用。床沿的路线判断忽略自己所属的床，但不会忽略其他阻挡物。

## 实现与同步

继续采用 `FurnitureSeat`、`FurniturePose`、`Posture.Seated/Lying`、`Toilet`、`PlayerInput` 与 `FacilitySync/Facilities`。`FurniturePose` 接受家具或马桶，统一姿态和过渡。马桶旧的 `Movement.Enter`/Squatting 路径作为其他地图 legacy 保留，在 Palace 改用坐姿。床沿通过 Unity 运行时 API 创建既有 FurnitureSeat 子目标，不编辑场景 YAML，不改变既有资源 GUID。

Toilet 共享条目由 9 项扩至 10 项，新增条目包含入座/起身状态，使用原占用 owner；家具共享条目增加起身标志。客户端只请求入座、开始排泄或起身，服务器重新检查距离、朝向、路线、占用、坐稳、裤子状态与排泄计时。完成排泄不会释放座位，起身完成或断线才释放。远端依据共享占用和状态显示坐姿；联机双方必须使用相同代码版本。

## Semantic Diff

```text
Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Infrastructure/Input
- NatureCalls/Gameplay/Player
- NatureCalls/Gameplay/Facility/Toilet
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- 将 Palace 马桶从下蹲直接排便替换为第一次 C 入座、第二次 C 排便，统一家具与马桶动画，补齐床沿坐姿及坐姿衣物、擦拭、起身与共享占用。

Human Approval:
- 2026-12-10 本会话用户选中方案的四项完成顺序，回复“没问题，完成这个，完成完传github”，选中批注 a3460c9d-ea02-4bed-9936-f243282858ef。
```

## 验证

Windows x64 / Unity 6000.3.26f1。综合 PlayMode 68 通过、Relay 1 明确忽略：`Artifacts/20261209T170507Z-8ed70d-test-playmode/`。补充完整胶囊路线检查与坐姿小便后，专项 17 通过、Relay 1 忽略：`Artifacts/20261209T170909Z-5285d6-test-playmode/`。最终坐垫校准和出口提示专项 5/5：`Artifacts/20261209T171219Z-289a10-test-playmode/`。

坐姿手部显示顺序调整后，家具和 Host 继续通过；鼠标闭环专项最终 1/1：`Artifacts/20261209T171823Z-f1e6d6-test-playmode/`。测试在拖动结束、LateUpdate 完成后读取真实持物手骨骼，避免导入模型左右名称反转与帧采样导致的误判。覆盖实际双鼠标键脱裤、禁止坐姿提裤、鼠标伸手短点拿纸、逐次擦拭、Ctrl 不取消坐姿、坐姿 V、空手点击起身与起身完成后释放。三体型测试覆盖臀部贴合、脚底不穿地、入口墙体、四个出口均被挡、出口提示和另一角色争用。Host 使用真实 FacilitySync RPC 检查入座/排泄分离、共享入座状态、提早结算拒绝、排便后继续占用以及起身后的共享释放。

已检查 `Artifacts/PalaceRuntime/toilet-seated-Swift.png`、`toilet-seated-Balanced.png`、`toilet-seated-Tall.png` 与 `Artifacts/PalaceActions/bed-edge-seated.png`。截图为测试检查机位，未修改游戏摄像机资源。Python 48/48；仓库检查仍仅报告任务前已有 `work/pr50-merge/` 路径问题，未改动该目录与原有构建记录。

真人键鼠、真实双设备 LAN/Relay、新 Player 构建和部署未执行。本机 Host 和本地占用争用测试不替代真实第二设备验收。

最终 EditMode 81/81：`Artifacts/20261209T171923Z-afe43e-test-editmode/`；Validate 通过：`Artifacts/20261209T171940Z-d5e29e-validate/`。已核对 XML、完成回执和退出码。兼容阶段标签 `Stage.Squatting` 暂用于既有大便过程分支，不表示 Palace 身体下蹲；身体采用 `Posture.Seated`，该 legacy 标签在以后统一如厕阶段命名时移除。
