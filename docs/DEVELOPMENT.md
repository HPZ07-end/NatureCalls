# macOS / Windows 协作开发

两种系统使用同一份 Unity 项目和同一个 Editor 补丁版本 **6000.3.26f1**。不要另建 Windows 版或 Mac 版工程，也不要提交各自生成的 Library。

## 哪些内容共用，哪些属于本机

| 内容 | Git 中的处理 | 平台说明 |
| --- | --- | --- |
| `Assets/`、场景、C#、`.asmdef`、`.meta` | 一起提交 | 共用；资源 GUID 不能按机器重新生成 |
| `Packages/manifest.json`、`packages-lock.json` | 提交 | 共用；由 Unity 解析包，锁文件中的内置包不是 Mac 专属 |
| `ProjectSettings/` | 提交 | 共用；文件内同时含 Windows/macOS/其他平台字段是正常现象，不要删掉队友平台的配置 |
| `scripts/` | 提交 | Python 3.10+ 标准库；macOS 用 `python3`，Windows 用 `py -3` |
| `.gitattributes`、`.editorconfig`、`.gitignore` | 提交 | 共用 LF、忽略规则和格式约定 |
| `.vscode/extensions.json` | 提交 | 只推荐扩展 ID；每位开发者安装适合本机系统/架构的扩展 |
| Editor、Hub、Python、Git 的安装 | 不提交 | 各自安装；ARM64 Mac 和 x64 Windows 可使用相同版本的不同架构 Editor |
| `UNITY_EDITOR`、External Script Editor 设置 | 不提交个人值 | 各机不同；脚本自动探测各平台的标准路径，只有自定义安装才需设置环境变量 |
| `Library/`、`Temp/`、`Logs/`、`UserSettings/`、`Obj/` | 忽略 | 本机缓存、窗口布局、当前平台等状态，由 Unity 自行生成 |
| `Build/`、`Builds/`、`Artifacts/` | 忽略 | 平台构建产物、测试 XML 和日志；需要共享时单独作为 CI artifact/发布包提供 |
| `.csproj`、`.sln`、个人 `.vscode/settings.json` | 忽略 | Unity/VS Code 在本机生成，不复制 Mac 的绝对路径给 Windows |
| Unity 登录、许可、GitHub 凭证 | 不提交 | 每人独立完成登录和授权 |
| `docs/history/C3.pdf`、`docs/history/C3.md` | 提交 | 历史资料；语义以 Glossary 为准；PDF 约 162 KB，普通 Git 足够，无需 LFS |

当前 macOS 专属部分只有 Homebrew 安装示例、Mac Editor 探测路径、`build-macos` 的 ARM64 `.app` 构建，以及本次 Mac 的验收记录。Mac 架构设置只在 `BuildMac` 调用期间临时生效，结束后恢复；`UNITY_STANDALONE_OSX` 条件编译隔离该段 API。没有把 `/Users/...` 路径写入资源、项目配置或工作区设置。

Unity 会在 `.meta`/`.asset`/`.unity`/`.prefab`/`.mat` 的空值后生成空格。保留原始序列化，Git 仅对这些序列化文件放宽行尾空格检查；源码和文档仍检查空白错误。不要让编辑器自动整理 Unity YAML 造成无关差异。

## Windows 队友首次加入

1. 安装 Git for Windows、Git LFS、Python 3.10+、Unity Hub 和 VS Code。每人自行登录 Unity 并激活适用许可；GitHub CLI 只在需要命令行管理 GitHub 时安装。
2. 在 Hub 安装 **6000.3.26f1**，常见 Intel/AMD Windows 电脑选择 x64 Editor。不要因为是 Windows 就使用别的 Unity 补丁版本，也无需装 Mac IL2CPP、Xcode 或 Homebrew。
3. 用 PowerShell 克隆开发分支。建议使用较短的普通本地目录，减少路径长度和同步软件干扰：

```powershell
git clone --branch dev https://github.com/HPZ07-end/NatureCalls.git
cd NatureCalls
git lfs install --local
git lfs pull
py -3 --version
py -3 scripts/unity.py detect
```

4. Hub → Projects → Add project from disk，选择包含 `Assets`、`Packages`、`ProjectSettings` 的仓库根目录。等待首次导入结束。不要选择 `Assets` 子目录，也不要使用另一个模板重新创建工程。
5. 在 VS Code 安装项目推荐扩展；Unity → Edit → Preferences → External Tools，选择 Visual Studio Code，然后 Regenerate project files。
6. 确认位于 `dev`（或自己的功能分支）后打开 `Assets/Scenes/DressingRoom.unity`（完整流程）或 `Assets/Scenes/Playground.unity`（只测地图）。菜单 `NatureCalls/Validate` 检查配置；Window → General → Test Runner 中分别运行 EditMode 和 PlayMode。DressingRoom 是首个构建场景，Smoke/Sandbox 保留。操作及两端联机见 [PLAYGROUND](PLAYGROUND.md)。
7. 保存并关闭这个项目的 Unity GUI 后，可在 PowerShell 自动化验证：

```powershell
py -3 scripts/unity.py validate
py -3 scripts/unity.py test-editmode
py -3 scripts/unity.py test-playmode
py -3 scripts/check.py --require-generated
py -3 -m unittest discover -s scripts/tests -v
```

如果 `detect` 找不到自定义目录中的 Editor，设置当前终端的环境变量，指向 `Unity.exe`：

```powershell
$env:UNITY_EDITOR = 'D:\Unity\6000.3.26f1\Editor\Unity.exe'
py -3 scripts/unity.py detect
```

不要把这个示例路径直接提交到共享配置；以自己实际安装位置为准。环境变量指向的 Editor 也必须通过版本校验。

## 构建与验证边界

- macOS：`python3 scripts/unity.py build-macos` 构建 ARM64 Development `.app`，适合本机 Apple Silicon 验证；不是 Windows 可执行文件。在 `dev`/`main` 的干净工作区上打包后会自动部署课程服务器，见下文「打包后自动部署」。
- Windows：在 Unity File → Build Profiles 中选择/添加 Windows 平台，选择 x86_64，确认 Scene List 首项为 `Assets/Scenes/DressingRoom.unity`、其后为地图 `Assets/Scenes/Playground.unity`，构建到 `Builds/Windows/`。缺少平台支持时通过 Hub 添加。当前没有自动化 Windows 构建命令，不要求 Windows 队友运行 `build-macos`。
- 现有 EditMode/PlayMode 覆盖设置、资源、角色、镜头及 Host 生命周期；双进程验证与平台验收边界见 [TESTING](TESTING.md)。不能把本机直连成功写成 Relay 或 Windows 已通过。
- GitHub Actions 在 Linux、macOS、Windows 上只运行仓库检查与 Python 脚本测试。绿色 CI 不等于三个系统上的 Unity 都已通过；Windows 的 Unity 导入、运行测试和 `.exe` 构建仍需 Windows 队友实测并记录。
- 同一份工程不能同时由 Unity GUI 和 batchmode 打开。脚本会拒绝已占用的项目；不要为了运行脚本删锁或强行结束队友/自己的编辑器。Unity 异常退出（编译失败、构建后台崩溃）会留下 `Temp/UnityLockfile`：脚本发现它时检查本工程是否有 Unity 进程、是否有进程打开该文件，都没有才判定为残留并清理，追加记录到 `Artifacts/stale-lock.txt`；否则照旧报错停止。

## 日常协作

统一遵循 [CONTRIBUTING](CONTRIBUTING.md)；实现约束见 [IMPLEMENTATION](IMPLEMENTATION.md)，完整验证与日志说明见 [TESTING](TESTING.md)。

语义以 [GLOSSARY](../GLOSSARY.md) 为唯一权威。[C3](history/C3.md) 保留为历史设计转录，不把其中未纳入基线的机制视为开发承诺。

## Mac 安装补充

先检查已有软件，缺失时可用 Homebrew 安装 `git git-lfs gh python`，应用使用 `unity-hub visual-studio-code` cask。不要在 Windows 安装 Homebrew。VS Code 推荐 C#、C# Dev Kit、Unity 三个扩展，ID 见 `.vscode/extensions.json`；每人本机安装并生成工程文件。

Hub 中安装锁定的 Editor，优先 GUI；旧 Hub headless CLI 已弃用，工程自动化直接调用 Editor。基础 Mac Mono 构建不要求先装所有平台模块，IL2CPP/Xcode 在确需该构建链时安装。许可、账号和管理员授权由本人完成。

## 阅读代码与 IDE

用 VS Code 的 File → Open Folder 打开整个仓库根目录。推荐扩展已写入 `.vscode/extensions.json`：C#、C# Dev Kit、Microsoft Unity。Unity 的 Preferences → External Tools 选择 Visual Studio Code 并 Regenerate project files；之后在 Editor 内双击 `.cs` 会打开对应源码。集成包仍使用 `com.unity.ide.visualstudio`，不是已弃用的 `com.unity.ide.vscode`，配置依据见 [VS Code 官方 Unity 指南](https://code.visualstudio.com/docs/other/unity)。

阅读顺序：先看 [Glossary](../GLOSSARY.md) 的玩法定义，再看 [ARCHITECTURE](ARCHITECTURE.md) 的组件依赖，然后从 `Assets/Modules/Input/PlayerInput.cs` 跟进 `Player/Movement.cs`、`Player/Posture.cs` 与 `Camera/CameraController.cs`。网络从 `Network/Session.cs`、`Network/LobbyRoom.cs`、`Network/Avatar.cs` 开始；大厅与换装界面看 `UI/Lobby/LobbyController.cs`，地图初始化入口为 `Map/Playground.cs`，场景生成位于 `Editor/Playground.cs` 与 `Editor/LobbyFlowBuilder.cs`。上述省略 `Assets/` 前缀的组件路径均位于 Assets 目录。

Unity Editor 用于查看 Scene、Prefab、Inspector 引用及 Play Mode；VS Code 用于读写 C# 和调试。Mac 上可用 Cmd+P 查找文件、F12 跳到定义，通过右键 Find All References 查看调用。不要编辑 Library 下的缓存，也不要为了调参数手改场景 YAML。


## Linux 专用服务器

安装与 ProjectVersion 一致的 Linux Build Support 和 Linux Dedicated Server Build Support 后，关闭同工程 GUI，运行 `python3 scripts/unity.py build-server --timeout 3600`。输出为 `Builds/LinuxServer/<build-id>/NatureCalls`（Linux x86_64 Dedicated Server Development Player）；日志及 BuildReport 回执在对应 Artifacts 目录。命令退出前会恢复本机桌面 Player 目标并验证 `UNITY_SERVER` 已关闭，恢复日志在同目录 `restore/`；恢复失败时整条命令失败，详见 [测试说明](TESTING.md#构建目标隔离2026-11-08)。客户端与服务器应从同一提交构建。当前保留 Development 探针，仅显式 `-server-probe` 会启动自动操作。

服务器运行参数：`./NatureCalls -batchmode -nographics -server -port 8000 -logFile -`。Dedicated Server 构建默认启用服务器模式；普通桌面构建也可用 `-server` 在本机测试同一路径。端口默认 8000，非法/零端口拒绝启动；绑定所有网卡 UDP，30 FPS，不生成本地练习玩家、屏幕镜头或镜面运行时 RenderTexture。空房回到 Waiting，可再次加入；没有 Cloud 登录或 Relay 依赖。客户端在大厅输入 `49.233.132.244:8000`，裸 IP 保留默认 UDP 7777；IPv6 可写 `[地址]:端口`。Relay Join Code 路径保留，专用服务器不使用 WebSocket。

课程部署使用 `scripts/naturecalls@.service` 模板，应用目录 `/opt/naturecalls/current`，普通 `ubuntu` 用户运行；`StateDirectory` 为每个端口建立 `/var/lib/naturecalls-<端口>`，`XDG_CONFIG_HOME` 指向该目录，并用 `ProtectHome=true` 阻止 Unity 访问用户主目录。先完成本机测试，再通过获授权的 SSH 密钥上传 Linux 构建。由管理员权限安装该 systemd 单元、daemon-reload，然后启用 `naturecalls@8000`；最多按实测资源余量增加 8001、8002，不修改 SSH、用户或防火墙配置。课程允许 UDP 8000–8100。检查命令：`systemctl status naturecalls@8000`、`journalctl -u naturecalls@8000 -n 100 --no-pager`、`ss -lunp`。

**一键重新构建与部署**：改动服务器会运行的代码并提交后，关闭本工程的 Unity GUI，运行 `python3 scripts/deploy_server.py`。脚本依次：确认没有未提交的已跟踪改动（服务器版本必须对应一个提交，`--allow-dirty` 可跳过），运行 `unity.py build-server`，打包上传，解压到 `/opt/naturecalls/releases/<提交>-<build-id>`，原子切换 `current` 链接，安装并 `daemon-reload` 常驻、动态房间和 broker 模板；只重启 8000，动态房间保留到自然退出，再重启 broker 并最多重试 10 次 `/health`。随后逐个确认常驻房间 active、端口在监听、日志出现 `Server listening on UDP <端口>`；broker 或房间失败都切回上一个版本并重启 broker。成功后只保留新版本和最近 3 个旧版本（`--keep` 调整）。`--build <路径>` 部署已有构建，`--dry-run` 只打印计划和服务器端脚本。需要能用 SSH 密钥登录 `ubuntu@49.233.132.244`（`--host` 可改）；每次运行在 `Artifacts/<时间>-deploy-server/summary.json` 记录版本、房间和服务器输出。具体部署实绩以 DEVELOPMENT_STATUS 和 status-log 为准，配置模板本身不表示已经部署或公网已验收。`--skip-if-current` 在服务器 `current` 已指向当前提交时什么也不做。上传默认用 rsync 增量（2026-11-26 起）：服务器上保留暂存目录 `/tmp/naturecalls-stage`（第一次从当前版本复制），每次只传有变化的部分，再复制到新的版本目录；课程网络上传整包只有几十 KB/s，`--tar` 可退回整包上传。

**打包后自动部署**（用户 2026-11-26 要求）：在 `dev` 或 `main` 上、已跟踪文件没有未提交改动时，`unity.py build-macos` / `build-windows` 成功后会自动运行 `deploy_server.py --skip-if-current`，让课程服务器与刚打出的客户端是同一个提交；服务器已在运行该提交时直接跳过。其他分支（包括 Codex 的 worktree）、有改动的工作区只打包不部署，并打印原因。单次跳过用 `--no-deploy`，整体关闭设环境变量 `NATURECALLS_AUTO_DEPLOY=0`。部署会重启 8000 常驻房间和 broker，正在 8000 房间里的玩家会断线。客户端构建成功而部署失败时命令返回非零并说明。

**本地构建自动清理**（2026-12-17 更新）。`unity.py build-windows` 和 `build-macos` 在构建成功、回执及产物校验通过后，仅保留本次客户端包。清理仅针对同平台下符合脚本时间戳命名且含对应客户端的目录。失败不清理，文件被占用时会报告路径。服务器 `build-server` 仍保留最近 3 个构建。手工从 Unity 编辑器导出的包请放在脚本生成的目录之外。

Linux 首次构建时 Unity 自动添加官方 1.1.1 工具链依赖（linux-x86_64、linux-arm64 SDK、macos-arm64-linux toolchain 和 sysroot.base）；manifest 与 lock 一并保留，没有升级现有运行时包。

## 服务器房间开发约定

本地可运行 `python3 scripts/room_broker.py --bind 127.0.0.1 --port 8100 --state /tmp/naturecalls-rooms.json` 验证 broker；接口为 `POST /rooms`、`GET /rooms`（现存房间列表）、`GET /rooms/<code>` 和 `GET /health`。客户端查询列表时不创建 Session；PlayMode 测试通过 `LobbyController.ServerRoomSource` 注入假列表，不访问课程服务器。生产服务是 `scripts/naturecalls-broker.service`，动态模板是 `scripts/naturecalls-room@.service`。动态服务器带 `-idle-exit 300`，常驻 UDP 8000 不带该参数。部署更新 broker 和模板并检查 `/health`，只重启 8000，动态房间自然退出后才使用新版本。

由于 broker 协议是 HTTP + JSON，PlayerSettings 的 `insecureHttpOption` 明确允许 HTTP 请求；这是联机接口配置，不是 Unity 运行产生的临时改动。
