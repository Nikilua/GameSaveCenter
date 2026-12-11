# Task25：隔离 Playnite 命令目录实机观察

状态：局部过滤“实测收益不足”；全场景“待验及原因”。

## 2026-12-11 当前产品 SHA 17324 命令目录回归

**清单场景、已有覆盖与缺口。** 对照[清单第25项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#输入与状态反馈)：切换当前游戏后测命令目录冷/热打开、输入到首个可执行结果，并检查同名游戏和禁用命令。既有宿主仅有一款合成游戏，能验证命令搜索与首项导航但不覆盖同名游戏；当前产品 SHA 没有新的可见 Playnite 命令目录操作。因此自动化子场景有当前源证据，Task25整体仍“待验及原因”。

**当前源定向回归。** 产品 SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的根构建 TRX 分组统计7类 `CommandDirectory*` 测试共68/68通过、0失败、0未执行。六份原始TRX的路径、长度与SHA-256见[当前源摘要](tests/current-source-17324e4f/summary.json)；原始完整诊断保留在 `artifacts/build-diagnostics/20261210T174335820Z-5ed740e4/`，根入口报告在 `artifacts/comfort-task18-root-17324e4f-20261211-01/install-report.txt`。其中 `CommandDirectorySearchTests.TwoHundredItemFilterCompletesWithinTheControlledLatencyBudget` 一次过滤200项别名命中200项，用时0.395 ms，测试上限100 ms。既有单次结果为4a9的0.939 ms、7afd的0.711 ms；样本均少，不构成稳定分布。

**收益与验收边界。** 这些数字只计同步过滤函数，未计目录冷/热打开、键盘路由、WPF首绘或首个可执行项出现时间。过滤算法明显低于100 ms控制预算，现有数据不支持继续改过滤；子项记“实测收益不足”。没有改产品源，复用产品SHA17324根入口 exit 0、TRX 2,184（2,114通过、0失败、70跳过/NotExecuted）、0.6.73安装/ZIP/PEXT和六程序集身份，以及Windows [run #1890](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234) 的基线[job 149353278424](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353278424)与SDK10[job 149353279478](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353279478)成功结果。当前SHA可见宿主冷/热打开、首项计时、同名游戏和禁用项仍“待验及原因”，Task25总项保持待验。桌面没有可操作的Playnite窗口；为识别前台窗口短暂切换/最小化并恢复Codex窗口，没有在其它窗口输入、保存或更改内容。

本批只复核现存根TRX与证据，没有创建测试输出或删除文件；不重复运行根入口/CI。Task13仍最后执行。

## 2026-12-09 当前源码命令目录回归与过滤测量

**清单场景与已有覆盖。** 对照清单第25项：当前游戏变化后打开命令目录，测冷/热打开、输入到首个可执行结果，并检查同名游戏、禁用命令与绑定上下文。已有目录导航/键盘/搜索/当前游戏路由/禁用状态自动化，早期过滤微基准也没有显示过滤算法是等待来源。本轮在当前产品源码上复跑，不修改实现。

**当前源码自动化。** 产品 SHA 4a9df01d816c199aabc16512746a4dd4fab77a75 与文档 checkout 8b77db647e9d47c3720d56c343e748e9329a860f 的 src/、tests/ 无差异。SDK 8.0.423、Release/net472，CommandDirectory 前缀筛选共68/68通过、0失败、0跳过；WinSta0 私有桌面 GscTask25_cmd-dir_15b47df73e934146a3bf406aa8cbe0d9 上运行，Default 输入桌面前后不变，测试进程正常退出。当前自动化 TRX 与摘要见[Task25当前源码摘要](tests/current-source-4a9df01d/summary.json)；[TRX](tests/current-source-4a9df01d/task25-command-directory-current-4a9df01d.trx)，SHA-256 FE28B05262510A5D0767FF2327D72F88F5BBB1F658C644B924818045AEA10FD0。

**性能判定。** 200条命令别名的单次同步过滤为0.939 ms，得到200个结果，测试预算为100 ms。这个数值只覆盖 CommandDirectorySearch.Filter 调用，不包含命令目录冷/热打开、键盘输入路由、WPF首绘或首个可执行项呈现；样本数仅1。它支持“本地过滤不值得再优化”，子项标记“实测收益不足”，不能代替宿主输入到首个可选结果的响应数据。

**实际宿主与缺口。** 本轮没有在可见 Playnite 操作冷/热打开和首项执行；当前桌面显示用户 aTrust 工作会话，本轮只用隔离测试桌面，没有将实际宿主证据记成自动化结果。清单中的命令冷/热打开分布、输入至首个可执行结果、同名游戏切换及禁用命令仍待实机，Task25 总项继续“待验及原因”。产品 SHA 4a9 的 Windows run [#1836](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063) 基线 job [147471760018](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760018) 与 SDK 10 job [147471760653](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760653) 均 completed/success；本机根入口已因隔离 PID40980 预检退出1，未调用 GameSaveCenter-Run.cmd，见 Task18 诊断。本批仅回归与证据文档，不重跑产品安装入口。

## 2026-12-07 2,000/10,000 项游戏选框输入微基准

Task25 场景包括更换当前游戏后打开命令目录。为区分“游戏选择输入”与“命令目录结果”，本次单独重跑既有 `R18ContinuousInputBenchmarkTests.GamePicker2000And10000_ReplayTypingPasteDeleteAndImeCommit`；合成游戏数为 2,000/10,000，不代表历史记录数或命令目录项数。文档 checkout `8a6533fcbf1d7094e1b9a730cd7a2e7fe66502a4` 与产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 的 `src/`、`tests/` 差异为 0。

SDK 9.0.302 Release、net472 下 1/1 通过、0 失败、0 跳过。2,000 项连续搜索 30 次 P95 2.120 ms、最大 10.097 ms；粘贴 1.251 ms，清空 4.627 ms，中文搜索 1.155 ms，最大托管内存增量 319,112 B。10,000 项 P95 6.996 ms、最大 7.149 ms；粘贴 6.500 ms，清空 29.252 ms，中文搜索 5.725 ms，最大托管内存增量 1,448,112 B；每次全量过滤评估 10,000 项。测试配置的防抖为 20 ms，模型等待到刷新实测 36.162/56.312 ms。

[本次 TRX](tests/task25-r18-input-8a6533fc.trx)（4,994 B）SHA-256 `0C81BFEC41807952A03161CB937C5F213EB138B9A9D42F5F2172EEF182F50207`。这只计 ViewModel 输入/过滤的自动化与离屏性能；它通过设置 `SearchText` 并调用 `RefreshNow`，未测键盘逐字输入到 WPF 首帧、命令目录冷/热打开或首个可执行结果。此轮数据不支持再优化游戏选框过滤，子项“实测收益不足”；Task25 整体仍因实际冷/热与同名/禁用命令场景缺失而“待验及原因”。无产品代码修改。产品 SHA `87da11d2` 的根入口/安装/六程序集与 Windows run #1782 双 SDK成功证据沿用本 README 上方记录，不重复运行。

## 对照场景与既有覆盖

清单 Task25 要求固定同一机器与游戏库，测冷/热打开、输入和首个可选结果，并核对同名游戏、禁用命令和绑定上下文。命令目录定向自动化已有 68/68；200 项 WPF 目录输入分布和局部过滤微基准在既有唯一证据中，未显示过滤算法是用户等待的主要来源，故不改代码。根入口相同产品 SHA 870ee4766823b61d1d059f4aae14995c10a5695f exit 0，TRX 2,170 项（2,112 通过、0 失败、58 跳过），安装版本和六程序集身份一致；Actions #1754 基线与 SDK10 jobs 均 completed/success。

## 本次实际宿主证据

隔离 Playnite PID 12152 使用 .tmp/comfort-ui-feedback-c7-run-20261205/profile；Worker PID 30012 和私有管道 GameSaveCenter.Worker.Audit.981a8d48c05d461f903d6cfd4d8c1ca3 已核对。主页面可见 64 款合成游戏，选中 GSC Audit Synthetic 001。用 Ctrl+Shift+P 打开命令目录，输入框获焦；空查询显示 8 项，输入“存档”后显示 2 项，作用对象为存档中心与当前合成游戏，结果列表可见“打开存档中心”和“审阅存档恢复”。实际截图：[command-search-save.jpg](command-search-save.jpg)，SHA-256 93e75dbb0ccbee5eb36d25ac27ad6a801d748cbcf74e35cb4c87f112c6798170。

快捷键打开后到截图的 CUA 往返为 170.06 ms；输入后到截图为 264.04 ms。它们包括 Computer Use 调度和屏幕捕获，并非应用端纯延迟，不用于与 WPF 分布做数值比较或据此优化。

## 9 项画廊合成 profile 的窄窗补充

另一隔离 profile 由 Playnite PID 18392、Worker PID 27044 使用，产品版本 0.6.73+870ee4766823b61d1d059f4aae14995c10a5695f；profile、Worker 数据和私有 pipe 身份见 [Task18 manifest](../task18-calendar-isolated-host-870ee-20261206/evidence-manifest.json)。在 643×533 DIP 浅色可见宿主再次按 Ctrl+Shift+P 打开目录，空查询 8 项，输入“存档”后显示 2 项；作用对象明确为存档中心及当前游戏 GSC Audit Synthetic 001。执行首项“打开存档中心”只返回当前历史页，未写入存档；Escape 关闭命令目录，历史页仍显示 100/10139。实际筛选截图：[command-search-save-synthetic-870ee-20261206.jpg](command-search-save-synthetic-870ee-20261206.jpg)，SHA-256 FC7025093CD2EC8760ED0839F5765B778E1124ECA001006A8A32486C00354F48，47,038 B。

这次仅核对窄窗打开、过滤、当前游戏绑定及命令执行/关闭；没有用 CUA 调度耗时代表应用延迟。profile 当前只有一个合成游戏，未验证同名游戏切换。

## 缺口与状态

当前隔离 profile 有 10,139 条历史记录，但只有一个合成游戏；未覆盖同名游戏切换、冷/热开页分布、首个可执行结果计时及禁用命令。历史自动化和局部过滤微基准已有；局部过滤记“实测收益不足”，Task25 全场景仍“待验及原因”。没有源码改动。

## 2026-12-07 当前 checkout 命令目录定向复核

**场景、已有覆盖与缺口。** 对照清单第25项：切换当前游戏后打开命令目录，测冷/热打开、输入和首个可选结果，并核对同名游戏及禁用命令。既有深色可见宿主覆盖 10,139 条历史合成数据下的开页、空查询 8 项、“存档”2 项、首项导航与 Escape 返回；当时 profile 只有一个合成游戏，未覆盖同名切换。既有 2,000/10,000 项游戏选框数据也不代表命令目录响应。当前仓库 `src/`、`tests/` 与 FFB 产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b` 一致。

**当前 checkout 构建与自动化。** Checkout `bae3a64d7bff04080b64ce160b40d1044dcbf1a6` 使用仓库 `scripts/build.ps1` 的隔离输出目录和缓存 SDK 8.0.423，Release 全方案构建 exit 0、0 警告/错误，XAML 结构校验 27/27。Playnite `net472` 测试程序集 SHA-256 `A1A4C6CD4D53AD6B05FC6F3B62D16446C03FB702FAC791CD00B4EA0C26F8994D`，ProductVersion `0.6.73+bae3a64d7bff04080b64ce160b40d1044dcbf1a6`。`CommandDirectory` 定向回归 68/68 通过、0 失败、0 跳过（VSTest 17.11.1）；包括禁用结果编辑键、方向键/Enter/Escape、IME 组合态、注册命令可用性、结果布局及 200 项过滤控制预算。200 项过滤测试用例总耗时 3 ms；它不代表首次/再次打开命令目录或键入到首个可执行结果的实际延迟。

当前源码 [TRX](tests/task25-current-bae3a64-command-directory.trx) SHA-256 `A33364CCF70636A2A291367362B29EF34E10BF2F1A5815B3D0FF3779391A2BEC`；[控制台](tests/task25-current-bae3a64-command-directory-console.txt) SHA-256 `216BA93222F2978FA28972DE1E7BA402E9EAEA6A03CD8372F1A13F183F83468B`。构建 summary SHA-256 `B25EA33FE176C9FEC5B3D48951F8768245D1FDABB63ADFB5BD8005584936B384`，见 [构建证据](diagnostics/task25-current-bae3a64-build-summary.json)。自动化子场景“已实施并验证”。

**被纠正的尝试与原始诊断。** 首次裸 `dotnet test` 停在 NuGet 还原阶段，无测试发现或 TRX；绕过仓库输出隔离配置的手动 build 以 exit 1 退出且未给错误计数。随后误用 c34 的旧测试程序集运行 68 项，67 通过、1 失败；失败是仓库身份保护检测到程序集 commit `c34a9c3bfe012d3a232d87a22a8974521bbf2334` 与 checkout HEAD `bae3a64d7bff04080b64ce160b40d1044dcbf1a6` 不同，未被记为产品回归失败。三类原始输出及失败 TRX 均留在 [diagnostics](diagnostics/)；按仓库脚本从当前 checkout 重建后，68 项全部通过。

**状态与门禁。** 局部过滤测试耗时远低于 100 ms 控制预算，没有证据说明过滤算法是主要等待来源，局部过滤子项继续“实测收益不足”，本轮不改性能策略。实际冷/热打开分布、首个可执行结果计时、同名游戏切换和禁用命令可见宿主操作仍缺，Task25 总体“待验及原因”。本轮无产品源、测试、脚本或资源变化，故不重跑一键入口；`src/tests` 与 FFB 产品 SHA 相同，沿用根入口 exit 0 / TRX 2,171（2,113/0/58）及 Windows run [#1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 两 SDK 成功证据。当前文档 checkout SHA `bae3a64d7bff04080b64ce160b40d1044dcbf1a6` 的 Windows run [#1820](https://github.com/Nikilua/GameSaveCenter/actions/runs/47838971376) 基线 job [146697270493](https://github.com/Nikilua/GameSaveCenter/actions/runs/47838971376/job/146697270493) 和 SDK 10.0.401 job [146697270989](https://github.com/Nikilua/GameSaveCenter/actions/runs/47838971376/job/146697270989) 均 completed/success。

**清理与磁盘。** 临时构建/测试目录 `.tmp/comfort-task25-current-bae3a64` 经逐项核对位于仓库 `.tmp`，共 725 个文件、165,357,983 B；无重解析点、跟踪文件、嵌套 Git/worktree 或占用进程。8 份 TRX、控制台与 build summary 已复制到本 README 的 `tests/`、`diagnostics/`，源/归档 SHA-256 一致；其中 4 份原始诊断保留旧 `.tmp` 路径作为历史元数据，不是运行依赖。使用 PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 后目标消失。逻辑删除 165,357,983 B；C 盘余量 4,985,217,024→4,985,217,024 B，D 盘 24,534,188,032→24,700,911,616 B（+166,723,584 B）。保留仓库原有最新安装包、之前的可见宿主 profile 和正式诊断；本批新建的测试构建输出已清理。

<a id="task25-20261209-current-root"></a>
## 2026-12-09 当前根入口 SHA 命令目录性能复核

**场景、已有覆盖与缺口。** 对照清单第25项：切换当前游戏后打开命令目录，测冷/热打开、键入至首个可执行结果，并检查同名游戏和禁用命令。根入口 SHA `7afd340cbb3220843fd74794a2394ee22ceca882` 的原始 TRX 中，所有 `CommandDirectory` 测试共68/68通过、0失败、0跳过；包括空查询/匹配/不可用命令、IME键盘路径、结果布局、注册路由及200项过滤控制。`TwoHundredItemFilterCompletesWithinTheControlledLatencyBudget` 的测试输出为200项别名过滤单次0.711 ms、命中200项，低于100 ms预算。该样本只测同步过滤函数，不能代表冷/热目录打开、键盘路由、首绘或首个可执行结果出现时间；无证据支持继续优化过滤算法，子项“实测收益不足”。原始分组 TRX 位于 `artifacts/build-diagnostics/20261208T213257379Z-5776473c/tests/`。

**最终 SHA 门禁与状态。** 同 SHA 根入口 7afd 的 exit 0、安装/程序集身份、TRX总数和 Windows run [#1852](https://github.com/Nikilua/GameSaveCenter/actions/runs/48164025729) 两侧成功由[Task18唯一最终 SHA 记录](../task18-calendar-isolated-host-870ee-20261206/README.md#task18-20261209-final-sha-host-status)统一维护；本次只读取该根入口已生成的 Task25 分组TRX，没有重复构建或CI。合成数据可见宿主仍缺冷/热打开分布、键入至首个可执行项、同名游戏切换和禁用命令，Task25整体保持“待验及原因”。无产品源修改。
