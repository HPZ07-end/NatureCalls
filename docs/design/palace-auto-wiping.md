# Palace 按住自动擦拭

> 2026-12-23 用户决定删除穿脱裤，擦拭改为按住 F 自动取纸。下文相关步骤为历史记录，以 [Glossary](../../GLOSSARY.md) 为准。

语义仅以 [Glossary](../../GLOSSARY.md) 为准。2026-12-10 用户批准替换精确手部定位与来回拖动，要求实现后推送 GitHub。起点 `ccc2491bc8517b86e661f905ab0111dd7e2ec377`，分支 `codex/palace-toileting-flow`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已同步。

## 操作与反馈

仅 Palace。排便结束、外裤完全脱下、手里有厕纸后，按住持纸手对应的鼠标键：左手按左键，右手按右键。不需要移动鼠标、寻找臀部或对准身体目标。角色自动把手移到可触及的擦拭位置并播放小幅往返动作，显示本次进度、剩余次数和纸量。

每 0.8 秒完成一次、消耗一份纸。原有普通 2 次、溅身 3 次、严重污染 4 次保留，对应约 1.6／2.4／3.2 秒；每卷仍为 12 份。松开立即中断，已完成次数保留，未完成的一次不耗纸且下次从零开始。擦净后自动停止，继续按住不会多耗纸；松开保留厕纸，下一次短点才可放下或挥手投掷。未擦净时短点不会放下纸。

纸耗尽、失去纸、提裤、开始排泄、呕吐、Esc/失焦、双鼠标键衣物手势或终局会中断。手中物品在 Esc 后保持可见的修复继续保留。仍可在坐姿中完成擦拭，起身提裤流程不变；其他地图继续使用原有擦拭方式。

## 实现与同步

继续采用 PlayerInput、GaitControls、PlayerAppearance、同步组件、PlayerNeeds 和 PaperRoll。`PlayerInput.Wiping` 处理按住、进度和手部动作；`ToiletRules.WipeSeconds` 保存纯数值 0.8 秒。已移除 GaitControls 的旧 WipeTravel/WipeDirection 等精确手势状态和判定，不保留第二套擦拭入口。

联机通过玩家自己的 `同步组件.Wiping` 发送开始/心跳/停止，心跳约每 0.1 秒一次，超过 0.35 秒未收到则取消。服务器重新检查外裤、未擦净、排泄/呕吐/移动状态及实际持纸，独立计时、每满 0.8 秒扣一份纸并更新剩余次数和碗内纸。客户端不会上报可自定的耗时或纸量。旧瞬时 WipeRpc 在 Palace 直接拒绝，防止绕过长按；其作为 legacy 仅保留其他地图调用，待那些地图的输入迁移后再删除。

没有新增按键、资产或第三方包；新部分类型由 Unity 导入并保留 `.meta`。联机双方需使用同版代码。

## Semantic Diff

```text
Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Infrastructure/Input
- NatureCalls/Gameplay/Facility/PaperRoll

Removed:
- none

Reason:
- 按用户批准，将 Palace 精确定位与左右拖动擦拭替换为每 0.8 秒一次的按住自动擦拭，增加中断保留、未擦净短点防放下、擦净自动停止及服务端计时。

Human Approval:
- 2026-12-10 本会话用户在“按住自动擦拭”方案后明确回复“好的，替换，完成传github”，方案包含 0.8 秒一次、原次数保留、松开中断和防误放下。
```

## 验证

初轮输入与本机 Host 回归 4/4：`Artifacts/20261209T175541Z-b1f5b3-test-playmode/`。覆盖左右手完全不移动鼠标的按住擦拭、部分时长不累积、2/4 次需求、擦净后长按不浪费、短点保护、擦净恢复放下、Esc 后继续使用、服务器拒绝旧瞬时 RPC、心跳超时与提裤期间请求拒绝。综合 PlayMode 49 通过、Relay 1 忽略：`Artifacts/20261209T175822Z-28df17-test-playmode/`，含旧地图用纸、缺纸与徒手擦拭兼容回归。补充中途 Esc 清零及纸耗尽边界后，专项 1/1：`Artifacts/20261209T180230Z-2b33dd-test-playmode/`。纸量不足时仅消费实际拥有的一份并保留未擦净和剩余需求，不会凭空补完。

最终 EditMode 81/81：`Artifacts/20261209T180302Z-919b84-test-editmode/`；Validate 通过：`Artifacts/20261209T180315Z-38313f-validate/`。Python 48/48；仓库检查仍只报告任务前已有的 `work/pr50-merge/` 路径问题，未改动该目录或检查器。

真人键鼠、真实第二设备 LAN/Relay、新 Player 构建和部署未执行。本机 Host 不代替双设备验收。
