# Palace 步态失衡实现与验证

> 2026-12-16 起人物移动按用户指令统一为 WASD 前后左右（见 [Glossary](../../GLOSSARY.md) 的 WASD 方向移动修订）。脚步由按住方向键自动左右交替迈出，节奏固定时失衡值保持平稳；`GaitState` 的间隔比较、失衡/摔倒/保护与同步规则仍保留，键盘不再通过不均衡的 A/D 按键节奏触发摔倒。本文下方 2026-12-10 的 A/D 键位描述属于当时实现的历史记录。

2026-12-10，任务起点 `3f00e7d9b66f620b4c5c33a69347742aeb3dcbad`，公共 `origin/dev` 为 `eed85bf5dec793134f7d22bf3493bd02654838d4`。开始任务已 fetch，并确认公共 Glossary 自已记录确认点无变化。领域规则以 [Glossary](../../GLOSSARY.md) 中 Slipping 的 Palace 扩展为准。

## 实现

采用既有 Slipping 和 Palace 步态名称，不新建另一套姿态语义。`GaitState` 是 Player 内的普通 C# 状态，未提取新 Core 架构；`Gait` 连接表现与碰撞净空。现有 `GaitControls` 只向判定提供真正被接受的步态阶段：左右脚按住、左右脚落地、双脚落稳。预存窗口不作为按住时间，超长按住不补走步幅。

2026-12-10 用户修订：改为相邻有效起步间隔比较。第三次交替起步开始计算 |间隔差| / 平均间隔；绝对差 ≤0.10 秒或比例 ≤25% 时失衡值减少 10，否则增加（比例−25%）×40，单次上限 30，总值 0–100。只从接受的起步阶段边沿取样，不累计按住秒数，不设单脚长按警告或超时摔倒。全部松键且双脚落稳 0.60 秒后清除节奏记录，每秒恢复 30。失衡方向只服务表现，不再反向抵消分数；保持稳定节奏才降低分数。原 30/60/100 阈值、1.80 秒倒地起身及 1 秒保护保留。起步仍受现有 280 毫秒最小周期限制，因此真实操作用 0.30/0.70 秒间隔验证第七次起步摔倒；方案中的 0.20 秒示例不改变已有步态接受窗口。

倒地采用可见模型侧倒和手臂展开，不搬动玩家根节点或关闭碰撞胶囊；镜头降低且侧倾不超过 4°。胶囊保持原站立占地，阻止倒地穿墙、向墙另一侧位移；起身前和起身期间检查站立净空，受阻保留倒地状态。模型仍保留自身骨骼与体型。落脚使用运行时生成的短触地音，踉跄时音调降低，无新增第三方音频。手中物品继续沿既有持物骨骼表现，不主动掉落。

倒地停止手脚输入，维修 CanWork、污物 CanClean、自动擦拭和服务器设施入口均拒绝倒地玩家；服务器立即停止清洁、擦拭、接注水。急迫值、湿地与体型参数不加入新的平衡倍率，不增加污染或镇定值扣除。

联机沿用 `PlayerSync` 子类，新增所有者 RPC 和服务器写入的 NetworkVariable；客户端发送阶段变化及 50 毫秒心跳，不发送自定平衡分数、按住秒数或倒地结果。服务器验证 Palace、阶段范围、姿态、如厕、穿越及交替步态，以自己的帧时间累计；250 毫秒无心跳即放弃未完成的步组。倒地阶段由服务器继续推进并同步，失焦不能取消已触发的倒地。其他地图不运行此判定。

## 验证

以下为上一版证据；本次节奏修订的结果另列于本节末，不以旧结果代替新测试。

规则 EditMode 首轮 4/4 通过，证据 `Artifacts/20261209T191116Z-5612de-test-editmode/results.xml`。新增真实 A/D 不等时输入、实际碰撞/净空、持物与三体型验证，以及本机 Host 服务器计时/操作拒绝回归；最终扩大回归 25/25 通过（`Artifacts/20261210T035051Z-87b403-test-playmode/results.xml`），覆盖 PalaceRoundTests、PalaceActionTests、Host 道具与维修；完整 EditMode 85/85（`Artifacts/20261209T191941Z-2084f6-test-editmode/results.xml`）。Validate 通过（`Artifacts/20261210T035516Z-1155d7-validate/validate.ok`），Python 48/48、diff --check 通过。仓库检查仅报告任务前已有 `work/pr50-merge/` 缺失文件。已检查三体型倒地截图 `Artifacts/PalaceActions/gait-fall-{Swift,Balanced,Tall}.png`。

真人手感、双设备 Host/Client、远程专用服务器、新 Player 构建与部署尚未执行；单进程 Host 不替代双设备测试。只创建草稿 PR，不合并，不伪造其他成员 Review。

本次节奏修订：Validate 通过（`Artifacts/20261210T040844Z-cc1132-validate/validate.ok`），完整 EditMode 85/85（`Artifacts/20261210T040652Z-965719-test-editmode/results.xml`），相关 PlayMode 4/4（`Artifacts/20261210T040731Z-3c194e-test-playmode/results.xml`），Python 48/48、diff --check 通过。PlayMode 验证实际不等间隔起步、原步幅不变、倒地/净空/持纸与三体型、Host 长按不摔及节奏失衡的服务器判定。本次未重跑旧版 25 项完整 Palace 回归，也未做真人、双设备、新构建和部署。

## Semantic Diff

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/Player/Posture/Slipping
- NatureCalls/Infrastructure/Input

Removed:
- none

Reason:
- Palace 交替步态增加确定性的失衡、纠偏、停步恢复、起步节奏比较与倒地接管；Slipping 扩展至干地上的步态失衡。

Human Approval:
- 用户纠正为“按下A和D的时机不均衡”，在重拟节奏方案后明确回复“修改，完成传github”（2026-12-10）。
