# Task 23：通知游戏范围筛选的 Esc 焦点与 Space 重开

## 2026-12-06 a56 候选隔离宿主窗口复核

**场景与既有覆盖。** 清单第 23 项要求通知范围筛选框按 Esc 后焦点返回、Space 再次展开，并在深浅主题、窄窗与减少动效下检查。候选产品 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的隔离 WPF 组已有 `NotificationInboxViewBehaviorTests` 11/11 通过、0 失败、0 未执行；TRX 位于 `artifacts/build-diagnostics/20261205T200012541Z-4fa84564/tests/wpf.NotificationInboxViewBehaviorTests/wpf.NotificationInboxViewBehaviorTests.trx`。同 SHA 根入口已调用 `GameSaveCenter-Run.cmd` 并 exit 0，完整 TRX 2,170 项（2,112 通过、0 失败、58 跳过）；Windows workflow [#1762](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321) 基线 job [145807264720](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264720) 与 SDK 10 job [145807264886](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264886) 均 completed/success。候选只改键盘路由，没有改变 Demo 视觉布局。

**带数据宿主尝试与边界。** 使用副本 `.tmp/comfort-task22-followup-a56db8a1-profile` 启动 Playnite；副本含 272 条合成备份和 53 条通知记录，Worker 扩展日志身份为 `0.6.73+a56db8a11e6f2a831a5ce600aac9b9daabb04f59`。Playnite PID `14120` 命令行明确使用该 `--userdatadir`，Computer Use 返回 Playnite 标题窗口 ID `46663164`，AX 树也报告 Playnite 的 `EmptyWindowAutomationPeer`；但图像仍显示 Windows“系统 > 屏幕”设置页。按技能重选并刷新一次后仍错配，因此没有向该画面输入或点击。之后对本轮唯一进程调用 `CloseMainWindow()` 正常退出，profile Worker 也已退出；未读取私有管道响应。

**结论。** 自动化、根入口和双 SDK 门禁满足候选代码证据；隔离 profile 中虽有带数据，Computer Use 没有给出对应 Playnite 的可核对画面，因此 Esc/Space 的实际宿主操作仍“待验及原因”。不把设置页截图作为产品证据，也不操作真实库。候选 profile 保留供窗口映射可用时复测。本次无产品源码变化，沿用 a56 同 SHA 门禁，不重跑安装入口或重复触发 CI。

## 场景、既有覆盖与缺口

清单第 23 项要求在窄窗和窗口边缘打开历史日期、通知筛选、命令目录弹层，关闭后焦点返回，并检查另一物理 DPI 屏。此前隔离 WPF 定向组 43/43 覆盖 620/860/1040 DIP、深浅色和 100%/200% 字体缩放。同 SHA `f54d67e6cdc053e2a947ce20407fee2da5de1137` 的可见宿主验证历史日期及命令目录弹层完整可达，Esc 后触发按钮获得焦点；通知页“全部游戏/当前游戏”筛选可展开，但关闭后焦点曾留在 Window，Space 无法再次打开。日期与命令目录场景和旧宿主边界见[Task 23 工作日志](../../../../../ai/WORKLOG.md#2026-12-03-舒适度任务-23-窄窗弹层实机复核)。

此前在 `31e4b7d7` 安装版上已完成 Esc 后焦点恢复候选；本次在同一隔离 Playnite profile 的 `0.6.73+521e3b4e` 宿主中重查发现：Esc 后 F4 能重开，证明焦点已回到 ComboBox，但 Space 仍不展开。真实操作前后截图在 `host/`。因此补齐关闭态 Space 展开行为，不能把 F4 结果误记成 Space 通过。

## 本批实现候选

仅通知游戏范围 ComboBox 注册能接收已处理键事件的 `PreviewKeyDown`：Esc 继续按 WPF 正常路径关闭，并在关闭后把焦点还给可用的筛选框；下拉关闭时按 Space 明确展开并标记该键已处理；下拉打开时保留原有选择行为。筛选 Binding、游戏 ID 匹配、真实命令、选中状态、游戏选框、滚动系统及恢复保护均不变。没有改变视觉布局。

新增自动化断言在 Light/Dark、760×640 和减少动效窗口中检查 Esc 后焦点返回，再按 Space 展开且不改变当前选择。离屏用例不是实体输入证据。

## 自动化与静态证据

| 证据 | 结果 | SHA-256 / 限制 |
| --- | --- | --- |
| `tests/focus-before.trx` | 1/1 失败：预期 ComboBox，实际焦点为 Window | `3D7620435F55C57C815E8E44BD494599F7CD91A242FE21B14F3CC9019A8915E0` |
| `tests/focus-after-key-route.trx` | 2/2 通过 | `967162EC29A6685513663906F32587E0713DC704CAB9200CEBFEE8445C516462` |
| `tests/notification-class-final.trx` | 11/11 通过 | `A81EEE301BC71F570E1A0BA2580A51FC733983FFFD7CD05EDFA581E18381E6BE` |
| `tests/notification-inbox-precommit-smoke.trx` | SDK 8.0.423 / Release，11/11 通过、0 失败、0 跳过 | `C2530E3CFBC7ED47CB9D7B7B29679020D1F0F950CAB212B34747872557B7A25A`；程序集仍为父提交 `f76b3e23` |
| `tests/notification-inbox-31e4b7d7.trx` | 精确产品 SHA `31e4b7d7` 通知视图组 11/11 通过、0 失败、0 跳过 | `06EE5D7C45E0563CB7730B3C5AF2E338A662BC3A346DD5D4C31A001E339E3008`；不包含本次 Space 展开补齐 |
| 本次源码结构检查 | exit 0 | JSON/XML/YAML、XAML 语义/资源、C# 分隔符及交付守卫均通过 |
| WPF 技能静态审查（仅 `src/GameSaveCenter.Playnite`） | exit 0，27 个 XAML、0 错误、26 警告、158 信息 | 警告与信息为既有源文件项；全仓扫描曾把 `.tmp` 中 Playnite 内置主题计入，故以项目范围扫描记录 |
| 本次新增行为用例 | SDK 9.0.302 / Release，精确程序集 `0.6.73+ebe05f94e2d51ebcd6497365a072fb25ad5fc1a1`，11/11 通过、0 失败、0 跳过 | `tests/notification-inbox-space-reopen-ebe05f94-sdk9.trx` SHA-256 `A9AEED5BF77D695FAC0DD8D0FC2CCB0E99A89782E5E8016CA881468C478A2893`；控制台 `diagnostics/notification-inbox-space-reopen-sdk9.log` SHA-256 `4FC6495FC8C7B473824EC8142DDC2F5031261C25FA28D85EC3F7C1178B0866FD`。测试以 `-m:1 -nr:false --no-restore` 完成；此定向组不替代仓库基线 SDK 8 根入口全量 TRX |

## 可见 Playnite 宿主基线

Playnite 使用本轮隔离 profile `.tmp/comfort-task23-root-final-31e4b7d7/profile`，HostAuditSeeder 在 Playnite 库写入 32/32 条 `GSC Audit Synthetic` 游戏。没有导入平台库、真实游戏或存档；Worker 存档和媒体目标先改为 profile 内目录。可见通知页的当前游戏为 `GSC Audit Synthetic 001`，游戏范围下拉含“全部游戏”和“当前游戏”，通知记录为空。

根入口安装报告提供唯一 Worker pipe `GameSaveCenter.Worker.Isolated.be341f7966ef438a9e7896c31a039b63`。用提升权限的只读 `dashboard.get` 实测 `WorkerHealthy=true`、版本 `0.6.73.0`、build identity `0.6.73+521e3b4eb0cbe70afa4d412690521003d4246027`。该响应的 Worker 游戏计数为 0，因此这里只证明 Playnite 可见合成库和正确 Worker 宿主，未声称 32 条已同步进 Worker 数据库。

| 实体输入顺序（暗色、2040×1350 宿主窗口） | 观察 |
| --- | --- |
| 点击游戏范围 | 下拉实际显示“全部游戏/当前游戏”，见 `host/before-open-dark-wide.png` |
| 实际 Esc | 下拉关闭，见 `host/before-esc-closed-dark-wide.png` |
| 实际 Space | 下拉仍关闭；旧候选未达到场景预期，见 `host/before-space-still-closed-dark-wide.png` |
| 实际 F4 | 下拉可重新展开；证明键盘焦点可用于标准 ComboBox 操作，见 `host/before-f4-reopened-dark-wide.png` |

此批代码候选的最终实际宿主复测、深浅主题、窄窗、减少动效和目标 SHA 双 SDK workflow 仍待完成。当前系统只有 `DISPLAY1`，没有第二块物理 DPI 屏；真实跨屏场景待硬件具备后复核。

## 继续运行前的宿主退出阻塞

2026-12-05 CUA 已重新确认当前可见画面是旧版 `0.6.73` 的隔离 Playnite 通知页。按用户此前授权正常关闭此隔离实例后，Alt+F4 关闭了可见主窗口，但进程 PID `25240` 留在后台且 `MainWindowHandle=0`；Worker PID `28200` 仍从同一 profile 下的扩展目录运行。该 PID 的启动时间与 `host-launch.json` 的 Playnite 启动记录一致，可执行文件为 `D:\software\Playnite\Playnite.DesktopApp.exe`。CUA 用旧窗口 ID 重新获取时确认窗口已不存在。

随后对该 profile 发出的 `--shutdown --userdatadir` 参数调用没有正常退出 PID 25240，反而启动了两个标题为 `Startup Error` 的辅助 Playnite 进程（PID 20384、18668）；这两个由本次操作新建的辅助进程已分别通过 `CloseMainWindow()` 正常关闭。一次显式指定同一 profile 的普通启动请求也只产生 `Startup Error` 辅助进程 PID 2392，已正常关闭；CUA 未返回这些辅助窗口，因此没有向其输入。未结束 PID 25240 或 Worker。

最终 SHA `ebe05f94e2d51ebcd6497365a072fb25ad5fc1a1` 已推送且 `origin/main` 核对为同一 SHA。实际调用根目录 `GameSaveCenter-一键构建安装运行.cmd`（输出包含 `GameSaveCenter-Run.cmd` 的运行横幅），入口 PID 16436 **exit 1**。根入口先完成 C/D 空间预算检查，再由 `scripts/PlayniteHostIsolation.ps1` 的 `Assert-GscNoActivePlayniteProcesses` 因 PID 25240 / Worker 28200 拒绝；未构建、测试、发布、ZIP/PEXT 打包、安装或启动。单独本机 SDK9 定向回归 11/11 通过，但不冒充入口全量 TRX 或 SDK8 结果。原始 stdout 573 B、SHA-256 `6F835836AFD4B68127D881AD6A9FB066ED0707832649E76EC8F9DF282330FB40`；stderr 470 B、SHA-256 `47190271A91DC6E673D5F66BD1B2A2E113D930056795C7161CE6B38502D1B8CB`，位于 `artifacts/comfort-task23-final-ebe05f94/`。入口隔离模式在构建前检查进程，因此本轮不改写/绕过入口，也不把旧包当作候选验收。

workflow `windows-build.yml` run [#1745](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882) 在最后检查时仍运行中：基线 job [145362445344](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882/job/145362445344) 处于编译与测试；SDK 10.0.401 job [145362444623](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882/job/145362444623) 处于安装 SDK。尚未把 CI 记为通过。

在路径、来源、占用、reparse、Git 跟踪和 worktree 身份核实后，先清理第一次无单节点约束测试创建的 SDK 脚手架和空结果目录（53 B，C/D 余量不变）。单节点回归 TRX 与控制台已复制进本证据目录后，又核验并删除本次 SDK9 脚手架（53 B）和测试结果目录（18,230 B）；目标已消失，逻辑删除 18,283 B，C 盘余量前后均为 6,689,755,136 B，D 盘从 15,147,315,200 增至 15,147,335,680 B。保留隔离 profile、Worker 数据、旧包、首次启动诊断、根入口 stdout/stderr 和证据目录里的定向 TRX/日志；没有触碰其他任务输出。

## 门禁边界

已有父 SHA `521e3b4e` 的根入口 exit 0 与 workflow #1744 双 job 成功不验证本次源码改动。早先 Playnite 首次配置中的 IGDB 超时和 `Plugin can be loaded only once!` 崩溃诊断保留在原 `artifacts/comfort-task23-root-final-31e4b7d7/diagnostics/`；正常重启后主页与 Worker 曾可用，不把首次启动异常隐藏为通过。

## 2026-12-05 最终候选根入口复核

产品 SHA `ebe05f94e2d51ebcd6497365a072fb25ad5fc1a1` 已推送，`origin/main` 已核对包含该 SHA。第一次入口在完整回归后因 5 份 Task23 文档尚未提交而被 `scripts/package.ps1` 身份保护拒绝打包，exit 1；原始日志副本 `artifacts/comfort-task23-final-ebe05f94/diagnostics/root-entry-dirty-docs-exit1.log`，SHA-256 `E24E5BC53F2D58CF56FEFD7E0166A86B9CC030372C749638672B0A9AEB568C53`。该次根诊断位于 `artifacts/build-diagnostics/20261204T212630038Z-d78d2f17/`。

收起这 5 份跟踪文档后，以同一产品 SHA 再运行根目录 `GameSaveCenter-一键构建安装运行.cmd`；输出确认它调用 `GameSaveCenter-Run.cmd`。Release 构建 0 警告/错误。TRX 汇总来自 `artifacts/build-diagnostics/20261204T220131140Z-37e01b98/summary.json`：161 份 TRX、2,169 项，2,099 通过、0 失败、70 跳过、0 error/timeout/abort，计数不符 0；其中 Core 157/157，Playnite source 557/586（29 跳过），Worker 444/445（1 跳过），WPF 隔离组 941/981（40 跳过、158 类隔离运行）。

Worker 发布、ZIP/PEXT 与程序集构建身份均匹配 `0.6.73+ebe05f94e2d51ebcd6497365a072fb25ad5fc1a1`，六个程序集为 WorkerContracts、Worker、PluginContracts、WorkerCore、Plugin、PluginCore。ZIP 与 PEXT 均为 45,847,172 B，SHA-256 `4D069E1757D29BE4987353191F17DF34E02F273E87F1089F7692414730A9E30D`。入口在安装阶段尝试写入默认 `%APPDATA%\Playnite\Extensions`，被 Windows `Access denied` 拒绝，入口最终 exit 1；没有隔离安装目录、已安装程序集身份、新 Playnite 启动或主页私有 pipe 结果。完整原始日志副本 `artifacts/comfort-task23-final-ebe05f94/diagnostics/root-entry-default-path-install-exit1.log`，SHA-256 `16FE2FABBAEEC6B8566D16414E754637BAE066554BDF5ACBC6B516633EEE1466`。不能把 ZIP 中的程序集身份当作已安装身份。

该入口按路径、当前会话和无主窗口检查结束了旧隔离 Playnite PID 25240；其 Worker PID 28200 留在 `.tmp/comfort-task23-root-final-31e4b7d7/profile/Extensions/GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec/Worker/GameSaveCenter.Worker.exe`。Worker 没有独立的正常退出 IPC/CLI；`WorkerLauncher.StopOwnedWorker` 只持有并停止由该插件实例创建的子进程。已向用户询问是否授权在只读确认该 Worker 无活动任务后，仅结束此精确 PID并使用全新隔离 profile/扩展/Worker 目录重跑；未强杀或绕过入口保护。Task15、18、23 的实机操作仍待；没有第二块物理 DPI 屏。

同 SHA Windows workflow run [#1745](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882) 已到终态：基线 SDK job [145362445344](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882/job/145362445344) 与 SDK 10.0.401 job [145362444623](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882/job/145362444623) 均 completed/success。CI 成功不替代隔离安装和实际宿主证据。

清理只针对本批两份临时构建输出 `artifacts/gsc-b/34dc581b` 与 `artifacts/gsc-b/821c9716`：路径均位于仓库 artifacts，子树及路径链无 reparse point、Git 跟踪项、嵌套工作树或活动 build/test 进程，文档无引用。PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 后两路径均消失。逻辑删除 456,318,282 B；C 盘余量不变（6,688,600,064 B），D 盘增加 460,836,864 B（14,682,427,392→15,143,264,256 B）。保留两次正式构建诊断目录、入口完整日志、最新 ZIP/PEXT、包 stage、旧 profile/Worker 及引用证据。

## 2026-12-06 当前候选 Space 实际宿主复核

复用 Task30 的独立合成 profile `.tmp/comfort-task30-a56-upgrade/profile-host`，其插件安装、Worker 子目录、SQLite、测试输出与其他任务隔离。Playnite 窗口显示 GameSaveCenter 0.6.73 和 Worker 正常；同一 profile 的私有 pipe、66 款游戏与六程序集 `0.6.73+a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 身份已由[Task30 README](../task-30-upgrade-host-20261206/README.md)核对。当前游戏为 `GSC Task30 Same Name Synthetic`，通知页显示 0 未读，没有为验证而制造或标记通知。

实际操作顺序：通知范围保持“全部游戏”→打开下拉→按 Escape 关闭→按 Space。Space 后下拉重新显示“全部游戏”和“当前游戏”；popup 的 UIA 子树可见两项，焦点落在“全部游戏”。主窗口 UIA 仍只返回 `EmptyWindowAutomationPeer`，因此只记录弹层内的 UIA 项和可见焦点，不声称读屏器已验证。键盘重开结果截图为[实际 Playnite 截图](host/a56-space-reopened-task30-profile-20261206.jpg)，窗口 982×702，深色；配置已启用减少动效。没有改变通知过滤或数据库内容。

本次实机补上的是最终候选 Space 重开这一缺口；旧候选 Space 未打开、F4 可打开的深色宽窗截图仍作为前后对照保留。本次没有在同一宿主测浅色、760×640 窄窗和带通知批量范围，也没有第二块物理 DPI 屏；WPF 的 Light/Dark、760×640、减少动效自动化仍为 11/11，不能替代这些宿主操作。Task23 总体仍为“待验及原因”。最终产品身份和门禁复用 Task30 同 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的根入口 exit 0（2,170 项，2,112 通过、0 失败、58 跳过）及 Windows run [#1762](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321) 的基线 job [145807264720](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264720) 与 SDK 10 job [145807264886](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264886)，均 completed/success；本批仅补文档/截图，不重跑产品门禁。

## 2026-12-07 当前产品源码复跑

checkout `0ef719a62749bc138091dca8168c6b302e2fd277` 的 `src/tests` 与产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 无差异。SDK 9.0.302 / VSTest 17.14.1 / Release/net472，以当前 checkout SHA 作为 `GscBuildCommit` 复跑 `NotificationInboxViewBehaviorTests`：11/11 通过、0失败、0跳过。TRX `tests/notification-inbox-current-0ef719a6.trx`，19,022 B，SHA-256 `B71EB7588C42E3C2269D2DDC61C0C08FAC7B7626804FE466B19AF76CD09E6D62`。该自动化复核确认 Esc 后焦点恢复并由 Space 重开；现有 a56 可见宿主已记录深色宽窗同序列，但当时通知数据为空。Light/窄窗带数据宿主、另一物理 DPI 仍缺，Task23总项维持“待验及原因”。产品根入口和双SDK沿用 a56/#1762、87da/#1782既有结果；本批没有代码改动。

本批测试目录 `.tmp/comfort-task23-current-0ef719a6-tests` 为本次独立 `--artifacts-path`，320个文件、30,850,673 B；路径在仓库`.tmp`、无重解析点/跟踪文件/嵌套Git/文档引用/进程使用。精确 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 请求被自动审查在shell启动前拒绝，未删除且未尝试其他删除方式；逻辑删除0 B，目录保留。C/D余量由5,916,844,032 / 4,948,406,272 B变为5,907,402,752 / 4,916,215,808 B，变化−9,441,280 / −32,190,464 B，不归因于清理。

## 2026-12-07 当前集成 SHA 带数据宿主导航尝试

**清单场景、已有覆盖与缺口。** 对照[清单第 23 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：窄窗/窗口边缘打开通知筛选，Escape 关闭后焦点返回并由 Space 重开；还需检查其他 DPI 屏。已有自动化为 Light/Dark、760×640 DIP、减少动效下 11/11；a56 宿主曾在深色宽窗、空通知数据下验证 Space 重开。当前仍缺当前集成 SHA 的带数据通知页实机操作、浅色/窄窗矩阵和第二块物理 DPI 屏。

**隔离宿主身份。** 本次启动的是当前产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b` 的专属 Playnite profile `.tmp/comfort-task23-host-deadf5a0/profile`，独立 Worker 数据目录 `.tmp/comfort-task23-host-deadf5a0/worker-data`。ProfileId `6d4fc562-e376-43f6-92d6-325f8dc16033`、DeviceId `e027c5057ca14fd09e267f7ef3a0f62d`；请求管道 `GameSaveCenter.Worker.Isolated.Task23.deadf5a0.541ddc0c6f3247db8072715321c53b4a`，事件管道以 `.Events` 结尾。Playnite PID 17252 的命令行明确指向该 profile，Worker PID 4516 来自该 profile 的扩展目录。私有管道 `system.handshake` 与 `dashboard.get` 返回 WorkerHealthy、版本 `0.6.73.0`、身份 `0.6.73+ffb461dcfe92b969c5c2d11021599bced6ac6b6b`；主页报告 2 款游戏。没有操作真实库，也没有执行备份、恢复、云写或批量通知命令。

**实机尝试与结果。** Windows-MCP 双击 GSC 侧栏后实际打开深色首页，画面含 `GSC Audit Synthetic 001`、最近任务和 Worker 正常状态；Playnite 窗口为 1144×966 像素。随后尝试进入通知侧栏、打开失败任务及键盘操作，画面仍停留首页；没有确认输入由目标控件接收，因此不把它记成通知页交互成功，也不据此判断产品控件故障。Playnite 主窗口 UIA 仍为空 `EmptyWindowAutomationPeer`。当前截图仅证明合成首页可见：[实机首页截图](host/task23-current-deadf5a0-dashboard-20261207.png)，645,172 B，SHA-256 `A665153FF4E57641D23541470B0587ED12A55768F3D3B6969836AB3A3EB3A1B1`。Playnite `CloseMainWindow()` 返回 true；随后精确 profile 下 Playnite 与 Worker 进程均为 0。profile 保留供继续复核。

**门禁与状态。** 没有源码、测试、脚本或资源变化；产品身份沿用同 SHA `ffb461dc...` 的根目录一键入口 exit 0、TRX 2,171 项（2,113 通过、0 失败、58 跳过）及 Windows run [#1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 的基线与 SDK 10 两个成功 job。本批只补实机记录和截图，不重跑产品入口或重复触发 CI。Task23 总体仍为“待验及原因”；下一次复测应在此 profile 上直达通知页并完成真实 Escape→Space 操作，再补浅色/窄窗；未具备第二块实体显示器时保留跨屏场景待验。

**空间与留存。** 本批未删除文件，逻辑删除 0 B。截图占 645,172 B；隔离 profile、Worker 数据及本任务已有诊断保留，原因是仍需 Task23 复测。开始时 C/D 可用空间为 5,073,604,608 / 25,220,202,496 B，收尾时为 5,057,073,152 / 25,219,473,408 B，变化 −16,531,456 / −729,088 B；未执行清理，卷余量变化不归因于删除。

## 2026-12-08 当前源码通知键盘回归

对照[清单第23项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：通知筛选 Escape 关闭后焦点返回，再按 Space 重开；自动化还覆盖窄窗与深浅主题。checkout `fd4c849d7887c60e977aa56d786ae60a7df54c83` 的 `src/`、`tests/` 与集成产品 SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 完全一致。SDK 9.0.302 / Release / net472 当前 `NotificationInboxViewBehaviorTests` 为 11/11 通过、0 失败、0 未执行；自动化子场景“已实施并验证”。TRX [notification-inbox-current-fd4c849d-sdk9.trx](tests/notification-inbox-current-fd4c849d-sdk9.trx)，19,000 B，SHA-256 `59FEB3179DF122BF9A96344DE78224DBA107168EF6C5FC30D79898386B58A208`；原始控制台 [日志](diagnostics/notification-inbox-current-fd4c849d-sdk9-console.log)，5,198 B，SHA-256 `37B901B732B6C6125C525C032A367FDEF36EF95537C1915841855A10B341DAC8`。恢复阶段 NuGet 审计源 `api.nuget.org` 不可达产生 NU1900 警告；项目恢复、构建和测试仍完成，测试退出码0。

本轮 Windows-MCP 快速检查只看到 ChatGPT 窗口，桌面截图全黑；没有在当前产品 SHA 的可见 Playnite 中执行输入，也没有启动可能弹出首次配置的实例。既有 a56 深色宽窗 Escape→Space 宿主仅用于旧版空通知数据对照，不能替代当前 SHA 带数据操作。当前浅色、窄窗、减少动效带数据宿主与第二物理 DPI 仍“待验及原因”，Task23 总项维持“待验及原因”。当前产品 SHA `5c7161...` 的根入口 exit 0、TRX 2,171（2,101/0/70）、六程序集身份和 Windows run [#1822](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294) 双 SDK 成功记录沿用 Task24 同 SHA 证据；本轮无产品代码/测试/资源改动，不重跑入口。

测试输出 `.tmp/comfort-task23-current-fd4-tests` 共321个文件、30,865,947 B；TRX 的 `storage`/`codeBase` 指向该目录内测试程序集，因此保留输出以维持原始测试身份引用。目录及路径链无重解析点、Git跟踪文件或嵌套工作树，测试进程均已退出。逻辑删除0 B；开始测试时 C/D 可用4,787,724,288 / 23,048,658,944 B，批次收尾可用4,771,852,288 / 23,016,321,024 B；卷余量变化不归因于删除。保留测试程序集和诊断供本项追溯，其他任务输出未触碰。Task13冻结验收仍最后执行。

## 2026-12-07 FFB 当前源码通知行为回归

**场景与已有覆盖。** 清单第 23 项中的通知筛选 Escape 关闭、焦点返回、Space 重开已有 87da 自动化和 a56 深色宽窗空数据宿主证据；这次刷新到集成产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b`。当前 checkout 为文档提交 `aa1a153d12f153e46621434a193cf3e2844eace9`，执行前逐树确认 `src/tests` 与 FFB 完全一致。自动化子场景登记“已实施并验证”；真实通知页浅色/窄窗带数据输入仍未验，Task23 总项继续“待验及原因”。

**定向回归。** SDK 9.0.302、VSTest 17.14.1、Release/net472，筛选 `FullyQualifiedName~NotificationInboxViewBehaviorTests`：11 通过、0 失败、0 跳过。构建身份设置为 checkout SHA `aa1a153d12f153e46621434a193cf3e2844eace9`，Playnite 源码测试的仓库身份守卫通过。TRX 为 [当前源码回归](tests/notification-inbox-current-aa1a153d-sdk9.trx)，19,044 B，SHA-256 `746324F3C5B3C8D98FF4D9A38F1458448DCC07F9B58F490AB9920BCAAFB0E588`。还原期间 NuGet 漏洞数据源 `api.nuget.org` 不可达并产生 NU1900 警告；所需项目完成还原、构建和测试，没有测试错误。

**临时输出与门禁。** 独立输出 `.tmp/comfort-task23-current-aa1a153d` 共 326 个文件、30,868,528 B；路径链及子树无重解析点、Git 跟踪文件、嵌套 `.git` 或工作树，测试进程均已退出。已归档 TRX 中的 `UnitTest.storage`/`TestMethod.codeBase` 指向此目录的测试程序集；按引用保护保留该输出，不改写 TRX。没有执行删除，逻辑删除 0 B。C/D 可用空间由测试前 5,062,705,152 / 25,217,265,664 B 变为收尾 5,051,322,368 / 25,185,574,912 B，变化 −11,382,784 / −31,690,752 B；不归因于清理。仅为当前自动化证据，没有源码/测试/脚本/资源变更；产品根入口 exit 0、TRX 2,171（2,113/0/58）和 Windows run [#1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 两 SDK 成功沿用 FFB 同 SHA 证据，不重复运行入口。

## 2026-12-08 当前产品带数据宿主启动与捕获诊断

**场景、已有覆盖与缺口。** 清单第23项要求通知筛选 Escape 关闭后焦点返回、Space 重开，并补窄窗/边缘、深浅主题、减少动效和第二物理 DPI。当前 checkout 的通知行为组此前 SDK9 Release/net472 11/11 通过；a56 在深色宽窗、空通知 profile 已实际完成 Escape→Space，筛选弹层重新显示“全部游戏/当前游戏”。这些证据不覆盖当前产品 SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 的带数据实机组合；Task23 总项继续“待验及原因”。

**当前产品带数据 profile 与进程身份。** 为避免把任务间 profile 混用，从 Task23 自有 `.tmp/comfort-task23-host-deadf5a0` 合成夹具复制出新 profile，包含两款同名合成游戏、53 条通知及同批 Worker 数据副本；复制后的扩展目录、Worker 数据、SQLite、profile marker 和 IPC 均独立于源目录、真实库与其他活动任务。产品扩展文件从已核对为 `5c7161...` 的安装副本复制，目标全部 DLL/EXE SHA-256 与来源逐文件一致；Playnite `config.json` 指向新 profile 的 library，插件设置中的 Worker 路径指向本 profile。ProfileId `9ebe56d0-d81b-4ff1-a080-933afd3bb3c1`，Profile `.tmp/comfort-task23-current-host-5c7161ec/profile`，Worker 数据 `.tmp/comfort-task23-current-host-5c7161ec/worker-data`，请求管道 `GameSaveCenter.Worker.Isolated.Task23.5c.4779d73fb49e43e59459d8e2fa4ae5da`，事件管道为其 `.Events`。PID `29180` 的启动证据确认可执行文件 `D:\software\Playnite\Playnite.DesktopApp.exe`，命令行 `--startdesktop --hidesplashscreen --userdatadir` 精确指向该 profile。

**实际启动结果。** 当前 5c profile 的 `playnite.log` 到达 `PlayniteApplication:Application started`；CEF 随后在 `mojo\public\cpp\platform\platform_channel.cc:108` 记录 `Access denied (0x5)`，没有 `ExtensionFactory:Loaded plugin: GameSaveCenter` 行。启动屏幕采集只见桌面/ChatGPT，没有对应 Playnite 页；进程检查为零，没有 Worker 存活或私有 pipe 响应，也没有执行通知页输入。随后回退到 Task23 自有 FFB profile 验证代码等价路线，PID `1880` 启动也在相同 CEF 行因 `Access denied (0x5)` 退出。`git diff --name-only ffb461dc... 5c7161... -- src tests` 中没有 Task23 通知视图或其行为测试文件；这只证明相关代码未改，不把 FFB 启动诊断说成当前 SHA 宿主通过。

此前空白 profile 的首次配置向导由 Agent 实际点击“下一步”；日志记录从 `FirstTimeStartupWindowFactory` 继续到 `MainWindowFactory`，但该 profile 没安装 GameSaveCenter，黑帧/向导过程不计入产品 UI 验收。未导入真实游戏。未归档与 Playnite 窗口无法对应的桌面截图。六份未改写的原始 Playnite/CEF 日志收进[诊断 ZIP](diagnostics/task23-host-startup-diagnostics-20261208.zip)，ZIP SHA-256 `057C596AF735A328D08015BF36D257D9CC194FEB12A576AA5CBB6CF0B0E62BA0`；逐条校验 ZIP 条目流与原始文件 hash 一致：5c Playnite/CEF `71C728C8001A5422A0434BEFD5FC15172C241772C2D6584D87656CC2F5683438` / `75CEA406B705EB1A3E1B909D28558C012C3037630C39485D9B140B8A24355F0C`，FFB 对照 `CA221E48C6BF8951BD85E52AD3699A6253DBB57EB9CA240882AAB84CF3AD4C48` / `EF7307AACE1D62949F0668FD553896D3677F06393F22AAB8A0AFE0E6D3656312`，空白向导 `45E8AB897598D33123A4549EECEC4E9CDF9826E444D2234ABD33B692849B633E` / `BCCE38665DBCEEB549AC9E991B8254E95FBDE037B960F20D7C2E572A8D1D601E`；两份 profile manifest 作为同目录 JSON 保存。

**门禁与状态。** 本批只有宿主诊断和文档，没有源码/测试/资源/脚本变化；当前产品 SHA `5c7161...` 根目录一键入口已实际调用 `GameSaveCenter-Run.cmd`、exit 0，TRX 2,171（2,101 通过、0 失败、70 跳过），发布、ZIP/PEXT、安装及六程序集身份通过；同 SHA workflow [#1822](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294) 基线 job [146788796101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294/job/146788796101) 与 SDK10 job [146788795819](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294/job/146788795819) completed/success。自动化子场景“已实施并验证”；当前 SHA 带数据 Escape→Space、浅色、窄窗、减少动效与第二物理 DPI 仍“待验及原因”，Task23 不升格。Task13 冻结验收最后执行。

**清理与空间。** 新 Task23 当前产品 profile/Worker 副本共约 318,831,241 B，留作宿主诊断；旧 FFB profile 和本轮测试输出也保留其既有用途。空白首次配置 profile 原计 208 文件、54,270,475 B，日志已复制并验 hash 后尝试用 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 清理；在 CEF `browsercache\component_crx_cache\05a0956cca07bbffd12b19c0643cf519efe1b23f299ae7f6a5f036ef87f68d20` 遇到 Access denied，命令部分删除 3 文件、15,183 B 后失败。目标仍有 205 文件、54,255,292 B，0 重解析点、0 跟踪文件、0 嵌套工作树、0 活动 Playnite/Worker；不绕过访问拒绝，剩余 profile 留作启动诊断。清理前 C/D 余量 4,759,474,176 / 22,647,525,376 B，失败后 4,759,232,512 / 22,647,549,952 B；逻辑删除 15,183 B，卷净变化 C −241,664 B、D +24,576 B，不将卷波动都归因于删除。六份诊断日志进入已逐条 hash 核验的 ZIP 后，删除了诊断目录中重复的未跟踪文本副本 138,263 B；C 盘余量 4,759,625,728→4,759,625,728 B（0），D 盘 22,645,936,128→22,646,083,584 B（+147,456），ZIP内原始字节与隔离 profile 日志仍保留。

## 2026-12-09 当前源键盘行为适用性复核

**场景与源比较。** 对照[清单第23项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#23-编号)：通知范围筛选 Escape 关闭后焦点返回，再按 Space 重开；同时检查浅深主题、窄窗、减少动效及第二物理 DPI。可见宿主 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 与当前产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 的 `NotificationInboxView.xaml.cs` 键盘路由逻辑一致：当前差异只处理紧凑筛选布局/状态行高；XAML差异是通知列宽和摘要截断，未更换范围 ComboBox 或其焦点/键盘路由。

**已有证据与状态。** a56 深色宽窗实际宿主完成 Escape→Space，弹层列表显示“全部游戏/当前游戏”及焦点项；该 profile 通知数据为空，只作弹层键盘控制组，不证明批量/列表行为。Task30 checkout `bf791d62` 的 `src/tests` 与 4a9 一致，当前 `NotificationInboxViewBehaviorTests` 13/13 通过、0失败、0跳过；测试和当前源摘要在[Task30唯一记录](../task-30-upgrade-host-20261206/README.md#2026-12-09-当前产品源迁移与页面回归)。旧宿主顺序与当前键盘路由同源，因此 Escape→Space 子场景“已有证据满足”；当前浅色/窄窗带数据、减少动效可见操作和第二物理 DPI 仍“待验及原因”，Task23 总项不升格。

**边界。** 4a9 当前带数据宿主 CEF 在 `platform_channel.cc:108` 拒绝访问，插件未加载；现存 a56 截图不是 4a9 安装包。4a9 根入口历史在隔离 PID `40980` 预检 exit 1，未调用 `GameSaveCenter-Run.cmd`；Windows #1836 基线/SDK10 两 job 已 success。本轮未启动或操作 Playnite，也没有改产品/测试文件；仅更新现有源适用范围，Task13 冻结验收仍最后执行。

## 2026-12-11 d976 当前产品源键盘复核

**清单场景、已有覆盖与缺口。** 对照[清单第 23 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#23-编号)：通知范围筛选下拉关闭后焦点返回，并由 Space 重开；窄窗、窗口边缘、深浅主题、减少动效及另一物理 DPI 仍需实测。产品 SHA d976572588be93bda962a74082a775b1915e7c7f 的正式根入口测试分组 NotificationInboxViewBehaviorTests 为 13/13 通过、0 失败、0 未执行，其中 GameScopeRestoresKeyboardFocusAndSpaceReopensAfterEscape 在 Light 和 Dark 各通过一次。当前 NotificationInboxView.xaml 与该行为测试文件相对产品 SHA 4a9df01d816c199aabc16512746a4dd4fab77a75 未变化；这是精确当前产品 SHA 自动化证据，不是实体输入证据。

既有实际 Playnite 操作仍只覆盖 SHA a56db8a11e6f2a831a5ce600aac9b9daabb04f59 的深色 982×702 窗口：Escape 关闭通知范围下拉后 Space 再次打开，弹层 UIA 子树显示“全部游戏/当前游戏”，但通知记录为空。该历史宿主子场景“已有证据满足”；当前 SHA 带数据操作、浅色窄窗/减少动效实测和第二物理 DPI 屏“待验及原因”。本轮一次 Playnite 启动因没有继承隔离 Worker 环境变量而被排除在验收之外；没有执行通知、备份、恢复、媒体或导出写命令，具体进程与安全处置只在本轮 Worklog 记录，不另存第二份宿主证据。

**门禁与状态。** d976 的根目录 GameSaveCenter-一键构建安装运行.cmd 已确认调用 GameSaveCenter-Run.cmd 并 exit 0，根 TRX 2,184 项（2,114 通过、0 失败、70 跳过/NotExecuted）；Windows workflow [#1884](https://github.com/Nikilua/GameSaveCenter/actions/runs/48537465539) 的基线 job [149120491496](https://github.com/Nikilua/GameSaveCenter/actions/runs/48537465539/job/149120491496) 与 SDK 10 job [149120492160](https://github.com/Nikilua/GameSaveCenter/actions/runs/48537465539/job/149120492160) 均 completed/success。完整包、安装版本、六程序集身份和隔离宿主诊断只引用[Task18 d976 唯一根门禁记录](../task18-calendar-isolated-host-870ee-20261206/README.md#2026-12-10-最终产品-sha-d9765725-24-dip-与完整门禁)。本批无产品文件变化，不重复运行入口、测试或 CI；Task23 总体保持“待验及原因”。
