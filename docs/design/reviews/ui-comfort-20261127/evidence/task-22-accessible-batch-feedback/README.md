# 任务 22：批量结果范围与画廊移除焦点

## 场景与结论

计划场景是“当前游戏的可见通知已读”及“画廊移除后的位置播报”：同名游戏与筛除项保持原状态；一次操作只播报一次结果；读屏焦点可继续处理下一项；后台数量变化不持续打断阅读。

本批在 `9be88cf3dc1e083b9a9d9c1272afaadaca6fcad3` 代码基线上实现了两项反馈。批量已读捕获当时可见通知和游戏范围，只把该快照中未读记录的稳定 ID 交给既有命令；成功后经既有页面 Toast 一次性播报范围、变更条数及筛除项未变。画廊移除前记录焦点是否位于被移除卡片；若在其中，优先移至同位置的下一项（末项则前一项），全部移空时回到顺序编辑器标题；焦点目标使用按钮已有的当前位置 UI Automation 名称。实现沿用现有 Demo 对齐的 `FeedbackToast`、现有命令和滚动容器，没有增加常驻 Live Region，也没有把后台计数变化接到 Toast。

## 现有覆盖与缺口

- 既有 `NotificationInboxReadActionsTests.MarkVisibleCurrentGameSnapshotExcludesSameNameGameAndGlobalRecords` 按稳定游戏 ID 证明同名游戏与全局记录不在当前游戏快照中；`MarkVisibleUsesOnlyUnreadItemsInTheProvidedFilteredSet` 证明已读、重复和不可见记录不会重复提交。
- 既有画廊行为覆盖当前位置名称、键盘移动焦点和图像导出。本批补上移除后的焦点接续：下一项与最后一项两种路径。
- 本批尚无可见 Playnite 的屏幕阅读器/UIA 客户端事件复核；自动化 WPF 焦点和名称不等同于真实读屏体验。实际宿主需补验当前游戏批量已读 Toast 的单次 UIA 播报、同名与全局状态保持，并确认无后台计数播报。

## 自动化证据

| 阶段 | 定向类 | 结果 | TRX SHA-256 |
| --- | --- | --- | --- |
| 基线 | `NotificationInboxReadActionsTests`、`ProgressRecapOrderBehaviorTests` | 19 通过、0 失败、0 跳过 | `72AE18537A51C9559644FD278BF0CAE27771BE147398D83F3BE0310130165DC5` |
| 候选 | 同上；Light/Dark、760×640、键盘焦点、动效关闭 | 24 通过、0 失败、0 跳过 | `90DC79BC91A1902D425982D6797CFC7164A8AEFCA0D8F2DF9A396B7B7D0CD88B` |

候选进程退出码为 0，TRX 位于 [`tests/candidate-focused.trx`](tests/candidate-focused.trx)，自动化使用独立 Windows desktop `GscTask22Retry03_9be88cf3`，输入桌面前后均为 `Default`。定向用例验证批量反馈包含当前范围和变更条数、空操作说明、移除中间项后聚焦新第 2 项、移除最后项后聚焦编辑器标题；同名游戏快照测试继续通过。自动化不是可见 Playnite 实机证据。

静态检查：`scripts/validate-source.py .` exit 0；仓库 WPF 检查针对 `src/GameSaveCenter.Playnite` 扫描 27 个 XAML，0 errors、25 warnings、164 info，exit 0。该批没有 XAML 文件改动；警告为仓库现存页面/主题布局提示。

两次编译失败的原始输出已保留在 [`diagnostics/`](diagnostics/)：第一次使用了 `ItemsControl.ScrollIntoView`（该类型没有此 API），修为现有虚拟化容器子项的 `BringIntoView`；第二次测试漏引入 `UiNotificationKind` 所在命名空间，已添加 using。修正后候选编译并通过 24 项，不存在跳过测试或降低断言。

## 同 SHA 的 GitHub Actions

产品提交 `b3a43f78cc6586f22753f5684d1673c9645cda5c` 已推送至 `origin/main`。[windows-build.yml run #1673](https://github.com/Nikilua/GameSaveCenter/actions/runs/46497017779) 第二次执行为 completed/success。

| Job | 终态 | TRX 总数 / 通过 / 失败 / 跳过 | 原始诊断 |
| --- | --- | --- | --- |
| [基线 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/46497017779/job/142147257680) | completed/success | 2148 / 2090 / 0 / 58 | [15424620924](https://github.com/Nikilua/GameSaveCenter/actions/runs/46497017779/artifacts/15424620924) |
| [SDK 10](https://github.com/Nikilua/GameSaveCenter/actions/runs/46497017779/job/142147261299) | completed/success | 2148 / 2090 / 0 / 58 | [15418836845](https://github.com/Nikilua/GameSaveCenter/actions/runs/46497017779/artifacts/15418836845) |

基线[首次执行](https://github.com/Nikilua/GameSaveCenter/actions/runs/46497017779/job/142124508743)在 `AsyncThumbnailImageTests.LoadingFeedbackWaitsForSustainedWorkAndClearsWhenContentArrives` 失败，已保留[原始诊断 15416070191](https://github.com/Nikilua/GameSaveCenter/actions/runs/46497017779/artifacts/15416070191)。同 SHA 重跑未复现失败，未确认根因。基线重跑完成离屏 Render QA、WPF 静态检查与 ZIP/PEXT 打包，[预览包 15424121402](https://github.com/Nikilua/GameSaveCenter/actions/runs/46497017779/artifacts/15424121402) 保留。

另以 80 个各 10 ms 的 Background 调度操作复测缩略图加载提示。现有 Background 优先级的三次样本为 1317.8、1321.9、1320.9 ms，Input 优先级的单次对照为 1937.1 ms。该探针没有支持更改优先级，试验改动已撤回，结果仅适用于该排队样本。

## 实际宿主与本机门禁

PID `7988` 仍处于 `Startup Error`。任务 8 的第二次启动诊断将该 PID 与隔离 profile `.tmp/comfort-task8-visible-f95c3fbb-profile` 及私有管道关联，见 `artifacts/comfort-task8-perf-f95c3fbb/diagnostics/visible-launch-failure-01/retry-02.json`。CUA 未枚举到窗口。Playnite 的 `--shutdown` 入口退出 0，原 PID 仍在，随后请求关闭窗口也未结束进程。profile、启动恢复标记和原始诊断继续保留。

隔离入口会拒绝并发宿主。本机尚无根入口退出码、同 SHA 安装版本和六个程序集身份、可见 Playnite 主页背后的私有 Worker 核验。该进程退出后，在产品 SHA 运行根目录 `GameSaveCenter-一键构建安装运行.cmd`（调用 `GameSaveCenter-Run.cmd`），核对构建、TRX、发布、ZIP/PEXT、安装及合成数据宿主的批量已读、画廊移除焦点、读屏事件。当前任务状态为 **待验及原因**。

已核实两个本批探针编译目录位于仓库 `.tmp` 内，均无重解析点、Git 跟踪文件、工作树、占用或文档引用。删除后两路径均消失，逻辑删除量 195,232,540 B。C 盘余量 4,661,395,456 → 4,661,395,456 B，D 盘余量 10,954,014,720 → 11,151,384,576 B。保留 `artifacts/comfort-task22-priority-baseline-b3a43f78` 和 `artifacts/comfort-task22-priority-candidate-b3a43f78` 的测量记录、TRX 与原始诊断。

## 最终代码候选复核（2026-12-06）

最终综合产品 SHA a56db8a11e6f2a831a5ce600aac9b9daabb04f59 的根入口 exit 0，TRX 2,170（2,112 通过、0 失败、58 跳过），ZIP/PEXT、安装版本与六程序集身份相符；Windows run #1762 基线 job 145807264720 与 SDK 10 job 145807264886 均 completed/success。这为 Task22 当前代码提供了同 SHA 集成门禁，但不替代下述宿主操作。

为补齐数据，在保留原 profile 的前提下复制 .tmp/comfort-task22-host-72c69805-profile 到独立候选 .tmp/comfort-task22-followup-a56db8a1-profile；原库 gamesavecenter.db SHA-256 A3FEE8C113B473CE32428865F0D36D558E060AF611F37848935CB9CCEACA03CD 未改。候选 Worker DB 在离线合成副本上设当前游戏 16246ed8-8a3f-4a8d-87a0-be6840afbd5f 的 7 条通知为未读；另一同名游戏 45 条及全局 1 条原为未读且保持，数据库 integrity_check=ok，副本 DB SHA-256 E712BA2B500834A8FC21D574F32E4F6741BBC371544084E4F9E1CFB56E4FB581。两个游戏共 272 条合成备份。产品扩展 Worker 身份为 0.6.73+a56db8a11e6f2a831a5ce600aac9b9daabb04f59。

隔离 Playnite PID 2144 与 Worker PID 34088 使用候选 profile 和独立 Worker 数据路径启动，日志确认 a56 Worker 初始化；私有 pipe 名由启动环境单独生成，但本次未取得在线 pipe 响应。Computer Use 返回的窗口对象标题为 Playnite（HWND 33818020），可见截图内容却是独立 Windows“系统 > 屏幕”设置窗口；刷新并再次激活仍不一致，因此未点击、未改通知状态、未创建/删除/重排回顾顺序。对候选 profile 发出的官方 --shutdown helper exit 0，后续确认 Playnite/Worker 进程为 0；原始 profile 与候选合成副本均保留。Task22 继续“待验及原因”：还需在可见 Playnite 中选中 1–3 项，实际移除第 2、3 项并执行当前游戏批量已读，核对焦点续接、一次性 Toast、同名/全局数据保持及读屏。

## 当前产品 SHA 的带数据宿主复核（2026-12-06）

本节补齐并取代上节 a56 窗口错配后的待操作结论；之前日志保留为历史，不代表当前宿主仍未操作。产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 的根入口、安装身份与 CI 已在 [同 SHA 图三路径布局验收](../../../../../ai/WORKLOG.md#2026-12-06-图三设置路径字段布局最终验收)验证：根目录 `GameSaveCenter-一键构建安装运行.cmd` 调用 `GameSaveCenter-Run.cmd` 并 exit 0；TRX 2,171 项（2,113 通过、0 失败、58 跳过）；ZIP/PEXT、0.6.73 安装版本和六程序集 identity 对齐。Windows workflow [run #1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 的[基线 SDK job](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891887) 与 [SDK 10 job](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891677) 均 completed/success，远端包含该产品 SHA。本轮仅补文档与实机证据，未改产品文件。

### 自动化

最终产品 SHA 上按 `NotificationInboxReadActionsTests` 与 `ProgressRecapOrderBehaviorTests` 定向运行 27 项，27 通过、0 失败、0 未执行。TRX：[task22-87da-focused-sdk9302.trx](tests/task22-87da-focused-sdk9302.trx)，SHA-256 `B1FE79ADCA6355067FE12E5269169F518FF53C9688EFBE40CBF2E0E155ECBF10`；PowerShell 控制台原始输出：[task22-87da-focused-sdk9302-output.txt](tests/task22-87da-focused-sdk9302-output.txt)。本机只安装 SDK 9.0.302，而仓库 `global.json` 固定 8.0.423；第一次命令未能启动，原始 SDK 选择诊断保留在 [sdk-resolution-initial-20261206.txt](diagnostics/sdk-resolution-initial-20261206.txt)。随后从仓库外临时目录调用 SDK 9 对相同 net472 测试项目运行，项目仍按原测试和断言执行。该补充回归不替代 87da 根入口使用基线 SDK 的完整门禁。

### 可见隔离 Playnite：当前游戏批量已读

使用从 `.tmp/comfort-task22-host-72c69805-profile` 复制并重新指向自身数据库的隔离副本 `.tmp/comfort-task22-followup-a56db8a1-profile`。Profile marker、Playnite `DatabasePath`、自动备份路径、Worker 数据目录、扩展目录和私有管道均指向副本；Worker 在线 `dashboard.get` 返回健康、版本 `0.6.73.0`、build identity `0.6.73+87da11d21319329520af976b41e3332dcddae21c`，主页可见 `GSC Audit Synthetic 001`。没有将该 profile 连接到真实库。

操作前通知收件箱显示 53 条未读；“当前游戏”过滤显示 `7/53`。点击“筛选结果全部已读”后页面即时显示 46 条未读，单次 Toast 写明当前合成游戏的 7 条通知已读且筛除项保持原状。离线核对副本 SQLite：`integrity_check=ok`；该游戏从 7 未读变为 0 未读，另一同名游戏仍为 45 未读，全局记录仍为 1 未读，合计 46 条未读。前后可见截图：[操作前](host/task22-current-game-before-87da11d2-visible-1200x720.png)、[Toast 与操作后](host/task22-current-game-after-toast-87da11d2-visible-1200x720.png)。

### 可见隔离 Playnite：画廊移除后继续键盘操作

进度画廊已有 3/3 张截图，选中三项后顺序区显示 3 项。用户已授权在该隔离副本删除第 2、3 项：点击中间项的 X 后顺序变为 2 项，原第 3 项移到第 2 位且删除按钮取得焦点；按 Enter 移除最后一项后留下第 1 项，焦点继续位于剩余项 X 按钮。截图依次为[3 项前态](host/task22-order-before-remove-3of3-87da11d2-visible-1200x720.png)、[移除中间项后](host/task22-order-after-middle-remove-2of3-87da11d2-visible-1200x720.png)、[Enter 移除末项后](host/task22-order-after-remove-last-1of3-87da11d2-visible-1200x720.png)。没有执行备份、恢复、PNG 导出或游戏命令。

上述窗口图来自可见深色 Playnite，截图为 1204×718 像素；实机键盘 Enter 已覆盖。当前 UI Automation peer 返回 `EmptyWindowAutomationPeer`，没有可读取的屏幕阅读器客户端事件，因此无法据此宣称 Toast/移除焦点已被真实读屏播报。最终 SHA 的浅色、窄窗、减少动效宿主矩阵也未在本 profile 重跑（此前定向自动化覆盖不等于宿主覆盖）。两个业务场景的可见操作与数据范围状态为**已实施并验证**；Task22 整体验收仍为**待验及原因**，仅剩 UIA/读屏事件与最终宿主矩阵，继续处理其他清单项不受此缺口阻塞。

隔离 Playnite PID `36052` 与 Worker PID `33268` 已通过官方 `Playnite.DesktopApp.exe --shutdown --userdatadir <profile>` 正常关闭，helper exit 0，随后确认两者均退出。

## 2026-12-07 当前 FFB 源码复核与窗口错配尝试

**清单场景、已有覆盖与缺口。** 对照[清单第 22 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：当前游戏可见通知批量已读须只改当前稳定游戏 ID、保留同名游戏与全局记录，并一次性反馈；画廊移除中间项和末项后须把键盘焦点接到下一项。上节 SHA `87da11d2` 的深色可见宿主已完成这两项操作与数据核对。逐树比较 `87da11d2..ffb461dc`，相关产品文件只有 `NotificationInboxView.xaml.cs` 与其行为测试变化；差异是 980 DIP 以下的紧凑筛选排布/行高，1204 像素旧宿主宽度走原非紧凑布局。`ProgressRecap`、通知批量范围/命令与焦点逻辑没有改变。故旧宿主仍可证明未变的业务操作，但不能代替 FFB 当前源码的窄窗实机矩阵、UIA/读屏客户端事件。

**当前源码自动化。** 当前文档 checkout `e1acad6cedcdaa186024463e96f698347e6f6fa2` 的 `src/tests` 与产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b`、复用构建 SHA `c34a9c3bfe012d3a232d87a22a8974521bbf2334` 完全一致。VSTest 17.14.1 / net472 / Release 使用该隔离构建执行 `NotificationInboxReadActionsTests` 与 `ProgressRecapOrderBehaviorTests`，27/27 通过、0 失败、0 未执行，进程 exit 0；TRX SHA-256 `4B47D8E40768872002737866DD7CFA7CD415236B92EBB8510A43909D45BBC29C`，控制台 SHA-256 `71C7C3B8B9130BF611415B2590E060E929FEEC56ED8119AE8726D4AFBAD33641`。程序集 SHA-256 为 `EC2AA1BFF73297CAC4C206FF03D7A0BF7E34DAC30D3B65CFC6DC64BB4B41A835`。TRX 与控制台分别见 [当前 checkout 定向 TRX](tests/task22-current-e1acad6c-focused.trx) 和 [原始控制台](tests/task22-current-e1acad6c-focused-console.txt)。初次 `dotnet test` 停在 NuGet 还原，没有发现或执行测试；中断退出 1 的诊断留在 [restore 诊断](diagnostics/dotnet-test-restore-stalled-current-e1acad6c.txt)，不计入结果。没有跳过测试或改动断言。

**当前 FFB 隔离宿主尝试。** 从 Task8 FFB 合成 profile 复制到 `.tmp/comfort-task22-current-e1acad6c/host/profile`。当前源 inventory 与克隆均为 986 文件、309,452,420 B，逐项相对路径和长度一致；克隆独立 ProfileId `017721d1-169b-41f8-964e-c1c3ef05cd7f`、DeviceId `195a7372923d4e5596bb1e310d70782a`、Worker 数据目录、扩展目录及私有 pipe `GameSaveCenter.Worker.Isolated.Task22.e1acad6c.195a7372923d4e5596bb1e310d70782a`。Worker SQLite 只在克隆副本中把当前合成游戏 `16246ed8-8a3f-4a8d-87a0-be6840afbd5f` 的 7 条通知置为未读；总数/未读为 53/53，其中当前游戏 7、同名游戏 `75658223-6718-44b4-bde0-9fc23c501a58` 为 45、全局为 1；`integrity_check=ok`、外键违规 0。源 DB SHA-256 `56FAC8B29D4A062EB40DB2237C8DFC33B119FFFB4E1BC84066B2D76C6818C618`，克隆预置 DB SHA-256 `023FA08F8DE5A700A91923AE83BFDE2795997746231518C3E64D1A25EA8C1814`；克隆清单见 [profile manifest](host/task22-current-ffb461dc-profile-clone-manifest.json)。未改 Task8 源 profile 或真实游戏库。

Playnite PID `11132`（`D:\software\Playnite\Playnite.DesktopApp.exe --userdatadir <本批 profile>`）与 Worker PID `16344` 从克隆扩展目录启动。Win32 将主窗口报告为可见、已还原且前台，但 Windows-MCP 的实际桌面截图持续显示 Bettbox/桌面；窗口截图和窗口句柄无法对应。未点击页面、未发送键盘操作，通知数据库仍是预置前态；本轮不把这次启动当作可见 Playnite 操作或 Worker pipe 在线响应证据。官方 `--shutdown --userdatadir` helper exit 0，之后 Playnite 与 Worker 均退出；ChatGPT 窗口已恢复，隔离 profile 留作复核。原始观察记录见 [宿主错配诊断](diagnostics/playnite-window-screenshot-mismatch-current-ffb461dc.txt)。

**集成门禁与状态。** FFB 产品 SHA 的根目录一键入口已实际调用 `GameSaveCenter-Run.cmd` 并 exit 0；TRX 2,171 项（2,113 通过、0 失败、58 跳过）、0.6.73 安装与六程序集身份匹配，Windows workflow [run #1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 的基线 SDK job [146280996086](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996086) 和 SDK 10 job [146280996431](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996431) 均 completed/success；详见 Task8 FFB 门禁记录。本轮只提交自动化/宿主诊断与文档，未改源码、测试、脚本或资源，因此不重跑根入口。当前自动化与此前 87da 两个业务宿主操作“已实施并验证”；FFB 当前可见宿主窄窗操作、真实 UIA/读屏事件“待验及原因”，Task22 总体仍“待验及原因”。Task13 冻结验收仍最后执行。

**Windows-MCP 快速复核（2026-12-07）。** 再次以隔离 profile 启动 FFB Playnite，进程 PID `12380`，显式注入本 profile 的 Worker 数据目录与私有请求/事件 pipe。Windows-MCP `WaitFor(active_window=Playnite)` 15 秒超时并返回活动窗口 `EmptyWindowAutomationPeer`；`Snapshot` 报告该空名称窗口为焦点（1144×966），而实际屏幕截图仍显示 ChatGPT/Bettbox。Windows-MCP `App switch` 虽报告已切换到该窗口，随后截图仍未显示 Playnite。没有点击、输入或更改页面数据；关闭后只读 SQLite 检查仍为 `integrity_check=ok`、53 条全未读（当前游戏 7、同名游戏 45、全局 1），与预置前态一致。官方 `--shutdown --userdatadir` helper exit 0，进程清单确认 Playnite 与 Worker 均退出。该工具链仍不能把目标窗口和可见屏幕对应，故本次不算实机操作或私有 pipe 在线验证；带数据 profile 保留。观察摘要见 [窗口错配诊断](diagnostics/playnite-window-screenshot-mismatch-current-ffb461dc.txt)。

## 2026-12-09 当前产品源一致性复核

**清单场景与比较范围。** 对照[清单第22项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#22-编号)：当前游戏的批量已读不得改同名游戏或全局记录；移除画廊中间项、末项后键盘焦点仍可继续。产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 与本批文档 checkout `c38ed518be42ec0a498889e859a37f724fc3a41b` 的 `src/tests` 无差异。逐文件对照 87da 实机 SHA 到 4a9：批量已读业务 VM/命令、回顾移除 VM/命令、`NotificationInboxReadActionsTests.cs` 和 `ProgressRecapOrderBehaviorTests.cs` 均未改变；`NotificationInboxView.xaml.cs` 的改动只在响应式布局分支（980 DIP 以下筛选排布与紧凑行高），通知 XAML 改列宽/摘要截断；`SaveCenterView.xaml/.cs` 的改动是日历改为行内面板、历史表格行号与日历焦点恢复。两项操作本身及其数据边界没有新的产品实现。

**可复用证据与边界。** 因 87da 可见宿主实测宽度 1204×718，不会进入后来新增的紧凑通知分支；其当前游戏 7→0 未读、同名游戏 45 与全局 1 未读保持、单次 Toast，以及画廊删除第2/3项后焦点续接，仍可作为 4a9 未变业务路径的“已有证据满足”。该截图不能证明 4a9 的列宽或窄窗布局。另有与 4a9 `src/tests` 相同的 Task30 当前源码 checkout 在 `NotificationInboxViewBehaviorTests` 13/13 通过（见[Task30唯一摘要](../task-30-upgrade-host-20261206/README.md#2026-12-09-当前产品源迁移与页面回归)）；Task22 原定向 27/27 仍引用同一唯一 README 前文，不复制 TRX。当前 4a9 浅色/窄窗/减少动效宿主复核及真实 UIA/读屏事件仍未完成，所以业务子场景“已有证据满足”，Task22 总项仍“待验及原因”。

本次为源文件一致性与证据适用范围核对，没有启动 Playnite、修改隔离合成库或变更产品文件；Task13 冻结验收仍最后执行。

## 2026-12-11 当前产品 SHA 17324 证据适用性

对照清单第22项：只把当前游戏的通知批量标为已读，不动同名游戏/全局记录；移除画廊中间项和末项后，仍能继续键盘操作。已有 SHA 87da 的真实可见隔离深色 Playnite 宿主在 1204×718 完成当前游戏未读7→0、全局未读53→46、同名游戏45与全局1保持未读、单次 Toast，以及画廊3项删除中间项后再按 Enter 删除末项并保留焦点。宿主与数据库/Worker身份及逐步截图沿用本 README 前文，不重新修改数据。

范围比对显示：87da→4a9 的通知视图改动只新增 980 DIP 以下的紧凑筛选布局和行高；1204×718 的旧宿主没有进入该布局，批量已读、按稳定游戏ID限定范围、画廊删除命令与焦点逻辑均未变。4a9→17324 的通知视图、批量读命令、回顾排序VM、相关测试文件均无差异。

当前产品 SHA 17324 的根目录入口原始 TRX 提取出 NotificationInboxReadActionsTests 7/7、NotificationInboxViewBehaviorTests 13/13、ProgressRecapOrderBehaviorTests 20/20，合计40/40通过、0失败、0未执行。逐文件本机路径、计数与SHA-256见[当前源摘要](tests/current-source-17324e4f/summary.json)；没有重跑或复制TRX。

结论：批量已读的数据边界、Toast、画廊中间/末项操作和焦点续接子场景登记“已有证据满足”。旧窗口不能证明当前SHA的浅色、窄窗、减少动效宿主布局，也没有真实 UIA/读屏客户端事件；这些仍“待验及原因”，Task22整体验收保持“待验及原因”。同 SHA 根入口/安装与Windows #1890双SDK成功沿用[Task18门禁报告](../task18-calendar-isolated-host-870ee-20261206/README.md#2026-12-11-sha-17324e4f-32-dip-最终门禁与当前宿主)。本批仅文档、逻辑删除0 B。
