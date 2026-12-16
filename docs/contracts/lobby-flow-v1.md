# Lobby 物理流程契约 v1

| 项 | 值 |
| --- | --- |
| 契约快照 | `LOBBY-FLOW-CONTRACT@1.0.0` |
| 冻结日期 | 2026-12-16 |
| 状态 | **FROZEN**（技术接入契约，供 GLM 与 dsh 使用） |
| 任务基线 | HEAD `587fe5a8d085829dda01775e5029cf0a556f1049`；公共 `dev` `93a1aefcf308a789e0ac7a1a152461b285761764` |
| 语义状态 | **Proposed Change**；新流程尚未写入 [GLOSSARY](../../GLOSSARY.md)，技术冻结不代替语义审批 |
| 机器可读快照 | [lobby-flow-v1.json](lobby-flow-v1.json) |
| 现状差距与实现计划 | [lobby-flow-v1-gap-plan.md](lobby-flow-v1-gap-plan.md) |

> **治理声明：契约冻结前 GLM 不得写共享代码。**
>
> 本快照已经冻结。GLM 此后只能按本快照在“GLM 独占”目录内制作视觉资源、动画和只读表现，并使用本文冻结的 ID、字段、事件和组件；不得修改逻辑、网络状态、测试、契约或自行发明 ID。任何接口变更必须先发布 v2 并重新冻结。

本文是**技术契约**，不新建领域语义权威。现有 Glossary 的 Lobby、DressingRoom、MapSelection 与本流程存在冲突，见[差距清单](lobby-flow-v1-gap-plan.md)的 Proposed Change 部分。本任务只产出契约，不改代码、场景、Prefab、Glossary 或测试。

## 0. 范围、假设与保留项

### 0.1 冻结解释

以下解释是本快照的一部分。若与人类原意不符，只能通过下一版本修正，不能在实现中静默改变。

- **K-01 初始隔间**：固定 4 个初始隔间，槽位 0–3。未创建/加入房间时，本地玩家位于“本地入口隔间”，没有房间槽位与成员身份；创建/加入成功后，服务器把玩家放到其槽位对应的初始隔间。在线房间在 `entry` 和 `waiting` 阶段隔间门关闭并锁住；轮到 `meeting` 后，有人的隔间门全部解锁。空隔间门保持锁住。离线测试只有本地玩家，选中“单人离线测试”后视为槽位 0、直接进入 `meeting` 并解锁自己的隔间门。
- **K-02 两道准备门**：第一道是房间准备，非领队切换 `roomReady`，领队开始游戏要求在线 2–4 人且所有非领队已准备；第二道是换装后准备，**所有成员（含领队）**都必须完成选色确认并长按准备，在线仍需至少 2 人。两道准备不是同一个字段。
- **K-03 镜子选色**：选色只在 `meeting` 阶段进行，四面镜子是所有成员共享的占用点；仍保留现有三种体型、四种颜色、镜前手势预览、确认和取消。确认后体型与颜色同步给其他成员，当前这一局内不能再次改色，直到回到等待流程。上一局保存的外观仍在，但每个新的 `meeting` 都需要再次确认。
- **K-04 长按准备的位置**：选色确认后，在任意空闲镜子上长按 E 完成第二道准备，领队也要做；不需要第五个独立装置。默认 1000 ms，可配置，不是领域数值。
- **K-05 地图权限**：只有领队可以操作地图门把手选图，并长按地图门开门。专用服务器没有网络房主时，领队仍是按进入顺序的第一名玩家。领队离开后由下一名成员接任；已选地图保留，新领队可以重新选图或直接开门。
- **K-06 在线人数回落**：开始游戏后不允许新成员加入；若 `meeting`、`map_door_unlocked` 或 `map_selected` 阶段在线成员降到 2 人以下，流程自动复位到 `waiting`，剩余成员回到各自初始隔间，门重新锁住，第二道准备、镜位和已选地图清空，之后可再加入新成员。离线单人不受最少 2 人限制。
- **K-07 地图列表**：大厅地图固定且只有 `palace`、`prison`、`space` 三张；“随机地图”保留为选择项，不是第四张地图，由服务器在三张中解析并固定结果。其余地图只从大厅接口移除，不删除模型、场景、规则或资源。
- **K-08 连接能力**：保留现有局域网直连、Relay、课程服务器房间号和专用服务器建房/加入能力。新的物理入口仍需能到达这些既有连接路径；本契约只规定入口与流程，不重写连接协议，也不要求把两种传输塞进同一张视觉页面。
- **K-09 大厅内共处**：在线时房间成员在大厅内以实际玩家表示出现，位置、姿态和外观同步，并按槽位进入初始隔间；镜位占用和门状态对所有人可见。不能只靠本机 UI 假装多人。
- **K-10 输入**：世界交互沿用 E：轻点用于开关、打开面板；长按用于准备和开门。UI 面板用鼠标。不新增按键；其他系统的 C/V/F/R 等输入不变。
- **K-11 开门即转场**：长按地图门完成后进入 `departing`，复用现有“所有客户端确认离开后统一加载”的转场握手，成功后所有成员进入地图；成员当时站在哪里不重要。
- **K-12 回房**：在线对局结束后回到换装准备房并保留原房间，阶段重置为 `waiting`；离线回房回到 `entry`。大厅瞬时状态（门、镜位、`roomReady`、选色确认、第二道准备、地图选择）全部清零。
- **K-13 不改地图玩法**：三张地图各自的规则不变；Space 目前是直开离线原型，接入大厅地图表需要补齐其目录、规则和加载验证，这属于实现任务，不是本契约对玩法的修改。

### 0.2 明确保留的既有功能

- 房间 2–4 人、领队权威、按进入顺序接任、专用服务器无玩家房主时的领队规则。
- 现有房主/客户端/专用服务器状态同步、房间号、Relay Join Code、局域网发现和建房/加入/离开。
- 外观选择：三种体型、`OutfitCatalog` 四种颜色、镜前手势换色、确认/取消、`LocalProfile` 持久化。
- 随机地图、选图后可返回重选（通过重新操作门把手）、地图加载前的全员离场握手、所有人回到同一房间继续下一局。
- 不受本次流程改动影响的地图玩法、其他系统与直接打开地图的测试/开发路径。
- 其余非大厅地图的场景、模型、规则和测试资源；只移除大厅入口，不做大范围删除。

## 1. 完整流程与状态机

### 1.1 流程复述

1. **初始隔间**：每名未连接玩家先出现在本地初始隔间（入口隔间），门是锁住的。隔间里有马桶、可开门的隔间和进入房间流程的本地界面。玩家轻点马桶不会触发真正的如厕、占用马桶、消耗需求或改变姿态，只打开房间入口界面（初始入口也可通过该界面进入单人离线测试）。
2. **创建/加入房间**：玩家创建或加入一个在线房间，保留现有连接方式。成功后服务器分配槽位，把成员放到该槽位对应的初始隔间并进入 `waiting`；房间成员、槽位、房间代码和准备状态可见。此时门仍锁住。
3. **准备**：非领队成员点准备/取消准备。领队界面使用“开始游戏”，不需要点准备。
4. **房主开始**：在线 2–4 人、所有非领队已准备时，领队可以开始。`waiting → meeting`，所有被占用初始隔间的门同时解锁；尚未开门，也不瞬移。
5. **隔间门解锁**：门锁状态由阶段决定，不是客户端自行播放的动画。玩家仍可看到并操作已解锁的自己的门。
6. **转身开门**：玩家转身面对自己的门，按 E 打开；门打开状态共享。玩家也可以关门，但只有自己的隔间门可操作；空隔间和锁住的隔间门不可操作。
7. **汇合区**：玩家走出隔间进入汇合区。汇合区是 `meeting` 阶段内的物理区域，不是另一个房间阶段；成员的进入/离开会同步，用于提示和“是否已汇合”的可视判断，但不单独设置通过门槛。
8. **镜子选色**：汇合区有四面共享镜子。玩家在空闲镜子前按 E 打开现有换装面板，预览并确认体型与颜色，或取消。选色期间该镜子被占用；确认后外观同步，镜子释放，本轮不能再改色。选色前或已确认后不能重复打开。
9. **长按准备**：已确认外观且尚未准备的玩家，在任意空闲镜子前长按 E。进度满且服务器确认后，`outfitReady=true`，镜子释放；中途松开、离开范围、丢失目标、断线或状态变化都会取消并清零，需要整段重来。所有成员都完成后进入下一步。
10. **地图门解锁**：所有成员已确认外观并完成第二道准备、在线人数仍满足至少 2 人（离线为 1 人）时，房间进入 `map_door_unlocked`，地图门解锁并保持关闭。未完成第二道准备前地图门不解锁。
11. **门把手选图**：只有领队可轻点地图门左侧把手，打开本地地图选择界面。可选白金汉宫、监狱、太空和随机地图；选择立即由服务器确认（随机结果当场解析并固定），进入 `map_selected`。重新操作把手可以改选，原选择在无新选择时保留。
12. **长按开门进入地图**：只有领队在已选图且地图门仍解锁时，对准地图门长按 E。进度满且服务器确认后进入 `departing`，播放地图门打开和离场转场；所有客户端确认后统一加载所选地图。重复开门、旧长按回调、非领队请求一律无效或返回拒绝原因。
13. **离线单人**：用户在初始隔间选择“单人离线测试”，跳过房间 `waiting` 和“房主开始”，直接进入 `meeting`，本地玩家即领队，隔间门立即解锁。之后仍走镜子选色、长按准备、地图门解锁、把手选图和长按开门，只是无需最少 2 人。离线结束/失败回房时回到 `entry`。
14. **结束回房**：在线对局结束回到同一房间的初始隔间，阶段复位为 `waiting`，可再加入新人与再来一局；离线回房后回到初始隔间入口。已保存的外观保留为下一次外观选择的起点。

### 1.2 房间阶段（权威）

`LobbyPhase` 的目标值为：

| JSON 值 | 含义 | 隔间门 | 地图门 | 说明 |
| --- | --- | --- | --- | --- |
| `entry` | 未进入房间的初始隔间 | 锁住 | 锁住 | 可创建、加入或开始单人离线 |
| `waiting` | 已在在线房间等待开始 | 锁住 | 锁住 | 可准备/取消准备；领队可开始；可加入新人 |
| `meeting` | 房间已开始，汇合/选色/长按准备 | 有人的隔间解锁 | 锁住 | 玩家可开门、进汇合区、用镜子；不再接受新成员 |
| `map_door_unlocked` | 全员准备完成，地图门已解锁 | 解锁 | 已解锁，关闭 | 等待领队选图 |
| `map_selected` | 领队已选定地图 | 解锁 | 已解锁，关闭 | 等待领队长按开门；可改选 |
| `departing` | 地图门打开，正在统一转场 | 所有大厅交互禁用 | 打开 | 等待所有客户端确认离开 |
| `in_game` | 已进入地图 | 大厅场景不在 | 大厅场景不在 | 继续现有地图规则 |

视觉节点与阶段的对应关系：**初始隔间** = `entry`/`waiting`；**汇合区、镜子选色、长按准备**都是 `meeting` 内的成员状态、镜子状态和长按状态，不占用独立房间阶段；**地图门解锁** = `map_door_unlocked`；**门把手选图** = `map_selected`；**长按开门** = 地图门长按完成后进入 `departing`，加载完成后为 `in_game`。

### 1.3 阶段转换

| 当前 | 目标 | 触发与守卫 | 原子结果 |
| --- | --- | --- | --- |
| `entry` | `waiting` | 在线创建/加入成功，人数 ≤ 4，且加入时原房间处于 `waiting` | 绑定槽位，重置该房间瞬时状态；隔间门保持锁住 |
| `entry` | `meeting` | 选择单人离线测试，离线且非连接中 | 本地即领队，人数视为 1，直接解锁自己的隔间门；跳过 `waiting` |
| `waiting` | `meeting` | 领队请求开始；在线 2–4 人；所有非领队 `roomReady` | 设置阶段；解锁有人的隔间门；清空第二道准备、镜位和已选地图；不接受新成员 |
| `meeting` | `map_door_unlocked` | 所有成员 `colorConfirmed` 且 `outfitReady`；在线人数 ≥ 2；离线人数为 1 | 地图门解锁并保持关闭 |
| `map_door_unlocked` | `map_selected` | 领队从地图选择界面提交有效地图项 | 若是随机，立即解析为三张之一并固定；保存 `mapChoice` 与 `selectedMapId` |
| `map_selected` | `map_selected` | 领队改选有效地图项 | 替换选择，保持阶段；取消与该次改选冲突的地图门长按 |
| `map_selected` | `departing` | 领队在有效状态完成地图门长按 | 进入转场，触发开门/离场；取消所有进行中的长按 |
| `departing` | `in_game` | 所有客户端离场确认完成且地图开始加载 | 沿用现有加载流程，加载完成后由地图流程接管 |
| `meeting` / `map_door_unlocked` / `map_selected` | `waiting` | 在线成员数降到 2 以下 | 复位所有大厅瞬时状态；剩余成员回各自初始隔间；门重新锁住；允许再加入新人 |
| `departing` | `waiting` | 离场等待超时或加载准备失败，且是在线房间 | 回到等待并给出原因；重置锁、镜位、准备和选择；离线则回 `entry` |
| `in_game` | `waiting` | 在线对局结束并回到准备房 | 保留房间及成员，清空瞬时状态，重置门锁和准备 |
| `in_game` | `entry` | 离线对局结束并回到准备房 | 回到初始隔间；是否再次离线由玩家重新选择 |
| 任意在线阶段 | `entry` | 本地离开房间、房间关闭或与服务器断开 | 本地回到初始隔间；不留下悬挂的镜位/长按/门锁状态 |

`waiting` 中有人离开或加入不改变阶段，只增加修订号并重新计算 `members_not_ready`。开始游戏后不允许加入，因此 `meeting` 及以后不会有新成员。

### 1.4 长按状态

长按有两个逻辑类型：

| `kind` | 目标 | 谁可开始 | 完成效果 |
| --- | --- | --- | --- |
| `ready` | 空闲镜子（第二道准备） | 已确认外观的成员，可在任意空闲镜子前；领队也适用 | 该成员 `outfitReady=true`，释放镜子；全部就绪则地图门解锁 |
| `map_open` | 地图门门扇/开门交互区（不是左侧把手） | 仅领队，且已选有效地图 | 进入 `departing`，播放开门与转场 |

- 每名成员同一时刻最多一个长按；`ready` 可以多人并行，`map_open` 同时最多一个。
- 长按必须保持对准同一交互点且在交互距离内；松开 E、失去目标、离开范围、界面切换、阶段变化、领队变化、断线、被新操作取代时取消。
- **只有服务器/离线本地规则在时间达到要求后结算成功**；计时器本身不会自动完成。客户端可以显示预测进度，但不得用本机进度决定成功。
- 进度不进入网络快照；见 2.5 的进度字段。超时清扫只取消悬挂长按，不自动完成。
- 完成或取消后再次操作必须开始新的长按；旧的完成/取消请求不得影响新的长按。

### 1.5 门、镜子、汇合区的状态来源

- 初始隔间门：`locked` 由阶段和占用者推导（有人的隔间在 `meeting` 及之后解锁，其他情况锁住）；`open` 是共享状态。空隔间和别人的隔间不可操作。返回 `waiting`/`entry` 时强制关门并锁住。
- 地图门：`map_door_state` 为 `locked`、`unlocked`、`opening`、`open` 之一。只有 `map_door_unlocked`/`map_selected` 时显示解锁且未开门；`departing` 时 `opening`，加载完成后大厅卸载。复位或回房必须关回并锁住。
- 镜子：固定 4 个镜位。`mirrorSlot[0..3]` 记录 `occupantClientId` 和 `activity`；空闲时占用者为 `null`、`activity=free`。选色面板打开时 `selecting`，第二道长按时 `holding_ready`。确认、取消、长按结束、离开/断线、阶段复位都会释放。
- 外观确认：`colorConfirmed=true` 必须由 `confirm_color` 产生；确认后本轮锁定颜色和体型，接收 `lobby.appearance.confirmed`。取消不会改变已确认颜色，也不会设置 `colorConfirmed`。
- 汇合区：`inMeetingArea` 是成员已进入汇合区的共享标记，由区域触发更新；它影响提示与镜位占用物理位置，不阻止其他阶段转换，也不会因为离开汇合区而失去已完成的准备。
- 回房/复位：以上共享状态全部清零后再重新允许操作，避免旧门锁、旧镜位或旧长按遗留。

## 2. 事件与数据契约

### 2.1 命名约定

- **JSON 值/事件名**：小写 `snake_case`，用点分隔域，例如 `map_door_unlocked`、`lobby.mirror.released`。
- **C# 枚举名**：PascalCase，例如 `LobbyPhase.MapDoorUnlocked`；序列化值以上表为准。
- **交互 ID**：`lobby.<对象>.<动作>`。实例用 `instanceIndex` 或 `choiceId` 区分，不把实例编号拼进 ID。
- **动画触发名**：PascalCase 加 `Lobby_` 前缀，见 2.7。
- **玩家标识**：网络使用 `clientId`（NGO ClientId，离线本地玩家为 `0`）；无占用者/领队时 JSON 写 `null`，不得用 `0` 当“空”。
- **时间**：服务器秒为 `double`；离线用本地等效时间。长按判断用服务器时间。

### 2.2 玩家槽位、准备和领队

- `entry` 阶段没有房间成员和领队（`leaderClientId=null`），本地玩家位于本地入口隔间。创建/加入成功后才是成员并获得槽位。槽位为整数 0–3，连接期间保持稳定；在线最多 4 人。新加入者取最小空槽；人数满后拒绝。槽位 0–3 对应初始隔间 0–3。
- 领队为房间成员顺序中的第一人；在线主机模式通常也是网络房主，专用服务器模式不是玩家房主。JSON 同时给出 `leaderClientId` 和仅传输用的 `networkHostClientId`。UI 的“房主/领队”以 `leaderClientId` 为准。
- `roomReady`：仅 `waiting` 阶段有意义；只有非领队可改；领队的值不参与开始判定；加入、回房、复位时为新加入者/所有人清零。
- `colorConfirmed`：该成员当前 `meeting` 是否已确认外观；`outfitReady`：该成员当前 `meeting` 是否完成长按准备。两者都在新 `meeting`、复位、回房时清零。`outfitReady` 隐含 `colorConfirmed`。
- 领队离开时按成员顺序自动继任并广播 `lobby.room.leader_changed`；新领队的准备状态按规则重新计算，已选地图保留。

### 2.3 枚举

**房间阶段 `phase`**：`entry`、`waiting`、`meeting`、`map_door_unlocked`、`map_selected`、`departing`、`in_game`。

**会话模式 `sessionMode`**：`offline`、`host`、`client`、`dedicated_server`。

**连接方式 `transport`**：`local_offline`、`lan`、`relay`、`course_server`。

**镜位活动 `mirrors[].activity`**：`free`、`selecting`、`holding_ready`。

**地图门 `mapDoor.state`**：`locked`、`unlocked`、`opening`、`open`。

**长按类型 `hold.kind`**：`none`、`ready`、`map_open`。

**体型 `bodyType`**（沿用现有 `PlayerBodyType`）：`balanced`、`tall`、`swift`。

**颜色 `colorId`**（对应现有 `OutfitCatalog` 下标；名称和色值不变）：

| `colorId` | 现有名称 | 键 | RGBA |
| --- | --- | --- | --- |
| 0 | 经典蓝 | `classic_blue` | 0.18, 0.48, 0.95, 1 |
| 1 | 清洁绿 | `clean_green` | 0.16, 0.72, 0.42, 1 |
| 2 | 维修橙 | `repair_orange` | 1, 0.45, 0.1, 1 |
| 3 | 派对粉 | `party_pink` | 0.95, 0.24, 0.58, 1 |

### 2.4 共享快照字段

权威快照由服务器（或离线本地规则）发布；客户端只读。快照至少包含：

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `revision` | uint64 | 每次权威状态变更单调 +1；重复请求不得增加 |
| `sequence` | uint64 | 事件流序号，单调递增；事件带同一序号 |
| `serverTimeSeconds` | double | 服务器时间；离线为本地等效时间 |
| `contractVersion` | string | `1.0.0` |
| `sessionMode` | enum | 见 2.3 |
| `transport` | enum | 见 2.3；无需连接时可为 `local_offline` |
| `roomCode` | string / null | 现有房间号/地址展示用，不改变连接协议 |
| `phase` | enum | 见 2.3 |
| `leaderClientId` | clientId / null | 领队；有成员时应非空 |
| `networkHostClientId` | clientId / null | 网络房主；专用服务器和离线为 null |
| `localClientId` | clientId | 本机成员；离线为 0 |
| `members[]` | 成员记录数组 | 见下 |
| `mirrors[0..3]` | 4 个镜位记录 | 始终长度 4 |
| `stallDoors[0..3]` | 4 个隔间门记录 | 始终长度 4 |
| `mapDoor` | 对象 | `{ "state": ... }` |
| `mapSelection` | 对象 | `{ "mapChoice": ..., "selectedMapId": ... }`；未选时为 null |
| `activeHolds[]` | 长按记录数组 | 服务器确认过的进行中长按；可空 |
| `maps` | 地图项数组 | 三张固定地图，见 2.9；随机选项不在此数组 |

成员记录：

```json
{
  "clientId": 1,
  "slot": 0,
  "isLeader": true,
  "isLocal": true,
  "roomReady": false,
  "colorConfirmed": false,
  "outfitReady": false,
  "colorId": 0,
  "bodyType": "balanced",
  "inMeetingArea": false
}
```

镜位记录：`{ "mirrorSlot": 0, "occupantClientId": null, "activity": "free" }`。

隔间门记录：`{ "stallSlot": 0, "occupantClientId": 1, "locked": true, "open": false }`。

**本机派生字段**（不属于服务器权威快照，供表现层显示；不得写回权威）：

- `disabledReasons`：以 `interactionId`、可选实例和 choice 为键的禁用原因，值见 2.8；UI 用它显示“为什么不能用”。
- `localHold`：`{ "holdId": 0, "kind": "none", "interactionId": "", "instanceIndex": -1, "active": false, "elapsedMs": 0, "durationMs": 1000, "progress01": 0 }`。`progress01` 仅来自本机预测/已确认长按；网络权威只认 `activeHolds` 和完成请求。
- `mapPickerOpen`：领队本机地图选择界面是否打开；不广播给其他玩家。
- `localMirrorSlot`：本机正在选色或已确认的镜子编号；无则 `null`。
- `isLeader`：由 `localClientId == leaderClientId` 推导；不重复存储。

### 2.5 长按进度字段与结算

服务器权威长按记录 `activeHolds[]` 的每项：

```json
{
  "holdId": 17,
  "clientId": 2,
  "kind": "ready",
  "interactionId": "lobby.mirror.hold_ready",
  "instanceIndex": 1,
  "choiceId": null,
  "startedAtServerTimeSeconds": 123.45,
  "durationMs": 1000,
  "completeAtServerTimeSeconds": 124.45,
  "staleAtServerTimeSeconds": 125.45
}
```

- `holdId` 由服务器发号递增，完成/取消请求必须带当前 `holdId`；旧 `holdId` 不能结算新的长按。
- `durationMs` 默认 1000，可通过配置统一调整；接口不改。离线使用同一规则和默认值。测试可把默认值缩短，但必须保留至少一个真实 1000 ms 用例。
- **服务器只按 `serverTimeSeconds` 和已确认的开始时间判断是否达到阈值**，达到后还必须收到完成请求且所有前置条件仍成立。
- 同一成员重复开始、重复完成、重复取消只允许第一次生效。`completeAtServerTimeSeconds` 是最早可结算时间，`staleAtServerTimeSeconds` 是清扫时限；超过清扫时限仍未收到有效完成/取消的长按将被清扫为取消，不得自动完成，也不得永久占用镜位或地图门。
- 取消原因 `holdCancelReasons`：`released`、`out_of_range`、`target_lost`、`phase_changed`、`leader_changed`、`occupant_left`、`session_ended`、`round_reset`、`superseded`、`timeout`、`rejected`。
- 完成条件：
  - `ready`：`phase=meeting`、成员 `colorConfirmed=true`、`outfitReady=false`、该成员占用某镜子且 `activity=holding_ready`、达到时长；完成后设置 `outfitReady=true`、释放镜子，必要时解锁地图门。
  - `map_open`：`phase=map_selected`、本机是领队、`selectedMapId` 非空且有效、地图门解锁、在线人数 ≥ 2（离线为 1）、达到时长；完成后进入 `departing`。

### 2.6 事件

所有事件都带 `revision` 和 `sequence`；除特别标注外，都是权威状态提交后广播给所有客户端的确认事件。表现层不得用本机输入代替这些事件来决定共享状态。

| 事件名 | 载荷（除 revision/sequence） | 触发 |
| --- | --- | --- |
| `lobby.phase.changed` | `from`, `to`, `reason` | 任意阶段转换提交时 |
| `lobby.room.created` | `clientId`, `roomCode`, `transport` | 在线房间创建成功 |
| `lobby.room.joined` | `clientId`, `slot` | 玩家加入成功 |
| `lobby.room.left` | `clientId`, `slot`, `reason` | 玩家离开、断线或被移除 |
| `lobby.room.ready_changed` | `clientId`, `roomReady` | 第一道准备状态实际改变 |
| `lobby.room.leader_changed` | `fromClientId`, `toClientId` | 领队继任 |
| `lobby.room.started` | `leaderClientId` | 领队合法开始，进入 `meeting` |
| `lobby.stall.unlocked` | `stallSlots` | 有人的初始隔间门解锁（`waiting → meeting`） |
| `lobby.stall.door_changed` | `stallSlot`, `locked`, `open` | 初始隔间门锁或开合状态改变 |
| `lobby.player.zone_changed` | `clientId`, `inMeetingArea` | 成员进入/离开汇合区 |
| `lobby.mirror.occupied` | `mirrorSlot`, `clientId`, `activity` | 镜位被占用或活动变为 `holding_ready` |
| `lobby.mirror.released` | `mirrorSlot`, `clientId`, `reason` | 选色面板取消/确认、长按结束、离开、断线或复位释放镜位 |
| `lobby.appearance.confirmed` | `clientId`, `colorId`, `bodyType` | 外观确认并由服务器接受 |
| `lobby.hold.started` | `hold`（同 2.5 记录） | 长按开始被服务器接受 |
| `lobby.hold.cancelled` | `holdId`, `clientId`, `kind`, `reason` | 长按取消或超时 |
| `lobby.hold.completed` | `holdId`, `clientId`, `kind` | 长按在服务器结算成功 |
| `lobby.outfit.ready` | `clientId` | 第二道准备完成 |
| `lobby.map_door.unlocked` | `{}` | 阶段进入 `map_door_unlocked` |
| `lobby.map_door.locked` | `reason` | 人数回落、复位或回房导致地图门重新锁住 |
| `lobby.map_handle.turned` | `clientId` | 领队轻点左把手，打开/关闭自己的地图选择界面 |
| `lobby.map.changed` | `clientId`, `mapChoice`, `selectedMapId` | 领队提交地图选择（含随机解析结果） |
| `lobby.map_door.opening` | `openedByClientId`, `mapId` | 地图门长按完成、进入离场 |
| `lobby.departure.started` | `mapId` | 开始全员离场握手 |
| `lobby.departure.cancelled` | `reason` | 离场超时或失败，开始复位 |
| `lobby.map.loaded` | `mapId` | 地图加载完成并进入 `in_game` |
| `lobby.session.reset` | `reason`, `phaseAfter` | 在线人数不足、离场失败或回房触发的权威复位 |
| `lobby.returned` | `phaseAfter`, `roomPreserved` | 对局结束回到准备房 |
| `lobby.interaction.rejected` | `clientId`, `interactionId`, `instanceIndex`, `choiceId`, `reason`, `requestId` | 仅发给请求者；操作被拒绝，不改权威状态 |

`lobby.mirror.released` 的 `reason` 取值：`confirmed`、`cancelled_by_player`、`hold_completed`、`hold_cancelled`、`disconnected`、`phase_changed`、`reset`。

**请求幂等**：每个客户端操作携带 `clientId`、递增 `requestId`（uint64）和必要的实例/选项；服务器对已处理的 `(clientId, requestId)` 不重复改变状态，也不重复发事件；重复时返回当前快照/拒绝即可。UI 的防连点不是权威保护。

### 2.7 动画触发事件

GLM 提供 Animator 控制器并定义以下 Trigger；dsh 在确认事件后调用。若某个 Trigger 未定义，逻辑仍必须继续，不能因为动画缺失阻塞流程。**初始/重连快照直接应用最终状态，不播放瞬时过渡 Trigger**；只有确认的状态变化才触发。

| Trigger | 对应事件/条件 |
| --- | --- |
| `Lobby_ToiletLight` | 轻点马桶交互成功（本地表现） |
| `Lobby_StallUnlock` | `lobby.stall.unlocked` |
| `Lobby_StallDoorOpen` | `lobby.stall.door_changed` 目标隔间 `open=true` |
| `Lobby_StallDoorClose` | `lobby.stall.door_changed` 目标隔间 `open=false` |
| `Lobby_MirrorSelect` | `lobby.mirror.occupied` 且 `activity=selecting` |
| `Lobby_MirrorCancel` | `lobby.mirror.released` 且 `reason=cancelled_by_player` |
| `Lobby_MirrorConfirm` | `lobby.appearance.confirmed`（对应镜位） |
| `Lobby_ReadyHoldStart` | `lobby.hold.started` 且 `kind=ready` |
| `Lobby_ReadyHoldCancel` | `lobby.hold.cancelled` 且 `kind=ready` |
| `Lobby_ReadyComplete` | `lobby.outfit.ready` |
| `Lobby_MapDoorUnlock` | `lobby.map_door.unlocked` |
| `Lobby_MapDoorLock` | `lobby.map_door.locked` |
| `Lobby_MapHandleTurn` | `lobby.map_handle.turned` |
| `Lobby_MapDoorHoldStart` | `lobby.hold.started` 且 `kind=map_open` |
| `Lobby_MapDoorHoldCancel` | `lobby.hold.cancelled` 且 `kind=map_open` |
| `Lobby_MapDoorOpen` | `lobby.map_door.opening` |
| `Lobby_Depart` | `lobby.departure.started` |
| `Lobby_Reset` | `lobby.session.reset` 或 `lobby.returned` 后的大厅复位 |
| `Lobby_Return` | `lobby.returned` |

长按进度不设每帧 Trigger，使用 2.4 的 `localHold.progress01` 驱动环形/手柄等连续表现。重复的快照或事件不得重复播放完成类 Trigger。

### 2.8 禁用原因与取消原因

**禁用原因 `disabledReasons`（字段值为以下之一）**：

| 值 | 含义 |
| --- | --- |
| `none` | 可用 |
| `wrong_phase` | 当前阶段不允许 |
| `not_in_room` | 尚未进入房间 |
| `not_in_meeting` | 尚未进入/不在汇合区或当前不在换装流程 |
| `not_leader` | 仅领队可操作 |
| `role_not_applicable` | 当前身份不使用该操作（例如领队点准备） |
| `not_owner` | 不是该隔间/门的归属玩家 |
| `not_enough_players` | 在线房间少于 2 人 |
| `room_full` | 房间已满 |
| `game_already_started` | 已开始，不能再加入 |
| `connection_pending` | 连接或请求处理中 |
| `stall_locked` | 初始隔间门尚未解锁 |
| `mirror_occupied` | 镜子正被其他成员使用 |
| `color_already_confirmed` | 本轮外观已确认，不能再次选色 |
| `already_outfit_ready` | 已完成长按准备 |
| `color_not_confirmed` | 尚未确认外观，不能长按准备 |
| `members_not_ready` | 存在未满足准备条件的成员 |
| `map_door_locked` | 地图门未解锁 |
| `map_not_selected` | 尚未选择地图 |
| `map_picker_closed` | 地图选择界面未打开 |
| `invalid_map_choice` | 选择不在允许的地图/随机项中 |
| `map_unavailable` | 所选地图不可用或加载条件不满足 |
| `no_active_mirror` | 没有属于本机的活动镜位 |
| `no_active_hold` | 没有可结算/取消的当前长按 |
| `hold_in_progress` | 已有长按或互斥操作正在进行 |
| `departure_in_progress` | 已进入离场 |
| `out_of_range` | 超出交互范围 |
| `target_lost` | 目标丢失或不再对准 |

新增原因必须走 v2，不得用界面文案充当原因字段。

**长按取消原因 `holdCancelReasons`**：`released`、`out_of_range`、`target_lost`、`phase_changed`、`leader_changed`、`occupant_left`、`session_ended`、`round_reset`、`superseded`、`timeout`、`rejected`。

### 2.9 地图列表与解析

| `mapId` | 现有实现锚点 | 大厅入口 |
| --- | --- | --- |
| `palace` | `Assets/Scenes/Palace.unity`，现有显示名 `Buckingham Palace` | 保留 |
| `prison` | `Assets/Scenes/Prison.unity`，现有显示名 `prison` | 保留 |
| `space` | `Assets/Scenes/SpaceMapV2Prototype.unity` | 新增；需进入构建列表与地图目录 |

- 大厅固定地图恰好 3 张，次序为 `palace`、`prison`、`space`；UI 文案允许中英文对应（白金汉宫 / Buckingham Palace，监狱 / Prison，太空 / Space），但 ID 和顺序冻结。
- 随机选择 `mapChoice="random"` 由服务器在 3 张中即时解析，`selectedMapId` 存具体结果；解析后不得在加载时重新随机。
- 不能从大厅进入：Playground、MapLayoutPrototype、Map1、Map2、Map3、Gallery。它们从 `MapCatalog.asset`、大厅选项与入口移除；场景、`Assets/Art`、地图模型、规则和直接测试保留。不得删除这些资源。
- 不改变三张地图的各自玩法；Space 的联机/规则接入按差距清单另行补齐。

### 2.10 场景定位组件（dsh 提供，GLM 只摆放和绑定）

GLM 在最终视觉 Prefab/场景中只添加以下 dsh 所属组件，并填写冻结值；不得改写组件行为：

| 组件 | 冻结字段 | 用途 |
| --- | --- | --- |
| `LobbyInteractionPoint` | `interactionId`（string）、`instanceIndex`（int，默认 -1）、`choiceId`（string，默认为空） | 把视觉对象/UI 按钮绑定到第 3 节交互 ID；实例槽位 0–3，地图选项用 `choiceId` |
| `LobbySpawnPoint` | `slot`（0–3） | 四个初始隔间的出生位置与朝向 |
| `LobbyMeetingZone` | 无（Trigger Collider） | 汇合区触发区域 |

- `lobby.mirror` 和其上的长按准备共用每个镜子的一个物理交互目标；长按逻辑 ID 为 `lobby.mirror.hold_ready`，不要求另建碰撞体，由 dsh 依据状态和按键时长派发。
- `lobby.map_door.handle` 是左侧把手的轻点目标；`lobby.map_door.hold_open` 是地图门开门的长按目标。二者必须有可区分的交互目标。
- 创建房间、加入房间、准备、开始、选色确认/取消、地图选项、单人离线入口等 UI 都由对应的 `LobbyInteractionPoint` 绑定；不得只靠对象名字符串匹配。
- 用户界面布局、大小、模型、材质、碰撞体几何由 GLM 决定；交互 ID、字段和 state 解释固定。

## 3. 交互点清单

主清单按目标流程顺序排列；“不可用”列中的值是 `disabledReasons` 中的字段值。世界交互均要求对准目标且在范围内。

| # | 交互点 | 交互 ID | 实例/入口 | 触发 | 可用阶段与前置 | 成功结果 | 不可用原因（主要） |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 马桶轻量交互 | `lobby.toilet.light` | 4 个初始隔间，`instanceIndex=slot`；`entry` 用本地入口隔间，`waiting` 用本机成员槽位 | E 轻点 | `entry` 或 `waiting`；无进行中的长按 | 打开本机房间入口/状态界面；不坐下、不入厕、不占马桶、不改需求。隔间门在该阶段锁住是正常状态，不阻止本交互 | `wrong_phase`、`not_owner`、`hold_in_progress`、`target_lost`、`out_of_range` |
| 2 | 创建房间 | `lobby.room.create` | 入口界面按钮 | UI 点击 | `entry`，未在房间、非连接中 | 走现有创建房间路径（含既有 LAN/远程能力） | `wrong_phase`、`connection_pending` |
| 3 | 加入房间 | `lobby.room.join` | 入口/加入界面按钮 | UI 点击/提交 | `entry`，未在房间、输入/列表选择有效 | 走现有加入路径；成功后进入 `waiting` | `wrong_phase`、`connection_pending`、`room_full`、`game_already_started` |
| 4 | 准备/取消准备 | `lobby.room.ready_toggle` | 房间界面按钮 | UI 点击 | `waiting`，本机是非领队 | 将 `roomReady` 取反；领队不能使用此操作 | `wrong_phase`、`role_not_applicable`、`not_in_room` |
| 5 | 开始游戏 | `lobby.room.start` | 房间界面按钮（领队） | UI 点击 | `waiting`，本机是领队，在线 2–4 人，所有非领队 `roomReady` | `waiting → meeting`，解锁有人的隔间门，进入汇合流程 | `not_leader`、`not_enough_players`、`members_not_ready`、`wrong_phase`、`connection_pending` |
| 6 | 隔间门 | `lobby.stall_door` | 4 个初始隔间，`instanceIndex=slot` | E 轻点 | `meeting`、`map_door_unlocked`、`map_selected`，本机是该隔间成员，门已解锁 | 开/关自己的隔间门；共享 `open` | `stall_locked`、`wrong_phase`、`not_owner`、`hold_in_progress`、`target_lost`、`out_of_range`、`departure_in_progress` |
| 7 | 四面镜子（选色入口） | `lobby.mirror` | `instanceIndex=0..3` | E 轻点 | `meeting`，本机未 `colorConfirmed`/`outfitReady`，镜子空闲，本机在汇合区 | 占用该镜位进入 `selecting`，打开现有外观面板；取消释放 | `wrong_phase`、`not_in_meeting`、`mirror_occupied`、`color_already_confirmed`、`already_outfit_ready`、`hold_in_progress`、`target_lost`、`out_of_range` |
| 8 | 选色确认 | `lobby.mirror.confirm_color` | 换装面板确认按钮 | UI 点击 | 本机有活动镜位且正在 `selecting`；当前选择有效 | 保存并同步体型与颜色，`colorConfirmed=true`，本轮锁定外观；关闭面板并释放镜位 | `wrong_phase`、`no_active_mirror`、`hold_in_progress` |
| 9 | 长按准备 | `lobby.mirror.hold_ready` | 任意空闲镜子的长按；`instanceIndex=0..3`；复用第 7 项镜子的物理交互目标，不另建交互点 | 长按 E（默认 1000 ms） | `meeting`，本机 `colorConfirmed` 且未 `outfitReady`，镜位空闲，在汇合区，对准镜子且在范围内 | 占用镜位进入 `holding_ready`，完成后 `outfitReady=true`、释放镜位；全员完成时解锁地图门 | `color_not_confirmed`、`already_outfit_ready`、`wrong_phase`、`not_in_meeting`、`mirror_occupied`、`hold_in_progress`、`target_lost`、`out_of_range` |
| 10 | 左侧门把手 | `lobby.map_door.handle` | 地图门左侧把手（1 个） | E 轻点 | `map_door_unlocked` 或 `map_selected`，本机是领队，无进行中的地图门长按 | 打开/关闭本机地图选择界面；广播把手动画 | `not_leader`、`wrong_phase`、`map_door_locked`、`departure_in_progress`、`hold_in_progress`、`target_lost`、`out_of_range` |
| 11 | 地图选择 | `lobby.map.choose` | 地图界面选项，`choiceId=palace|prison|space|random` | UI 点击 | `map_door_unlocked` 或 `map_selected`，本机是领队，选择界面已打开，选项有效 | 服务器解析随机、保存 `mapChoice` 和具体 `selectedMapId`，进入 `map_selected`；门保持解锁关闭 | `not_leader`、`wrong_phase`、`map_picker_closed`、`invalid_map_choice`、`map_unavailable` |
| 12 | 长按开门 | `lobby.map_door.hold_open` | 地图门门扇/开门交互目标（1 个） | 长按 E（默认 1000 ms） | `map_selected`，本机是领队，地图门解锁，`selectedMapId` 有效，在线 ≥ 2 或离线 1 | 触发 `map_open` 长按；完成后进入 `departing`，播放开门并开始全员离场握手 | `not_leader`、`map_door_locked`、`map_not_selected`、`members_not_ready`、`not_enough_players`、`wrong_phase`、`departure_in_progress`、`hold_in_progress`、`target_lost`、`out_of_range` |

补充的生命周期交互（不属于上面的 12 项主清单，但必须保留或用于闭环）：

- `lobby.solo.start`：入口界面的“单人离线测试”，`entry` 阶段，角色不属于任何在线房间；成功直接进入离线 `meeting` 并解锁隔间门，人数视为 1。
- `lobby.mirror.cancel`：换装面板取消，`selecting` 时可用；恢复已确认外观、释放镜位、`colorConfirmed` 不变。
- `lobby.room.leave`：离开房间/大厅；非 `departing` 时可用，清空本机成员与镜位占用，返回 `entry`。现有退出按钮和暂停/返回功能不得丢失。
- `lobby.map.close`：关闭地图选择界面；也接受再次轻点把手作为关闭。已选地图保留。

## 4. 文件所有权与合并规则

### 4.1 所有权清单

所有权以本次大厅流程为范围；范围外已有系统不动。

| 所有者 | 路径 | 说明 |
| --- | --- | --- |
| **dsh 独占** | `docs/contracts/**`、`docs/design/lobby-flow*.md` | 本契约、机器快照、差距/计划、实现记录；GLM 不改 |
| **dsh 独占** | `Assets/Core/Lobby/**` | 纯状态/规则、准备门、长按/选图规则 |
| **dsh 独占** | `Assets/Modules/Lobby/**`（除新增 `Presentation/**`） | 现有 Lobby 逻辑、房间连接入口、状态机、输入适配、UI 绑定；GLM 不得修改 |
| **dsh 独占** | `Assets/Modules/Lobby/Flow/**`（新增） | `LobbyFlowController`、`LobbyInteractionPoint`、`LobbySpawnPoint`、`LobbyMeetingZone`、快照/事件桥接 |
| **dsh 独占** | `Assets/Modules/Session/**` | `Session`、`LobbyRoom` 的权威状态、RPC、成员/领队、加载握手 |
| **dsh 独占** | `Assets/Modules/GameFlow/Match.cs`（仅大厅加载/回房衔接） | 不重构无关对局规则 |
| **dsh 独占** | `Assets/Maps/DressingRoom/**` | 现有镜子和大厅门交互逻辑；GLM 只替换其视觉 Prefab，不改脚本 |
| **dsh 独占** | `Assets/Player/OutfitCatalog.asset` | 颜色/体型展示数据；颜色 ID 冻结，GLM 只读 |
| **dsh 独占** | `Assets/Map/MapCatalog.cs`、`Assets/Resources/MapCatalog.asset`、`Assets/Map/Rules/Space.asset`（如新增） | 三图入口、Space 目录/规则接线；其他地图规则资源保留 |
| **dsh 独占** | `Assets/Tests/**` | 测试；GLM 不得修改测试来迁就视觉结论 |
| **dsh 独占** | `Assets/Prefabs/Network/**`、`Assets/Prefabs/Lobby/Flow/**`（新增） | 网络 Prefab、占位 rig、逻辑根；GLM 只引用 |
| **GLM 独占** | `Assets/Art/Lobby/**`（新增） | 大厅模型、材质、贴图、图标 |
| **GLM 独占** | `Assets/Animations/Lobby/**`（新增） | Animator Controller、动画片段；必须包含 2.7 的 Trigger |
| **GLM 独占** | `Assets/Prefabs/Lobby/Visuals/**`（新增） | 最终视觉 Prefab；只能带 `LobbyInteractionPoint`、`LobbySpawnPoint`、`LobbyMeetingZone` 等冻结组件 |
| **GLM 独占** | `Assets/Modules/Lobby/Presentation/**`（新增，可选） | 只读表现脚本：只监听 dsh 事件/读取快照并驱动本机表现；不得写入权威状态或复制规则 |
| **GLM 独占** | `Assets/Editor/LobbyVisualBuilder.cs`（新增，可选） | 只生成大厅视觉资源；不得重写其他地图或玩家系统 |
| **共享** | `Assets/Scenes/DressingRoom.unity` | GLM 拥有布局/美术；dsh 拥有流程组件、锚点和网络接线；同一时间只允许一个所有者施工 |
| **共享** | `Assets/UI/Lobby/**`（含 `LobbyCanvas.prefab`） | GLM 拥有布局/视觉；dsh 拥有序列化逻辑引用和交互点绑定；不得覆盖对方的字段 |
| **共享** | `Assets/Prefabs/Characters/Player.prefab`、`DressingRoomPlayer.prefab` | 公共 Player 契约；涉及大厅联网玩家表示时先通知公共 Player 负责人，单独提交 |
| **共享** | `Assets/Editor/LobbyFlowBuilder.cs`、`Assets/Editor/DressingRoomSceneBuilder.cs`、`Assets/Editor/ToiletLobbySetup.cs` | 会重建或改写场景的旧工具；GLM 视觉阶段不得重跑，改动只能单方施工并在 PR 说明 |
| **共享** | `ProjectSettings/EditorBuildSettings.asset` | 加入 Space 与临时占位场景等构建配置；dsh 主责，GLM 不自行改 |
| **仅人类/治理** | `GLOSSARY.md` | 本次不改；新增语义走 Proposed Change 并经人类批准 |
| **不在本契约** | `Assets/Art/Palace/**` 等 Palace 美术改动、其他地图美术/玩法 | 当前工作区已有未提交 Palace 改动，不得混入、覆盖或重置 |

> 本次契约任务基线上已经有与本任务无关的未提交 Palace 美术文件；任何 dsh/GLM 实现分支都不得把这些文件带进契约或视觉提交。

### 4.2 共享代码定义与冻结规则

- 对本契约，“共享代码”指 `Assets/Core/**`、`Assets/Modules/**`、`Assets/Modules/Session/**`、`Assets/Modules/GameFlow/**`、`Assets/Map/**`、`Assets/Tests/**`、`Assets/Editor/**` 以及 `Assets/Scenes/DressingRoom.unity`、`Assets/UI/Lobby/**`、公共 Player/Network Prefab、`ProjectSettings/**`。GLM 在冻结前不得写这些文件；冻结后只能在 4.1 的 GLM 独占目录或按共享规则工作。
- GLM 不得新增或修改房间规则、事件名、状态枚举、字段、交互 ID、禁用原因或地图列表；需要新增时先向 dsh 提契约变更，由 dsh 发布 v2。
- dsh 不得改 GLM 独占的模型、材质、动画、视觉 Prefab；共享场景只做逻辑组件和锚点接线，不做视觉美化。
- 双方不得在 `Assets/Modules/Lobby/Presentation/**` 与 `Assets/Modules/Lobby/Flow/**` 之间复制状态规则；表现层只读。

### 4.3 合并规则

1. **先视觉、后逻辑、再视觉收口**：GLM 先按冻结 ID 出视觉 Prefab/场景；dsh 再接入逻辑组件和锚点；GLM 最后做不改变接口的视觉收口。同一共享文件同一时间只允许一个写入者，写入前先 fetch/rebase 并通知另一方。
2. 不手工编辑或合并 Unity YAML。场景、Prefab、材质、Animator 必须通过 Unity Editor/API 修改；发生冲突由该文件当前所有者用 Unity 重新应用，禁止整文件 `ours/theirs` 覆盖。
3. 不运行会覆盖视觉成果的旧生成器（`LobbyFlowBuilder`、`DressingRoomSceneBuilder`、`ToiletLobbySetup`）来处理共享场景；必须运行时先由该文件所有者确认并单独提交。新流程以 Prefab 和锚点为主，避免重新生成整场景。
4. 逻辑 PR 与视觉 PR 分开；共享文件改动在 PR 说明里列出上一次写入者和本次字段。不得把 Palace 等无关未提交改动混入。
5. 契约 v1 生效后，若任何 ID/字段/事件/触发名变更，必须未合并任何依赖旧接口的共享代码，先发布 v2 并双方确认；禁止“一边改、一边按旧名对接”。
6. 任何进入 `dev`/`main` 的改动都遵守 `docs/CONTRIBUTING.md` 的 Semantic Diff 与 Review；本次 Proposed Change 在人类批准前不得以“已批准”记录。

## 5. 占位实现计划（GLM 资源到位前）

目标：逻辑、联机和地图切换现在就能完整运行和测试，但**不把占位外观伪装成最终美术**，也不阻塞 GLM 的视觉工作。

1. **新增 dsh 独占的占位场景**：`Assets/Scenes/LobbyFlowPlaceholder.unity`（临时开发和测试场景），以及 `Assets/Prefabs/Lobby/Flow/LobbyFlowRoot.prefab`、`Assets/Prefabs/Lobby/Flow/Placeholder/`。旧 `DressingRoom.unity` 与旧的正常功能在替换前保持可用，避免在 GLM 视觉施工前先破坏现有流程。占位场景在最终交付前不进入正式 Build Settings 首场景；实现阶段可以在开发构建中临时设为入口，并在 PR 中明确说明和可回滚。
2. **占位几何**：用简单 Primitive 搭 4 个初始隔间（含门、轻量马桶交互、出生点）、汇合区、4 面镜位、地图门和左把手、地图门长按区。每个对象都通过冻结的 `LobbyInteractionPoint`/`LobbySpawnPoint`/`LobbyMeetingZone` 绑定，不使用特殊对象名查找。
3. **占位界面**：最小 UGUI/世界空间面板，提供单人离线、创建/加入、房间代码与成员槽、准备/取消、开始、选色确认/取消、地图选择（三图 + 随机）和明确禁用原因文字。连接仍调用现有 `Session`/`LobbyRoom`/Relay/课程服务器/局域网路径，不造旁路。
4. **复用现有规则与资源**：继续使用 `OutfitSelection`、`OutfitCatalog`（4 色）、`LocalProfile`、现有镜前手势、`MapCatalog`、`Match` 加载流程和现有的领队/房间网络实现；占位不新建第二套规则。
5. **占位长按**：默认 1000 ms 的可视进度条/环和取消提示；测试可临时缩短但至少保留一个真实 1000 ms 用例。所有占位长按仍由服务器计时与校验。
6. **占位联机**：先用离线 + 单进程 Host 验证，再接入两客户端 Host/Client 和三进程专用服务器；在线大厅要有成员可见的实际玩家表示（先用现有玩家外观/简单表示），不得以本机 UI 代替远端成员。若远程玩家大厅表示需要改动公共 Player Prefab，按共享规则单列。
7. **视觉替换**：GLM 的最终视觉 Prefab 只需实现相同 ID、组件和 Animator Trigger，替换占位 rig 的场景引用；dsh 不重写逻辑。最终场景切换完成后，删除或移出正式构建的占位场景/Prefab，并保留测试所需的最小 fixture。
8. **不破坏旧功能**：旧 `DressingRoom` 流程、现有地图加载/回房、外观持久化、LAN/Relay/服务器连接、其他地图玩法和测试在替换完成前保持可运行；每阶段只替换一段，最后一次性切入口并做回归。

占位计划的完成判据：在没有 GLM 新美术的情况下，离线单人和在线 2 人可从初始隔间一路走到三张地图（包括 Space 加载），所有拒绝原因、长按、门锁、镜位、复位和重复触发用例可重复通过；替换 GLM 视觉后接口与行为不变。

## 6. 测试计划

本次交付不执行 Unity 测试。以下为后续实现必须满足的计划与验收判据；不得把旧的水面大厅/冲水确认测试直接当作新流程通过。

### 6.1 测试层次

| 层 | 内容 | 主要方式 |
| --- | --- | --- |
| L1 规则单测（EditMode） | 阶段转换、2–4 人、领队、两道准备、镜位、长按、地图列表、复位 | 纯 C#/测试替身，不依赖场景 |
| L2 场景流程（PlayMode） | 占位/最终场景里的真实组件、E 输入和 UI，离线全流程 | 加载场景，虚拟输入/真实交互路径；不直接改权威字段冒充 |
| L3 单进程 Host | 房间状态、事件、镜位、门锁、拒绝原因 | Host 客户端 + 脚本调用的真实 RPC 入口 |
| L4 双客户端/三进程 | Host/Client 与专用服务器同步、领队、离场握手 | 沿用项目现有两个/三个进程探针，扩展大厅步骤 |
| L5 人工 | 2–4 人真实键鼠、焦点/范围长按、视觉表现与手感 | MPPM/两台设备；自动化通过不代表人工验收 |

### 6.2 必测矩阵

| ID | 类别 | 场景 | 通过判据 |
| --- | --- | --- | --- |
| T-01 | 2–4 人 | 在线 1/2/3/4/5 人 | 1 人不可开始（`not_enough_players`）；2 人非领队未准备不可开始；2 人非领队准备可开始；3 人任一人未准备不可开始；4 人全非领队准备可开始；第 5 人加入被拒绝（`room_full`） |
| T-02 | 准备与未准备提示 | 领队点击开始时有人未准备 | 不转换阶段；`disabledReasons["lobby.room.start"]="members_not_ready"`；提示列出/说明仍缺谁或数量；准备后提示消失；领队无需 `roomReady` |
| T-03 | 房主权限 | 非领队请求开始、选图、开门 | 服务器拒绝且原因分别为 `not_leader`；不能伪造角色或客户端绑定；专用服务器领队为首位成员 |
| T-04 | 领队继任 | 领队在 `waiting`、`meeting`、`map_selected` 离开 | 下一成员接任；`waiting` 新领队可开始；`meeting` 接任者可完成自己的准备；`map_selected` 已选图保留且新领队可开门；会话不悬挂 |
| T-05 | 单人离线 | 从 `entry` 选择单人离线 | 不建网络房间；进入 `meeting`，人数按 1 处理；走完选色→长按准备→把手选图→长按开门；三张图均可进入；回房到 `entry`；不能被加入/不能创建在线房间 |
| T-06 | 初始隔间与门 | `entry`/`waiting`/`meeting` | 开始前打不开自己的隔间门；开始瞬间有人的隔间门统一解锁且保持关闭；玩家开门后两端一致；空隔间/别人的门不可用；回房/复位后关闭并锁住 |
| T-07 | 镜位占用 | 两人同时选同一镜 / 占用者离开 | 只有一人成功占用；另一人 `mirror_occupied`；确认/取消/离开/断线/复位都释放；四个镜子互不串扰；远端看到占用与颜色 |
| T-08 | 选色确认与外观 | 四种颜色、三种体型、取消与确认 | 取消恢复原外观且不改变 `colorConfirmed`；确认后本地与其他端显示一致并广播一次；确认后不能再次改色；取消/关闭面板不误同步；保存外观在回房后仍在 |
| T-09 | 长按准备 | 长按前未确认 / 正常 / 松键 / 离开范围 / 超时 | 未确认时 `color_not_confirmed`；进度从 0 到 1 仅表现；松键/离开范围/失焦/阶段变化立即取消且无部分进度；不足时长完成被拒绝；完成只结算一次；超时清扫后镜位释放；重试必须重新长按 |
| T-10 | 第二道准备门槛 | 领队先完成、普通成员最后完成 | 任一成员未完成时地图门锁住；**领队也必须完成**；全部完成地图门解锁；地图门解锁不代替领队选图；选图前不能开门 |
| T-11 | 门把手与地图选择 | 领队/非领队点击把手、打开/关闭、选图/改选 | 只有领队能打开选择界面；非领队 `not_leader`；关闭后未选不改状态；可选仅有 `palace/prison/space/random`；选图后 `map_selected`；改选更新且门不解锁/不加载；随机结果解析一次并保存具体 `selectedMapId` |
| T-12 | 长按开门与离场 | 未选图、非领队、松键、正常完成、重复请求 | 未选图 `map_not_selected`；非领队 `not_leader`；松键取消；完成后 `departing`，只触发一次 `lobby.map_door.opening`/`departure`；所有客户端确认后才加载；旧 `holdId`/重复完成无效；离场期间所有交互禁用 |
| T-13 | 地图列表边界 | 目录与 UI 枚举 | `maps.Count==3` 且 ID 次序为 `palace/prison/space`；UI 恰好三图 + 随机；不再出现 Playground、MapLayoutPrototype、Map1、Map2、Map3、Gallery；`palace`、`prison`、`space` 均可从大厅进入；Space 在 Build Settings 中且实际加载/回房 |
| T-14 | 旧地图只删接口 | 资源清单与直接加载 | 被移除的六张地图场景、模型、规则仍在仓库且（若有直接测试）可打开；删除的只是大厅选择/目录入口，不是资源文件；其他系统引用未被级联删除 |
| T-15 | 防重复触发 | 快速双击开始/准备/确认、重复选图、重复长按开始/完成/取消、重复开门 | 每个 `requestId` 最多一次效果；重复选同一地图不增加修订号/事件；重复完成/取消使用旧 `holdId` 无效；阶段/门/镜位/事件次数都只变化一次 |
| T-16 | 防状态不同步 | 丢弃事件、乱序事件、重连/新快照、旧快照 | `revision` 和 `sequence` 丢弃旧事件；全量快照始终收敛；迟到加入者看到正确阶段、门锁和占用；客户端不能凭本地状态越权；被拒绝的本地预测（长按）回到权威状态 |
| T-17 | 防死锁：人数回落 | `meeting`/`map_door_unlocked`/`map_selected` 时成员离开 | 在线降到 1 人自动复位到 `waiting`，剩余成员回到初始隔间、门关闭锁住、镜位/准备/地图清空；新成员加入后可重新走通；`departing` 中按现有离场握手处理并超时复位 |
| T-18 | 防死锁：占位与指针 | 占用镜者断线、长按者断线/失焦、领队离开地图门长按、地图门选择改选 | 镜位和长按被取消/清扫；地图门保持 `map_selected`/解锁或随阶段复位；不出现永远无法准备、永远占镜或无法再开门的房间；领队继任后仍可完成 |
| T-19 | 防死锁：离场超时 | 模拟客户端不确认离场/加载失败 | 超时后回到 `waiting`（离线回 `entry`）并给出原因；门、镜位、准备和选择重置；不加载半途地图，不阻塞重试 |
| T-20 | 回房与复位 | 在线对局结束、离线对局结束、离开房间 | 在线保留房间和成员，`phase=waiting`，瞬时状态清零，可再来一局；离线回 `entry`；离开后本地无残留占用/长按/锁定交互；已保存外观仍保留 |
| T-21 | 保留下来的功能 | LAN、Relay/服务器房间号、现有地图加载与回房、外观手势 | 原有连接路径仍可用；从大厅进入三张图的加载流程成功；地图结束后状态正确；非大厅系统的现有测试不被破坏 |
| T-22 | 动画与表现契约 | Trigger 监听与重复快照 | 2.7 每个 Trigger 只在确认状态变化时触发一次；初始快照/重复快照不播放过渡 Trigger；缺少某个 Trigger 不阻塞逻辑；四镜位、隔间门、地图门的视觉状态与快照一致 |

### 6.3 自动化与人工验收门槛

- L1：新增规则测试覆盖 T-01/T-02/T-03/T-04/T-09/T-10/T-11/T-12/T-13/T-17/T-18/T-20；旧 `LobbyRulesTests` 中仍成立的 2–4 与领队规则保留。
- L2：占位场景至少跑通离线 T-05、T-06 至 T-12 的完整流程、T-20；使用真实 E/UI 路径，不以直接设置权威字段代替交互；保留现有场景测试作为非回归。
- L3/L4：两客户端覆盖 Host/Client 的开始、镜位、长按、选图、离场、领队离开和人数回落；专用服务器覆盖领队为首位成员、无网络房主和至少一次三图加载检查。四真人、跨设备和真实高延迟手测单列，不能用单进程测试替代。
- 每次验收记录 Commit、场景/Prefab、版本号、执行层级和日志；`跳过/未执行`不得写成通过。本计划中的测试在代码实现前全部视为未执行。

## 7. 快照版本与冻结声明

- **快照版本：`LOBBY-FLOW-CONTRACT@1.0.0`，2026-12-16 冻结。**
- 本快照冻结：第 1 节阶段、转换和复位；第 2 节 JSON 值、字段、事件、Trigger、禁用/取消原因、三张地图；第 3 节 12 项主交互 + 补充生命周期交互；第 4 节所有权和共享规则。
- 本快照不冻结：UI 布局、动画时长/曲线、美术风格、碰撞体尺寸、长按外的地图玩法数值；这些由 GLM/各系统实现决定，但不得改变接口和状态判定。
- 长按默认 1000 ms 是首版配置默认值；在不改变字段、事件和状态判定、且经协调测试的前提下可以统一调参，不因此自动升级契约版本；若需要不同交互使用不同字段/事件结构，则属于接口变更。
- **契约冻结前 GLM 不得写共享代码。** 冻结后 GLM 只能按本快照在独占视觉目录内工作并复用冻结组件；不得改动 `Assets/Core/**`、`Assets/Modules/**` 的逻辑、Session/权威状态、测试或契约。
- 任何 ID、枚举、字段、事件、Trigger、阶段转换或地图列表变更，必须先出 v2 并在双方确认后重新冻结；不得在本快照下默默扩展。
- 新流程的语义变化（Lobby、DressingRoom、MapSelection、Input/Network 的新规则）已列入 Proposed Change，须由人类批准后同步 Glossary；本文件不是语义批准记录。
