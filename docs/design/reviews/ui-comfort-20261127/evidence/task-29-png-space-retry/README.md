# Task29 PNG 空间不足重试复核

## 场景与既有覆盖

清单第 29 项要求：向用户选择的 PNG 目录写入时遇到磁盘空间不足，旧目标文件保持完整，临时文件清理，选图与编排顺序不变；释放空间后可以对同一目标重试并成功。产品已实现临时文件替换保护、保留旧 PNG 和可重试反馈；旧集成 SHA `7930abb3` 的 Task29 定向回归为 44/44。

## 最终候选自动化证据

产品 SHA `ebe05f94e2d51ebcd6497365a072fb25ad5fc1a1` 的根目录一键入口测试阶段运行了 `R11HistoryTimeNavigationBehaviorTests`。SDK 8.0.423，TRX `R11HistoryTimeNavigationBehaviorTests-ebe05f94-sdk8.trx`：33/33 通过、0 失败、0 跳过；`DiskFullAfterPartialRecapWritePreservesTheTargetAndCanRetryTheSamePreview` 为 Passed。TRX SHA-256：`9C50835E63D1DEAFF614CCE2CDA255F5C3E2CCA70E9ED3A7DE1E8B9E908549BF`。这份原始 TRX 从根诊断目录复制，源路径为 `artifacts/build-diagnostics/20261204T220131140Z-37e01b98/tests/wpf.R11HistoryTimeNavigationBehaviorTests/wpf.R11HistoryTimeNavigationBehaviorTests.trx`。

同一根入口的整体汇总为 2,169 项、2,099 通过、0 失败、70 跳过；161 份 TRX 计数无差异。Release 构建、发布、ZIP/PEXT 打包及六程序集构建身份匹配该 SHA。入口确实调用 `GameSaveCenter-Run.cmd`，但隔离 profile 环境变量漏传，安装阶段写默认 `%APPDATA%\Playnite\Extensions` 被 Access Denied 拒绝，最终入口 exit 1；没有隔离安装身份、Playnite 启动或 Worker 私有 pipe 结果。原始入口诊断与安装边界见[Task23 最终候选根入口记录](../task-23-notification-scope-focus-20261205/README.md)。

Windows workflow run [#1745](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882) 对同一产品 SHA 已到终态：基线 SDK job [145362445344](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882/job/145362445344) 与 SDK 10.0.401 job [145362444623](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882/job/145362444623) 均 completed/success。CI 不能替代本机入口 exit 0 和可见宿主证据。

## 本轮本地重跑诊断

尝试在 SDK 8.0.423 缺失的本机环境用 SDK 9.0.302 对当前代码单独重跑该测试类。首次 `dotnet test --artifacts-path ...` 在“正在确定要还原的项目”后退出 1，没有生成 TRX；第二次 `--no-restore` 重试也没有生成 TRX，并出现 50 个同一父进程的 SDK9 MSBuild `/nodemode:1 /nodeReuse:false` 子节点。已保存[原始运行诊断](diagnostics/sdk9-restore-stall-output.txt)，核对 PID/命令行/SDK 后结束这 50 个本次测试节点；没有修改代码、降低断言或把本地失败计作通过。最终候选的 33/33 通过证据来自上面的同 SHA 根入口，而非这两次本地尝试。

## 2026-12-07 当前产品文件定向复跑

当前 `src/`、`tests/` 与产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 一致。`DiskFullAfterPartialRecapWritePreservesTheTargetAndCanRetryTheSamePreview` 在 SDK `9.0.302` 下 1/1 通过、0 失败、0 跳过；该测试属于自动化/离屏证据。它在原文件已存在时模拟部分写入后抛出 HResult `0x80070070`，逐项断言旧 PNG 字节不变、选择和编排顺序保持、失败临时文件被删除、提示“目标磁盘空间不足。请释放空间，或选择其他目录再保存。”；随后对相同的目标路径再次写入，校验 PNG 尺寸与像素完全匹配预览。测试临时目录通过进程 `TEMP/TMP` 环境变量定向至本批 `.tmp`。

成功 [TRX](tests/task29-diskfull-r11-87da11d2.trx) 为 3,276 B，SHA-256 `4775402CFB1E568F060750418A2384F310B15506218BCEA9D6DA7F1B748A4DB6`；归档内容与运行原件一致，原件仍留在 `.tmp/comfort-task29-diskfull-r11-87da11d2/TestResults/`。首轮从仓库目录启动时仍被 `global.json` 要求的 SDK 8.0.423 拒绝；已保留[原始 SDK 解析诊断](diagnostics/sdk-resolution-first-attempt.txt)，归档内容与 `.tmp/comfort-task29-diskfull-r11-87da11d2/diagnostics/` 中原件哈希一致。再从 `%TEMP%` 以 SDK9.0.302 运行成功，未改固定 SDK 或测试断言。产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 的根入口此前 exit 0，TRX 2,171（2,113/0/58）、安装和六程序集身份匹配；Windows [run #1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 基线/SDK10 jobs 均 completed/success。没有产品源码修改，因此不重复根入口。

该测试以合成异常覆盖代码路径，没有填满真实卷，也没有在 Playnite 中触发 0x80070070 提示。已有实际宿主仍是共享锁拒绝替换：旧文件字节、临时文件、选中项与顺序都保持，解锁后同路径重试成功。共享锁宿主子场景“已实施并验证”；真实空间耗尽和专属提示仍“待验及原因”，Task29 整体继续“待验及原因”。精确空 scratch 目录 `.tmp/comfort-task29-diskfull-r11-87da11d2/system-temp/gsc-recap-full` 的 `Remove-Item -LiteralPath ... -Recurse -Force` 请求被自动审查在 PowerShell 启动前 policy block 拒绝；未删除、未改用其他方式，逻辑删除 0 B，目录仍保留。完整目录来源、占用、Git/reparse/worktree 检查与 C/D 余量见 WORKLOG 本项记录。

## 2026-12-05 初次宿主缺口

截至 2026-12-05，没有在可见 Playnite 中展示保存 PNG 对话框、旧文件字节校验及同路径重试；也没有验证真实磁盘耗尽。后续补验见下节。

## 本批临时产物清理

删除前核对 `.tmp/comfort-task29-current-18a2ac31` 的仓库内绝对路径、文件来源、Git 跟踪、reparse、嵌套工作树和进程引用；只使用 `Remove-Item -LiteralPath ... -Recurse -Force` 删除本轮 SDK9 重跑目录，删除后确认路径不存在。逻辑删除 3 文件、2,981 B；C 盘余量 6,643,826,688→6,643,826,688 B（0），D 盘 15,018,242,048→15,018,246,144 B（+4,096）。无本批失效 artifacts。Task23 与 Task25 隔离 profile/Worker 未触碰：仍有进程引用，保留用于当前运行/诊断追溯。

## 2026-12-06 可见宿主补验

**场景、已有覆盖与缺口。** 清单第 29 项要求所选 PNG 目录空间不足时保留旧文件字节、回收临时文件、保持选图与编排顺序，并允许释放空间后重试同一路径。旧集成 SHA `7930abb3` 的定向用例 44/44；`ebe05f94` 的根入口 R11 33/33，磁盘不足测试通过；当前产品 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的定向 SDK9 TRX `Task29-DiskFullRetry-sdk9.trx` 为 1/1 通过、0 失败、0 未执行，完整测试覆盖仍见下文同 SHA 根入口证据。自动化不替代可见提示。

**隔离宿主与实际操作。** Playnite 从 `D:\software\Playnite\Playnite.DesktopApp.exe` 以 profile `.tmp/comfort-task29-host-a56-profile` 启动，ProfileId `8aabbaa3-f0ec-4d23-a20c-0f8895368b2d`；64 款合成游戏、独立扩展目录、Worker 数据目录和私有 pipe `GameSaveCenter.Worker.Audit.0d3abdc6870e496a8b1e7ad37ba25e58`。加载的插件程序集身份为 `0.6.73+a56db8a11e6f2a831a5ce600aac9b9daabb04f59`，宿主 Worker 状态正常。仅在 Worker 合成副本中写入两条回顾和两份 PNG 素材。Progress Gallery 从空态显示两项；实际打开 PNG 保存对话框并选择 artifacts 内同一隔离目标。尝试设为只读时，系统保存对话框在产品保存逻辑前阻止覆盖，故该次不计产品失败证据。随后由本轮 helper 以共享读取方式锁定目标；覆盖确认后产品实际显示“无法保存回顾图”。原文件 14,963 B、SHA-256 `70DC78D5FF2D71EB8C35337AA6C5C25140B511173C154990B0C935E52DFEBCCD`（操作前后相同），目标目录 `.gsc-recap-*.tmp` 数量为 0，界面仍显示选中 2/9 且顺序未变。释放共享锁后，在相同页面用相同文件路径重试，实际显示“回顾图已保存”；PNG 签名正确，大小 20,944 B，SHA-256 `92D8669BEB445C2FADCCA8DB25C09BEC434CFAD0EE6303A37360F0292D0E91F0`，临时文件数仍为 0，选择和顺序仍为 2/9。前后截图和最终文件见 [宿主证据](host/gallery-empty-before.png)：[空态](host/gallery-empty-before.png)、[两条合成回顾](host/gallery-with-two-fixtures.png)、[两项选中预览](host/recap-preview-two-selected.png)、[共享锁失败反馈](host/save-failure-sharing-lock.png)、[原路径重试成功](host/save-retry-success.png)、[重试后的 PNG](host/retry-target-after.png)。

共享锁模拟的是发布失败/目标占用，不是磁盘耗尽；没有填满任何卷，也没有看到产品的空间不足专属提示。因此：目标保护、临时文件清理、编排保持和同路径重试在该宿主替代场景“已实施并验证”；清单规定的 0x80070070 空间不足提示和实机复现仍“待验及原因”，Task29 总体仍待验。

**同 SHA 根入口和 CI。** 产品 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的根目录 `GameSaveCenter-一键构建安装运行.cmd` 已在 Task18 隔离安装运行 `20261205T200010399Z-cbfe094f` 实际调用 `GameSaveCenter-Run.cmd` 并 exit 0；Release、Worker 发布、ZIP/PEXT、0.6.73 安装和六程序集身份匹配。根 TRX 2,170 项（2,112 通过、0 失败、58 跳过）。该入口使用 Task18 profile，不能当作本 Task29 profile 的安装证据；本 Task29 宿主扩展目录和数据、管道均独立。Windows run [#1762](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321) 的基线 job [145807264720](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264720) 与 SDK 10 job [145807264886](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264886) 均 completed/success。此批只补验证和文档，无产品源码变化，不重复根入口或 CI。

**本地测试与状态。** 仓库 `global.json` 固定 SDK 8.0.423，而本机仅有 SDK 9.0.302；从仓库目录启动的首次定向测试在 SDK 解析阶段失败，未运行测试且未改 `global.json`。改从 `%TEMP%` 以 SDK9 对绝对项目路径运行后，重试成功并生成上述 1/1 TRX。完整输出的早期失败诊断见此前 [SDK9 运行记录](diagnostics/sdk9-restore-stall-output.txt)；本次失败不计入测试通过。自动化、离屏与实际宿主证据分别记录。Task29 总体登记“待验及原因”，剩余具体工作为可控地触发磁盘空间不足、看到专属提示并再次核实目标旧字节/临时文件/重试。无产品源码修改。

## 2026-12-06 本地临时目录清理结果

清理目标仅为 `.tmp/comfort-task29-host-a56-tests-20261206`（SDK8 解析失败后留下的空目录）和 `.tmp/comfort-task29-host-a56-tests-sdk9`（已将 TRX 归档到本目录 `tests/` 后留下 3,214 B 的副本）。逐项核对解析路径位于仓库 `.tmp`，父链和目录内容无重解析点，无 Git 跟踪文件、工作树、文档引用或本轮外的进程占用。执行 `Remove-Item -LiteralPath ... -Recurse -Force` 被自动审查以 policy block 拒绝；命令未执行、没有改用其他删除方式。复查后两路径仍存在，逻辑删除 0 B。卷空余在删除尝试前后 C 为 6,348,263,424→6,347,931,648 B（−331,776 B，系统变化，不归因清理），D 为 11,189,530,624→11,189,530,624 B（0）。因此保留空目录和 TRX 副本，正式 TRX、宿主截图及运行环境继续保留。

## 2026-12-08 d525 当前产品源磁盘不足保护回归

对照清单第 29 项：所选 PNG 目录写入遇到空间不足时保护旧目标、清理部分写入临时文件、维持已选项目与顺序，并允许同路径重试。既有可见宿主在同一隔离页面验证共享锁失败、旧 PNG 字节不变、0 临时文件、2/9 顺序保留及释放锁后同路径成功；共享锁是目标占用替代，不能证明真实 0x80070070 提示。当前回归补测注入空间不足 HResult，仍不声称真实磁盘耗尽。

当前 checkout 的 src/tests 与产品 SHA d525b7e606156567e562f91df950a57a4d25ab1d 无差异。在 SDK 9.0.302、Release、net472 下，单独复跑 R11HistoryTimeNavigationBehaviorTests.DiskFullAfterPartialRecapWritePreservesTheTargetAndCanRetryTheSamePreview：1/1 通过、0 失败、0 跳过，TRX SHA-256 04EB68E217E0093E7B4778574C8969A3C4467084BCDE3386C4FE9C781ED1AE5E。测试在 WinSta0 的独立 GscWpfTask29_ed729c3baccb44fe88ab375ee0b79f16 桌面运行，Default 输入桌面前后不变。用例在目标写入一个字节后抛出 IOException/HResult 0x80070070，检查旧 PNG 逐字节保留、临时文件清零、选择与顺序未变；随后对同路径成功重试并逐像素核对导出图。此为自动化/隐藏桌面测试，不是可见 Playnite 窗口，也没有填满任何磁盘。

- [当前 d525 单测 TRX](tests/Task29-d525b7e6-disk-full-retry.trx)
- [隐藏桌面控制台](diagnostics/Task29-d525b7e6-hidden-desktop-console.txt)，SHA-256 B52F07E9E2F6721D288AAAEFDC3648312C7495B37DDEBA77CA72831917184492
- [桌面及进程结果](diagnostics/Task29-d525b7e6-hidden-desktop-result.json)，SHA-256 D583D48FC9E3A0AE7DD3D693E9DD43B557E71FA2DC67BF6C3D0D5C09B3E87ED8

自动化保护/重试子场景按当前 d525 源“已实施并验证”；清单要求的真实磁盘空间不足操作和专属提示仍“待验及原因”，Task29 总体不升格。产品代码未变，沿用 d525 根入口 exit 0、TRX 2,173（2,115通过、0失败、58跳过）与 Windows run #1830 双 SDK 结果；详见[同 SHA 产品门禁](../task-05-visible-host-87da11d-20261206/README.md#2026-12-08-task5-d525-最终入口与门禁复核)。

临时目录 .tmp/comfort-task29-current-d525b7e6-20261208 共 5 文件、7,925 B。确认绝对路径严格位于仓库 .tmp、路径链和内容无重解析点、无跟踪文件/工作树/文档引用或 dotnet/testhost/vstest 进程后，PowerShell Remove-Item -LiteralPath -Recurse -Force 删除并核实路径消失。逻辑删除 7,925 B；C 盘空余 4,308,545,536 B 前后不变；D 盘由 19,972,071,424 增至 19,972,096,000 B（+24,576 B），卷变化不全归因于清理。

## 2026-12-09 当前产品源空间不足保护复核

**场景、已有覆盖与缺口。** 清单第29项要求 PNG 写入遇到空间不足时保留旧目标字节、清除部分写入临时文件、保持所选图和顺序，并能对同一路径重试。既有可见宿主在64款合成 Playnite profile 中实际用共享锁模拟目标占用，观察到旧PNG不变、0个临时文件、2/9选择顺序保持及解锁后同路径保存成功；该宿主子场景“已实施并验证”，但不是磁盘满。当前没有真实耗尽卷空间或在可见 Playnite 中看到 `0x80070070` 专属提示，Task29总体“待验及原因”。

**当前源码自动化。** checkout `2d3b3f645e2561cd19776912743b004a50de08b4` 的 `src/tests` 与产品SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 完全一致。SDK 9.0.302 / Release / .NET Framework 4.7.2 / VSTest 17.14.1，从仓库外目录以 `--no-build --no-restore` 对当前源码测试程序集单独运行 `R11HistoryTimeNavigationBehaviorTests.DiskFullAfterPartialRecapWritePreservesTheTargetAndCanRetryTheSamePreview`；dotnet test exit 0，TRX 1/1通过、0失败、0跳过。用例在目标已存在时注入部分写入异常 `HResult 0x80070070`，验证旧PNG字节、临时文件清理、选图与顺序、相同路径重试及预览像素。该证据属于自动化/本机WPF测试，不是可见 Playnite 操作，也没有填满磁盘。

- [当前产品源码TRX](tests/task29-current-diskfull-4a9df01d.trx)：3,286 B，SHA-256 `8E1C4BE59A36062DCE61584E15ED8552F19356113E6D5EC042AD4EA261FCF82D`。
- [当前运行控制台](diagnostics/task29-current-diskfull-4a9df01d-console.txt)：SHA-256 `67826D3E9CA55CE792CDD5EA12B21C2C0CAB67FE36894303D4967B39AC786C5F`。
- 测试程序集 `0.6.73+99c2107292120fe625e90d872dc92cf661b2a3a4`，2,646,528 B，SHA-256 `3CE1F18026AF80F65509D6823D09B7A5B78AF62C0505140DB92DD71C4490B28A`；程序集对应的99c checkout与4a9产品`src/tests`已逐文件核对一致。

**产品门禁。** 产品SHA 4a9 的 Windows run [#1836](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063) 基线SDK [job 147471760018](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760018) 与 SDK 10 [job 147471760653](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760653) completed/success。沿用Task18/24唯一记录，本机根一键入口停在隔离PID40980预检、exit 1，未调用 `GameSaveCenter-Run.cmd`；本轮只有当前源码验证和文档/证据，没有产品文件变化，不重跑根入口。Task13冻结验收仍最后。

**当前批次临时输出清理。** `.tmp/comfort-task29-current-2d3b3f64` 的 TRX 与控制台已复制归档，并逐项核对 SHA-256 相同；隔离 `gsc-recap-full` 测试目录为空。目标解析后位于仓库 `.tmp`，路径链与内容无重解析点、Git跟踪文件、嵌套Git或注册worktree；dotnet、testhost和vstest进程均已退出，文档中唯一引用是归档控制台保存的历史 `ResultPath`。使用 PowerShell `Remove-Item -LiteralPath -Recurse -Force` 删除23个文件、33个目录，逻辑删除8,378,485 B，删除后目标不存在。清理前后 C 盘余量5,287,022,592→5,287,022,592 B（0），D 盘20,388,253,696→20,396,666,880 B（+8,413,184 B）。没有删除仍由TRX `codeBase`引用的Task28隔离测试程序集与依赖；没有触碰真实Playnite库或其他任务输出。
## 2026-12-11 当前产品 6d5a6717 复核

现有测试通过生产原子写入路径写出一个字节，再注入 Windows 空间不足错误。核对旧 PNG 原字节、无残留临时文件、选图顺序与勾选状态，以及同路径重试后的尺寸和逐像素一致。SDK 8.0.423 / VSTest 17.11.1 / Release net472，退出 0，1 通过、0 失败、0 跳过。测试程序集 `0.6.73+081a4e26a7cc76641c8ca5ff01af10c9f43768e9` 的 src、tests、scripts 与产品 `6d5a6717a59739e07652e5a071f01ecaacad2e75` 一致。[TRX](current-source-6d5a6717/task29.trx)与[日志](current-source-6d5a6717/run.log)。

自动化子场景“已实施并验证”。历史隔离宿主的共享锁用例覆盖同路径重试。真实隔离卷耗尽、可见 Playnite 提示及当场重试仍待验，整项保持“待验及原因”。本批无产品修改，沿用产品 SHA 根入口 exit 0、六程序集身份和 [CI #1908 双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/48717869664)。

开工 C/D 余量 5,020,393,472 / 19,754,586,112 B，归档后 5,019,521,024 / 19,746,103,296 B，逻辑删除 0 B。保留原始运行路径及被 TRX 引用的程序集、最新安装包和隔离宿主诊断。
