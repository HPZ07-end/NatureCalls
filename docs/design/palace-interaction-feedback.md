# Palace 下蹲脱困、文字操作与交互音效

## 批准与范围

来源：2026-12-10 当前会话用户报告矮人蹲下开柜后无法起身/移动，要求取消交互点外露方块、多选项以文字手选，并增加柜门、冲水、工具拾取和观察者到来音效，完成推送 GitHub。范围仅 Palace；规范见 GLOSSARY。本次起点 1bc585c，公共 dev eed85bf5dec793134f7d22bf3493bd02654838d4 已 sync/ack。

## 修复与操作

旧起身检查的下端点使用 Swift 爬行高度 0.50 m，配合站立碰撞半径会伸入地板，使净空永久为 false。现在检查完整站立胶囊，使用站立半径并保证底部留有离地余量；真实头顶和侧面障碍仍被检查。松开 Ctrl 后无阻挡就站起；真实柜体阻挡时仍保留下蹲，允许 W/S 方向和 A/D 迈步移出。正常如厕、倒地、爬行约束保留。

供排水操作点只保留不可见判定碰撞，不创建方块、面板或动作指示杆；伸手接触实际设备/管道选中。一个设备有多个可达操作时显示文字列表，滚轮切换，短点对应鼠标键确认。条件不满足的选项灰显，执行仍经过原来的工具、距离、视线、占用和服务器校验。旧冲水按钮 Control 方块也移除。浴缸水龙头以金属管表现实际物件。

## 声音

PalaceInteractionAudio 观察已提交的柜门、房间门、冲水次数、携带者和观察者来访次数变化，离线/Host/客户端沿同一状态路径播放，连续相同快照不重播。初次扫描只建立状态基线。专用服务器不创建声音。柜门/门为木质吱呀与碰撞、冲水为渐强渐弱水流和低频旋涡、拾取为短促金属声、观察者为低沉渐入警示。均为本项目原创程序合成 PCM，不使用外部录音；可后续替换素材。

音频按类别缓存，局部交互为 3D 衰减，观察者提示为全局声音。一次播放的 AudioSource 随短音结束释放，Clip 随地图销毁。没有循环重复播放或每帧创建音频对象。

## 验证

专项 PlayMode 2/2：真实虚拟 Ctrl 在三体型开柜后起身，低顶阻挡时可下蹲移出，去除低顶恢复站立；操作点无 Renderer、滚轮改变选项；四类事件各播放一次，相同状态重放无重复，PCM 非静音。第一次虚拟键盘测试未设置 Editor 输入路由而失败，改用项目已有手动 InputSystem 模式后通过。最终完整 EditMode 90/90、Palace/维修/Host/反馈 PlayMode 36/36、Python 48/48 通过。生成/Validate：Artifacts/20261210T094901Z-39d4a1-palace-plumbing；EditMode：Artifacts/20261210T095624Z-8ee192-test-editmode；最终 PlayMode：Artifacts/20261210T100252Z-2e7521-test-playmode。新增文字选择实际开始并完成接头维修；原维修点回归改为验证通用维修契约，物理点选断言由新的文字选项端到端检查替代。

真人音量与听感、双设备 LAN/Relay、macOS、新构建未执行。工作区其他工具准星拾取修改及原有构建记录不纳入本提交。

## Semantic Diff

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/Player/Posture
- NatureCalls/Gameplay/Facility/Pipe
- NatureCalls/Content/Audio

Removed:
- none

Reason:
- 按用户批准修复下蹲脱困，取消外露交互标记，以文字选择同设备操作并增加状态音效。

Human Approval:
- 2026-12-10 当前会话用户明确提出上述三个要求并要求“完成传github”。
