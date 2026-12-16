# Task 8：当前产品 SHA 大库性能与九图宿主复核

## 清单场景、既有覆盖与缺口

清单第 8 项要求核对百条/万条历史的首批结果、全历史搜索、图库首屏与九图预览，并先测性能再决定是否修改查询或画廊实现。

- f54 的旧 Worker IPC 样本已有小库 100/233、大库 100/10,139、9 图数据，以及首批/尾项搜索/九图请求时间 2.93/3.28 ms、1.50/31.66 ms、1.34/5.73 ms。它们不是当前 Playnite 操作到屏幕首次绘制的延迟。
- 旧 f54 profile 重启后选择漂移到 100/139，不能代表万条样本；87da 后续实机已修正并覆盖正确数据与完整 3×3 预览。那轮单次 WorkspaceLoad 165.271 ms、页面布局 27.411 ms，也不是端到端首屏时间。
- 本轮最终产品 SHA 为 **ffb461dcfe92b969c5c2d11021599bced6ac6b6**。隔离 profile 克隆自 Task7 合成数据 profile；SQLite integrity_check 为 ok、foreign_key_check 为 0。小库 233 条，大库 10,139 条。
- Task8 的宿主操作和回归已验证；慢 I/O、重叠旧请求、峰值宿主并发以及动作到首批/首图的精确端到端时间仍待，因此第 8 项总状态保持 **待验及原因**。

## 隔离宿主身份

实际 Playnite 使用 profile .tmp/comfort-task8-visible-ffb461dc/profile，ProfileId 8347dba9-69c7-47c2-90da-520b1cf36784；合成 Worker DeviceId 8a711dc8a8f5446d98750b3d61ae8e3f。独立 Worker 数据目录为该 profile 下的 GameSaveCenter，私有管道为 GameSaveCenter.Worker.Isolated.Task8.ffb461dc.8a711dc8a8f5446d98750b3d61ae8e3f，事件管道以 .Events 结尾。Profile 克隆清单记录 999 个文件、319,632,659 字节、0 个重解析点、0 个嵌套 Git 仓库，并确认数据完整性。

隔离扩展与 Worker 来自产品 SHA ffb461dc，版本 0.6.73。可见宿主在窄窗截图 763×644 px 下分别核对了深色进度画廊、浅色历史页和浅色九图预览。历史页用键盘输入精确尾项查询，当前 profile 的 EnableUiAnimations=false。Playnite 主窗口 UIA 返回 EmptyWindowAutomationPeer，不声称 UIA/读屏覆盖。未执行备份、恢复或 PNG 保存；没有触碰真实 Playnite profile 与游戏库。

Playnite 最终以官方 --shutdown --userdatadir 正常关闭；命令返回 0，Worker 先结束，随后 Playnite 也退出。未强制结束进程。隔离 profile 保留给 Task9 的合成封面测量复用。

## 可见操作与截图

实际浅色历史显示 100/10,139；输入 perf-exact-10000-tail 并执行全历史搜索后，精确尾项命中 1/1。初次采集约 240 ms 时仍显示加载中；下一次采集约 250 ms 后看到结果。这个约 240–640 ms 的动作到采集区间包括 CUA 与截图时间，不能当作应用渲染时延。

实际浅色画廊逐项选择到 9/9 后打开预览，屏幕中完整绘出 3×3 合成图。之前的 3/9 画面仅作操作过程记录，最后以同一 profile 的 9/9 截图作为完成证据。

| 实际宿主证据 | 画面内容 | SHA-256 |
| --- | --- | --- |
| [浅色历史窄窗](host/save-history-light-narrow-763x644-100of10139.jpg) | 100/10,139，64,320 B | 3FD425FE59673B5B8D7A8321C18E3D6D7830300DC4F5EDCD2C627C190C93319D |
| [浅色全历史精确查询](host/save-history-light-narrow-763x644-search-1of1.jpg) | 尾项 1/1，63,724 B | CE9A34B0BB00A1A372B358C89C2442FBBD4FA2C00B55F43603F56C56C9EAC53B |
| [深色窄窗进度画廊](host/progress-gallery-dark-narrow-763x644-9of9.jpg) | 合成画廊 9/9，57,597 B | F2FF1191FBF05FA3D630D21EAC371FC989F85F25F45845669702EEF1295BCB2A |
| [深色预览中间状态](host/progress-preview-dark-narrow-763x644-3of9.jpg) | 3/9 中间状态，60,682 B | FA5635185449984CCC171D9ECECFF0DBFCFA33E945D444DC3C1A44157F3FB361 |
| [浅色预览中间状态](host/progress-preview-light-narrow-763x644-3of9.jpg) | 3/9 中间状态，58,007 B | E4A62FCA87D97274892EB03D61ADB5F5B4EF09072C4E53C73E7B9FFBF06EC0B3 |
| [浅色窄窗九图完整预览](host/progress-preview-light-narrow-763x644-9of9.jpg) | 已选 9/9，3×3 实际绘制，56,689 B | A508FDB5B10305B2B59BFA1F250983C1B11D4624D74D1C2CBBD264DF3D55E0AC |

![浅色窄窗中的完整九图宿主预览](host/progress-preview-light-narrow-763x644-9of9.jpg)

## 自动化与性能记录

定向回归按当前 checkout 运行，src 与 tests 相对产品 SHA ffb461dc 无差异。TRX 汇总如下：

| 测试组 | 通过 |
| --- | ---: |
| LargeLibraryPerformanceTests | 5 |
| ProgressRecapOrderBehaviorTests | 20 |
| R06SaveHistorySelectionFrameBehaviorTests | 1 |
| R11HistoryTimeNavigationBehaviorTests | 33 |
| **合计** | **59/59，失败 0，跳过 0** |

TRX 为 [Task8 当前源码定向回归](tests/Task8-ffb461dc-current-source-isolated.trx)，SHA-256 C5B66BFC7FEE501738C53EFFA80DD8C62BC6186C73397A42BD1D5F4C8ECF4326。机器只提供 SDK 9.0.302；第一次在仓库内启动时由 global.json 要求 SDK 8.0.423，测试发现前退出，未运行测试且不计通过。随后从仓库外目录、显式隔离测试与基准输出运行，最终 59 项全部通过。原始失败诊断见 [SDK 解析失败](diagnostics/initial-sdk-resolution-diagnostic.txt)，成功运行日志见 [SDK9 定向测试日志](diagnostics/dotnet-test-sdk9-isolated.txt)，合成库性能文本见 tests 目录。

当前源还有一项 2,000 游戏选框的 ViewModel 微基准：30 次变更查询 P50 46 ms、P95 47 ms、最大 77 ms，30 次结果集均变化；这不是 Task8 的实际 WPF 历史首绘时间。既有 f54 IPC 数据和本轮粗粒度宿主采集都没有定位到可归因于当前查询/画廊实现的瓶颈。性能候选状态为 **实测收益不足**，没有修改产品代码。

自动化 TRX、离屏/IPC 数值和实际宿主截图各自独立记录；离屏或 Worker 时间不代替真实窗口的首绘证据。

## 产品门禁与范围

同一产品 SHA ffb461dc 的根目录 GameSaveCenter-一键构建安装运行.cmd 已实际调用 GameSaveCenter-Run.cmd 并以 exit 0 结束。Release 构建、测试、发布、ZIP/PEXT、隔离安装和 Playnite 启动均通过；安装版本 0.6.73，GameSaveCenter.Playnite.dll、GameSaveCenter.Core.dll、GameSaveCenter.Contracts.dll、Worker/GameSaveCenter.Worker.dll、Worker/GameSaveCenter.Core.dll、Worker/GameSaveCenter.Contracts.dll 六个程序集身份均匹配 0.6.73+ffb461dcfe92b969c5c2d11021599bced6ac6b6。根入口 TRX 共 2,171 项：2,113 通过、0 失败、58 跳过。

Windows workflow [run #1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 的基线 SDK job [146280996086](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996086) 和 SDK 10 job [146280996431](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996431) 均 completed/success。当前批次只补宿主/性能证据和文档；没有源码、测试、脚本、资源或打包改动，因此复用这个产品 SHA 的根入口和双 SDK 证据。

## 清理与留存

Task8 profile、成功 TRX、性能文本和两份 SDK 原始诊断保留供 Task9 及追溯使用。经路径解析、路径链和内容重解析点、Git 跟踪、工作树、文档引用及进程占用检查，确认测试影子目录 .tmp/comfort-task8-visible-ffb461dc/tests/temp/045be013-4cb4-45d8-a911-5a282c3a9604 含 20 个文件、8,362,182 B；删除前目标严格位于仓库 .tmp 内，未跟踪、无运行占用或引用。按仓库规则发出的 PowerShell Remove-Item -LiteralPath ... -Recurse -Force 被执行策略拒绝，未换方式重试，目标仍在，逻辑删除 0 B。拒绝前后 C/D 空余约为 5,745,049,600 / 3,638,001,664 B 与 5,745,004,544 / 3,637,805,056 B；卷变化不归因于清理。

## 2026-12-08 d525 当前源性能复测

对照清单第 8 项：百/万条历史首批、全历史搜索、图库首屏和九图预览。既有 ffb461dc 实际 Playnite 已验证深浅主题、763×644 窄窗中的 100/10,139、尾项搜索 1/1、图库 9/9 和 3×3 预览；操作到首批/首图的计时、受控慢 I/O、重叠旧请求及宿主峰值并发仍缺。此次复测只补当前 d525 源的 2,000 项游戏选框微基准，不替代上述宿主缺口。

src 与 tests 相对产品 SHA d525b7e606156567e562f91df950a57a4d25ab1d 无差异。SDK 9.0.302 / Release / .NET Framework 4.7.2，LargeLibraryPerformanceTests 5/5 通过、0 失败、0 跳过。使用 d525 根入口构建目录的测试程序集（--no-build），结果独立写入本轮 .tmp；入口之外没有重新安装或操作 Playnite。TRX、性能文本和控制台分别归档：

- [d525 定向 TRX](tests/Task8-d525b7e6-current-source-performance.trx)，SHA-256 2DE155FAA0D7BE04A7EBDC938D1970EEA1F91638766049E6CF4DFD790655F1BD
- [原始 2,000 项性能文本](tests/large-library-d525b7e6.txt)，SHA-256 1183D1D71B27BC910546B77994CBAA453BAC764380C75020239C6AE94B20B25A
- [定向测试控制台](tests/Task8-d525b7e6-console.txt)，SHA-256 D3BC1322B1FDE4C7319579CB7DAC8B99E2C08F6D62C49DDF72A970BD785B42A8

30 次 SearchText→FilteredCount 样本 P50/P95/max 从此前 46/47/77 ms 变为 45/46/46 ms；中位和 P95 各差 1 ms，测量终点仍只是 ViewModel 筛选结果，不是 WPF 首绘。该微基准改进没有可归因且可感知的玩家收益，候选记为“实测收益不足”，未改产品实现。任务 8 整体仍“待验及原因”，待补慢 I/O、旧请求重叠、宿主峰值并发和动作到首批/首图的真实端到端延迟。

产品代码仍为 d525b7e606156567e562f91df950a57a4d25ab1d，根入口 exit 0、TRX 2,173（2,115通过、0失败、58跳过），Windows run #1830 的基线 job 147084583768 与 SDK 10 job 147084583448 均成功；详见 Task5 同 SHA 最终门禁记录，本批无源码、测试、脚本、资源或打包改动，不重跑产品入口。

本轮临时测试目录共 23 个文件、8,299,519 B；确认路径、父链与内容无重解析点、无 Git 跟踪文件、工作树、文档引用或 dotnet/testhost 进程后，用 PowerShell Remove-Item -LiteralPath -Recurse -Force 删除并核实路径消失。逻辑删除 8,299,519 B；C 盘空余前后均为 4,365,959,168 B（变化 0），D 盘由 19,974,062,080 增至 19,982,401,536 B（变化 +8,339,456 B）。卷余量变化不全额归因于逻辑删除。唯一可见宿主、IPC、旧微基准与缺口仍集中在本 README。

## 2026-12-09 当前4a9产品源选框性能复测

对照[清单第8项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#8-编号)：百/万条历史首批、全历史搜索、图库首屏和九图预览；既有真实 Playnite 只覆盖过呈现状态，动作到首批/首图、受控慢 I/O、重叠旧请求和峰值宿主并发仍缺。本次只复测 2,000 款游戏选框的 ViewModel 输入到 `FilteredCount`。

产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 与 checkout `95bff82c94f82fe9639330dd4a2e87b7b323bf72` 的 `src/tests` 相同。使用 Task30 已构建的 SDK9 Release/net472 测试程序集，程序集 ProductVersion 是 `0.6.73+bf791d62ecfc6264f834479b10c5a449fa999213`；bf791 到当前 checkout 是文档提交，源码与测试未变。VSTest17.14.1 仅运行 `LargeLibraryPerformanceTests`，5/5通过、0失败、0跳过、exit0。程序集完整身份、TRX、控制台和原始30个样本见[唯一当前源码摘要](current-source-4a9df01d-20261209/summary.json)。

5次预热后30次 `SearchText→FilteredCount` 样本为 P50/P95/max 45/47/60 ms；相对 d525 的45/46/46 ms，中位数不变、P95差1 ms、最大值是单次长尾，未证明可感知收益或回归。此数据不是 WPF 首绘或首张历史/图片可用时间，因此微基准“实测收益不足”，未改产品代码；Task8总体仍“待验及原因”。

4a9 产品根入口复用Task18/24记录：PID40980预检exit1，未调用 `GameSaveCenter-Run.cmd`；产品#1836基线与SDK10 jobs成功，本批没有产品文件变化。测试临时目录 `.tmp/comfort-task08-current-4a9df01d-20261209` 经路径/重解析点/Git/工作树/进程及TRX引用核对后删除4文件、3目录、逻辑11,053 B；目标消失。清理前后 C/D余量为5,269,487,616 / 20,218,343,424 B → 5,269,487,616 / 20,218,359,808 B；读数差0 / +16,384 B，不能把卷变化全归因于删除。保留Task30构建目录，因为归档TRX的 `codeBase` 指向它。本批没有实机宿主操作。


## 2026-12-09 当前源与历史/画廊宿主适用性复核

**场景与源比较。** 对照[清单第8项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#8-编号)：百/万条历史首批、尾项全历史搜索、图库首屏和九图预览。产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 与可见宿主 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6` 的 `MediaCenterView.xaml`/`.xaml.cs`、`AsyncThumbnailLoader.cs`、`SqliteStateStore.BackupCovers.cs`、`DashboardViewModel.ProgressRecap.cs`、`ProgressRecapSelectionOrder.cs` 及 `LargeLibraryPerformanceTests`、`ProgressRecapOrderBehaviorTests`、`R06SaveHistorySelectionFrameBehaviorTests` 无差异。变化限 `SaveCenterView.xaml`/`.xaml.cs` 中的日历全宽行与方向键焦点，以及 `R11HistoryTimeNavigationBehaviorTests`；不改变历史数据查询、历史表选择或画廊加载路径。

**可复用范围与性能判断。** ffb 实际宿主 100/10,139、尾项 1/1、图库 9/9、浅色 3×3完整预览和深浅主题操作可复用于上述相同操作路径，仍是 ffb 安装包截图。当前 4a9 微基准 30次 45/47/60 ms，与 d525 的45/46/46 ms没有稳定收益；旧端到端粗采集包括 UI 输入/截图耗时。性能优化候选继续“实测收益不足”，没有改产品实现。受控慢I/O可见首批/首图、重叠旧请求、峰值宿主并发和精确端到端首绘仍“待验及原因”，Task8总项不升格。

**交付边界。** 当前 4a9 Windows #1836 两 SDK jobs success；本机根入口沿用Task18/24诊断，PID `40980`隔离预检exit1，未调用 `GameSaveCenter-Run.cmd`，无4a9安装身份/当前包宿主证据。本次只读源比较和文档更新，没有启动 Playnite或改合成数据。清单状态、自动化和旧宿主截图继续集中于本 README；Task13冻结验收仍最后执行。

## 2026-12-10 545 当前产品源选框性能复测

**场景与已有覆盖。** 对照[清单第8项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#8-编号)：百/万条历史首批、全历史搜索、画廊首屏和九图预览。既有宿主证据覆盖旧集成 SHA 的 100/10,139 条计数、尾项搜索和 9 图预览；本轮只测 2,000 款游戏选框 `SearchText→FilteredCount`，不把 ViewModel 计时当作历史查询、图库首绘或宿主输入到首帧时间。

**版本与回归。** 产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7` 的根入口已在[最终门禁记录](../../../../../ai/WORKLOG.md)完成并退出 0；Windows workflow #1869 的基线 SDK 和 SDK 10.0.401 job 均 `completed/success`。当前 checkout 相对该产品 SHA 仅有后续文档提交，`src/tests` 无差异。使用该 SHA 构建的 `GameSaveCenter.Playnite.Tests.dll`（ProductVersion `0.6.73+545180e884abe4b1957bd75fb8f1e56b7123f2a7`）、SDK 9.0.302 / VSTest 17.14.1，仅运行 `LargeLibraryPerformanceTests`：5/5 通过、0 失败、0 跳过，exit 0。TRX、性能原文和首次 SDK 解析诊断在 [`tests/current-source-545180e8`](tests/current-source-545180e8/)。

首次从仓库内启动时 `global.json` 要求本机未安装的 SDK 8.0.423，命令在测试前退出；保留了该原始诊断。随后从仓库外目录运行同一个已构建程序集，`TEMP`、`TMP`、`GSC_TEST_ARTIFACT_ROOT` 和 TRX 输出各自指向本批隔离 `.tmp`，未启动或修改 Playnite profile，也没有接触真实游戏库。

**测量和结论。** 5 次预热后，30 次输入样本 P50/P95/max 为 45/46/59 ms，30 个结果集均变化；与 4a9 记录的 45/47/60 ms 基本相同，与 d525 的 45/46/46 ms 相比也没有稳定、可感知的玩家收益。该微基准候选标为“实测收益不足”，没有改产品实现。受控慢 I/O、重叠旧请求、宿主峰值并发，以及历史首批和第一张图片从操作到实际绘出的端到端时间仍缺；因此 Task8 整体保持“待验及原因”。本批未改源、测试、脚本、资源或打包，复用上述 545 同 SHA 根入口和双 SDK CI 结果，不重跑产品入口。

Task13 冻结验收仍最后执行；自动化、离屏/IPC 和实际宿主证据继续集中于本 README。

<a id="task8-current-source-b08-20261211"></a>
## 2026-12-11 b08 当前源码选框性能复测

**场景、已有覆盖与缺口。** 对照[清单第8项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#8-编号)：百/万条历史首批、全历史搜索、画廊首屏和3×3预览。既有 ffb 实际 Playnite 已覆盖深浅主题、763×644 窄窗下的100/10,139条历史、全历史尾项1/1、画廊9/9及实际绘出的3×3预览；该截图不是 b08 当前 SHA 的重放。慢I/O、过期请求重叠、峰值并发和动作到首个历史行/首图的端到端时延仍缺。

**当前源码与自动化。** 文档 checkout `b08d71831ad9a8c43c60a3386442554b5e0d151d` 与产品 SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的 `src/tests` 完全一致。SDK 9.0.302、Release/net472、VSTest 17.14.1，从当前源码重新隔离构建并运行 `LargeLibraryPerformanceTests`，5/5通过、0失败、0跳过，exit 0。程序集 ProductVersion `0.6.73+b08d71831ad9a8c43c60a3386442554b5e0d151d`，SHA-256 `95ED799ED34CB70FB95E6E8FB23C79CD983A27A7AEBA4C36056570D802FE25E1`。TRX 9,719 B，SHA-256 `CF0F73FC8EE5FD47317A5057F64EFBD37D342785589DD9983D214CF5FD6355AE`；测试逐项计数、原始样本及程序集身份见[Task8 b08 摘要](tests/current-source-b08d7183/summary.json)、[TRX](tests/current-source-b08d7183/task8-current-source-b08d7183.trx)和[30次性能样本](tests/current-source-b08d7183/large-library-b08d7183.txt)。

**测量与判断。** 2,000款游戏先预热5次，再测30次 `SearchText→FilteredCount`；30/30次结果集均变化。P50/P95/max为46/49/62 ms，对比产品 SHA 545的45/46/59 ms、4a9的45/47/60 ms和d525的45/46/46 ms，没有稳定或可感知的改进；P95仍低于现有100 ms回归上限。测量终点只是 ViewModel 过滤结果，不是WPF首绘或首图出现时间，故微基准“实测收益不足”，未改产品实现；Task8总项继续“待验及原因”。

**隔离、失败尝试和交付边界。** SDK8.0.423未安装；在仓库目录启动被 `global.json` 拒绝。SDK9并行离线还原第一次以exit1结束且无编译错误行，原始1.5 MB诊断已留档；改为外部工作目录、单节点并使用预存NuGet包后还原成功。一次中间测试虽5/5通过，但输出写进仓库默认 `bin/obj`，未计为证据；最终有效构建、临时文件、TRX和测试数据都在本批 `.tmp`。最终原始记录及失败诊断见[诊断原文ZIP](diagnostics/current-source-b08d7183/task8-current-source-b08d7183-diagnostics.zip)。没有启动Playnite或改 profile，没有离屏新渲染。本批只补测量和文档，产品代码/测试/脚本/资源/打包均未变化，因此不重跑产品入口或触发文档CI；复用产品 SHA `17324e4f` 的根入口exit 0、TRX 2,184（2,114/0/70）、ZIP/PEXT、安装和六程序集身份，以及Windows [#1890](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234) 基线job [149353278424](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353278424) 与 SDK10 job [149353279478](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353279478) completed/success。Task13冻结验收仍最后。

**临时目录清理。** `.tmp/comfort-task8-current-source-b08-20261211` 位于仓库 `.tmp` 内，核对394文件/124目录、49,056,591 B；路径链和内容无重解析点、Git跟踪文件、嵌套仓库/工作树或运行进程。成功TRX、30次样本、失败诊断已归档到本 README 的 `tests/current-source-b08d7183/` 与 `diagnostics/current-source-b08d7183/` 后，以 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 删除并确认目标消失。逻辑删除49,056,591 B；C盘空余5,725,392,896→5,725,392,896 B（变化0），D盘22,898,884,608→22,948,839,424 B（+49,954,816 B）；卷余量变化不全归因于逻辑删除。保留文档证据、Task18当前可用安装与宿主资料；未触碰其他临时目录或并行证据。
## 2026-12-11 当前产品SHA 17324 当前源微基准

对照[清单第8项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的测试程序集在checkout `dc91a2aedfc79e585a0bcdcd77ae0de771258cae` 构建，`src/tests` 相对产品SHA一致，程序集 `GscBuildCommit` 为17324。SDK9.0.302 / VSTest17.14.1 / Release 下 `LargeLibraryPerformanceTests` 5/5通过、0失败/0跳过。2,000款选框5次预热/30次真实变化测量 `SearchText→FilteredCount` P50/P95/max=46/47/47 ms，30/30结果集变化；既有4a9值45/47/60 ms，差异为+1/0/−13 ms。P50/P95没有实际变化，max差异仅来自单次尾部。该端点不是WPF历史首绘/首图时间，性能候选“实测收益不足”，未改代码。

当前桌面捕获黑帧；当前SHA宿主首批/首图、慢I/O、重叠旧请求和峰值并发仍缺，Task8总体“待验及原因”。本批无产品文件变化，复用SHA17324根入口/安装/六程序集及Windows workflow #1890同SHA双SDK成功门禁。TRX、原始30样本和清理明细见[唯一摘要](current-source-17324-20261211/summary.json)。

<a id="task8-652dcc03-20261215"></a>
## 2026-12-15 当前产品 SHA 652dcc03 选框微基准复测

**场景、既有覆盖与缺口。** 对照[清单第8项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#8-编号)：百/万条历史首批、全历史搜索、画廊首屏和九图预览。既有Playnite宿主和当前源性能记录仍按各自SHA留在本README；本轮只重测可疑的2,000款游戏选框搜索候选，不把ViewModel计数当作历史页首行/图库首图的实际绘制时间。慢I/O、过期请求重叠、峰值并发、动作到首行/首图端到端时延仍待。

**当前源码与定向回归。** 产品SHA `652dcc0340caef524f919756a5a1fd875ba9922b` 之后至本轮的 `src/` 与 `tests/` 无差异（只增加文档）；测试程序集 ProductVersion `0.6.73+652dcc0340caef524f919756a5a1fd875ba9922b`，SHA-256 `54D24C8B91C5893A921BE7BB2DBD621FCED4EC73969A3042D96B4AE7D2466823`。仓库 `global.json` 固定SDK 8.0.423，但该 SDK 未安装；为避免改仓库SDK锁，本次从仓库外调用已安装的SDK 9.0.302，只运行 `GamePicker2000_Benchmark_WritesMeasuredTimings` 这一项，TRX 1/1通过、0失败、0跳过，net472 / VSTest 17.14.1。构建、TRX与测试测量文本均输出到独立 `.tmp/comfort-task8-current-652dcc03-retry2-20261215/`，没有写入共享 `bin/obj`。完整单项、程序集、TRX和日志哈希见[summary.json](current-product-652dcc03-20261215/summary.json)、[TRX](current-product-652dcc03-20261215/task8-large-library-652dcc03.trx)、[30次样本](current-product-652dcc03-20261215/large-library-652dcc03.txt)；首次依赖还原停滞诊断见[记录](current-product-652dcc03-20261215/restore-attempt-diagnostic.txt)。

**测量和结论。** 2,000款游戏先预热5次、再测30次 `SearchText→FilteredCount`；30/30次都更换了结果集，P50/P95/max为45/48/76 ms。对比同SDK9当前源SHA `17324e4f` 的46/47/47 ms，P50少1 ms、P95多1 ms，max被单次76 ms尾样本拉高；对比b08的46/49/62 ms也看不出稳定可感知收益。回归断言仍保留100 ms的P95上限，实测满足；性能候选记为“实测收益不足”，没有改代码。Task8整体仍“待验及原因”，因为当前产品真实历史首批/画廊首图、慢I/O、迟到请求与峰值并发尚无同SHA宿主实测。

**产品门禁与工具链边界。** 产品SHA `652dcc0340caef524f919756a5a1fd875ba9922b` 的根目录一键入口安装运行ID `20261214T171942134Z-5111e2c3` 已调用 `GameSaveCenter-Run.cmd` 并exit 0；TRX 2,185（2,115/0/70）、ZIP/PEXT、隔离安装0.6.73、六程序集身份及Worker私有dashboard读取成功。Windows [run #1925](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241) 的基线SDK [job 151851370474](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241/job/151851370474) 与SDK 10 [job 151851371111](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241/job/151851371111) 均completed/success，完整同SHA信息见[Task18门禁记录](../task18-calendar-isolated-host-870ee-20261206/README.md#2026-12-15-最终-sha-652dcc03可见-playnite-浮层复核)。SDK9此处是额外的微基准采样，不代替正式根门禁或CI。本轮无产品文件改动，不重跑根入口或CI；Task13冻结验收继续最后执行。


**清理与磁盘核对。** 两处临时测量目录已逐项核实并删除，回查均不存在；逻辑删除合计322个文件、30,910,414 B。最后一次删除前盘符余量快照为C: 6,452,305,920 B、D: 10,617,856,000 B；清理后复查为C: 6,415,228,928 B、D: 9,010,655,232 B，观测差额为C −37,076,992 B、D −1,607,200,768 B。该差额远超此次逻辑删除量且期间有其他系统/用户活动，不能归因于清理本身。保留正式证据归档和仍在运行的隔离Playnite profile；未清理其他任务输出。

## 2026-12-16 b78 当前产品源选框性能复测

**场景、既有覆盖与缺口。** 对照[清单第8项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#8-编号)：百条/万条历史首批、全历史搜索、画廊首屏和九图预览。较早的 ffb 实际 Playnite 已见 100/10,139 条、尾项搜索 1/1、画廊 9/9 和 3×3 预览；这些是旧 SHA 的宿主证据。b78 的隔离宿主已验证私有 Worker 和主页数据，但截图黑帧，不能证明 Task8 页面操作。受控慢 I/O、过期请求重叠、峰值并发，以及操作到首条记录/首张图片可用的当前 SHA 端到端时间仍缺，因此总项“待验及原因”。

**当前源自动化。** `src/` 与 `tests/` 相对产品 SHA `b78eee24f480de0b9f0d6d59d1442ca964b59188` 完全一致。SDK 9.0.302 / Release / .NET Framework 4.7.2 / VSTest 17.14.1 的 `LargeLibraryPerformanceTests` 两次运行均 5/5 通过、0 失败、0 跳过、exit 0；一次构建运行的嵌套 SDK 解析错误计数和原始输出已保留，随后独立 `--no-build` 复核同样 5/5。首次 SDK 8.0.423 选择在测试前退出 1、未执行测试，原始诊断也已归档。程序集 ProductVersion 与 SHA-256、逐项结果和日志见[唯一摘要](current-product-b78eee24-20261216/summary.json)、[构建测试 TRX](current-product-b78eee24-20261216/build-and-test.trx)、[无构建复核 TRX](current-product-b78eee24-20261216/nobuild-recheck.trx)及同目录原文。

**测量和结论。** 2,000 款游戏，5 次预热、30 次 `SearchText→FilteredCount`，30/30 次结果集均变化；干净复核 P50/P95/max 为 46/47/47 ms，首次构建运行为 46/60/61 ms。与产品 SHA 652 的 45/48/76 ms 比较，中位数差 1 ms、P95 差 −1 ms；尾值不稳定且测量终点只是 ViewModel 计数，不是 WPF 首绘。性能候选“实测收益不足”，没有修改产品实现。

**同 SHA 产品门禁。** 根入口 `GameSaveCenter-一键构建安装运行.cmd` 运行 ID `20261215T203634950Z-18870133` 实际调用 `GameSaveCenter-Run.cmd`，exit 0；TRX 共 2,349 项，2,277 通过、0 失败、72 未执行。构建、发布、ZIP/PEXT、0.6.73 隔离安装和六个程序集身份已核对。Windows [run #1964](https://github.com/Nikilua/GameSaveCenter/actions/runs/49641317737) 的基线 SDK [job 152888704812](https://github.com/Nikilua/GameSaveCenter/actions/runs/49641317737/job/152888704812) 与 SDK 10 [job 152888705353](https://github.com/Nikilua/GameSaveCenter/actions/runs/49641317737/job/152888705353) 均 completed/success。门禁来源为同 SHA 的[冻结记录](../task-13-freeze-20261216/README.md#可复核的交付门禁)。本批只增加测量和文档，没有源、测试、脚本、资源或打包改动；因此复用该 SHA 门禁，不重跑产品入口或 CI。

**临时输出。** 三个本批 `.tmp/comfort-task8-current-b78*` 目录通过路径边界、目录链/内容重解析点、Git 跟踪、嵌套工作树与活动测试进程核验后，以 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 清理并确认路径消失；共删除 341 个文件、110 个目录、逻辑 32,128,350 B。C 盘空余 6,255,820,800→6,255,820,800 B（变化 0），D 盘 5,379,235,840→5,412,265,984 B（增加 33,030,144 B）；卷变化可能含系统/用户活动，不能全归因于删除。成功 TRX、原始样本和失败诊断已归档；日志保留原始 `.tmp` 源路径供追溯，但没有文档依赖已删除目录。隔离 Playnite profile 与其他任务输出保留。精确记录见[清理 JSON](current-product-b78eee24-20261216/cleanup.json)。
