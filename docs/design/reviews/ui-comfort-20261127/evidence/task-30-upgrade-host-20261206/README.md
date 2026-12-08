# Task30：当前版本升级与可见宿主复核

对应[舒适度清单第 30 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)。本轮补齐当前产品代码 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的 0.6.73 隔离宿主、私有 Worker IPC、浅/深主题、实际键盘选择与 SQLite 升级后检查。没有修改产品代码。总状态仍为“待验及原因”：首次/再次打开历史、通知和媒体页面的**应用级页面耗时**没有同一方法的可比记录；CUA 往返时间不作为页面耗时。

## 场景与既有覆盖

清单要求从隔离的 0.6.72 配置和 SQLite 副本升级到 0.6.73，包含两款同名游戏、不同备注、无封面备份及视图偏好，并在首次和再次打开历史、通知、画廊时仍可用。2026-12-02 的[旧版可见升级记录](../../../../../ai/WORKLOG.md#2026-12-02-舒适度任务-30-可见升级对照)已记录真实 0.6.72 宿主、两条历史、通知空态和未配图状态；当时没有私有 IPC、浅色和可用键盘切换证据。2026-12-01 的[迁移与配置回归记录](../../../../../ai/WORKLOG.md#2026-12-01-舒适度任务-30-上一版合成设置和数据库复核)有 21 项数据库/通知/封面和 13 项设置往返测试，以及单进程读取时间；这些时间不代表 Playnite 的页面打开时间。

本次隔离副本原先没有历史记录。0.6.72 Worker 启动并初始化了旧版数据库后，正常关闭该宿主，再通过 SQLite 旧 schema 注入两条合成历史记录和各自的有效 163 B ZIP。因而本次证明 0.6.72 schema 中的记录可被 0.6.73 读取，不声称这两条记录是本次由 Worker 写入。旧版 Worker 生成历史数据的证据仍以 2026-12-02 记录为准。

## 隔离身份与安装

- Playnite 使用独立 profile：`.tmp/comfort-task30-a56-upgrade/profile-host`，profile ID `4dfa328b-a325-4459-b393-c66977e7e4d6`；合成库共 66 款游戏。未访问真实库。
- 插件安装目录：`profile-host/Extensions/GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec`；Worker 数据目录：`profile-host/GameSaveCenter`；存档目录：`profile-host/SafeSaves`。云上传关闭。
- 旧插件安装副本保存在 `.tmp/comfort-task30-a56-upgrade/old-extension-installed-072`，manifest 为 0.6.72。当前 manifest 为 0.6.73。当前六个程序集（根目录 Contracts、Core、Playnite 和 Worker 子目录 Contracts、Core、Worker）的 ProductVersion 均为 `0.6.73+a56db8a11e6f2a831a5ce600aac9b9daabb04f59`，并逐个与 `artifacts/GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec` 哈希一致。
- 可见 Playnite PID 28868，当前 Worker PID 34712；实际加载日志指向隔离安装目录。私有管道为 `GameSaveCenter.Worker.Isolated.Task30.20261206.4dfa328ba3254459b393c66977e7e4d6`（事件管道同名加 `.Events`）。私有 `dashboard.get` 返回成功、Worker 健康、版本 `0.6.73.0`、build identity `0.6.73+a56db8a11e6f2a831a5ce600aac9b9daabb04f59`，管理游戏 66 款。响应快照在 `.tmp/comfort-task30-a56-upgrade/private-dashboard-response-a56.json`。

## 自动化证据

本轮在源码工作树 HEAD `739eb69784bd096046ddbfca1f77bf310b3215ce` 上运行定向测试；该提交相对产品 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 只有既有文档提交，安装包仍是 a56 产品构建。仓库 `global.json` 要求 SDK 8.0.423，而本机未安装该 SDK；为不改 pinned SDK，定向测试从 `%TEMP%` 使用已安装的 SDK 9.0.302，并显式传入源码 HEAD 身份。最终成功结果：

- `DatabaseMigrationHarnessTests`：4 通过、0 失败、0 跳过；TRX `task30-database-migration-sdk9.trx`。
- `PortableSettingsTests` 与 `PluginSettingsLoadRecoveryTests`：12/0/0；TRX `task30-settings-migration-sdk9.trx`。
- `R08PageSwitchBehaviorTests`、`R09ThemeSwitchBehaviorTests`、`NotificationInboxViewBehaviorTests`、`MediaWorkspaceStateCacheTests`：24/0/0；TRX `task30-page-theme-reopen-sdk9-identity739.trx`。

合计 40 通过、0 失败、0 跳过。首次页面/主题组因测试程序集缺少 `GscBuildCommit` 有 1 项失败（23/1/0）；原始 TRX `task30-page-theme-reopen-sdk9.trx` 保留。根据夹具身份规则以仓库 HEAD `739eb69784bd096046ddbfca1f77bf310b3215ce` 重建并重跑同一筛选，24 项全部通过；没有跳过断言。

## 离屏数据库与设置证据

- 升级前 0.6.72 SQLite 快照：286,720 B，SHA-256 `6362522914b5b82b70a61c4b98ad9e231a7d30678e1809693220b9583dd84980`。升级后 Worker 数据库一致性快照：491,520 B，SHA-256 `ad3d54f04a0ad73b95136abdc2080fe10fe7e15124b5464f54588239cadc3683`。
- 升级后快照 `PRAGMA integrity_check` 为 `ok`，`foreign_key_check` 返回空；旧备注 `old note A` / `old note B`、两款 Playnite ID 和 SafeSaves 绝对路径均保持。`backup_versions=2`、`backup_covers=0`、通知记录与事件均为 0。两 ZIP 均通过 `zipfile.testzip()`，各含一个 `synthetic-save.txt`。
- 配置升级前后均为深色、动画关闭、侧栏展开、名称排序、第二款游戏选中、Overview 工作区及云上传关闭。实机切换浅色后再恢复深色；最后已通过 UI 清空本次搜索词。最终 profile 配置 `ThemeMode=2`、`EnableUiAnimations=false`、搜索为空，选中 ID `b4ba3bb1-c2f2-4cd8-a92d-83595027fa88`；配置字节和初始 SHA 不同是因为实际配置往返和选中状态保存。

## 实际可见 Playnite 操作

隔离宿主中角标显示 0.6.73、主页显示 Worker 正常及 66 款游戏。深色下打开存档页看到 B 的 `old note B`；选择器显示两条同名游戏及不同 Playnite ID。切到 A 后显示 `old note A`，再用键盘 Down/Enter 切到 B，历史备注同步为 `old note B`。从主页重开存档页仍能读取 B。通知页首次与复开均显示 0 未读和空态；媒体中心首次与复开均显示 0 项、0 B，无封面或媒体记录。深色与浅色均实际显示，减少动效配置保持关闭。

保存的宿主截图为实际窗口屏幕抓取，1473×1053 物理像素（CUA 显示逻辑窗口约 982×702）：

- 0.6.72 对照：[主页](old-072-dashboard-dark-982x702.png)、[游戏 A 历史](old-072-saves-game-a.png)、[游戏 B 键盘选择](old-072-saves-game-b-keyboard.png)。
- 0.6.73：[深色主页](a56-dashboard-dark-host.png)、[浅色媒体空态](a56-media-light-host.png)、[浅色通知空态](a56-notifications-light-host.png)、[浅色游戏 A 历史](a56-saves-game-a-light-host.png)、[浅色键盘切换到游戏 B](a56-saves-game-b-keyboard-light-host.png)、[深色游戏 B 历史](a56-saves-game-b-dark-host.png)、[深色存档页复开](a56-saves-reopen-dark-host.png)、[深色通知页复开](a56-notifications-reopen-dark-host.png)、[深色媒体页复开](a56-media-reopen-dark-host.png)。

CUA 可见操作覆盖上述状态；窗口可访问性树未提供可用的控件树，因此不把该部分记作 UI Automation 证据。

## 性能边界与剩余缺口

Worker 初始化日志记录 storage initialization 371 ms；真实宿主日志另有 DashboardSnapshot fetch 25–26 ms、apply 5 ms，以及 GamePicker 66 项 setItems 0 ms。没有 Saves、通知或媒体页首开/二次打开的应用级计时事件。2026-12-01 的进程内读取时间（首次历史/通知/画廊 121.30/1.42/5.61 ms，二次 0.215/0.072/0.227 ms）保留为内部数据层样本，不能与 Playnite 页面时延比较。因此 Task30 当前功能复核有真实宿主、私有管道、键盘和双主题证据，但页面打开与再开是否有响应退化仍待用同一应用级计时补测，状态保持“待验及原因”。

产品代码 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 已有根入口运行记录 20261205T200010399Z-cbfe094f，exit 0：入口调用 `GameSaveCenter-Run.cmd`，TRX 2,170（2,112 通过、0 失败、58 跳过），发布、ZIP/PEXT、0.6.73 安装与六程序集身份均通过。该入口当时使用 Task18 隔离 profile，不冒充本次 Task30 安装证据。Windows run [#1762](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321) 的基线 job [145807264720](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264720) 与 SDK 10 job [145807264886](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264886) 均 completed/success。本轮只补文档和证据，不为纯文档重复运行根入口或 CI。

## 清理与保留

本批没有删除文件（逻辑删除量 0 B）。当前隔离 profile/Worker、旧 0.6.72 源码与包、升级前后 SQLite、有效合成 ZIP、完整根 package、当前宿主截图、Worker 原始 IPC 回包及所有定向 TRX（包括首次身份失败的原始 TRX）仍用于复核或追溯，故保留。工作树有多个既存注册 worktree，均未修改；当前分支 `main` 上游 `origin/main`，没有并行子代理任务。

本批开始 C/D 盘可用空间分别为 6,325,661,696 / 10,617,286,656 B；结束为 6,293,708,800 / 10,553,917,440 B。净变化 -31,952,896 / -63,369,216 B，属于本机活动与本批构建/证据输出期间的卷余量变化，不计作清理回收。profile、输出路径均在仓库 `.tmp`；证据截图在本目录。未清理仍被使用的 profile、旧版来源或诊断。

## 2026-12-07 当前主线源码定向复核

重新对照[清单第30项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)。本次 checkout `e3c5431c17c30bd6c2c4e09fb80a63c8dd074473` 的 `src/` 与 `tests/` 和产品源码 SHA `87da11d21319329520af976b41e3332dcddae21c` 完全相同；因此本节是当前产品源码自动化证据，不代表本轮可见宿主已升级。此前实际宿主截图/数据库仍是 SHA `a56db8a1`，没有把旧包截图算作当前包验证。

SDK 9.0.302 / VSTest 17.14.1 / Release 正确身份 `GscBuildCommit=e3c5431c...` 下：Worker `net8.0-windows10.0.19041.0` `DatabaseMigrationHarnessTests` 4/4；Playnite `net472` 的 `PortableSettingsTests` 与 `PluginSettingsLoadRecoveryTests` 12/12；`R08PageSwitchBehaviorTests`、`R09ThemeSwitchBehaviorTests`、`NotificationInboxViewBehaviorTests`、`MediaWorkspaceStateCacheTests` 24/24。合计40/40通过、0失败、0跳过。每个 TRX 的精确名称、长度、SHA-256 与计数见[本轮摘要](current-checkout-e3c5431c/summary.json)；正确结果均保存在其 `tests/correct/`。

启动修正过程也一并留档，且不算作通过项：首次把 Worker 迁移类筛选到 Playnite 测试项目，TRX 显示没有匹配用例（0/0），不是测试成功；首次页面/主题构建把程序集身份误传为产品 SHA `87da`，而安全夹具要求当前 checkout `e3c`，于是24项中23通过、1项由 `TestRepositoryContext` 在源码读取前拒绝。以独立新构建输出目录改用 Worker 项目/正确 TFM 和 checkout 身份后，4+12+24 项全部通过；没有修改断言、跳过项或过滤目标。上述原始 TRX 及修正说明均保存在本轮摘要的 `tests/preflight/` 和 `preflightNotes`。

这轮没有修改产品代码或进行真实 Playnite 操作。产品包身份、根入口 exit 0、完整 TRX 2,171（2,113/0/58）、ZIP/PEXT 和六程序集结果沿用 `87da` 记录；Windows run [#1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 基线与 SDK 10 jobs 成功。本轮仍缺在 `87da` 当前包的隔离宿主再次打开历史、通知、媒体并用统一应用级时钟记录首次/再次打开，因此 Task30 总体保持“待验及原因”。

**本批清理核对。** 输出 `.tmp/comfort-task30-current-e3c5431c-tests` 解析到仓库 `.tmp` 内，共916个文件、189,534,480 B；只读核对无重解析点、Git跟踪文件、嵌套Git元数据、文档引用或进程占用。精确 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 请求被自动审查在shell启动前拒绝，故没有执行删除，也未改用其他方式；路径仍存在，逻辑删除0 B。C/D盘本批开始余量为5,949,091,840 / 5,175,857,152 B，结束为5,927,923,712 / 4,983,349,248 B，变化−21,168,128 / −192,507,904 B，不归因于清理。清理摘要见本页链接的 `summary.json`。

## 2026-12-08 d525 当前产品源迁移与页面回归

**场景、已有覆盖与缺口。** 清单第 30 项要求隔离升级旧配置/SQLite，保留同名游戏、备注、无封面备份和偏好，并确认历史、通知、媒体页首次及再次打开可用。既有可见升级与键盘/双主题证据来自产品 SHA a56；先前 87da 当前源自动化为 40/40。它们不能证明 d525 包已在 Playnite 中重放。本次 checkout HEAD 为 890180e28a8e4eb69f5330e0a6d4071672c180bd；逐树比较 d525 到该 HEAD 的 src 与 tests，结果相同，期间只有文档提交。以下是 d525 产品源的当前回归证据，不把隐藏桌面测试称作可见宿主操作。

**自动化与隔离桌面。** SDK 9.0.302、VSTest 17.14.1、Release；程序集元数据 GscBuildCommit 为 checkout SHA 890180e2，GscSourceRoot 指向当前仓库。Worker 的 DatabaseMigrationHarnessTests 4/4；Playnite PortableSettingsTests 10/10、PluginSettingsLoadRecoveryTests 2/2、R08PageSwitchBehaviorTests 5/5、R09ThemeSwitchBehaviorTests 1/1、NotificationInboxViewBehaviorTests 13/13、MediaWorkspaceStateCacheTests 7/7。合计 42/42 通过、0 失败、0 跳过。每个 Playnite 测试类都在独立 WinSta0 隐藏桌面运行，进程 exit 0；六份桌面记录均显示输入桌面 Default 前后未变。Worker 的 4 项在独立进程运行。TRX 名称、计数、SHA-256、测试程序集 SHA-256 与桌面结果摘要见[本轮摘要](current-source-d525b7e6-20261208/summary.json)；逐份原始 TRX 在同目录 tests/；构建和测试控制台在 diagnostics/，两份还原日志按原字节压缩保存在 diagnostics/restore-build-raw.zip；桌面身份记录在 host/。

**身份拒绝及重建。** 首次复跑误用了 d525 构建的旧 Playnite 测试 DLL，而源码 checkout 已前进到 890 文档 SHA；R08 的源码读取身份保护拒绝 1 项（该组 4 通过、1 失败），不计入最终 42 项。保留原 TRX、控制台、桌面结果与规格。随后以新隔离输出目录重建 Worker/Playnite 测试项目，明确传入 GscBuildCommit=890180e28a8e4eb69f5330e0a6d4071672c180bd，再完整运行最终组，R08 5/5，合计 42/42。第一次 restore exit 1 的输出只留下“正在确定要还原的项目”和包装器失败文本，原因无法从原文确定；该原始短日志已保留。之后从仓库外层用 SDK 9 重新还原及构建均 exit 0、0 警告、0 错误。没有改测试目标、断言或跳过项。

**产品门禁与实机边界。** 本批没有改产品代码、测试、脚本、资源或包。沿用产品 SHA d525 的根目录一键入口记录：入口实际调用 GameSaveCenter-Run.cmd 并 exit 0，TRX 2,173（2,115 通过、0 失败、58 跳过），ZIP/PEXT、0.6.73 安装和六程序集身份匹配；Windows [run #1830](https://github.com/Nikilua/GameSaveCenter/actions/runs/47949799413) 的基线 job [147084583768](https://github.com/Nikilua/GameSaveCenter/actions/runs/47949799413/job/147084583768) 与 SDK 10 job [147084583448](https://github.com/Nikilua/GameSaveCenter/actions/runs/47949799413/job/147084583448) 均 completed/success。完整记录见[Task5 d525 产品门禁](../task-05-visible-host-87da11d-20261206/README.md#2026-12-08-task5-d525-最终入口与门禁复核)。该根入口记录不等于本次实际宿主复核。本轮没有占用用户桌面；d525 带数据 Playnite 中的迁移后重开操作和历史/通知/媒体应用级首开、复开计时仍待核。自动化子场景记为“已实施并验证”，Task30 总体仍为“待验及原因”。

**清理与保留。** 新回归输出 .tmp/comfort-task30-current-890180e2-rerun1-20261208 共 637 个文件、158,730,832 B；原始 TRX codeBase、桌面规格与运行结果指向该目录，作为当前可复核环境保留。身份保护失败的 .tmp/comfort-task30-current-d525b7e6-retry-20261208 也保留，因其原始 TRX、规格、控制台和桌面结果构成诊断链。首次还原失败目录 .tmp/comfort-task30-current-890180e2-build 已归档原始短日志后删除：2 文件、67 B；路径确认位于仓库 .tmp、无重解析点/跟踪文件/工作树/文档引用/活动构建测试进程，删除后路径消失。删除前后 C/D 可用空间均为 6,464,532,480 / 21,328,613,376 B，逻辑删除量 67 B，卷余量变化 0/0 B。任务开始读数为 6,490,902,528 / 22,564,253,696 B；期间构建与本机其他活动造成的余量变化不归因于本次清理。Task13 冻结验收仍最后执行。

## 2026-12-09 当前产品源迁移与页面回归

**场景、既有覆盖与缺口。** 清单第30项要求旧设置/SQLite隔离迁移到0.6.73，并保留同名游戏、备注、无封面备份和偏好，再检查历史、通知、媒体页首开与复开。既有可见宿主是 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的66款合成游戏 profile，覆盖迁移后的备注、主题、键盘 A/B 与页面重开；它不能作为当前4a9产品源可见宿主证据。当前4a9可见安装、升级后数据身份、Worker私有pipe和页面首开/复开时延仍待，Task30总体“待验及原因”。

**当前源码自动化。** checkout `bf791d62ecfc6264f834479b10c5a449fa999213` 的 `src/tests` 与产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 一致。SDK 9.0.302 / Release / VSTest 17.14.1：Worker `DatabaseMigrationHarnessTests` 4/4；Playnite 设置 `PortableSettingsTests` 10/10、`PluginSettingsLoadRecoveryTests` 2/2、页面导航 `R08PageSwitchBehaviorTests` 5/5、主题 `R09ThemeSwitchBehaviorTests` 1/1、通知 `NotificationInboxViewBehaviorTests` 13/13、媒体 `MediaWorkspaceStateCacheTests` 7/7，Playnite合计38/38。合计42通过、0失败、0跳过。构建显式绑定 `GscBuildCommit` 与 `GscSourceRoot` 到当前 checkout，Playnite和Worker测试项目均exit0、0警告/错误；程序集 ProductVersion均为`0.6.73+bf791d62ecfc6264f834479b10c5a449fa999213`，完整hash、TRX计数和命令分组见[唯一当前源码摘要](current-source-4a9df01d-20261209/summary.json)。这些是自动化本机回归，不是可见Playnite宿主或当前输入桌面截图。

**身份预检诊断。** 第一轮误用了 Task28 构建的 `99c` 测试程序集，而运行 checkout 已到 `bf791` 文档提交。38项中37通过、1失败、0跳过，唯一失败是 `R08PageSwitchBehaviorTests.ProductionPageHostUsesLightEntranceOnlyWhenContentChangesAndNeverBlurs` 的既有 `TestRepositoryContext` 身份保护拒绝读取不同HEAD的源码；未改断言或筛选。原 TRX、控制台保留在该摘要的 `preflight/`。第一次直接重建漏传提交元数据，程序集显示`0.6.73+unknown`，没有用它验收；随后为隔离构建显式设置当前 `GscBuildCommit` 和 `GscSourceRoot`，核对程序集 ProductVersion 与 checkout `bf791` 一致，再完整重跑42项通过。

**同产品门禁。** 产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 的 Windows run [#1836](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063) 基线 job [147471760018](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760018) 与 SDK 10 job [147471760653](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760653) completed/success。本机根入口复用Task18/24唯一记录：隔离PID40980预检exit1、未调用 `GameSaveCenter-Run.cmd`。本批没有产品源码、测试、资源或脚本变化，只补当前源证据，不重跑根入口。Task13冻结验收仍最后。

**本批临时输出清理。** 将诊断、测试临时目录和重复 TRX 中10份源文件逐一归档并核对 SHA 后，确认9个待删路径均解析在仓库 `.tmp/comfort-task30-current-bf791d62` 下，路径链/内容无重解析点、Git 跟踪文件、嵌套 Git 或注册工作树，也无活动构建/测试进程。使用 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 清理58个文件、75个目录，逻辑删除18,943,414 B，9个路径复核均消失。最后测试后余量样本 C/D 为5,277,200,384 / 20,200,374,272 B，清理复核读数为5,277,487,104 / 20,219,224,064 B，观测差值+286,720 / +18,849,792 B；不是同步的即时前后读数，不把整段卷变化都归因于删除。保留 `.tmp/comfort-task30-current-bf791d62/artifacts`（749文件、177目录、172,260,015 B），因为成功 TRX 的 `codeBase` 指向其中的测试程序集和依赖。明细唯一记录在[当前源码摘要](current-source-4a9df01d-20261209/summary.json)的 `cleanup` 字段。
