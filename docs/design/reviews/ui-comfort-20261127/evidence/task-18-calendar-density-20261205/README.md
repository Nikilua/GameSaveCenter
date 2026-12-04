# Task 18：日历日期格密度对照

## 清单场景、已有覆盖与缺口

清单第 18 项要求区分今天、当前筛选日期与有存档日期，并覆盖跨本地午夜、切月、空日期、清除日期及键盘回到原日期。此前已把会占用整行的日历卡改为锚定“日历”按钮的 320 DIP Popup，R11 自动化覆盖日期选择、清除、Esc、键盘、减少动效、深浅主题和高对比度离屏状态。f54 旧候选的浅色 Playnite 实机记录验证了 Popup 独立显示和 Esc 后可重新打开；它不代表本次日期格样式已在宿主显示。

现存视觉问题是 Popup 内每个日期仍像有底色和边框的方形按键。本批只收轻日历格的常态视觉密度；今天标记、选中日期边框、有存档的数量、真实选择命令、Popup 位置和滚动行为不变。

## 实施与前后测量

新增共享 `GscWpfUiCalendarDayButton` 样式并用于每个日期格：最小高度从 38 降至 34 DIP，普通状态改成透明背景、无描边；仍继承生产按钮模板的 Hover、Pressed、共享键盘焦点环及主题资源。空格继续隐藏但保留网格位置。对比图中 Popup 宽度均为 320 DIP，浅/深/高对比度离屏截图尺寸均从 320×328 降至 320×315；实际像素、选择轮廓和日期命令仍由自动化断言核对。

| 状态 | 浅色 980 DIP 窗口 | 深色 620 DIP 窗口 | 高对比度 620 DIP 窗口 |
| --- | --- | --- | --- |
| 修改前 | ![修改前浅色](screenshots/before-light-980.png) | ![修改前深色](screenshots/before-dark-620.png) | ![修改前高对比度](screenshots/before-high-contrast-620.png) |
| 修改后 | ![修改后浅色](screenshots/after-light-980.png) | ![修改后深色](screenshots/after-dark-620.png) | ![修改后高对比度](screenshots/after-high-contrast-620.png) |

**自动化证据。** 使用仓库本地 SDK 8.0.423 / Release，修改前代码基线为 `89948898f2be2f3d0e703dbdf4055670e5470281`，本次日期格候选与最终产品提交 `a862d2aab7c6ae690f14d70b0dcaf6ac1722ebc9` 一致。修改前和修改后 `R11HistoryTimeNavigationBehaviorTests` 分别 33/33 通过、0 失败、0 跳过。候选新增日期格高度、常态无边框和透明填充断言；原日期命令、选中边框、今天点、键盘日期移动、日期清除、Esc 和固定 Popup 宽度断言仍通过。TRX 及 SHA-256 见 [`evidence-manifest.json`](evidence-manifest.json)。

**离屏证据。** 六张图由 WPF 测试窗口的 RenderTargetBitmap 生成，不是 Playnite 截图。浅色 980、深色 620 和系统高对比度 620 仅代表截图覆盖的这些主题/尺寸。

**实际宿主证据与剩余工作。** 当前样式候选尚未在 Playnite 实机显示。产品 SHA `a862d2aab7c6ae690f14d70b0dcaf6ac1722ebc9` 上实际运行根目录一键入口，确认调用 `GameSaveCenter-Run.cmd` 后于 `PlayniteHostIsolation.ps1` 预检 exit 1；启动错误 profile PID `21284` 仍有主窗口，入口没有关闭或强制结束它。隔离 profile、构建/测试输出、安装报告和运行日志目标均不存在，因此没有构建、测试、发布、ZIP/PEXT、安装或 Worker pipe 结果。原始入口输出在 [`diagnostics/root-entry-a862d2aa.txt`](diagnostics/root-entry-a862d2aa.txt)。推送后 GitHub run [#1737](https://github.com/Nikilua/GameSaveCenter/actions/runs/47382394953) 的基线 job [145213668051](https://github.com/Nikilua/GameSaveCenter/actions/runs/47382394953/job/145213668051) 与 SDK 10 job [145213667380](https://github.com/Nikilua/GameSaveCenter/actions/runs/47382394953/job/145213667380) 查询时都在运行。入口重试与新的实机截图仍待；Task 18 总体继续标记“待验及原因”，本次视觉候选在自动化和离屏范围内记“已实施并验证”。

## 本批诊断与清理

首次使用系统 `dotnet` 被 `global.json` 拒绝（系统 PATH 的 SDK 为 9.0.302）；保留原始 stderr 后改用 `.tmp/dotnet-sdk-8.0.423/dotnet.exe`。本地 SDK 的首轮多节点构建在约一分钟内无输出并启动 50 个 dotnet 进程，已通过本次命令会话 Ctrl+C 中止，未产生 TRX 或构建文件。随后 `-m:1 -nr:false` 定向回归正常完成。两次正式 TRX 与截图、诊断及最终 SHA 根入口拒绝启动的完整输出已归档。根入口前 C/D 余量为 6,766,473,216 / 16,236,314,624 B，入口后为 6,766,227,456 / 16,236,314,624 B；入口未创建隔离输出或包，没有清理动作，逻辑删除 0 B。

修改前/后隔离构建目录共 426 项、逻辑 42,403,004 B。删除前确认两目标严格位于仓库 `.tmp`、路径链和内容无重解析点、Git 跟踪项或嵌套工作树，且没有活动测试进程；归档 TRX 中的路径是历史测试程序集身份字段。使用精确 `Remove-Item -LiteralPath ... -Recurse -Force` 后两个路径均消失。删除时 C 盘余量变化 0 B（6,768,156,672→6,768,156,672），D 盘增加 43,483,136 B（16,191,393,792→16,234,876,928）。保留本地 SDK 8.0.423、Task15 隔离宿主和被文档引用的诊断；未触及真实库或其他任务输出。

## 后续门禁与原始失败诊断（2026-12-05）

基线 SDK job [145213668051](https://github.com/Nikilua/GameSaveCenter/actions/runs/47382394953/job/145213668051) 已 `completed/failure`，失败步骤为“编译与测试”；其 TRX 共 1,188 项（1,169 Passed、1 Failed、18 NotExecuted），唯一失败为 `WorkerIpcClientBehaviorTests.CallerCancellationOfFilteredHistoryReadSendsWorkerCancelRequest`，在第 247 行的 5 秒 `Task.WhenAny` 断言超时。离屏 QA、WPF 静态审查和打包因上游失败而跳过。GitHub 原始诊断 artifact [15867075095](https://github.com/Nikilua/GameSaveCenter/actions/runs/47382394953/artifacts/15867075095)，SHA-256 `94f12e8e0b0de63f28a49fb62f51e70a744aea67a0a7dee6466ab5a7034b7223`，保留在 GitHub，至 2026-12-18 到期；这是 IPC 取消测试失败，和日历 XAML 没有代码依赖关系。

同 SHA SDK 8.0.423 本地定向复核中，沙箱首次运行因 Named Pipe 探针不可用而将该用例 Skip（0 通过、0 失败、1 跳过）；在独立提升权限进程重跑后，原用例 1/1 通过，耗时 514 ms。两份 TRX 连同基线 SDK 的原始失败 artifact 身份见本目录 `diagnostics/`。本地通过不覆盖 CI 失败；没有降低断言或改写产品 IPC 逻辑。

SDK 10.0.401 job [145213667380](https://github.com/Nikilua/GameSaveCenter/actions/runs/47382394953/job/145213667380) 已 `completed/success`。根入口在 PID `21284` 上一次拒绝后，再向精确隔离 profile `.tmp/comfort-task15-host-recheck-20261203` 调用 Playnite 官方 `--shutdown --userdatadir`；helper PID `20164` exit 0，但原 Playnite 仍存活、该 profile 的 Worker 数为 0。该窗口仍未由 Computer Use 枚举到；保留 profile 和进程，没有强制结束，也没有重跑会再次失败的根入口。Task18 仍为“待验及原因”：新日期格尚无可见宿主证据，根入口 exit 1，且 run #1737 基线 job 失败，双 SDK 门禁未通过。

SDK 10 job 终态核对（2026-12-05）：run [#1737](https://github.com/Nikilua/GameSaveCenter/actions/runs/47382394953) 中 SDK 10.0.401 `completed/success`；基线 job `145213668051` 为 `completed/failure`，失败 `CallerCancellationOfFilteredHistoryReadSendsWorkerCancelRequest`。因此不再将 SDK 10 标为运行中，也不将双 SDK 标成成功。根入口与当前日期格 Playnite 实机仍待验。
