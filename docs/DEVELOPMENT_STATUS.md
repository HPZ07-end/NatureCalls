2026-12-14 太空制氧显示修订：可制取量只随尿量变化；空气有足够空间时处理本次全部尿量，达到上限时保留剩余。macOS Unity 6000.3.26f1 太空工程和收集 PlayMode 23/23；人工 UI 待验收。Semantic-Diff: changed（本地玩法提案，正式规则待团队确认）。

2026-12-14 太空本地制氧试验：D 舱增加储尿罐及过滤设备占位，对准按钮按 E 查看并确认，临时 1 尿量换 0.2 空气，3 秒完成并受剩余空间限制。单人本地，不含联机同步。macOS Unity 6000.3.26f1 太空 PlayMode 26/26；设备与床、扶手、厕所碰撞检查及单项交互通过，实际体验待验收。Semantic-Diff: changed（本地玩法提案，正式规则待团队确认）。

2026-12-14 太空本地尿量收集：胶囊排尿按实际尿意累计；舱外尿滴按 1/4、1/4、1/2 保存并在吸取时各计一次，粪便不增加库存，UI 显示当前库存。仅单人本地，规则待团队确认。macOS Unity 6000.3.26f1 太空交互 PlayMode 25/25，补充失禁份额胶囊 PlayMode 8/8；实际 UI 待验收。Semantic-Diff: changed（本地玩法提案）。

2026-12-14 太空 AED 柜门与拾取：红柜默认关闭，E 开关柜门，打开后可用 E 拾取 AED，R 放下；仅本地占位，尚无救援流程。macOS Unity 6000.3.26f1 太空工具和维修 PlayMode 17/17，另通过柜门开、取、关单项测试；真人交互待验收。Semantic-Diff: changed（本地交互提案，正式语义待确认）。

2026-12-14 太空 AED 场景占位：B 舱墙上新增红色小柜、黄色 AED 方盒和提手，纯色材质可后续替换贴图。macOS Unity 6000.3.26f1 太空工具相关 PlayMode 13/13，含与扶手、应急舱不相交的检测；实际位置和观感待用户验收。Semantic-Diff: none（场景外观）。

2026-12-14 太空失能标识修订：提示改为呼吸心跳停止、等待救援，本地失能人物头顶显示红色标记；AED 和多人同步未接。macOS Unity 6000.3.26f1 工具和镜面 PlayMode 14/14，镜中实际观感待验收。Semantic-Diff: changed（本地玩法提案，正式语义待确认）。

2026-12-14 太空失能本地试验：生命值归零停止移动交互、退出扶手、提示等待救援，人物模型轻微倾斜摆动；F6 本地测试。AED、恢复及多人同步未实现。macOS Unity 6000.3.26f1 工具、维修及扶手 PlayMode 20/20，实际观感待验收。Semantic-Diff: changed（本地玩法提案，正式语义待确认）。

2026-12-14 太空陨石本地试验：F10 触发 15 秒预警、5 秒撞击；未进入并关门的玩家暂定每秒受伤 3 点，撞击结束后随机生成 A/C/D 舱破洞并显示文字通告，之后开始额外漏气。仅单机测试，自动排程、语音、联机同步未接；已耗用钢板须重进才能再测试。macOS Unity 6000.3.26f1 太空相关 PlayMode 21/21；人工体验待验收。Semantic-Diff: changed（本地玩法提案，正式语义待确认）。

2026-12-14 太空辐射风暴本地试验：F9 触发 15 秒预警和 10 秒风暴，玩家必须进入 B 舱屏蔽舱并关门才免受临时每秒 2 点伤害；屏幕提示各阶段。未接自动排程、倒地或多人同步；正式语义待团队确认。macOS Unity 6000.3.26f1 太空工具、维修及胶囊 PlayMode 20/20；真人体验待验收。Semantic-Diff: changed（本地玩法提案）。

2026-12-13 太空工具摆放调整：柜体缩至上次尺寸的 75%，大钢板保持尺寸并放置在柜外无重叠位置，锤子和吸取装置留在柜内。macOS Unity 6000.3.26f1 太空工具、维修与胶囊 PlayMode 19/19；另通过柜门关闭时可取钢板的单项测试；实际观感待人工验收。Semantic-Diff: none（场景摆放调整）。

2026-12-13 太空工具位置修订：钢板放大到最初三倍，补片再放大；调整锤子的竖直轴朝向，吸取装置在柜内寻找无碰撞位置。macOS Unity 6000.3.26f1 太空工具、维修与胶囊 PlayMode 19/19；实际方向和摆放待人工验收。Semantic-Diff: none（场景及表现调整）。

2026-12-13 太空本地工具与场景调整：放大加深柜体、放大钢板及补片并应用现有纹理；调整锤子朝向、持物靠墙收回及吸取装置初始位置。macOS Unity 6000.3.26f1 太空工具、维修与胶囊 PlayMode 19/19；实际尺寸、动画、贴图和靠墙观感仍需人工验收。Semantic-Diff: none（场景及表现调整）。

2026-12-13 太空本地维修修订：手持钢板在破洞按 E 固定后，拿锤子长按 E 维修；第一人称显示四处敲击，钢板持有朝向调整。工具放下前检测实体重叠并提示调整位置；持物显示仍是视觉副本，不具完整物理约束。macOS Unity 6000.3.26f1 太空工具及维修 PlayMode 11/11；实际画面、柜内摆放和手持防穿模待人工检查。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地工具交互：吸取装置支持与维修工具相同的 R 键蓄力投掷，短按 R 按第一人称持物显示的位置和朝向放下；投掷前同步物理坐标。macOS Unity 6000.3.26f1 太空工具 PlayMode 7/7；实际手感待验证，本次 fetch 超时。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地持物显示：本地第一人称显示锤子、钢板与吸取装置，放下后隐藏持物副本；其他地图沿用原显示。macOS Unity 6000.3.26f1 太空工具及胶囊 PlayMode 13/13；第一人称画面和工具碰撞待人工确认。Semantic-Diff: none（表现调整）。

2026-12-13 太空本地生命值试验（起点 `068402d`；本次 fetch 超时）：生命值初始 100，胶囊外失禁暂定扣 10，胶囊内安全处理及主动排泄不扣血；HUD 显示生命值。倒地、AED 和联机尚未实现。macOS Unity 6000.3.26f1 胶囊、污物和维修 PlayMode 10/10；实际界面待验证。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地污染试验（起点 `068402d`，已 fetch 的 dev 为 `75a02f6`）：未清理污物每件每秒额外消耗 0.1 空气，吸取时立即停止该件消耗，与基础消耗和漏气叠加；HUD 显示污染状态。仅本地太空原型，数值暂定，不含联机同步。macOS Unity 6000.3.26f1 胶囊、污物和舱壁维修 PlayMode 10/10；实际观感待验证。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地清理试验（起点 `068402d`）：新增工具柜附近的吸取装置占位模型；持有时长按 F 瞄准并逐个吸取漂浮污物，带缩小动画，仅限本地太空原型。macOS Unity 6000.3.26f1 胶囊及污物 PlayMode 6/6；实际手感待验证。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空本地如厕表现试验（起点 `068402d`；本次 fetch 超时）：按用户要求，胶囊内 C/V 触发短暂抽吸效果，胶囊外可主动 C/V 或满值失禁；尿液、稀便生成三个无重力小球，硬便和软便使用既有模型。macOS Unity 6000.3.26f1 胶囊及污物 PlayMode 4/4，先前移动和维修相关 11/11；实际观感未验证。Semantic-Diff: changed（本地玩法提案，正式规则须团队确认）。

2026-12-13 太空投掷及本地 UI 修订（起点 `068402d`；公共 dev fetch 成功）：按用户要求，轻蓄力投掷不再持续飞到墙壁；暂定距离随蓄力在 0.6–7 米变化，遇到碰撞提前停止，短按仍原地放下。倒计时移至上方居中并增大，通知下移；空气下方增加不代表真实生命值的空占位条。macOS Unity 6000.3.26f1 太空道具和维修 PlayMode 8/8 通过；画面及手感待用户确认。Semantic-Diff: changed（离线原型投掷范围为测试值，正式规则待团队确认）。

2026-12-13 太空本地 UI 排版（起点 `068402d`；本次 fetch 超时）：集中本地状态、事件和互动提示，取消扶手与维修重复提示，放大文字并按分辨率缩放；仅太空本地场景启用。macOS Unity 6000.3.26f1 太空移动、胶囊、扶手及维修 PlayMode 13/13 和原对抗 HUD 1/1 通过；实际分辨率与画面观感待用户确认。Semantic-Diff: none（仅调整表现）。

2026-12-12 太空本地测试原型（起点 `75a02f6`；公共 dev `75a02f6` 已 fetch）：用户要求试验空气储备、10 分钟倒计时与破洞维修；仅 `SpaceMapV2Prototype` 本地直接测试启用，不接入联机和正式结算。空气初值 100、每秒基础损耗 0.1、每处破洞额外损耗 0.5 为临时测试数值，维修停止额外漏气；时间到停止计时，不判胜负。macOS Unity 6000.3.26f1 相关 PlayMode 5/5 通过；真人画面、联机、正式结算和完整测试未执行。Semantic-Diff: changed（试验性提案，正式规则及权威术语须团队确认）。[提案](design/space-air-prototype.md)

2026-12-10 检修镜头与 UI 修订（起点 d26f986，公共 dev 交付前更新为 464fc4840d81d1bc14e99e189a174be7a93854a0，已复查语义并 sync/ack）。修复 Palace 夹层穿越/爬行时镜头仍保留外部俯视眼位；全部现有 UGUI、TextMesh、IMGUI 统一内置霞鹜文楷轻便版手写字体（OFL 1.1）。马桶状态仅选择后展开，拿纸、移远或 Esc 收起，服务器权限不依赖本地 UI；观展者来访追加一次低音量原创模糊自语。Unity 6000.3.26f1 Windows EditMode 90/90、相关 PlayMode 41/41、Python 48/48、生成/Validate 通过，已检查手写文字截图。真人听感、双设备、macOS、新构建未执行。Semantic-Diff: changed。[实现与证据](design/palace-presentation.md)

2026-12-10 Palace 下蹲脱困与交互反馈（起点 `1bc585c`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）：修正 Swift 起身检测胶囊伸入地板，真实障碍下允许下蹲移出；移除外露交互方块，设施多选项以滚轮文字选择、同手短点确认。加入原创程序合成柜门/房间门、冲水、拾取、观察者到来音效，按共享状态变化播放并去重。生成/Validate、完整 EditMode 90/90、相关 PlayMode 36/36、Python 48/48 通过。真人听感、双设备、新构建未执行。Semantic-Diff: changed。[操作与证据](design/palace-interaction-feedback.md)

2026-12-10 Palace 检修夹层灰面与封闭修复（起点 `a4291de`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）：恢复完整且隐藏的结构地板，修复与木地板共面闪烁及重复切分；检修区改为楼板下实体封闭夹层，仅保留厕所旁墙板入口，开板后以两侧扶手往返，取消旧地面入口。网格开口保留材质/UV和原资源备份，检修梯默认折叠。实际走廊和入口渲染已检查；生成/Validate、完整 EditMode 90/90、相关 PlayMode 34/34 通过。真人、双设备、新构建未执行。Semantic-Diff: changed。[原因、操作与证据](design/palace-plumbing.md)

2026-12-10 Palace 统一供排水（起点 `a96a0b9`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 fetch/sync/ack）：马桶、洗手台、浴缸接入分级供排水、储水与守恒转移、局部和共用管段故障、内外维修占用及共享状态。补充矮人检修环路、贴地铰链入口、高处控制和检修梯，按用户反馈消除夹层交汇重叠与悬浮标签。Unity 6000.3.26f1 Windows 生成/Validate、完整 EditMode 90/90、相关 PlayMode 33/33（含本机 Host）、Python 48/48 通过；布局预览已检查。真人手感、双设备联机、macOS、新构建未执行。Semantic-Diff: changed。[实现、操作与验证](design/palace-plumbing.md)

2026-12-10 Palace 步态修订（起点 `bb1be13`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）：按用户纠正替换为有效 A/D 起步间隔比较，0.10 秒/25% 容错，稳定减 10，失衡增量（比例−25%）×40、单次最多 30；停稳 0.60 秒重置节奏并每秒恢复 30。移除单脚长按警告和超时摔倒，按住时长仅影响步幅。保留原倒地、净空、持物和服务器同步。完整 EditMode 85/85、相关 PlayMode 4/4、Validate、Python 48/48 通过。真人、双设备、新构建和部署未执行。Semantic-Diff: changed。[实现与证据](design/palace-gait-balance.md)

2026-12-10 Palace 步态失衡（起点 `3f00e7d`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 fetch/sync/ack）。按批准方案接通左右落脚时差、偏移纠正、停步恢复、单脚超时、倒地/起身及保护；保持碰撞、持物，限制侧倒表现与镜头，检查起身净空，停止持续交互。联机由服务器独立计时、校验阶段和姿态并共享状态。Windows Unity 6000.3.26f1 完整 EditMode 85/85、最终 Palace/Host PlayMode 25/25、Validate、Python 48/48 通过，三体型倒地截图已检查。仓库检查仅任务前已有 work/pr50-merge/ 路径问题。真人手感、双设备、新构建和部署未执行。Semantic-Diff: changed。[参数、实现与验证](design/palace-gait-balance.md)

2026-12-10 Palace 按住自动擦拭（起点 `ccc2491bc8517b86e661f905ab0111dd7e2ec377`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）。按批准方案替换精确臀部定位与来回拖动：持纸手按住对应鼠标键，每 0.8 秒一次；保留 2/3/4 次需求，未完成计时在松开、Esc、失去工具等中断时清零且不耗纸，擦净后自动停止。未擦净短点防放下，擦净后恢复抓放，增加动作和进度提示。服务器独立计时与心跳校验，Palace 拒绝旧瞬时擦拭 RPC，其他地图旧规则保留。Windows Unity 6000.3.26f1 综合 PlayMode 49 通过、Relay 1 忽略，最终 Esc/纸耗尽专项 1/1，EditMode 81/81、Validate、Python 48/48 通过；仓库检查仅原有 work 路径问题。真人手感、双设备 LAN/Relay、新构建和部署未执行。Semantic-Diff: changed。[操作、参数与证据](design/palace-auto-wiping.md)

2026-12-10 Palace Esc 后厕纸消失与左手举起修复（起点 `e3db33095bbf3e02b2f8195faee1c55801cfd5cd`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）。复现鼠标释放后持物模型误切到身体隐藏层及 legacy 举手姿态；修复持物显示与交互提示可见性耦合，保留物品与手侧绑定，暂停操作时双手放低，恢复后左右手均可移动并继续擦拭。补充持纸操作提示。Windows Unity 6000.3.26f1 PlayMode 4/4、EditMode 81/81、Validate 通过；测试含左右手 Esc 前后不掉纸、不隐藏、不换手，空手放低与持纸继续使用、完整坐姿流程、原抓放和本机 Host。真人键鼠、双设备、新构建和部署未执行。Semantic-Diff: none。[问题与验证](design/palace-seating.md)

2026-12-10 Palace 坐姿与马桶入座（起点 `3acdf4ae91bf5f9d94b102b3730808fa3f8a852f`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）。统一家具/马桶约 0.75 秒入座和 0.65 秒起身，新增床沿坐姿与床面互斥；马桶第一次 C 入座，坐稳脱裤后第二次 C 排便，坐姿 V 小便，排便后保持坐姿占用。接通坐姿双键脱裤、鼠标拿纸和擦拭、空手短点起身及站稳提裤；三体型腿长适配、完整胶囊路线及四候选站位检查、起身受阻提示、服务器请求与共享状态。Windows Unity 6000.3.26f1 综合 PlayMode 68 通过、Relay 1 忽略；补充专项 17 通过、Relay 1 忽略，最终鼠标手部闭环 1/1；EditMode 81/81、Validate、Python 48/48 通过。已检查三体型马桶和床沿截图。仓库检查仅原有 work 路径问题；真人手感、真实双设备 LAN/Relay、新构建和部署未执行。Semantic-Diff: changed。[操作、参数与证据](design/palace-seating.md)

2026-12-10 Palace Ctrl+C 修复（起点 `c1c1341a8022bdec3b99ea7362234e893586eaf4`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）。显式 Ctrl+C 在排便条件检查前结束脚步并应用下蹲，保持左 Shift 憋便、Ctrl 只下蹲；未脱完外裤、未落地、未对准、占用及故障给出具体提示。旧流程持续 Ctrl 已可完成，尚未确认真人故障的唯一原因。Windows Unity 6000.3.26f1 专项 PlayMode 3/3、Validate 通过；未执行真人键鼠、双设备联机或新构建。Semantic-Diff: none。[验证记录](design/palace-toileting-flow.md)

2026-12-10 Palace 水量、堵塞与清洁阶段（起点 `64a4985ec8af5fe7099ad0b59279a3e1eb693d3e`，`codex/palace-toileting-flow`，公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）。接通 6 升水箱自动补水、3 升桶按住部分接水/注水及余水、鼠标蓄力三档冲水、两轮正常脏冲堵塞、疏通器四次压拔及满水强冲、额外 4 升后溢出、1 升预冲洗后拖地和房间物件震动。服务器计时、校验、共享水量和预冲洗状态；其他地图保留 legacy 行为。Windows Unity 6000.3.26f1 综合 PlayMode 66 通过、Relay 1 忽略，最终忙碌状态补丁专项 3/3，EditMode 81/81、Python 48/48；Validate 通过。仓库检查仅原有 work 路径问题。真人手感、双设备联机、新构建和部署未执行。Semantic-Diff: changed。[参数、操作与证据](design/palace-water-and-cleanup.md)

2026-12-09 Palace 如厕联机俯角校验补丁（主功能提交 `2812f5cb376452fd8b55467eb09b74f2ab8a372b`）。开始请求携带瞄准俯角，服务器结合身体位置和水平朝向验证小便对准，拒绝非法值；不依赖未同步的远端镜头。修正 Host 回归中 Palace 需求上界的旧计时假设。专项 PlayMode 14 通过、Relay 1 忽略，当前源码 Validate 通过；主功能综合 65 项和 EditMode 74 项记录见下。未执行真实双设备、新构建或部署。Semantic-Diff: none。[验证记录](design/palace-toileting-flow.md)

2026-12-09 Palace 如厕闭环第一阶段（`codex/palace-toileting-flow`，起点 `1061c1ae9c322e3909ea52d3ec62c35349c7b882`，依赖已推送手脚控制分支；公共 dev `eed85bf5dec793134f7d22bf3493bd02654838d4` 已 sync/ack）。按用户批准接通外裤完全脱下、身体对准后 C 大便/V 小便、5/3 秒过程与需求分别清空、进碗/碗沿/落地/溅身差异、每卷 12 份、逐次有效擦拭与正常冲水清空碗内纸，修正马桶粗碰撞挤出擦拭区及站起卡住问题。水箱初始 6 升、额外容水 4 升和缺水堵塞比例只保存为后续边界，不实现水量/力度/堵塞/人工补水/矮人专属能力。Unity 6000.3.26f1 Windows x64 PlayMode 65 通过、Relay 1 忽略，EditMode 74/74、Validate 通过，Python 48/48；真实本机 Host RPC 检查开始和计时、重复擦拭及裤子状态、纸量共享和冲水。已检查姿态、碗内纸与污染截图。仓库检查仅原有 work 路径问题。真人手感、双设备联机、新 Player 构建及部署未执行。Semantic-Diff: changed。[规则、审批与验证](design/palace-toileting-flow.md)

2026-12-09 Palace 松键停车与伸手选择（起点 `224b6e61e00b4b964720d99f176eed47cf48f45b`，公共 `origin/dev` `eed85bf5dec793134f7d22bf3493bd02654838d4` 已同步确认）。按住推进、松键停止身体位移，脚部单独落地；下一步预存缩至 60 毫秒，双键全部松开清除预存。门、拾取及设施统一伸手预选、短点确认，持物手接通接水、选点倒水和维修，拖把清洁可持续、中断和完成，物品挥手松开沿重力轨迹飞行。通过 Unity API 在浴室补入既有拖把模型，保留单件持物及其他地图操作。Unity 6000.3.26f1 Windows x64 PlayMode 44 通过、Relay 1 忽略，EditMode 70/70，Validate 通过，Python 48/48；本机 Host 走真实投掷共享及倒水 RPC 并拒绝超距选点。仓库检查仅原有 `work/pr50-merge/` 路径问题。真人手感、双设备联机、新 Player 构建和部署未执行。Semantic-Diff: changed，NatureCalls/Infrastructure/Input，审批为本会话用户确认的步行方案与 Palace 伸手选择规则。[操作与验证](design/character-controls.md)

2026-12-09 Palace 镜头稳定性修复（起点 `75853c04a617e99472a279640fbcbaae7f202864`）。修正全身俯视过渡造成的水平朝向翻转，位置平滑、显示阈值迟滞，锁定鼠标第一帧丢弃归中位移，镜头保持水平。Unity 6000.3.26f1 Windows x64 PlayMode 40 通过、Relay 1 忽略，EditMode 70/70，Validate 通过，Python 48/48。已检查全身截图，仓库检查只报告原有 `work/pr50-merge/` 路径问题。真人眩晕体验、双设备联机、新构建及部署未执行。Semantic-Diff: none。[操作与验证](design/character-controls.md)

2026-12-09 Palace 全身与衣物修订（起点 `1e1c6ba5d40a6025b5116cc00c00982a06f9c157`）。低头平滑切到前上方全身俯视，双鼠标键下拉脱外裤、上拉提裤，脱下后显示内裤与双腿，下蹲平滑降低重心并弯曲双膝。衣物采用原角色网格的运行时拆分与材质，穿脱状态沿用网络外观同步。Unity 6000.3.26f1 Windows x64 PlayMode 39 通过、Relay 1 忽略，EditMode 70/70，Validate 通过，Python 48/48。已检查三种体型的全身、脱裤、下蹲与提裤截图。仓库检查只报告原有 `work/pr50-merge/` 路径问题。真人手感、双设备联机、新 Player 构建和部署未执行。Semantic-Diff: changed。[角色操作试玩](design/character-controls.md)

2026-12-09 Palace 步幅与行走动画（起点 `dd91781431b7f4a09246973546c1382a9ab632f9`，公共 `origin/dev` `eed85bf5dec793134f7d22bf3493bd02654838d4`，已同步）。W/S 选前进与后退，A/D 交替迈步，左 Ctrl 下蹲。短步前进 0.250 米，长步 0.700 米，后退倍率 75%。本地左右脚用抬脚、落脚、支撑转移和镜头偏移表现。虚拟键鼠实测 10 短步 2.500 米、10 长步 7.000 米、4 后退短步 0.750 米、每秒 8 次短按 5 秒共 3.416 米。Unity 6000.3.26f1 Windows x64 Validate 通过，EditMode 70/70，筛选 PlayMode 38 通过、Relay 1 忽略，Python 48/48。已检查抬脚与落脚截图。真人手感、双设备联机、新 Player 构建和部署未执行。Semantic-Diff: changed。[Palace 角色操作试玩](design/character-controls.md)

2026-12-09 Palace 手脚控制修订。单手鼠标前推抬手、后拉收手，空中松手自然下垂。第一人称使用角色原有手臂网格，按实际身体侧别绑定对应骨骼，并约束手掌与肘部活动范围。左右脚按 A/D 时分别抬起，按住时长决定步幅。Unity 6000.3.26f1 Windows x64 Validate、EditMode 70/70、筛选 PlayMode 37 通过（Relay 1 忽略）、Python 48/48，已查看第一人称抬手截图。仓库检查只报告原有的 `work/pr50-merge/` 路径问题。真人手感、双设备联机、新 Player 构建和部署未执行。Semantic-Diff: changed。[Palace 角色操作试玩](design/character-controls.md)

2026-12-09 Palace 角色操作修订。按住 S 下蹲，双键下划脱裤，手触及门和物品即开合或拾取，其他设施用手吸附后操作，小物品前挥松开后受物理引擎控制。移除 C/V 排泄和 E/F/R 绑定。左下角实时显示尿意和便意。Unity 6000.3.26f1 Windows x64 Validate、EditMode 70/70、筛选 PlayMode 36 通过（Relay 1 忽略）、Python 48/48，已检查实际 HUD 截图。真人手感、双设备联机、新 Player 构建和部署未执行。Semantic-Diff: changed。键位与验证记录见 [Palace 角色操作试玩](design/character-controls.md)。

2026-12-09 Palace 角色操作试玩（`codex/palace-character-controls`，基线 `eed85bf5dec793134f7d22bf3493bd02654838d4`，已 fetch/sync/ack）。接入 A/D 交替迈步、双手抓放与持纸擦拭、空格和左 Shift 忍耐，Palace 取消跳跃。Unity 6000.3.26f1 Windows x64 的 Validate、EditMode 70/70、筛选 PlayMode 36 通过（另有 1 项 Relay 被忽略）、Python 48/48。PlayMode 覆盖虚拟键鼠及现有本机 Host 路径。仓库检查只报告既有 `work/pr50-merge/` 路径问题。真人键鼠手感、双设备联机、新 Player 构建和部署未执行。键位、验证记录及 Semantic Diff 见 [Palace 角色操作试玩](design/character-controls.md)。

2026-12-03 Palace 巨眼节奏与柜内维修工具（当前 `feat/palace-ten-minute-round`，起点 `dc1aa421`，公共 dev `f841078b` 已 fetch/sync/ack）：巨眼改为闭眼随机 25–40 秒、睁眼随机 6–10 秒循环，由服务器统一随机和共享；浴室柜放扳手、更衣室柜放疏通器、书房柜放螺丝刀，开柜后取用，取出后丢下仍可拾取。Unity API 生成/Validate、相关 PlayMode 15/15、完整 EditMode 70/70、Python 48/48、最终底板摆放与 Host 开柜维修复验 2/2 通过，实际检查三柜截图。联机水面按钮真实点击在本机 Host 通过；用户确认远程三位数房间存在问题，SSH 只读查询因认证失败未能核实版本，用户随后要求停止远程处理，故此项未解决，未部署/重启服务器。未执行新构建、双设备或公网验收。Semantic-Diff: changed；详细记录见 [Palace 对局](PALACE_RUNTIME.md)。

2026-12-03 Palace 十分钟对局（`feat/palace-ten-minute-round`，起点 `31fb531`）：PR #61 已先行上传此前道具交互。新增实时地图、首次随机故障与修后使用磨损、全局 2–3 次天花板巨眼、全队共享怀疑值/崩坏值和成功/失败界面；服务器统一计时和共享状态，其他地图保留旧模式。增长和磨损参数为首轮可调值。最终生成/Validate、PlayMode 20/20、完整 EditMode 70/70、Python 48/48 和 Windows 构建通过；实际 Player 离屏截图确认场景与新 HUD。仓库检查仅已有 work 目录误报；未验收真实双端、真人操作或部署。验证记录和 Semantic Diff 见 [Palace 对局](PALACE_RUNTIME.md)。

2026-12-03 Palace 现有道具交互（`feat/palace-prop-actions`，起点 `516b4be`）：椅子/沙发/长凳/浴缸坐入、床躺卧、柜门和窗帘开关、灯/壁炉/龙头开关、C/V 如厕及水箱 E 冲水、小物拾取和桌架搬放。新增独立 Seated/Lying 状态、三体型骨骼动作/过渡和恢复控制；手持模型绑定右手并在真实镜面可见，单件限制沿用原 Item。Unity API 增量生成和 Validate、Windows Unity 6000.3.26f1 PlayMode 15/15（含真实 Host RPC 与旧设施回归）、ProjectTests EditMode 6/6、Python 48/48 通过。仓库检查仅原有 work/pr50-merge/ 目录误报。实际截图已检查；双设备、构建、部署和真人键鼠未验收。Semantic-Diff: changed；记录见 [道具动作](PROP_ACTIONS.md)。

2026-12-03 Palace 通用维修点第一轮（`feat/palace-repair-points`，起点 `e11e7d3`）：记录用户十一区域 I/D/S 分类，新增配置驱动 RepairPoint 三态、工具检查、自动进度、外部/离开/失去工具/断线中断、独占和服务器共享。厕所水龙头可用扳手修复漏水并恢复 Sink；马桶三独立点、吊灯及壁炉复用配置与功能绑定。现有美术模块加分类标签，但未把全图鉴物件都实现为可操作物。场景增量生成/Validate、PlayMode 综合 10/10（含 Host 真实维修 RPC 与旧设施回归）、ProjectTests EditMode 6/6、Python 48/48 通过。仓库检查仅原有 work/pr50-merge/ 目录误报。真实双端、观众 AI、完整任务目标和全部图鉴交互未执行。Semantic-Diff: changed；范围和详细限制见 [维修实现](REPAIR.md)。

2026-12-03 Palace 门交互修复（分支 `fix/palace-door-interaction`，起点 `6936052`）：原静态门扇接入 E 开关、铰链和随动碰撞；打开后仍可瞄准关门且不挡窄走廊。复用统一交互与服务器设施状态同步，隔间门锁门规则保留。Windows Unity 6000.3.26f1 场景生成/Validate、PlayMode 6/6、ProjectTests EditMode 6/6 均通过。真人键鼠、双客户端门同步、构建和部署未执行。Semantic-Diff: changed（Palace），用户本会话明确要求；详见 [Palace 修复记录](PALACE.md)。

2026-12-02 Gallery 宫廷房盥洗区、马桶间和油画表现（`feat/map-gallery`，基于 `2dc313d`，同步 `origin/dev` 至 `27ff40d`）。清晰的绿釉盆口和铜排水件、收薄的层板、调弱的壁灯，窄门扇补上双线压边、花纹门芯和双面拉手，隔间右墙新增可取卷纸的纸架。Blender 4.5.0 原创网格共 45 组。宫廷房表面按材质选用方向和密度各异的笔触法线，现有污渍按宫廷房范围使用厚涂和薄湿痕材质。Unity 场景验证通过，Gallery 与大厅 PlayMode 10/10。通用如厕和湿痕回归 22/23，湿痕连线通过，`PuddleAddsDisgustOnlyNearby` 对一秒内镇定值差值的断言在首轮和隔离复跑中失败。Python 48/48。测试记录见 `Artifacts/20261202T070424Z-d0a678-gallery-palace/`、`Artifacts/20261202T070438Z-f8079c-test-playmode/`、`Artifacts/20261202T065849Z-a8a486-test-playmode/`、`Artifacts/20261202T070153Z-faf90d-test-playmode/` 与 `Artifacts/GalleryPreview/`。语义变更见 [Gallery 记录](GALLERY.md)。

2026-12-02 Palace 美术组装（工作区 HEAD `2dc313d67a429edc784c92bae86855938f3c5def`，已同步 `origin/dev` `27ff40dfd8b5591e3b56886e74264cf883e64497`）：Blender 4.5.0 导出并重开确认 33 个模块，Unity 组装 33 个 Prefab、16 张纹理与 46 份专属材质。Palace 各区增加洛可可建筑、家具、卫浴和灯饰，保留原楼梯和选图入口，移除路线节点和渲染线。设施、门扇和装饰窗为静态美术。Unity 6000.3.26f1 Windows 场景生成及 Validate、PlayMode 5/5、ProjectTests EditMode 6/6 通过。尺寸、素材来源、截图与日志见 [Palace](PALACE.md)。真人试玩、跨设备联机和构建未执行。Semantic-Diff: changed，路径 `NatureCalls/Content/Map/Palace`，用户在本会话明确批准。


2026-12-02 Palace 选图与三段楼梯（同一工作区 HEAD `2dc313d67a429edc784c92bae86855938f3c5def`，`origin/dev` `27ff40dfd8b5591e3b56886e74264cf883e64497`，已 fetch 并确认无新增公共 Glossary diff）：Palace 通过 Unity API 加入 MapCatalog 与构建列表，现有离线/联机选图及随机项可选，保留其他地图顺序。新增既有 Match HUD；入口大厅为 0 m，其余房间、走廊整体 +1.80 m。中央、左、右三段 12 级楼梯（每级 0.15 m、踏面 0.30 m）分别连接会客厅、西平台与书房、东平台与餐厅，附灰盒扶手。高层地板、门洞、墙体、天花板和路线标高同时更新，场景 GUID 保留。Windows Unity 6000.3.26f1 生成/Validate 通过，PlayMode 6/6、ProjectTests EditMode 6/6 通过；覆盖真实 Movement 上下三梯、巡逻通行与高度、Palace 离线/单进程 LAN Host 进图与返回、全部水面选项点击及 Gallery 回归。日志分别为 `Artifacts/20261202T104901Z-c6cb95-palace/`、`Artifacts/20261202T104948Z-b9d2e0-test-playmode/`、`Artifacts/20261202T105117Z-09a790-test-editmode/`。未执行新构建、服务器部署、双设备与真人手感；本轮未重跑 Python 单测和全仓库检查，上轮已有目录误报见下一条。Semantic-Diff: changed，涉及 `NatureCalls/Content/Map/Palace` 与 `NatureCalls/Content/Map/MapSelection`，用户在同一会话明确批准，细节见 [Palace](PALACE.md)。


2026-12-02 Palace 宫殿灰盒（当前工作区 HEAD `2dc313d67a429edc784c92bae86855938f3c5def`，公共基线 `origin/dev` `27ff40dfd8b5591e3b56886e74264cf883e64497`）：新增独立 `Assets/Scenes/Palace.unity`，保留既有 Gallery 及所有任务前未提交内容。参考用户宫殿平面图生成 15 个有顶棚的区域、28 个门洞、四个出生点、观众闭合路线和服务路线；入口含三款实际角色模型等高灰盒比例尺（1.515 / 1.715 / 1.959 m）。复用原 Player 和镜头直接 Play 自由走查，暂不加入大厅地图列表和对局。Windows Unity 6000.3.26f1 场景生成、空间自检与 Validate 通过；最终场景 PlayMode 专项 1/1 通过，实际玩家走通两条路线并确认外墙阻挡。Python 单测 48/48 通过。全仓库检查失败于已有未跟踪嵌套仓库目录 `work/pr50-merge/` 被当成缺失文件；未改动该目录。场景及实测记录见 [Palace](PALACE.md)，日志 `Artifacts/20261202T103810Z-877df2-palace/`、`Artifacts/20261202T103647Z-35662b-test-playmode/`，截图 `Artifacts/PalacePreview/`。未执行真人键鼠、双设备联机、构建；本轮没有物品、贴图装饰和 NPC 行为。Semantic-Diff: changed，新增 `NatureCalls/Content/Map/Palace`，批准来源为本会话用户新建 Palace 的明确请求。


2026-12-02 Gallery 宫廷房门帘、材质与盥洗区修订。换装间布面屏风移到门口，和浴缸屏风一样由两组屏面左右平移，开合约 0.85 秒。墙板采用内置 imagegen 花园油画、Blender 镀金卷草浮雕与花绸纹样。盆沿升到约 1.02 米，玩家视角截图确认均衡型能在镜中看到自己的脸。Unity 场景更新及 Validate 通过，Gallery 和大厅 PlayMode 9/9，测试覆盖合拢遮挡、动画中间帧、镜面视线、拾取和通行。验证记录见 `Artifacts/20261202T062820Z-5e7d27-gallery-palace/`、`Artifacts/20261202T062848Z-30905b-test-playmode/` 与 `Artifacts/GalleryPreview/`。语义变更见 [Gallery 记录](GALLERY.md)。

2026-12-02 Gallery 宫廷房重排（`feat/map-gallery`，基于 `2dc313d`，同步 `origin/dev` 至 `27ff40d`）。宫廷房更新为方形主厅、左侧绿釉柱座洗手台和单间马桶、正后方屏风与贴合浴缸的壁龛、入口右侧换装间。五件台面摆件各自可拾取，折叠屏风可通过 E 开合。新增 11 组 Blender 模型，重开源文件确认共 40 组。Unity 6000.3.26f1 场景更新及 Validate 通过，Gallery 和大厅 PlayMode 9/9，Python 脚本单测 48/48。记录见 `Artifacts/20261202T060206Z-0eb271-gallery-palace/`、`Artifacts/20261202T060715Z-33ffa2-test-playmode/` 与 `Artifacts/GalleryPreview/`。语义变更见 [Gallery 记录](GALLERY.md)。

2026-12-02 Gallery 四房与地上道具（`feat/map-gallery`，基于 `c03a1eb`，同步 `origin/dev` 至 `27ff40d`）：依据四张确认样图调整家具、灯具和设施位置。Blender 4.5.0 重开源文件确认 29 组模型。Unity 保留 Gallery 场景 GUID，并把卷纸、工具和可摆放物件拆成独立预制体。实现水桶接水和倾倒、帷幕开合与布条绑扎、屏风等摆放、两房供水隔离和工具维修的设施接线。修正第一人称没有命中目标时误拾附近道具，恢复 Swift 高处取物校验。Windows Unity 6000.3.26f1 构建场景与 Validate 通过，PlayMode 回归 64/64，Python 48/48。验证记录见 `Artifacts/20261201T210245Z-1b2b56-gallery/` 与 `Artifacts/20261201T210310Z-885b5c-test-playmode/`，布局截图见 `Artifacts/GalleryPreview/`。跨设备联机尚未验收，地下维修、持续劳损、监视与定稿仍在设计稿中。语义变更见 [Gallery 记录](GALLERY.md)。

2026-12-02 Gallery 大厅与马桶修复（`feat/map-gallery`，基于 `5928521`，同步 `origin/dev` 至 `27ff40d`）：近距离低头使用玩家当前视线判定，水面显示六张可点击地图和随机项。单人继续通过实体冲水按钮确认。Gallery 五个马桶补齐入座位置和冲水按头，马赛克房开放式马桶使用独立的站位区域。Windows Unity 6000.3.26f1 PlayMode 回归 57/58，实际走入大厅隔间、点击水面选项、离线转场和五个马桶均通过。前一版已知的 Swift 借凳取高处卷纸用例仍失败。结果与截图见 `Artifacts/20261201T202319Z-8fa827-test-playmode/`。Windows x86_64 Development 构建成功，Player 启动探针直接加载 Gallery，确认角色落地且第一人称相机启用并绑定，日志见 `Artifacts/20261201T202604Z-608f0e-build-windows/`。未做真人键鼠及真实 Relay 验收。`Semantic-Diff: none`。

2026-12-01 Map3 试玩反馈追加（同分支 `fix/map3-thorough`）：进不去任何隔间——门洞净高 1.86 m，玩家 `CharacterController` 高 2.05 m，开门后在门口被外壳碰撞体挡住；天花板 2.6 m 偏低。整张地图等比放大 1.2 倍（门洞约 2.23 m，天花板约 3.1 m，补光改为贴天花板下方），隔间地面装饰 `StallProps_*` 去掉碰撞（两间的入口被它堵住）。新增 PlayMode `Map3PlayersCanWalkIntoEveryUsableStall`：对每个可用隔间开门后走进去，全部通过；Map3/马桶碗/冲水专项 18/18。Player 巡检截图复查天花板、隔间、马桶、镜子正常。联机需服务器部署同一版本（出生点由服务器场景给出）。`Semantic-Diff: none`。

2026-12-01 Map3（后室）彻底修复（分支 `fix/map3-thorough`）：用打包后的 Player 巡检（`-map-shot-tour`）逐项核对，修复：天花板单面朝上、从下方看不见（改双面材质）；出生点沿用 Blender 旋转（朝下）导致玩家生成时整体倾倒，高度 +0.8 也是被这个旋转凑出来的（改为直立朝 +X、贴地 0.1 m）；`map3-screenshots` 借用玩家相机后存盘，把相机存成关闭（Player 全黑的根因；改为还原且不存盘，集成脚本保存时开启相机）；集成每次重跑都新增一套地板支撑碰撞体（场景已累积 12 套 108 个，清理为 9 个）；镜子反射平面取自 Blender 物体（原点在房间中心、法线朝下）从未生效（加反射面片）；马桶 `Anchor` 在马桶背后靠墙，导致碗口估计偏向水箱、冲水按钮浮在马桶前沿上方（改到前沿，按钮回到水箱顶）；卷纸碰撞体是 1 m 方块，进隔间会被垫高 0.5 m（按模型设置）。Player 巡检截图确认天花板、出生点、马桶、冲水按钮准星选中（1.45 m）、镜子反射和传送门房间正常。Map3/马桶碗/冲水专项 PlayMode 17/17 通过。`Semantic-Diff: none`。

2026-11-27 Map3（后室）第二轮验收：合并 origin/dev（PR #46）并保留 HUD、准星、器官急迫值、C/V 如厕和冲水按钮；Map3 PlayMode 新增 HUD/最近镜面、锚点朝门、座便流程与实际玩家相机截图断言。Portal 前后及反向接缝采用同一相对机位，平均归一化像素差分别为 0.004854、0.004919。全量 EditMode 70/70；全量 PlayMode 107 Passed + 1 Ignored；Map3 专项 10/10。截图写入 `Artifacts/Map3Check/`，`Semantic-Diff: none`。

2026-11-26 Map3 打包后全黑修复（分支 `fix/map3-lighting`）：Map3 原为天空盒环境光且无烘焙光照数据，Editor 自动生成环境探针所以看着正常，Player 中环境光为零，只剩 6 盏 Light_Flicker。`Map3Integration` 改为纯色环境光（与 Map2 一致）并为每段走廊/房间（含缓冲段，保证传送接缝两侧一致）加一盏无阴影补光，共 9 盏。Map3 PlayMode 8/8 通过，接入连续运行两次结果一致。`Semantic-Diff: none`。


2026-11-26 PR #50 冲突处理：将 dev 0b0f6da 合入 integrate/all，唯一文本冲突位于 ROADMAP 的按需建房标题；保留已实现的 broker 说明和镇定值惩罚 Proposed Change，不改代码、场景或 Glossary。PR 后续追加了 V/V 小便、蹲姿小便与按粪便硬度决定排出时长等行为，现有 PR Semantic Diff 只声明 Lobby，需人类核对新增规则与语义审批；尚缺其他成员 Review。初始修复树（基于 8945969）仓库检查通过（1736 文件、874 GUID）、Python 45/45；随后完整保留远程 3377512 的 Map3 及验收记录，新增资产检查以本次 CI 为准。本轮未运行 Unity 或双客户端验收，不能以脚本检查代替。冲突处理本身 Semantic-Diff: none；PR 整体仍为 changed。

2026-11-26 水面大厅分页与点击水波（分支 `feat/water-lobby-pages`，基于 #44）：去掉「✓」意图切换。首页点「创建房间」立即建房并进入房间页（房间号与玩家列表）；点「加入房间」进入标题为「隔间大厅」的加入页，上方按房间号列出现存房间可直接点选，下方输入房间号回车或冲水加入，「返回」回首页、Esc 同样返回。每次点击水面从点击处荡开三圈水波（运行时生成的环形贴图，UI Image，不新增 shader 或资源文件），文字随之轻晃。水面所有文字挂 `UnderwaterText`（BaseMeshEffect）：字形随两组交错波弯曲、带水色与漂移光斑，下方叠四层错开的淡深色倒影模拟水下模糊，点击时波动短暂加强。各页（首页、隔间大厅、房间页、选图页）以水面中心为原点重新排布，全部落在水面开口（半径约 0.14 m，面板约 269 单位）以内，文字靠近边缘时淡出，水波不超出水面；`ToiletLobbyTextStaysInsideTheWater` 逐页检查。全量 PlayMode 101 通过 + 1 Relay Ignored（`Artifacts/20261126T064726Z-b47ff0-test-playmode`）；中途一次 `HostLoadsMap1AndPublishesCrawlingPosture` 因计时超限 0.1 失败，重跑通过。加入水下文字后 DressingRoomTests 再次 27/27（`Artifacts/20261126T062824Z-d7fe3b-test-playmode`）。此前 DressingRoomTests 27/27（`Artifacts/20261126T061915Z-4b4262-test-playmode`，含首页、隔间大厅、房间页与水波截图）；全量 EditMode 70/70（`Artifacts/20261126T062156Z-9be36d-test-editmode`）、PlayMode 100 通过 + 1 Relay Ignored（`Artifacts/20261126T062220Z-2eb137-test-playmode`）。水面大厅不再提供 Relay 建房（左隔间建局域网、右隔间建服务器房间），Relay 只能在右隔间输入 Join Code 加入。未执行：真人点击手感、Windows 客户端。

2026-11-26 远程隔间连上课程服务器并显示房间列表（分支 `fix/lobby-server-rooms`）：此前双隔间水面大厅的远程隔间「创建房间」只走 Relay 或本机直连，从不请求课程服务器，原「创建服务器房间」按钮在水面布局中没有位置。现在远程隔间冲水创建即向 broker 创建服务器房间；选「加入房间」时水面列出 broker 上现存房间（新接口 `GET /rooms`，每 3 秒刷新，服务器不可达时显示原因），点选或输入三位房间号加入，Relay Join Code 仍可输入。查询列表不创建 Session；PlayMode 测试注入假列表，不访问课程服务器。Python 42/42、仓库检查、EditMode 70/70（`Artifacts/20261126T053548Z-a40e22-test-editmode`）、PlayMode 98 通过 + 1 Relay Ignored（`Artifacts/20261126T053615Z-10e378-test-playmode`）；水面截图 `Artifacts/20261126T053351Z-b1059e-test-playmode/toilet-lobby-server-rooms.png`。未执行：真人从水面列表加入公网房间、Windows 客户端。房间列表只显示房间号，不显示人数。已部署到课程服务器：版本目录 `/opt/naturecalls/releases/c1e547c-20261126T053958Z-83d38f`，未回滚；`ROOM_OK 8000`，8000 与 broker active；公网 `POST /rooms` 建出房间 841 后，`GET /rooms` 立即列出该房间。记录 `Artifacts/20261126T061154Z-deploy-server/`。服务器运行的是尚未合入 dev 的 `fix/lobby-server-rooms`。

2026-11-26 Map3（后室）接入修复：`Map3Integration` 改为结构网格非凸 `MeshCollider`，增加按 Unity 世界轴计算的地板支撑和出生点射线校正，避免走廊实心盒与出生点掉落；天花板渲染器保留并通过存在性测试。Portal 偏移从 `Room_R0` 与 `Room_R2` 世界坐标计算为 `(-40, 0, -8.8)`，Portal 支持标记本地轴判定；卷纸（含 `_Floor`）42、卷纸架 42、工具箱 4、拖把 4 均按挂点幂等实例化并关联，隔间门镜像开角/半开/锁死状态、马桶与 Pipe、PlanarMirror 最近选择和 Light_Flicker 实时点光已接线。Map3 专项 PlayMode 7/7 通过；全量 EditMode 70/70、PlayMode 97 Passed + 1 Ignored、仓库检查和 batchmode 截图均已完成。`Semantic-Diff: none`。

2026-11-26：对抗模式任务 A 第二轮完成；旧 PlayMode 断言已迁移，随机事件效果、结算快照、8 秒结算停留和离线主流程测试已接入。EditMode 48/48、PlayMode 53/54（1 Relay Ignored、0 Failed）、Server 构建及恢复通过。
# 实际开发状态

2026-11-26 晚 试玩反馈修复与集成验收（PR #50，分支 `integrate/all`，合并 #44 #45 #48 #49 与 Map3 修复）：准星精确选择且隔间门整块可选；大厅水面视图鼠标指向冲水键按 E；如厕改为 V 瞄准→再按 V 开尿（必须尿完）、C 蹲下→再按 C 开拉（按粪便种类持续，越硬越慢，`StoolRules.ReleaseSeconds` 暂定 1.4/2.6/4.2 s），开始前 Esc 退出瞄准，蹲着可直接按 V 尿；鼠标始终控制视角，低头看到马桶与三种不同的下落；尿流按视线落点判定，落在马桶/小便池开口范围算尿进，未进则边尿边留湿滑尿迹；WASD 小范围挪动；憋便红色状态在排泄后解除；修正对抗模式尿完尿意被重设的问题；Map2 竖井可从井底对准梯子；打包后自动部署（dev/main）。验收（Mac，Unity 6000.3.26f1，提交 ce8fc50）：EditMode 70/70；PlayMode 112 项 110 通过、1 Relay 跳过、1 失败为既有偶发 `PuddleAddsDisgustOnlyNearby`（单独重跑通过）；build-server、`scripts/check.py`、`unittest` 44 项通过。未执行：真实窗口手感（批处理无法驱动按键）、双设备联机、Map2 井底爬梯的实机确认。数值均为暂定。

2026-11-26 Map2 清洁交互排查：确认运行时 Player prefab 将 `PlayerInput.CaptureMouse` 序列化为 false，现由离线及联网本地玩家生成时启用鼠标捕获。工具箱提示显示实际取出的工具或归还动作；玩家输入新增受距离和准星约束的 Toolbox 目标兜底，并有 PlayMode 用例覆盖。仓库检查通过；Unity PlayMode 启动在许可证初始化失败，未执行用例，场景交互与真人键鼠未验收。Semantic-Diff: none。

2026-11-26 Map2 厕所状态牌：三个隔间门上方设有内外双面红/绿状态灯，依据角色是否位于隔间判断颜色；无人为绿、有人为红。双面牌 Unity API 场景集成与 Validate 通过；人物进入判断尚未进行 Unity PlayMode 或联机人工验收。`Semantic-Diff: changed`，路径 `NatureCalls/Gameplay/Facility/Door`，用户于本会话批准。

2026-11-26 Map2 A 支路维修：检修口仅在玩家手持疏通器时允许 E 清堵；未持有时仍显示“需要疏通器”。沿用现有五步共享维修状态，没有新增维修规则。未运行 Unity 测试；需在 Map2 人工走通完整流程并复核工具提示。Semantic-Diff: none。

2026-11-26 Map2 双向竖井：A、B 均改为井盖开关、打开后走入下井，并支持从任一井上行；用户已手动确认两井均可上、下。地下柱体开口、梯子模型展示及其余干涉/穿模仍未完成。当前分支 Unity PlayMode 自动化因许可证初始化失败而未执行；本轮人工场景检查通过，未完成双客户端验证。`Semantic-Diff: changed`，路径 `NatureCalls/Content/Map/Map2`，用户于本会话批准。

2026-11-26 Map2 井盖：A 井初始关闭，在井外按 E 开关；开盖后主动走入井口自动下滑，B 井仍按 E 爬梯返回。开关状态由服务器共享，井口附近有人时阻止关盖。Unity 6000.3.26f1 单人 Map2 PlayMode 专项 1/1 通过，覆盖初始状态、开关、自动下滑和 B 井返回；真实双客户端及公网联机未验收。Semantic Diff：`changed`，涉及 `NatureCalls/Content/Map/Map2`，用户在本会话确认交互。

2026-11-26 课程服务器部署：`scripts/deploy_server.py` 将 dev `2bca57f`（PR #41，完整对抗版）部署到 `ubuntu@49.233.132.244`，版本目录 `/opt/naturecalls/releases/2bca57f-20261126T012947Z-8d028c`（`current` 已指向它）。Linux 服务器构建与构建后恢复 macOS Player 通过；脚本检查 `ROOM_OK 8000`，未触发回滚。之后 SSH 只读复核：`naturecalls@8000` 与 `naturecalls-broker` active，8000/UDP 监听，broker `/health` 返回 ok（rooms 0、max 12）。公网 broker `/health` 正常。记录 `Artifacts/20261126T013246Z-deploy-server/`，详见 [开发记录](records/status-log.md#2026-11-26-课程服务器部署-2bca57f)。未执行：本版本的公网 `room_e2e.py` 与跨公网双设备真人对局。旧版本 `9dd8172` 的客户端需更新后才能联机。

2026-11-26 如厕视觉交互（第二阶段，同一分支，已合入 `feat/versus-body` 20ac426）：`Input/ToiletingView` 实现限时低头（约 3 秒额度、落点显示、镜头低头、漂移 ×0.6，与 PlayerNeeds 的低头舒爽度对接）、大便下落与水花和溅屁股画面、小便正对小便池的抛物线尿流与按入射角反弹、溅到自己扣镇定值、舒爽金色闪光；粪便种类抽取改读 PlayerNeeds 的便意、舒爽度、极限忍耐与失控。修正 PlayerNeeds 低头判断的符号（原 `Pitch < -45` 是抬头）。新 PlayMode `ToiletingViewTests` 6/6。未做：低头舒爽度在联机时只在本机有效（服务器看不到客户端的 Pitch）；尿流与下落只在本机显示；没有音效；HUD 在保持阶段仍画目标圈（盲拉需由 HUD 改成只在低头时显示落点）。

2026-11-26 污物与粪便种类第一阶段（分支 `claude/versus-mess-0b373a`，基于 `feat/versus-base`，尚未合入）：实现 GLOSSARY `Mess/StoolKind`。Core `StoolRules`（概率、堵塞量、气味、脏度权重，均为暂定）；`StoolOutput` 在大便结算时抽取种类；软便落地为 `Dropping`，拉稀为新的 `MessKind.LooseStool`（湿滑，惯性同 WetZone），硬便为 `HardStool` 物品（可踢、拾取扣镇定值、可丢、进马桶加堵塞，联机沿用 SharedItems，踢飞新增 `FacilitySync.KickItemRpc`）；管路已堵时拉稀进马桶触发倒灌。Blender 后台生成 8 个正式模型和 3 张精灵图（`scripts/blender/mess_models.py` → `Assets/Art/Mess/`，`scripts/unity.py mess-art` 生成 URP 材质与 `MessArt` 目录），`MessLook` 替换全部污物外观（软便堆、拉稀、失禁、呕吐、尿迹、倒灌、马桶抹痕）并按气味权重放出臭气精灵。EditMode 61/61、PlayMode 58/59（1 个既有 Relay 跳过）、build-server 与 `scripts/check.py` 通过。未做：舒爽度对抽取的影响（等 PlayerNeeds 发布 Comfort）、如厕视觉交互（低头、看到落下、小便抛物线，第二阶段）、马桶抹痕在真实马桶里的位置只按模型尺寸估算、联机踢飞只做了 SharedItems 计数验证没有双端实测。`Semantic-Diff: none`（实现已批准的 StoolKind；`LooseStool` 是拉稀的实现名）。

2026-11-26 对抗模式 C（捣蛋者与维修工具）施工中：新增 Breakable、Wrench、Plunger、塞纸/敲门/洒水入口，以及马桶/洗手台损坏状态和 DirtField 权重；尚未运行 Unity 导入、场景接线或 EditMode/PlayMode/build-server 验证。

2026-11-25 服务器房间号与局域网自动发现（分支 `feat/server-room-codes`，尚未合入 dev）：broker（TCP 8100）分配随机三位房间号，按需启动 UDP 8001–8099 动态房间，空置 300 秒后房间自行退出；8000 常驻房间保留。局域网直连房间经 UDP 47777 广播，大厅自动列出，IP:端口直连与 Relay 保留。EditMode 41/41、PlayMode 42/43（1 个既有 Relay Ignored）、macOS 与 Linux Server 构建通过；本机 broker 生命周期、两客户端房间号加入、局域网列表点击加入通过。已部署到课程服务器：版本目录 `/opt/naturecalls/releases/9dd8172-20261125T165824Z-f3ed9a`，8000 与 broker active；从公网用两个 macOS 客户端经 UI 创建并以房间号 328 加入同一房间通过，离开后房间 300 秒自行退出（退出码 0）、房间号查询返回 404。记录 `Artifacts/20261125T172149Z-deploy-server/summary.json`、`Artifacts/20261125T172222Z-2730b3-room-e2e/`。未执行：真人跨公网联机、Windows 客户端、两台真实设备的局域网发现。
2026-11-26 对抗身体分支：PlayerNeeds/NeedsRules 已加入 Bladder、Bowel、Composure、Endurance、Vomiting、Comfort 与移动限制接口；NeedsSync 已同步新状态。主流程联机/失控冲向马桶和完整视野射线扣除仍待合并验收。

2026-11-25 服务器房间号与局域网自动发现（分支 `feat/server-room-codes`，尚未合入 dev）：broker（TCP 8100）分配随机三位房间号，按需启动 UDP 8001–8099 动态房间，空置 300 秒后房间自行退出；8000 常驻房间保留。局域网直连房间经 UDP 47777 广播，大厅自动列出，IP:端口直连与 Relay 保留。EditMode 41/41、PlayMode 42/43（1 个既有 Relay Ignored）、macOS 与 Linux Server 构建通过；本机 broker 生命周期、两客户端房间号加入、局域网列表点击加入通过。已部署到课程服务器：版本目录 `/opt/naturecalls/releases/9dd8172-20261125T165824Z-f3ed9a`，8000 与 broker active；从公网用两个 macOS 客户端经 UI 创建并以房间号 328 加入同一房间通过，离开后房间 300 秒自行退出（退出码 0）、房间号查询返回 404。记录 `Artifacts/20261125T172149Z-deploy-server/summary.json`、`Artifacts/20261125T172222Z-2730b3-room-e2e/`。未执行：真人跨公网联机、Windows 客户端、两台真实设备的局域网发现。
2026-11-25：PR #35「服务器房间号和局域网自动发现」已在 `origin/dev` 合入。broker 负责随机三位房间号、动态房间生命周期；大厅保留 Relay、IP:端口，并增加服务器房间号输入和局域网发现列表。此次合并接入当前双隔间水面大厅，尚未在本分支完成本轮回归。

2026-11-26：PR #37 `feat/art-model-import` 已整合到 `integrate/art-model-import`，基线为 `origin/docs/floor1-approval`（`0f88a44`）。美术资源、换装间和双隔间大厅按已批准定义接入；代码结构以 dev 为准，Map2 已用队友场景作底并经 Unity API 重跑。EditMode 43/43、PlayMode 59 Passed + 1 Relay Ignored、build-server 及恢复 Player 通过；未执行真实双端 LAN/Relay。

2026-11-25：E/F 交互方案已实现并通过 42 项 PlayMode；冲水与堵塞、倒灌、洗手台、统一如厕过程与滑倒仍未实现，实施顺序见 [ROADMAP](ROADMAP.md)。课程服务器已于同日更新到 dev `a58cf77`（#32），见下方课程服务器记录。

2026-11-25 课程服务器部署：`scripts/deploy_server.py` 将 dev `a58cf77`（PR #32）部署到 `ubuntu@49.233.132.244`，版本目录 `/opt/naturecalls/releases/a58cf77-20261125T092630Z-ff2725`（`current` 已指向它），房间 8000。Linux 服务器构建与构建后恢复 macOS Player 均通过；脚本检查 `ROOM_OK 8000`，未触发回滚。之后 SSH 只读复核：`naturecalls@8000` active，NRestarts=0，端口 8000/UDP 处于监听，日志含 `Server listening on UDP 8000.`。记录 `Artifacts/20261125T095101Z-deploy-server/summary.json`。尚未做跨公网的真人联机验收。
2026-11-25 团队分工：用户负责一层（Map2）装置与如厕体验，GLOSSARY 记录了角色参数（CharacterProfile）、小便镜头与反弹、卷纸纸量耐久、全部用水装置倒灌、Map3 后室，以及急迫值与一局推进方式的重做方向；均未实现，对象拆分见 [ROADMAP](ROADMAP.md)。

2026-11-25：E/F 交互方案已实现并通过 42 项 PlayMode；冲水与堵塞、倒灌、洗手台、统一如厕过程与滑倒仍未实现，实施顺序见 [ROADMAP](ROADMAP.md)。课程服务器仍运行 #30 之前的版本，需重新部署才能与当前客户端（三款体型外观字段）联机。

2026-11-25 E/F 交互与通用状态：E 按准星目标选择设施，F 处理擦拭和拖把清洁；设施状态和移动效果均通过可注册接口复用。Unity 6000.3.26f1 EditMode 36/36，PlayMode 42/43（1 Relay 跳过），build-server 通过。同日整理：`Map2Interactions` 拆为 Facility `PaperVendingMachine` 与 Map `WetZone`、`Map2Repair`；门、马桶、小便池改用通用 `SharedFacilityState`，Map2 场景与 Facilities prefab 经 Unity API 重建；整理后 EditMode 36/36，PlayMode 42/43（1 Relay 跳过），build-server 通过。

2026-11-24 Map2 井口及卷纸修复：A 井使用井口周边的站立范围，遮挡检查略过井口自身构件，提示与 E 键共享目标判定。应急卷纸移到出生点旁的柜台，拾取距离从角色躯干附近计算。售纸仍按一枚金币换一卷纸，并在手中有物品时显示限制。Unity 6000.3.26f1 PlayMode 42 项通过，1 项 Relay 跳过。从真实出生点步行拾纸并从 A 井侧边到达 −3.20 m 落脚台通过，离线购纸和本机房主进井通过。`Semantic-Diff: none`。

2026-11-24 DressingRoom 与 Map2 接入（工作基线 `fbf02bb`，已同步 `origin/dev` `036f15f`）：Player、换装镜和房间共享矮快、均衡、高伸三款油画角色。服装色只覆盖可换色衣料。独立 Generic 骨架接入步态、跳跃、如厕、爬行及伸手。旧版性别型 PlayerPrefs 只在新字段缺失时用于迁移，保留至下一次存档版本升级。

Map2 进入单人、联机和随机选图目录，复用设施、HUD、计时和回房流程。地图交互包括 A 井下滑与 B 井爬梯、短暂湿地惯性、金币购纸及 A 支路五步维修。短阶视觉保留，通行碰撞改为连续坡面。Unity 6000.3.26f1 EditMode 31 项通过，PlayMode 41 项通过、1 项 Relay 云测试跳过。单人用例实际走通地下高差，房主用例验证了购纸、竖井授予及维修状态。未执行双设备联机。Semantic Diff 为 `changed`，覆盖 `Content/Map/DressingRoom`、`Content/Map/MapSelection`、`Content/Map/Map2`、`Gameplay/Facility/Pipe`、`Gameplay/Facility/PaperVendingMachine`，用户批准来源记录在 Glossary。

2026-11-24 油画风角色资产：矮快、均衡、高伸三款角色各用独立 15 骨 Generic 绑定、专属油画贴图、Animator 与 Prefab。每款含站立、走路、跑步、伸手四段原地动画，各自的走跑周期已调整。Unity 6000.3.26f1 标准 `validate` 通过，逐一采样 12 段动画并渲染检查贴图和朝向。尚未替换 Player 或接入换装、角色属性与物品交互。`Semantic-Diff: none`。

2026-11-23 Map2 场景：新增 `Assets/Scenes/Map2.unity`。地上 15.4 × 11.6 m，布置错位隔间、双洗手台、湿滑近路外观、破损绕行和补给角。A 竖井对接 −3.20 m 落脚台，地下有 −3.80 m 检修槽、−2.70 m 回流栈道与 B 短梯井；A 支路布置上游观察窗、阀门、检修口和回流观察窗。场景使用 Blender 样板笔触贴图与独立 URP 油画材质。Unity 6000.3.26f1 保存并重开后核对井口净空、落点、楼层标高和坡面，标准 `validate` 通过，地上与地下预览已检查。尚未加入大厅选图、角色通行控制、湿滑判定、售纸和维修联动。`Semantic-Diff: none`。

2026-11-23 Map2 美术资产：新增并导入 14 个模型，包括井盖与竖井、地下高差通行模块、检修管件和地面障碍及补给道具。Blender 4.5 逐个重开验证，确认井盖和检修盖打开后中心通道无网格遮挡。Unity 6000.3.26f1 核对模型层级、铰链、米制定位点、共享材质及观察窗透明材质，标准 `validate` 通过。README 清单共 73 个基础模型。尚未放入 Map2 场景或接入交互。`Semantic-Diff: none`。

2026-11-23 Map1 布局与美术细化：地上占地由 26 × 20 m 收到 23.5 × 16.85 m。三间隔间后端接外墙，门扇、门框、门碰撞与前板统一正面基准。B1 门前净空与风道槽口分开；隔间归属同时核对楼层高度。新制 6 件 Blender 模块已导入 Unity 并映射共享材料，README 清单为 59 件。Unity 6000.3.26f1 保存并重开核对，Map1 与原模块厕所 PlayMode 7/7。未进行四人实机走查。`Semantic-Diff: none`。

2026-11-23 Map1 大厅与风道：MapCatalog 和构建场景列表加入 Map1。A、B 风道都配置了双向爬行，使用独立姿态、0.85 m 胶囊与低位第一人称视点，通行后按净空恢复站立。Unity 6000.3.26f1 标准验证通过，Map1 专项 PlayMode 5/5，覆盖大厅离线选图、单进程 LAN Host 加载与姿态发布、两条风道双向通行及现有交互。爬行外观为低姿占位表现，未进行跨客户端或 Relay 验收。`Semantic-Diff: changed`（新增 Crawling，更新 MapSelection，批准见 Glossary）。

2026-11-23 Map1 交互接入：复用共享 Player、镜头与 HUD，接入三扇隔间门、三个马桶、两个小便池、三卷纸和一个工具箱内的拖把。编辑器直接播放 Map1 时启动现有离线对局，使如厕、擦拭和污物正常结算。Map1 专项 PlayMode 2/2，覆盖站立通行、门锁、马桶和小便池的占用释放、卷纸消耗和丢掷、拖把取还和清洁中断。原模块厕所 PlayMode 回归 2/2。维修操作尚未接入。`Semantic-Diff: none`。

2026-11-23 Foundation 场景：新增 `Assets/Scenes/Map1.unity`，包含地上厕所和供给区、地下维修区、A/B 风道与四个出生点标记。Unity 6000.3.26f1 保存并重开场景，核对风道拼接点、净空和门槛，抽样验证地下环路和出生点地面，标准 `validate` 通过。`Semantic-Diff: none`。

2026-11-23 Foundation 地图美术：交付 5 个 Blender 源模型，包括可通行风口框、斜风道、会车段、地下出口收口和维修设备外壳。Blender 4.5 重开全部文件并核对风道净尺寸，按图纸坐标验证 A、B 两条路线的接缝和标高。5 个 FBX 已导入 `Assets/Art/Models/Systems/`，README 清单共 53 件。Unity 6000.3.26f1 验证网格分件、米制定位点、共享 URP 材质和导入 GUID，标准 `validate` 通过。尚未接入场景或测试角色通过性。`Semantic-Diff: none`。

2026-11-23 Demo 复用梳理：新增 [实现复用指南](REUSE_GUIDE.md)，记录角色控制、镜头、外观、设施交互、联机请求、地图与 UI 的现有接口和依赖，区分 HEAD 与工作区未提交角色扩展。用户提出后续重做地图、玩法与 UI；本次只整理技术文档，尚未归档/移动资产、创建新地图或实施新玩法与 UI。未运行 Unity 测试、构建及联机验收。`Semantic-Diff: none`（仅指本次文档新增，不包含工作区既有 Glossary 修改）。

2026-11-20 美术资产导入：48 个 Blender 模型已导出 FBX，按 10 类存放在 `Assets/Art/Models/`，并映射到 `Assets/Art/Materials/` 下的 55 个共享 URP 材质。Windows Unity 6000.3.26f1 逐件核对了网格、尺寸、定位点和材质引用，确认地板为 1 m × 1 m、两款角色保持 1.80 m / 1.74 m 并朝 Unity 的 +Z、隔间门原点在铰链侧、镜面槽独立。标准 Unity `validate` 通过。

2026-11-20 动画资产：两款角色使用 21 根骨骼和一套六个原地 Humanoid 动作，隔间门和准备房门支持双向转动预览，隔间门闩和水闸手轮有独立动画通道。Unity 6000.3.26f1 已验证 Animator 引用并采样动作。预览场景未加入构建，门和水闸动画仍只用于预览。

2026-11-20 玩家外观接入：换装准备房和两张地图共用同一 Player，换装可分别预览男性／女性模型及原有四色上衣，确认后一起保存和同步。玩家根节点、碰撞配置和玩法判定沿用现有实现，Humanoid Animator 读取移动、离地和姿态。原蹲起片段保持不变。当前 Playground 的俯视镜头下男性头部会遮住现有马桶开口中心，按用户要求留到新地图验收。

2026-11-23 玩家验收：Windows Unity EditMode 31/31；PlayMode 33 Passed、1 Failed、1 Relay Ignored。换装预览、取消和确认、两张地图继承外观、女性角色走路、跳跃、落地待机及蹲起、模块地图的门和最近卷纸交互均通过。唯一失败为旧 Playground 俯视时男性头部遮挡马桶开口。仓库检查通过（1278 文件、648 个资产 GUID）。

同日 Windows x86_64 Development 构建通过。模块地图本机专用服务器与两个客户端使用同一构建，两次均在两个客户端上确认自己和对方的性别、服装编号和启用的角色模型（`appearance: true`）。完整三进程设施回归两次均在对方观察马桶占用时超时，不能视为整体通过。证据见 `Artifacts/20261122T162651Z-1172f8-test-playmode/`、`Artifacts/20261122T163029Z-8496cf-build-windows/`、`Artifacts/20261122T163214Z-535961-server/` 和 `Artifacts/20261122T163407Z-eee481-server/`（目录名使用 UTC）。

2026-11-16 地图大厅接入（分支 `feat/map-lobby-integration`，尚未合入 dev）：MapLayoutPrototype 已通过 Unity API 接入已有 Playground、角色、镜头、四出生点、HUD、大厅地图目录及门/马桶/卷纸/唯一拖把组件。Unity 编译/资源验证通过；首次相机总数断言失败后按用户要求暂停，随后获授权修正为排除镜面 RenderTexture 相机，并检查屏幕相机身份及本地跟随目标。完整 PlayMode 33 项中 32 Passed、1 Relay Ignored，EditMode 30/30 通过。Windows x86_64 Development 构建和新地图专用服务器＋双客户端本机 UDP 验收通过，包括大厅准备/选图、本地屏幕相机、共享设施、领队接任、结束返回和空房保留。仓库检查通过（1003 files / 502 asset GUIDs），Python 31/31；人工手感、跨设备和公网部署未执行。详情见 [本次记录](records/map-lobby-integration-2026-11-16.md)。

更新日期：2026-11-13（JST，测试日志使用 UTC）。本文件只描述**当前**状态；逐次变更说明与验收细节见 [开发记录](records/status-log.md) 和 [M1 验收记录](records/m1-2026-10-20.md)。

| 类别 | 实际状态 |
| --- | --- |
| 已实现 | 配置/编译/测试/构建工具、语义治理；URP Playground（8m×10m 厕所，三个 `WCStall` 隔间、小便池、洗手池与镜子、卷纸架）；第一人称移动、角色脚底接地校准、Space 跳跃、C 姿态与第三人称 Blend、C 键如厕（隔间内先对位再蹲下保持准度，小便池前站立瞄准，其他位置原地如厕）、马桶一人占用（联机由房主判定）、坐着可用 E 关门上锁；隔间门 E 开/关/锁；卷纸 E 拾取、R 丢掷；NGO 位置/朝向/姿态同步、本地双 Player 验证工具；隔间门与卷纸的房主权威状态同步代码（Host PlayMode 和 Windows 本机双 Player 双向同步验证通过）；DressingRoom 作为启动场景：镜子 E 换装（真实改变外观并记住）、左侧门 E 打开虚化背景的联机大厅；大厅提供单人离线测试、创建房间（已关联 Cloud，使用 Relay Join Code）、加入房间；房间 2–4 人，准备/开始同一按键；开始后房主选地图（含随机地图），所有端加载后生成角色并同步外观；地图左上角「退出」返回准备房；全局对局计时（默认 3 分钟，到点后回到准备房，联机时留在原房间）；急迫值（1 分钟涨满、如厕中不涨、大便后清零、小便减半）与恶心值（隔间外如厕 +10 并留下黑色小球），任意玩家任一项到阈值全队失败；大便 5 秒、小便 3 秒；三档大便准度、积水/脏马桶/黑球、F 擦拭（卷纸或用手）与卷纸消耗、工具箱唯一拖把、持拖把长按 F 清洁和中断；E 按准星选择目标；Owner 本地准度、IsServer 结算、只读 UI 接口与调试显示 |
| 已编写但缺服务验收 | MPS Session + Relay Join Code、匿名认证及连接失败反馈；2026-11-03 已关联 Cloud 项目，尚未验证真实 Relay 联机成功 |
| 正在推进 | 大厅两端真人联机（准备→开始→选图→同步外观）的人工验收、隔间门与卷纸的真实跨设备及 Relay 显示验收、MPPM GUI/人工键鼠手感、Relay 联机验收、Windows 与真实跨设备验收 |
| 已规划 | 依实际需求进行 Stage 2/3、正式 Gameplay 闭环、Map 配置、共享规则的 Host 权威、跨平台联调和发布 |
| 尚未确定 | 正式玩法数值/阈值、失败惩罚细节、事故规则、子树负责人；由人类讨论，不沿用 C3 自动补全 |
| 尚未实现 | 胜利判定、Tidiness（干净值）、事故规则、冲水与堵塞（与水管机制有关，待定；用户倾向用 F 键）、马桶排队、排泄物生成、背包、匹配、Host 迁移、正式美术/音频/动画 |

当前仍为 Stage 1。为 Editor/测试引用增加一个总运行时程序集，没有拆分各模块程序集；Core 目前包含换装选择、房间开始条件、地图选择、对局时间、需求及准度等纯 C# 规则，不代表 Stage 2 完成。后续路线与课程截止日 **2026-12-21** 见 [ROADMAP](ROADMAP.md)。游戏版本保持 `0.1.0-alpha.1`，不增加发布 Tag。

分支与集成：M1 已合入 `dev`；`main` 仍只有 Bootstrap 提交。GitHub 默认分支为 `main`（2026-11-02 读取）。`dev`/`main` 均未启用服务端分支保护，Review 要求目前只由 [CONTRIBUTING](CONTRIBUTING.md) 约定。

已知问题：
- 联机时非房主按 R 丢卷纸掉帧（用户 2026-11-04 试玩发现）。2026-11-05 改为丢掷者本机模拟、其他端平滑跟随，并去掉了对运动学刚体设置速度的调用；本机双进程探针两端落点一致，真实两台机器尚未复测。以下为当时记录：房主端日志有「给运动学刚体设置速度」警告（`PaperRoll.cs` 55–56 行）；可能原因：房主每 0.1 秒广播一次飞行中卷纸的位置，非房主每收到一次就瞬移卷纸并重新应用全部设施状态。还缺非房主一端的日志确认。用户认为房主权威方案不一定可行，暂不处理。
- 玩家测试发现的跳跃越界问题（2026-11-03 记录，未修复）：跳上小便池可以跳出房间；跳上卷纸架可以跳进隔间或跳出房间；跳上马桶可以跳出隔间并卡在隔间顶部的杆子上。原因是墙体、隔板高度与 Space 跳跃高度不匹配，且房间没有顶部阻挡。
Windows Unity、真实 LAN/Relay、签名/公证尚未验收；CI 的三个 OS 仅覆盖 Python/仓库检查。

专用服务器改造第一步：地图 `Facilities` 由服务器生成并拥有，玩家 `FacilitySync` 仅负责请求校验；Lobby 使用已批准的领队规则与进入顺序接任，纯服务器不计入成员。已通过首次导入/编译和 EditMode 13/13；此前默认 PlayMode 17 项通过、1 项 Relay Ignored，被旧运行器判为失败；明确本地用例名单运行通过 17/17（均在 Linux 构建前，不能作为构建后回归证据）。macOS Development 构建及现有双进程探针均通过。纯服务器 `-server -port`、IP:端口加入、30 FPS/无画面跳过与 Linux 构建命令已实现。新三进程本机探针通过（Artifacts/20261107T144354Z-3002f5-server）；地址新增测试后 EditMode 20/20。此前原双进程探针及 Linux x86_64 Dedicated Server 构建已通过，但随后未过滤 PlayMode 出现 17 项 SetUp 失败（Artifacts/20261107T150526Z-1f348b-test-playmode）：Editor 持久停留在 Server 目标。课程服务器已部署 1 个房间：`naturecalls@8000` active/enabled，PID 1844231，`0.0.0.0:8000/UDP`，无失败重启，空房内存约 117 MiB（本次观察值）。二进制对应 5b03702，目录 `/opt/naturecalls/releases/5b03702`；应用状态隔离到 `/var/lib/naturecalls-8000`，ProtectHome 已启用。完整日志见 Artifacts/deploy/verify-isolated.log。公网 UDP 客户端连入、Windows/Relay 尚未验收；当次部署没有运行跨公网游戏连接；本次回归不登录或部署课程服务器。


2026-11-08 JST PR #19 回归修复：服务器构建结束后在同一锁内恢复并验证本机桌面 Player，所有非服务器动作显式指定 Player；Ignored 单列而非失败。macOS ARM64 / Unity 6000.3.26f1 已按顺序真实通过 Linux build-server（含恢复验证）→ 无过滤 PlayMode 17 Passed + 1 Relay Ignored → EditMode 20/20 → build-macos → server.py 三进程 → multiplayer.py 双进程；详细 Artifacts 与命令见 [开发记录](records/status-log.md#2026-11-08-jst-pr-19-构建目标隔离回归日志-utc-2026-11-07)。Python 28/28，仓库检查通过。仅修改 Editor/Python 与文档，没有改运行时代码或重新部署；Windows Unity、Linux 二进制运行、Relay/公网/真人验收仍未执行。


2026-11-13 JST 如厕对准与清洁：已在 `feat/toileting-accuracy` 实现，运行时代码提交 `87cbb95`（Player 接口 `d659ad9`），尚待 PR Review/合入 dev。Mac ARM64 / Unity 6000.3.26f1：EditMode 30/30；无过滤 PlayMode 28 Passed + 1 Relay Ignored；build-macos 与扩展双 Player 探针通过；build-server（Linux x86_64）和桌面 Player 恢复通过，之后无过滤 PlayMode 再次 28 Passed + 1 Ignored；服务器+两客户端探针通过。仓库检查通过、Python 31/31、Semantic Diff changed 格式检查通过。完整命令、Artifacts、两次早期失败及后续回归见 [开发记录](records/status-log.md#2026-11-13-jst-如厕对准擦拭小便池工具箱与清洁日志-utc-2026-11-12)。一次既有脚底贴地测试的 8 cm 偏差未稳定复现，保留为测试不稳定记录。无未决定的规则阻塞；Windows、Linux 二进制执行、真实 LAN/Relay、真人手感与正式 HUD 仍未验收。本次不访问或部署课程服务器，不合并 PR。

- 2026-11-24：E/F controls, facility interaction registry, movement effect rules, and generic shared facility state implemented; EditMode 31/31.

当前：一层装置第一批已接入 Core 规则骨架、Pipe/Sink/Toilet 冲水入口与纸量耐久；堵塞阈值、倒灌概率及贡献值均为“暂定，待用户确认”。
