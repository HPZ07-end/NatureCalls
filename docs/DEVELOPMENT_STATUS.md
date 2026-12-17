太空门与柜门开关改为短机械扣声，保留跨舱气流。四个 WAV 格式与峰值已检查，未在 Unity 试听。HEAD e11e2e0、dev 93a1aef、main e43122a。Semantic-Diff: none。

太空 AED 复苏监护。服务端确认后约 4.2 秒渐进扫描、分项读数、轻颤与本地心跳呼吸音，成功后手动退出。Mac 构建与同机双端 space 通过，覆盖稳定状态、按钮退出和结算返回。Esc、画面与听感待人工验收。HEAD 0ac08fd、dev 93a1aef、main e43122a。Semantic-Diff: none（表现）。

太空 AED 第一阶段。新增动态模拟心电图、恢复读数、编号高亮和三种本地电极片音效。Mac 构建、同机双端 space 通过，覆盖错放、连接、等待确认与复活。未人工验收画面及听感。HEAD 0ac08fd、dev 93a1aef、main e43122a，Glossary 未变化。Semantic-Diff: none（表现）。

太空门和工具放下音效。胶囊与应急舱、工具柜与 AED 柜按开关状态在门边播放。切舱和成功放下只在操作者端播放。PlayMode 37/37，补测 SpaceShelterTests 7/7（含六向切舱），Mac 开发版与同机双端 space 通过。未人工试听或跨机测试。HEAD 0ac08fd、dev 93a1aef、main e43122a，Glossary 未变化。Semantic-Diff: none（声音反馈）。

太空工具音画反馈。维修四角锤击与火花、吸取气流与液体音、制氧气泡与进度灯、抓握与拾取提示、扶手和工具蓄力声。PlayMode 37/37、Mac 开发版和同机双进程 space 通过。双端验证制氧动画启停及维修敲击触发，真人听感与画面待验。HEAD 0ac08fd、dev 93a1aef、main e43122a，Glossary 未变化。Semantic-Diff: none（音画表现）。

太空灾难特效。四舱顶部警报灯、辐射边缘干扰、撞击震动和火花、破洞气流与屏蔽舱安全灯根据现有事件和本地保护状态呈现。PlayMode 29/29，Mac 开发版和同机双进程 space 通过，覆盖预警、开关门、保护差异、撞击、气流启停、救援、结算和返回。未人工验收画面与听感，未测跨机及课程服务器。HEAD 0ac08fd、dev 93a1aef、main e43122a，Glossary 未变化。Semantic-Diff: none（音画表现）。

太空喷气反馈。仅本地实际推进时播放合成喷气声并轻微扰动第一人称镜头，未改移动和交互射线。PlayMode 13/13，覆盖上下推进音量、镜头目标与停止回稳。真人听感和双端体验待验。远程获取超时，HEAD 0ac08fd、缓存 dev 93a1aef、main e43122a。Semantic-Diff: none（音画表现）。

太空音效第一批。保留 StationHum.mp3，七段合成音效由太空客户端根据现有状态播放。PlayMode 26/26，验证导入、阶段切换和漏气定位。未验证真人听感、双端声音或发布构建。远程同步超时，本地 HEAD 0ac08fd、dev 93a1aef、main e43122a。Semantic-Diff: none（仅音频表现）。

2026-12-15 太空团队结算（Proposed Change）。空气耗尽、全员倒地立即失败，超时时仍有人倒地失败，否则全员获胜。任务报告显示 8 秒后返回准备房。PlayMode 33/33、Mac 开发版和双进程 space 通过。覆盖胜负边界、离线单人倒地、双端救援后胜利和留房返回。未实测完整十分钟、双端失败、跨机或课程服务器。HEAD 33e6aba，dev 93a1aef，main e43122a，Glossary 未变化。Semantic-Diff: changed（太空结算规则待团队确认）。

2026-12-15 太空集体事件自动调度（Proposed Change）。离线及联机服务器共用时间表，暂定开局后 90、390、510 秒辐射，240 秒陨石，自动预警间隔至少 60 秒。保留手动测试。PlayMode 23/23、Mac 开发版和双进程 space 通过。离线加速验证四个时点，局域网模拟时间验证前两个时点和后续维修、救援及返回。未实测完整十分钟、跨机或课程服务器。HEAD 33e6aba，dev 93a1aef，main e43122a，Glossary 未变化。Semantic-Diff: changed（自动事件时间表待团队确认）。

2026-12-15 太空 AED 救援（Proposed Change）。客户端完成两片拖放并点击「确认电击」，服务器检查对局、持有人、距离、遮挡和本次倒地状态，恢复 30% 生命。Mac 开发版与双进程 space 通过，覆盖拖错、单片、两片等待确认、确认后双方恢复状态、标记清除及返回。自动测试直接调用拖放逻辑，实际鼠标、取消、跨机和课程服务器待验。HEAD 33e6aba，dev 93a1aef，main e43122a，Glossary 未变化。Semantic-Diff: changed（太空救援规则待团队确认）。

2026-12-15 太空 AED 目标提示（Proposed Change）。准星识别近处倒地队友，持 AED 按 E 本地确认，不复苏。初测站位隔墙被拦截，改为同舱后 Mac 构建和双进程 space 通过，覆盖房主确认目标和返回。真人按键和画面待验。远端获取超时，本地 HEAD 33e6aba、dev 93a1aef、main e43122a。Semantic-Diff: changed（救援交互待确认）。

2026-12-15 太空局域网开发测试沿用离线 F6。Mac 开发版及双进程 space 通过，客户端请求自身倒地，两端确认该玩家生命归零、禁止移动且房主生命未变。未模拟实际按键。HEAD 33e6aba，dev 93a1aef，main e43122a，Glossary 无更新。Semantic-Diff: none（仅此测试键）。

2026-12-15 太空 AED 联机交接（Proposed Change）。复用 B 舱柜门和物品同步，服务器校验拾取与静止放下。Unity 许可超时后重试，PlayMode 20/20，Mac 开发版及同机双进程 space 通过，验证关柜限制、客户端开柜取出、放下和房主接手。未测真人按键、同时争抢、跨机与课程服务器，未接复苏。HEAD 33e6aba，远端获取失败，本地记录 dev 93a1aef、main e43122a，集成前需重查。Semantic-Diff: changed（太空 AED 联机交接待团队确认）。

2026-12-15 太空集体事件联机试验（Proposed Change）。局域网开发版房主 F9/F10 手动触发，服务器统一预警、按关门和位置判定保护、计算伤害、撞击结束后再破损漏气。Unity PlayMode 31/31（含宫殿选图），Mac 开发版构建和 space 双进程 LAN 通过。双进程直接触发事件，覆盖中途开关门、伤害、播报、漏气、合作维修和返回。真人按键、跨机和课程服务器未测。未接自动排程。Semantic-Diff: changed（太空专属联机事件待团队确认）。

2026-12-15 太空联机合作维修试验（Proposed Change）。服务器处理钢板安装、锤子持续维修、破洞耗气和工具投掷。开发版局域网房主可按 F8 触发随机破洞。首次编译发现 HUD 声明顺序错误，修正后 Unity PlayMode 30/30，Mac 开发版构建、space 和 prison 双进程 LAN 通过。双人验证房主安装、客户端中断后重修、漏气停止及抽吸装置投掷。真人键鼠、其他工具投掷、跨机和课程服务器待验证。Semantic-Diff: changed（太空联机维修待团队确认）。

2026-12-15 太空联机污染与制氧试验（Proposed Change）。服务器统一模拟漂浮、按颗耗气、清理和库存，局域网客户端可开工具柜、拿吸取装置、长按 F 清理、按 R 静置、在 D 舱确认制氧。复用离线制氧计算。基于 33e6aba，同步记录 dev 93a1aef，main e43122a。Unity PlayMode 28/28，Mac 开发版构建、space 和 prison 两进程 LAN 通过。自动测试直接请求开柜和制氧，未实测键鼠、R 放下、跨机与专服。Semantic-Diff: changed（太空专属规则待团队确认）。

2026-12-15 太空联机如厕试验（Proposed Change）。服务器推进各玩家便意和尿意，校验主动排泄、胶囊内外和满值时间，复用共享 Door 与本地需求条。同步排泄事件和种类，漂浮轨迹仍在各端独立模拟，清理、污染耗气和收集未接入。Unity PlayMode 16/16（含宫殿、胶囊和房主），首次双进程连续排便排尿发现共用冷却拦截，去除后 macOS 构建及 space、prison 双进程 LAN 均通过。未测跨机、课程服务器和真人键鼠。Semantic-Diff: changed（太空联机规则待团队确认）。

2026-12-15 太空联机测试更新（Proposed Change）。选图改为 space，三秒未确认提示改试局域网。服务器按原型基础速率发布空气，按角色同步生命值，事故扣血和救援还未接入。PlayMode 11/11，含右隔间布局下的局域网房主点击、冲水与宫殿回归。Mac 开发版构建及双进程 LAN 通过，双方均观察到空气下降和仅客户端角色损失 10 点测试生命值。未部署或验证课程服务器。重新 fetch 成功，dev 仍为 93a1aef。Semantic-Diff: changed（太空预览，待团队确认）。

2026-12-15 太空大厅移动预览（Proposed Change）。基于 33e6aba，已知 origin/dev 为 93a1aef，origin/main 为 e43122a，后续 fetch 超时。新增手选「太空测试」，随机选图跳过该项。离线保留练习，联机复用房间出生和玩家位置同步，支持失重移动、扶手、换舱与服务器计时返回，不启动对抗、需求或本地事故。尚无共享空气、工具、故障、救援与生存结算。Unity 6000.3.26f1 PlayMode 11/11（含宫殿房主与离线太空），macOS 开发版构建通过。双进程测试首次在淡入时过早检查控制权，改为等待淡入结束后太空与监狱 localhost 测试均通过。太空验证双方垂直位移及留房返回，扶手和换舱仅测单进程。未测跨设备、专服、Relay 和真人观感。Semantic-Diff: changed（选图范围和计时预览待团队审阅）。

2026-12-15 应急舱外观更新：三个舱门符号调为暗红；应急舱替换旧的内外文字图案，使用工业金属材质并在门上添加独立 EMERGENCY SHELTER 标识。macOS Unity 6000.3.26f1 太空工程、移动和胶囊 PlayMode 29/29；实际颜色、文字朝向及画面待用户验收。Semantic-Diff: none（美术表现调整）。

2026-12-15 太空舱门修订：按照用户纠正，将 B 舱三个红色图形移至各自圆形舱门中央；门面使用独立暖灰金属材质，色调与墙协调但不复用墙面板纹理。macOS Unity 6000.3.26f1 太空工程和移动 PlayMode 21/21；实际贴合、色调和观感待人工验收。Semantic-Diff: none（场景表现调整）。

2026-12-15 太空设备标识调整：使用大号英文贴图替换设备小字；B 舱三个门按 A 圆圈、C 叉、D 三角形放置红色图案。macOS Unity 6000.3.26f1 太空工程和移动 PlayMode 21/21；贴图实际朝向、大小和观感待人工验收。Semantic-Diff: none（场景标识与表现调整）。

2026-12-14 太空设备文字与舱门配色：移除 AED 柜门和设备十字，柜门标注 AED；制氧设备添加 URINE TANK、WATER FILTER 和 OXYGEN 标识，舱门蓝色部件调整为暖灰金属。macOS Unity 6000.3.26f1 太空工程和移动 PlayMode 21/21；文字实际可读性和朝向待人工验收。Semantic-Diff: none（场景表现调整）。

2026-12-14 太空工业风材质统一：地面调整为与墙面协调的暖灰防滑纹理；胶囊、舱门、床、桌椅、扶手、工具柜、AED 及制氧设备应用金属或织物纹理，对缺少 UV 的网格生成独立副本；保留镜面及应急舱专用图像。macOS Unity 6000.3.26f1 太空交互及镜面 PlayMode 34/34；实际材质清晰度、UV 接缝和色调仍需人工验收。Semantic-Diff: none（美术表现调整）。

2026-12-14 太空工业风贴图第一轮：按用户选择生成略有磨损的工业空间站墙面、地面和设备金属纹理，通过 Unity 应用到舱体及制氧设备，原素材保留。macOS Unity 6000.3.26f1 太空交互 PlayMode 32/32；真实画面与其他家具风格仍待人工验收。Semantic-Diff: none（美术表现调整）。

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

# 当前开发状态

## 2026-12-14 同步 #68 与 dev

`feat/prison-gameplay` 从 `ce43fe4` 同步已包含 #67 的 `origin/dev`（`250e9a2`），`origin/main` 为 `e43122a`。监狱沿用 PrisonHud 管理警戒、越狱进度和结算，VersusHud 只显示身体面板与边缘提示。太空离线练习和 Palace 保留各自的身体面板。同步本身未改动 Glossary，#68 整体仅更新 Prison 实现状态，数值仍待试玩。

Windows Unity 6000.3.26f1 完整 EditMode 108/108、专项 PlayMode 45/45 通过，结果见 `Artifacts/20261214T091749Z-55c104-test-editmode` 和 `Artifacts/20261214T091632Z-cef79d-test-playmode`。专项包含监狱 18 项、太空 24 项、Map3、Palace 和对抗 HUD 各 1 项。新增监狱 HUD 回归，确认身体面板与边缘提示存在且没有重复的身份牌、干净值和结算卡。已查看监狱开局截图。Python 48/48 通过，仓库检查排除未跟踪的旧工作树后通过。此次未运行全量 PlayMode、联机探针、构建或部署。

## #68 原分支记录

2026-12-14，`feat/prison-gameplay`，美术基线 `3af3ff3`，公共分支 `origin/dev` 为 `75a02f6`，`origin/main` 为 `e43122a`。范围为 Stage 1 与获批 M1，语义变更见 [Glossary](../GLOSSARY.md) 的 PC-1、PC-6 和 Prison。以下为同步 #67 之前的记录。

## 地图与运行时

- MapCatalog 按路径选取 MapRules。8 张目录地图、DressingRoom、Default 共 10 份配置均启用 Gait 和低头俯视。Palace 保持原衣物、完整如厕、供排水和专属对局。Map3 启用衣物、入座、自动擦拭并保留对抗与原管路。Prison 启用完整如厕、统一管网、步态难度 2 和玩家推挤。其他地图沿用简易如厕与原管路。
- PlayerInput 分发 Intent。玩家预制体上的 7 个同步组件分别处理物品、门和设施、如厕、用水、步态、清洁和越狱请求。工具箱在建立物品索引前完成初始化。Match 选择对局规则，Hud 管理显示条件。模块接入和保留的兼容代码见[架构](ARCHITECTURE.md)、[复用指南](REUSE_GUIDE.md)和[名称对照](design/module-architecture.md#名称对照)。
- Map1 双向风道、Map2 竖井与五步维修、Map3 携纸穿过接缝和入座排便有 PlayMode 回归。接缝测试使用步态位移后显式调用触发回调。本次没有改名或修改 Palace 场景与美术。基线 248 份脚本的 GUID 均保留。

- [Prison](PRISON.md) 按出生槽分配牢房与囚服编号。Match 通过 PrisonRules 启动 8 分钟合作局。点名、封锁、越狱、清洁和体型参数在 Prison.asset，数值待真人试玩。HUD 视图与只读模型分离。广播采用提示音和屏幕文字。

## 监狱验证

2026-12-14，macOS Apple Silicon，Unity 6000.3.26f1，代码 `d03b3cb`。目录均相对 `Artifacts/`，时间戳为 UTC。未推送、未部署。

| 检查 | 结果 | 运行目录 |
| --- | --- | --- |
| prison | 通过，七个坑位与两个地漏 | 20261213T213528Z-078cbc-prison |
| validate | 通过 | 20261213T214303Z-e1a0d6-validate |
| EditMode 全量 | 108 通过，含 Prison 18、Palace 16 | 20261213T214325Z-005118-test-editmode |
| PlayMode Prison | 17 通过，含场景 6、玩法 11 | 20261213T214347Z-a5de96-test-playmode |
| PlayMode 全量 | 196 通过、0 失败、1 跳过（RelayHostConnectsOverWebSockets），含 Palace 45/45、Prison 17/17 | 20261213T214701Z-2b25a1-test-playmode |
| macOS | 通过，--no-deploy | 20261213T214411Z-778e52-build-macos |
| 监狱 Host + Client | 两端均观察到警戒 70、墙 5、碎石 1，随后封锁回房通过 | 20261213T214435Z-3b5dad-multiplayer |
| 默认 Host + Client | 两端通过 | 20261213T214453Z-939d97-multiplayer |
| Linux Server | 构建与平台恢复通过，未运行二进制 | 20261213T214543Z-3813da-build-server |

`python3 scripts/check.py` 通过，Python 单测 48/48。

`PrisonPreview/gameplay-{hud,dig,roll-call,crawl}.png` 为真实场景相机和 HUD 画布输出。探针通过本机 UnityTransport 连入大厅，使用脚本移动、请求和加速点名。单人胜利由 PlayMode 的出口测试验证。未做真人 2–4 人整局、跨机或 Relay 验收。外观接缝、体型平衡和难度待真人试玩。

Semantic-Diff: changed

- Changed `NatureCalls/Content/Map/Prison`，按 2026-12-14 用户「监狱玩法」任务只补实现状态，未增删或改名。全部数值待试玩。

## 2026-12-14 同步 #66 与 #67

`refactor/modules` 从 `9ddfe95` 同步 `origin/dev` 的 `da28db1`，公共 `main` 为 `e43122a`。保留 #67 的 InputReader、BodyController、InteractionController 和 Hud 注册入口。#66 的太空原型仅在直接打开场景离线练习时使用独立运行时配置，保留零重力飞行、扶手、维修、投掷和需求显示。8 个脚本通过 Unity 移至 `Assets/Maps/Space`，脚本和元数据与 #66 逐一比对一致。冲突解决本身的 Semantic-Diff 为 none，#67 整体仍为 changed。

Windows Unity 6000.3.26f1 Validate 通过。首轮专项 PlayMode 27/29，太空场景残留影响后续叠加加载的隔间与 HUD 测试。补充场景卸载后原组 29/29 通过，含虚拟键盘升降及悬停、Palace 操作和 Map3 HUD。完整 EditMode 90/90 通过。结果分别见 `Artifacts/20261214T090713Z-2b56f1-test-playmode` 与 `Artifacts/20261214T090838Z-e6c495-test-editmode`。Python 48/48 通过，仓库检查排除本机未跟踪的旧工作树后通过。未执行全量 PlayMode、跨设备联机、构建或部署。

## #66 原型记录

2026-12-12 太空本地测试原型（起点 `75a02f6`；公共 dev `75a02f6` 已 fetch）：用户要求试验空气储备、10 分钟倒计时与破洞维修；仅 `SpaceMapV2Prototype` 本地直接测试启用，不接入联机和正式结算。空气初值 100、每秒基础损耗 0.1、每处破洞额外损耗 0.5 为临时测试数值，维修停止额外漏气；时间到停止计时，不判胜负。macOS Unity 6000.3.26f1 相关 PlayMode 5/5 通过；真人画面、联机、正式结算和完整测试未执行。Semantic-Diff: changed（试验性提案，正式规则及权威术语须团队确认）。[提案](design/space-air-prototype.md)

## #67 原分支验证记录

2026-12-14，`refactor/modules`，任务基线 `9334ee3`，公共分支 `origin/dev` 为 `75a02f6`，`origin/main` 为 `e43122a`。范围为 Stage 1 与获批 M1，语义变更见 [Glossary](../GLOSSARY.md) 的 PC-1 和 PC-6。以下为同步 #66 之前的验证记录。

### 地图与运行时

- MapCatalog 按路径选取 MapRules。7 张目录地图、DressingRoom、Default 共 9 份配置均启用 Gait 和低头俯视。Palace 保持原衣物、完整如厕、供排水和专属对局。Map3 启用衣物、入座、自动擦拭并保留对抗与原管路。其他地图沿用简易如厕与原管路。
- PlayerInput 分发 Intent。玩家预制体上的 6 个同步组件分别处理物品、门和设施、如厕、用水、步态、清洁。工具箱在建立物品索引前完成初始化。Match 选择对局规则，Hud 管理显示条件。模块接入和保留的兼容代码见[架构](ARCHITECTURE.md)、[复用指南](REUSE_GUIDE.md)和[名称对照](design/module-architecture.md#名称对照)。
- Map1 双向风道、Map2 竖井与五步维修、Map3 携纸穿过接缝和入座排便有 PlayMode 回归。接缝测试使用步态位移后显式调用触发回调。没有做监狱玩法、地图改名或 Palace 美术与布局修改。基线 248 份脚本的 GUID 均保留。

### 本地验证

Unity 6000.3.26f1。以下目录均相对 `Artifacts/`，日期按 UTC 记录。

| 检查 | 结果 | 运行目录 |
| --- | --- | --- |
| validate | 通过 | 20261213T205633Z-5dd1de-validate |
| EditMode | 90 通过 | 20261213T205647Z-e1e3b7-test-editmode |
| PlayMode 全量 | 179 通过、0 失败、1 跳过，含 45 项名称含 Palace 的用例 | 20261213T210430Z-86e814-test-playmode |
| macOS 构建 | 通过，使用 --no-deploy | 20261213T210322Z-5d5387-build-macos |
| 双客户端 | Host、Client 均通过 | 20261213T210348Z-52227e-multiplayer |
| 三进程专服 | Server、Leader、Follower 均通过 | 20261213T210439Z-340c30-server |
| Linux Server | 构建及恢复玩家平台通过 | 20261213T205504Z-b39429-build-server |

`scripts/check.py --require-generated` 通过，覆盖 2,807 个文件、1,416 个资源 GUID。脚本单测 48 项全部通过。

默认跳过的 RelayHostConnectsOverWebSockets 需要启用 Unity Cloud 测试。进程探针走本机 UnityTransport。没有验证外网 Relay、跨机器连接或远端部署。
