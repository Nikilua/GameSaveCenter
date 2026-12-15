# Task1–3 当前 SHA 可见宿主与 Worker 管道复核

日期：2026-12-10。对照清单[第1–3项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)。本记录只维护本次隔离宿主证据；产品构建、完整 TRX、安装与 CI 身份继续复用 Task18 README 的 SHA 545 记录。

## 本次结果

当前隔离 Playnite profile `.tmp/comfort-task1-3-current-a45723b7-20261210/profile` 已由我完成首次配置并自行关闭启动后的 GameSaveCenter 设置窗口；随后在普通用户会话中可见 GameSaveCenter 首页。窗口底部显示 Worker 正常。该宿主截图是仓库 `real-host-audit.ps1` 在真实 Playnite 嵌入页面取得的，原始截图为 1970×1347 像素、DPI 1.5；本文件保留[首页图](host/dashboard-overview.png)，SHA-256：`20857FC3831A93915EE7C44BFA61617BAF864D1068BAACE7D1B0550C1239A68B`。它显示“先完成环境准备”和空的最近任务，不能证明已有存档或通知。

通过当前 profile 的私有管道 `GameSaveCenter.Worker.Isolated.Task1to3.a457.d20b2a1c5446411ea7c8c2b84520210a` 发出只读 `dashboard.get`，响应 `Success=true`、`workerHealthy=true`，Worker 版本 `0.6.73.0`、构建身份 `0.6.73+a45723b718400e371a629509a7b1421d6f8b2538`、`managedGames=2`、`matchedGames=0`、`unknownGames=2`。管道由当前 Playnite profile 使用的 Worker 响应；这不是 UIA 读屏证据。受限字段摘要见[Worker dashboard](host/worker-dashboard.json)，播种清单见[profile manifest](host/synthetic-library-manifest.json)。

隔离 Worker DB 只读检查为 `integrity_check=ok`，有 2 条游戏记录、0 个备份版本、0 条媒体、0 条通知和 0 项任务。Playnite 侧播种清单的 ID 为 `gsc-ui-audit-r23-04-0001/0002`、名称为 `GSC Audit Synthetic 001/002`；Worker DB 对应记录使用另一组 GUID，名称也不是同名。仓库 `scripts/seed-comfort-a2c-host.py` 是依赖固定 A2C 游戏 ID、既有差异备份和媒体行的后处理脚本；当前 Worker DB 不具备这些前置条件，因此没有运行该脚本，也没有手工补写数据库伪造操作结果。

**只读隔离路径复核（2026-12-10）。** Worker `audit_log` 中的设置更新记录表明，此 profile 的备份目标仍为用户默认 Documents 位置，不在仓库 `.tmp` 内。检查时备份版本、媒体和任务仍均为 0；没有调用备份、恢复或导出命令。该 profile 只保留为首页/Worker 健康基线，不能用于后续数据操作。若继续清单1–3，须新建独立 profile，并在 Worker 首次启动前将备份目标设为该 profile 专属 `.tmp` 目录，再验证设置与私有 pipe；本次摘要见[备份目标隔离检查](host/backup-target-safety.json)。没有检查或改动用户 Documents 目录。

## 场景、已有覆盖与缺口

| 编号 | 本文件场景与已有覆盖 | 当前缺口 | 状态 |
| --- | --- | --- | --- |
| 1 | 两款同名合成游戏、双目录差异、3 张截图和 1 个离线媒体。历史 `a3c3f4cf` 实际宿主有合成游戏、媒体及路径证据；本次只证明当前 SHA 下可见首页、2 个普通合成游戏与 Worker 健康。 | 当前 profile 不是所需夹具：Playnite/Worker ID 不匹配、游戏不同名、没有目录差异、备份或媒体。 | **待验及原因** |
| 2 | 键盘交换 A/B、通知已读只影响当前游戏，以及排序第三张截图并导出。历史宿主的比较结果为 0 新增/2 修改/0 删除/+28 B，PNG 956×295、21,327 B、SHA-256 `612F8CF736D5BB892830B13490C6240A35759E54593A07E6D2AE57AD2D604F6E`。 | 当前没有差异备份、媒体或通知；本次未执行 A/B、已读范围、键盘排序或 PNG 导出。 | **待验及原因** |
| 3 | 历史页打开时后台收到 GameStopped 新版本提示，并保持旧版本选择、页面计数更新且同名游戏不串页。既有 R11 `41/41` 与 Task28 事件行为组 `44/44` 覆盖相应源码路径；根入口中的空闲心跳 `NotExecuted` 不算通过。 | 当前宿主无历史版本、没有配置可触发的保存路径，也未发生 GameStopped 备份；没有后台提示、旧选择保护或同名隔离的当前宿主结果。 | **待验及原因** |

当前“可见 GameSaveCenter 首页 + Worker 私有管道身份/健康”基线子场景：**已实施并验证**。这不升格 1–3 总项。旧 SHA 的数据操作仍为有用历史覆盖，但产品源/事件传输有后续变化，不能代替本 SHA 的实际操作。

## 构建、运行、门禁与清理边界

本次 ad-hoc `real-host-audit.ps1` 以 `-SkipInstallTests` 运行，脚本 exit 0，构建并安装了隔离扩展/Worker，随后进入 Playnite；它不是根目录产品交付门禁，跳过测试不计作测试通过。它使用产品代码未变的文档提交 `a45723b718400e371a629509a7b1421d6f8b2538`。产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7` 的完整一键入口 exit 0、TRX 2,184（2,114 通过、0 失败、70 NotExecuted）、ZIP/PEXT、版本与六程序集身份，以及 Windows run [#1869](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544) 两个成功 job，唯一记录仍见[Task18 README](../task18-calendar-isolated-host-870ee-20261206/README.md)。本批没有源码、测试、资源、脚本或打包变化，因此不重跑完整入口或 CI。

当前 Playnite profile、运行环境和本批正式诊断仍在使用，均保留；没有删除文件。ad-hoc 输出位于 `artifacts/ui-host-audit-task123-a45723b7-20261210-retry2`，首次配置失败诊断位于 `artifacts/ui-host-audit-task123-a45723b7-20261210-retry1`。Task13 冻结验收仍留在最后。

## 2026-12-10 当前产品 SHA 7a2d 自动化与可见宿主边界

**对应场景与已有覆盖。** 清单第1–3项的完整数据场景与历史证据仍见本 README 前文。a45723b7 隔离profile只显示两款名称/ID不匹配的合成游戏，Worker DB为0备份版本、0媒体、0通知、0任务；且其备份目标仍是用户 Documents，因此该profile只作只读首页基线，未用于写入。当前精确产品 SHA 7a2d6343 的全量根入口TRX中，PlayniteGameStartedSubscriptionTests、SessionNotificationAccumulatorTests 与 TaskNotificationDeduperTests 合计15/15通过，Worker GameSessionCoordinatorSourceTests 1/1通过；完整入口计2,184项（2,114通过、0失败、70跳过）。这些自动化验证订阅、累积和去重，不会产生实际后台GameStopped新存档。根TRX摘要、测试分组和命令输出的唯一当前源存档由Task18 README指向。

**当前宿主尝试与缺口。** 7a2d根入口启动的隔离profile位于 .tmp/comfort-task18-root-7a2d6343-20261210/profile，根报告列有专属Worker目录和私有pipe；Playnite初始启动出现CEF platform_channel 拒绝访问(0x5)。Windows-MCP的窗口/UIA枚举报告Playnite窗口，但同一轮可见屏幕仍是Brave；没有看到GameSaveCenter、没有私有pipe dashboard响应，也没有执行备份、恢复、A/B、已读范围、PNG导出或GameStopped操作。对该精确profile的官方 --shutdown helper exit 0并确认Playnite进程退出；未强制结束。宿主图像与目标窗口不一致的原因未定位，因此不把这次记作实机验证。

**当前源码自动化补充。** 与产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7` 相同的源码/测试（核对 `545180e..7c00f385` 的 `src`、`tests` diff 为空）另有定向回归：Playnite `SessionNotificationAccumulatorTests` 4/4，Worker `GameSessionCoordinatorSourceTests` 与 `ProtectionPromptPersistenceTests` 合计3/3，共7/7通过、0失败、0未执行。TRX唯一副本分别为[Playnite 4/4](tests/current-source-545-20261210/playnite-current-head-7c00.trx)和[Worker 3/3](tests/current-source-545-20261210/worker-current-head-7c00.trx)。同目录的 `worker-stale-17141-identity-failure.trx` 保留一项旧程序集身份不匹配诊断（2通过、1失败、0未执行），不计入当前源通过数。自动化仅覆盖订阅/会话聚合/持久化源码路径，不产生真实后台 GameStopped 新档，也不证明宿主提示、旧选择保持、计数更新或同名隔离。

因此第1、2项所需同名双游戏/差异/媒体/通知与键盘数据操作仍缺；第3项没有后台GameStopped产生新档时的提示、旧选择保护、计数更新和同名隔离结果。三项继续“待验及原因”。当前SHA完整根入口、六程序集安装身份和run #1882双SDK门禁的唯一报告见[Task18最终SHA记录](../task18-calendar-isolated-host-870ee-20261206/README.md)。Task13冻结验收仍最后执行。

## 2026-12-10 最终产品 SHA d9765725 当前宿主复核

对照[清单第1–3项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：最终产品SHA `d976572588be93bda962a74082a775b1915e7c7f` 的隔离根入口已完成构建、TRX、发布、ZIP/PEXT、安装和六程序集身份核验；但Playnite启动阶段CEF `platform_channel.cc:108` 报 Access denied (0x5)，没有当前SHA的可见GSC主页、Worker dashboard或私有pipe响应。完整唯一根入口/CI/日志身份见[Task18最终SHA记录](../task18-calendar-isolated-host-870ee-20261206/README.md#2026-12-10-最终产品-sha-d9765725-24-dip-与完整门禁)。

因此第1项仍缺同名匹配合成游戏、差异版本、媒体与主页真实操作；第2项仍缺当前SHA键盘A/B、已读范围与PNG导出；第3项仍缺当前SHA后台 `GameStopped` 新档提示、旧选择保持、计数更新及同名隔离。当前SHA通知订阅/累积/去重自动化15/15、Worker协调1/1，以及R11/Task28事件相关覆盖都不产生宿主写入事件；空闲心跳 `NotExecuted` 不计通过。三项总状态均为“待验及原因”。a457首页与Worker健康仅是此前基线，数据集及备份目标缺口不因新包安装而消失；不对真实库写入。Task13冻结验收仍最后执行。


## 2026-12-11 当前产品 SHA 17324e4f 隔离宿主启动复核

对照[清单第1–3项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：本轮新profile为`.tmp/comfort-task1-3-host-17324e4f-20261211/profile`，不触碰真实Playnite库。第一次启动出现CEF `mojo platform_channel.cc:108 Access denied (0x5)`和Playnite Startup Error恢复提示；按隔离profile恢复流程自行选择安全模式后，仅出现2040×1350黑帧窗口，没有GSC、Worker或私有管道dashboard。用同一 profile 复用Task18已安装的64款合成库重启，PID 30120在8秒内退出；`cef.log`再次记录CEF Mojo Access denied，`playnite.log`另有GPU供应商WMI拒绝访问。没有将该次重启记作宿主验证。

新profile的`real-host-audit.ps1`重试使用SDK 8.0.423 Release、`-SkipInstallTests`：构建0警告/错误，安装扩展0.6.73；Runner等待真实`DashboardView.Loaded` 90秒后exit 1。安装程序集带文档HEAD身份`155b470bb94dfae8b44da34c93d8014336cd1c52`，但`src/`和`tests/`逐文件匹配产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72`。`-SkipInstallTests`没有测试结果、不能算测试通过或产品门禁。UI Automation启动对话框及选择记录见[结构化诊断](host/startup-dialog-uia-17324e4f-20261211.json)；Runner、CEF和窗口诊断原件位于本地`artifacts/task-01-03-host-17324e4f-20261211*`。

| 清单项 | 场景、已有覆盖与当前缺口 | 状态 |
| --- | --- | --- |
| 1 | 两款同名游戏、双目录差异、3张截图和离线媒体。历史`a3c3f4cf`有过真实宿主路径/媒体证据；SHA `17324e4f`的Task18宿主确实可见64款合成游戏和Worker健康，但当前游戏无存档版本。新profile未显示GSC，仍缺匹配ID、差异备份、媒体与真实主页操作。 | **待验及原因** |
| 2 | 键盘交换A/B、仅当前游戏通知已读、第三张截图上移并导出。历史比较结果0新增/2修改/0删除/+28 B，PNG 956×295、21,327 B；当前宿主没有版本、媒体/通知数据，也未执行这些操作。 | **待验及原因** |
| 3 | 历史页打开时后台GameStopped产生新档提示，旧选择保持、计数更新且同名游戏不串页。当前源自动化覆盖已见于既有R11 41/41、Task28事件组44/44与订阅/累积/去重15/15、Worker协调1/1；这次没有Worker运行或游戏停止事件，不能证明UI提示和选择保护。 | **待验及原因** |

精确产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的根入口、六程序集安装与Windows run #1890两SDK job已在[Task18唯一README](../task18-calendar-isolated-host-870ee-20261206/README.md)记录；本批只有文档/宿主尝试，不重跑产品门禁。隔离profile、当前可用安装和CEF/Runner诊断保留，以便继续复查启动边界。

本轮清理仅删除空测试TEMP目录`.tmp/comfort-task1-3-host-17324e4f-20261211/test-temp-retry2`：删除前绝对路径在仓库`.tmp`内、0文件/0逻辑字节、0重解析点、无Git跟踪项、非工作树、无文档引用且无相关进程。使用PowerShell `Remove-Item -LiteralPath -Recurse -Force`后确认路径消失；逻辑删除0 B，C盘余量变化0 B，D盘增加8,192 B。profile、正式诊断、可用包和其他任务未清理。

## 2026-12-11 6d5a6717 首次配置后的宿主复核

**场景、已有覆盖与缺口。** 继续本 README 的第1–3项场景：同名双游戏/差异、键盘A/B与通知范围/PNG导出、后台 `GameStopped` 新档提示及旧选择保护。6d5a根TRX自动化覆盖仍为R11 41/41、会话累积4/4、Worker协调1/1、提示持久化2/2；这些用例不产生合成宿主数据或真实后台事件。Task15画廊按钮外观继续引用唯一9项合成宿主图，见[Task15实机证据](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，未触碰真实库。

**当前隔离profile实测。** 对 `.tmp/comfort-task18-visible-6d5a6717-20261211/profile` 进行只读身份核对：Playnite PID 38576 的可执行路径为 `D:\software\Playnite\Playnite.DesktopApp.exe`，命令行与该profile匹配。`playnite.log` 记录首次配置窗口关闭，随后加载 GameSaveCenter 0.6.73并显示主窗；`extensions.log` 最近修改时间14:39。Worker PID 36328 来自该profile的 `Extensions\GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec\Worker\GameSaveCenter.Worker.exe`，`worker-launch.log` 显示版本0.6.73.0及build identity `0.6.73+6d5a6717a59739e07652e5a071f01ecaacad2e75`。Worker DB文件位于profile/GameSaveCenter下。没有发送 `dashboard.get`，因此不把Worker进程存在等同于私有管道/主页健康响应。

Windows-MCP通过PID与profile双重匹配恢复Playnite窗口；屏幕截图的Playnite主窗内容区为黑帧，未显示可操作的GSC页面。`cef.log`本轮没有Mojo `Access denied`，但记录 `GetGpuDriverOverlayInfo: Failed to retrieve video device`、`Unable to get gpu adapter` 与网络TLS握手失败；和根入口先前Mojo拒绝访问诊断分开看待。没有运行合成Library Seeder，没有备份/恢复/导出或 `GameStopped` 操作，因此第1–3项仍无本SHA带数据可见操作证据。

**关闭与保留。** 官方 `Playnite.DesktopApp.exe --shutdown --userdatadir <profile>` helper exit 0；在0.9秒内观察到Playnite PID 38576与Worker PID 36328均已退出，未强制结束。隔离profile、日志和Worker数据保留以供后续启动/播种复核；本批没有删除文件，逻辑删除0 B。接续开始时C盘可用空间为5,542,330,368 B、D盘20,349,157,376 B；文档/验证完成前最后一次读取为C盘5,536,976,896 B、D盘21,072,445,440 B，差额分别为-5,353,472 B和+723,288,064 B。期间没有本批文件删除，卷余量变化不归因于Playnite退出或文档修改。无真实profile写入。1–3继续“待验及原因”。

## 2026-12-11 当前产品 SHA 6d5a6717：Task1–3 最新宿主边界

**场景、已有覆盖与缺口。** 按清单第1–3项：第1项要两款同名合成游戏、双目录差异、3张截图和1个离线媒体；第2项要键盘往返A/B、只对当前游戏设已读，以及第三张截图上移并导出；第3项要历史页打开时后台 `GameStopped` 产生新版本提示，保留旧选择、更新计数且同名游戏不串页。历史 `a3c3f4cf` 的数据操作和 `87da` 的旧SHA宿主仍仅作历史证据。当前产品SHA `6d5a6717a59739e07652e5a071f01ecaacad2e75` 根TRX中 `R11HistoryTimeNavigationBehaviorTests` 41/41、`SessionNotificationAccumulatorTests` 4/4、Worker `GameSessionCoordinatorSourceTests` 1/1、`ProtectionPromptPersistenceTests` 2/2通过。自动化覆盖到达新版本仅按游戏ID触发历史重载、头部插入一次后保留旧选择、待阅版本提示和会话任务汇总；它不产生Playnite后台停止事件或数据宿主结果。测试总数、安装身份和双SDK门禁只在[Task18唯一README](../task18-calendar-isolated-host-870ee-20261206/README.md)维护。

**当前隔离宿主。** 根入口建立的 profile `.tmp/task18-root-6d5a6717-20261211/profile` 在启动时记录 CEF Mojo `platform_channel.cc:108 Access denied (0x5)`，未观察到 Worker私有管道/dashboard响应。随后新建 `.tmp/comfort-task18-visible-6d5a6717-20261211/profile`，从该SHA安装副本复制扩展，Worker目录和私有pipe均独立；Windows-MCP启动的Playnite PID `38576` 在 `playnite.log` 中停于 `FirstTimeStartupWindowFactory`。本轮没有取得GSC主页或数据操作画面，没有Worker响应，没有播种或触发后台 `GameStopped`，也未对真实profile执行任何写入。新profile/进程留待后续短时桌面复核；当前宿主仍不通过。

| 清单项 | 当前 SHA 自动化、旧宿主证据与实际缺口 | 状态 |
| --- | --- | --- |
| 1 | 自动化和旧 `a3c3f4cf` 宿主不能代替当前同名双游戏、差异版本、截图/离线媒体及主页命令操作；当前新profile没有合成数据。 | **待验及原因** |
| 2 | 历史PNG结果仍为0新增/2修改/0删除/+28 B；当前SHA没有键盘A/B、通知范围和PNG导出的可见数据宿主证据。 | **待验及原因** |
| 3 | 当前R11/会话自动化子场景“已实施并验证”；当前profile没有Worker响应或GameStopped运行事件，未观察新档提示、旧选择保持、计数变化和同名隔离。 | **待验及原因** |

Task13冻结验收仍留在最后执行；下一次桌面释放后先完成当前profile首次配置和主页/私有pipe核对，再按独立隔离数据路径继续任务1–3，不复用旧Worker数据库。

## 2026-12-11 当前 SHA 第二次可见启动尝试

**场景、已有覆盖与缺口。** 对照清单1–3：第1项要同名双游戏、目录差异、截图和离线媒体；第2项要键盘 A/B、按游戏范围设已读、调整截图并导出；第3项要历史页打开时后台 `GameStopped` 新档提示、保留旧选择、刷新计数并隔离同名游戏。历史 `a3c3f4cf` 的操作、10,139 条数据旧宿主仍只作历史证据；当前产品 `17324e4f` 的 Task18 64 款主页/Worker 健康也没有可操作存档版本。此次重新使用隔离 profile `.tmp/comfort-task1-3-host-17324e4f-20261211/profile`，没有碰真实库。

**实际宿主观察。** Windows-MCP 通过 Playnite `--startdesktop --hidesplashscreen --userdatadir` 启动 PID 3204；`playnite.log` 记录 GameSaveCenter 0.6.73 与 UI Audit Seeder 均已加载、库数据库已打开。屏幕捕获显示 Playnite 区域为黑帧，UI Automation 只返回 `EmptyWindowAutomationPeer`（2040×1350），没有可用的页面控件；这次没有执行备份、A/B、通知已读、PNG 导出或游戏停止操作。此手动启动没有出现 CEF Mojo fatal，但先前 Runner bootstrap 的 `Access denied (0x5)` 仍由上一节保存；两种启动证据分开记录。

Runner retry2 的 `runner-metadata.json` 显示播种扩展运行清单未观察到；Worker 数据目录 `profile/GameSaveCenter` 有 0 个普通文件，没有 Worker 数据库或可读私有 dashboard。`seed-comfort-a2c-host.py` 还要求固定 GUID 游戏、备份和媒体行齐全，现状不满足前置条件，因此没有运行，也没有直接写数据库伪造操作结果。

**关闭与保留。** 关闭本轮隔离实例时，启动错误进程 PID 34552 的窗口经正常关闭后退出。官方 `--shutdown --userdatadir` helper 返回 exit 0，但其目标 Playnite PID 3204 仍在且 `MainWindowHandle=0`；`CloseMainWindow()` 返回 false。没有强制结束。当前 profile 与启动日志保留，不能作为可操作宿主；其余数据操作和 GameStopped 提示仍为“待验及原因”。该实例没有触发本批清理，避免删除可能仍被进程引用的 profile。桌面已恢复到用户原开发窗口。

产品代码/测试与产品 SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 无变更。本批仅补记宿主观察，复用 Task18 README 中同 SHA 的根入口 exit 0、TRX 2,184（2,114通过、0失败、70跳过）、安装/六程序集与 Windows #1890 两 SDK 成功记录；没有把启动观察当作安装运行门禁。第1–3项继续“待验及原因”，接下来继续可独立验证的稳定性批次，Task13仍最后。

## 2026-12-11 隔离宿主可见复核

当前产品实际呈现首页，私有 Worker 返回两款通用合成游戏。随后列宽保存遇到共享冲突，另见[实机崩溃与修复候选](column-layout-sharing/README.md)。同名游戏和差异存档仍待验。

## 2026-12-14 当前SHA 7e7d8be8续验

当前产品SHA上真实同名库ID、独立目录和B备份已核实；随后A请求返回无变化、数据库却把相同B归档再关联至A，隔离Ludusavi规则仅配置source-b，不能视为A独立保存场景。当前数据库有两条不同游戏ID未读通知，屏幕操作与后台GameStopped提示仍缺。完整碰撞摘要、证据图、根入口/CI身份及逐项缺口见[当前SHA续验记录](current-7e7d8be-20261214/README.md)及[same-name-collision-summary.json](current-7e7d8be-20261214/same-name-collision-summary.json)。Task1–3仍“待验及原因”。

## 2026-12-15 当前产品 SHA 652dcc03 带数据宿主续验

对照[清单第1–3项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)。本节是 `652dcc0340caef524f919756a5a1fd875ba9922b` 产品包在隔离profile中的可见Playnite证据；不把旧 SHA 截图、自动化或离屏结果冒充本次宿主操作。profile位于 `.tmp/comfort-task1-3-host-652dcc03-20261215/profile`，合成库、Worker数据、扩展和导出目录都在该profile内。

| 清单项 | 本次宿主结果、既有覆盖与缺口 | 状态 |
| --- | --- | --- |
| 1 | 场景要求两款同名游戏、双目录差异、3张截图和离线媒体。游戏选框实显两个同名项及Playnite ID：B `cd479d68-2b4b-4085-b372-eb7f0e08945a`、A `6ec8cc6a-72c2-4b79-835b-701b5c982a9b`；B历史页显示4个版本，画廊加载3/3张场景图，离线媒体预览可见。既有 `GamePickerViewModelTests.SameNameItemsRemainDistinctAndSelectionUsesPlayniteId` 覆盖同名稳定ID选择。缺口仍是独立A备份：上一轮检查发现隔离Ludusavi只配source-b规则，A请求把B归档再次索引；因此本批不声称A/B备份数据隔离通过。根门禁已验证隔离Worker私有dashboard；本节未在同名数据profile单独读取dashboard或分别执行独立A/B主页操作。证据：[同名选框](current-652dcc03-20261215/task1-same-name-game-picker-ids.png)、[离线媒体预览](current-652dcc03-20261215/task2-offline-gallery-media-preview-capture2.png)、[B历史](current-652dcc03-20261215/task3-history-b-live-four-versions.png)。 | **待验及原因** |
| 2 | 场景要求键盘展开差异目录、A/B交换、仅当前游戏通知已读、第三张截图上移并导出。当前宿主完成A/B交换并显示source-a/source-b两目录，单条B通知已读后A同名项和全局项保持未读；三张进度图按场景2→3→1重排，预览显示3张并成功保存PNG。自动化仍有通知范围用例 `NotificationInboxFilterTests.CurrentGameScopeUsesStableIdAndExcludesSameNameGamesAndGlobalRecords`、`NotificationInboxReadActionsTests.MarkVisibleCurrentGameSnapshotExcludesSameNameGameAndGlobalRecords`。目录展开状态有实机图，但操作来源未留证，不能确认是键盘。导出文件956×272、12,809 B，SHA-256 `C29575F93084578A6274F023A211FAEA82CA998AFE709B7305E95FD017CEAD68`；前后图和PNG均在本目录。独立A/B数据夹具缺口也限制比较结论。 | **待验及原因** |
| 3 | 场景要求历史页打开时后台 `GameStopped` 产生新档提示，旧选择保持、计数更新且同名游戏不串页。`R11HistoryTimeNavigationBehaviorTests.ArrivalAtTheTopInsertsOnceWithoutResettingExistingRows` 与 `SessionNotificationAccumulatorTests.SameSessionEmitsFinalSummaryOnlyOnce` 是既有自动化覆盖。宿主图一组显示版本数从1变2且出现新行，但新行被选中；另一张截图显示4版本时旧24分钟前行处于选中态，无法确认两者属于同一事件序列。独立提示弹窗/通知及重复触发抑制没有明确实机证据，故不以列表新行替代提示验收。见[新行计数](current-652dcc03-20261215/task3-history-after-game-stop-page1.png)、[旧行选择状态](current-652dcc03-20261215/task3-active-history-kept-old-selection-after-game-stop.png)。 | **待验及原因** |

有效宿主图按场景索引：Task1的[同名游戏ID](current-652dcc03-20261215/task1-same-name-game-picker-ids.png)、[离线媒体预览](current-652dcc03-20261215/task2-offline-gallery-media-preview-capture2.png)和[B历史列表](current-652dcc03-20261215/task3-history-b-live-four-versions.png)；Task2的[A/B交换与目录差异](current-652dcc03-20261215/task2-compare-ab-swapped.png)、[展开目录状态](current-652dcc03-20261215/task2-compare-directory-keyboard-expanded.png)、[标记已读前](current-652dcc03-20261215/task2-b-notification-selected-before-mark-read.png)、[只读B后A与全局仍未读](current-652dcc03-20261215/task2-b-read-a-unread-global-remains.png)、[剩余全局未读](current-652dcc03-20261215/task2-global-unread-after-single-read.png)、[重排预览](current-652dcc03-20261215/task2-progress-gallery-preview-scene2-scene3-scene1-visible-host.png)、[保存成功状态](current-652dcc03-20261215/task2-progress-gallery-export-saved-toast-visible-host.png)和[导出PNG](current-652dcc03-20261215/task2-progress-gallery-export-scene2-scene3-scene1.png)；Task3的[1版本基线](current-652dcc03-20261215/task3-history-page1-before-game-stop.png)、[新行计数状态](current-652dcc03-20261215/task3-history-after-game-stop-page1.png)、[4版本列表](current-652dcc03-20261215/task3-history-b-live-four-versions.png)和[旧版本选择状态](current-652dcc03-20261215/task3-active-history-kept-old-selection-after-game-stop.png)。目录展开图只证明展开后的实际宿主状态，未独立记录键盘输入来源。

本轮有效截图与导出文件在 `current-652dcc03-20261215/`，几张2,993 B或6,109 B的小文件为黑帧/无效捕获，不引用。PNG导出结果由隔离profile复制到证据目录后逐字节SHA-256一致。当前截图显示Worker状态正常；Task1要求的根入口私有管道/dashboard读数沿用根门禁证据，不等同于本节另一次主页命令操作。

产品SHA `652dcc0340caef524f919756a5a1fd875ba9922b` 的根目录一键入口安装运行ID为 `20261214T171942134Z-5111e2c3`，调用 `GameSaveCenter-Run.cmd` 并exit 0；TRX 2,185（2,115通过、0失败、70跳过/未执行），ZIP/PEXT、隔离安装0.6.73、六程序集身份与隔离Playnite/私有Worker主页读取均通过，完整报告见[Task18同SHA门禁](../task18-calendar-isolated-host-870ee-20261206/README.md#2026-12-15-最终-sha-652dcc03可见-playnite-浮层复核)。Windows [run #1925](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241) 的基线SDK [job 151851370474](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241/job/151851370474) 和SDK 10 [job 151851371111](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241/job/151851371111) 均completed/success。此批没有源码、测试、脚本、资源或打包改动；本节仅记录宿主和证据，沿用该产品SHA门禁，不为文档提交重跑。

## 2026-12-15 合并版后台提示与独立双游戏

产品 `e7abb14d4585648d33850e153c7131110711a2c3` 的隔离 Playnite 使用同名双游戏、独立源目录和独立 Ludusavi 规则。私有 Worker 握手身份为 `0.6.73+e7abb14d4585648d33850e153c7131110711a2c3`，主页返回 2 款游戏、3 个版本。A/B 各自备份成功；B 真实游戏停止后生成差异备份及退出摘要。关闭 B 自动策略后再次退出，Worker 写入识别成功和提示时间；重复会话停止返回未停止，未产生第二次提示。桌面未观察到三选一对话框，后台记录不能证明玩家看到了提示。

源码复核发现，主页未打开时 `ChooseAsync` 直接返回“以后再说”。本批使用 SDK 的自定义选项显示三个真实选择，保留主页内嵌对话层。默认与取消均为“以后再说”，未知结果不更改策略。SDK 8.0.423 定向测试 2/2 通过、0 失败/0 跳过。新实现的可见宿主对话框及选择持久化仍待核验。原始测试为本批隔离构建的 `prompt.trx`。未确认键盘输入来源、浅色和减少动效的完整宿主矩阵，任务 1–3 保持待验。任务 1 的独立备份、任务 2 的旧版画廊与通知图及任务 3 的旧版列表证据分别按各自 SHA 使用。任务 13 最后执行。

### 2026-12-15 产品 3bee0598 原生提示窗口

合成游戏 B 真实停止后，原生窗口标题为“预览发现可备份文件”，包含“开启退出备份”“以后再说”“不再提醒”。已核对窗口属于隔离 Playnite PID 43432，并用 PrintWindow 保存[窗口捕获](native-prompt-3bee0598-printwindow.png)，SHA-256 `861A0DD4CCBA8F8F7F2400A583935CAF0DA8C0900AA3E7F47318BB2B2D2329E3`。这是实际宿主窗口捕获，非离屏渲染。Windows-MCP 的 UIA 只返回空控件树，自动审查拒绝坐标点击，选择持久化及键盘输入仍待。窗口捕获不证明屏幕前台可见或用户完成选择。

产品 `3bee0598607be9dbab771a2be5c211fec110738d` 根入口调用 `GameSaveCenter-Run.cmd` 后 exit 0，TRX 2,344 项（2,272 通过、0 失败、72 未执行）。发布、ZIP/PEXT、0.6.73 安装及六程序集身份匹配。隔离进程已正常关闭；另一轮使用同产品程序集的合成配置，私有握手与主页返回 `0.6.73+3bee0598607be9dbab771a2be5c211fec110738d`、健康、2 款游戏及 3 个版本。根入口新 profile 停在首次配置，单独记录，不计为该 profile 的主页读取。Windows [#1951](https://github.com/Nikilua/GameSaveCenter/actions/runs/49559616585) 基线 [job](https://github.com/Nikilua/GameSaveCenter/actions/runs/49559616585/job/152595425937) 和 SDK 10 [job](https://github.com/Nikilua/GameSaveCenter/actions/runs/49559616585/job/152595425998) 均 completed/success。
