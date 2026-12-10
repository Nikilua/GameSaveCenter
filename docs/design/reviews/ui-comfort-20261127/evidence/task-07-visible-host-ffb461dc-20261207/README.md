# 任务 7：最终产品 SHA 带数据宿主复核

## 场景与状态

对照[舒适度清单第 7 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：列表与详情往返、回顾图跨行换位、搜索或筛选后定位，并检查窄窗、焦点和选择。

| 子场景 | 状态 | 证据与边界 |
|---|---|---|
| 紧凑视口、回顾编排、调整大小、日期导航 | 已实施并验证 | [当前代码定向回归](../task-07-current-checkout-20261207/summary.json)：72/72 通过，0 失败、0 跳过。测试 checkout `06dcc46c28c82625c943b6de2a1e3dc20c12f1b8` 的源码/测试与其记录的产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 相同；本轮最终宿主包为 `ffb461dcfe92b969c5c2d11021599bced6ac6b6b`，另由该 SHA 的根入口完整回归覆盖。 |
| 窄窗历史搜索、选中详情和恢复保护 | 已实施并验证 | 浅色实机页显示 100 / 10,139 条；全历史精确查询命中 1/1，打开版本详情可见“先创建引导当前快照、完成后可撤销”的安全恢复提示。只查看提示，没有执行备份或恢复命令。 |
| 进度图选择及深浅主题 | 已实施并验证 | 实机图库载入 9/9，回顾选择 3/9；在隔离设置页保存深色后，插件页面实际切为深色。设置页实际显示“启用界面动画”关闭，并保留深色主页面证据。 |
| 回顾顺序跨行换位、移除后重预览 | 已有证据满足 | [Task15 实际宿主证据](../task-15-icon-buttons-20261204/README.md)记录按钮样式包 SHA `870ee4766823b61d1d059f4aae14995c10a5695f` 下 9 项画廊的 8→7、移除及 7 项重预览，并实测键盘换位/恢复、浅深主题与减少动效。与当前产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b` 比对，`SaveCenterView.xaml`、`WpfUiProduction.xaml`、`DashboardViewModel.ProgressRecap.cs` 和 `ProgressRecapOrderBehaviorTests.cs` 完全相同；`SaveCenterView.xaml.cs` 差异只涉及日历焦点/方向键处理，DesignTokens 差异只涉及设置字段标签。当前 SHA 的实机图库 9/9 与3/9选择及 #1807 两侧门禁另见本 README。故复用该同源回顾操作证据，不声称本次重跑了当前包的换位动作。 |
| UI Automation / 读屏顺序 | 待验及原因 | 当前最终包的可见宿主树仍只有 `EmptyWindowAutomationPeer`，未取得控件顺序或屏幕阅读器播报实证。 |

任务 7 总项仍为“待验及原因”：列表/详情与搜索定位已有当前 SHA 宿主证据，回顾跨行换位/移除/预览由同源 Task15 实际宿主证据满足；仍缺当前可见宿主的 UIA/读屏顺序证据。本轮没有修改产品代码、资源或测试。最新隔离副本的数据库和媒体路径核验、CUA复核结果见下节；自动化、离屏和实际 Playnite 证据分开记载。

## 2026-12-07 同源宿主证据与隔离复核

**Task15 同源宿主操作复用。** Task15 实际 Playnite 在产品 SHA `870ee4766823b61d1d059f4aae14995c10a5695f` 上完成 9 项画廊的第 8 项上移到第 7 项、移除并重预览 7 项，以及浅/深主题、键盘恢复和减少动效操作，截图与 PNG 哈希见[Task15 唯一 README](../task-15-icon-buttons-20261204/README.md)。与当前产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b` 比对，回顾 XAML、`WpfUiProduction.xaml`、`DashboardViewModel.ProgressRecap.cs`、行为测试完全相同；`SaveCenterView.xaml.cs` 的差异只在日历键盘导航，`DesignTokens.xaml` 的差异只在设置字段标签。故该真实操作适用于同一回顾页面/命令实现，登记为子场景“已有证据满足”；这不是声称在 ffb461 安装包上重新点过换位。当前 ffb461 的 9/9 图库和 3/9 选择、根入口和 #1807 双 SDK 门禁见本 README 上文。

**最新隔离副本。** 为复核 Task7 另从 Task8 合成 profile 克隆到 `.tmp/comfort-task7-recheck-4b097330/profile`，唯一 ProfileId `cd900037-7e00-4b4b-a3a2-4147029ee210`、DeviceId `61da86fce86c4a4f85ed3659ef38f5e7`。Playnite 数据库、GameSaveCenter Worker 数据、扩展配置、Ludusavi 与 fixture 均重定位到该副本；请求/事件私有管道分别为 `GameSaveCenter.Worker.Isolated.Task7.4b097330.61da86fce86c4a4f85ed3659ef38f5e7` 与 `GameSaveCenter.Worker.Events.Isolated.Task7.4b097330.61da86fce86c4a4f85ed3659ef38f5e7`，云上传关闭。克隆含986个文件、309,452,444 B，路径链与内容没有重解析点、Git跟踪文件或嵌套工作树。Worker SQLite `integrity_check=ok`、外键违规0；22条媒体记录中21条已核验本副本文件存在且SHA-256匹配，另1条仍是缺失媒体数据。旧目录中的绝对媒体路径已在副本数据库中改写至本 profile，未修改 Task8 源 profile。

**CUA 尝试与关闭。** 第一次可见启动确认插件主页、合成同名游戏和 Worker；打开媒体中心看见9条记录，但发现克隆路径遗留，故关闭后完成上述隔离修正。修正后重启的窗口从 Computer Use 新鲜窗口列表选出并尝试激活，`get_window_state` 与一次 Escape 复核仍返回1707×919 Codex/Tabby桌面截图，无法验证画廊图像或换位；没有把这次重试计为当前 ffb461 宿主通过。Playnite PID 59576、Worker PID 59416 使用上列隔离路径，经官方 `--shutdown --userdatadir` 正常退出，shutdown exit 0，二者均已结束。profile 保留供后续可见桌面恢复时复用。

Task7 总项仍待 UIA/读屏顺序核验；不得将 UIA 空 Peer 描述为通过。Task13 冻结验收仍最后。

## 实际 Playnite 宿主

- 产品/安装身份：最终产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b`，版本 `0.6.73`；插件与 Worker 均报告 `0.6.73+ffb461dcfe92b969c5c2d11021599bced6ac6b6b`。根入口安装的六个程序集身份与该版本及 SHA 一致，实际插件 DLL 从本隔离 profile 的扩展目录加载。
- 隔离 profile：`.tmp/comfort-task7-visible-ffb461dc-profile`。Worker 数据位于该 profile 的 `GameSaveCenter`，请求与事件私有管道分别为 `GameSaveCenter.Worker.Isolated.task7.ffb461dc.1c88fe17`、`GameSaveCenter.Worker.Events.Isolated.task7.ffb461dc.1c88fe17`。没有访问真实游戏库。
- 实机窗口截图为 763×644。浅色页面完成历史列表、搜索和详情操作；深色设置保存后，同一插件图库显示深色页面和 3/9 选择。Worker 状态显示“正常”，Ludusavi 显示“可用”。
- 关闭前身份核对：Playnite PID 45364，命令行 `--userdatadir` 指向上述 profile；Worker PID 46020 的可执行文件及父进程均属于该 profile/Playnite。使用官方 `--shutdown --userdatadir` 正常退出，入口 exit 0；确认两个 PID 均退出，没有强制结束进程。
- 实际界面操作、当前图片及其 SHA-256：

| 视图 | 截图 | SHA-256 |
|---|---|---|
| 初始浅色插件页 | [initial-light-760x640-dashboard.png](host/initial-light-760x640-dashboard.png) | `f697d0246fc4de22978902caf0e45e525bc74dcc9c86166e8d58838f6d4e46b3` |
| 浅色历史列表 | [save-history-light-760x640-initial.png](host/save-history-light-760x640-initial.png) | `9e1b0cf33e7c99de19f078b6a52cad96820cdb5eabaad8ba44e9b68c607b2cee` |
| 全历史搜索 1/1 | [save-history-light-760x640-search-all-1of1.png](host/save-history-light-760x640-search-all-1of1.png) | `c03ddf228ad5ebbad84fb63ba4e28f5bfce90cd9a214975c314804fe41cd880b` |
| 选中版本与安全恢复提示 | [save-history-light-760x640-selected-details.png](host/save-history-light-760x640-selected-details.png) | `449de3c0744ff0c0d1cfdaf0cd830fe9cae0ec60e35c785dd0dbce250744bedf` |
| 浅色图库 3/9 与键盘焦点 | [progress-gallery-light-760x640-3of9-order.png](host/progress-gallery-light-760x640-3of9-order.png) | `bba19d623aae8b40f084e5bb46aa80e2f7498f6ea5d0b1246651a86f14fe2561` |
| 深色图库 3/9 | [progress-gallery-dark-760x640-3of9-after-theme.jpg](host/progress-gallery-dark-760x640-3of9-after-theme.jpg) | `a50594cf0a5005788dbd5ce31c547d813b5e422f3cab357b9ea54d03b5a5ca34` |
| 深色设置、界面动画关闭 | [settings-dark-reduced-motion-off-700x600.jpg](host/settings-dark-reduced-motion-off-700x600.jpg) | `32fd3b8c2c7335afa144ef1e22b46c1a9aa6cb515ffa8a51c0dec5cd340b37ed` |

## 根入口与 CI

产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b` 已实际运行仓库根目录 `GameSaveCenter-一键构建安装运行.cmd`，入口调用 `GameSaveCenter-Run.cmd` 并以 exit 0 结束；构建、测试、发布、ZIP/PEXT 打包、隔离安装和启动完成。TRX 汇总 2,171 项：2,113 通过、0 失败、58 跳过。安装版本为 `0.6.73`，六个程序集的版本及 build identity 均匹配 `0.6.73+ffb461dcfe92b969c5c2d11021599bced6ac6b6b`。隔离 Playnite 的主页及本页记录的历史/图库均由已安装该 SHA 的插件实际显示。

Windows [run #1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 对同一产品 SHA 的两个 job 均 completed/success：基线 [job 146280996086](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996086)，SDK 10.0.401 [job 146280996431](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996431)。

## 磁盘与临时数据

本批没有删除文件，逻辑删除 0 B，没有可归因于清理的卷余量回收。收尾 C 盘可用 `5,797,683,200` B，D 盘可用 `4,081,029,120` B。最终宿主 profile 继续保留，供下一个独立性能批次从同一合成数据种子复制；历史 Task7 测试目录 `.tmp/comfort-task7-current-06dcc46c-tests` 仍保留，其既有精确清理请求曾在 PowerShell 启动前被自动审查拒绝，未换其他删除方式。其已归档 TRX 见上方定向回归摘要。

## 2026-12-09 当前源行为适用性复核

**场景与比较范围。** 对照[清单第7项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#7-编号)：历史列表/详情往返、搜索或筛选后定位，回顾图跨行换序/移除后重预览，以及键盘、窄窗和恢复保护。产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 与本 README 的实机 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6`、Task15 换序宿主 SHA `870ee4766823b61d1d059f4aae14995c10a5695f` 比较：`DashboardViewModel.ProgressRecap.cs`、`ProgressRecapSelectionOrder.cs`、`ProgressRecapOrderBehaviorTests.cs`、`R06SaveHistorySelectionFrameBehaviorTests.cs` 均无差异。变化文件仅为 `SaveCenterView.xaml`/`.xaml.cs`、`WpfUiProduction.xaml`、`DesignTokens.xaml` 和日历测试，内容限全宽行内日历、方向键焦点与日历高度资源，以及设置页标签 token；不会改变历史详情命令或回顾排序命令。当前日历回归 41/41 见 Task18 唯一 README。

**可复用证据与限制。** ffb 历史搜索 1/1、版本详情安全恢复提示、深色图库 9/9/选择与 870ee 的 8→7/移除/重预览/键盘焦点操作，适用于这些未变业务路径，对应子场景登记“已有证据满足”。截图仍分别来自旧产品包；不证明 4a9 的行内日历布局或安装包实机。Task7 当前源完整入口沿用隔离 PID `40980` 的预检失败记录，入口未调用 `GameSaveCenter-Run.cmd`，也没有 4a9 安装身份。

**待验状态。** 实机主窗口 UIA 仍为 `EmptyWindowAutomationPeer`，没有实际可读屏顺序或播报证据。当前源 UIA/读屏子场景和 Task7 总项均“待验及原因”；4a9 Windows #1836 两 SDK jobs 已 success。本批仅做文件级适用性核对，没有启动 Playnite或改合成 profile；Task13 冻结验收仍最后执行。

## 2026-12-10 当前产品 SHA 545 根入口行为复核

**场景与可复用证据。** 对照[清单第7项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#7-编号)：历史列表/详情往返、搜索或筛选后定位、回顾图跨行换序/移除并重预览。ffb 的窄窗历史搜索、版本详情安全提示、深色图库选择与 Task15 的 8→7、移除、重预览宿主操作仍只表示旧包中的实际操作；Task7 相关历史与回顾业务实现经逐文件比较与当前产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7` 一致，因此未变路径可复用，不能声称在 545 安装包重放。

**自动化和产品门禁。** 545 同 SHA 根入口 TRX 中，`CompactWorkspaceTableViewportBehaviorTests` 18/18、`ProgressRecapOrderBehaviorTests` 20/20、`R07ResizeStressBehaviorTests` 1/1、`R11HistoryTimeNavigationBehaviorTests` 41/41，合计 80/80 通过、0 失败、0 NotExecuted。较 12 月 7 日的 72/72 汇总，增加的 8 个用例来自与 Task18 共用的 R11 当前日历覆盖，不表示回顾排序逻辑发生改变。四份原始 TRX 和哈希见[当前 SHA 摘要](tests/current-source-545180e8/summary.json)。产品 SHA 根入口上一批 exit 0、TRX 2,184 项（2,114/0/70）、隔离安装六程序集身份匹配；Windows workflow [#1869](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544) 的基线与 SDK 10.0.401 job 均成功，详见[门禁记录](../../../../../ai/WORKLOG.md)。本批仅整理同 SHA 证据，不改代码或重跑入口。

**状态与缺口。** 历史搜索/详情旧宿主子场景与 Task15 回顾换序子场景为“已有证据满足”，当前四组定向自动化为“已实施并验证”；实际 UIA/屏幕阅读器顺序仍“待验及原因”，Task7 总项保持“待验及原因”。本轮 Computer Use runtime 初始化失败且桌面控制状态仍为 `user`，没有抢占或操作桌面；因此没有新的当前 SHA 可见宿主证据。Task13 冻结验收仍最后执行。

## 2026-12-11 当前产品 SHA 17324e4f 定向回归

**清单场景、已有覆盖与缺口。** 对照[清单第7项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#7-编号)：历史列表/详情往返、回顾图跨行换位、搜索或筛选后定位，并检查窄窗、焦点与恢复保护。当前 checkout 的 `src/`、`tests/` 与产品 SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 完全一致；checkout HEAD 是其后的纯文档 SHA `2b8062ffabef3af6a56bc5c4ff1cf36b95352fc4`。

**自动化证据。** SDK 9.0.302 / VSTest 17.14.1 / Release / net472 的四组定向回归为 `CompactWorkspaceTableViewportBehaviorTests` 18/18、`ProgressRecapOrderBehaviorTests` 20/20、`R07ResizeStressBehaviorTests` 1/1、`R11HistoryTimeNavigationBehaviorTests` 41/41，合计 80/80 通过、0 失败、0 跳过，dotnet test exit 0。测试程序集身份绑定 checkout SHA `2b8062ff`，ProductVersion `0.6.73+2b8062ffabef3af6a56bc5c4ff1cf36b95352fc4`，程序集 SHA-256 `D85BFE3212E49C6842BFE85C0B708EFB4D5C45908C7CEF8C4BE415EF85A95311`。唯一 TRX 与原始控制台见[当前源摘要](tests/current-source-17324e4f/summary.json)。

首次尝试把测试程序集身份设为产品 SHA `17324e4f`，但源码 checkout HEAD 已是纯文档 SHA `2b8062ff`。80 项中79通过，另1项被 `TestRepositoryContext` 的身份保护阻止读取源码，0跳过；原始 TRX/控制台保存在 `diagnostics/identity-mismatch-first-attempt-20261211/`。我按提示以精确 checkout SHA 重建后完整复跑80项，未改断言、筛选或产品源码。

**证据边界与状态。** ffb 的窄窗历史搜索/详情安全恢复提示、Task15 的9项合成画廊跨行换位/移除/重预览及键盘焦点证据仍只代表其记录过的可见旧包；回顾排序 ViewModel 和命令测试与17324相同。17324 把日历由浮层移入历史页流内，旧截图不证明当前联合布局、首屏滚动和窄窗选择效果。本轮设置宿主尝试进入禁用 GameSaveCenter 的 Playnite 安全模式，没有在当前 SHA 可见页操作历史或读取 UIA/读屏顺序。因此自动化子场景“已实施并验证”，旧宿主不变操作“已有证据满足”，当前可见历史页与 UIA/读屏顺序“待验及原因”，Task7 总项保持“待验及原因”。图库按钮形态可见于[Task15唯一实机图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，真实库没有9项进度时用这份合成宿主图查看，不需改变真实库。

**根入口与 CI。** 产品 SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的根目录一键入口已调用 `GameSaveCenter-Run.cmd` 并 exit 0；Release、测试、Worker 发布、ZIP/PEXT、隔离安装、0.6.73 版本和六程序集身份均与该 SHA 一致。完整TRX 2,184项（2,114通过、0失败、70跳过/NotExecuted）。Windows [run #1890](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234) 的基线 job [149353278424](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353278424) 与 SDK 10 job [149353279478](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353279478) 均 completed/success；由[Task18唯一门禁记录](../task18-calendar-isolated-host-870ee-20261206/README.md)复用。本批无产品源码、测试、脚本或资源变化，不重跑产品门禁。

**临时文件清理。** 已将成功 TRX 和身份保护首跑 TRX/控制台归档到本 Task7 唯一证据目录。清理前核验两个指定 `.tmp` 输出目录的来源、路径链与内容无重解析点、无跟踪文件/嵌套工作树/文档引用/进程占用；仅用精确 `Remove-Item -LiteralPath ... -Recurse -Force` 删除，四个文件、四个目录、逻辑 276,883 B，删除后路径均消失。C盘余量 5,503,811,584→5,503,778,816 B（−32,768，非清理收益），D盘 22,670,643,200→22,670,860,288 B（+217,088）。设置审计 profile 仍保留供后续宿主重试。
