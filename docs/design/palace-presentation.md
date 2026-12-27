# Palace 检修镜头、马桶状态与手写字体

> 2026-12-17 更新：#73 已移除观展者及其音效。下文涉及该功能的内容仅保留为历史记录。

## 范围和来源

2026-12-10 当前会话用户要求修复检修门进入后镜头停在外面、所有 UI 改手写体、马桶状态改成选中后弹出且不影响卷纸、观展者来访增加喃喃自语。本轮起点 d26f986，公共 dev 起初为 eed85bf5dec793134f7d22bf3493bd02654838d4；交付前公共 dev 合入此前角色操作 PR，复查 Glossary 新增段均为当前分支已有规则，确认 464fc4840d81d1bc14e99e189a174be7a93854a0 已 sync/ack。行为以 GLOSSARY 为准。

## 实现

Palace 的镜头分支此前忽略爬行眼位，并保留低头后身体俯视插值；进入夹层后可能仍处于楼板上方。检修穿越/爬行时直接使用 Movement.ViewOrigin/ViewRotation，清除俯视插值；进入时恢复平视，保持朝向。输出镜头和 Eye 均做回归，不能只断言角色坐标。

马桶附近默认只有短“查看马桶状态”提示，不自动展开整组状态。选择后显示角落状态面板和可达操作文字；不以 UI 选择作为服务器权限依据，服务器仍校验真实工具、范围与占用。移远、开始穿越、取纸/指向物品或 Esc 收起。手部冲水/补水提示保留简短动作和蓄力信息，水箱/污染/堵塞详情放到已选择面板。面板不使用 EventSystem 射线目标，不拦截卷纸拿放。

所有 UGUI、TextMesh 世界文字和 IMGUI 使用 HandwritingFont.Shared；场景加载和运行时新建文字统一应用。共有字库不随单个窗口销毁。字体为未修改的 LXGW WenKai Lite Regular v1.530（霞鹜文楷轻便版），随 Assets/Resources/Fonts 分发；完整 OFL 1.1 与原始版权声明见同目录 OFL.txt，下载来源、版本和 SHA-256 见 README.txt。官方来源：https://github.com/lxgw/LxgwWenKai-Lite 。无需目标电脑安装本地字体。

观展者到来在原警示之外播放约 4.2 秒的低音量模糊自语，采用原创声带谐波/元音共振峰与气声合成，不含可辨识台词。延后约 0.4 秒进入，不重复跟随每帧/快照播放；专用服务器静音。

## 验证

专项 PlayMode 3/3 已通过：穿越前先低头、逐帧检查眼位与最终实际输出镜头在夹层中并可返回；字库含主要中文 UI 字形且所有现存 UGUI 使用共享字库；马桶状态初始关闭、选择打开、纸张拿放收起并禁用冲突目标；低语只触发一次且 PCM 非静音。首次测试以 180 帧作为穿越截止，批处理高帧率时提前结束，改为实际穿越完成/时间上限后通过。

Windows Unity 6000.3.26f1 完整 EditMode 90/90（Artifacts/20261210T103510Z-9c5348-test-editmode），Palace/维修/反馈/单进程 Host/大厅文字 PlayMode 41/41（Artifacts/20261210T103526Z-54efd3-test-playmode），Python 48/48；生成/Validate 通过（Artifacts/20261210T102502Z-7eb42f-palace-plumbing）。换装及水面大厅的手写文字截图已检查。真人字体观感/低语听感、双设备、macOS、新构建未执行；既有并行工具准星拾取改动与原构建记录不纳入本次提交。

## Semantic Diff

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Gameplay/Facility/Pipe
- NatureCalls/Gameplay/Facility/Toilet
- NatureCalls/Content/Art
- NatureCalls/Content/Audio

Removed:
- none

Reason:
- 按用户要求修复检修眼位跟随、统一手写体、马桶状态改为选择后显示并避让纸张交互、叠加观展者低语。

Human Approval:
- 2026-12-10 当前会话用户明确提出上述四项修订。
