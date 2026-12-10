# Task24 当前代码等待、取消回归

## 2026-12-09 当前集成源码 4a9 回归

**清单场景、已有覆盖与缺口。** 对照清单第24项：历史查询与缩略图预览的快/慢反馈，等待中仍能导航，取消后旧结果可用并可重试，离页返回时不残留忙态。已有共享 ReadWaitFeedback 的 300 ms 慢操作门槛、历史查询/回顾预览取消语义、旧结果保护及离页清理自动化。本轮只复核当前源码，没有更改产品实现。带合成历史与缩略图数据的真实 Playnite 页仍缺取消、导航、返入重试操作；Light/Dark、窄窗、键盘及减少动效的最终宿主组合也未完成，Task24 总项继续“待验及原因”。

**源码身份与自动化结果。** 文档 checkout b9bf7500e84f26bf8b26771c5f7215750a9b0240 的 src/、tests/ 与产品 SHA 4a9df01d816c199aabc16512746a4dd4fab77a75 无差异；测试程序集版本记录 checkout SHA b9，源码/测试树则与产品 SHA 完全一致。SDK 8.0.423、Release：Playnite net472 的 R11HistoryTimeNavigationBehaviorTests 41 项、ProgressRecapOrderBehaviorTests 20 项、LatestRequestCoordinatorTests 4 项，实际发现并通过 65/65；IPC 客户端 13/13；Worker net8.0-windows10.0.19041.0 的 IpcReadCancellationRegistryTests 3/3。合计 81 通过、0 失败、0 跳过，没有减少过滤范围或断言。R11 旧计划数 33 已过时，因此核心组合的计划值 57 修正为实测 65。

Playnite 核心组和 Worker 取消组在 WinSta0 私有桌面运行，Default 输入桌面运行前后不变，两个测试进程均退出；桌面规格与结果 JSON 已一并归档。IPC 组在受限沙箱首次运行时，Named Pipe 能力探测使 11 项标记 NotExecuted，另外2项通过；这些结果只作诊断、不计最终通过。保留受限 TRX 后，在完整 Windows 本机进程以相同筛选复跑，13/13 全部通过。

唯一摘要：[当前集成复核 JSON](tests/current-calendar-4a9df01d/summary-current-calendar-4a9df01d.json)。通过 TRX：[历史/预览核心组](tests/current-calendar-4a9df01d/task24-playnite-core-65-4a9df01d.trx)、[完整 Windows IPC 组](tests/current-calendar-4a9df01d/task24-playnite-ipc-full-13-4a9df01d.trx)、[Worker 取消注册组](tests/current-calendar-4a9df01d/task24-worker-cancel-3-4a9df01d.trx)。受限环境跳过诊断：[受限 IPC TRX](tests/current-calendar-4a9df01d/restricted-task24-playnite-ipc-11-skipped-4a9df01d.trx)。

**实际宿主与产品门禁。** 本轮没有新的可见 Playnite 页面输入，自动化不替代真实等待、取消、导航与重试。产品 SHA 4a9 的既有 Windows run [#1836](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063) 基线 job [147471760018](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760018) 与 SDK 10 job [147471760653](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760653) 均 completed/success。根入口仍有 Task18 已记录的本机限制：一键入口 exit 1 停在 PID 40980 的隔离 Playnite 预检，没有调用 GameSaveCenter-Run.cmd，因而没有本机安装、启动身份或根入口 TRX；原始诊断见 CURRENT_STATE 的 Task18 记录。没有因本次文档/自动化复核重跑产品入口。

## 2026-12-08 Windows-MCP 导航及进程内捕获重试

**清单场景、已有覆盖与缺口。** Task24 仍要求实际历史查询与回顾预览快慢反馈、等待时可导航、取消后旧结果可用并可重试，离页返回不留旧状态。已有共享 `ReadWaitFeedback`、300 ms 提示门槛、客户端取消/Worker 计算区分及自动化矩阵见本 README 前文；本次未改实现。

**可见宿主与数据。** 在前述 5c7161 隔离 profile 上用 Windows-MCP 启动 Playnite。主库窗口可见两条合成游戏记录；点击源码注册的 GameSaveCenter 侧栏入口后，扩展日志确认 `WorkspaceActivation workspace=Overview phase=first page=attach layout=9.855ms`，同一隔离 Worker 的首次 dashboard 快照为 fetch 453 ms / apply 61 ms，包含 71 个管理游戏、50 个任务和 2 个发现项。后续快照为 149/14 ms 与 134/31 ms。数字是宿主日志中的请求/应用时间，不等于屏幕首绘时间。切入扩展页后 Windows-MCP 截图黑帧、UIA 仍为空 `EmptyWindowAutomationPeer`；没有在页面上测试历史、预览、取消或重试。

**进程内捕获重试。** 为绕过 Windows-MCP 对嵌入页面的黑帧，给新的同 profile 进程设置 `GSC_REAL_HOST_AUDIT` 和产品 commit `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d`，尝试仓库已有的进程内 WPF 视觉捕获。Playnite PID `22224` 在 CEF 启动阶段退出，原始错误为 `mojo::public::cpp::platform_channel.cc:108 ... 拒绝访问。(0x5)`，扩展尚未再次加载；目标审计输出目录 `.tmp/comfort-task24-mcp-5c7161ec/audit-current-host-20261208` 没有创建。累计隔离 Playnite 日志见 [playnite 启动日志](diagnostics/current-host-5c7161ec/playnite-mcp-audit-retry-20261208.log)，10,576 B，SHA-256 `CA61E7AA2649ED3620B6F7A56C501C5DBA3ED94D777D702ECD6A7D33A9BA4078`；CEF 原始日志见 [CEF 失败日志](diagnostics/current-host-5c7161ec/cef-mcp-audit-retry-20261208.log)，125 B，SHA-256 `48E6950017E63534BE45D027B2028D4C0C975658762935F657F7976A6AE725FA`。

**关闭与状态。** 首轮 `--shutdown --userdatadir` 命令进程记录 SSPI 通信异常；其退出码为 0，之后将已识别的隔离 Playnite 窗口用 Alt+F4 正常关闭，并对该命令产生的隔离 “Startup Error” 窗口发送 `CloseMainWindow()`，返回 `True`。复核 PID `13588`、Worker `24892` 与短暂命令 PID `28744` 均已退出；没有强制结束进程，也未触碰默认库。profile 留作后续复核，Task24 总项仍为“待验及原因”：真实历史/回顾取消与返入重试、主题/窄窗/键盘/减少动效仍缺实际页面操作。

**临时输出与磁盘。** 本轮没有清理文件，逻辑删除量为0 B。隔离profile当前864文件、221,607,790 B，无重解析点或Git跟踪内容；保留它供后续等待/取消页面实机复核。未创建的审计输出目录也无需删除。开工余量 C/D 为4,789,792,768 / 23,050,240,000 B，收尾为4,785,553,408 / 23,050,211,328 B，变化不归因于清理。

## 2026-12-08 当前产品 SHA 5c7161 当前源码与合成宿主尝试

**清单场景、已有覆盖与缺口。** 对照[清单第24项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：历史读取和回顾预览应快速完成或在慢操作时给出延迟提示；等待期间仍可导航，取消后保留可用旧结果并支持重试，离页返回不残留旧忙态。既有产品实现、300 ms 慢操作提示、结果作用域保护和旧 SHA 自动化都见本 README 后续章节。当前 checkout `b8b2f2eece106e99c253e5a3b5ca8535422a1004` 的 `src/`、`tests/` 对产品 SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 无差异；没有新的产品或测试改动。因此本节只补当前源码回归和当前产品包宿主边界，不把文档批次或自动化冒充玩家端到端通过。

**当前源码定向回归。** 使用 SDK `9.0.302`、Release、当前 checkout 根路径、独立 `GscBuildOutputRoot`，以 `GSC_BUILD_COMMIT=b8b2f2eece106e99c253e5a3b5ca8535422a1004` 和 `GSC_SOURCE_ROOT` 绑定程序集身份。Playnite `net472` 核心组（`R11HistoryTimeNavigationBehaviorTests`、`ProgressRecapOrderBehaviorTests`、`LatestRequestCoordinatorTests`）57/57；独立提升权限进程中的 `WorkerIpcClientBehaviorTests` 13/13；Worker `net8.0-windows10.0.19041.0` 的 `IpcReadCancellationRegistryTests` 3/3。正式分组共 73/73 通过、0 失败、0 跳过；未减少断言，也未通过过滤排除场景。三份 TRX 分别为[核心组](tests/current-b8b2f2ee/task24-core-57.trx)（95,515 B，SHA-256 `B8D51396D466CD204500F86ED5E7B5B17049A8F8CDF713B265689F290431E45D`）、[IPC组](tests/current-b8b2f2ee/task24-ipc-13.trx)（22,397 B，`DC1DC3B4A3832DEF883890EFB0300D3E00D0BCA8F829030DEAA45474A952CF9E`）及[Worker组](tests/current-b8b2f2ee/task24-worker-3.trx)（6,498 B，`C8A912D144DA027C0ED27856EAD41FDD0DDB7A4C87BA8486F298DF8F0D73D30F`）。测试程序集 ProductVersion 均为 `0.6.73+b8b2f2eece106e99c253e5a3b5ca8535422a1004`；Playnite 测试 DLL SHA-256 `3AD1A81B5DFC3CA785C99674661E964357EAD4093B2C3E9430A38B819CEB12F4`，Worker 测试 DLL SHA-256 `AD7CBCCBD35A99AA441B4F38A65FCA799A593D9364D6D782F5C07E05AD6EE6E9`。

首轮受限沙箱宽组结果为 70 项中 59 通过、11 项结果为 `NotExecuted`、0 失败；它仅是命名管道权限诊断，不计入正式通过数，见[受限组诊断TRX](tests/current-b8b2f2ee/task24-broad-restricted-diagnostic-70.trx)（125,747 B，SHA-256 `5EFFE18253F4EDC7DD6F80AEF28156070034BD5D07F4060274D9514EA79C8970`）。普通还原运行在测试发现前退出 1；首次尝试的SDK和dotnet test命令记录见[原始还原日志](diagnostics/current-b8b2f2ee/sdk9-plain-restore-workload.log)（1,416 B，SHA-256 `C98B8DB2480853065BAF0A5DD9617C689DE949813CDAB312B74A7EC4E3ECB5A1`）；带 `RestoreIgnoreFailedSources` / 关闭 NuGetAudit 的重试一直停在“正在确定要还原的项目…”，随后中断，原始[重试控制台](diagnostics/current-b8b2f2ee/sdk9-restore-console.txt)和[SDK工作负载还原日志](diagnostics/current-b8b2f2ee/sdk9-workload-restore.log)保留。最终在独立目录复用现有 NuGet assets，以 `--no-restore` 重新构建当前 checkout 并逐组运行；这些还原失败不计入测试结果。核心、Playnite宽组和Worker控制台分别留在[原始日志目录](diagnostics/current-b8b2f2ee/)；IPC提升权限组以其 TRX 为结果证据。

**当前产品包的合成宿主尝试。** 隔离 profile 为 `.tmp/comfort-task24-mcp-5c7161ec/profile`，ProfileId `7e2fb66b-1f49-48ae-8203-66b498db5bf4`，DeviceId `14b8acb8d3d846d3a7c5cf76198414a5`；Worker 数据库位于该 profile 的 `GameSaveCenter` 目录，请求管道 `GameSaveCenter.Worker.Isolated.Task24.5c.34d34261d2f24c0c8272df6214e8bf62`，事件管道为其 `.Events`。profile 内 SQLite 完整性为 `ok`、外键违规 0；合成库有 2 个游戏、372 个备份版本、22 个媒体项、53 条通知和 55 个任务。最终 profile 为 819 个文件、203,962,335 B、0 重解析点、无 Git 跟踪内容。没有触碰真实游戏库、其他任务 profile 或默认 Worker 数据。

使用 5c7161 产品包启动 Playnite PID `19900`，命令行包含 `--startdesktop --hidesplashscreen --userdatadir` 指向此隔离 profile；插件从 profile 自己的 `GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec` 扩展目录加载，日志确认观察到 2 个 Playnite 游戏。Worker PID `11176` 从同一隔离扩展目录启动，日志中 build identity 为 `0.6.73+5c7161ece05a4bff0b9cebd32e1d1cc64608df4d`，存储初始化完成。[Playnite原始日志](diagnostics/current-host-5c7161ec/playnite.log) SHA-256 `0249168E3642F3E5A381E577ECDCC5A37D6E5224222FEDCAED553CDE05AC5C7A`；[Worker启动日志](diagnostics/current-host-5c7161ec/worker-launch.log) SHA-256 `B7131272344358F3FFDF5566BE18F571C6F5EA24FD8BF2E74B45993D7E349742`。Windows-MCP 的前台截图为黑帧，UIA 只返回 `EmptyWindowAutomationPeer`；没有点击、键入或对页面命令发输入。官方 `--shutdown --userdatadir` PID `21652` 退出 0，随后 `Get-Process` 确认 Playnite PID `19900`、Worker PID `11176` 和 shutdown PID 均不存在。故这只是加载/隔离/停机身份证据，未验证历史/预览页、等待取消或返入重试，也未覆盖深浅主题、窄窗、键盘和减少动效；Task24 总项仍为“待验及原因”。

**产品门禁与状态。** 本批只新增回归/宿主证据与文档；产品、测试、脚本、资源不变，故不重跑一键入口。产品 SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 的根目录入口已实际调用 `GameSaveCenter-Run.cmd` 并 exit 0，TRX 2,171 项（2,101 通过、0 失败、70 跳过），发布、ZIP/PEXT、隔离安装和六个程序集身份一致；Windows [run #1822](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294) 的基线 [job 146788796101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294/job/146788796101) 与 SDK 10 [job 146788795819](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294/job/146788795819) 均 `completed/success`。这些是产品 SHA 5c7161 的既有门禁，不代表纯文档 SHA `b8b2f2ee` 有新产品二进制。自动化子场景登记“已实施并验证”；当前带数据页面操作及其主题/尺寸/输入矩阵保持“待验及原因”。性能先测后改；本轮未取得可见慢请求收益数据，不提出新的阈值或取消行为改动。

四份归档TRX的通过组 `TestMethod codeBase` 均指向本地当前SHA测试程序集，清理后仍逐项存在；重复结果目录、测试 shadow-copy 临时目录、`obj` 和已归档原始控制台共433个文件/38,617,606 B已清理。保留 Playnite/Worker `bin`（420个文件/145,548,607 B）供 TRX 身份复核，并保留上述隔离 profile 供尚未完成的可见宿主操作重试。精确删除路径、卷余量变化见本批工作日志。

## 2026-12-07 当前 checkout 等待反馈自动化复核

**场景与已有覆盖。** 清单第 24 项要求历史读取和回顾预览的快/慢反馈、等待期间可导航、取消后旧结果仍可用并可重试，离页重返不残留旧忙态。当前 `src/`、`tests/` 与产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 完全一致；本轮 checkout HEAD 是只改文档的 `57034b588cb766a97680493875d04732a2bec071`，未改命令、Binding、取消或保护实现。

**自动化与离屏结果。** SDK `9.0.302` Release 下，`R11HistoryTimeNavigationBehaviorTests` 33/33、`ProgressRecapOrderBehaviorTests` 20/20、`LatestRequestCoordinatorTests` 4/4、`WorkerIpcClientBehaviorTests` 13/13，共 70/70；其中慢读取取消/终态提示用例的 Light、Dark 参数通过。Worker `IpcReadCancellationRegistryTests` 另 3/3。两份合计 73/73 通过、0 失败、0 跳过；Playnite 测试目标为 net472，Worker 目标为 net8.0。[Playnite TRX](tests/task24-wait-cancel-57034b58.trx) SHA-256 `59014BB70410E0636407E3F9A835EC26CD75BDB677A511055ACE98D3A9DF7127`；[Worker TRX](tests/task24-worker-cancel-57034b58.trx) SHA-256 `A0892824505C3DE7F9F02E703D9602FBC2E4D2D2A14DA7273CB778644E5908A5`。

首次运行错误地将程序集身份设成旧产品 SHA `87da11d2`，而当时 checkout HEAD 已是文档提交 `57034b58`。`TestRepositoryContext` 正确阻止一项源码读取；结果为 69 通过、1 失败、0 跳过，不计入通过。原始[身份不匹配 TRX](tests/task24-first-identity-mismatch-87da11d2.trx) SHA-256 `D3B75587BA6D99A10777343633E1B0863FBB47C794A3C072CC524C2B5059880E` 已保留。改用当前 checkout SHA 后，Playnite 70 项全部通过；没有降低断言或跳过测试。

**实际宿主缺口。** 快速复核复用了 Task5 隔离 profile `.tmp/comfort-task5-hostmatrix-87da11d2/profile`。Computer Use 返回唯一 Playnite 窗口 HWND `59246084`，但该窗口截图显示的是 Windows 设置与 Codex 桌面；没有点击或输入。随后调用该 profile 的官方 `--shutdown`，复查 Playnite/Worker 进程均为 0。故 Task24 的历史查询/预览取消、重试和深浅主题、窄窗、键盘、减少动效可见操作仍“待验及原因”；此次截图错配未作为 Playnite 画面证据。

产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 的根目录一键入口已在 Task5 记录中实际调用 `GameSaveCenter-Run.cmd` 并 exit 0，完整 TRX 2,171（2,113 通过、0 失败、58 跳过），Release、发布、ZIP/PEXT、0.6.73 安装及六程序集身份一致；Windows [run #1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 基线/SDK10 job 均成功。本轮只补自动化证据与文档，没有产品源文件变化，不重复根入口。

临时输出审计共 992 个文件、202,387,719 B；路径均在 `.tmp`，路径链/目录内容无重解析点、跟踪文件、嵌套工作树和运行进程。精确 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 请求在 shell 启动前被自动审查 policy block 拒绝；没有改用其他方式。路径仍保留，逻辑删除 0 B；审计与卷余量见 WORKLOG 本批记录。

## 2026-12-06 当前候选集成 SHA 回归复核

**清单场景与已有实现。** Task24 要求历史查询和缩略图预览的快/慢反馈、等待期间可导航、取消后保留旧结果并允许重试，离页后不遗留旧状态。a56 候选与此前 Task24 最终实现相比，`SaveCenterView.xaml.cs` 的差异仅为日历日期格方向键导航；等待、取消和预览处理未改。此轮使用同 SHA 根目录一键入口已经生成的原始 TRX，不重复运行产品门禁。

**当前 SHA 定向覆盖。** 产品 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的根诊断目录 `artifacts/build-diagnostics/20261205T200012541Z-4fa84564/tests/` 中，相关互不重叠测试组：`R11HistoryTimeNavigationBehaviorTests` 33/33、`ProgressRecapOrderBehaviorTests` 20/20、`LatestRequestCoordinatorTests` 4/4、`WorkerIpcClientBehaviorTests` 13/13、`IpcReadCancellationRegistryTests` 3/3，合计 73/73 通过、0 失败、0 跳过。R11 的 `ReadCancellationWaitsForSlowWorkAndReportsTheResultInTheSaveView` 在 Light 与 Dark 参数均通过。根入口总计 TRX 2,170 项、2,112 通过、0 失败、58 跳过。

**门禁与宿主边界。** a56 的 `GameSaveCenter-一键构建安装运行.cmd` 已实际调用 `GameSaveCenter-Run.cmd` 并 exit 0，发布、ZIP/PEXT、0.6.73 安装版本及六程序集身份一致；Windows workflow [#1762](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321) 基线 job [145807264720](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264720) 与 SDK 10 job [145807264886](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264886) 均 completed/success。今天启动的带数据隔离 profile 窗口截图仍错配到系统设置页，故没有执行历史/预览取消操作、双主题/窄窗/键盘/减少动效可见检查或私有 pipe 读取。Task24 仍为“待验及原因”，自动化结果不单独证明实际玩家端到端收益；无性能数据支持进一步改代码。

## 场景与结论

清单 Task24 要求历史查询和缩略图预览快速完成、慢等待、用户取消及结束后重试；等待期间可导航，返回后不残留旧状态。这个批次只补当前产品源码上的自动化回归，不操作真实 Playnite 窗口。快慢反馈、取消和旧作用域防护的自动化证据增加到当前提交，但带历史与画廊数据的可见宿主仍未验证，因此 Task24 保持“待验及原因”。

## 当前 SHA 的无跳过回归

测试源码 checkout SHA 为 bb03dec3899e9cf6b1208155cf15b7e3758e83e2，SDK 8.0.423，Release。结果程序集通过 GSC_BUILD_COMMIT / GSC_SOURCE_ROOT 绑定到当前 checkout，使用独立 .tmp 构建及测试输出。

- WPF 核心组：R11HistoryTimeNavigationBehaviorTests、ProgressRecapOrderBehaviorTests、LatestRequestCoordinatorTests，57/57 通过，0 失败、0 跳过；见 tests/Task24-core-57.trx 和 logs/core-console.log。
- Playnite IPC 客户端：WorkerIpcClientBehaviorTests，13/13 通过，0 失败、0 跳过；测试涵盖连接前/读取中取消、主机结束、模糊传输结果、请求重放、历史读取取消请求及断开事件退避。第一次普通沙箱运行的本地命名管道可用性探针为 false，因此切换到独立提升权限进程复跑该组；见 tests/Task24-client-pipe-13.trx 和 logs/client-pipe-console.log。
- Worker 取消注册表：IpcReadCancellationRegistryTests，3/3 通过，0 失败、0 跳过；覆盖仅筛选历史允许取消、取消先于注册及完成后释放同一 request id；见 tests/Task24-worker-cancellation-3.trx 和 logs/worker-cancellation-console.log。

三份互不重叠的通过结果合计 73/73，0 失败、0 跳过。初次宽筛选运行只作诊断留档：70 项中 59 通过、0 失败、11 个 NamedPipeFact 为 NotExecuted；这 11 项随后已全部由 IPC 客户端组实际执行并通过，初次结果不计入通过数。原始文件见 tests/Task24-initial-sandbox-70-with-11-skips.trx 与 logs/initial-sandbox-console.log。

## 产品门禁与实际宿主缺口

本批没有改源码、测试、资源或脚本，因此不重跑一键入口或为纯文档/证据提交触发 CI。被测生产实现来自产品 SHA 98b1327de2f8dfcbe8083a2a6756f3a4ef685a19；该 SHA 已由隔离根入口 run 20261204T032446044Z-944c6b3f 实际调用 GameSaveCenter-Run.cmd 并 exit 0，安装及六程序集身份一致。Windows workflow run #1730 的基线 SDK job 144726233428 与 SDK 10 job 144726232988 均成功：[workflow](https://github.com/Nikilua/GameSaveCenter/actions/runs/47239267777)、[基线 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/47239267777/job/144726233428)、[SDK 10](https://github.com/Nikilua/GameSaveCenter/actions/runs/47239267777/job/144726232988)。这些门禁属于产品 SHA 98，不声称它们验证了本次文档 SHA 的新产品代码。

当前 CUA 窗口列表没有返回 Playnite。自动化并不替代空/慢历史操作的可见证据；历史查询、缩略图等待取消、离页再入和重试的深浅主题/窄窗/键盘/减少动效真实宿主场景继续待验。具体既有空 profile 限制见 docs/ai/WORKLOG.md 的 Task24 根入口记录。

## 输出清理

四份 TRX 和四份对应控制台日志已从独立临时输出复制并逐文件 SHA-256 对照一致。原始测试构建目录随后按仓库清理规则复核并清理；只保留本 README 引用的正式证据副本。清理量与 C/D 盘余量变化记录在 docs/ai/WORKLOG.md 本批条目中。

## IPC 取消期间 EOF 竞态候选（2026-12-05）

**清单场景与缺口。** 本轮对应 Task24 的“历史查询等待期间取消、结束后重试，且离页不残留旧状态”。此前 WorkerIpcClientBehaviorTests 已覆盖筛选历史取消后发送相同 RequestId 的 CancelReadRequest，但 CI 多个 SHA 在该等待上超时；本地单次通过不覆盖 CI 失败。

**代码检查与改动。** 取消读取可能通过 OperationCanceledException、EOF 映射的 WorkerRequestException(PipeDisconnected) 或 IOException/ObjectDisposedException 结束。此前只有第一条路径会排队发送 Worker 取消帧。新增统一条件检查，仅对已发送、支持取消的筛选历史读取，在调用者/读取超时取消且非宿主关闭时关闭本地管道并异步发送相同 request id；用户的取消响应仍不等待这条尽力发送。

**当前候选定向回归。** 工作树候选 SDK 8.0.423 / Release 编译后，CallerCancellationOfFilteredHistoryReadSendsWorkerCancelRequest 1/1 通过（0 失败、0 跳过）；完整 WorkerIpcClientBehaviorTests 13/13 通过（0 失败、0 跳过）。首轮构建写入的 GSC_BUILD_COMMIT 为父提交 bd6801c，源树同时含本项未提交修改，因此这两次只作候选烟测，不作最终 SHA 证据。最终提交 SHA 的重建、定向 TRX、根入口和两 SDK CI 结论见文末“最终产品 SHA”部分。

**宿主边界。** 本次没有可由 Computer Use 操作的 Playnite 窗口；隔离旧 profile PID 21284 的 Startup Error 仍阻止根入口。带合成历史数据的 Playnite 页面取消/重试以及浅深主题、窄窗、键盘、减少动效仍待验。Task24 总体继续“待验及原因”。ReadWaitFeedback 提示与查询、命令和保护语义未改。

## 最终产品 SHA 7c862af61dc08f284d0eec55a2a0213ead541d50（2026-12-05）

对照场景仍是历史查询与缩略图预览快/慢完成、等待可取消、处理中能导航，离开后返回不残留旧状态。SDK 8.0.423 / Release 在最终 SHA 上重建的 WorkerIpcClientBehaviorTests 为 13/13 通过、0 失败、0 跳过；TRX 已归档为 [Task24-worker-ipc-13-final-7c862af6.trx](tests/Task24-worker-ipc-13-final-7c862af6.trx)，SHA-256 `C8988382E8E51CED4C046A3E4E845690BA48D286F2C7A6B22C7AC8DDE576B69D`。此前工作树 1/1 与 13/13 仅作前置烟测，不计入最终 SHA 结果。

最终 SHA 的根目录 GameSaveCenter-一键构建安装运行.cmd 实际运行并退出 1。Release 构建（0 警告、0 错误）、全量测试、Worker 发布及 ZIP/PEXT 打包成功；TRX 共 2,167 项，2,097 通过、0 失败、70 跳过，158 个 WPF 类隔离进程运行。六个程序集的构建身份均为 `0.6.73+7c862af61dc08f284d0eec55a2a0213ead541d50`；产物 GameSaveCenter-0.6.73-playnite.zip 与 GameSaveCenter-0.6.73.pext 均为 45,846,836 字节。

安装阶段只尝试对已核验的旧隔离 Playnite PID 21284 正常请求退出；20 秒仍有主窗口后，scripts/dev-install-run.ps1:316 按保护策略终止流程。入口未调用 GameSaveCenter-Run.cmd，也未完成安装版本/六个已安装程序集核验、启动新隔离 profile、启动 Worker 或私有管道主页读取。Computer Use 的窗口枚举仅返回 ChatGPT、设置和 Bettbox，没有 Playnite 可操作窗口；没有猜 HWND、强制终止进程或操作默认库。完整原始入口日志与构建诊断保留在本地 artifacts/one-click-install.log 和 artifacts/build-diagnostics/20261204T180555003Z-4ec91856，不纳入本证据提交。

同 SHA Windows workflow run [#1741](https://github.com/Nikilua/GameSaveCenter/actions/runs/47393849900)：基线 job [145254016257](https://github.com/Nikilua/GameSaveCenter/actions/runs/47393849900/job/145254016257) 在本记录时仍处于生成扩展包；SDK 10.0.401 job [145254016702](https://github.com/Nikilua/GameSaveCenter/actions/runs/47393849900/job/145254016702) completed/success。双 SDK 门禁尚未同时 completed/success。根入口和带历史/画廊合成数据的可见宿主操作仍缺，Task24 继续“待验及原因”，本候选不标交付完成。

## 2026-12-07 当前集成源码自动化复核

**清单场景与源码身份。** 对照清单第 24 项：历史查询与回顾预览的快慢反馈、等待时可继续导航、取消后保留可用结果并重试、离页后不遗留旧忙态。当前 checkout `c34a9c3bfe012d3a232d87a22a8974521bbf2334` 的 `src/`、`tests/` 与产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b` 相同。仅复核自动化，没有改产品文件；自动化子场景登记“已实施并验证”，Task24 总体仍“待验及原因”，因为带合成历史和预览数据的实际宿主取消/返入/重试尚未完成。

**当前源码定向回归。** SDK 9.0.302、VSTest 17.14.1、Release，Playnite `net472`：`R11HistoryTimeNavigationBehaviorTests` 33/33、`ProgressRecapOrderBehaviorTests` 20/20、`LatestRequestCoordinatorTests` 4/4、`WorkerIpcClientBehaviorTests` 13/13，合计 70/70 通过、0 失败、0 跳过；Worker `net8.0-windows10.0.19041.0` 的 `IpcReadCancellationRegistryTests` 3/3，合计 73/73、0 失败、0 跳过。测试程序集元数据绑定 checkout SHA `c34a9c3bfe012d3a232d87a22a8974521bbf2334`。

- [Playnite 当前源码全量 TRX](tests/task24-current-c34a9c3b-playnite-full.trx)：113,723 B，SHA-256 `0186084E401DE545AF6947B7CD1756F19AFAB2023F4D389683B7671FEDC12451`，70 Passed。
- [Worker 当前源码 TRX](tests/task24-current-c34a9c3b-worker.trx)：6,270 B，SHA-256 `B942DDF26BD16C0A883F31A6BE09D7C9989F41BD734E5790A69921F75D414E9E`，3 Passed。
- [受限环境首跑诊断 TRX](tests/task24-current-c34a9c3b-playnite-sandbox-diagnostic.trx)：123,227 B，SHA-256 `206A899D4B34578003569759D7C58E1C97D767D7FA9D671161E6F12C342BE171`，59 Passed、11 `NotExecuted`、0 Failed；仅记录默认受限进程无法创建本地 Named Pipe 的结果，不计入通过。

仓库 `global.json` 固定 SDK 8.0.423，但机器仅安装 SDK 9.0.302；从仓库目录启动的首条命令在测试发现前退出 1。改从 `D:\` 调用 SDK9 后，默认受限执行虽返回 0，却将 11 个 Named Pipe 用例列为 `NotExecuted`。一次 `--no-build` 重试因未沿用 `--artifacts-path` 而找不到隔离输出 DLL、退出 1，未启动测试。最终从隔离 `.tmp` 同时指定 artifacts、build、results、TEMP/TMP 路径重建复跑，70/70 无跳过；没有降低断言或将诊断计为通过。

**门禁、宿主与临时输出。** 没有代码、测试、资源或脚本变更，故不重复根入口和产品 CI。共用产品 SHA `ffb461dc...` 的根入口结果为 exit 0、TRX 2,171（2,113 通过/0 失败/58 跳过）、安装版本及六程序集身份一致，Windows run [#1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 基线 SDK 与 SDK 10 job 均 completed/success，详见[Task23 唯一 FFB 门禁记录](../task-23-notification-scope-focus-20261205/README.md#2026-12-07-ffb-当前源码通知行为回归)。本批没有执行 Task24 页面输入；既有可见宿主尝试只到空首页/窗口错配，不能证明等待、取消及重试，故总体保持“待验及原因”。

最终 TRX 的 `storage`/`codeBase` 指向 `.tmp/comfort-task24-current-c34a9c3b/playnite-build` 与 `worker-build`；两目录共 639 文件、160,455,286 B，保留供证据重现。两 build tree 无重解析点、Git 跟踪项或 worktree；测试进程退出。已复制归档 TRX 后，核验并移除 8 个无引用的本批结果/临时目录，逻辑删除 19,699,124 B；C 盘可用空间由 5,011,460,096 增至 5,014,634,496 B（+3,174,400），D 盘由 24,997,289,984 增至 25,017,065,472 B（+19,775,488）；卷余量变化不完全归因于删除。无其他任务输出被触碰。Task13 冻结验收仍最后。

本批末复核时 C/D 可用空间为 5,015,322,624 / 25,016,537,088 B；相对删除后的即时读数分别 +688,128 / −528,384 B，期间没有再次清理，这些变化不归因于清理。开工前为 5,009,068,032 / 25,179,873,280 B；完成前一轮受限测试后的重试前复核为 5,000,585,216 / 25,147,596,800 B。

## 2026-12-11 当前产品源 17324 响应定向复核

**场景与结果。** 对照[清单第24项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：查询/预览等待时继续导航、取消后可重试、迟到响应不得覆盖新请求。checkout `7a6ed6f4c90e627f7bbf3b39a76735d9834a64cf` 的 `src/tests` 与产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 无差异。SDK9.0.302 / VSTest17.14.1 / Release 下 Playnite 39/39、Worker 3/3，合计42通过、0失败、0跳过，程序集 `GscBuildCommit` 都绑定17324。自动化子场景“已实施并验证”。

**实际宿主边界。** Windows-MCP快速截图为黑帧，本轮没有对Playnite做输入；当前SHA带历史/预览数据的实际等待、取消、导航、离页再进和重试仍缺。Task24整项继续“待验及原因”。没有产品文件变化；复用产品SHA17324根入口exit0、安装与六程序集身份、TRX 2,184（2,114/0/70）及Windows workflow [#1890](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234) 两SDK成功记录。

完整TRX、console日志、源码与程序集身份、清理明细和哈希见[当前源唯一摘要](current-source-17324-20261211/summary.json)。
