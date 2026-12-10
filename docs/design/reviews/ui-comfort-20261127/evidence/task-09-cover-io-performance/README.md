# Task 9：封面慢 I/O 与宿主首图响应

## 清单场景与已有覆盖

清单第 9 项要求在合成慢 I/O、离线封面下测量图库 SQLite 读取、首张封面可见、切换游戏后的过期工作及峰值并发；仅在证明确有玩家收益后优化。

- 自动化已有 `BackupCoverTests` 4/4，覆盖稳定身份、Offline/Reclassified；缩略图定向回归 16/16，覆盖取消、并发缓存边界、离线占位与刷新恢复。本轮在产品代码与 SHA `87da11d21319329520af976b41e3332dcddae21c` 一致的 checkout（当前 HEAD 仅有文档差异）上复跑这两组：Worker 4/4、Playnite 16/16，失败 0、跳过 0；本机仅安装 SDK 9.0.302，因此从仓库外启动 dotnet，构建/TRX 都放在独立 `.tmp/comfort-task9-focused-tests-87da11d2`。TRX 归档为 [Worker](tests/task9-87da-worker-covers.trx)（SHA-256 `B37957079C4CBD3302A9C57A2208C28E08C0288E44170588058C62D76E060A69`）和 [Playnite 缩略图组](tests/task9-87da-playnite-thumbnails.trx)（SHA-256 `4581AE6D2B7686CE03D625FE3B92D1E034B722A30538C5ECFDB13CEC2C09D1EE`）。
- 离屏同数据试验使用 10,139 条合成历史、36 项图库与 21 次重复查询。原 Worker 本地文件中位/P95 为 5.1893/5.6877 ms；32 本地加 4 缺失为 5.0060/5.2723 ms。把文件检查移出 reader 并限制为 4 路并发的未提交候选分别为 5.3702/5.7148 ms 和 5.3314/5.7123 ms，常规中位变慢约 3.5%/6.5%。单个不可达 UNC 两边均超过 7 秒；四个不同 UNC 均超过 10 秒。
- 候选 Worker 回归 7/7、0 失败、0 跳过，只证明本地候选。候选代码和测试已撤回，性能方案标记“实测收益不足”。
- 本轮新增最终产品 SHA 的可见 Playnite 测量。它补足正常本地图库首图和常规游戏切换观察；受控慢 I/O 的可见宿主、重叠旧请求和真实宿主峰值并发仍未覆盖。

## 最终产品 SHA 的隔离宿主

在产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 的 Playnite `0.6.73+87da11d21319329520af976b41e3332dcddae21c` 安装上使用隔离 profile `.tmp/comfort-task9-host-87da11d2/profile`，ProfileId 为 `6a101af9-401f-408d-8eb2-e1525ea44dae`。Playnite PID 32520，Worker PID 41064，Worker 可执行文件和数据目录均在该 profile；私有管道为 `GameSaveCenter.Worker.Isolated.Task9Perf.87da11d2`（事件管道 `...Events`），云上传关闭。`extensions.log` 中插件程序集 SHA-256 为 `EE117CBD5007753268EF50EB9D216DFA83D36729656C5644692080EE1D5C4B33`，MVID `16d0c038-d46b-43d0-a686-1b53b476ba26`。

Profile 有两款同名合成游戏：Playnite ID `75658223-6718-44b4-bde0-9fc23c501a58` 有 10,139 条历史；`16246ed8-8a3f-4a8d-87a0-be6840afbd5f` 有 233 条历史。Worker 数据库完整性检查通过。原始浅色测量时主题为 Light；随后在此隔离配置的设置窗口切换并保存 Dark。配置确认 `EnableUiAnimations=false`。实际切换操作使用键盘 Return。Playnite 窗口截图为 1040×700 DIP；右边缘拖拽尝试缩窄到 920 DIP 后画面仍为 1040 DIP，因此没有把更窄窗口计作通过。

## 可见首图测量

从实际 GSC 媒体页点击到首次画面的单次采样如下。时间来自[原始 capture CSV](host/media-first-visible-timings.csv)，是操作后截图的时刻，不是高精度输入到呈现事件追踪。

| 目标采样 | 实际截图时刻 | 可见状态 |
| ---: | ---: | --- |
| 100 ms | 181 ms | 媒体计数为 0，仍为空白占位 |
| 250 ms | 299 ms | 媒体计数仍为 0，仍为空白占位 |
| 500 ms | 573 ms | 已显示 9 项，首行合成封面可见 |
| 1000 ms | 1055 ms | 9 项持续显示 |
| 1500 ms | 1569 ms | 9 项持续显示 |

这是单次、全本地素材的热/普通 I/O 宿主采样：首批可见结果只可界定为晚于 299 ms 且不晚于 573 ms，不能推导慢盘收益。日志同一请求记录 `WorkspaceLoad=118.267 ms`、媒体页首次挂载布局 `39.718 ms`；9 张本地缩略图解码为 1–8 ms。Worker 读取耗时不等于动作到屏幕首绘。

浅色实际宿主对照：

![299ms 时仍无媒体项](host/light-first-299ms-1040x700.png)

![573ms 时首行媒体项可见](host/light-first-573ms-1040x700.png)

## 游戏切换、主题和输入

在两个实际游戏选框条目之间用键盘 Return 确认：大库（10,139 条历史）画廊显示 9 项 `perf-10000-cover-*`，切到小库（233 条历史）后约 100 ms 采样显示 13 项 `perf-100-cover-*`，随后反向切回约 100 ms 采样显示 9 项大库封面。清单文件截图保留两项不同 Playnite ID，实际浅色小库图及深色小库/大库图分别记录当前结果。没有在这两次普通本地请求中观察到旧库画廊留在新选择上；它们没有制造重叠慢请求，不能代替过期异步响应的竞态验证。

Dark 与减少动效下的键盘切换截图：

![Dark 主题小库 13 项](host/dark-small-1040x700.jpg)

| 宿主证据 | 画面 / 尺寸 | SHA-256 |
| --- | --- | --- |
| `host/light-host-home-worker-normal-1040x700.png` | Light 首页，两款合成游戏，Worker 正常，1560×1050 px（150% 下 1040×700 DIP） | `47BFD7659BCFB4638B18E37CD0E3B8626991426BE863731F66287127FE88880A` |
| `host/light-game-picker-ids-1040x700.png` | Light 游戏选框，两款同名游戏及不同 ID，1560×1050 px | `30F58223F793711684BB0FD8A932F4E80FA0B33609D08FAF54B420FA16ECF269` |
| `host/light-small-game-1040x700.png` | Light 小库当前媒体 13 项，1560×1050 px | `480A57173108FBEBA480C0B7F423D84C919CAC0DCFADD8C6AEDEFB3B7AE21CD1` |
| `host/dark-large-1040x700.jpg` | Dark 大库当前媒体 9 项，1040×700 截图 | `992c1f5e5afbfb057521604a09bc40201e5716e30ebbfe165707c3878ee8f586` |
| `host/dark-small-switch-after-100ms-1040x700.jpg` | Dark 键盘切换后约 100 ms，画廊已显示小库 13 项（游戏选框仍开） | `b79aecf727a1f994f90402520e47bc4fd9c900efd13b3bd50149fe7c8bbb8244` |
| `host/dark-small-1040x700.jpg` | Dark 小库当前媒体 13 项，菜单已关闭，1040×700 截图 | `da7e7f0fdac3ea83281394dc07973b0d285bb65ecfb3a50d5d8bd530fa0db155` |

UIA 主树仍为 `EmptyWindowAutomationPeer`，未声称读屏/UIA 客户端覆盖。更窄于 1040 DIP 的尺寸没有实际宿主证据。

## 当前 checkout 定向回归（2026-12-07）

当前 checkout `037270759dde73d2279b24a96991f2f59efe2e69` 重新构建并执行两组回归，使用 SDK 9.0.302，TRX 位于隔离 `.tmp/comfort-task9-current-03727075` 后归档于本目录。Worker `BackupCoverTests` 为 4/4 通过、0 失败、0 跳过；Playnite `AsyncThumbnailLoaderTests|R09ThumbnailPlaceholderBehaviorTests|R18ThumbnailBudgetTests` 为 16/16 通过、0 失败、0 跳过。总计 20/20，退出码均为 0。具体见 [Worker 当前 checkout TRX](tests/task9-03727075-worker-covers.trx)（SHA-256 `FAEBF149CFFFF0435B9B41741C2B59AF76E2EB06CDB5B4D1464ECB09037889AD`）、[Playnite 当前 checkout TRX](tests/task9-03727075-playnite-thumbnails.trx)（SHA-256 `A061C491B97AE926231E0356EFA934AADBF0D4DA12A97E894A8EC615E31AE85C`）、[Playnite 控制台记录](tests/task9-03727075-playnite-focused-run.log)和[结果摘要](tests/task9-03727075-current-checkout-summary.txt)。

任务9相关的 Worker 封面存储、缩略图加载器和上述测试文件与产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 无源码差异。87da 的真实宿主图仍只代表安装过的 87da 产品整包；它验证的是与当前 checkout 相同的封面/缩略图文件，不宣称当前整包被重新安装。封面查询和首图的历史受控慢 I/O、正常宿主数据、性能候选及边界仍按本 README 记录；当前仍缺真实宿主慢路径、过期请求重叠和峰值并发。
### 同源实现与当前产品 SHA

逐文件比较产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 与当前集成 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b`，Task9涉及的 `SqliteStateStore.BackupCovers.cs`、`Converters/AsyncThumbnailLoader.cs`、`BackupCoverTests.cs`、`AsyncThumbnailLoaderTests.cs`、`R09ThumbnailPlaceholderBehaviorTests.cs`、`R18ThumbnailBudgetTests.cs` 均无差异。因此，87da隔离宿主的正常本地首图及同名游戏切换操作可作为当前这些实现的可见场景证据；它仍是87da安装包截图，不能冒称FFB包重新操作。当前FFB包的入口和双SDK门禁由Task8 README/run #1807记录。本同源关系不覆盖慢I/O可见首图、重叠旧请求、峰值宿主并发或窄窗缺口。
## 状态与门禁

- 性能候选：**实测收益不足**。本地/缺失文件前后对照没有收益，不可达 UNC 也没有缩短，未提交产品优化。
- Task9 整体：**待验及原因**。正常宿主首图、普通同名游戏键盘切换、Dark/Light、关闭动画及 1040×700 窗口已有实证；仍缺受控慢 I/O 下的可见宿主首图、切换时旧请求重叠/过期结果验证、实际宿主峰值并发，以及低于 1040 DIP 的可见窗口操作。
- 根目录产品入口与双 SDK 门禁沿用同一产品 SHA 的既有验收：`GameSaveCenter-一键构建安装运行.cmd` 实际调用 `GameSaveCenter-Run.cmd` 并 exit 0；完整 TRX 2,171 项，2,113 通过、0 失败、58 跳过；构建、发布、ZIP/PEXT、隔离安装版本及六程序集身份均匹配 `0.6.73+87da11d21319329520af976b41e3332dcddae21c`。六项为 `GameSaveCenter.Playnite.dll`、`GameSaveCenter.Core.dll`、`GameSaveCenter.Contracts.dll`、`Worker/GameSaveCenter.Worker.dll`、`Worker/GameSaveCenter.Core.dll`、`Worker/GameSaveCenter.Contracts.dll`。GitHub Windows workflow [run #1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 的基线 SDK job [145992891887](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891887) 与 SDK 10 job [145992891677](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891677) 均 completed/success。详见[同 SHA 产品验收日志](../../../../../ai/WORKLOG.md#2026-12-06-图三设置路径字段布局最终验收)。本次仅增加证据和文档，不重跑产品入口。

历史候选的完整 JSON、7/7 TRX 和 CS0826 初始量测器诊断保留在本目录；原 Task9 前后 Worker 测量及离屏 UI 覆盖仍按本 README 中的汇总维护。此前 12/04 清理请求被审查策略拒绝的原始记录在[工作日志](../../../../../ai/WORKLOG.md#2026-12-04-舒适度任务-9-封面慢路径同数据前后测量)。


## 2026-12-09 当前产品源适用性复核

**场景与源比对。** 对照[清单第9项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#9-编号)：10,139 条历史/36 张画廊、普通与慢 I/O、首张可见、游戏切换及丢弃迟到结果。产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 与已有可见宿主 SHA `87da11d21319329520af976b41e3332dcddae21c` 之间，`SqliteStateStore.BackupCovers.cs`、`AsyncThumbnailLoader.cs`、`MediaThumbnailConverter.cs`、`AsyncThumbnailImage.cs`、`MediaThumbnailPreview.cs`、`MediaCenterView.xaml`/`.xaml.cs`，以及 `BackupCoverTests`、`AsyncThumbnailLoaderTests`、`AsyncThumbnailImageTests`、`MediaThumbnailConverterTests`、`R09ThumbnailPlaceholderBehaviorTests`、`R18ThumbnailBudgetTests` 均无差异。共享 `WpfUiProduction.xaml`/`DesignTokens.xaml` 的唯一变化是日历日期格高度资源，不影响媒体页控件。

**可复用范围。** 87da 宿主可见的正常本地首图、同名游戏键盘切换、Light/Dark、关闭界面动效及 1040×700 DIP 结果因此仍适用于 4a9 的相同媒体页面/加载实现，对应子场景登记“已有证据满足”。Task9 当前 checkout 的 Worker 与 Playnite 定向测试共20/20，4a9当前选框微基准5/5；既有慢 I/O 前后测量没有证明玩家可感知收益，封面性能候选继续“实测收益不足”。这些结果不能外推到慢 I/O 下的可见首图、重叠旧请求、峰值宿主并发或低于 1040 DIP 的窗口。

**当前宿主/交付边界。** 实机截图仍来自安装 SHA 87da 的隔离 profile，不冒称为 4a9 包。4a9 的 Windows #1836 两 SDK jobs 已成功；本机 4a9 根入口此前因隔离 PID `40980` 预检 exit 1，未调用 `GameSaveCenter-Run.cmd`，没有 4a9 安装身份和当前源可见宿主结果。此次只读源比较和更新文档，未启动 Playnite、改合成数据或产品文件。Task9 总项继续“待验及原因”，缺口按上段列明；Task13 冻结验收仍最后执行。

## 2026-12-10 当前产品 SHA 545 缩略图测试复核

**场景、既有证据与缺口。** 对照[清单第9项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#9-编号)：慢 I/O/离线封面、首张可见、游戏切换后过期工作和峰值并发。普通本地首图、同名游戏键盘切换、Light/Dark、关闭动效与 1040×700 DIP 的可见证据来自 87da 隔离宿主；与当前产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7` 的 Task9 Worker/Playnite 相关文件逐项比较无差异，因此这些正常路径子场景仍可复用，但不代表当前包重放。

**自动化覆盖。** 545 同 SHA 根入口的隔离 Release TRX 中，Task9 相关 `BackupCoverTests` 为 4/4，缩略图/占位/缓存行为类为 21/21，合计 25/25 通过、0 失败、0 NotExecuted。覆盖包括离线/重新归类封面状态、路径变化清掉旧帧、UI 排队期间卸载丢弃迟到解码、取消、并发滚动解码/缓存界限、滚动越界后的旧失败丢弃和缓存文件释放。ProductVersion 为 `0.6.73+545180e884abe4b1957bd75fb8f1e56b7123f2a7`；TRX 原件与哈希归档于 [`tests/current-source-545180e8/summary.json`](tests/current-source-545180e8/summary.json)。同 SHA 根入口 TRX 共 2,184 项（2,114 通过、0 失败、70 NotExecuted），隔离安装六程序集身份一致；Windows workflow [#1869](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544) 的基线与 SDK 10.0.401 两个 job 均 `completed/success`，详见[同 SHA 最终门禁记录](../../../../../ai/WORKLOG.md)。

**性能和当前可见宿主边界。** 已有普通/缺失文件与不可达 UNC 对照没有收益：文件检查移出 reader、限制 4 路并发的候选在本地中位略慢，4 个慢 UNC 都仍超时，故性能方案“实测收益不足”，未改产品代码。本批没有实际宿主操作；当前隔离 Playnite 仍无可用主窗口。慢 I/O 下可见首图、真实窗口中的游戏切换旧请求竞态、宿主峰值并发及低于 1040 DIP 的窗口仍缺证据，Task9 总项继续“待验及原因”。Task13 冻结验收仍最后。

### 2026-12-10 当前源聚焦复跑补充

对照[清单第9项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#9-编号)。产品代码及测试仍为 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7`；本轮检出 `0781d66072eabc095f2ae0d6a06d1d03a816153f` 的 `src/` 与 `tests/` 相对该产品 SHA 无差异。机器仅有 SDK 9.0.302，故从仓库父目录启动 dotnet，显式传入仓库源根和 checkout SHA 构建元数据；这不是 SDK 8.0.423 的替代门禁。

定向复跑 `BackupCoverTests` 为 4/4、`AsyncThumbnailLoaderTests` 为 7/7，合计 11/11 通过、0 失败、0 NotExecuted，测试命令 exit 0。TRX 原件在同一证据目录的 [Worker](tests/current-source-545180e8/worker.BackupCoverTests-focused-20261210.trx)（SHA-256 `1A6A46EA206FCD0BF7ABA50C5521408A5E4D719A9790BCEE2747F766C25F4FA6`）及 [Playnite](tests/current-source-545180e8/playnite.AsyncThumbnailLoaderTests-focused-20261210.trx)（SHA-256 `D8CAB820D89B7A38728964968F28B80DECAD86DC26CD8769BE94510D124412B7`）。Playnite 测试构建输出有 NU1900，原因是无法读取 NuGet 漏洞数据源；用例仍全部通过。一次未限制 MSBuild 节点的 shell 尝试 exit 1，但没有 dotnet 输出或 TRX，不能算测试失败；原观察记录保存在 [诊断](diagnostics/current-20261210-worker-attempt1-shell-result.txt)，随后同一测试以 `-m:1` 完整通过。11 项是对既有同 SHA 根入口 25 项子集的复核，不重复加到根入口计数。

本复跑不增加可见宿主或慢 I/O 的数据。既有同数据测量显示文件检查移出 reader/限流候选在本地样本更慢、不可达 UNC 仍超时，未证明玩家收益，故不改性能实现，候选“实测收益不足”。普通本地首图、同名游戏键盘切换、双主题、关闭动效和 1040×700 DIP 继续“已有证据满足”；慢 I/O 可见首图、宿主重叠旧请求/峰值并发和低于 1040 DIP 仍“待验及原因”，Task9 总项保持“待验及原因”。本次仅复核与记录，未操作桌面或改产品代码；产品 SHA 545 的入口/安装身份及 Windows #1869 双 SDK 成功结果沿用唯一同 SHA 记录，文档提交不重跑产品入口或 CI。

**临时输出清理。** `.tmp/comfort-task9-current-545-20261210` 解析位置严格在仓库 `.tmp`；目标及路径链/内容均无重解析点、Git 跟踪文件或工作树引用，也没有 dotnet/testhost/vstest/MSBuild 进程。PowerShell `Remove-Item -LiteralPath -Recurse -Force` 后目标消失。删除7个临时文件，逻辑量470,354 B。C盘余量 `6,304,862,208→6,304,862,208` B（变化0）；D盘余量 `26,103,095,296→26,103,582,720` B（增加487,424 B）。删除量与卷余量分开记录；两个TRX和首次无输出尝试记录已保留在此唯一 Task9 证据目录。

<a id="task9-current-product-17324e4f"></a>
## 2026-12-11 当前产品 SHA 17324 Task9 缩略图回归复核

**清单场景与原证据。** 对照[清单第9项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#9-编号)：合成慢I/O/离线封面下的图库读取与首图、切换游戏后旧请求、峰值并发。已有 87da 隔离 Playnite 记录正常本地首图、同名/不同库键盘切换，以及 Light/Dark、关闭动效、1040×700 DIP；它不是当前 17324 包重放。旧 Worker 基线和候选比较显示本地查询中位数约慢3.5%/6.5%，4个不同不可达 UNC 均超过10秒；候选已撤回，标记“实测收益不足”，不改实现。

**当前源与自动化。** checkout `19079143d54e65623db1a253dac6fcad3b0b430f` 的 `src/tests` 对应产品 SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72`。对比 Task9 545产品源，唯一差异是日历 `DesignTokens.xaml` 与日历键盘测试；Task9十个 Worker/缩略图实现和测试文件均无差异。SDK9.0.302、VSTest17.14.1，从当前源隔离Release重建并复跑：`BackupCoverTests` 4/4，`AsyncThumbnailLoaderTests`、R09 placeholder 与 R18 budget 16/16，`AsyncThumbnailImageTests` 与 `MediaThumbnailConverterTests` 5/5；总计25/25通过、0失败、0跳过，三条命令均 exit 0。Worker测试程序集 ProductVersion `0.6.73+19079143d54e65623db1a253dac6fcad3b0b430f`，SHA-256 `2B4E262D300AC3FEBDF515A869286E3D0F8489BE134B4AB9A3ACBF44D8D132E5`；Playnite测试程序集同ProductVersion，SHA-256 `0AE96A0D12409569B76C7EB3A5052CE545B3ADABB849DF7703DC07851DDEECC7`。分组计数、TRX哈希和程序集身份见[Task9 当前产品源摘要](tests/current-source-17324e4f/summary.json)、[Worker TRX](tests/current-source-17324e4f/worker.BackupCoverTests.trx)、[缩略图/占位/预算 TRX](tests/current-source-17324e4f/playnite.AsyncThumbnailLoader-Placeholder-Budget.trx)及[图像/转换器 TRX](tests/current-source-17324e4f/playnite.AsyncThumbnailImage-MediaThumbnailConverter.trx)。原始成功控制台按字节保存在[诊断压缩包](diagnostics/current-source-19079143/task9-current-source-sdk9-transcripts.zip)。

**状态、实机边界与交付。** 当前源码自动化子场景“已实施并验证”；普通本地首图/游戏切换/双主题宿主路径“已有证据满足”（来源87da，Task9相关实现文件在17324仍未变），性能候选“实测收益不足”。本批没有操作桌面、生成新的离屏图或慢盘宿主，因此受控慢I/O可见首图、宿主重叠旧请求、峰值并发和低于1040 DIP仍“待验及原因”，Task9总项保持“待验及原因”。没有产品文件变化，不重跑一键入口或文档CI；复用产品 SHA `17324e4f` 根入口exit 0、TRX 2,184（2,114/0/70）、ZIP/PEXT、安装版本/六程序集，以及Windows [#1890](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234) 基线job [149353278424](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353278424) 与 SDK10 job [149353279478](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353279478) completed/success。Task13冻结验收仍最后。
**临时构建清理。** `.tmp/comfort-task9-current-source-19079143-20261211` 严格位于仓库 `.tmp`，核对646文件/239目录、175,269,302 B；路径链及内容无重解析点、Git跟踪文件、嵌套仓库/工作树引用或运行进程。三份TRX、摘要和成功原始控制台归档到 `tests/current-source-17324e4f/` 与 `diagnostics/current-source-19079143/` 后，执行 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 并确认目标消失。逻辑删除175,269,302 B；C盘空余5,703,491,584→5,703,491,584 B（变化0），D盘22,771,318,784→22,948,147,200 B（+176,828,416 B）；卷余量变化不全归因于逻辑删除。保留当前产品安装和既有宿主资料；未清理其他任务产物。