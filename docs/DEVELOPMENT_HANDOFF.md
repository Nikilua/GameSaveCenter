## 当前继续点（2026-12-14 Task18 40×20 候选）

最新产品候选位于 `main`，上游 `origin/main`。日历圆点共享偏移已是X=-32/Y=12（右40/上20 DIP）。cc63根入口因R11错误检查“底边20 DIP”失败；测试已修正为检查右40/顶部20及至少1 DIP底边，SDK8定向5/5和render-qa通过。不要跳过剩余测试：下一步只暂存本批测试与文档，按中文风格提交并push；在该提交SHA运行根目录 `GameSaveCenter-一键构建安装运行.cmd`（确认调用`GameSaveCenter-Run.cmd`），等完整exit 0并核对发布/ZIP/PEXT/隔离安装/六程序集/Playnite/Worker私有管道及TRX计数，同时跟踪该SHA工作流基线、SDK10两个job到success。成功安装后用Windows-MCP快速检查深浅主题、当前日标记、窄窗/键盘/减少动效，自己完成任何Playnite首次配置向导；若当前屏仍黑帧，记录宿主缺口并继续可执行的1–3或其它视觉批次。Task15按钮沿用唯一9项合成实机图，Task13最后。

## 上一批继续点（2026-12-11 Task25 当前源响应）

清单第25项产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的命令目录自动化68/68通过、0失败/0未执行；200项本地过滤单次0.395 ms，属于“实测收益不足”，不修改过滤实现。当前源可见宿主的冷/热打开、首个可执行结果、同名游戏和禁用项操作仍待，Task25总体“待验及原因”。TRX分组哈希、root run与实测边界见[Task25唯一摘要](design/reviews/ui-comfort-20261127/evidence/task25-isolated-host-870ee-20261206/tests/current-source-17324e4f/summary.json)。此证据来自同SHA根入口，`GameSaveCenter-Run.cmd`实际退出0，Windows #1890基线与SDK10 job均成功；本批只更新文档。

下一步继续补任务1–30中可执行的当前源回归和视觉场景；保留合成数据/私有Worker隔离，Task13冻结验收最后执行。

## 上一批继续点（2026-12-11 Task24 当前源响应回归）

Task24当前产品源码定向回归42/42通过、0失败、0跳过（Playnite39、Worker3）；checkout `7a6ed6f4` 的 `src/tests` 与产品 SHA `17324e4f`一致。自动化子场景“已实施并验证”，但本轮桌面截图黑帧，没有当前SHA带历史/预览数据的真实等待、取消、导航和返入重试操作，Task24整体“待验及原因”。唯一TRX、日志、程序集身份和安全清理记录见[Task24摘要](design/reviews/ui-comfort-20261127/evidence/task-24-current-code-20261204/current-source-17324-20261211/summary.json)。根入口/安装/六程序集及Windows #1890双SDK沿用17324同SHA证据。Task12回归已在 `7a6ed6f4` 推送；Task1–3当前宿主缺口仍按唯一README记录。继续其它可执行任务，不等待桌面恢复；Task13冻结验收最后。

## 上一批继续点（2026-12-11 Task12 当前源恢复回归）

Task12自动化当前产品源复核25/25通过、0失败/0跳过；受限执行器最初因命名管道限制跳过12项，原始TRX/日志保留，Windows-MCP本机PowerShell完整重跑。`49f2dc68` 的 `src/tests` 与产品SHA `17324e4f`一致。自动化子场景“已实施并验证”，当前SHA实际重复备份/恢复/UIA仍待，故Task12整体“待验及原因”。完整测试、同SHA根入口和#1890门禁复用、清理空间核算见[唯一Task12摘要](design/reviews/ui-comfort-20261127/evidence/task-12-worker-recovery-20261206/current-source-49f2-20261211/summary.json)。Task1–3新profile仍黑帧/无Worker数据，唯一复核仍在Task1–3 README；PID3204可能引用的profile保留。继续后续视觉、输入与稳定性任务；Task13最后。

## 当前继续点（2026-12-11 Task1–3 第二次隔离宿主直启）

清单1–3当前 SHA 17324 的隔离 Playnite 直启日志确认 GameSaveCenter 与 Seeder 已加载，但屏幕黑帧，UIA 仅 `EmptyWindowAutomationPeer`；Seeder manifest未生成、Worker数据目录为0文件，未执行数据操作或后台 `GameStopped`。PID34552 Startup Error 已正常关闭；官方 `--shutdown` helper exit0 后目标 PID3204仍无窗口句柄，未强杀，profile与诊断保留。详细场景、旧证据范围和清理边界见[唯一Task1–3 README](design/reviews/ui-comfort-20261127/evidence/task-01-03-current-host-a457-20261210/README.md#2026-12-11-当前-sha-第二次可见启动尝试)。

继续清单中的Task12当前源 Worker恢复与过期响应定向回归：先比较该任务源/测试与产品SHA `17324e4f`，再使用独立 `.tmp` 输出与真实checkout身份运行。Task13冻结验收最后。文档批提交后再按用户指令继续；不删除PID3204可能引用的隔离profile。

## 当前继续点（2026-12-11 Task7 当前源回归）

清单第7项当前源码四组导航/回顾回归80/80通过、0失败/跳过；测试 checkout `2b8062ff` 的 `src/tests` 与产品SHA `17324e4f`一致。身份参数首跑不匹配被测试保护拒绝1项，原始诊断已归档，精确 checkout SHA重建后全组通过。旧历史页/详情与Task15画廊证据只适用于原记录SHA；17324行内日历下的页面联合布局、当前宿主搜索/详情和UIA读屏顺序仍“待验及原因”。完整摘要/门禁沿用关系/清理量见[Task7唯一README](design/reviews/ui-comfort-20261127/evidence/task-07-visible-host-ffb461dc-20261207/README.md#2026-12-11-当前产品-sha-17324e4f-定向回归)。下一批继续未完成视觉/输入/稳定性项；Task13最后。设置页当前SHA实机边界见上一节；Task1–3带匹配ID数据与后台GameStopped提示仍待补，真实库不触碰。

## 当前继续点（2026-12-11 用户图三设置页宿主边界）

当前产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的隔离Playnite启动提示异常关闭后，我自行选安全模式继续，但该模式禁用GameSaveCenter；没有Worker/私有pipe/设置页，也没有可登记的页面截图。按隔离profile身份正常关闭，shutdown exit 0。主题跟随、Owner尺寸的旧版实机证据和当前头部自动化/离屏仍分别有效，当前SHA可见设置页仍“待验及原因”。唯一诊断见[设置头部README](design/reviews/ui-comfort-20261127/evidence/user-ui-feedback-20261205/settings-host-870ee-20261206/settings-header-density-20261210/README.md#2026-12-11-当前产品-sha-17324e4f-可见宿主重试)。这批仅文档，17324根入口和Windows #1890两侧门禁沿用Task18。继续Task7当前源回归和其他可执行项；Task13冻结验收最后。

## 当前继续点（2026-12-11 Task5 当前产品源通知页回归）

Task5当前源通知布局/读取行为定向回归20/20通过、0失败/跳过；相对旧5c宿主版本列最小宽度合计减少69 DIP，摘要省略。旧图不当作当前列布局实机，17324当前源980×640/1040×700带数据窗口与真实UIA仍“待验及原因”。唯一证据见Task5 README的当前源节。复用相同产品SHA的Task18根入口与Windows #1890双SDK结果；本批无产品文件变化。继续Task7导航与排序场景，随后继续其它可执行输入/稳定性任务；Task13冻结验收最后。Task1–3 CEF失败仍单独待验。

## 当前继续点（2026-12-11 Task19 当前源 IME 复核完成）

Task19当前源输入路由4/4通过、0失败/跳过；真实宿主控制组仍是搜狗，Microsoft Pinyin候选、当前源粘贴/清空/英文输入没有当前SHA实机证据，因此总项“待验及原因”。唯一TRX/原始诊断/摘要见[Task19唯一摘要](design/reviews/ui-comfort-20261127/evidence/task-19-ime-current-20261207/summary.json)。产品SHA17324的根入口与Windows #1890双SDK成功沿用Task18同源证据；本批无产品变化。继续Task5通知页当前源视觉/现有宿主证据复核，然后处理其他可执行输入与稳定性项；Task13仍最后。Task1–3 CEF启动边界不变，不碰真实profile。

## 当前继续点（2026-12-11 Task9 回归完成）

Task9当前源码定向回归25/25通过，Task9实现/测试与545相同；普通本地首图和游戏切换有87da宿主证据，标“已有证据满足”。慢I/O实机、旧请求重叠、峰值并发、低于1040 DIP仍缺；Worker候选收益不足，已撤回。Task9总项“待验及原因”，详见唯一README当前源段落。Task1–3当前CEF启动仍未进入GSC，不操作真实profile；继续其他独立可执行项，Task13冻结验收最后。
## 当前继续点（2026-12-11 Task8 后转 Task9）

Task8当前源选框微基准5/5通过，46/49/62 ms对比旧源无稳定收益；按“实测收益不足”记录，不改实现。历史/画廊旧SHA宿主图仅证明其自身来源；慢I/O、重叠旧请求、峰值并发和首批/首图端到端时间仍待。唯一记录见Task8 README b08段。Task1–3新profile重启遭CEF Access denied，带数据操作及后台GameStopped提示未完成，保持“待验及原因”，不把失败或旧图升格。下一批继续Task9当前源缩略图/慢I/O，之后再处理其他可执行UI/输入/稳定性项，Task13最后。
## 当前继续点（2026-12-11）

Task1–3的17324e4f新profile和复用profile重启均由CEF Mojo Access denied阻断；未见GSC/Worker，未执行备份、恢复、A/B、已读、PNG或GameStopped操作。各项“待验及原因”，详细唯一记录见[Task1–3宿主复核](design/reviews/ui-comfort-20261127/evidence/task-01-03-current-host-a457-20261210/README.md#2026-12-11-当前产品-sha-17324e4f-隔离宿主启动复核)。之前同SHA根入口和两侧CI #1890仍由Task18 README引用。接下来继续用户第三点设置窗口主题/尺寸同步的UI批次；不停止整体目标，Task13最后。
## 最新接续（2026-12-11 Task18圆点门禁完成，继续Task1–3）

当前产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 已在 `origin/main`。共享日历今天标记右侧有效内缩24→32 DIP，顶部16 DIP；R11 41/41，保留日期格尺寸、游戏选框、命令和滚动。根目录一键入口确认调用 `GameSaveCenter-Run.cmd` 并exit 0；TRX 2,184项（2,114通过、0失败、70跳过），0.6.73安装、ZIP/PEXT和六程序集身份一致。Windows workflow [#1890](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234) 基线job [149353278424](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353278424) 与SDK10 job [149353279478](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353279478) 均completed/success。

Windows-MCP在Task18隔离profile内看到了当前SHA日历和Worker正常状态；64款全为合成游戏，当前游戏没有备份版本。有效深色宿主图及本轮启动、测试、清理记录见[Task18唯一README](design/reviews/ui-comfort-20261127/evidence/task18-calendar-isolated-host-870ee-20261206/README.md)。浅色屏幕曾显示，但专用截图输出黑帧，不作为图片证据；dashboard.get原始响应和完整键盘/窄窗矩阵仍待验。Task18总项不升格，Task13继续最后。

下一步执行Task1–3：创建独立的合成profile/Worker数据/pipe，补足同名游戏差异、备份数据操作和后台GameStopped新档提示。先核对旧[Task1–3唯一README](design/reviews/ui-comfort-20261127/evidence/task-01-03-current-host-a457-20261210/README.md)，只复用未变化产品源的门禁证据，不沿用ID不匹配或无数据的旧宿主结论。用户真实库/账号/存档不触碰。

# 最新接续：Round 6 C05进度列裁切修复（2026-11-16）

此前产品候选 `9880c81be09365d02b9335a633be95506095c8d9`、最终门禁Harness SHA `15f82b650fde8cbe370a48f8fbd6ba8978bf4dc3` 的结果仍是Round6旧候选记录。新增C05确认任务表进度数字被右侧单元格边界裁切，已修复生产列宽并增加定向WPF回归与同数据证据。修复提交 `1b462d7302d90d5bdbd3195fbf64d7a2e2d22c06` 已通过本地两种完整入口及精确SHA GitHub双SDK jobs；门禁身份见[C05证据](design/ui-redesign-round6-20261113/evidence/C05-task-progress-20261116/README.md)。

SDK8.0.423/Release精确提交上的中文一键链和独立 `scripts/build.cmd` 均直接退出0，各2052项、1994通过、0失败、58跳过；安装身份已核验，Actions run #1592两项适用job均成功。修复后双主题、四窗口矩阵中0/9/48/99/100%完整，定向R06为7/7。实际WPF Window读取144 DPI/150%，截图是96 DPI逻辑栅格；横向滚动与选择稳定。WPF静态审查27 XAML/0 error/26 warnings/164 info。真实100%显示器不可用；用户要求清理后，已停止孤立的C05 Worker PID 57304，但PowerShell递归删除命令在shell启动前被策略拒绝，隔离profile及12个scratch目录（约686 MiB）仍在仓库`.tmp`；C盘相关Playnite临时目录为空。详情见C05门禁证据。C04真实Playnite页面、物理输入和屏幕呈现验收仍待条件。

旧真实宿主/权限待验边界继续有效。不要把受控RenderHarness截图/属性采样写成真实Playnite前台、物理输入或屏幕呈现帧证据；不要清理用户或其他任务TRX/TestResults、配置、存档、云端或未知文件。纯文档后按规则只做必要静态/链接/diff检查，不为文档CI通过循环提交记录。

## 当前交接（Round6 V01–V04，2026-11-13）

Round6已完成V01–V04，当前按V05–V08实施存档示范页。唯一证据入口为[Round6存档页基线与复核](design/reviews/ui-redesign-round6-20261113/README.md)，执行状态在[Round6计划](design/VISIBLE_UI_REDESIGN_ROUND6_2026-11-13.md)。生产`SaveCenterView`相同合成数据、固定采样时间，1040×700/1600×900 DIP、双主题、常规/详情共8基线图；V04状态矩阵已通过。Demo-first指定目录当前不存在，因此不伪造参考图。

本批不改产品`src/`；Harness/假数据/隔离渲染脚本 Release SDK8.0.423 build 0 warning/0 error。全矩阵408 PNG/0 PROBLEM；StateFixtures、Source Validation、git diff check通过。WPF静态扫描0 error/26 warnings/179 info。渲染只来自私有WinSta0离屏桌面，Default输入桌面不变，不代表真实Playnite、物理输入/DPI或呈现帧。未接触真实存档、配置或云端数据。继续存档页实现，不停留在计划。

## Round5 / P1历史交接（2026-11-13，最终冻结候选008b3d5d）

当前工作树 `main` 与 `origin/main` 为文档提交 `53e38ab8e0e8df1825173421e477d5409b772f2b`；产品实现提交为 `b667e22445fbf57aa591f39f3d968f5c166c7cb6`，最终冻结门禁候选 `008b3d5dde4440534fe35a563422c60817681058` 相对它只有文档差异。启动时以 [唯一当前事实入口](ai/CURRENT_STATE.md) 和[16项执行账本](PROJECT_ASSESSMENT_2026-11-06.md)为准；下方旧候选交接均为历史。

008 的中文根入口 `GameSaveCenter-一键构建安装运行.cmd` → `GameSaveCenter-Run.cmd` 与独立 `scripts/build.cmd` 均以 SDK 8.0.423 / Release 直接退出码 0 完成。各入口160份TRX共2,043项：1,985通过、0失败、58跳过（跳过不计通过），WPF隔离类157/157。GitHub run #1564（`43391873169`）精确验证008：基线和SDK 10.0.401 jobs全部步骤成功。退出码、SDK、安装身份、TRX及artifact原始身份见[P1最终门禁证据](design/reviews/project-assessment-2026-11-06/evidence/P1-close-b667e224-20261113/README.md)。required-checks/ruleset名单仍受既有HTTP403限制，运行job通过不等于名单已验证，不重复请求。

本计划不是16个确认缺陷。P1本地范围已收口；A03/A04仍需真实可见宿主、物理输入与呈现证据，A09同会话宿主闭环和A10真实宿主规模仍待条件。A15现有能力满足，A14/A16无具体数据契约或跨设备失败时暂不实现。按钮底部短线的共享忙碌状态误绑定已在 `b667e224` 修复；截图运行程序集身份未知，未声称真实宿主画面已复验。不得据隔离启动声称真实profile、存档恢复或云写验收完成。

最近 `.tmp` 清理的预检清单与空间记录已留在工作日志及证据中；PowerShell `Remove-Item -LiteralPath -Recurse -Force` 请求被自动审查以 `blocked by policy` 拒绝，命令没有执行，也未改用其他方式绕过。相关目录仍在。用户和其他任务的 TRX、`TestResults/`、配置、真实存档及未知文件不触碰。当前没有需要重跑的完整链；后续等待宿主、权限或清理策略条件改变后，再按账本对应范围推进。

## 历史交接：2026-11-12 冻结候选门禁（52a57db9）

当前已验证的产品源码候选为 `52a57db9a4c8dacb1678fbf6fca4cac9b00e87e0`；此后只提交了状态/证据文档，产品源文件未变，分支HEAD以Git log为准。该源码SHA的GitHub run #1545（`43161957758`）基线与SDK10.0.401 jobs均成功；required-checks/ruleset仍因既有HTTP403无法核验，不重复请求。精确artifact身份：[CI记录](design/reviews/project-assessment-2026-11-06/evidence/A07-A08-A11-20261112/ci-run-43161957758.json)。

中文完整入口链使用SDK8.0.423，构建、测试（2042项：1974通过/0失败/68跳过）、Worker发布、身份检查和包生成通过，但安装Playnite扩展写入被拒，根入口exit1；候选未安装或启动。随后独立 `scripts/build.cmd` Release默认测试记录1829项（1800通过/0失败/29跳过），在 `UiDiagnosticsExporterTests` 无法检查输入桌面后exit1，完成148/157个WPF隔离类，9类未运行。失败/成功证据与hash：[根入口](design/reviews/project-assessment-2026-11-06/evidence/A07-A08-A11-20261112/root-entry-result.json)、[独立构建](design/reviews/project-assessment-2026-11-06/evidence/A07-A08-A11-20261112/scripts-build-cmd-result.json)。Playnite和Worker保持未运行；没有重启旧安装。权限/桌面条件未变化时不提升或无限重试。

A05/A06/A07/A08/A11本地可处理代码/测试范围已收口，host install/start仍待环境条件；A03/U09-04与A04继续宿主待验，P2/P3未开始。清理检查保留当前候选包/诊断以及被引用的旧build输出；未删除用户TRX、`TestResults/`、配置、存档、外部安装目录或未知文件。见 `design/reviews/project-assessment-2026-11-06/evidence/A07-A08-A11-20261112/cleanup-review-20261112.json`。

## 2026-11-12 A07/A08/A11 P1第二批

A07已按现有测试映射去重：Worker request ledger、同RequestId响应重放、取消时歧义、Worker重启中断恢复、任务协调和阶段显示均有隔离覆盖；无新增产品代码，真实宿主恢复仍待验。A08新增合成磁盘满部分写入回滚测试，SDK8.0.423 Release定向1/1、0失败/0skip，保留PreRestore锁定备份和原状态。A11新增提交前证据路径/重复大blob脚本，夹具4/4。测试、脚本和失败/成功诊断见 `design/reviews/project-assessment-2026-11-06/evidence/A07-A08-A11-20261112/README.md`。

本批随后提交并冻结为 `52a57db9a4c8dacb1678fbf6fca4cac9b00e87e0`，精确SHA基线SDK与SDK10 jobs均成功。完整根入口构建/测试/发布/打包通过，但安装写入被拒、候选未启动；独立 `scripts/build.cmd` 因输入桌面检查失败且9个WPF类未运行。原始证据见 `design/reviews/project-assessment-2026-11-06/evidence/A07-A08-A11-20261112/README.md`。A03/U09-04与A04的宿主条件不因本计划改变；P2/P3本批未开始。用户历史TRX、`TestResults/`、配置、真实存档及云端写入边界保持不变。

## 2026-11-12 A05/A06 Worker可靠性批次

`AtomicFileWriter`同目标写入、复制、替换现已串行化；写临时文件后到原子移动前重新检查取消。Worker异常重启会同步把持久化恢复报告更新为人工介入，保留原阶段和PreRestore ID。首轮12项定向10通过/2失败/0跳过的原始日志/TRX与修正后成功记录见[本批证据](design/reviews/project-assessment-2026-11-06/evidence/A05-A06-20261112/README.md)。

SDK8.0.423 Release修正后定向12/12通过；完整Worker 406项405通过/0失败/1 Named Pipe环境skip（skip不计通过）；源码校验和`git diff --check`通过。本地测试源树含未提交候选，不代表精确提交CI或最终中文完整入口；后续剩余P1做完后冻结并按计划跑最终门禁。只涉及合成测试目录，未触碰真实存档、用户配置、云写入或宿主进程。

## 2026-11-12 综合评估计划接续

按启动协议完成最新事实与Git复核。当前HEAD/`origin/main`为 `9b26680040ce174f986d34037a83c697175f7554`，精确SHA的GitHub #1542 双SDK jobs及各自步骤通过；required-check/ruleset名单仍受既有403限制，不重复探测。Round5为78项用户体验验收完成、U09-04量化进行中、U09-06远端待验。用户走查不代表逐项Narrator/IME/物理DPI/性能测量，也不授权真实存档恢复、删除或云写入。

[2026-11-06综合评估](PROJECT_ASSESSMENT_2026-11-06.md)已追加逐项执行账本，A01/A02去重完成，A03并入U09-04，A04维持外部边界。首个源码批次A05/A06只增加隔离失败/模拟崩溃测试；随后A07/A08/A11先核对现有RequestId、空间预检和失败证据路径覆盖。不得把16项当作已确认缺陷；P1完成前不实现A14-A16，且已记录它们的当前入口、待核缺口及收益。

当前未跟踪TRX、用户TestResults和旧阶段证据保留。文档阶段只做链接/源码检查；代码候选按影响范围验证，提交后冻结并执行用户指定完整链、`scripts/build.cmd`和精确SHA双SDK CI。

## 2026-11-10 Round5 U09-05 黑窗跟进交接

用户说黑窗出现在编译/检查时。已更新控制台隐藏策略并补充真实入口策略测试：退出码fixture 9/9、console policy 5/5。隐藏启动的独立 `scripts/build.cmd` 在SDK8.0.423/Release/短隔离路径完整exit0，2032项、1964通过、0失败、68既有skip，157个WPF类逐类运行在私有桌面；桌面身份157/157通过。长路径先跑有3个恢复测试失败，TRX保留；缩短路径重跑全部通过，未改断言或skip。Source Validation和git diff --check均exit0。见 `design/reviews/ui-polish-round5-20261027/evidence/U09-05-console-hide-20261110/README.md`。

隐藏启动期间查询到本批进程主窗口句柄0，但这不是全交互桌面零闪的证明；附件黑窗仍无HWND/PID，不能说已由宿主验收。此批无WPF/XAML改动、不跑Render QA；没有执行真实Playnite安装启动链。U09-05保持代码完成待验收，U09-04继续进行中，U09-06因既有403保持远端待验且不重复探测。80项仍7已满足/71代码完成待验收/1进行中/1远端待验。

最新磁盘复测C盘4,145,061,888 bytes、D盘19,418,931,200 bytes；中文根入口4GiB仍差149,905,408 bytes。不要运行最终入口直到预检达标和冻结候选成立；继续独立UI任务。清理记录只列本阶段归属的`.tmp`输出，用户/他任务TRX、存档、配置与未知文件保留；未操作任何盘符、卷、SUBST或映射。随源提交推送后，查询 `windows-build.yml` 对精确SHA的基线与SDK10 job和artifact；required-check权限先前403，不重复访问同一端点。

## 2026-11-10 Round5 U09-04 性能归因接续

源码比对排除了滚动偏移保存器、滚动诊断实现和共享120ms动效令牌的版本差异。任务详情新加入的动效可能增加收起完成时间，但当前离屏探针约250ms关闭P95伴随125–149ms Rendering回调P95，无法分辨呈现调度和输入响应；收起后立即滚动样本也未隔离稳定布局。本批没有证据支持调节生产代码/时长，U09-04继续进行中。要结案需在真实Playnite测呈现帧、物理输入响应和该面板分配量。具体源码blob、方法SHA和读数见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-04-source-attribution-20261110.md`。

当前产品源相对 `e570f7b7` 未变，根入口和独立 `scripts/build.cmd` 已对同源验收；当前C/D空间达标，本批不重复启动安装/Playnite链。未清理用户/其他任务文件，未操作卷、盘符或映射。整轮80项计数仍7已满足、71代码完成待验收、1进行中、1远端待验；U09-06 required-checks权限状态不重复探测。

## 2026-11-09 Round5 U03 按钮和图标项已核对

U03-01/02/03已有共享按钮五态/忙碌/恢复、图标命中区和UIA名称实现；13/13定向行为测试通过、双主题10图SHA匹配。精确测试提交`8c927a93`的run #1325 (`40561836233`)基线job `122392618285`和SDK10 job `122392618705`全部步骤success，包和诊断artifact见 `evidence/U03-01-03/ci-run-40561836233.json`。当前产品 `e570f7b7`完整build/双SDKCI也通过。三项状态仍代码完成待验收：真实Playnite、UIA/屏幕阅读器、物理鼠标和DPI未验；本批不重复渲染或编译。当前C盘约3.00 GiB，未达到完整根入口4 GiB预检；没有可确认的U03临时输出可清理。当前阶段不修改盘符、卷或映射；黑窗仍未归因。

## 2026-11-09 Round5 U02 主题/状态任务已核对，宿主仍待验

U02-01/02/03/04的共享主题层次、强调色配额、六类语义状态和系统高对比回退无新源码缺口。修复候选`f59fe4c8`的双SDK run #1322 (`40555566776`)两job/全部步骤成功，package和diagnostics artifact身份见 `evidence/U02-01-04/ci-run-40555566776.json`；当前产品SHA `e570f7b7`的完整独立build/双SDKCI/Render QA均已验。先前失败的`bf7540e2` run #1319 (`40545849867`)双job已完成failure，artifact ID/SHA和记录不删除。U02状态不升级：真实Playnite高对比、UIA/键盘/IME和物理DPI尚未实测；required-checks/ruleset读取仍远端待验（此前403，不重复试探）。

本轮可识别的U02 `.tmp`、`artifacts`输出路径均不存在；没有执行删除或空间归因。C盘约3.01GiB，根入口预检要求4GiB；项目 Temp/阶段目录未找到足以安全补齐缺口的自有文件。不删除NuGet/系统缓存、用户/他任务TestResults、未知文件，不改变盘符/卷/映射。黑窗仍未由HWND/PID定位；本批没有启动构建或WPF窗口。继续其他依赖满足的Round5 UI项，完整安装启动链待空间达标后的冻结候选门禁。

## 2026-11-09 Round5 U01-01/02 已复核；根链继续等C盘门槛

U01-01/02复用既有生产样式与基线：13张截图、4份报告哈希/长度全匹配，引用的两个TRX为37/37、1/1通过且0跳过。当前产品SHA `e570f7b7` 的独立完整build、双SDKCI和394图Render QA均有精确证据；两项仍“代码完成待验收”，可选字体未安装与真实Playnite/UIA/键盘IME/物理DPI未验。旧U01 cleanup中的四个`.tmp`目标本次只读查看均已不存在，无删除或空间回收归因。详细账本见 Round5 `PROGRESS.md` 和 `evidence/U01-01-02/cleanup.json`。

当前C盘约3.01 GiB空闲，完整中文→英文根入口预检需4 GiB；本批未找到足够且可安全删除的项目输出。不要删除NuGet/系统缓存或用户及其他任务TestResults，不改驱动器号、卷或映射；独立UI任务继续。构建/检查由启动时隐藏的进程调用并重定向日志；用户仍报告黑窗，但附件无HWND/PID/desktop，不能宣称已归因。完整安装启动链仅在C盘达标、源与CI冻结后执行一次。用户此前请求的Playnite PID 24248 / Worker PID 42704 关闭命令：先核对PID；若Playnite存在，可用 `$p = Get-Process -Id 24248 -ErrorAction SilentlyContinue; if ($p) { [void]$p.CloseMainWindow() }` 请求正常退出；不对Worker使用`Stop-Process -Force`。最近只读进程快照中两者均不存在。

## 2026-11-09 Round5 接续：闪屏未归因，U09-04探针已补充

用户再次报告仍闪屏。附件二进制与11月6日相同（SHA `67C3EBB...`，原始时间11月6日），无HWND/PID/desktop；只读Computer Use本次初始化失败，无法看当前窗口。不要用私有桌面探针的Default前后稳定替代用户桌面事件证据。小批没有运行完整安装入口或重启Playnite。

U09-04新探针双主题任务详情面板各12轮开合，U00没有动画、当前版有动画，选择项与终态稳定；private desktop Rendering回调间隔不是真实呈现帧，没测累计分配，任务仍进行中。Source Validation、git diff和Render QA通过；新证据见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-04-task-inspector-motion-20261109/README.md`。旧基线 `0258ab35` 的GitHub #1494两个SDK job均通过，证据 `evidence/U09-05-renderqa-private-20261109/ci-run-1494.json`；required-checks/ruleset依旧远端待验。

本批源码改动待commit/push和新SHA CI；继续推进范围内独立UI项，不要只维护阻塞记录。U09-05最终还需对整轮冻结候选执行中文→英文完整构建/测试/打包/安装身份/启动链，独立 `scripts/build.cmd` 也按职责验证。安装入口会关闭/启动Playnite，只在最终候选运行于WinSta0私有desktop一次，绝不重复试探旧权限拒绝。未改盘符、卷、存档、媒体或云数据。

## 2026-11-09 Round5 接续：Render QA 已隔离，最终宿主链待验

当前远端 `main` 已包含 `0258ab3513c7d1bc95b8b622eead42a0fab30a76`。Render QA在WinSta0私有非输入桌面启动RenderHarness，按SDK8.0.423基线运行并核验输入desktop；source guard、独立build.cmd和render-qa均通过。Default桌面监听覆盖Render QA全程及WPF隔离测试中后段（最早几个类未监听），目标窗口事件均为0；旧附件SHA对应11月6日文件，无HWND/PID，因此真实用户黑窗仍未归因。证据见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-05-renderqa-private-20261109/README.md`。
逐项核验完整构建的157份 WPF 测试桌面结果：157个唯一 WinSta0 私有桌面、Default 输入桌面前后未变、157个退出码为0；清单见 [逐类桌面身份](design/reviews/ui-polish-round5-20261027/evidence/U09-05-renderqa-private-20261109/wpf-desktop-identities.json)。
源码层面仍有一个未复现的入口竞态：从 Explorer 直接打开 `.cmd` 时，控制台可能先创建、再由隐藏辅助进程隐藏；这不能认定为用户所见黑窗来源。后续本机验收从非输入桌面发起，并继续保留黑窗未归因状态。

GitHub run #1494 对精确源码两个job `128830946846` 与 `128830946943` 现均completed/success，artifact身份见 `evidence/U09-05-renderqa-private-20261109/ci-run-1494.json`。U09-05保持进行中：整轮80项最终冻结候选仍须中文→英文根入口完整安装/启动链和安装身份检查；入口会关闭/重启Playnite，仅在私有desktop执行一次。后续独立UI项继续推进；不要只维护阻塞记录，也不要在小批里反复安装重启宿主。U09-06 required-check/ruleset权限此前403不重复请求。其它任务TRX/TestResults保留，不改盘符、映射、存档、媒体或云数据。
## 2026-11-08 Round5 接续：U09-05 黑窗仍未定位

当前 `main` 为 `626a3ad90cd5b0cf72d1fbe9d8d6f566e0744ddf`，用户仍报告编译闪屏。精确中文根入口完成构建、测试、发布、打包、安装身份核验并到达 Playnite 启动成功分支，但外层日志捕获因重定向文件锁返回125，实际根进程退出码没有观察到；Default窗口监测仅过滤目标并省略初始270个窗口，不能证明全桌面无闪。入口源码会关闭/重启 Playnite，可能造成宿主切换；不要每小批反复运行它。后续小批使用独立 `scripts/build.cmd` 与 WPF私有桌面行为检查，真实用户黑窗仍需当时 HWND/PID/class/desktop 才能归因。

精确SHA workflow #1491 双SDK jobs均success（baseline `128691845992`、SDK10 `128691846130`），required-checks/ruleset读取此前403，U09-06远端待验。根入口日志、安装报告、包与窗口监测边界见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-05-no-flash-20261107/root-entry-626a3ad9-20261108/README.md`。旧 Playnite/Worker 无窗进程不强杀；不改盘符、映射、存档或用户数据。

## 2026-11-06 Round5 当前冻结候选与真实宿主边界

冻结源码 f0d2b8f1 在非活动桌面通过独立 build.cmd 及中文根入口完整链，两个入口均退出 0。Windows CI #1473 双 SDK 通过。当前状态以 Round5 总表为准，6 项已满足、71 项代码完成待验收、2 项进行中、1 项远端待验。 [Round5 进度](design/reviews/ui-polish-round5-20261027/PROGRESS.md)

本机安装启动留下 Playnite 与 Worker 实例。真实宿主审计脚本在启动前要求没有现存实例，并需要读取进程命令行以验证隔离。下一步在已核实无冲突时，用独立测试资料和 Worker 数据运行审计。不要向日常桌面发出输入或启动第二个实例。实体输入、DPI 与呈现帧仍需单独验证。

## 2026-11-06 综合评估与后续16项计划

新增[综合评估与计划](PROJECT_ASSESSMENT_2026-11-06.md)，基线4719a59c。结论是优先真实体验、性能归因和稳定性收口；10项质量任务、3项维护治理、3项可选功能发现。A01先核对最新焦点修复门禁，其余按依赖去重推进；不重复Round5/S/T实现，不解除旧宿主与权限待验。此次仅文档抽查与规划，未运行产品或查询实时CI，不宣称新漏洞或功能缺失已证实。构建、CI和安全清理要求见计划。

## 2026-11-06 Round5 U09-04 接续：同夹具U00/a13性能代理已复测

U09-05/U09-08已在冻结源码`a13a7dbbe27f4cb90d37057163e1481aa8abf355`通过本机最终门禁；U09-04完成两组相反顺序的同Harness、固定样本、双主题、60秒+30秒离屏配对。活动托管累计分配下降约12.6%–13.4%，但Task页综合滚动及详情收起布局代理上升；综合探针未记录实际滚动器身份；TaskGrid内部滚动保持接近。逐页长尾受Dispatcher调度影响，尚未归因单一生产控件。动效回调存在一次681.6ms离屏长间隔和一次深色中点失败，重试通过；不得将回调等同于合成器帧或据此加长动画。

原始数据和限制见`docs/design/reviews/ui-polish-round5-20261027/evidence/U09-04-aligned-20261106/BASELINE.md`、`metrics.json`、`files.json`、`cleanup.json`与`ci-run-42127707158.json`。唯一自有临时根已清理，净增D盘可用空间1,058,009,088 bytes；构建/渲染窗口全程隐藏，不动盘符或映射。文档SHA `5cb4a68c0eb843c3c6657fb6cdc84cfac9aade93` 的CI #1462已completed/success：SDK8 15/15步、SDK10 8/8步。下一步只做文档源码/链接检查、中文提交推送，并核对新提交所有适用CI job。U09-04仍待真实Playnite前台呈现时序和物理输入；U09-06 required-check名单因既有403保持“远端待验”，不重试。

U09-04仍“进行中”，待真实Playnite呈现时序和物理输入验证；U09-06 required-check名单因已有403保持“远端待验”，不重复访问。文档SHA `5cb4a68c0eb843c3c6657fb6cdc84cfac9aade93` 的run #1462（42127707158）已completed/success，SDK8基线job127596045500 15/15步、SDK10 job127596045343 8/8步，三个artifact身份见同目录`ci-run-42127707158.json`。状态计数仍7项已满足、71项代码完成待验收、1项进行中、1项远端待验。真实存档恢复、媒体删除和云端写入均不在验证范围。不要改盘符、SUBST或其他映射，不要启动可见构建/渲染窗口。

## 2026-11-06 Round5 接续：冻结候选 a13a7dbb

冻结源码 `a13a7dbbe27f4cb90d37057163e1481aa8abf355` 的独立 `scripts/build.cmd` 和中文 `GameSaveCenter-一键构建安装运行.cmd` → `GameSaveCenter-Run.cmd` 完整链均在 SDK8.0.423 / Release 退出0；完整门禁、320份TRX、安装程序集、包SHA和当前宿主限制见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-05-final-a13a7dbb/FINAL-ACCEPTANCE.md`。精确源码run #1461的baseline及SDK10 job均success。

下一步持续核对U09-04：既有同条件TaskGrid受控滚动p95没有显示回退，但一次运行/主题且动作包含同步 `UpdateLayout()`，只能算逻辑代理；既有U00报告缺实际呈现帧和累计分配来源。先读 `evidence/U09-04-*` 的采样定义、源SHA和失败记录，再评估能否以同一探针从可恢复的U00源提交与a13做离屏配对；不能将探针的逻辑耗时写成实际帧时。若方法不可比，保留进行中并推进其它独立任务。

U09-06的required-check/ruleset API已有403，不重复请求；维护者有权限时只读核对 `main` 的 required checks 与 `build`、`sdk10-build`。真实Playnite页面未显示，外部UIA、实体键盘/IME、物理DPI/跨屏仍属待验；进程加载日志不等于页面视觉验收。继续只做80项范围；不恢复“今日工作台”，保留游戏选框/滚动条和业务/错误/取消/恢复安全语义。真实存档恢复、媒体删除和云端写入不用于视觉验证。

## 2026-11-03 Round5 当前交接：精确候选 6cd0f9ec

用户新截图反馈最近任务时间和存档/任务列表末列文字没有被选中框完整包住。共享ListBox/DataGrid选框右inset和宽度换算已修正至约4 DIP；Overview、Save、Task、Shell修复后截图与行为/几何测试已归档在docs/design/reviews/ui-polish-round5-20261027/evidence/U06-02-frame-wrap-6cd0f9ec-20261103/。真实Playnite插件页未实看，因此U06-02/U08-08仍是“代码完成待验收”。

冻结候选6cd0f9ec55ada37f03a88d24bc46690ed1837a06已提交推送。SDK8.0.423独立scripts/build.cmd exit0；中文GameSaveCenter-一键构建安装运行.cmd转交GameSaveCenter-Run.cmd完成完整编译/测试/发布/打包/安装身份核验/启动链exit0。精确push run #1446两适用job（SDK基线、SDK10.0.401）均完成成功，身份见上述证据。纯文档阶段不重复完整链，不新增仅记录文档CI的提交。

继续范围仅限已列80项。当前状态7已满足、71代码完成待验收、U09-04进行中、U09-06远端待验。U09-04下一步需要U00原始逐帧/累计分配和真实Playnite呈现数据；U09-06仅待有读取权限的维护者只读核对required-check名单（先前403不重复请求）。可继续推进其他独立共享控件/页面范围，不因S/T旧宿主/权限记录停住，也不复测同一拒绝。保持Demo-first、UI_CHANGE_GATE、命令/Binding/UIA/键盘IME/虚拟化/主题DPI和Playnite兼容；游戏选框/滚动条系统不动，不恢复“今日工作台”，不因视觉简化删除安全语义。真实恢复、媒体删除、云端写入不做视觉验证。

## 历史交接（2026-11-03）：候选77482a9a

当前源码候选 `77482a9a56f8d1507de3cf819c94559388dddc4f` 已推送。最近活动选中框保留且不推移内容；`AcrylicNavItem` 焦点框已移至独立overlay。定向R23两主题2/2、Source Validation/WPF静态和精确SHA的双主题Render QA通过；GitHub run #1436 `41498607041` 两个适用job及所有步骤成功，artifact身份见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-05-final-gates-77482a9a-20261103/`。

本机实际中文根入口链和独立 `scripts/build.cmd` 都因PowerShell `ConstrainedLanguage` 拒绝dot-source，在构建开始前退出1；没有生成候选测试TRX、包、安装报告/程序集身份或Playnite启动。控制台诊断路径和SHA已归档，不要在同一受限环境重复试探。完成U09-05的下一步是在组织允许的标准FullLanguage环境运行现有入口；不要覆盖SDK基线、关闭或绕过安全策略。上一候选 `34d8a99f` 成功只作历史。

required-check/保护规则API先前403，不重试；U09-06保持“远端待验”，需要有权限维护者只读核对required checks。状态：5项已满足、71项代码完成待验收、U09-04/05/08进行中、U09-06远端待验。真实Playnite界面、外部UIA、实体键盘/IME和物理DPI仍待验；真实恢复/删除/云写入未执行。

## 2026-10-30 U09-04 U00来源重建更新

U00来源`90bf040567f013f3a8d9ed8667028a4edb2ec524`与冻结候选`5c0c57b06aed27dc46c41ef3d655ec20dafa5ec7`已按固定时间和70周期RenderHarness条件补做源码重建比较。主题应用p95和活动期托管分配改善；内容布局>300ms尾样本未复现；任务DataGrid内部滚动两组每侧10样本均显示候选偏慢，但动作含显式`UpdateLayout()`，尚未定位根因。不要仅凭此改共享DataGrid模板或滚动系统。U09-04继续进行中，生产/测试源码未改。证据目录：`docs/design/reviews/ui-polish-round5-20261027/evidence/U09-04-correlation-20261030/u00-reconstructed-20261030/`。下一步在相同快照上运行更窄的Task滚动重复测量，再决定是否需源码优化；U09-06的精确提交GitHub双SDK run仍远端待验。

## 2026-10-30 Round5 当前交接

U09-01新增U08-05/06同数据双主题配对见`docs/design/reviews/ui-polish-round5-20261027/evidence/U09-01-U08-05-06-pair-20261030/BASELINE.md`；当前冻结源码`5040ac555c3d202b144c4ca9730a87978d139252`相关行为5/5，source validation exit0、WPF静态26 XAML/0 error。U08-05/06保持代码完成待验收；U09-01仍需完成剩余配对盘点，U09-04仍待归因，U09-06 required-check仍远端待验。

精确SHA `5040ac555c3d202b144c4ca9730a87978d139252` 的workflow run40958239784已completed/success；SDK8 job123743921559、SDK10 job123743921221及所有步骤均成功。Preview artifact12937747846、build diagnostics12937583089、SDK10 diagnostics12936770001的head SHA与digest已核；详见PROGRESS中的记录。required-check先前403仍不重复探测。真实Playnite宿主、外部UIA/Narrator、实体输入/IME/物理DPI仍待验；不得执行真实存档恢复、媒体删除或云端写入作为视觉验证。
## 2026-10-30 Round5 CI续查

当前Round5证据提交`f8feee813c9aaebecec5ff3f644c8038a599685c`已推送到`main`，managed worktree处于detached HEAD。该SHA在`windows-build.yml`的`build`及`sdk10-build`尚缺run/job/artifact身份：GitHub连接器和未认证REST均HTTP429；本机`gh`缺失，Computer Use kernel资源初始化失败。限流解除后按SHA查询workflow runs，逐项核build/test/render/static/package步骤、SDK10复核、终态和artifact digest。U08-01/02仍代码完成待验收；Demo树缺失的边界见U09-01配对证据。

## 2026-10-30 Round5 U09-01继续

U08-01/02生产变化已补历史同数据双主题配对与after行为回归，证据位于`docs/design/reviews/ui-polish-round5-20261027/evidence/U09-01-U08-pair-20261030/BASELINE.md`；两项仍代码完成待验收，U09-01仍进行中。继续盘点其它视觉批次，优先依赖满足的独立页面/共享控件项；遵循Demo-first和UI_CHANGE_GATE，不碰真实恢复、媒体删除或云写入。规则指定的`GameSaveCenter.AcrylicFork/.../Design` Demo树不在本工作树，后续生产 UI 变更前先定位权威Demo资源，不能声称直接Demo验收。RenderHarness须固定UTC与运行任务时长，使用对应历史真实Worker。本工作树保留SDK8.0.423副本在`.tmp/round5-sdk8-8.0.423`，不要误清理。

## 2026-10-30 Round5 U09-01 U08-03/04配对完成

U08-03/04历史快照 `c5b03e57`→`18481e6d` 的同数据双主题媒体卡片与任务页截图已归档至 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-01-U08-03-04-pair-20261030/BASELINE.md`。SDK8.0.423 Release两侧Render QA各394 PNG/0问题；当前主线相关行为证据15/15。U08-03/04仍代码完成待验收；Demo-first直接对照、Playnite/外部UIA/实体输入IME/物理DPI仍待验。继续U09-01其它批次盘点及依赖满足的独立UI项；复用现有SDK，不清理`.tmp/round5-sdk8-8.0.423`。

## 2026-10-30 U09-04当前源码固定轮次性能补测

当前冻结候选（生产与RenderHarness源码等同`5c0c57b0`）以SDK8.0.423构建离屏诊断探针成功，三轮各70周期/297操作/30秒settle。托管分配与e6旧样本接近；搜索/滚动p95及中位数接近，但当前Rendering回调p95、长间隔比例、工作区布局p95和逐页最大逻辑布局样本较高。旧e6时间字段同值但`pinned=False`、当前`pinned=True`；同探针重建e6遇便携SDK缺两个workload locator目录而exit1，诊断已归档。结论仅为待归因的离屏尾部信号，不能说由页签模板造成，也不能代替真实Playnite/实体键盘/IME/物理呈现帧验证。U00原始帧与累计分配仍缺失，U09-04保持进行中。证据：`../design/reviews/ui-polish-round5-20261027/evidence/U09-04-currentperf-20261030/BASELINE.md`。

## 2026-10-30 U04-05～08冻结状态复核

U04-05～08现按冻结源`5c0c57b06aed27dc46c41ef3d655ec20dafa5ec7`记录：完整中文根链、独立`scripts/build.cmd`及run40900374673两SDK jobs均成功，旧Q14失败保留。真实IME/UIA客户端、CanExecute取消、窗口失活、系统动画设置与长期宿主内存观察仍待验。

## 2026-10-30 U04-01～04冻结状态复核

`631b218e`、`4225eb17`、`c5c86558`、`388c46ea`均已包含在冻结源`5c0c57b06aed27dc46c41ef3d655ec20dafa5ec7`；中文根入口与独立`scripts/build.cmd`、run40900374673双SDK job均成功，旧Q14失败保留为历史。PROGRESS中U04-01～04已同步为冻结门禁通过；真实Playnite、实体输入和物理DPI继续待验，不重复探测旧权限拒绝。

## 2026-10-30 Round5 U09-01补U07-07/08配对

设置历史快照`a76de89f`→`c5b03e57`，任务历史快照`17d883ab`→`0aff7f32`；同一只读离屏探针、SDK8.0.423 Release四次构建和捕获均exit0。8张Light/Dark双主题前后图已视觉检查；设置依赖提示通过视口断言，任务卡UIA HelpText与正文相同，任务时间字段固定。初次1040×700设置截屏裁切/动画未稳定，最终按同一间隔字段锚点复拍并排除初图。详细日志与哈希：`docs/design/reviews/ui-polish-round5-20261027/evidence/U07-07-08/historical-render-pair-20261030/`。阶段`.tmp`清理仅删除该目录（2,708文件/125,652,193字节）；SHA、路径、引用、锁定/进程检查及空间前后见同目录`cleanup.json`。

未改生产源码。U07-07/08仍“代码完成待验收”，真实Playnite/外部UIA/实体输入IME/物理DPI未验；U09-01继续查其它缺图批次，U09-04独立性能复测继续。计数6已满足、71代码完成待验收、2进行中、1远端待验。required-check仍因原403权限边界待具权限维护者执行`gh api repos/Nikilua/GameSaveCenter/branches/main/protection/required_status_checks`。

## 2026-10-30 U09-05冻结门禁通过

5c0c57b06aed27dc46c41ef3d655ec20dafa5ec7 SDK8.0.423；中文包装器完整链exit0、独立scripts/build.cmd exit0。两入口各158 TRX/2020项：1962通过、0失败、58既有skip，skip不计通过；PEXT 45,737,311 bytes，SHA256 `bce032ef9d6c95aa145d0c99a69ee3be16ef7d8dda59e8964db10bc2eb076ee6`，六个包内/安装DLL逐字节相同。Playnite启动PID30324并响应，实际页面未观察。精确SHA的GitHub run40900374673，两项适用job均success，三artifact的head SHA/ID/digest已核。required-check API既有403未重探，仍待有权限维护者查询。soak一次File.Move访问拒绝完整诊断已归档；新门禁通过但旧失败未查明唯一原因。证据：[冻结本地与CI身份](design/reviews/ui-polish-round5-20261027/evidence/U09-final-5c0c57b0/BASELINE.md)。

Computer Use依仓库Skill使用node_repl/@oai/sky，本轮初始化返回kernel assets路径不存在(os error 3)，此前也出现同错；停止自动化。插件可视页面/外部UIA/物理输入DPI未验，相关项继续标代码完成待验收；真实恢复、媒体删除、云写入未执行。required-check接口下一步为有权限维护者执行`gh api repos/Nikilua/GameSaveCenter/branches/main/protection/required_status_checks`。

## 2026-10-29 U09-01补U04-06/08中断与复用对照

两侧历史生产src逐字节核对未改，SDK8.0.423单节点编译退出0（NU1900网络审计警告保留）。真实披露卡双主题：旧版中途禁用仍保留动画时钟，新版立即回到合法展开角度且无时钟；重新启用不重播。主题重应用前后都替换Transform，因此100次开合按主题完成后的新基准测量，两侧Header/Path/Transform身份均稳定，不虚构复用改善。最新20图及三轮CSV、源码与探针身份已归档；真实取消/窗口失活、Playnite及物理输入DPI仍待验，当前生产源码未改，U09-01保持进行中。

## 2026-10-29 U09 Worker soak失败待定因

2c4ad8c3冻结中文根链在Worker原子移动时访问拒绝，退出1：Core157 pass、Worker400 pass/1 fail，未进入Playnite测试、独立build.cmd及新安装。原夹具已清理且异常缺少路径；同DLL同临时目录定向1/1通过，不能宣称根因已修复。只补路径/轮次/属性/HRESULT诊断，原异常继续抛出，未重试或放宽门禁。补诊断后完整Worker400 pass/1动态Named Pipe受限skip/0 fail，该skip不计通过。生产源码未改；新候选仍需冻结完整链及双SDK CI。当前5已满足、71代码完成待验收、3进行中、1远端待验。

## 2026-10-29 U09渲染帧取样修正候选

392854b3完整根链通过对话框类后，R08首次hover未采到中间值，退出1；局部1445 pass/1 fail/19 skip，独立build.cmd未启动。改用Rendering回调观察实际计算帧，保留原谓词、500/250ms超时及已有fixture时长；finally回收事件/timer，宿主补UIA名称。SDK8类4/4、0 skip，进入/退出/重入2/2/3帧、重置0。本轮未复现旧失败，不宣称已证明唯一根因；生产源码与392/388相同。新候选仍须独立冻结全链及双SDK CI，旧失败不擦除。当前5已满足、71代码完成待验收、3进行中、1远端待验。

## 2026-10-29 U09对话框计时断言修正候选

388c46ea中文根链退出1，失败于R08对话框进入动画的UTC耗时下限；局部1440 pass/1 fail/19 skip（73/155 WPF类），独立build.cmd未启动。原失败缺少实际耗时，未确定唯一根因。只把测试经过时间/1500ms期限改用Stopwatch，保留100ms下限与所有断言/skip，增加1秒资源校验和双时钟诊断；为宿主补UIA名称。最终类3/3、0 skip。生产源码与388相同，不重做已有394图Render QA；新测试候选仍须提交后冻结全链及双SDK CI，不以旧通过或定向通过冒充。当前5已满足、71代码完成待验收、3进行中、1远端待验。

## 2026-10-29 U04页签提示条避让与状态保持候选

U09-01补齐U04-01/04/07原始生产快照的同数据双主题图与实际时间采样，发现提示条覆盖标题；当前e6基线的共同坐标几何断言也准确失败。共享Redesign模板将提示条移入既有左留白，保留旧7×16 DIP测量下限，内部页签也保留至少3 DIP读区间距；禁用0.42透明度改在共同视觉根层生效，保持旧整体变暗而不令提示条全亮。新增状态回归先捕获初版透明度偏差，再修正。最终聚焦2/2、完整R23类12/12、0 skip；源码校验通过，生产26 XAML静态0 error，最新Render QA394图/0 PROBLEM/退出0。前后样图已复核。本候选仍未提交冻结及跑自身完整门禁，不能以e6通过替代。

此前e6e7f3b9冻结中文根链和独立build.cmd均退出0，各1961 pass/58既有skip；六个安装DLL与PEXT字节一致，Playnite新进程及加载日志已核。run40851428895的SDK8 job123371589585及SDK10 job123371590197均success，三artifact同SHA与digest已归档。两轮重建补测分配约8.88GB，比未优化后快照低29.1%，比历史前快照低20.2%；不代表实体输入/呈现帧，也不替代缺失的U00原始基线。旧Q06间歇失败仍不作唯一根因断言。

新候选提交后必须重新冻结跑中文根链、独立build.cmd与双SDK CI；真实宿主/物理输入DPI及required-check既有403边界保留，不重复权限拒绝。当前5已满足、71代码完成待验收、3进行中、1远端待验；U09-01其它批次配对、U09-04实际宿主性能和U09-05新源门禁仍未结项。已删除470张本阶段旧PNG，保留当前394图、有效配对、全部TRX/日志及未知文件，哈希/字节/空间清单已归档。

## 2026-10-29 U09主题资源发布优化候选

性能拆分确认主题重应用是主成本（前10.572GB、后11.754GB）；新增DynamicResource回归旧代码4/4失败，证实每次2～3次重复通知。生产管线改为无宿主字典归并后逐键发布最终值；修复首版漏空值导致的高对比阴影回归，七个可空效果键显式保留。最终五类150 pass/0 fail，39既有撤销架构skip；源码与WPF静态通过（0 error），补建真实Worker后render-qa退出0、394图、0 PROBLEM。缺构建身份/缺Worker和首版高对比失败均归档，没有改断言或门禁。此为候选，尚未性能复测或冻结全链/双SDK CI；U09-04/05保持进行中，Q06间歇失败不宣称已修复。当前5已满足、71代码完成待验收、3进行中、1远端待验。

## 2026-10-29 U09性能重建补测发现分配回退

固定Fake时钟的历史0447237a→acebe07d生产快照，双主题七页1040×700 DIP、70周期297操作、30秒settle，前/后/后/前四轮及一对逐页诊断均退出0。后快照活动期托管分配约12.52GB，前约11.12GB，稳定增加约12.58%；七页都增加，任务页增量最大。U09-04仍进行中，下一步拆分主题资源重应用与布局成本；不能把Rendering回调间隔当物理呈现帧、把重建数据充当原始U00或把退出0充当性能通过。当前生产源码未改。Q06三次定向诊断通过但未复现旧失败，U09-05仍进行中；不追绿重跑整链。当前5已满足、71代码完成待验收、3进行中、1远端待验。

## 2026-10-29 Q06按压恢复待诊断

2d248548中文根链退出1：已通过媒体滚动类，但第30类Q06按钮五态的按压恢复断言失败；部分1321项为1302 pass/1 fail/18 skip，独立build.cmd未启动。失败TRX和根诊断已归档。仅给原断言补状态、缩放、覆盖层、焦点、窗口激活信息，所有谓词不变；一次有明确目的的定向复现通过，但未复现原失败，不能视为修复或完整链通过。下一步区分合成Space、原生捕获与焦点干扰，不无依据重跑整链。U09-05仍进行中，源码/完整链/CI门禁均不以旧通过替代。

## 2026-10-29 U09-02/03媒体STA清理候选

f1eb8f8f在C盘真实中文根链退出1：MediaInboxScrollBehaviorTests的WPF TextStore窗口移动回调跨STA访问导致宿主崩溃。该类没有发布用例结果，Sequence标记outputScale1.25未完成；已完成部分1227 pass/18 skip不能代表完整通过，独立build.cmd未启动。诊断及Sequence已用短路径归档。

新增保留IME启用的真实TextBox生命周期回归，旧夹具因Dispatcher未关闭准确失败。仅在共享RunSta finally中于所有者线程InvokeShutdown，清理异常亦返回失败，未关闭IME或改滚动/锚点/虚拟化断言、三种输出缩放或skip。按正式隔离配置连续三轮7/7，共21/21、0 skip。缺失清理已被直接证明，旧崩溃唯一因果不作过度归因；新候选仍须中文根链、独立build.cmd及双SDK CI，U09-05继续进行中。

## 2026-10-29 U09归档路径兼容修正

隔离工作树首次检出因两批归档路径过长失败：长WPF类名在目录及TRX文件名重复。已改为每个run内trx/短编号.trx，清单保留原路径、原始SHA、旧副本SHA及新副本SHA；逐份校验测试名称/结果相同，文本仅归一换行及行尾空白。未修改Git全局配置、源码、workflow或SDK。首次检出失败不记构建通过；下一候选仍需完整链与双SDK CI。旧清理权限拒绝未重试，旧构建发现测试数据库后保留未删。

## 2026-10-29 U04-02/03采样截止修正候选

acebe07d中文根链SDK8.0.423退出0，157份TRX为1955 pass/58既有skip，六个安装DLL与PEXT逐字节相同；新宿主进程68964及14:07:12日志确认加载GameSaveCenter0.6.73，但未验真实页面或运行时模块SHA。独立build.cmd在第75类R08 hover重新进入未采到中间帧失败（局部1463项：1443 pass/1 fail/19 skip），完整交付门禁未通过；原始诊断归档，未追绿重跑旧链。

新增有限Render队列复现：旧1ms采样截止等到40次Render全部结束才返回，准确失败。仅将测试采样截止计时器改为Send优先级，保留生产时长、所有原断言、超时和skip。三轮直接运行12/12断言通过，但额外Test AppDomain有既有COM卸载异常，日志保留、不记为无异常门禁；按仓库正式DisableAppDomain=true复核4/4、0 skip且无该异常。此复现证明采样器可被饿死，旧hover失败未记录迟到耗时，不宣称回溯了唯一根因。

生产资源未改。新候选提交后须重新完整构建安装链、独立build.cmd和双SDK CI；D盘空间不足时以同SHA的C盘隔离工作树执行，不降低空间预算或替换SDK，不重试旧权限拒绝。当前5项已满足、71项代码完成待验收、3项进行中、1项远端待验；U09-05重新进行中，U09-01其它配对及U09-04重建补测继续。required-check名单仍按既有403远端待验，不复探。

## 2026-10-29 U03-04禁用原生文字修正候选

清理说明：当前保留SDK位于 .tmp/round5-u09-01-03/dotnet-sdk8；已删除逐文件SHA相同的旧SDK副本、四份已由cd062531构建1a593ccc替代的Round5输出及四份过期渲染副本。旧文字中的当前输出仅代表当时状态，现以本条和清理清单为准。原始失败诊断、最新包/构建与当前审计继续保留；D盘由约2.32GB恢复至4.33GB，未降低门禁。

历史同状态对照发现共享TextBox只改变PART_ContentHost附加Foreground，原生编辑文字仍读取控件Foreground；新增实际属性断言在修改前准确失败（预期#FF9AA4B5、实际#FFF2F4F8）。共享模板改为设置TextBox本身Foreground，沿原TemplateBinding传给内容宿主；补重新启用恢复主文字色断言，错误描边/HelpText和尺寸语义保留。

SDK8.0.423 Release定向8/8、0 skip；首次扩展运行因未传构建身份导致6个源码测试被门禁拦截，补真实HEAD元数据后通过，失败TRX保留。双主题同状态图片已检查；源码校验、XAML26/26、WPF静态42文件/0 errors（既有26 warning/179 info）及完整Render QA394 PNG/0 PROBLEM/exit0通过。当前为源码候选；提交冻结后还须本候选中文根入口完整链、独立build.cmd及双SDK CI，不能沿用cd062531通过结果。真实Playnite、实体输入/IME/UIA及物理DPI继续待验。

## 2026-10-29 U09-01补U03-04/05输入状态对照

重建f59fe4c8→d1fc1308（实际父88e1e8f3与f59生产src树相同），Fake固定UTC且源码相同，src逐文件与ZIP核对未改。SDK8.0.423 Release Worker/Harness及探针重编译均0警告0错误，两侧原RunThemeQa补充矩阵0 problems/exit0；双主题六种输入组合尺寸均480×42，After错误HelpText可读，输入探针两版均exit0。v1说明文字资源键错误导致标签不可见，v2已修正探针并保留首轮诊断；两侧双主题状态图及任务/媒体搜索页图已保存。

视觉复核发现禁用态原生文字仍接近启用态主文字色；现有“PART_ContentHost附加Foreground”断言不能证明原生编辑文字实际前景色。本批只补历史证据，不将这一点记为验收通过，下一批核查当前共享TextBox。未改当前生产源码；真实Playnite、实体输入/IME/UIA及物理DPI仍待验，U09-01保持进行中。

## 2026-10-29 U09-01补U02-05/06圆角与线宽对照

以已归档504562a7为前图（与实际父提交3f710530的src树相同），重建417bed51圆角/裁切与f59fe4c8线宽令牌两侧，分别保存两个变化边界。Fake源码无差异，时钟固定为2026-10-28T09:00:00Z；ZIP注释/哈希及src逐文件核对证明生产源码未改。两侧SDK8.0.423 Release Worker/Harness编译均0警告0错误，原RunThemeQa补充矩阵和四次双主题finesseprobe均exit0，矩阵0 problems。共享控件双主题图已视觉检查；线宽令牌收敛允许终态外观相同，不虚构视觉差异。

本批只补历史静态证据，不改当前生产资源，不冒充完整Render QA、安装链或物理DPI验收。U02-07/08原批只有专项复核、无生产资源变化，继续引用其原行为证据。U09-01仍进行中，真实Playnite、实体输入/IME/UIA、U00性能原始基线及required-check权限边界保留。

## 2026-10-29 U09-01补U02-01～04主题/状态对照

原始813adb09→504562a7源码快照，Fake时间固定2026-10-28T09:00:00Z；实际父提交4448b718与813的src树完全相同。ZIP注释/哈希及src逐文件核对证明生产源码未改。两侧SDK8.0.423 Release编译0警告0错误，调用原RunThemeQa均exit0/0 problems，After双主题finesseprobe均exit0。此为补充主题矩阵，不冒充新完整394图Render QA或安装链。

生产ListBox模板/容器样式的受控投影完整展示六状态，两主题共12行均实现；After图标前景色与对应语义资源一致。真实“最近访问”按钮验证卡片Visible、任务卡片Collapsed（实际是卡片切换，不是浮层）；两侧同数据卡片图展示普通图标由强调色改为次级文字色，命令为无业务副作用的夹具。初轮整页夹具未填充无关摘要，因此最终只捕获实际卡片，初轮状态CSV作为方法诊断保留。六状态和最近访问双主题均已视觉检查。

历史“今日工作台”只存在原始源码对照，当前生产架构未回退。当前生产源码未改，物理DPI、高对比实机、Playnite、实体输入/IME/UIA及真实恢复/媒体删除/云端写入未验；不据此宣称性能验收。U09-01其它视觉批次仍缺配对，保持进行中。

## 2026-10-29 U09-01补U01四项历史对照

重建0447237a→7e61bba3→813adb09三个源码快照，分别补U01-01/02标题/混排及U01-05/06禁用文字/图标批次。Fake时间同为2026-10-28T09:00:00Z，生产wall-clock未改；src逐文件与原始ZIP核对未改。三侧SDK8.0.423 Release Worker/Harness编译均0警告0错误，各394 PNG；标题和禁用文字两侧完整Render QA exit0。最早Before因Sidebar rapid-toggle未收敛exit1，失败报告保留，未重跑追绿；它只用于静态前图，不记整体验证通过。

六次原有finesseprobe双主题exit0；Shell标题和控件禁用态样图已视觉检查。42个页面/控件主题引用以内容哈希去重保存，包含存档、任务、媒体、工具、通知及Shell；两组变更边界分开记录。仓库Git报告会读取父仓库，历史身份以ZIP注释/哈希及源码核对证明。本批不改当前生产源码，不新增真实恢复/媒体删除/云写入；实际Playnite、物理DPI、缺失可选字体、实体输入/IME/UIA仍待验。U09-01其它视觉批次对照仍缺，保持进行中。

## 2026-10-29 U09-01补U06-07/08候选表配对

原始3ecacdc0→ac0afe72隔离快照，固定Fake数据UTC为2026-10-28T09:00:00Z；ZIP注释/哈希及src逐文件核对证明生产源码未改。SDK8.0.423 Release两侧编译0警告0错误，补充截图探针exit0。复用历史RenderTabs/SavePng路径，保存1040×700及3840×2160逻辑窗口双主题候选页前后配对；实际内容744×460与3544×1920。两主题窄窗表高310 DIP不变，高窗由560扩展至1664.67 DIP，8条同样本候选。主题、表格、详情和滚动区域已视觉检查。

首两轮原生Window探针虽然尺寸断言通过，但图片有未呈现区域，因此不作为验收图；诊断CSV/示例图保留。复用原始独立Grid捕获后完整呈现，具体原生窗口/DPI根因未证明。本批只补静态候选页对照，不冒充新的完整394图Render QA、大列表性能或真实Playnite/物理4K验证。U06-08行为证据仍按原批次范围引用；U09-01其它批次配对仍缺，继续进行中。

## 2026-10-29 U05-01/02动态时间采样补齐

在原始前后源码隔离快照中加入同一诊断探针，通过生产NavigateTo和详情按钮采样；逐文件核对src/与原始git archive完全一致，未修改生产动画时长。两侧SDK8.0.423 Release编译0警告0错误、探针双主题exit0。CSV分开记录同步action_ms和返回后实际时间；调度目标不等于实际时间，包含布局/截图开销，不用于p95、长帧或累计分配验收。v1/v2方法诊断和首次页面进入数据保留。

After双主题缓存页及详情进/退均采到中间透明度/位移，1600ms时归一并释放时钟；详情退出可见期间关闭命中，随后折叠。首入浅色页面因布局开销未充分采到中间帧，不隐去。已检查缓存页和详情退出指定时点截图。U09-01中的U05-01/02已具有同数据双主题静态配对及动态时间样本，整项仍因其它批次配对缺口进行中；真实Playnite、实体输入、物理DPI仍待验。

## 2026-10-29 U09-01补U05-01/02历史配对

从原始提交48f69413与237e993f重建隔离快照，ZIP注释SHA与文件哈希证明源码身份；仅Fake夹具时钟固定为2026-10-28T09:00:00Z，生产资源未改。两侧SDK8.0.423 Release Worker/Harness编译均0警告0错误，完整Render各394 PNG、0 PROBLEM、exit0。1040×700双主题任务页前后文件SHA相同，已视觉检查；每主题仅存一份图并由两侧引用。历史报告Commit字段沿父目录读取当前仓库，不能作为历史源码身份，详见新证据pair.json。

首次快照渲染因未先编译Worker.exe导致4项SettingsState失败；补齐真实历史Worker编译依赖后通过，未改断言或校验。保留失败报告。该证据只补静态终态配对，不证明页面/详情动画中间状态；U09-01仍进行中，下一步补U05时间采样。历史快照仍在使用，后续归档核对后清理冗余渲染目录；未执行真实恢复/媒体删除/云端写入。

## 2026-10-29 通知来源批次产物清理

核对321份归档SHA全部一致后，仅删除本批`.tmp/round5-u07-05-source-20261029/`下10个明确目录，共323,762,007 bytes；路径边界、重解析链接及独占打开检查均通过，D盘前后实测增加330,719,232 bytes。保留标准根构建、根诊断、最新包、SDK及其它任务TRX/TestResults；清单见Round5通知来源证据`final-gates/cleanup.json`。U07-05代码完成待验收，U09-01配对/U09-04基线/U09-06保护名单边界继续保留。

## 2026-10-29 U07-05冻结候选门禁

源码提交 `cd06253158c0e35d43de84e037548a764629749a` 已推送main。SDK8.0.423 Release中文根入口完整构建、测试、发布、打包、安装身份核验及启动调用退出0（run `20261028T235825476Z-d43f8012`）；独立 `scripts/build.cmd` 规范输出树全套退出0。两次各2013项、1955通过、0失败、58个既有skip（57个撤销架构断言、1个opt-in系统指针测试），skip不计通过。

GitHub run [40794111982](https://github.com/Nikilua/GameSaveCenter/actions/runs/40794111982)的baseline job `123186245250` 与SDK10.0.401 job `123186245559`均成功；baseline源码、诊断自测、SDK基线负例、构建测试、Render QA、WPF静态、打包、上传均成功。artifact IDs为`12865861325`（baseline诊断）、`12865448641`（preview包）、`12863324535`（SDK10诊断），digest见本批证据 `final-gates/ci.json`。保护required-check名单此前403，本批未复探，U09-06仍远端待验。

首次受限build.cmd多出10项Named Pipe/Worker环境skip；提权临时输出树一次Q10复选框合成空格事件2项失败。保留失败TRX，未修改断言或skip。规范输出树完整复跑通过，但根因尚未证明，不能将路径认定为已证实原因。根入口完成启动调用，后续进程查询未见Playnite，因此持续运行、插件已加载及真实页面视觉仍待验；外部UIA、实体IME/键盘、物理DPI未验，真实存档恢复/媒体删除/云端写入未执行。

U07-05更新为代码完成待验收；U09-01仍需其它视觉批次同数据双主题配对，U09-04仍缺U00逐帧/累计分配基线。当前计数6项已满足、71项代码完成待验收、2项进行中、1项远端待验。本批临时产物已归档核验并清理，见最新清理记录。

## 2026-10-29 Round5 U07-05 通知来源局部候选

本批工作树已添加 `NotificationRecordDto.Source`、SQLite旧库加列迁移、任务/会话显式来源赋值、通知表标题下来源行和详情来源。旧记录来源为空时显示“来源未记录”，不得从摘要猜来源。标题排序/复制、虚拟化、焦点和滚动语义继续保留。固定 `2026-10-28T09:00:00Z`的浅/深主题1040×700对照及红acted TRX/静态报告位于Round5 `evidence/U07-05-notification-source-20261029/`。

SDK8.0.423 Release定向Worker通知13/13，Playnite通知/UIA 7/7；`validate-source.py`、`check-xaml.ps1` 26文件、WPF静态42 XAML/0 errors、Render QA 394 PNG/0 PROBLEM均通过。当前是未冻结候选，完整根入口/安装身份/启动、独立 `scripts/build.cmd` 和精确SHA GitHub baseline+SDK10 CI尚待执行。离线Playnite聚焦构建曾提示NuGet audit数据源不可达NU1900，不是测试失败；后续全链仍须通过真实仓库入口门禁。

下一步检查本批差异与证据链接，中文提交并冻结源码；然后运行 `GameSaveCenter-一键构建安装运行.cmd`（转交 `GameSaveCenter-Run.cmd`）完整链和独立 `scripts/build.cmd`。两者成功后推送精确源码SHA，读取适用workflow所有job、原始失败日志和artifact身份；branch required-check权限403按用户要求不重复探测，继续标“远端待验”。完成根链/CI后回填本证据与Round5 PROGRESS，并做文档源码/链接检查。真实Playnite宿主、外部UIA、键盘/IME、物理DPI及真实存档恢复、媒体删除、云端写入仍不在本批验证范围。

## 2026-10-28 Round5 U09回归审查接续

当前工作基于生产源码SHA `d4c4357c4e0c256b4fe0248d7efc25ce5badfd18`。U09 Render QA完成：Light/Dark×11窗口DIP尺寸共394 PNG、0 PROBLEM、逻辑DPI 1.00；双主题1040×700存档页参考图及报告哈希见`docs/design/reviews/ui-polish-round5-20261027/evidence/U09-01-03/`。运行时假数据含`DateTime.UtcNow`，U00截图时间与当前样本不同；U09-01仍缺逐批同数据双主题前后证据，不能把当前/基线图当成已配对结果。

键盘/焦点/通知/UIA候选组合SDK8.0.423为16/16、0 skip。R07失败根因是测试`SaveBannerContext`漏了`SaveTabIndex`，页签内容未选中；补属性并断言按钮实际可见、已排列、UIA Invoke后R07 5/5。组合和R07都需在修复提交精确SHA重跑。CI run40660226413的baseline job122721119895、SDK10 job122721119553都失败于该夹具断言；artifact身份见`evidence/U09-01-03/ci-failure.json`。推送修复后检查所有适用job及artifact，并读取任何新失败原始日志。

MoveFocus轨迹和WPF UIA Peer不等于实体键盘、真实IME、外部UIA客户端或Playnite验收。接续先完成测试夹具提交/精确SHA测试/双SDK CI，再补稳定时间样本与U09-04动画采样；U09-05整轮中文入口完整安装启动链、独立`scripts/build.cmd`、U09-07清理和U09-08交付审查仍未开始。不要碰真实存档恢复、媒体删除、云写入；保留旧S/T等待状态且不重复探测权限。

## 2026-10-28 Round5 U08-07/08 局部推进

基线 `9181700f`：通知筛选无结果增加清除搜索/级别/时间并回焦搜索的入口，空态文字复用共享标题与说明样式，保留已读和导航命令。八类页面完成共享资源引用首轮盘点；静态计数不能替代状态和视觉比较。SDK8.0.423 定向 15/15、0 skip；源码/XAML/WPF 静态及双主题 394 图离屏回归通过，基于未提交工作树。真实跳转、键盘/UIA、跨页逐控件及宿主待验，两项仍在进行；见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U08-07-08/BASELINE.md`。新提交 CI 和整轮完整构建安装启动待验。

## 2026-10-28 Round5 U08-05/06 与概览 CI 断言修正

基线 `fd2d1316`：工具进程不可追踪时允许禁用控件显示原因并提供 UIA；维护诊断复制入口说明复制完整摘要。用户规则和命令不变，两项仍在进行，来源/启动、细节展开及短窗宿主待验。前一提交 run `40657403310` 双 SDK 因概览旧眉题断言失败，已按控件名验证新文字并保留其他断言；run/job/artifact 身份和原始诊断见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U08-05-06/ci-failure.json`。SDK8 定向组合 48/48、0 skip，源码/XAML/WPF 静态及双主题 394 图离屏通过，属于未提交工作树；证据见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U08-05-06/BASELINE.md`。修复提交 CI 与整轮完整构建安装启动待验。

## 2026-10-28 Round5 U08-01/02 局部推进

基线 `18481e6d`：概览优先状态眉题由固定“待处理”改为“当前状态”，存档历史摘要增加当前游戏名称和完整身份提示；原命令与恢复前置检查保留。SDK8.0.423 组合 31 通过、1 既有旧架构 skip、0 失败；源码/XAML/WPF 静态和双主题 394 图离屏回归通过，基于未提交工作树。三次夹具绑定失败与修正留存；整页阅读路径、窄窗及真实宿主待验，两项仍进行中。详见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U08-01-02/BASELINE.md`。新提交 CI 及整轮完整构建安装启动待验。

## 2026-10-28 Round5 U08-03/04 局部推进

基线 `c5b03e57`：任务长文本的 UIA HelpText 保留完整内容；修复媒体预览占位文字属性未连接到实际 TextBlock，缺图/损坏/视频等状态不再空白。原固定槽、裁切、异步解码、任务行高和虚拟化保留。SDK8.0.423 定向 6/6、0 skip；源码/XAML/WPF 静态与双主题 394 图离屏渲染通过，基于未提交工作树。运行中行高、媒体选中边界及真实宿主待验，两项仍在进行；证据见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U08-03-04/BASELINE.md`。新提交 CI 和整轮完整构建安装启动待验。

## 2026-10-28 Round5 U07-07/08 局部推进

基线 `a76de89f`：巡检间隔旁新增开关依赖与关闭保留值说明；任务重试提示明确按任务类型和对象提交，并提醒确认上次结果。保留设置错误定位、取消和现有命令。SDK8.0.423 定向 11/11、0 skip；源码/XAML/WPF 静态和双主题 394 图离屏回归通过，均为未提交工作树。其他设置依赖、权限/离线/未知结果分类和真实宿主待验，两项仍在进行；见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U07-07-08/BASELINE.md`。新提交 CI 及整轮完整构建安装启动待验。

## 2026-10-28 Round5 U07-05/06 局部推进

基线 `7c4d0775`：通知详情增加相对时间；Toast 非空摘要或详情可完整查看，焦点在 Toast 内时暂停自动关闭，并给关闭/详情按钮增加 UIA 名称。原四条上限、退出动画、虚拟化表格和业务安全语义保留。SDK8.0.423 定向 5/5、0 skip；源码/XAML/WPF 静态检查与双主题 394 图离屏渲染通过，均为未提交工作树验证。多条覆盖及退出重排、来源契约、真实宿主/物理输入仍待验，两项保持进行中。见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U07-05-06/BASELINE.md`；新提交 CI 和整轮完整入口链未完成。

## 2026-10-28 Round5 U07-03/04 局部推进

基线 `2aba614f`：生产文本编辑器的默认提示改为锚定控件下方，保留显式位置；表格列菜单必要列的禁用原因同时提供鼠标提示及原有 UIA HelpText。两项仍为进行中：屏幕边缘、真实 IME、弹出层宿主和快捷键/图标/子菜单及键盘路径未完成核验。SDK8.0.423 Release 5/5、0 skip，源码/XAML/WPF 静态检查和双主题 394 图离屏渲染通过；工作树渲染不是精确提交证据。前后、结果和清理边界见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U07-03-04/BASELINE.md`。最终完整入口构建安装启动及双 SDK CI 仍待验。

## 2026-10-28 Round5 U04-06/08 最新交接

当前 `main` 包含并已推送 `c5c86558b6232995438657c00810aeb327ed9ba5`（`修复披露卡动画中断状态`）。共享DisclosureCard在展开动画中途禁用时移除Storyboards并按当前IsExpanded/Toggle绑定恢复终态；重新启用不回放旧动画。100次开合期间Header、Chevron Path及RotateTransform身份稳定；Reduced Motion清除最终时钟。Q14测试夹具通知属性更新，修复父提交CI失败。

SDK8.0.423精确提交聚焦13/13、0 skip；source validation、XAML26/26、WPF静态37 XAML/0 errors及Render QA 394 PNG/0 PROBLEM通过。证据见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U04-06-08/BASELINE.md`。源码run `40583173450` baseline job `122467678548`和SDK10 job `122467678982`仍在编译测试；父run `40578426793`失败于Q14夹具，run/job/artifact原始诊断保留在 `evidence/U03-08-U04-01-02/ci-runs.json`。required-checks API此前403；由有权限的GitHub API/UI确认完整required checks和workflow适用性，不能声称远端已绿。

下一批去重推进U05-01/02，保持Demo-first、既有页面业务/焦点契约；真实窗口失活、CanExecute取消、Playnite宿主/UIA和系统Reduced Motion仍待验。旧S/T宿主/权限状态保持原样，不重复试探。中文根入口全链与独立 `scripts/build.cmd`只在最终候选执行；真实存档恢复、媒体删除和云端写入不执行。本批精确PowerShell清理命令被执行策略拒绝，未换其它命令，见 `evidence/U04-06-08/cleanup.json`。

## 2026-10-28 Round5 U02最新交接

当前main已包含并推送 `504562a7f0dad88454dde57b290b7862f91c93e6`（`校准概览任务语义状态色`）。U02-01～04本地SDK8定向15/15、0 skip；source validation、XAML、WPF静态审查和提交身份Render QA通过。U02-01/02是核验既有Light/Dark自适应表面层次后去重，不改已有达标表面值；U02-03/04修正概览普通强调色及任务状态图标/颜色不一致。

远端run `40541712897`（SHA `504562a7`）与文档run `40543778584`（SHA `0f21ac7b`）的基线job及SDK10.0.401 job均失败于Q06禁用按钮测试旧opacity 0.72预期，与U01-05生产控件opacity 1及语义Brush不符。两次run原始日志、测试统计和artifact ID/SHA-256分别见`docs/design/reviews/ui-polish-round5-20261027/evidence/U02-01-04/ci-run-40541712897.json`和`ci-run-40543778584.json`。修复提交`bf7540e29a1852552784f4d2ad62c5dcd707cc60`已推送；SDK8.0.423精确SHA Release定向16/16、0 skip，source validation通过。新run `40545849867`基线job `122336135430`及SDK10 job `122336135080`仍运行。required checks endpoint 403，继续标远端待验；由有权限的GitHub Actions API/页面核对修复SHA全部jobs、artifacts和required checks。下一批可推进U02-05～08，不要等待旧S/T宿主权限阻塞；不要重复试探被拒权限。

整轮根链仍未运行：确认仓库中文入口和英文入口映射，中文根入口运行完整build/test/publish/package/install身份/启动，另按职责运行`scripts/build.cmd`。每批中文commit并push；纯文档只做源码/链接检查。保持未跟踪Round3 TRX/TestResults和U01证据不变，不清理未知文件。

## 2026-10-27 Round5 最新CI与测试夹具修正

20be8073对应run 40462741496的SDK基线job 122050912738与SDK10 job 122050913048均在媒体收件箱宽屏测试失败。runner实际视口1014 DIP低于生产宽屏门槛1334，旧夹具只请求1400 DIP窗口，未约束内容视口。现在固定测试布局1360 DIP并检查门槛，SDK8.0.423该类6/6通过；等待新提交的完整精确CI。Core/Worker两组均通过；本run后续render QA、静态审查、打包未运行。Artifact和日志身份见docs/design/reviews/ui-polish-round5-20261027/evidence/U00-02-03/ci-run-40462741496.json。

## 2026-10-27 Round5 U00-01 基线盘点

第五轮的 U00-01 已完成离屏双主题/双窗口尺寸基线与80项去重，记录见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U00-01/BASELINE.md`。Render QA 使用 SDK 8.0.423，报告零 PROBLEM；仓库没有当前 Demo 源文件，因此本轮以实际生产 Themes/Views 为比较对象。`ac18a918` 和 `3b97af01` 两次CI失败已记录。U00-02/U00-03源码提交 `58872f2c` 的run `40461606378`两job最终均因`SaveCenterUsesTheRestoredBackupPolicySections`期待旧内容标题而失败，source测试门禁阻断后续WPF隔离/渲染/静态审查/打包。现将断言改为同时验证页签`Header="历史版本"`及内容`Text="存档清单"`，SDK8定向1/1通过，等待新提交CI。快照见 `evidence/U00-02-03/ci-run-40461606378.json`。之前媒体比较宽度断言已改为固定640/500 DIP并保留双分支验证。临时输出 `.tmp/ui-polish-round5-u00-01` 的原始 `Remove-Item` 被执行策略拒绝；2026-11-09复查该路径当前不存在，本次未删除且不认领释放量，历史记录见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U00-01/cleanup.json`。

## 2026-10-27 新授权：第五轮 UI 与动画精修 80 项

用户明确要求新增界面与动画优化任务，现新增[80项计划与实施提示词](design/UI_POLISH_ROUND5_80_TASKS_2026-10-27.md)及[逐项账本](design/reviews/ui-polish-round5-20261027/PROGRESS.md)。U00-01为READY，其余PROPOSED，按依赖每批2～4项；先共享排版/主题/控件与示范页，再连续动效和跨页精修。该授权替代旧“没有独立新实现/不新增计划”的排期结论；旧S/T权限、真实宿主和物理输入待验状态仍保留，不能由新计划自动结项。

提示词明确标准中文一键入口转英文根入口的完整构建/测试/发布/打包/安装身份/启动验收，以及scripts/build.cmd职责、GitHub精确提交所有适用job（含SDK基线与SDK10）通过、每阶段安全清理自有无用产物。无远端权限不得称CI成功；不改保护/跳过测试求绿。本次仅新增本地文档，未重跑全链或查询远端CI；产品全链事实仍以90bf0405证据为准。按源码结构、80项计数、链接与diff校验交付，不创建新对话，不清理用户旧TRX/TestResults。

## 2026-10-25 T03-05 53ee9381当前宿主回退前基线

当前Playnite PID 50020的`extensions.log`在17:42:05+08:00记录插件加载自实际扩展目录；安装目录中的插件DLL ProductVersion为完整`53ee9381`身份、SHA与53ee9381安装/包记录相符。Worker PID 50908运行同扩展目录下的Worker EXE，进程EXE与Worker DLL的ProductVersion也带完整源码身份，Worker DLL SHA匹配安装报告。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T03-05/host-53ee9381.json`。这是当前包回退前基线；未读取或修改用户设置。旧包隔离加载及设置往返/迁移仍待验。

## 2026-10-25 T03-05 53ee9381候选兼容性审查

当前产品全链身份为 `53ee9381d23772a60ebaf7ff16aeb81d6584d28a`，build/install run `20261025T091123674Z-d1fdc06a` / `20261025T091121578Z-c93b09da`，当前PEXT SHA-256 `1C777A613BE72D87B232D8216329AAC753BF3F5DF41516DD90EBB0A682033C48`。与旧包源提交 `02119729651ae687f2f1e5316ba4e48a3da69045` 的产品代码差异只有8个Playnite界面/视口文件；Settings、Contracts、Core、Worker、数据库迁移代码没有变化。这是源码兼容性证据，不代表旧包已在隔离Playnite加载或设置迁移已实测；完整差异和包身份见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T03-05/source-compat-53ee9381.json`。

T03-05的生产文件事务回放仍绑定23cf1c6e。检查时正常Playnite PID 50020及Worker PID 50908活动，未尝试第二实例、旧包安装或修改用户配置。下一步需在不与正常Playnite冲突的隔离配置中加载旧包、升级至53ee9381并核对设置往返；真实存档不参与测试。

## 2026-10-25 R08候选待完整链

当前提交`7525f8c9`的默认根入口run `20261025T084235278Z-4336836a`在第74/146个WPF类R08失败（1437项1418通过/18跳过/1失败），Q06通过。保留`artifacts/build-diagnostics/20261025T084235278Z-4336836a`；未进入发布/打包/安装，Playnite/Worker仍是原进程。修复候选令R08按压态到ScaleX<=0.99后才采样释放，并改为不可命中测试窗口中的WPF只读`IsMouseOverPropertyKey`探针，隔离全局MouseDevice。候选SDK8.0.423 Release方案构建0/0；R08类5次各3/3。证据`docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/r08-dpkey-20261025/README.md`。当前只提交本轮源/文档/证据，不包括用户TRX/TestResults；随后工作树冻结运行`cmd.exe /d /c "GameSaveCenter-Run.cmd < nul"`。若完整链成功再分开更新验收记录并中文提交/推送。外机stash及冲突内容不动，等待最终提交再安全快进验证。

## 2026-10-25 Q06 夹具候选待完整链

当前根入口HEAD `2caafef1` Q06失败，失败诊断 `artifacts/build-diagnostics/20261025T081807812Z-6979bbcf`保留。Q06测试候选已改为对不可命中测试的视觉夹具设置`UIElement.IsMouseOverPropertyKey`，不再借全局MouseDevice；SDK8.0.423 Release方案编译0警告/0错误，隔离类五轮5/5。双主题HoverOverlay均到1.0；完整证据在`docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/q06-dpkey-20261025/README.md`。此状态不是物理鼠标输入验收。下步：只提交本轮源、文档、证据（不暂存已有用户TRX/TestResults），推送中文提交；随后工作树冻结，执行`cmd.exe /d /c "GameSaveCenter-Run.cmd < nul"`完整链。若完整链成功，再单独更新验收记录并提交。外机冲突与本地stash必须保留，待最终修复提交后再按安全快进流程验证，不要pop stash。

## 2026-10-25 T03-05 当前包回退事务复验

旧包02119729651ae687f2f1e5316ba4e48a3da69045与23cf1c6e标准成功链当前包已在仓库`.tmp`完成生产原子安装回放：239个文件树逐项SHA匹配；注入当前包提升失败后旧包恢复完整，当前包重试通过，六程序集身份/SHA一致。Playnite PID 47380、Worker PID 50376前后保持原进程；没有启动、关闭或操作它们。自有临时目录和脚本已清理。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T03-05/rollback-replay-23cf1c6e.json`。T03-05仍需隔离Playnite配置下的旧包插件加载、设置兼容/迁移；该步骤未做，真实配置/存档未触碰。

## 2026-10-25 23cf1c6e标准完整链成功

外机Q06输入重置修复提交 `23cf1c6e136d9c1551ad1aad5179249ccad9b14d` 的默认 `GameSaveCenter-Run.cmd` 完整退出0，build run `20261025T071958125Z-8a088839`、install run `20261025T071955792Z-606d204b`。SDK8.0.423、Release0警告/0错误，1968项1911通过/57撤销Today架构的既有skip/0失败，149TRX一致、146WPF类全部结束。Q06双主题强制输入重置通过；发布、ZIP/PEXT、安装六程序集独立SHA/完整身份及Playnite/Worker新进程启动通过。未核验本次进程内插件实际加载路径。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/standard-23cf1c6e/README.md`。

两批共清理15个本轮自有输出目录、5600文件、1310756993逻辑字节；最新构建/包、所有原失败与成功诊断和用户Round3 TRX/TestResults保留。归档文本按LF规范化后重算SHA。T00-01本机标准链已验收；32项整体未完成，外机完整重跑及真实宿主/物理输入/权限边界继续保留。外机新日志未附HEAD；保留原stash，拉取含23cf1c6e的main后运行 `cmd.exe /d /c "GameSaveCenter-Run.cmd < nul"`，不要提前stash pop。

## 2026-10-25 标准完整链成功后收到外机Q06输入重置证据

576b689b默认根入口完整退出0：构建run `20261025T063456418Z-21cff7b5`、安装run `20261025T063454422Z-7a7fb984`，SDK8.0.423 Release0/0，1968项1911通过/57既有skip/0失败、149TRX一致、146WPF类；发布、ZIP/PEXT、六程序集独立SHA/完整身份校验、安装及Playnite/Worker新进程启动均成功，未核验进程内实际加载路径。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/standard-576b689b/README.md`。已归档后清理11个本轮自有输出目录，3788文件860738000逻辑字节，D空闲10168287232→11038715904；当前成功包/构建、所有原失败诊断及用户TRX/TestResults保留。证据文本统一LF并重算本轮SHA清单，避免Git换行转换使归档哈希不一致。

随后用户新日志run `20261025T040600037Z-ec604b91`（未附HEAD）在第29/145类Q06 Light hover报mouseOver=False、opacity0，证明固定等待不能保持合成输入。当前Q06夹具以有界条件循环保持合成hover，并在每个主题注入一次Dispatcher重置来覆盖该失败；生产样式和原阈值断言不变。Release0/0、五轮5/5，十个hover报告均mouseOver=True且原阈值通过；源码校验通过。新候选默认根入口仍须复跑，不能沿用576b成功替代。新证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/q06-input-resync-20261025/README.md`。外机stash继续保留。

## 2026-10-25 Tooltip指针测试驱动时序修正

118ce65c默认根入口run `20261025T061639270Z-46bad3c2` Release0/0、Core157/157、Worker400/400，Compact及Q06通过；第55/146类Tooltip快速掠过用例出现一次意外打开事件，未发布安装。测试驱动将短停留计时器从Background改为Send，避免布局/自动化积压延长80ms停留；指针进入检查同时确认Mouse.DirectlyOver等于目标点InputHitTest，避免父容器IsMouseOver误判离开子按钮。产品350ms延迟、快速掠过0打开、停留1打开及全部断言保留。SDK8.0.423 Release0/0，同桌面上下文真实指针五轮15/15通过、0跳过；源码校验见本轮。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/tooltip-driver-priority-20261025/README.md`。新候选标准完整链待跑。

## 2026-10-25 测试窗口UIA名称统一初始化

c7640d1f标准根入口run `20261025T060407085Z-304dd11f` 在第8/145类Compact再次发生WindowAutomationPeer原生标题读取参数错误；Release0/0、Core157/157、Worker400/400，1193项1174通过/18跳过/1失败，未发布安装。跨类重复证据确认需统一处理测试窗口：测试程序集Loaded时仅为未显式命名的Window提供标题或稳定测试名称，保留标准WindowAutomationPeer。新增真实窗口关闭后Peer.GetName生命周期测试，包含空标题、标题和显式名称。按标准逐类隔离方式六类三轮18进程共78/78通过；曾合并六类的非标准进程因Application跨STA所有权失败，不计通过并保留。SDK8.0.423 Release0/0、源码校验通过。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/window-automation-lifecycle-20261025/README.md`。新候选须重新默认根入口完整验证。

## 2026-10-25 R06详情窗口自动化时序修正

0832aca8默认根入口run `20261025T054600655Z-8ab0ccc5` 编译0/0、Core157/157、Worker400/400、Q06通过；第59/145类R06在布局中由WindowAutomationPeer读取旧HWND标题触发Win32参数错误，1395项1376通过/18跳过/1失败，未发布安装。窗口明确UIA名称并在Close后排空ApplicationIdle；保留UIA及全部布局断言。SDK8.0.423 Release0/0，R06五轮25/25通过，源码校验通过。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/r06-window-automation-20261025/README.md`。新修复提交须立即默认根入口完整复跑，跟踪文件冻结。

## 2026-10-25 标准根入口R08合成悬停复核

`8e517cb4` 默认根入口run `20261025T052254336Z-9c3bdb7b` 的Release编译0警告/0错误、Core157/157、Worker400/400，Q06已通过；第74/145个WPF类R08因hover动画采样始终0而失败，累计1437项1418通过/18跳过/1失败，未发布安装。夹具现在采样前保持所请求的合成IsMouseOver状态，避免Dispatcher真实指针同步替换输入；生产资源和所有动画断言保留。隔离Release0/0，R08五轮15/15通过；新提交默认根入口完整链待立即复跑。失败及定向证据见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/r08-input-state-20261025/README.md`。标准安装器的正常关闭及重启Playnite流程属于用户已授权的完整链验收范围，不能仅以已有Playnite进程为由永久停止验收。

## 2026-10-25 外机Q06失败后的测试时序补丁

外机在保留 stash 并快进到 `d6a401af` 后运行 `GameSaveCenter-Run.cmd`：SDK8.0.423 Release编译0警告/0错误；第29/145个WPF类Q06测试失败，Dark合成hover `IsMouseOver=true` 但 `hoverOverlay=0`。失败run `20261025T022508878Z-409c39f7`，1299项1280通过/18跳过/1失败，未打包、安装或启动。该问题和先前 `GamePickerViewModel.cs` stash冲突引起的CS8300不同。

修复已提交为 `ccfe4cbf546c0688f171ad5a24d35cc2d4308921`。当前测试夹具在布局后重新合成hover后，将Dispatcher推进180 ms再读取120 ms动画属性；生产资源与断言未变。SDK8.0.423定向Q06三次3/3，完整隔离构建/测试0警告/0错误、1967项1899通过/68跳过/0失败、145/145 WPF类完成。证据及脱敏TRX/截图见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/q06-hover-dispatcher-20261025/README.md`。

本机Playnite Desktop与Worker仍在运行，因此没有执行默认入口的包/安装/启动阶段。当前T00-01代码完成待验收。推送修复提交后，外机执行：

```powershell
git status --short --branch
git pull --ff-only origin main
git rev-parse --short HEAD
cmd.exe /d /c "GameSaveCenter-Run.cmd < nul"
```

stash继续保留；完整根入口退出0并确认安装/启动结果前，不要`stash pop`、reset或覆盖本机个人改动。回传run ID、完整摘要及最终退出码，以确认新候选是否通过标准链。

## 2026-10-25 d0e11929 标准完整链通过；外机快进待验证

`d0e1192935e7e161a1592d86eccbba3995419146` 默认 `GameSaveCenter-Run.cmd` 全链退出0；构建run `20261024T180031697Z-d82ddccb`、安装run `20261024T180029755Z-13c00e79`。SDK8.0.423、Release0/0，Core157/157、Worker400/400、总测试1967项1910通过/57既有skip/0失败、148份TRX计数一致、145个WPF类结束；发布、ZIP/PEXT、安装和Playnite启动均成功。六个安装目录程序集身份和SHA已复核；本次未检查进程内插件加载路径。[完整证据](design/reviews/build-ui-reliability-20261022/evidence/T00-01/standard-d0e11929/README.md)。诊断摘要因已有未跟踪用户TRX/TestResults记录 `workingTreeClean=false`；跟踪文件干净，用户文件未暂存或清理。

外机当前HEAD `ea926c5e`、`main...origin/main [behind 2]`，其本地未提交改动含未解决的 `GamePickerViewModel.cs` stash冲突标记；这是CS8300直接原因。等本轮推送完成后，外机先 `git stash push --include-untracked -m "保存本地GamePicker改动"`，确认 `git status --short --branch` 干净，再 `git pull --ff-only origin main` 并运行 `cmd.exe /d /c "GameSaveCenter-Run.cmd < nul"`。保留stash，完整主线链成功后再检查完整diff并恢复需要的个人功能；不要reset、覆盖或提前pop。外机快进后的完整结果尚未取得。

## 2026-10-25 外机本地stash冲突确认与Q14复测

用户外机命令输出显示PowerShell 7.6.7、`main...origin/main [behind 2]`，并有多份改动文件和未跟踪证据。其 `GamePickerViewModel.cs` diff 明确含 `<<<<<<< Updated upstream`、`=======`、`>>>>>>> Stashed changes`，直接触发CS8300；当前输入的完整diff命令粘连了两次，但展示出来的冲突片段已足以确认该文件未解决冲突。保留这些本地源码、文档、测试及未跟踪文件，不要reset、checkout覆盖或清理。

外机安全步骤仍是先执行 `git stash push --include-untracked -m "保存本地GamePicker改动"`，确认 `git status --short --branch` 干净后再 `git pull --ff-only origin main`，并从快进后的HEAD运行 `cmd.exe /d /c "GameSaveCenter-Run.cmd < nul"`。stash先保留；只有完整链成功并另行检查stash完整diff后，才恢复个人改动。R09日志的Expected2/Actual1是独立测试失败，且缺少外机HEAD/DLL身份，不能与本机当前源码2/2结果等同。

本机 `100429d0` 默认根入口run `20261024T173618477Z-d107dea1` 在Q14第35类失败（Win32标题读取参数错误，1308项1289通过/18跳过/1失败）。Q14在每个合成窗口关闭后增加dispatcher `ApplicationIdle` 排空；使用SDK8.0.423及该候选提交身份重编后，六次独立定向运行6/6。失败根链和定向TRX见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/q14-automation-drain-20261025/README.md`。修正后的默认根入口完整链现已在 `d0e11929` 通过；外机快进后的根链仍待验证。

## 2026-10-25 T00-03 SDK 恢复矩阵更新

`Test-SdkBootstrapRecovery.ps1` 增加截断安装脚本解析失败及安装器假报成功、实际只观察到SDK9.0.302的负例。PowerShell Core7.6.2和WindowsPowerShell5.1.22000.2538各4/4、退出0；失败后进程环境恢复，bootstrap临时文件清理，后续重试精确验证8.0.423。JSON结果统一UTF-8，证据和测试脚本身份见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-03/recovery-20261025-verified/README.md`。这些是隔离故障注入，不是实际网络或真实SDK归档损坏测试。T00-03控制流验收完成，后续 `d0e11929` 默认标准根入口全链已通过。外机最新失败仍来自 `GamePickerViewModel.cs` 未解决stash冲突标记；用户尚未提供快进后的构建结果。

## 2026-10-25 最新标准全链成功；外机冲突恢复步骤

最新代码提交 `fbd8a8828b2fac8e19dc1ef714b9bbd97ccbff85` 的默认根入口完整链成功：构建run `20261024T154742005Z-e15429e1`、安装run `20261024T154739936Z-bc3e83dc`；SDK8.0.423、Release0/0、1967项1910通过/57既有skip/0失败、148TRX一致、145个WPF隔离类结束，发布/ZIP/PEXT/安装/Playnite启动完成。T03-01成功证据适用范围已满足；最近定向验证和未验边界见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T03-01/README.md`。标准链详细证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T01-08/standard-fbd8a882/README.md`。安装报告仅证实磁盘程序集身份，未检查进程内加载路径。

用户另一台电脑报告HEAD `ea926c5e` 并存在本地修改/未跟踪文件；`GamePickerViewModel.cs` 包含 `Updated upstream` / `Stashed changes` 冲突标记，导致CS8300。保留全部本地改动，先 `git stash push --include-untracked`，确认 `git status --short --branch` 干净，再 `git pull --ff-only origin main` 并运行 `GameSaveCenter-Run.cmd`。不要reset/覆盖，不要在确认新main构建成功前pop stash。外机同步后的结果待用户反馈；真实桌面Ctrl+C也仍待验，T01-08维持实施中。

## 2026-10-24 f577fd19 标准全链成功；T01-01产物身份验收

默认 `GameSaveCenter-Run.cmd` 在 `f577fd192709d5a312c7bc72fd92249b6b5e31ab` 完整退出0，build run `20261024T135653993Z-90e04544`、install run `20261024T135651674Z-ade787f3`；SDK8.0.423、Release 0 warning/0 error、1967项1910通过/57同名既有skip/0失败、148 TRX一致、145 WPF隔离类。Worker发布、ZIP/PEXT、安装六程序集身份/SHA及Playnite启动完成。证据 `design/reviews/build-ui-reliability-20261022/evidence/T00-01/standard-f577fd19/README.md`；T00-01、T00-08、T01-01已验收。57项均为已撤销“今日工作台 UI 架构”断言的同一skip reason；未据此次运行宣称真实页面或进程内加载路径通过。

T01-01已补齐：诊断summary明确失败stage；安装attempt含Run ID、Attempt ID、owner PID/启动时刻和 staging/backup artifact的Created/Exists/Active/Retention。双PowerShell受控失败/重试和安装3/3通过；默认根入口同提交全链安装记录也核实成功，暂存与备份目录事务后不存在。详见 `design/reviews/build-ui-reliability-20261022/evidence/T01-01/artifact-manifest-f577fd19/README.md`。

T01-02只读清理预览在`f577fd19`源码身份下以PowerShell Core7.6.2和Windows PowerShell5.1.22000.2538各9/9通过；所有输出均`CanDelete=false`，候选仍需人工检查引用与占用，没有自动删除器。证据 `design/reviews/build-ui-reliability-20261022/evidence/T01-02/README.md`。

T01-06现已验收：诊断归档/保留双宿主复验通过；归档完整性、缺件/篡改/源变化/路径越界拒绝、归档后受控原件清理与再次校验均通过。真实303文件归档SHA匹配、源原件仍留存；当前`f577fd19`标准完整链退出0。通用自动删除仍未启用。证据 `design/reviews/build-ui-reliability-20261022/evidence/T01-06/README.md`。

T01-07包/截图审计与去重进度：双宿主包保留和重复预览通过，当前ZIP/PEXT同hash但两种格式均保留；两个旧构建目录已在确认归属、无引用和无占用后清理，原始诊断仍在。历史截图虽有237组hash重复，所有权不明，保留不删；详细索引和边界见 `design/reviews/build-ui-reliability-20261022/evidence/T01-07/README.md`。

另一台个人电脑提供状态：`main` at `ea926c5e`、`behind 2`，多个文档/源码/测试修改及未跟踪证据。`GamePickerViewModel.cs` 多处 `CS8300` 来自 `Updated upstream` / `Stashed changes` 冲突标记，说明stash合并尚未解决。远端76eab05c/f577fd19未改该ViewModel；本地分支落后本身不是CS8300原因。已取得部分diff；完整diff和`git stash list`还待，未reset/覆盖。建议先安全保存含未跟踪的全部本地改动，快进main验证完整入口，再看完整diff把功能改动合入独立分支。详见T00-08 README。

## 2026-10-24 T02-03 实际键盘焦点回归补正

批量选择断点测试现在使用真实WPF键盘焦点：Light/Dark可见激活窗口内验证DataGrid获焦，三轮900/1400 DIP往返保留同一 `Keyboard.FocusedElement`、焦点范围及选中状态。定向2/2、所在类11/11。首次受限沙箱的完整入口在写Playnite用户目录时退出1，构建与测试无失败；提交51641d06在获准本机上下文重跑后默认完整根.cmd退出0：SDK8.0.423，Release0警告/0错误，1967项1910通过/57既有跳过/0失败、148份TRX一致、145个WPF类；Worker发布、ZIP/PEXT、安装及Playnite启动成功。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T02-03/standard-verification.json`。不声称物理键盘输入、IME、实际加载路径或宿主DPI已验。

## 2026-10-24 外机WPF失败日志比对

用户附R09失败的line151/Expected2/Actual1与历史3f7d0b30断言Chrome.BorderThickness=2完全吻合；f13b9e05已令Chrome维持1 DIP，独立ValidationStroke绘制2 DIP。当前130cd307完整全链R09类2/2，整体1967项1910通过/57既有skip/0失败，安装和启动也成功。故外机日志测试输入与当前main不一致；日志缺HEAD/dirty source/test DLL/PDB身份，旧checkout与旧二进制无法区分。详细边界见T00-04/standard-130cd307及CI-R09复核包。

## 2026-10-24 130cd307标准完整链与路径验收通过

默认根.cmd退出0，run20261024T071312317Z-8b9a34fd，SDK8.0.423、XAML25/25、Release0/0，1967项1910通过/57与190bbaea同名既有跳过/0失败，148TRX一致、145WPF类，前次崩溃R12本轮5/5。发布/包/安装六程序集SHA与完整身份匹配，新Playnite/Worker进程及插件实际加载路径已核验；无新增页面/物理输入/DPI结论。T00-04结合真实中文空格长路径与双宿主入口各9/9记已验收。克隆6211文件独占复查无占用、无链接，证据归档后删除；当前构建/包/诊断及用户旧TRX保留。证据T00-04/standard-130cd307。32项尚未整体完成，下一批补实际键盘焦点与SDK恢复等剩余条件。

## 2026-10-24 T00-04 CMD模块环境修复

共享build.cmd在setlocal内让Desktop初始化自己的PSModulePath，保留调用者环境和原生退出码。双宿主三入口各9/9（含真实Get-FileHash与父环境不变）；原失败中文空格长根中新输出真实Release0/0、SDK8.0.423、退出0（SkipTests）。证据actual-path/fixed-summary标明05072195加build.cmd唯一dirty，修复提交后冻结标准全链待跑。45个自有启动器夹具文件归档后删除；克隆17个分析器占用，保留不强删。

## 2026-10-24 T00-04真实中文空格长路径构建

隔离克隆05072195根138字符、最长跟踪路径324字符；直接build.ps1及正常Desktop环境scripts/build.cmd均SDK8.0.423、Release0警告0错误、退出0（SkipTests）。PowerShell7经CMD继承混合PSModulePath时Get-FileHash不可用，原仓库亦复现；不误判为路径失败，入口修复待做。证据T00-04/actual-path，克隆暂留.tmp供复核；产品完整验收身份仍190bbaea，未替代完整测试/安装。

## 2026-10-24 190bbaea完整链与实际身份核验通过

默认根.cmd退出0，SDK8.0.423、XAML25/25、Release0/0、1967项1910通过/57同名既有skip/0失败，148TRX一致、145WPF类。前次崩溃R12本轮5/5。包/安装六程序集与新报告SHA/身份一致；11:44启动日志保留，14:13无进程后另通过computer-use重开，真实诊断显示插件/Worker完整190bbaea及实际加载路径，运行缓存WorkerDLL与安装SHA一致。三旧定向build已移除，原失败DLL/诊断/当前包与截图保留，用户旧TRX未动。证据T03-04/standard-190bbaea；32项仍未整体完成。

## 2026-10-24 T00-06 Desktop进程树回归通过

Desktop超时分支改用本次Process对象PID的系统树终止，非零清理结果不再因父进程退出被吞掉。Core7.6.2/标准执行环境Desktop5.1均通过5步骤真实夹具：子PID加启动时刻消失、根退出、124、无关进程保留、重试/UTF8/持管负例；沙箱taskkill退出1的原失败保留且不推断原生原因。证据T00-06/desktop-tree；新最终候选标准全链待执行，期间冻结跟踪文件。

## 2026-10-24 标准链UIA窗口标题崩溃与夹具修正

aefbddfa标准链在101/145类R12远端隔离进度testhost因WindowAutomationPeer原生标题读取Win32Exception退出1；未安装，原生码未知，乱码不推断具体错误码。原DLL独立5/5；为夹具设置明确UIA名称并验证正常WindowAutomationPeer，命名后独立三次5/5，编译0/0。保留原失败，不禁用UIA/吞异常/扩大skip；新完整链待跑，最后完整成功仍b8eedc47。证据T03-04/uia-title-failure。

## 2026-10-24 T03-04 安装与加载身份候选

安装报告新增六关键程序集实际磁盘路径、构建身份和SHA；插件诊断新增实际加载路径，明确磁盘身份不等于进程加载。双PowerShell事务3/3，目标Release0/0、身份/诊断4/4；真实既有安装读取仍正确返回b8eedc47，没有用HEAD伪造。本批提交后完整标准入口待跑，最后完整成功仍b8eedc47。

## 2026-10-24 T03-03 构建摘要首屏改进

只读预览前12行保留运行/诊断入口、源码工作树、SDK、结果范围、失败步骤退出码与测试总数；明细完整保留。100改动/程序集/TRX压力、running不升级、旧TRX重算/脱敏在PowerShell7与5.1均通过。两份真实诊断预览已归档；不以solution-build的passed冒充完整安装成功。本批不改产品或标准入口，最后完整链仍b8eedc47，最终候选统一完整复验待执行。

## 2026-10-24 当前标准全链与真实宿主初步验证

b8eedc47默认根.cmd完整退出0，SDK8.0.423、Release0/0、1967项1910通过/57既有skip/0失败，148TRX一致、145WPF类；包/安装六程序集身份与实际进程/插件加载路径通过。真实首页与存档页已显示，注入列表/详情滚动分别保持另一侧位置；完整双主题/窄短窗/物理DPI、IME仍待验。证据专项T02-08。前次f25文档改动触发打包拒绝保留，不覆盖失败。25个本阶段结果文件先归档验证再移除原临时目录，原始诊断/当前包/截图/构建与用户旧TRX保留。

## 2026-10-24 T03审查与标准入口打包拒绝

f25be527标准入口run20261024T011955949Z-373356e8：Release0警告/0错误、1967项1910通过/57既有skip/0失败，145WPF类全部结束；运行期间修正两份跟踪文档触发打包身份保护，根入口退出1，未安装/启动。失败原摘要与脱敏控制台见专项T03-01，最后完整成功仍b55d8d1d。T03审查复用S07能力，修正33处相对链接、13处标注历史输出当前不可用；750链接复核0失效，失败历史未删。先提交再重跑默认完整链，期间冻结所有跟踪文件。真实宿主/DPI等未验边界保留。

## 2026-10-24 T02-07 详情内容预算回归通过

既有生产任务详情夹具扩展1120/1400 DIP×Light/Dark四种组合，长诊断文本实际非空、横向不越出详情卡，独立详情滚动与至少四行主表可读通过；详情类5/5。复用960×540横图/720×1200竖图比较工具栏、适配/1:1/归一化平移1/1通过。Release0警告/0错误，专项T02-07 TRX已脱敏；最终标准全链及宿主DPI仍待验。

## 2026-10-24 T02-06 空错缓存恢复布局回归通过

扩展生产SaveCenter状态夹具：80行滚到底→Empty释放旧滚动范围→Error不显示空提示→Stale保留一行缓存→Ready视口有限。Light/Dark和源码契约所在类3/3，既有Error/Offline重试命中与命令绑定2/2，Release0警告/0错误。证据专项T02-06已脱敏；受控状态夹具不等同业务故障端到端，最终标准完整链待验。

## 2026-10-24 T02-05 生产媒体数据变化回归通过

扩展既有2000项媒体虚拟化夹具：追加移窗后同ID状态刷新替换对象并恢复选择，归类移出锚点后旧选择清除、提示可见、恢复守卫释放；继续检查无空白视口、末行可达及容器上限。三种渲染比例3/3、媒体滚动类6/6，Release0警告/0错误、源码校验通过。专项T02-05 TRX已脱敏。渲染比例不是DPI；操作直接调用生产锚点方法，不等同业务服务或物理输入端到端。最终完整链待验。

## 2026-10-24 T02-04 长短表头数据交叉矩阵通过

生产SaveCenter历史表格与SaveLongText样式，Light/Dark覆盖长表头短数据、短表头长路径4/4，完整Tooltip/UIA说明、省略/不换行和字号保持通过；表头类6/6，既有数字2/2、路径3/3。SDK8.0.423 Release0警告/0错误，源码身份4577f199。证据专项T02-04，未改生产布局。最终标准全链及真实输入/DPI待验，T02-04代码完成待验收。

## 2026-10-24 T02-03 批量选择断点往返通过

生产SaveCenter页面120行选40项，Light/Dark各三轮900/1400 DIP往返，详情可见、选择ID/计数/当前项及逻辑焦点稳定，根Height未固化。定向2/2、所在类11/11，SDK8.0.423 Release0警告/0错误、源码校验通过。专项T02-03 TRX已脱敏归档；不证明物理键盘焦点/输入或宿主DPI，最终标准全链待跑。

## 2026-10-24 T02-02 生产长详情交叉滚动回归通过

新增SaveCenter生产页面长详情夹具，32行、900×600 DIP，Light/Dark分别验证列表→页面→详情偏移独立、滚动末端与底部可见动作可达、表格滚动条边界。双主题2/2、所在类9/9，SDK8.0.423 Release编译0警告/0错误。初始失败来自夹具只读SelectedBackup及缺失SaveTabIndex，已修复，未改生产布局。证据专项T02-02 TRX；受控WPF不代表物理滚轮/宿主DPI，最终根.cmd完整链待跑。

## 2026-10-23 T01-08 清理序列双宿主受控回归

抽取并运行生产Invoke-PlayniteTestProcess函数，命令结果注入7/124/0/0/0；失败与超时模型保留现场，连续成功不累积shadow副本，未知文件哈希不变。真实FileShare.None占用使清理失败可见，释放后明确重试成功。Core7.6.2/Desktop5.1与源码校验通过；124为超时模型，不证明真实用户取消，T01-08实施中。证据在专项T01-08双宿主JSON。

## 2026-10-23 T01-07 真实截图清单审查

只读扫描artifacts中2432张PNG、314143014字节，237组相同SHA。重复路径完整相对路径引用0命中，目录/文件名保守引用766命中；未确认归属，不收编、不删除，0文件移除。清单及引用映射见T01-07/actual-screenshot-audit.json。不能以无精确引用推断可删，既有审计图仍保留。T01-07继续实施中。

## 2026-10-23 T01-07 截图去重受控回归通过

复用Get-GscDuplicateArtifactPreview补截图相同SHA分组、文档引用保留、未知图片不收编且字节不变的双PowerShell回归，均通过。当前ZIP/PEXT实际SHA均EFFCDF4278F50348909101283B323601405360472A1EA93360B767BCA7AFBB9B，仍是必要交付副本。没有自动删除重复证据，真实截图归属清单与最终完整链仍待核对；T01-07继续实施中。

## 2026-10-23 T01-06 受控清理顺序通过

Test-DiagnosticRetention双宿主新增源内容变化拒绝、归档校验后清理隔离原件、归档副本再次校验通过；真实303文件诊断原件保持保留。源码校验通过。T01-06记代码完成待验收：只读清单/实际导出/保留断言已具备，未启用通用自动删除，最终候选标准全链仍须按计划执行。下一项T01-07复用实际hash去重与引用检查。

## 2026-10-23 T01-06 归档保留断言候选

新增Assert-GscEvidenceArchived：归档必须独立于源，源文件集及哈希须仍与清单一致，副本缺件或内容变化则抛错。双PowerShell完整归档/篡改拒绝回归及源码校验通过；不替代所有权、活动进程、引用、路径与占用检查，不授权删除。仍待接入实际清理，T01-06保持实施中。

## 2026-10-23 T01-06 实际诊断导出候选

archive-diagnostics.ps1仅导出到仓库artifacts/.tmp新目录，拒绝覆盖和链接目标，逐文件哈希校验并复核源未变；保留原件、CanDelete=false。两PowerShell宿主隔离测试直接调用导出入口并验证覆盖拒绝，均通过；实际首轮诊断303文件已归档并验证，索引见T01-06/actual-archive.json。清理授权集成仍未完成，T01-06保持实施中。源码校验通过；未重跑标准全链，最后全链仍为b55d8d1d。

## 2026-10-23 T01-06 归档校验候选双宿主通过

新增只读 diagnostic-retention.ps1：SHA256/字节清单、必需上下文/转储/视觉证据分级、相同截图索引及归档逐文件校验。Core7.6.2/Desktop5.1隔离测试验证完整副本通过、缺件/篡改/空清单/越界拒绝、原件未变。所有CanDelete=false；尚未接入实际清理或标准入口，T01-06继续实施中。最后标准全链仍绑定b55d8d1d，本次未宣称新脚本经过完整链。证据在专项T01-06 verification双宿主JSON。

## 2026-10-23 T01-06 失败证据保留审查

已核查 b55d8d1d 两轮标准入口诊断：各148TRX、154控制台日志，摘要包含源码身份，原始诊断仍保留。首轮构建摘要passed只证明构建，安装权限失败须结合独立安装记录；第二轮标准全链退出0。当前无转储/截图；大转储/重复截图分级及归档完整性校验后的原件清理负例仍待补，T01-06实施中。证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T01-06/`。本阶段仅文档审查，最后完整链仍绑定b55d8d1d，不重复打包。

## 2026-10-23 T01-05 标准完整链成功

提交 `b55d8d1d` 的 `GameSaveCenter-Run.cmd` 完整退出0；SDK8.0.423、Release0警告/0错误，1955项测试1898通过/57既有skip/0失败，148TRX计数一致、145WPF隔离类。发布、六程序集构建身份、打包、安装验证与Playnite启动完成。run `20261023T150002369Z-f20509ae`，证据 `docs/design/reviews/build-ui-reliability-20261022/evidence/T01-05/standard-verification.json`。此前沙箱安装写入失败 run `20261023T140636880Z-f7f6571e` 保留，受控权限同入口重跑成功。受控测试不证明真实页面/物理输入/DPI；继续T01-06。

## 2026-10-23 T01-05 活跃运行保护已实现，待完整链

产物预览返回 run ID、进程身份和占用状态；活跃或身份未知时跳过独占探测，退出后只读检查锁文件并报告，始终 `CanDelete=false`。UI 审计现在与构建/安装共享 checkout mutex；真实 `capture-ui-audit.ps1` 子进程在锁被持有时非零退出，既有输出哨兵保留。Core/7.6.2 与 Desktop/5.1 的活跃进程、PID 启动时间、锁占用、释放和并发审计测试通过；共享预览回归两边均9/9。证据见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T01-05/`。脚本变更后的 `GameSaveCenter-Run.cmd` 标准完整链尚待重跑；通过后继续 T01-06。

## 2026-10-23 T01-04 路径边界回归部分完成

PowerShell7.6.2 与 Windows PowerShell5.1 各有13项路径边界断言通过：空/相对/父目录/相似前缀/根本身/不同盘符与盘符相对/路径大小写/未声明所有权/junction本身及其后代；CanDelete 始终 false，哨兵不变，隔离 `.tmp` 已清。脚本与结果已在 `d2429890` 提交并推送。文件符号链接创建被当前令牌拒绝（PS7要求管理员权限，PS5 `mklink` 权限不足），每环境各1 skip；不要伪报 symlink 通过或提权重试。证据见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T01-04/`。T01-04保留待验收；可继续独立 T01-05 活跃目录保护。

## 2026-10-23 T02-01 滚动漂移回归已完成

提交 `9fd1496c` 已推送。标准根入口 `GameSaveCenter-Run.cmd` 在该提交完整退出0；SDK8.0.423 Release、XAML25/25、0警告/0错误、1955项（1898通过/57旧Today Workspace架构skip/0失败）、148TRX计数一致、145个WPF隔离类。240行生产模板Light/Dark各8轮顶/底往返的48个几何观测均稳定；安装6个关键DLL与构建暂存哈希匹配，Playnite启动成功。证据：`docs/design/reviews/build-ui-reliability-20261022/evidence/T02-01/`。归档最终TRX后已删除990个定向编译/测试中间文件，保留标准构建/包/诊断和根控制台日志。下一小批继续 T01-04 路径越界/链接负例；T00-06 Desktop 子进程收尾、T00-07 跨会话和真实页面/物理输入/DPI仍待分别验证，禁止碰用户旧 Round3 TRX/TestResults。

## 2026-10-23 存档历史摘要区上下留白修复

用户新截图的巨大按钮行已定位：880 DIP断点使长操作组占用右侧Auto列，将摘要压成0 DIP，旧回归扩展后实测卡片5754 DIP高。源码0a91c399取消该分栏切换，摘要与操作各用有限宽度Auto行，历史范围选择器保持标签成组，其他历史导航按钮独立换行。官方SDK8.0.423 Release solution0/0、XAML25/25；相关6类249项210pass/39既有skip/0fail，含双主题报告布局54/54及860～2100 DIP往返/按钮边界。RenderHarness同提交render-qa OK、0 PROBLEM；239文件SHA一致安装并启动宿主。[最终记录](design/reviews/UI-TABLE-DETAILS-REPAIR-20261022/FINAL_BUILD_20261023.md)。Computer Use捕获因最小化与前台进程ID错误受阻，真实页面交互不声明通过。直接dotnet build遗漏身份元数据的资源测试失败已保留，后续官方入口资源检查140pass/39既有skip已通过。

前一列宽源码f3ac4c74的标准链SDK8.0.423 Release solution0/0、1954项1886pass/68skip/0fail、144隔离类及打包已完成；安装被沙箱阻止后复用同一包，239文件SHA一致续装，主窗口出现。诊断 `artifacts/build-diagnostics/20261023T052656925Z-a06c8358`、安装 `artifacts/layout-install-resume-20261023.json`。这一全量结果只对应f3ac4c74；新修复验收待收尾。用户旧Round3 TRX/TestResults不动。

## 2026-10-23 工作区详情空间调整待干净提交构建

将任务/存档/媒体待归类详情栏与表格按 1:1 分配；当前游戏媒体为 1:0.75，保留比较区宽度。媒体收件箱紧凑判定按表格 800 DIP、详情 520 DIP 与间隔 14 DIP计算；存档摘要操作在可用表格列宽 880 DIP 处切换布局。比较摘要/状态与动作按钮分行。共享 DataGrid 漂移、任务表格撑满、过滤组换行、表头省略和滚动固定圆角由既有共享模板覆盖。

当前验证源码版本的 SDK8.0.423 Release 编译为 0/0；测试 1954 项，1886 通过、68 跳过、0 失败，144 WPF 隔离类。默认安装链被打包前的未提交源码身份保护拒绝；代码和文档提交后应完整重跑标准一键链。真实 Playnite 首次启动未显示可自动化的主窗口，只能记为宿主启动审计受阻，不能声称已验证真实页面。用户旧 Round3 TRX/TestResults 不要加入提交。

## 2026-10-23 剩余验收边界校正

复核当前4d3541eb及既有02119729完整链，发现S00-02、S01-02～08、S02-02～08边界仍沿用“完整WPF/安装未验证”的旧描述。统一链接既有最终验收，校正为完整受控链/安装身份/进程启动已通过，剩余实际页面、物理输入、物理DPI、设置交互/读屏等按本项验收；不复制新CI记录、不重跑构建、不更改状态计数。Round4仍40已验收、2已满足、21代码完成待验收、1外部阻塞；S07-03权限未变化，未重试被拒探测。当前无可独立推进的实现，目标保持未完成。

## 2026-10-23 S00-06～08最终默认全链通过

源码02119729651ae687f2f1e5316ba4e48a3da69045干净固定工作树，默认中文.cmd→根.cmd完整退出0；SDK8.0.423 Release，XAML25/25、solution0警告0错误，1951项1894 pass/57原有skip/0 fail/error/timeout/abort，143个WPF类、146TRX复算一致。真实登记命令36/36、排版12组、R09 2/2、截图工作区54/54。发布/包/安装四DLL SHA/产品版本核对成功，Playnite12948、Worker85492新进程启动。发现阶段长路径已由同DLL对照修复；另一次Worker夹具清理IOException保留，同DLL三次12/12及全链复跑通过，偶发占用根因未证明修复。

S00-06/07/08独立实现完成，当前Round4为40已验收、2已满足、21代码完成待验收、1外部阻塞；无剩余可独立推进的待实现项；S07-03仍未实施。真实页面/物理输入/跨屏DPI等宿主验收仍缺证据，S07-03 required checks/保护读取权限仍受限，未再次探测或改workflow/保护。不能宣告Round4整体完成，不新增第五轮或重复CI记录。

归档工作树前1308文件逐SHA保存全部失败/成功诊断、最新构建与包；工作树已归档且目录不存在。成功进程查询后清理7个旧目录逻辑524855827字节，归档工作树逻辑1041870303字节另计，物理卷前后量见JSON；当前bin/包、当前截图、历史TRX/诊断/SHA保留。用户旧未跟踪Round3 TRX/TestResults未动。证据：[最终标准验收](design/reviews/ui-finesse-round4-20261018/evidence/S00-08/STANDARD_BUILD_20261023.md)。

## 2026-10-23 默认链测试发现路径修复

f08b85be默认中文.cmd在SDK8 Release0/0、Core157/157、Worker400/400后，Playnite发现adapter AppDomain shadow-copy路径过长而零用例，根退出1。相同DLL增加现有执行阶段的DisableAppDomain设置后发现1390项；发现脚本同步该设置，零用例拒绝/隔离/过滤器不变，修复提交全链待跑。原始失败与对照见S00-08/discovery-failure；不把发现成功称为全链成功。

## 2026-10-23 S00-08 目录行为候选通过

补齐13项真实factory命令逐项搜索/唯一执行、撤销底层可用性双入口拒绝、失效游戏/任务/页面、默认8项与注册表覆盖检查。SDK8 Release0/0，36/36、0 skip/fail，危险哨兵0次，版本锁/PreRestore保留。产品源码70e42163未变；候选d3dfad89加新测试哈希，精确提交最终默认.cmd待运行。真实Playnite页面/物理输入未验，用户旧TRX/TestResults未动。[证据](design/reviews/ui-finesse-round4-20261018/evidence/S00-08/README.md)。

## 2026-10-23 S00-07 排版精确提交复核

名称、类别/范围、真实快捷键、稳定作用对象与独立禁用原因分层；窄窗大字体固定按钮换行，长原因/预览可完整滚动。SDK8 Release0/0，10进程215项176 pass/39原有skip，12组双主题/字体/宽度通过。强化裁切断言的原型失败保留，修复后通过；70e42163精确提交复核215项176 pass/39原有skip/0 fail；最终默认.cmd待运行，真实宿主/物理输入未验。证据：[S00-07](design/reviews/ui-finesse-round4-20261018/evidence/S00-07/README.md)。用户旧TRX/TestResults未动。

# GameSaveCenter 当前交接

## 2026-10-22 S00-06 审阅转交已受控复核

源码30e32794新增恢复/保留清理审阅项，仅导航到既有流程并复核捕获游戏/导航可用性；受控WPF回车只导航一次，危险/预览命令哨兵0次，版本对象与锁/PreRestore不变。SDK8.0.423 Release编译0/0，7个独立测试进程36/36、0 fail/skip，原始与脱敏TRX/SHA已归档。[证据](design/reviews/ui-finesse-round4-20261018/evidence/S00-06/README.md)。两个空临时目录在成功进程查询后清理，保留最新构建和引用证据，用户旧TRX/TestResults未动。

Round4现为40已验收、2已满足、19代码完成待验收、2待开始、1外部阻塞；S00-06真实页面/物理输入待验。S00-07排版独立READY，S00-08随后。最新默认完整链仍是截图修复4f40e016的1908项/0失败；S00-06～08最终候选须重新跑默认.cmd，不把旧全链或受控输入冒充新源版本/真实宿主证明。

## 2026-10-22 用户截图修复与标准全链通过

共享DataGridCellsPresenter纵向补偿改为Both，消除文字相对选中行累计漂移；任务表格填满有限父Grid，筛选水平整组换行，表头单行省略；任务/存档/媒体详情固定圆角外框、480DIP工作区宽度，媒体宽详情独立于左页滚动。并修复详情加宽后的批量工具栏错排及摘要居中。

源码`4f40e016`默认中文入口→根.cmd完整退出0（SDK8.0.423/Release）：XAML25/25、solution0/0、1908项（1851 pass、57原有skip、0 fail/error/timeout/abort），140个WPF类、143份TRX一致；发布、打包、安装版本/四个关键DLL SHA、Playnite PID51232与Worker PID31176启动均已核对。同提交独立RenderHarness退出0、0 PROBLEM；原失败保留。[表格详情完整证据](design/reviews/UI-TABLE-DETAILS-REPAIR-20261022/STANDARD_BUILD.md)。

归档固定工作树前保留并校验全部诊断、最新构建/安装包和当前审计；清理本阶段39个旧目录，逻辑501429814字节，工作树逻辑1629890777字节另由托管归档回收；物理空间见证据JSON。用户旧TRX/TestResults未动。真实页面交互/物理输入仍未验；Round4计数40/2/18/3/1不变，T00-01复用本次证据记已满足。下一独立实现S00-06危险动作只转交审阅流程，S00-07/08随后；真实宿主待验不阻止已授权独立实现。

## 2026-10-22 后续专项计划：构建成功与安全清理

按用户要求新增[32 项后续任务](design/BUILD_UI_RELIABILITY_32_TASKS_2026-10-22.md)及[专项账本](design/reviews/build-ui-reliability-20261022/PROGRESS.md)。规划审阅基线 a5c96c8a；第四轮仍为 40 已验收、2 已满足、18 待验收、3 待开始、1 外部阻塞，不以新计划覆盖旧状态。T00-01已复用本次4f40e016完整默认链证据记已满足；其余T项仍为PROPOSED，按现有实现去重后逐项准入，不重复本次全链记录。

可复制提示词已明确：标准入口退出码/测试/包安装身份与启动验证；每阶段归档证据后检查路径、所有权、进程及引用再清理 artifacts/.tmp 无用产物，保留用户旧 TRX/TestResults。此次只更新文档，运行任务ID/数量/链接及源码校验，不执行产品构建、不宣称当前全链已通过，不为纯文档 CI 成功追加提交。


## 2026-10-22 S00-05 当前 main 标准全链复验

当前源码提交 `5974742f4bea03d4975ff3a447eabe13d52a0e0e` 的根目录 `GameSaveCenter-Run.cmd` 已完整退出 `0`（SDK8.0.423/Release）：XAML 25/25、solution 0/0、Core 157/157、Worker 400/400、Playnite source 567（549 pass、18 skip）、WPF 隔离 782（743 pass、39 skip；140 类）；合计 1,906 项，1,849 pass、57 skip、0 fail/error/timeout/abort，143 份 TRX 计数一致。R08 3/3、R09 2/2。Worker 发布、构建身份、ZIP/PEXT、扩展安装身份和 Playnite 启动全部成功。诊断 run `20261022T012309056Z-3ccfe8e5`；完整阶段、散列和首次 R08 testhost 挂起/复跑记录见 [S00-05 标准全链验收](design/reviews/ui-finesse-round4-20261018/evidence/S00-05/STANDARD_BUILD_20261022.md)。首次同提交整链在 R08 挂起，随后同 DLL 独立复跑和完整根命令复跑通过；两次结果分别记录，没有覆盖首次失败。原 Round3 TRX/TestResults 保留。

## 2026-10-22 当前 S00-04 构建交付

最新源提交 `f8b3144e36d190663f760a98aa0602bec6bda2f8` 的完整 `GameSaveCenter-Run.cmd` 已退出 `0`（SDK8.0.423/Release）：XAML 25/25、solution 0 warning/0 error、Core 157/157、Worker 400/400、总计 1,904 项（1,847 通过、57 跳过、0 失败）、WPF 隔离类 140/140。R09 附件所示宽度差异在当前提交的 R09 2/2 未复现。Worker 发布、包身份、ZIP/PEXT、安装版本与 DLL SHA、Playnite 启动均成功；详细身份及诊断 run `20261021T195442896Z-4faecb49` 见 [S00-04 证据](design/reviews/ui-finesse-round4-20261018/evidence/S00-04/STANDARD_BUILD_20261022.md)。

S00-04 固定/最近命令已实现并受控验证，但真实页面交互、视觉、物理键盘和 IME 候选未验，host verification 保持 pending。Round4 尚未整体完成；继续按 `ROUND4_STATUS.json` 与 `AUTONOMOUS_BACKLOG.md` 处理下一项。用户原有 Round3 TRX/TestResults 不要暂存、修改或清理。

## 2026-10-22 标准一键构建、安装和启动通过

用户反馈构建反复失败后，完成命令目录键盘交互，并在提交 `22cec5976ee066b32bda07df00eab6d0002f440c` 上从仓库根运行 `GameSaveCenter-Run.cmd`。整链退出码 `0`：SDK8.0.423 Release，XAML `25/25`、solution `0 warning/0 error`、Core `157/157`、Worker `400/400`、Playnite `1,339` 项（1,282 pass、57 skip、0 fail）、WPF 隔离类 `140/140`；全局 TRX 共 1,896 项，1,839 pass、0 fail、57 skip、0 error/timeout/abort。R09 焦点描边 `2/2`。

win-x64 Worker 发布、程序集身份校验、ZIP/PEXT 打包、插件目录清单版本 `0.6.73` / DLL `0.6.73.0` 验证及 Playnite 启动均成功；已安装插件 DLL 与 Release 构建 DLL SHA 相同。诊断 run `20261021T171031616Z-c05bcf5a` 和原始证据哈希见 [S00-03 标准一键验收](design/reviews/ui-finesse-round4-20261018/evidence/S00-03/STANDARD_BUILD_20261022.md)。57 个 skip 是退役“今日工作台”结构断言，都是有原因的跳过项。

首次提交后的一次 run 曾在 R11 类输出 `3/3` 后没有继续；该类用两种 TEMP 配置单独复跑均通过，完整 run 重启后该停滞没有复现，140 类全数结束。用户贴出的旧 R09 run 缺失诊断目录，无法识别其 DLL/PDB；当前提交的 R09 已在标准链通过。

启动验证不替代实际 Playnite 页面操作；物理键盘、IME 候选行为、控件交互截图仍待验。原有 Round3 未跟踪 TRX/TestResults 保留。

## 2026-10-22 S00-03 键盘交互与标准构建复验

用户反馈一键构建连续失败后，已补命令目录方向键选择、Enter 执行与禁用态防护、IME composition guard、关闭后的焦点返回和插件 UserControl 范围 `Ctrl+Shift+P`；代码提交 `0968309c`，SDK8.0.423 Release 定向测试 `12/12`。SHA-256、TRX 和验证范围见 [S00-03 实施证据](design/reviews/ui-finesse-round4-20261018/evidence/S00-03/IMPLEMENTATION.md)。所附 R09 旧失败因原诊断目录缺失无法确认其源码/DLL/PDB 身份，当前测试源行也与旧堆栈不吻合；最终以本轮当前提交的标准一键运行记录为准。

代码提交前跑过一次完整默认链：Release solution 编译 0 warning/0 error、Core 157/157、Worker 400/400、WPF 140 类（1,895 项中 1,838 通过、57 跳过、0 失败），随后 package identity gate 因源文件未提交退出 1。这是干净打包保护，不是构建或测试失败。后续完整标准链通过，见本文件上方的最新记录。真实物理键盘、IME 候选和最终 Playnite 呈现仍须单独验收。用户已有 Round3 未跟踪 TRX 与 `TestResults/` 保留。

## 2026-10-21 用户滚动问题与本地默认构建结论

已对存档表格滚动条越过详情、任务队列滚动边界和路径候选数据裁切继续复核。当前本机官方 SDK8.0.423 `scripts/build.ps1 -Configuration Release` 默认全流程成功：XAML `25/25`、Release solution `0 warning / 0 error`、1,891 项结果中 `1,823 pass / 0 fail / 68 skip`；RenderHarness 离屏布局报告 `render-qa OK`。原始阶段日志、逐项 TRX 与离屏报告见 [证据包](design/reviews/ui-finesse-round4-20261018/evidence/SCROLL-DEFAULT-SDK8-20261021/README.md)。68 个跳过的原因已逐项分类记录；此结论不包含 Playnite 真机/安装/物理屏幕验收，也不代表 Round4 完成。S00-01 仍为已满足，当前无依赖已满足的 READY 项。原有 Round3 未跟踪 TRX/TestResults 保持未提交。

## 2026-10-21 当前进展：SDK8 S02 复核、滚动视口修正，宿主门禁待验

本轮用 SDK `8.0.423` 通过官方 Release solution restore/build（`-SkipTests`）：XAML `25/25`、编译 `0 warning / 0 error`。S02-04 至 S02-08 通知/上下文定向回归在同一构建输出通过；S02-04 controlled verification 已登记为 passed，S02-04 至 S02-08 仍保持“代码完成待验收”，真实 Playnite及完整 WPF 独立循环未验。R05 鼠标用例 2 pass/1 skip，skip 原因是当前 Windows 会话不允许读取系统鼠标位置。详情：[SDK8 S02 当前源码复核](design/reviews/ui-finesse-round4-20261018/evidence/SDK8-S02-RECHECK-20261021/README.md)。滚动几何、任务筛选行、R22 时间显示与本地回归边界见[本地 UI 复核](design/reviews/ui-finesse-round4-20261018/evidence/LOCAL-UI-RECHECK-20261021/README.md)。原 Round3 未跟踪 TRX 与 `TestResults/` 保留。

用户截图指出存档历史、路径校验和任务队列表格内部滚动条进入下方详情区域，部分数据被遮挡。此前 `43b869d1` 收拢紧凑工具区并移出表格框架内的详情入口；后续 `a1a86e41` 修复页面高度输入，已测量的页面 ScrollViewer 视口优先限制表格空间。SDK9.0.302 Release solution `0 warning / 0 error`；页面/表格几何与清单入口测试 `23/23`。证据：[滚动视口修复](design/reviews/UI-SCROLL-VIEWPORT-REPAIR-20261021/README.md)。测试为离屏 WPF，未在真实 Playnite 或物理 DPI 下验屏。

S06-06 `fb33cd11` 按稳定 ID 刷新清单当前对象和父游戏摘要，只保存在瞬时 UI 投影中；Worker `3/3`。完整证据：[S06-06](design/reviews/ui-finesse-round4-20261018/evidence/S06-06/README.md)。源文件 ACL/物理可读性仍不从 Worker 索引状态推断。S06-07 `96a3eab3` 提供脱敏只读清单预览和显式复制；SDK9 Release solution `0/0`，定向测试 `13/13`。证据：[S06-07](design/reviews/ui-finesse-round4-20261018/evidence/S06-07/README.md)。S06-08 `09ec3c84` 补原生清单 JSON 跨会话与损坏字段恢复回归；Playnite.Tests Rebuild `0/0`、设置/清单定向测试 `27/27`。证据：[S06-08](design/reviews/ui-finesse-round4-20261018/evidence/S06-08/README.md)。S00-03 审计确认方向键/Enter 行为仍缺，且必须等待 S00-02 SDK8 WPF 与安装/版本门禁；前置在 R05 `GetCursorPos` Win32 error 5 停止。详见 [S00-03 审计](design/reviews/ui-finesse-round4-20261018/evidence/S00-03/AUDIT.md)。SDK8.0.423 已用于本轮受控构建和定向测试；完整 WPF/安装、真实 Playnite 启停及宿主磁盘原子性未验证；原 Round3 未跟踪 TRX/TestResults 保留。S00-03 与 S07-03 仍为外部阻塞，S00-04～08 仍待依赖准入，计划内没有依赖已满足的 READY 项。

## 2026-10-21 Round4 S05-08 情景性能验证已验收

提交 `313fabc18b9a7f3b627da748cc4dd6c3bd6f0cda` 为维护中心保留策略页增加有界命名情景设置；支持选择载入、保存/更新、复制、重命名、删除和最近成功快照时间。它与生效策略分离；结果与清理预览句柄不缓存。旧设置缺字段仍可读取，便携设置包含命名情景。精确提交 SDK `8.0.423` Release solution `0/0`、XAML `25/25`、定向测试 `13/13`、双主题 RenderHarness `0 PROBLEM`、source validation/diff check 通过。完整证据：[S05-06](design/reviews/ui-finesse-round4-20261018/evidence/S05-06/README.md)。真实 Playnite/完整 WPF 隔离/物理 DPI/CEF 未验；保留旧 Round3 TRX/TestResults。

提交 `dc696fb0` 加入维护页情景比较的取消入口、10,000 版本硬上限和结束前版本/有效策略重验；超限明确拒绝，过期返回空结果并提示重算，不触碰清理 Apply。SDK9 Worker 29/29、维护页 Light/Dark 2/2、Release solution 0 error。详情、TRX 和构建边界：[S05-08](design/reviews/ui-finesse-round4-20261018/evidence/S05-08/README.md)。本机没有 SDK8.0.423；真实 Playnite/完整 WPF 隔离/物理 DPI/CEF 未验。

## 历史：2026-10-21 Round4 S06-01/S06-02 已验收；S06-03 当时准入

`40a82b15` 完成 S06-01 有界清单契约；`85400645` 为存档版本、媒体、任务和校验问题详情接入确认后保存稳定引用的待办入口。Release solution `0 warning/0 error`，Playnite `8/8`、Worker `2/2`，source validation 通过，WPF 静态审查 `0 errors`。完整证据：[S06-02](design/reviews/ui-finesse-round4-20261018/evidence/S06-02/README.md)。真实 Playnite 未运行；现有 CEF/权限边界未重试或绕过。

当时 S06-03 审计确认最近访问、筛选预设、校验 triage 和各页面队列不是异构人工清单；该项后续已由提交 `0fc43773` 完成，当前验收与下一项见本交接顶部。

## 历史：2026-10-21 Round4 S05-03 至 S05-05 已验收

S05-03 `e6279b7d` 将历史逻辑增长作为样本观察范围/未知，分开用户假设、本地卷与未知远端容量，不推算耗尽日期。S05-04 `cf50643c` 在维护中心当前可见的存储卡分别展示本地存档、镜像、恢复 staging、媒体目录的文件长度/文件数和可用 SQLite 逻辑量；无合计，空目录为 0、不可用为未知、重复路径提示勿相加。S05-05 `2fd0aa04` 将当前/候选策略总量比较下钻到逐游戏和变化版本，展示锁定、PreRestore、健康恢复点保护；只读确认符合归档路径安全条件的文件，不生成清理句柄。SDK `8.0.423` 精确提交 Release solution `0/0`，Worker `2/2`、生产维护页 Light/Dark 双层滚动行为 `2/2`、RenderHarness 无问题。证据：[S05-03](design/reviews/ui-finesse-round4-20261018/evidence/S05-03/README.md)、[S05-04](design/reviews/ui-finesse-round4-20261018/evidence/S05-04/README.md)、[S05-05](design/reviews/ui-finesse-round4-20261018/evidence/S05-05/README.md)。真实 Playnite、完整 WPF 隔离循环、物理 DPI/卷簇实占与宿主滚动未验；保留用户的 Round3 TRX/TestResults。随后 S05-06 已验收，当前下一步审计 S05-07。

## 2026-10-20 用户反馈：页面滚动区域回归修复

存档历史、路径候选与任务队列的整页根容器不再用旧 `ActualHeight` 固定高度；表格和详情继续使用有限内部滚动，额外页面内容由 PageHost 外层承载。SDK8 Release solution `0/0`，几何回归 `5/5`，资源/源码契约 `4 pass / 1 historical skip`。证据：[滚动修复](design/reviews/UI-SCROLL-LAYOUT-REPAIR-20261020/README.md)。验证为离屏 STA/WPF，不代表真实 Playnite 或物理 DPI。后续已完成 S05-03 至 S05-05。

## 2026-10-20 Round4 S05-02 已受控验收

提交 `5f1431f2` 为维护中心保留策略页增加当前逐游戏策略与统一候选策略的只读对比。审计确认既有全局清理模拟器只有当前策略，存储趋势没有候选规则侧。版本和当前策略经一条 SQLite 查询读取，两边使用同一快照与 UTC 截止时间，复用 `RetentionPlanner`；增长范围标为用户假设，不参与保留计数，对比没有清理预览或 Apply 授权。SDK `8.0.423` 精确提交 Release 一键隔离 no-start 构建/Worker 发布/安装 `0/0`，Worker 对账 `14/14`、生产 WPF 双主题行为 `2/2`、RenderHarness `0 PROBLEM`。完整证据见 [S05-02](design/reviews/ui-finesse-round4-20261018/evidence/S05-02/README.md)。实际 Playnite 页面、物理 DPI、完整 WPF 隔离循环未验。之后 S05-03 与 S05-04 已验收；旧 Round3 未跟踪 TRX 和 TestResults 保留。

## 2026-10-20 一键构建、安装、启动默认流程已验证通过

此前 `DEV-INSTALL-008` 在只有 SDK `9.0.302` 的机器上因仓库精确锁定 SDK `8.0.423` 而失败于编译前。当前 `DEV-INSTALL-009` 会在关闭 Playnite 前，通过微软官方安装脚本准备缺少的准确 SDK（新机器首次执行需能访问微软下载源）。

本机从默认入口 `GameSaveCenter-Run.cmd` 跑完默认全链，退出码 `0`。SDK `8.0.423`，Release solution `0 warning / 0 error`；Core `157/157`、Worker `383/383`、Playnite `1812` 项中 `1754` 通过、`58` 跳过、0 失败/错误/超时/中断；WPF 隔离 `137/137` 类完成。R09 `2/2`、R10 `5/5`。自包含 Worker 发布、包生成、扩展安装和 Playnite 启动成功；安装 manifest `0.6.73`、插件 DLL `0.6.73.0`，安装 DLL 与本次构建哈希一致，Playnite PID `11068` 已启动且响应。

此前全量流程还暴露出隔离 WPF 测试的 shadow-copy 临时目录累积并耗尽磁盘，以及帮助 Popup 阻止测试进程退出；前者按类清理本轮新增的隔离 TEMP 项，后者在清理阶段关闭 Popup 并设置 2 分钟挂起诊断。诊断 ID `20261019T184725162Z-607fe456`，运行提交 `f70b806e21277f257f5b7b0f3eb7ae572cc66768`；分组结果和本地日志位置见 [DEV-INSTALL-009 全链验收记录](design/reviews/DEV-INSTALL-009-20261020/README.md)。此次验证了构建、测试、安装与进程启动；没有声称已检查真实 Playnite 窗口的页面视觉效果。

## 2026-10-20 用户反馈：页面与表格滚动区修复

存档历史、候选路径、任务中心和当前媒体页采用 PageHost 视口内的页面滚动，加上限高的表格/列表内部滚动。数据仍可通过内层表格滚动查看，页面向下滚动可到达详情；收件箱尺寸算法保持原状。SDK8 Release solution `0/0`，定向 WPF `9/9`，全尺寸双主题 RenderHarness `0 PROBLEM`；合成截图和几何/TRX 见 [滚动区证据](design/reviews/UI-SCROLL-VIEWPORT-20261020/README.md)。RenderHarness 为合成数据、逻辑 DPI 1.0，不代表真实 Playnite 呈现。滚动修复后续接 S04-04 和 S04-05；当前下一项 READY 为 S04-06。

## 2026-10-20 Round4 S04-05 已验收，下一项 S04-06

S00-01 已由当前账本和既有行为证据标为满足；S00-02 的完整 UI 门禁仍受 R05 `GetCursorPos` 权限边界阻挡。S04-03 使用既有 `f51e5c9e` 同步缩放/平移能力，详细受控证据见 [S04-03](design/reviews/ui-finesse-round4-20261018/evidence/S04-03/README.md)。

S04-04 提交 `9e0af12b` 加入图片擦除对照、A 左/B 右、透明棋盘背景和键盘位置调整；复用现有异步缩略图源。SDK8.0.423 Release solution `0/0`，媒体比较生产 WPF 行为 `2/2`；证据、TRX、合成渲染截图和哈希见 [S04-04](design/reviews/ui-finesse-round4-20261018/evidence/S04-04/README.md)。VSTest 成功，但 WPF 关闭阶段输出 `TextServicesContext.InvalidComObjectException`。真实 Playnite、真实媒体、物理 DPI 和物理鼠标拖动未验证；此功能只供人工视觉比较，不判断内容一致性。

S04-05 后续已在 `4d0bfd3c` 完成并推送：比较页新增上一/下一候选与当前位置，固定 A，只在已加载筛选结果内切换 B，保持详情选择和按钮焦点；损坏/缺失图跳过并按边界回退，沿用现有缩略图取消和 generation guard。SDK `8.0.423` Release solution `0/0`，候选导航、生产 WPF 与缩略图迟到行为 `6/6`；受控证据见 [S04-05](design/reviews/ui-finesse-round4-20261018/evidence/S04-05/README.md)。真实 Playnite/物理输入和完整 WPF 隔离循环未验。

S04-06 已审查为 READY：生产代码只有正式收藏/备注和正式忽略/归类，没有比较会话内可撤销的人工意见标记。建议本轮标记限于比较会话，清空/关闭后不持久化，也不改媒体元数据或文件。

## 2026-10-19 用户反馈：窗口布局与弹出样式

已实现五项 UI 调整：头部 `1200 DIP` 起同行；列选择 ContextMenu 使用主题玻璃与圆角模板并播放可关闭的淡入位移动画；存档详情展开保留四行历史表格；媒体详情展开保留一整行卡片；通知操作按钮等高，空状态限制在表格列内居中并复用共享面板样式。SDK8 Release 解决方案编译 `0/0`，定向 WPF `15/15`，全尺寸 RenderHarness `render-qa OK`，最终 shell QA 与源码校验通过。

本次未在真实 Playnite 安装/展示新 UI，也未执行完整 WPF 隔离循环。RenderHarness 离屏 DPI 为 1.0 DIP，不代表用户物理屏幕呈现。当前验证时工作树含用户未提交的 S04-01 媒体比较更改；本轮提交需排除其 ViewModel、`MediaCenterView.xaml`、FakeDashboardData 和对应测试。下一步可让用户用 `DEV-INSTALL-009` 一键复测，再根据实际 Playnite 窗口尺寸校准细节。

## 2026-10-19 一键构建 SDK 修复进度

用户最新 `DEV-INSTALL-008` 日志在编译前失败：`global.json` 要求精确 SDK `8.0.423`，机器只有 `9.0.302`。`DEV-INSTALL-009` 保留精确锁定并通过官方安装脚本把缺失 SDK 安装到当前用户 LocalAppData；SDK 准备和后续完整检查均在关闭 Playnite/Worker 前进行。复跑发现 Windows PowerShell 5.1 会把 dotnet 的预期 stderr 提升为终止错误，现已修正。系统仅有 SDK9.0.302 的本机已成功自动安装并选中 SDK8.0.423，`Test-SdkBaseline.ps1` 通过，诊断 `20261019T014732824Z-823abe5a`。干净提交 `9a44c50e` 的 `-SkipTests` 一键 build/publish/install/start 流程也通过，版本 `0.6.73` / DLL `0.6.73.0`，Playnite 与 Worker 已运行。

当前默认全测试一键流程仍在验证中。此前另一次全量 WPF 隔离循环发现 133 类、前 5 类通过，第 6 类时受新用户输入控制中断（诊断 `20261019T010804009Z-d25e5350`），不是测试失败；其输入含未提交 S04-01 源码。首次 SDK 下载已写入用户 LocalAppData；另一台新环境首次使用仍需能访问 Microsoft 下载源。用户保留的未跟踪 TRX/TestResults 未改动。

## 2026-10-19 Round4 S03-08 来源与方案验收

验收测试提交 `37f42cc2e9920574d43d13cf8018ad6dcf114158` 已受控完成，没有生产代码变化。SDK9.0.302 Release solution build `0/0`，Core 来源图 `10/10`，Playnite `15/15`（含 R09 `2/2`）；覆盖明确父 ID、两设备分叉、同指纹、时钟偏差、41 天 readiness、只读合成文件、草稿重验与原 Restore guard。source validation 通过。当前机器缺少 global.json 要求的 SDK8.0.423，SDK9 结果不替代 SDK8 正式基线；完整 WPF 循环、真实 Playnite与真实恢复未运行。证据：[S03-08](design/reviews/ui-finesse-round4-20261018/evidence/S03-08/README.md)。下一项核对 S04-01。

## 2026-10-19 Round4 S03-07 脱敏方案导出

实现与受控验证提交 `eeedd003bb91a0e562529b45b15d4cde67f18db8`。恢复草稿支持先预览脱敏 TXT 摘要，再明确保存；只导出白名单字段，不含存档、路径、认证参数、内部 ID/HMAC/密钥或自动执行脚本。保存前发现预览对应草稿已变化时先更新预览并要求再次操作。SDK8 Release solution build 成功、0 errors（17 条 NuGet audit 源不可达警告），定向测试 `18/18`，source/XAML/WPF 静态审查、双主题 RenderHarness 和精确提交隔离 no-start 安装通过；版本 `0.6.73` / DLL `0.6.73.0`。未跑完整 WPF/真实 Playnite或导出文件对话框交互；Demo 目录不在 checkout。证据：[S03-07](design/reviews/ui-finesse-round4-20261018/evidence/S03-07/README.md)。其后 S03-08 已验收；当前核对 S04-01。

## 2026-10-19 Round4 S03-06 方案失效规则

实现与受控验证提交 `7366d8cfe76702350a4c397f8de8aeed8e482b38`。恢复草稿现记录对象、内容、映射或 readiness 变化引起的 `NeedsRevalidation` 状态；不会持久化原始路径/内容指纹/自由文本摘要，重验前也不会绕过 `RestoreConfirmationGuard`。SDK `8.0.423` 精确提交 Release solution build 成功、0 errors（还原阶段 17 条 NuGet audit 数据源连接警告）；定向 Playnite `14/14`（包含 R09 `2/2`）、XAML 25 文件检查、RenderHarness 双主题、隔离 no-start 安装通过，版本 `0.6.73` / DLL `0.6.73.0`。未跑完整 WPF 循环或真实 Playnite。旧 R09 运行仍缺 `summary.json`/TRX/DLL/PDB，不能识别旧输入。证据：[S03-06](design/reviews/ui-finesse-round4-20261018/evidence/S03-06/README.md)。其后 S03-07、S03-08 均已完成；当前核对 S04-01。

## 2026-10-19 Round4 S03-05 方案差异比较

实现与受控验收提交 `b2c1e3de5fa822bcd8f2b04ddfe8b66d41411457`。恢复草稿比较支持明确 A → B 方向，通过 DPAPI 保护的 HMAC-SHA256 映射指纹区分同版本的映射变化，不保存原始路径或密钥；无法确认的指纹和大小保持未知。SDK `8.0.423` Release solution build `0/0`，Playnite `7/7`、Worker `4/4`，RenderHarness 双主题 `render-qa OK`，精确提交的隔离 no-start 安装通过（版本 `0.6.73` / DLL `0.6.73.0`）。未运行完整 WPF 循环或真实 Playnite。用户旧 R09 `summary.json`、TRX、DLL/PDB 暂不可用，旧运行输入仍未知。证据：[S03-05](design/reviews/ui-finesse-round4-20261018/evidence/S03-05/README.md)。下一项按计划处理 S03-06 方案失效规则。

## 2026-10-19 Round4 S03-04 恢复方案草稿

实现提交 `1c7083e2e1f6b4e6a7c9881794e1f722e96148c0`；功能和隔离安装验证基于 `b5bb5158960e05a4c948124d9e29540f4a05812a`，最新完整一键复跑源提交 `d4068e6562b7d78a9893211a522059d5d1ce3c9f`。SDK `8.0.423` Release solution build `0/0`；Core `156/156`、Worker `380/1 skipped`、Playnite 非 WPF `475/27 skipped`，当前 main R09 `2/2` 与恢复草稿 `4/4` 通过。WPF 隔离跑到 `48/133` 类时，R05 Tooltip 用例无法读取启动前系统指针而失败；178 项通过、1 项失败、85 个类未运行。独立隔离安装、双主题 RenderHarness 复跑、source validation 和 XAML `25/25` 通过。首次 RenderHarness 快速切换时序探针未稳定，同一已构建 Harness 复跑通过。真实 Playnite 未启动。

用户粘贴的旧 R09 结果属于测试断言失败，不是编译错误；2 DIP→1 DIP 与历史 Chrome 厚度断言相符，该断言已在 `f13b9e05` 拆分为 Chrome 1 DIP、ValidationStroke 2 DIP。用户暂时没有该次 summary/TRX/DLL/PDB，无法确认旧运行是否用了该测试版本。当前 main R09 `2/2`；本机完整一键测试另在 R05 系统指针读取失败处中断，该边界不应与旧 R09 混为一谈。详细 TRX、隔离安装报告、渲染报告、截图和二进制哈希见 [S03-04 证据包](design/reviews/ui-finesse-round4-20261018/evidence/S03-04/README.md)。下一项按计划审查 S03-05 方案差异比较。

## 2026-10-19 Round4 S03-03 冲突原因对照

实现与证据已提交 `3268565cfe02bd8e8b8e6d059e6ff2ffbcc84720`，证据包：[S03-03](design/reviews/ui-finesse-round4-20261018/evidence/S03-03/README.md)。设备冲突详情现将检测原因、左右备份和设备信息、共同父版本、指纹可比性、两侧 readiness 状态及检查时间放在同一只读对照卡内；旧 sidecar 没有检查状态时显示未知。面板清楚区分新鲜度信息与分支胜负，不按最新时间建议覆盖。

全解方案 build `0/0`；Playnite `4/4`、Worker `2/2`、Core `7/7`、R09 `2/2`；RenderHarness `render-qa OK`。未运行完整 WPF 隔离循环、安装或真实 Playnite。用户确认旧 R09 诊断目录与 summary/TRX 不在手上；当前匹配 SDK8 测试程序集通过，但不能识别旧失败实际源码/DLL/PDB。继续按 64 项计划审查 S03-04 恢复方案草稿。

## 2026-10-19 Round4 S03-02 版本关系视图

提交 `fd59dcc1`。版本详情现展示来源父版本、分叉、内容相同版本、设备与不确定关系；历史通过时间键加备份 ID 稳定分页，每页最多 100 条。SDK `9.0.302` Release solution build `0/0`，Playnite 定向 `12/12`（R09 `2/2`），Worker `2/2`，RenderHarness `render-qa OK / 0 PROBLEM`。证据包：[S03-02](design/reviews/ui-finesse-round4-20261018/evidence/S03-02/README.md)。当前未启动真实 Playnite；本机只有 SDK9.0.302，而仓库要求 SDK8.0.423。

用户之前的 R09 失败缺同次 `summary.json`、TRX、DLL/PDB，旧运行输入仍无法确认；本轮当前匹配程序集 R09 通过不解释原失败。S03-02 已交付，继续按 64 项计划审查 S03-03 冲突原因对照的既有能力与依赖。

## 2026-10-19 当前构建失败复核

当前测试源已修复设置页数字范围校验数量断言：设置页现有 12 项（包含通知安静时段的开始/结束分钟），原断言仍为 10。SDK `8.0.423` 下解决方案编译 `0 warning / 0 error`；Core `147/147`、Worker `374 passed / 1 skipped`、Playnite 非 WPF 分组 `468/468`；修正后的 `NumericInputTests` `12/12`、R09 `2/2`。完整 Playnite WPF 132 类隔离循环未完成，因此不能称一键构建/测试/安装整链已通过；未安装或启动 Playnite。

用户此前的 R09 `Thickness(2) → Thickness(1)` 运行缺同次 summary/TRX/DLL/PDB。当前源码与新构建 DLL 下该类 `2/2` 通过，但旧运行输入仍无法确认。详细 TRX、build 日志和程序集哈希：[BUILD-20261019](design/reviews/ui-finesse-round4-20261018/evidence/BUILD-20261019/README.md)。Round4 继续 S03-02。

## 2026-10-19 Round4 S02-08 通知体验受控验收

核对并复用现有通知收件箱、Worker 持久化、过滤批量已读、页面缓存、通知去重和进度 UI Automation 行为；没有新增生产实现。SDK `9.0.302` Playnite 定向测试 `20/20`，Worker 持久化 `12/12`。VSTest 退出码为 0 且 TRX 通过；WPF 清理输出 `TextServicesContext.StopTransitoryExtension()` `InvalidComObjectException`。SDK8、完整 WPF 隔离、真实 Playnite、Windows 系统高对比及实际读屏器未验。证据和二进制身份：[S02-08](design/reviews/ui-finesse-round4-20261018/evidence/S02-08/README.md)。

## 2026-10-19 Round4 S03-01 来源关系模型

提交 `5e05aa73` 新增 Core 来源关系模型和构建器。父边根据唯一的 `ParentBackupId` 建立，等价内容根据内容指纹标记；报告缺父、重复/缺失 ID、歧义父引用、环和未知关系，不用时间戳推断安全线性历史。输入限 500 条并额外探测 1 条判断截断。SDK `9.0.302` Release Core 构建与全套测试 `156/156` 通过。SDK8、全解方案和真实宿主未验；没有 Worker/Playnite 接入，也没有读写存档。证据：[S03-01](design/reviews/ui-finesse-round4-20261018/evidence/S03-01/README.md)。现有 SaveCenter 仅有版本表/详情/日期范围，没有来源关系文字列表或分叉表达；下一项 S03-02 版本关系视图。

## 2026-10-18 最新进展：S02-06 重要通知例外受控验证通过

实现提交 `a6153219` 明确只有已知警告/错误通知突破临时静音与安静时段；未知级别按信息处理。设置说明任务/会话警告与错误仍显示并保存在收件箱，备份校验 Findings 继续由现有持久化列表承载。SDK9.0.302 Release solution restore/build `0/0`，弹窗策略 `22/22`、通知记录持久化 `7/7`、同次隔离输出 R09 `2/2`；source validation 通过。R09 运行目录中插件 DLL 与测试加载副本 SHA-256 一致。证据见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S02-06/README.md`。

当前主机只有 SDK9.0.302，仓库锁定 SDK8.0.423；正式 SDK8 基线、完整 WPF 逐类循环、一键安装和真实 Playnite 宿主仍未验证。用户旧 R09 诊断 `20261018T012631286Z-e027df9d` 的 summary/TRX/DLL/PDB 没有保留，所以旧失败具体输入仍未知；当前通过不能映射旧运行。

## 2026-10-18 进展回顾：S02-04 上下文跳转已实现，正式基线待验

提交 `1b17e4a0` 增加通知详情按稳定游戏 ID 打开游戏、按精确任务 ID 打开任务；缺失对象时保留摘要并解释，不按名称误跳。提交后 SDK `9.0.302` Release solution build `0 warning / 0 error`；通知/R10 `8/8`、Worker 精确任务查询 `10/10`、R09 `2/2`；双主题 11 尺寸 Offscreen Render QA OK。详见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S02-04/README.md`。

当前 shell 只找到 SDK9.0.302，仓库 `global.json` 要求 SDK8.0.423；本次从 `C:\Windows\Temp` 使用 workaround 参数且未 restore。完整 WPF 独立循环、真实 Playnite 安装/宿主呈现未运行。工作区保存的一键日志在 R05 测试读取系统鼠标位置时退出，未进入安装；这是与用户旧 R09 Thickness 断言失败不同的运行。用户确认没有旧 R09 的 summary/TRX/DLL/PDB，因此旧测试输入仍不可追溯。S02-05 和 S02-06 已在后续完成，当前下一项 S02-07。

## 2026-10-18 最新进展：S02-03 已读语义受控验证通过

实现提交 6d3a6f43 支持标记所选未读通知、只标记当前筛选结果内的未读项，以及确认后清除已读记录；清理不解决关联任务，也不删除任务、审计或备份/恢复证据。提交后 SDK 8.0.423 Release solution build 0 warning / 0 error，Playnite 定向 18/18（R09 2/2），Worker SQLite 7/7，Render QA 22/22，source validation 通过。WPF 静态审查 0 errors / 26 warnings / 177 info。全部报告、TRX、截图和 SHA-256 身份见 docs/design/reviews/ui-finesse-round4-20261018/evidence/S02-03/README.md。

首次布局探针发现 1040×700 的通知列表只完整显示 2/3 行；收紧摘要卡与操作按钮后，最终浅色/深色各 11 尺寸均通过，窗口列表为 3/3。完整 WPF 独立进程循环、真实 Playnite 安装/启动和宿主呈现未运行。

用户所贴诊断 20261018T012631286Z-e027df9d 是 R09 测试断言失败，不是编译错误。当前模板保留 Chrome 1 DIP 与独立错误描边 2 DIP；本次提交后 R09 2/2。旧运行缺同次 summary/TRX/DLL/PDB，实际输入仍未知。下一项按计划审查 S02-04。

## 前序进展：S02-02 通知收件箱受控验证通过

提交 `8810d9e6` 已实现通知本地记录生产者与收件箱入口。SDK `8.0.423` Release solution build `0 warning / 0 error`，Playnite 相关定向测试 `15/15`（R09 `2/2`），Worker 持久化 `3/3`，Render QA `22/22`，source validation 通过。测试 TRX、程序集/PDB SHA、Render QA 报告和截图见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S02-02/README.md`。完整 WPF 独立进程循环和真实 Playnite 安装/宿主呈现未运行。

用户贴出的外机日志是在测试阶段 R09 断言失败，不能称为编译失败。当前源码的 Chrome 边框是 `1 DIP`，单独 ValidationStroke 是 `2 DIP`；这次当前提交版重跑通过。用户目前没有旧诊断 `20261018T012631286Z-e027df9d` 的 summary/TRX/DLL/PDB，所以旧运行实际源码和程序集仍无法确认。S02-03 已在后续批次完成。

## 前序交接记录：S01-08 视图迁移受控验收通过

`d1005e33` 已提交视图配置迁移回退。SDK `8.0.423` Release solution build `0 warning / 0 error`，五个隔离测试类 `21/21`，包含 R09 `2/2`；source validation 与 diff check 通过。诊断 ID `20261018T110922448Z-da48bc13`，构建及测试身份见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S01-08/README.md`。真实 Playnite 设置读写、宿主双主题呈现和安装门禁未运行。用户旧 R09 失败缺 summary/TRX/DLL/PDB，因此实际输入仍未知；当前 R09 通过不能反推旧运行。

S01-08 后按 64 项计划审查 S02-02 收件箱入口的依赖与现有能力；S02-01 通知记录契约已完成。继续按单个小批实现、验证、证据、中文提交并推送。

## 前序交接记录：S01-07 已提交，SDK8 Release 与定向验证通过

本地 `main` 实现提交 `87520a92` 为共享 DataGrid 列宽控制器增加窄窗口临时压缩和放宽后恢复；设置、命名视图捕获使用偏好宽度，临时宽度不持久化。提交后 SDK `8.0.423` Release 解决方案构建 `0 warning / 0 error`；R06 列宽 `7/7`、真实窗口 resize `1/1`、R07 断点/缩放 `2/2`、TaskCenter `8/8`、R09 `2/2`，共 `20/20`。Render QA `OK`，Task/候选路径 `1040×700` 均为 `4/4` 可读行。摘要、TRX、DLL/PDB 身份和截图见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S01-07/README.md`。

用户外机 R09 输出是在测试阶段因断言失败而退出，不是编译错误。当前代码提交版使用全新隔离输出后 R09 `2/2` 通过。Git 历史显示 `f13b9e05` 已在 2026-10-12 把错误主边框断言从 `2 DIP` 改为 `1 DIP`，并增加独立 `2 DIP ValidationStroke`；外机日志的厚度值与旧断言吻合。但用户暂时没有该次 `summary.json`/TRX/DLL/PDB，无法确认实际运行的测试源码/程序集身份，不能把旧 DLL 或 checkout 写成定论。完整 WPF 隔离循环、安装/版本门禁和真实 Playnite 设置保存/双主题宿主呈现仍未验证；R05 `GetCursorPos` Win32 error 5 权限边界保留。S01-08 已完成受控验证，后续按计划审查 S02-02。

## 2026-10-18 最新续接：S01-05 已提交，SDK8 Release 与定向测试通过

本地 `main` 实现提交 `dcfca235` 为任务与存档表格命名视图添加临时差异提示和恢复操作。提交后 SDK `8.0.423` Release solution build `0 warning / 0 error`；视图配置 `9/9`、交互 `1/1`、列显隐 `4/4`、列宽 `6/6`、R09 `2/2`、R10 `6/6`、Q14 `1/1`，总计 `29/29`。Render QA `OK`，Task `1040×700` 为 `4/4` 可读行。用户提供的外机 R09 日志仍缺少其 summary/TRX 与测试/插件 DLL/PDB 身份；用户表示暂时没有这些文件。该日志行号/断言与当前源不一致，本机当前 R09 通过不能代替外机输入，未改焦点样式。完整 WPF/安装门禁和真实 Playnite 设置保存/宿主呈现仍未验证；此前 R05 `GetCursorPos` Win32 error 5 的环境边界保留。下一项按 Round4 计划为 S01-06。详见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S01-05/README.md`。

## 2026-10-18 当前 Round4 SDK8 门禁复核

S00-01 已满足；S01-01 至 S01-05 与 S02-01 均完成 SDK8 受控验证，详见各自 evidence README。S01-02 的密度/设置资源 `14/14`、R09 `2/2`、MediaInbox 几何 `3/3`、R23 双主题生产资源 `9/9`；S01-05 构建 `0 warning / 0 error`、定向隔离测试 `29/29`。完整 WPF 隔离此前在第 45/126 类的 R05 `GetCursorPos` 系统指针读取 Win32 error 5 处停止；剩余 WPF 类及安装/版本核验未运行。不要绕过指针权限；前置条件变化后继续 UI 门禁。

用户最新 R09 日志所示 `Expected 2 DIP / Actual 1 DIP` 与旧测试 `3f7d0b30` 相符；当前 `origin/main` 已含 `f13b9e05` 的 Chrome 1 DIP / ValidationStroke 2 DIP 修正，本机 SDK8 提交 `dcfca235` 当前 R09 `2/2`。用户表示暂时没有外机同次 summary/TRX，不能区分旧 checkout、旧测试 DLL 或旧 PDB 源映射；身份对照详见 [S01-05](design/reviews/ui-finesse-round4-20261018/evidence/S01-05/verification-identity.json)。

## 2026-10-18 Round4 S02-01 通知记录代码完成

`83194c50` 新增通知记录 DTO、severity/规范化策略和 Worker SQLite 持久化 API。去重键唯一且同事件重放不覆盖首条；保留 30 天、最多 500 条，任务状态仍以原任务表为准。SDK8.0.423 Release 解决方案构建 0/0，新增 Worker SQLite 测试 `3/3`，完整 Worker `364` passed / `1` skipped。通知生产者尚未接入，S02-02 接续；未改 XAML/外发通知。证据：`docs/design/reviews/ui-finesse-round4-20261018/evidence/S02-01/README.md`。

## 2026-10-18 外机 R09 最新失败输入

诊断 ID `20261018T012631286Z-e027df9d` 的用户日志为 R09 `1/2`，行151期望 Chrome `2 DIP`、实际 `1 DIP`；该断言与旧 `3f7d0b30` 测试一致。`f13b9e05` 已将 Chrome 改为 1 DIP、独立 ValidationStroke 维持 2 DIP，当前 `origin/main` 包含该修正。本机 SDK8.0.423 当前隔离输出 R09 `2/2` 通过（TRX、测试 DLL/PDB SHA 已归档）。外机同次 summary/TRX/source HEAD/DLL/PDB 不在当前工作区，无法区分旧 checkout、旧测试 DLL 或 PDB；这不是编译错误。不要改模板或放宽断言。见 `docs/design/reviews/ui-finesse-round3-20260915/evidence/R09-FOCUS-CURRENT-MAIN-RECHECK-20261015/README.md`。

## 2026-10-18 最新续接：S01-01 视图配置模型代码完成

`25bbe005` 新增版本化工作视图配置模型并接入设置复制/重置；只存标量与稳定列键，旧设置缺字段和未知 JSON 成员兼容。SDK8.0.423 Release 测试项目构建 0/0，`ViewConfigurationDefinitionTests` 与 R09 合计 7/7。验证发现 Json.NET 默认填充初始集合会绕过归一化 setter，现用 `ObjectCreationHandling.Replace` 修正。未改 XAML、未验 Playnite host。证据见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S01-01/README.md`。

下一步按计划继续 S01-06 布局重置预览；S00-02 的真实安装/版本门禁仍未通过。S01-02/03/04/05 的设置加载保存和页面呈现均未在真实 Playnite 中验证。

## 2026-10-18 最新续接：S07-03 分支检查读取受限

Windows workflow 对纯文档与混合改动都执行 SDK8/SDK10 全流程。GitHub `GET /branches/main/protection` 返回 403，rulesets 查询为空但不能证明 classic required checks 配置；设置页不可用，`gh` CLI 不在本机。未改 workflow。取到 required-check 策略后再继续 S07-03。审查记录与重试条件见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S07-03/README.md` 和 `docs/ai/ENVIRONMENT_CAPABILITY_CACHE.json`。

S07-03 之外，Round4 继续处理依赖独立且可验证的小批；S00-02 的 SDK8/真实 Playnite 门禁不绕过，也不因本项阻塞而把总目标判完成。

## 2026-10-18 最新续接：S07-08 已定义整体交付边界

完整 Round4 64 项计划已由用户授权；`PROPOSED` 仅表示该项的能力/依赖审查尚未完成。单批交付时统一更新机器状态、生成账本、证据、验证边界与下一项。只有 64 个任务全部达到终态且所需宿主/设备/外部证据齐备时才能宣告计划完成。规则见 `docs/design/reviews/ui-finesse-round4-20261018/DELIVERY_AND_EXIT.md`。

S00-02 UI 门禁仍未通过；S07-03 是下一维护候选，需先核对 GitHub 实际 required checks 与混合路径行为。Round4 其他未开始任务仍在原计划范围内，继续按依赖推进。

## 2026-10-18 最新续接：S07-07 环境能力缓存已验收

环境准入缓存位于 `docs/ai/ENVIRONMENT_CAPABILITY_CACHE.json`。SDK8 缺失、Playnite 真实宿主未检查、CEF `0x5` 与 ETW 权限拒绝分别记录状态、已知检查日期、证据与重试条件；没有在无前置变化时重复探测。校验器已接入 `scripts/validate-source.py`，验证与证据见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S07-07/README.md`。

S00-02 仍未通过真实 Playnite UI 门禁；仓库缺精确 SDK8.0.423 时不启动后续宿主步骤，含该 XAML 改动的分支不推送。S07-03 的 CI 分流仍需先核对 actual required checks 与混合路径行为。

## 2026-10-18 最新续接：S07-05 已验收，S00-02 仍待 UI 门禁

现有 `build-diagnostics.ps1` collector 的 summary 现在带 OS/PowerShell/bitness/.NET runtime 身份；运行 `pwsh -NoProfile -File scripts/preview-build-diagnostics.ps1 -Path artifacts/build-diagnostics` 可在本机只读查看 commit/dirty paths、SDK、DLL/PDB 与测试/TRX 计数。旧 summary 会在本机从 raw TRX 重算，旧环境字段保持“未记录”。该入口不访问网络或 Playnite，也不采集用户存档/凭据。证据：`docs/design/reviews/ui-finesse-round4-20261018/evidence/S07-05/README.md`。

S07-01/02/04/06 已完成。S00-02 仍缺 SDK8.0.423 与真实 Playnite UI 验证；含该 XAML 改动的本地 `main` 仍不推送。

## 2026-10-18 最新续接：S07-02 已验收，S00-02 仍待 UI 门禁

Round4 64 项的结构化状态源为 `docs/design/reviews/ui-finesse-round4-20261018/ROUND4_STATUS.json`。更新 JSON 后运行 `python scripts/render-round4-progress.py --write`；验证使用 `--check`，同时已接入 `scripts/validate-source.py`。完成/受控/宿主状态与证据索引分开记录，旧 Q/R 项与外部阻塞不由该索引清除。证据：`docs/design/reviews/ui-finesse-round4-20261018/evidence/S07-02/README.md`。

S07-01/04/06 已完成。S00-02 仍缺 SDK8.0.423 与真实 Playnite UI 验证；本地分支包含该未准入 XAML 改动，继续不推送 `main`。后续继续按剩余独立项准入。

## 2026-10-18 最新续接：S07-06 已验收，S00-02 仍待 UI 门禁

诊断器现在从原始 TRX 生成 `summary.json.testSummary`，分别报告测试用例状态、各 suite 的 case/class 数，以及 WPF 隔离类运行数，并逐文件对照 TRX Counters。定向诊断测试通过；历史 SDK8 `c7f2a368` 的 27 个 TRX 复算为 1,073 个用例（1,054通过、1失败、18跳过），WPF 为24个隔离类/103个用例。历史 Q14 失败未被改写。证据见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S07-06/README.md`。

S07-01/04 已完成。S00-02 仍缺 SDK8.0.423 与真实 Playnite UI 验证；不要将含该 UI 改动的 `main` 推送。后续继续从 Round4 独立可执行项准入。

## 2026-10-18 最新续接：S07-04 已验收，S00-02 仍待 UI 门禁

根 `AGENTS.md` 新增 CI 结果记录规则：仅新失败/修复、发布或验收状态改变时提交新结论；不为纯文档提交触发的通过结果继续追加提交。run/job/artifact 身份仍须可追溯。本次只审查 workflow 和历史记录，未改 workflow/required checks；相关 path 分流属独立 S07-03。证据位于 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S07-04/README.md`。

S07-01 的压缩/归档已完成。S00-02 门禁仍缺 SDK8.0.423 与真实 Playnite 验证；本地分支含该未准入 XAML 改动，继续不推送 `main`，并推进依赖独立的任务。

## 2026-10-18 最新续接：S07-01 已验收，S00-02 仍待 UI 门禁

S07-01 将当前事实入口从 254 行压缩到 32 行，并把完整旧正文保存在 `docs/ai/CURRENT_STATE_HISTORY_THROUGH_20261018.md`；归档正文与提交 `4ea5e694` 的父提交原文一致。证据位于 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S07-01/README.md`。source validation、diff check 通过；本项不需要产品构建。

本机 SDK8.0.423 与真实 Playnite UI 门禁仍未满足，S00-02 继续保持代码完成待验收。当前本地 `main` 的提交包含这些尚未准入远端的 XAML 改动，因此不推送该分支；改走依赖独立或符合计划准入条件的工作项。保留的历史 TRX 和 `tests/GameSaveCenter.Playnite.Tests/TestResults/` 未修改。

## 2026-10-18 当前阶段：Round4 S00-02 代码完成，等待 UI 门禁

本轮没有复记旧 Q/R CI。S00-01 代码提交 `dd38f8caec8cc6c63080b2d7e1eb587e14e9cde8` 加入只读命令目录，复用现有工作区导航、设置回调、游戏选择、Ctrl+F 搜索和任务关联游戏命令；稳定 ID / 双语别名 / 分类 / 作用域 / 不可用原因齐备，缺少当前游戏/任务时阻止执行。详细证据和 TRX/DLL SHA 见[证据页](design/reviews/ui-finesse-round4-20261018/evidence/S00-01/README.md)。

S00-01 证据见上一节。S00-02 的实现已在本地提交 `29dc09b2` 和 `a58dd582`：Shell 内搜索 overlay，名称/别名/分类过滤，空查询限八项，显示作用范围/可用状态/禁用原因并虚拟化；Escape 保留 IME 组合语义。按最终提交 Release 目标构建成功，21/21 定向测试通过，200 项本地过滤 `0.554 ms`，source validation 通过；静态 WPF 审查 0 errors。

`GameSaveCenter-Run.cmd` 被实际调用，但本机只有 SDK9.0.302，仓库 `global.json` 要求精确 SDK8.0.423，故脚本在安装与版本核验前退出。Playnite 未进行插件启动、真实渲染、主题或 DPI 核验。遵守 UI_CHANGE_GATE，不把未通过门禁的 XAML 改动推送到 `origin/main`；本地 `main` 暂时领先远端两个产品提交和后续账本提交。补齐 SDK8 后先重新运行指定脚本，再依据真实结果验收并推送，之后才准入 S00-03。历史未跟踪 TRX/TestResults 原样保留。

## 2026-10-18 新明确范围：第四轮 64 项增量计划

用户要求继续补充有价值的功能/UI，并直接落地本地文档。本轮已核对 `4d55a7dd` 的源码与第三轮主账本：192 个主条目无精确“待开始/实施中”，但宿主/IME/跨屏/呈现等边界仍未全验。本轮只做规划，不新增产品代码，不重新声称 CI 或宿主通过。

新增[第四轮 64 项计划](design/UI_FINESSE_ROUND4_64_TASKS_2026-10-18.md)及[账本](design/reviews/ui-finesse-round4-20261018/ROUND4_PROGRESS.md)：按依赖推进；S00-01 已验收，S00-02 等待本机 SDK/Playnite UI 门禁。旧 Q/R 环境边界仍保留。


## 2026-10-18 最新交接：#1086 双 SDK 终态成功，外机 R09 未定位

当前分支 `main`，Actions [#1086/run `39077533150`](https://github.com/Nikilua/GameSaveCenter/actions/runs/39077533150) 对文档提交 `5eb0d1fd9a06acedaa2bbdb52e3b810a37eb9341` 已整体终态 success。SDK8.0.423 job `117527685827`、SDK10.0.401 job `117527686008` 均通过 Release build/test、Core `125/125`、Worker `362/362` 和 Playnite WPF `125/125`；`ProductionShellChromeSourceTests` 为第 `17/125` 类。SDK8 Render QA、WPF 静态审查 `30 XAML / 0 errors / 27 warnings / 177 info`、扩展包及 diagnostics 上传成功。Artifacts 和 SHA 见 CURRENT_STATE / WORKLOG；产品代码基线为 `be314f59`。

#919/#920 失败的完整 SDK10 日志已表明旧动画测试夹具遗漏系统动效偏好输入；`48b78b3b` 已修正测试前提。#1056、#1084、#1085、#1086 的 SDK8/SDK10 全量 WPF 均通过，R00-03 受控条件已满足，历史失败保留。

用户当前外机 R09 文本 SHA-256 `F3DDDC6445E0BB1A5E4CD44EEEEC2C2C98834FC8C81482A67E456C5DB5864514` 与已有文本相同，仍是 `20261016T052146719Z-d9d99ac4` 的 `1/2` 失败。Thickness 2/1 堆栈与当前同名源文件第151行的 Brush 断言不一致；因暂无同次 summary/TRX/test/plugin DLL/PDB identity，根因未定位。用户说暂时没有 ZIP、继续主线，因此不等该输入。CI 不能代表外机实际 checkout、程序集加载或 Playnite 呈现。

R00/R01 freshness 对 `be314f59` 仍为 14 fresh / 0 stale / 0 matched paths。Round2/3 和 R23-08 当前无新的依赖满足且有具体缺口的 Q/R 小批；总目标未完成。下一可执行条件：新身份材料、新复现/范围，或宿主/设备/权限前置变化。保留既有未跟踪 TRX/TestResults；本轮没有新增 `.tmp`/artifacts。

## 2026-10-18 历史交接：#1084 双 SDK 终态，R00-03 已归因，外机 R09 仍未定位

当前分支 `main`、HEAD `4cde34ce465a99787ba3ef969a57bacf9e606550`。Actions [#1084/run `39070369704`](https://github.com/Nikilua/GameSaveCenter/actions/runs/39070369704) 已终态 success：SDK8.0.423 job `117506536858` 与 SDK10.0.401 job `117506537093` 的 Release build/test、Core `125/125`、Worker `362/362`、WPF 隔离 `125/125` 均通过。`ProductionShellChromeSourceTests` 在第 `17/125` 类，两 lane 完成全组；SDK8 Render QA、XAML 静态审查和扩展包生成/上传成功。本次文档提交不改产品代码，最近产品代码基线为 `be314f59c6a3a0b93d890cf39ee4c6c26ff2c523`。Artifacts ID/SHA 见 CURRENT_STATE 与 WORKLOG。

已取得并检查 #919/#920 完整 SDK10.0.401 job log：两者同一测试类均 `11/13`，失败是活动侧栏过渡夹具未固定系统动效偏好；`48b78b3b` 增加测试实例级系统策略输入与矩阵用例，未改变生产策略。#1056 和当前 #1084 双 SDK 全量 WPF 均通过，R00-03 受控条件保持已满足；历史失败保留原样。

用户附加的外机日志 SHA-256 `F3DDDC6445E0BB1A5E4CD44EEEEC2C2C98834FC8C81482A67E456C5DB5864514` 与旧文本相同，仍为 `20261016T052146719Z-d9d99ac4` 的 R09 `1/2` 失败。Thickness 第151行不对应当前源码的 Brush 第151行；无同次 summary/TRX/test DLL/PDB/plugin DLL 身份，不能定根因或称外机已成功。用户暂时没有诊断 ZIP，依其要求不等待，外机问题保持独立未解。

R00/R01 freshness 对产品代码 `be314f59` 为 `14 fresh / 0 stale / 0 matched source paths`。重新读质量审查、第三轮账本与 R23-08 后没有新的依赖已满足且有明确代码缺口的 Q/R 小批。下一可执行条件是外机身份材料、新复现/明确范围，或相关宿主、设备、权限前置变化；总目标未完成。真实 Playnite、OS UIA/IME/读屏、物理 DPI/跨屏/呈现帧、ETW/宿主性能仍未验。保留工作树既有未跟踪 TRX/TestResults，不生成临时产物。

## 2026-10-18 历史交接：#1083 双 SDK 终态，外机 R09 未定位

本轮开始时分支为 `main`、HEAD 为文档提交 `0bde982d49700465498bd0732651e21c10cebe43`；它对应 Actions #1083/run `39066560072` 已终态成功，SDK8.0.423 job `117495353783` 与 SDK10.0.401 job `117495353928` 均成功。Release build/test、Core 125/125、Worker 362/362、Playnite WPF 125/125 通过；SDK8 Render QA、静态审查和扩展包上传也成功。产品代码基线为 `be314f59c6a3a0b93d890cf39ee4c6c26ff2c523`。这些 runner 结果不代表外机 checkout 或实际加载的程序集。

本轮外机粘贴文本 SHA-256 `F3DDDC6445E0BB1A5E4CD44EEEEC2C2C98834FC8C81482A67E456C5DB5864514` 与之前附件相同，仍是诊断目录 `20261016T052146719Z-d9d99ac4` 的 R09 `1/2` 失败。它的测试第 151 行报告 Chrome 厚度 2/1，而当前 main 第 151 行检查错误色 Brush，第 152 行检查 Chrome `1 DIP`，第 154 行检查 `ValidationStroke=2 DIP`。不据此改生产样式或放宽测试；缺同次 `summary.json`、TRX、test/plugin DLL/PDB identity，外机根因仍未知。本机 SDK9 与 GitHub SDK8/SDK10 不能替外机作结论。

R00/R01 freshness 对 `be314f59` 为 `14 fresh / 0 stale / 0 matched source paths`。重新核对 Round2/3、质量审查与 R23-08 后，当前没有依赖已满足且有具体缺口的 Q/R 产品代码小批；总目标仍未完成。下一步：外机同次身份材料到达时直接比对；如果没有材料，则有新复现、明确功能范围或宿主/设备/权限前置可观察变化时重做任务准入。真实 Playnite、OS UIA/IME/读屏、物理 DPI/跨屏/最终呈现、ETW/宿主性能保持未验。用户先前说明无法即时回复，因此本交接不等待其回复，也不要求重跑。

## 2026-10-18 历史交接：R08 修正双 SDK 成功（#1082）

代码提交 be314f59c6a3a0b93d890cf39ee4c6c26ff2c523 和文档提交 b9eb697152f6def41faeca5753e91e1053d3f829 均已推送 main。代码 Actions #1081/run 39063179675、文档 Actions #1082/run 39063783824 都双 SDK 终态成功。SDK8.0.423/SDK10.0.401 两边 Release build 0 warning/0 error、Core 125/125、Worker 362/362、Playnite WPF 125/125；SDK8 Render QA OK、静态审查 30 XAML / 0 errors / 27 warnings / 177 info、包生成及上传成功。Artifacts 的 ID、大小、digest 见 R08 evidence README。

R08 app-motion 夹具只改用 GscMotion 显式时长重载，原有动画启动、取消清钟、重启不重播断言保留。SDK9.0.302 / VSTest17.14.1 本机定向类 1/1 通过；它不代替 CI。前一 #1080 SDK10 失败于活动动画时钟正例，SDK8 lane 成功；修正后的 #1081 SDK8/SDK10 都通过。

外机 R09 日志的 Chrome 2 DIP 断言是旧测试形态（提交 3f7d0b30）；f13b9e05 起改为 Chrome 1 DIP + 独立 ValidationStroke 2 DIP。当前 main 与干净 CI 使用新形态，#1079/#1081/#1082 全量 WPF 通过；外机当时的 checkout 和 DLL/PDB 身份仍缺，不能确认旧/混合产物推测，也不能称外机成功。下一步是新身份材料到达后直接对照，不要求用户重跑。Round2/3/R23-08 当前没有新满足前置的 Q/R 代码缺口；物理 Playnite/输入/跨屏/最终呈现/ETW 边界仍未验证。

## 2026-10-18 #1077 终态与下一准入条件

`main` HEAD `e8edbfc073d6bf18e07980a60c778577f643c6be` 对应 Actions [#1077/run `39050532641`](https://github.com/Nikilua/GameSaveCenter/actions/runs/39050532641) 已双 SDK 终态成功：SDK8.0.423 job `117448022062` 与 SDK10.0.401 job `117448022272` 的 Release build `0/0`、Core `125/125`、Worker `362/362`、Playnite WPF 隔离 `125/125` 均通过；SDK8 Render QA、静态审查和扩展包也通过。Artifact ID/SHA 见 `docs/ai/WORKLOG.md` 的 #1077 记录。本提交仅同步证据，产品代码基线仍为 `8fc980f`。

最新准入复核没有新的依赖已满足代码缺口；R00-01 至 R01-08 受控条件保持已满足。实时环境仍是单屏、无 Playnite/Worker；CEF `0x5` 不重试，ETW 权限不绕过。外机 R09 文本 SHA-256 与既有输入相同，仍是 `1/2` 失败，不是新运行；当前 main/CI 结果不覆盖它。下一可执行条件是取得该次诊断身份材料、新的具体复现/功能范围或相关环境前置变化；若有身份材料，先对照，不要求重跑。

## 2026-10-18 #1076 终态与当前可执行边界

`main` HEAD `32a62d8413f49d7f02a5909321377c9cdc09da22` 对应 Actions [#1076/run `39047011333`](https://github.com/Nikilua/GameSaveCenter/actions/runs/39047011333) 已双 SDK 终态成功。SDK8.0.423、SDK10.0.401 均 Release build `0/0`、Core `125/125`、Worker `362/362`、Playnite WPF 隔离 `125/125`；SDK8 Render QA、30-XAML 静态审查和扩展包通过。Artifact ID/SHA 见 `docs/ai/WORKLOG.md` 的 #1076 记录。本次无产品代码变化，R00/R01 freshness 仍绑定 `8fc980f`。

当前 Round2/3 无新的依赖满足代码缺口；R00-01 至 R01-08 受控条件已满足。单屏、无 Playnite/Worker；CEF `0x5` 不重试，ETW 权限不绕过，物理跨屏不模拟。用户外机 R09 `1/2` 仍未定位，缺失败当次源、summary/TRX 与测试/插件 DLL/PDB 身份。下一执行条件：外机身份材料、新复现缺陷/明确功能范围，或相关宿主/硬件/权限前置可观察变化；材料到手先做身份比对，不要求重跑。

## 2026-10-17 #1075 终态与下一准入条件

当前 `main` HEAD `6e308527e5040b94da1f07199f93adddf8978e4a` 对应 Actions [#1075/run `39043054832`](https://github.com/Nikilua/GameSaveCenter/actions/runs/39043054832) 已双 SDK 终态成功。SDK8.0.423 和 SDK10.0.401 均 Release build `0/0`、Core `125/125`、Worker `362/362`、Playnite WPF 隔离 `125/125`；SDK8 Render QA、静态审查与扩展包通过。Artifact ID/SHA 见 `docs/ai/WORKLOG.md` 的 #1075 记录。代码基线仍是 `8fc980f`。

重新核对后 R00-01 至 R01-08 均已满足；R00-08 的受控行为已覆盖，真实 Playnite/OS 输入待验。Q/R 当前没有新的依赖满足代码缺口。本机单屏 `\\.\DISPLAY1`、无 Playnite/Worker 进程；R23-04 不在既有 CEF `0x5` 状态重试，R23-05 不绕过 ETW 权限，Q24-03 等第二块真实活动屏。外机 R09 `1/2` 仍缺失败当次源、TRX、test/plugin DLL/PDB 身份；不要求用户重跑，取得材料后先做身份比对。下一步只在这些前置条件变化、收到新的可复现缺陷或明确功能范围时再领代码小批。

## 2026-10-17 #1074 双 SDK 终态与下一准入点

文档提交 `68c178968e535774d7acb68c8c01a67319c20804` 对应 Actions [#1074/run `39039120707`](https://github.com/Nikilua/GameSaveCenter/actions/runs/39039120707) 已终态成功：SDK8.0.423 / SDK10.0.401 两 job 均完成 Release build/test，Core `125/125`、Worker `362/362`、Playnite/WPF 隔离 `125/125` 通过；SDK8 Render QA 和 WPF 静态审查通过，扩展包及双 SDK 诊断已上传。Artifacts 和 SHA 见 `docs/ai/WORKLOG.md` 的 #1074 记录。该文档提交没有改源码，R00/R01 代码 freshness 基线仍为 `8fc980f`。

外机 R09 `1/2` 仍是独立未定位失败；没有同次 checkout、summary/TRX、test/plugin DLL/PDB 身份，不能用本机或 CI 结果覆盖。Round2/3 与 R23-08 最新复扫没有新的依赖满足代码缺口。下一可执行准入条件是外机同次身份材料、新的复现问题或相关环境前置变化；不要要求重跑。真实 Playnite/CEF、OS UIA/IME/读屏、物理 DPI/跨屏、最终呈现帧及获准 ETW/宿主性能仍未验证。

## 2026-10-17 #1073 终态与当前准入复扫

当前 `main` HEAD `199b49381598aeffa362a4154dced74f202180e9` 对应 Actions [#1073/run `39027064950`](https://github.com/Nikilua/GameSaveCenter/actions/runs/39027064950) 已终态成功。SDK8.0.423 job `117380045515` 与 SDK10.0.401 job `117380045495` 均成功；SDK8 完成 Release build/test、Render QA、静态审查与扩展包，SDK10 完成 Release build/test。该提交仅验证文档；R00/R01 freshness 仍绑定代码基线 `8fc980f`。

重新扫描 Round2 `208/208`、Round3 `192/192` 与 R23-08 后，没有新的依赖满足且有明确实现缺口的 Q/R 产品代码项。用户外机 R09 `1/2` 继续作为未定位的真实失败记录：缺该次 summary/TRX/test DLL/PDB/plugin DLL 身份，CI 不能替代外机结果。下一步仅在身份 artifact、新复现或环境条件变化时重新准入；获取 artifact 后先做身份比对，不要求重跑。真实 Playnite/CEF、OS UIA/IME/读屏、物理 DPI/跨屏、最终呈现、ETW/宿主性能仍待验。用户工作树中的既有未跟踪 TRX/TestResults 保留。

## 2026-10-17 #1072 双 SDK 文档检查点终态与外机 R09 断言映射

当前文档检查点的前序 `main` HEAD 为 `6c8c85b0efae4d15996a2c7382255fcbaa8d2a2d`，代码基线为 `8fc980fce5262411fbb16f0299583c34074f7f61`。代码提交 `547efd4badaa462379532c2c0c96eea5c5a5c524` 只扩展 Q06 按钮状态测试；本机 SDK `8.0.423` / VSTest `17.11.1` 的 Playnite 定向 Release `1/1` 通过，不是完整 solution build。#1070/#1071/#1072 对各自精确提交的 Actions 均双 SDK 终态成功。#1072/run `39023752118` 对提交 `6c8c85b0`：SDK8.0.423 job `117370558805` 与 SDK10.0.401 job `117370558697` 的 Release build、Core `125/125`、Worker `362/362`、Playnite source `107` 类与 WPF 隔离 `125/125` 类均通过；SDK8 另有 Render QA、WPF 静态审查、扩展包与 artifact 上传。artifact 身份和外机边界见[R00/R01 当前 main 复核](design/reviews/ui-finesse-round3-20260915/evidence/R00-R01-CURRENT-HEAD-RECHECK-20261017-8FC980F.md)。

用户外机日志仍报告 R09 `1/2`、总体 exit `1`。其中 `Expected Thickness(2) / Actual Thickness(1)`、源第 151 行与历史提交 `e12119bf` 的旧 Chrome `2 DIP` 断言吻合；当前测试已经拆为 Chrome `1 DIP`、ValidationStroke `2 DIP`，源第 151 行是颜色比较。由此可确认外机日志的源码/PDB映射不等于当前测试形态，但外机 HEAD、dirty paths、测试 DLL/PDB 和 plugin DLL 身份缺失，具体根因未确认。#1070 runner 通过不能覆盖这次外机失败；不凭该日志改当前模板或弱化断言。详情见[外机 R09 复核记录](design/reviews/ui-finesse-round3-20260915/evidence/CI-R09-OTHER-MACHINE-FAILURE-RECHECK-20261014/README.md)。

R00/R01 freshness 绑定代码提交 `8fc980f`：`14` 条、`0` 需重跑、`0` 个匹配源码路径，`packageIdentity=not-provided`。后续提交 `9feb88c0` 与 `6c8c85b0` 仅改文档，按 R01-07 不需重建源码 freshness。13 条 MEDIUM toolbar layout risk 仍保留；R23-08 重新准入未发现依赖已满足且有明确代码缺口的 Q/R 项。下一可执行动作是用户方便时比对外机失败同次 `summary.json`、R09 TRX/console 和 test/plugin DLL/PDB 身份；无需重跑。如果仍无法取得，按 R23-08 重做准入，等待新复现或环境前置改变后再选 Q/R。物理鼠标移出、异步命令取消、真实 Playnite、OS UIA/IME、物理 DPI/跨屏、最终呈现帧、ETW/宿主性能仍待验。工作树里既有未跟踪 TRX/TestResults 保留未动。

## 2026-10-17 #1068 终态与下一准入点

`main` 上文档提交 `b14e780daa11a074d63abc381d777c66a8d258a8` 对应 Actions [#1068/run `39010428185`](https://github.com/Nikilua/GameSaveCenter/actions/runs/39010428185) 已终态成功。SDK8.0.423 job `117331623876` 与 SDK10.0.401 job `117331623679` 的 Release build、Core `125/125`、Worker `362/362`、Playnite source `107` 类、WPF 隔离 `125` 类（含 R09）均通过；SDK8 Render QA `0 PROBLEM`、静态审查 `30 XAML / 0 errors / 27 warnings / 177 info`、package/diagnostics 上传成功。Artifact IDs：SDK10 diagnostics `12092898627`、SDK8 diagnostics `12093722541`、package `12093881767`。

R00/R01 freshness 对 `b14e780d` 为 `14` 条、`0` 需重跑、`0` 源路径命中、`2,963` 比较路径，package identity `not-provided`。Round2/3 canonical `192` 项已复扫，当前没有新且依赖满足的产品代码缺口。下一步：有外机 R09 同次身份材料时先比对 summary/TRX/test DLL/PDB/plugin DLL；若无新外部输入，则遇到新可复现问题或环境前置变化时重做准入并选最小 Q/R 小批，不要求用户重跑或回复。用户外机 R09 的 `1/2` 是独立真实失败，不能由 #1068 通过覆盖。真实 Playnite/package-host、物理 DPI/跨屏、OS UIA/IME、最终呈现帧、ETW/宿主性能仍待验。

## 2026-10-17 #1067 终态与本机/CI/外机验证边界

诊断保护代码提交 `26de12257748075e024c61972da16e87fd4ddfce` 对应 Actions #1067/run `39006921277` 已整体终态成功：[GitHub Actions](https://github.com/Nikilua/GameSaveCenter/actions/runs/39006921277)。SDK8.0.423 job `117321161387`、SDK10.0.401 job `117321161211` 均 Release build `0 warning / 0 error`、Core `125/125`、Worker `362/362`、Playnite source `107` 类及 WPF 隔离 `125` 类通过（含 R09）。SDK8 Render QA `0 PROBLEM`；WPF 静态审查 `30 XAML / 0 errors / 27 warnings / 177 info`；`0.6.73.pext`、包和诊断 artifacts 生成/上传成功。Artifact IDs：SDK8 diagnostics `12092696132`、SDK10 diagnostics `12091697203`、package `12092870374`。

本机 build、精确提交的 GitHub runner、用户另一台电脑的实际安装/构建是不同证据。#1067 只证明该 commit 在两种 CI SDK/runner 输入下通过，不代表外机成功。用户本轮再次粘贴的 R09 文本 SHA-256 `F3DDDC6445E0BB1A5E4CD44EEEEC2C2C98834FC8C81482A67E456C5DB5864514` 与已有日志相同；外机 `R09 1/2` 和整体 exit `1` 仍是真实失败。line151 的 `Thickness(2/1)` 不匹配当前 main 同名源 line151 的 Brush 断言；外机同次 `summary.json`、test DLL/PDB 与 plugin DLL identity 仍未获得，故保持未定位，不改焦点样式或断言。详见[R09 外机复核证据](design/reviews/ui-finesse-round3-20260915/evidence/CI-R09-OTHER-MACHINE-FAILURE-RECHECK-20261014/README.md)。

R00/R01 freshness 对 `26de1225` 为 `14 fresh / 0 stale / 0 matched source paths`、2,963 paths、package identity `not-provided`；只检查登记源码路径。R23-08 最新复扫未发现新的依赖已满足 Q/R 产品代码项。下一步在外机身份材料、新可复现问题或环境前置变化时重做准入并挑依赖满足的小批。真实 Playnite/package-host、物理 DPI/跨屏、OS UIA/IME、最终呈现帧、ETW/宿主性能仍待验。

## 2026-10-17 R09 诊断脚本补强（#1067 已收口）

在 `350cdcb1` 基线上，`build-diagnostics.ps1` 尽力把每个 DLL 的相邻 PDB SHA-256/大小/脱敏路径写入 `summary.json`；缺失时为 `null`，被锁/不可读时记录错误类型且保留构建结果。首版提交 `8a895807` 对应 Actions #1066/run `39003320618` 已终态成功。后续提交 `26de1225` 为锁定/不可读 PDB 增加非阻断保护，并由本机合成自测及 #1067/run `39006921277` 双 SDK CI 收口。此工具只增加诊断字段，不定位或覆盖外机真实 R09 失败；仍需同次 summary/TRX/DLL/PDB/plugin 身份。缺失的 `20261014T052440239Z-3fc9f5f1` 文件仍未取得。

## 2026-10-17 最新 CI 状态与待验输入

文档纠偏提交 5475ba7d9744ab107b159a89ef930d535f1f95cb 的 #1064/run 38996324038 已终态成功：SDK10.0.401 job 117289578704、SDK8.0.423 job 117289578557 均在 Windows Server 2025 干净检出上完成 Release build/test；两边 Core 125/125、Worker 362/362、WPF 隔离 125 类通过（包含 R09），SDK8 Render QA、WPF 静态审查、扩展包和 artifact 上传成功。artifacts：SDK10 diagnostics 12088185573、SDK8 diagnostics 12088616683、package 12088477370。它不能证明用户外机的安装/构建输入成功。

用户给出的 GameSaveCenter-build-diagnostics (4).zip 和 GameSaveCenter-sdk10-build-diagnostics (1).zip 是 2026-10-13、sourceCommit c9f9179d9b8d38e506dbb1402ae7030eafebea6c 的不同运行：SDK8 R09 2/2；SDK10 失败在 Worker 取消测试 356/357，未运行 R09 子类。它们不是 2026-10-14 外机目录 20261014T052440239Z-3fc9f5f1。外机错误 line 151 的 Thickness 2/1 是历史测试源码形态，具体 HEAD、dirty paths、test DLL/PDB/plugin DLL 尚缺。当前一键脚本使用每次独立输出目录，因此不先将原因归为旧 bin。待该次 summary.json、R09 TRX/console 与程序集身份可用后再定位；主线继续独立任务，不改生产焦点样式或放宽断言。

## 2026-10-17 当前续跑：Q11-07 双 SDK CI 已收口

Q11-07 代码与证据提交为 `6a909cb329d88af3da83a78446050a83d24ef246`；只在 `R08PageSwitchBehaviorTests` 增加环境变量 opt-in 的 Light/Dark 四个生产缓存页往返离屏截图/几何输出，生产 UI、服务、DTO、命令和导航未改。本机 SDK `9.0.302`/VSTest `17.14.1` 隔离 Release 行为类 `4/4`。测试/插件 DLL/PDB 身份见 `docs/design/reviews/ui-finesse-round3-20260915/evidence/Q11-07-CURRENT-MAIN-VISUAL-RECHECK-20261017/README.md`；本机结果只适用于本机 SDK 和该源输入。

#1061/run `38986851956`（旧提交 `57023ac`）与 #1062/run `38988908489`（精确代码提交 `6a909cb`）均已终态成功。#1062 SDK10.0.401 job `117266648758`、SDK8.0.423 job `117266649011` 均 Release `0 warning / 0 error`、Core `125/125`、Worker `362/362`、WPF 隔离 `125` 类通过；SDK8 另 Render QA `0 PROBLEM`、静态审查 `30 XAML / 0 errors / 27 warnings / 177 info`、扩展包/诊断 artifacts 成功上传。详细日志、artifact ID 和准确边界见 Q11-07 证据包。

文档收口提交 `ee8d6aa8d32da2861167d9d49b28e1f912063a8b` 的 #1063/run `38992929963` 也终态成功：SDK10 job `117279033715` 与 SDK8 job `117279033559` 均通过；SDK8 再次完成 Render QA、静态审查及扩展包上传。#1063 不改变 Q11-07 代码基线。

8 张图是 96-DPI `RenderTargetBitmap`，不是桌面截图、Playnite host、物理 DPI 或 presented frame。Task 选中项不在当前 18-DIP 截图视口；选中 ID 由测试行为断言验证。外机 R09 `1/2` 仍是真实独立失败；缺该次 `summary.json`、HEAD、源和 test/plugin DLL/PDB 身份。本机和 CI 都不能代替它。

阶段状态：自动行为、受控双主题图像与精确提交双 SDK CI 均通过；Q11-07 最终仍因真实 Playnite、有效物理 DPI和用户屏幕呈现待验而未完成。Round2/3 与 R23-08 复扫未发现新的独立代码缺口；下一步在外机 R09 同次诊断 ZIP 可用、新复现问题或环境前置变化时重新准入。用户外机 R09 `1/2` 是独立真实失败，日志目录当前工作区不存在；已请用户方便时附加该目录，主线不等待。未访问真实存档/媒体/云端。

## 2026-10-17 当前 CI 与外机故障边界

当前分支为 `main`。已推送文档检查点 `01e99b6e41c05519a78dfae42a4ad97c6fcf9f1b` 的 #1057/run `38969111355` 终态成功；最后代码提交 `4a98148caf2b0909998824acc73119272fc0cb37` 的 #1056 SDK8.0.423 / SDK10.0.401 两 lane 也成功。它们验证各自 runner 输入，不是用户另一台机器的安装或本机状态证明。

历史 #919/#920 的 SDK10 完整日志已取回：两者各在 `ProductionShellChromeSourceTests` 13 项中 11 通过、2 个活动过渡断言失败；原因是测试只固定应用设置，没有固定可由 Windows 关闭的系统动效偏好。`48b78b3b` 后增加实例级测试 seam 与系统偏好矩阵，生产仍读取真实系统偏好；当前 #1056 双 SDK 通过。详见 [R00-03 历史失败复核](design/reviews/ui-finesse-round3-20260915/evidence/R00-03-SIDEBAR-MOTION-CI-FAILURE-RECHECK-20261017/README.md)。

用户外机 R09 文本 SHA 与既有附件相同：Expected `Thickness(2)` / Actual `Thickness(1)`、第151行是旧 `3f7d0b30` 断言形态，当前 main 在 `f13b9e05` 已拆为 Chrome 1 DIP 与 ValidationStroke 2 DIP。它仍是那次真实失败，不是新复跑；外机源/程序集身份未证实。若得到新失败目录，先比对 `summary.json`、R09 TRX/console、test DLL/PDB 和 plugin DLL 身份，再决定是否改代码。

下一可执行项：在新 R/Q 问题证据或环境前置变化时重做 R23-08 准入并挑依赖已满足的小批。现有边界为 R02-06 需要 Playnite 宿主菜单，R05-03 需要真实翻转呈现帧，R23-05 需要允许的系统跟踪输入；继续遵守 fail-closed，不以离屏/代理数据代替宿主验收。

更新：2026-10-17；分支 `main`；代码提交 `4a98148caf2b0909998824acc73119272fc0cb37`。本轮只修复 Worker 取消回调测试夹具时序，无生产代码变化。本机 SDK8.0.423 官方 Release build `0/0`、Core `125/125`、Worker `361 passed + 1 NotExecuted`、目标取消测试 `50/50`；R09 定向 `2/2`。本机全量 WPF 隔离在 R05 Tooltip `GetCursorPos` 前置条件失败处停止。其后 #1056/run `38962119739` 的 SDK8.0.423 与 SDK10.0.401 Actions 两 lane 均成功，完整 Release build/Core/Worker/Playnite WPF 组通过；SDK8 另 Render QA、静态审查和扩展包成功。证据见[Worker 取消回调与双 SDK 复核包](design/reviews/ui-finesse-round3-20260915/evidence/CI-WORKER-CANCEL-CALLBACK-RECHECK-20261017/README.md)。Q24-04/R00-R01 事实仍见[Q24-04复核包](design/reviews/ui-finesse-round3-20260915/evidence/Q24-04-LOAD-MORE-KEYBOARD-RECHECK-20261017/README.md)。

**当前 CI 结论：** #1056/run `38962119739` 对提交 `4a98148c` 已整体终态成功。SDK8 job `117179503173`、SDK10.0.401 job `117179503250` 均 Release `0/0`、Core `125/125`、Worker `362/362`、Playnite source `107` 类和 WPF 隔离 `125` 类通过；SDK8 另 `render-qa OK`、静态审查 `30 XAML / 0 errors / 27 warnings / 177 info`、扩展包生成与上传成功。#1055 的 SDK8 package 重跑失败在后续提交复现并修正；#1051 历史失败及 #1052–#1056 的各自输入仍按历史事实保留。该 CI 结果只证明 GitHub runner 构建输入通过，不能覆盖另一台机器的失败。

用户外机 R09 失败仍真实存在：Core `125/125`、Worker `357/357`、R09 `1/2`、整流程 exit `1`。line151 的 `Thickness(2/1)` 与当前源码 line151 颜色断言不匹配，说明测试源或配套 PDB/程序集输入至少一项不同；具体 checkout/DLL/PDB/脚本来源仍未知。外机、本机官方隔离都报告116个 WPF 类，但 #1055 同提交 SDK8 GitHub log 报125，类计数差不能单独定位根因。COM 收尾异常发生在断言失败之后，不解释厚度值。SDK9 本机定向和 #1047/#1053/#1054 通过均不覆盖外机错误。外机诊断目录不在当前工作区，取得同次 `summary.json`/R09 TRX/DLL-PDB 身份后直接分析，不要求用户重跑。

下一可执行动作：Round2 208 项、Round3 192 项和 R23-08 准入已重新扫描，没有发现新的可独立实施 Q/R 代码缺口；当前只读快照无可见 Playnite/Worker 进程且只有一块活动屏。用户外机 R09 的摘要文本与先前附件 SHA 相同，仍需那次诊断 artifact 中的 summary/TRX/test DLL/PDB/plugin DLL 身份才能定位；若 artifact 后续可用，先做身份比对，不要求重跑。否则等环境前置变化或任务表出现新的具体证据缺口，再按小批继续。真实 Playnite/package-host、物理键盘/屏/读屏、完整页面阅读顺序与视觉仍未验；CEF 权限、ETW/真实呈现保留外部边界。未绕过权限或修改真实存档/媒体/云端。
## 2026-10-15 R12-03 当前 main 行为复核

- 现有 `PathRemapService`、DTO、隔离索引与生产 `MaintenanceView` 已满足目标路径核对方向；没有重建业务服务或改生产 XAML。
- Playnite 测试实际加载生产 `MaintenanceView`：展开父级维护操作后验证 80 条列表、有限高度、Recycling、末行未实例化，以及长原/目标路径完整选择和 Copy `CanExecute`。Worker `PathRemapServiceTests 4/4` 覆盖异盘/相似根、确认门禁、缺失目标及索引/文件无写入。
- 自动证据与具体 SHA、TRX、未验边界见[R12-03 复核包](design/reviews/ui-finesse-round3-20260915/evidence/R12-03-CURRENT-MAIN-RECHECK-20261015/README.md)。本次 WPF 测试初跑发现夹具未展开“更多维护操作”Expander，修正的是测试选择状态，未改生产实现。最终 `3/3` 与 `4/4` 通过。
- 下一项 Q24-04 键盘次序完整业务状态行为补证；Q24-03 第二显示器及真实 Playnite/OS 输入仍保持外部待验。

## 2026-10-13 #965 CI 布局测试宿主修正

- 用户提供的 ZIP 哈希与 Actions artifact 一致。CI 实际 SDK `8.0.423`，构建 `0 warning / 0 error`；R08Numeric `5/5`。整次失败在两项 WPF 布局测试的 Light/Dark 实例（收件箱中心差 `42 DIP`；Settings 壳宽实测 `952 DIP`，测试却要求 `1320–1360 DIP`）。完整观察与摘要见上述证据包。
- 两项测试现以显式 Grid 逻辑宿主设置实际测量尺寸，保留原有行为与负例；本机隔离 SDK8.0.423 下 Release solution `0/0`、布局类 `54/54`。真实 host render、窗口物理面积、物理 DPI/跨屏未验。
- 下一步：提交此阶段（仅测试、证据、当前事实文档），推送 main，追踪对应 Actions 到成功或失败终态；随后先重跑 freshness 并复核 R00/R01。若 CI 再失败，先读完整日志再改。

## 2026-10-13 R00-03 / R00-04 当前 main freshness 复核

- Release SDK `8.0.423` 构建 `0 warning / 0 error`、XAML `24/24`，Playnite `net462`、测试 `net472`；定向动画、overlay、Dashboard焦点与2000项搜索行为共 `25/25`。搜索30/30不同查询改变结果集，p50/p95/max `46/63/75 ms`，超时负例通过。TRX、原始查询与freshness报告见[R00-03/R00-04复核包](design/reviews/ui-finesse-round3-20260915/evidence/R00-03-04-CURRENT-MAIN-RECHECK-20261013/README.md)。
- R00-03命中源变化为Dashboard测试构造/override seam（默认生产路径仍使用设置值）；R00-04命中源变化仅是Shell XAML Tooltip BetweenShowDelay。R01及其余12项没有命中本轮路径，本次未重跑。baseline freshness `14/14`；package identity未提供。
- Actions #953 docs-only run 最近仍在运行；#952代码run exit1但日志/根因不可读，不据此盲改。下一项先审查R06-05现有能力与完成条件。真实Playnite、OS UIA/Narrator/IME、物理DPI/多屏、最终呈现帧、ETW和宿主性能未验。
## 2026-10-13 R06-04 当前 main 复制快捷键行为复核

- 复用 `afe4aa55` 已实现的共享 `DataGridClipboardBehavior`、五类 profile 和凭据脱敏。本轮以 main `e277a804bd4774cd32ad0bde0dfe2b8f76bc3308` 为源码基线，仅添加 modifiers 测试 seam 与一项 WPF routed-event 行为测试。
- 本机隔离 SDK `8.0.423`；官方 Release build `0 warning / 0 error`、XAML `24/24`，Playnite `net462`、测试 `net472`。`R06ClipboardBehaviorTests 5/5`、`R22CopyFeedbackBehaviorTests 2/2`，0 失败/跳过；`python scripts/validate-source.py` 与 `git diff --check` 通过。
- 对实际生产 DataGrid 触发 `PreviewKeyDown` routed event，验证 Ctrl+C 复制选中行、Ctrl+Shift+C 复制当前单元格，并测试 Ctrl+Alt+C、Ctrl+X、解绑后 Ctrl+C 与无选择负例。既有测试继续覆盖显示顺序、稳定 TSV、稳定 ID 去重、完整原值和凭据脱敏。详情、源码/DLL SHA/MVID 与脱敏 TRX 见[R06-04 当前 main 复核包](design/reviews/ui-finesse-round3-20260915/evidence/R06-04-CURRENT-MAIN-RECHECK-20261013/README.md)。
- modifiers 经内部测试 seam 注入，clipboard 使用 fake setter；受控 WPF 路由不代表真实 OS 键盘、系统剪贴板或 Playnite 输入。未改布局、主题、DTO 或业务动作；历史双主题 RenderHarness 357 PNG 仍绑定 `afe4aa55`。真实 OS 剪贴板占用、宿主快捷键冲突、IME、UIA/Narrator、物理 DPI/跨屏和宿主性能仍待验。
- #951（`38306094571`，commit `2f546d06`）完整 log SHA-256 `96BCAC239C2E6BB25DA54E725319FA9AB6EC6964C3662D2C4AFAAB0A266406DE`，CI SDK `8.0.423`、Windows `10.0.26100`；Q14 类通过，后续 R05 Tooltip dwell 测试 expected1/actual0。已定位本机旧夹具会出现“系统指针到位但 WPF 未命中”；新测试夹具置顶/激活并有界等待实际 hover，本机连续两轮 `2/2`。当前测试修改与脱敏证据待 commit/push，下一 run 需跟到终态；成功后先按用户要求复核 R00/R01，再继续 Q/R。

## 2026-10-13 R06-03 当前 main 选中/焦点行为复核

- 复核基线为 main `fdeeec8a9d3a7742a63ccbee21c55a50752326c8`，复用共享 `DataGridRow`、`ListBoxItem`、现有 DTO 与绑定。本轮只增加一项生产 Task 页面行为测试；未改生产资源、命令或 DTO。
- 本机隔离 SDK `8.0.423`，官方 `scripts/build.ps1 -Configuration Release -SkipTests` Release `0 warning / 0 error`、XAML `24/24`，Playnite `net462`、测试 `net472`。R06Selection `2/2`；四个生产表格 Light/Dark 选中/焦点/禁用几何 `1/1`；Task Light/Dark hover 进出、错误徽章命中与取消命令 UIA Invoke `1/1`；共享 DataGrid/ListBox 资源契约 `2/2`。
- 新行为探针使用 fake Cancel 命令与合成 Failed/Running Task DTO；通过受控 `MouseDevice.ChangeMouseOver` 产生 WPF hover/leave 状态，检查生产 RowBackground 颜色变化；selected Failed row 实际测 `InputHitTest` 仍落到状态徽章，并确认终态取消按钮禁用；选中 Running row 后用 AutomationPeer Invoke 触发真实 Button Click 与 fake command。没有用源码断言代替状态/事件行为。
- 测试源码 SHA-256 `663FF65E6EDF569D05D51D002C45C74D4D125AA2F281617F02BD8081AA84B3FC`；插件 DLL SHA/MVID `A486B9B34CFB5614E24797F39E2D09CEBFAE51E251299F0F4C5EC8A67AA1BF50` / `354dc807-4006-4a7d-b9ef-59dc034f3420`；测试 DLL SHA/MVID `CB3F3FB068EDAF7E880F146AF892769D4384448F34AEB0DA1AB62FD3AAC0B148` / `d3eadb88-2bc6-470c-8ab5-6d0053b8c5fd`。四份脱敏 TRX、SHA 和限制见[R06-03复核包](design/reviews/ui-finesse-round3-20260915/evidence/R06-03-CURRENT-MAIN-RECHECK-20261013/README.md)。
- WPF hover 是受控 MouseDevice 状态，不代表实际 OS 鼠标；一次 `SetCursorPos` 尝试未令测试行进入 `IsMouseOver`，未作为通过证据，原因未知。没有重跑 RenderHarness 或新截图；历史截图仍绑定 `d83c7378`。真实 Playnite 输入、UIA/Narrator、物理 DPI/跨屏、最终呈现帧、ETW/宿主性能未验。
- 后续 #947–#950 均已终止失败，其中 #949/#950 的完整日志确认 Q14 compact 断言 Expected False/Actual True；完整证据与本机修正见下一节 R06-04。用户指定 #919/#920 实际运行 SDK `10.0.401`，两项侧栏 transition 测试失败；当前 main 对应类本机 SDK8 `22/22`，尚无当前分支 SDK10 复核。

## 2026-10-13 R06-02 当前 main 排序行为复核

- R06-02 实现及测试源码当前与 clean-main `3d83d38f` 无差异；本轮复核身份为 `90454586d702f6a2b413bfcc386ac599424f8bc1`，无生产/测试源码改动。
- 隔离 SDK `8.0.423` Release rebuild `0 warning / 0 error`、XAML `24/24`，定向 `R06SortingBehaviorTests 7/7`。首次复用 `afade3cd` DLL 被源码身份保护拦下，随后从当前 HEAD 重建；失败身份试次不纳入通过数。排序/unknown/刷新/实际列头/失效视图负例、源/DLL SHA/MVID 和 TRX 见[R06-02复核包](design/reviews/ui-finesse-round3-20260915/evidence/R06-02-CURRENT-MAIN-RECHECK-20261013/README.md)。
- 既有双主题 RenderHarness 图绑定 `c577afc5`；当前只补当前源码行为证据，没有重跑渲染或将旧图冒充新截图。合成 DTO/隔离 CollectionView/STA；真实 Playnite、UIA/Narrator、物理 DPI/多屏、presented frame、ETW/宿主性能未验。
- Actions #947（`38295749414`，commit `90454586`）截至2026-10-12 19:24 UTC 仍为 In progress；job 页提示登录查看日志，实际 runner SDK未知。CI目标 SDK `10.0.401` 与本机 `8.0.423` 分开记录。此前 #946 failure 日志/artifact匿名HTTP403、artifact内容不可读，根因未知，不按摘要盲改。
- 当时下一项：R06-03 选中焦点区分（现已完成当前 main 行为复核）。

## 2026-10-13 R06-01 列宽用户记忆当前 main 复核

- 当前 main `afade3cd39eab31de97f204aa76e9dc590ba3083` 已包含 R06-01 实现；复用既有 `GameSaveCenterSettings.DataGridColumnWidths` 和 `DataGridColumnLayoutController`，本轮无生产代码或测试改动。
- 本机 SDK `8.0.423` 官方 Release rebuild `0 warning / 0 error`、XAML `24/24`；当前 `R06ColumnWidthPersistenceBehaviorTests 6/6`。第六条验证 Task Queue 稳定列键逐项匹配生产 DataGrid 列定义。当前 source/DLL SHA、TRX 和边界见[R06-01当前复核包](design/reviews/ui-finesse-round3-20260915/evidence/R06-01-CURRENT-MAIN-RECHECK-20261013/README.md)。
- 原双主题 RenderHarness/代表图仍绑定实现提交 `75a6e6d8`，本轮没有重跑渲染。测试仅用隔离 STA/合成 DataGrid/设置对象；不等价真实 Playnite 进程重启、用户拖拽、物理 DPI/跨屏、UIA/Narrator、presented frame、ETW或宿主性能。
- Actions #946 对 `afade3cd` 终态 failure；公共页面只给出“编译与测试”exit1和Node.js弃用warning，完整日志与artifact API匿名 HTTP403，artifact内容不可读。失败原因与CI SDK未知，不凭退出码推断。
- 下一项：R06-02 排序提示与稳定性；先检查当前 main 相关实现/测试身份，复用已有代码与历史证据。

## 2026-10-13 R05-07 Tooltip 时序当前 main 复核

- 发现根节点 `ToolTipService` 附加值不会自动应用到其子 owner；此外 `BetweenShowDelay=100` 允许刚显示过 tooltip 后快速移动到下一项时再次立即打开。复用并扩展现有 `GscToolTipBehavior`，通过继承 timing scope 对默认后代应用根级 `350/0`，保留 owner 显式值；壳层、设置页、Dashboard 根值统一 `350/0`。
- 当前工作树 Release build (SDK `8.0.423`) `0 warning / 0 error`、XAML `24/24`；Tooltip `2/2`、Popup lifecycle `1/1`、Popup boundary `2/2`、focus boundary `5/5`、source contracts `24/24`，总计 `34/34`。源码 validator、`git diff --check` 通过；WPF 静态审查 `0 errors/29 warnings/177 info`。长路径 Wrap、Esc 关闭保留焦点、实际鼠标快速扫过正负例、动态 owner 和显式时序覆盖见[R05-07证据包](design/reviews/ui-finesse-round3-20260915/evidence/R05-07-CURRENT-MAIN-RECHECK-20261013/README.md)。
- 用户指定 run #920（`36677346317`）现为 failure；提交 `afade3cd` 对应 run #946（`38294361061`）亦 failure，4m18s；公开步骤“编译与测试”exit1，artifact 239 KB / SHA-256 `083b3f72bcacb1fdd36c413517d075fe5f27a921d1fb79024ad13882e3cc2cf7`。匿名 run/log/artifact API HTTP403，完整日志和artifact内容不可读；失败命令、根因与实际 runner SDK未知，不凭退出码盲修。本机 SDK8不替代目标 CI SDK10.0.401。
- 没有启动真实 Playnite或加载完整 Dashboard。OS UIA/Narrator、物理 DPI/多屏边缘放置、呈现帧、ETW、宿主性能未验；全量 WPF 尝试中途停止在第19/114类，不计通过。下一项 R06-02 排序提示与稳定性，先核对当前 main 排序实现及测试。

## 2026-10-13 R05-04 当前 main 多选摘要复核

- 在 main 父基线 `903525becdb679e9a4aae7bb04e73c98c1cb25dc` 上复用已有生产多选摘要，没有改生产 UI/VM/命令/DTO。原清空测试没有实际挂接 `MediaInboxMode`，本次补强 fixture：生产清空处理器清理当前“已忽略”可见与隐藏 ID、保留“待归类”集合，ViewModel 与 ComboBox 模式保持原值。
- 固定本机 SDK `8.0.423` 下完整 Release solution build `0/0`，定向 `R05MultiSelectionSummaryBehaviorTests 3/3`；源校验与 diff check 通过。确切 TRX、源码与程序集身份见[R05-04 当前复核包](design/reviews/ui-finesse-round3-20260915/evidence/R05-04-CURRENT-MAIN-RECHECK-20261013/README.md)。没有生产视觉变化，未重跑 RenderHarness。
- #941 (`38279606113`, `1c39e909`) failure，8m31s；#942 (`38281199307`, `903525be`) failure，9m00s。job 页面显示登录后可看 logs；匿名 logs/artifacts API 403 rate limit。根因、失败步骤、实际 CI SDK 未知；不得按 exit code 猜修。本机 SDK8不替代用户要求单独跟踪的CI SDK10.0.401。新测试 fixture 与上述 CI 根因无关，未据其失败状态更改生产实现。
- 未运行真实 Playnite，也未访问真实媒体/存档/云端。OS UIA/Narrator/IME、物理DPI/多屏、呈现帧、ETW/宿主性能仍未验证。下一项 R05-05 当前 main 适用性核验。

## 2026-10-13 R05-05 当前 main 三态复选框适用性复核

- main `fbf504d2a7aabcd322c3c735959a31c7e1679fc9` 上，媒体批量仍由 Extended DataGrid + `SelectedItems` 表达；显式三态样例只存在于开发校对页。共享模板的 `IndeterminateMark` 和源字符串测试不是集合/Space/UIA 行为证据，R05-05 维持不适用。XAML `24/24`、SDK8 Release build `0/0`、源契约 `24/24`；脱敏 TRX 与源文件 SHA 见[R05-05 复核包](design/reviews/ui-finesse-round3-20260915/evidence/R05-05-CURRENT-MAIN-RECHECK-20261013/README.md)。
- #943 终态 failure；摘要标明“编译与测试”exit1，run `38284177732`、job `114928442567`。artifact `11762189156` 477 KB，SHA-256 `bb2ffc75a4f111adffa061f46440af303131d14bfd6b52f2d6642b6b9a76176d`。页面提示登录查看完整日志；匿名 logs/artifacts API HTTP403，CI SDK和根因仍未知，不凭摘要猜修。用户要求跟踪的CI SDK10.0.401与本机8.0.423分开记录。
- 没有启动真实 Playnite、OS Space 输入或触碰真实数据；UIA/Narrator、物理 DPI/跨屏、presented frame、ETW、宿主性能仍待验。下一项 R05-06 当前 main 开关模型、视觉、持久化和回滚行为复核。

## 2026-10-13 R05-06 当前 main 开关保存语义复核

- main `0fcb44f851257504d867401dab92a74b3807899a` 已有完整设置值/显示/保存/回滚实现；本轮复用现有 DTO、ToggleSwitch、Portable JSON 与 R04-08 反馈状态机，只补 `R05TogglePersistenceBehaviorTests` 同值重复赋值负例，不改生产实现。
- 本机隔离 SDK `8.0.423` 官方 Release build `0/0`、XAML `24/24`；开关、保存反馈、草稿生命周期与源契约定向 `28/28`。实际覆盖和源码/程序集/TRX SHA 见[R05-06 当前 main 复核包](design/reviews/ui-finesse-round3-20260915/evidence/R05-06-CURRENT-MAIN-RECHECK-20261013/README.md)。
- #944（run `38286603033`，commit `0fcb44f8`）failure，7m22s；公开页面 annotation 只有 job exit1，需登录看完整日志，匿名日志 API HTTP403。失败命令/断言、实际 CI SDK和根因未证实；页面 artifact 摘要可见，但内容不可读。不凭摘要盲改，本机 SDK8 不替代待核 CI SDK10.0.401。
- 合成设置/隔离路径；没有真实 Playnite、原生 MessageBox、Worker 故障注入、OS UIA/Narrator/IME、物理 DPI/多屏、presented frame、ETW或宿主性能证据。下一项 R05-07 Tooltip 时序当前 main 行为复核。

## 2026-10-13 R05-01/02 当前 main 提交后复核与 Actions 检查点

- 推送的 main commit 为 `1c39e909856faa736b32224ee196ef0bac6ca460`。隔离 SDK `8.0.423` 下 Release 测试构建插件 `net462` 与测试 `net472`；`R05FocusBoundaryBehaviorTests`、`R05OptionVirtualizationBehaviorTests`、`R21FocusVisualRegressionBehaviorTests` 合计 `11/11`，VSTest exit0。TRX SHA-256 `DE45C3F9462F44665BDCD2F068E00630377C413D8669B54F4944F3E988312554`；测试 DLL SHA/MVID `9A509F12BBA20BD826ECC3D900DFD21752F0AAA498B9E10A7BE1CF683C52F063` / `8c8895de-7c96-4fe3-bdcb-fc0455c400e4`，插件 DLL SHA/MVID `8EB2BCE95E6959F3F4F794B26E1CE565CD59ADEF86F4A5B4EEB29133615E7F33` / `0477b734-38ce-4897-8ea4-6bb904b4d2ec`；测试宿主 .NET Framework `4.8.9181.0`。
- Dashboard 行为证据由最小 STA WPF fixture 调用生产确认处理器并通过 routed Click 走生产取消处理器；覆盖焦点进入、Tab/Shift+Tab 环绕、减少动效即时关闭、240ms 动画关闭期间焦点仍留在 overlay、取消后回到合成触发器。XML 检查另核对生产 XAML 的 Cancel/Confirm Click 接线。fixture 没有加载完整 Dashboard XAML 或 Playnite 宿主。
- `python scripts/validate-source.py` 通过，`git diff --check` 通过（仍打印测试源码 CRLF 提示）。进程退出时输出三条 WPF TextServicesHost/TextStore `InvalidComObjectException` 清理异常；测试为 `11/11`、exit0，异常根因未知。用 PowerShell 清理本轮试验 TRX 的命令被执行策略拒绝，相关文件保留在 evidence 本地目录，未尝试其他删除路径。
- Actions #940 (`38274288024`, commit `746eaf6a`) 终态 failure，job `114895863386` 耗时10m30s；日志 API 返回403 `Must have admin rights to Repository.`，根因未知。#941 和 #942 当前都已失败，具体状态见本交接顶部 R05-04 段；当时实际 runner SDK均未由可读日志证实。用户跟踪 CI SDK `10.0.401`；本机 SDK `8.0.423` 分开记录。真实 Playnite、完整 Dashboard XAML 加载、IME/UIA/Narrator、物理 DPI/跨屏、翻转呈现帧与宿主性能仍待验。
- 用户补充的旧检查点 `77de7f450431d267026ce2169aa30525b18bf528` 对应 Actions `36677346317`（#920），现已终态 failure，7m04s 后“编译、测试与打包”exit1；job 页要求登录，完整日志下载 HTTP403，根因未知。此状态属于早于当前 main `746eaf6a` 的历史提交，不替代 #940 或本轮新 run。
- 用户要求优先取得的旧 run `36675309812`（#919，commit `a6b6dfc`）也已终态 failure，总耗时13m02s，“编译与测试”步骤exit1。公开 job 展开仅有加载失败/登录提示，完整日志下载 HTTP403；根因未知，没有日志前不基于 exit code 猜测修复。

## 2026-10-12 R04-03 本机复核与最新已推送 CI

- 最近已推送基线为 main `e952c414a3941491543ecf558f6f6ab2a68bbf6e`。R04-03 测试工作树基于该源码/测试基线并含本阶段关闭确认 test seam 与行为测试；插件 net462、测试 net472 定向构建及 `SettingsDraftLifecycleBehaviorTests + PortableSettingsTests + SettingsValidationSourceTests` 为 `12/12`。详细 TRX、程序集身份和范围见[R04-03 当前 main 补充证据](design/reviews/ui-finesse-round3-20260915/evidence/R04-03-CURRENT-MAIN-RECHECK-20261012/README.md)。未跑完整 Release/RenderHarness，也未修改 XAML/布局。
- 最新已推送 run `38270923668`（#939，commit `e952c414`，job `114884678634`）终态 failure：7m11s 后“编译与测试”exit 1；Node.js 20→24 弃用警告；artifact `GameSaveCenter-build-diagnostics` 478 KB、SHA-256 `660a09c2217195c1e1db44d96887d4f3c674c32f0c02bb3a0385e03dcafc29dc`。GitHub job 页面要求登录，run/job logs 与 artifact API 返回 HTTP403，未取得完整日志或根因，不凭退出码盲修。
- 本机隔离 SDK `8.0.423` 与用户任务补充要求跟踪的 CI SDK `10.0.401` 分开记录；#939 实际 SDK 尚未通过日志核实。仓库 workflow 通过 global.json 选择 `8.0.423`，与用户补充信息有待核差，本机结果不替代 CI。
- R04-03 的“否”路径通过实际 STA WPF `Window.Closing` 事件保留草稿并把键盘焦点恢复到编辑框；“是”路径才调用现有 `CancelEdit` 并关闭。test seam 默认仍走原生 MessageBox。真实 Playnite 原生确认框、保存/Worker 应用与宿主关闭时序仍待验。R04-04 至 R04-08 已有账本证据，下一项 R05-01 当前 main 复核。
- 使用合成设置、fake Worker 和隔离目录；未碰真实存档/媒体/云端。Narrator/UIA、物理 DPI/跨屏、最终 presented frame、ETW 与宿主性能仍未验证。

## 2026-10-12 早期检查点（前序记录）

- R02-08 当前 main 行为测试 `4/4`，source TRX、Light/Dark Save 动作文案截图及 CloudQueue 页面上下文图已归档；RenderHarness `372` 图 `render-qa OK`。插件文案行为满足，真实 Playnite 与云端/恢复操作未执行。[证据包](design/reviews/ui-finesse-round3-20260915/evidence/R02-08-CURRENT-MAIN-RECHECK-20261012/README.md)
- 本轮 build diagnostics 及 `D:\GameSaveCenterTools` 下 build/render 输出已请求按精确路径清理，但执行器拒绝 PowerShell `Remove-Item`；它们仍留在本机且未纳入提交，没有尝试其他删除路径。
- picker Dispatcher 修复提交 `f13b9e05de0cf502ac61e97b0fbad8433b339b3f` 已推送 `main`。无 `SynchronizationContext` 的 STA 旧实现线程负例失败；修复后的 R05 picker 类 `5/5`。前一候选完整 Release/WPF 脚本在本机 SDK `8.0.423` 下 exit `0`（XAML24/24、0 warning/error、合计1550 passed/67 skipped/0 failed），其构建诊断来自 e12119b 加三项 dirty 源码/测试；不能称为 clean post-commit 全量身份。
- 本次对确切提交 f13b9e05 的 R00/R01 定向复核 `40/40`，RenderHarness 0 warning/error；媒体几何与工具栏负例探针均通过，证据身份、SHA/MVID、原始30搜索样本见[R00/R01复核包](design/reviews/ui-finesse-round3-20260915/evidence/R00-R01-CURRENT-RECHECK-20261012/README.md)。freshness 已校正为14 fresh/0 stale；包未构建，package identity 未提供。
- 当前 Actions run `38222818374`（run930）已终态 failure，失败步骤“编译与测试”。CI workflow SDK10.0.401与本机 SDK8.0.423分开记录。下载完整日志API返回403 `Must have admin rights to Repository.`；artifact列表可读但下载返回401，根因未知。不得按退出码猜测或盲改；需取得有权限的完整日志后复现。
- 文档证据提交 `da6388e814309825141fb530ecda702cb7e11eab` 对应 run `38226955461`（run931）已终态 failure，失败步骤仍为“编译与测试”，SDK10.0.401。完整日志 HTTP403；diagnostic artifact ID `11735869371`（488,867 bytes）下载 HTTP401。根因未知，尚无失败命令/断言/堆栈，不凭 exit code 盲改。
- R02-03 复验已提交 `a2144083`；随后当前 main `a21440834865551cdb6894830548af51ad1d8e78` 的 Release 构建 SDK8.0.423 `0/0`、XAML24/24，R02-04 STA 几何测试 `7/7`，16/20 DIP 图标间距各8 DIP、中心差0；双主题 RenderHarness `372` 图 `render-qa OK`，Save 1040×700 两张截图已核对并归档。`validate-source.py` 通过，WPF静态审查36 XAML `0 errors/29 warnings/177 info`。该复验未改生产 UI。
- `a2144083` 对应 Actions run `38244963620` 已失败于“编译与测试”，页面仅显示 `Process completed with exit code 1`。CI SDK10.0.401；未认证 API rate limit HTTP403，GitHub job 页完整日志要求登录，diagnostic artifact `11745496487`（478 KB，SHA-256 `11de81935473ce3da60739d481c768eba2af589d2c76cc819cf3977fd4daea1e`）下载路由404。根因未知，不按退出码修复。
- `90099a09` 对应最新 Actions run `38247748056` 也终态 failure 于“编译与测试”，页面只有 `Process completed with exit code 1`。CI SDK10.0.401；未认证 Jobs/log API rate-limit HTTP403；diagnostic artifact `11747310690`（479 KB，SHA-256 `8586bcace066ca779c72dbf9fbea1843c19a49133d619b9a6000e6e8dc6e79c5`）下载路由404。失败命令、断言、堆栈未知，不按退出码猜修。
- docs/evidence commit `3df542af` 的 Actions run `38249983091`（#934）已终态 failure 于“编译与测试”；SDK安装、结构、诊断自测及SDK基线步骤成功，渲染/静态审查/打包跳过。CI SDK10.0.401；日志endpoint HTTP403；artifact `11747469284`（488,428 bytes，SHA-256 `662aba958e53e7a6d8ccd837a319fd93e8df91d2309f7977b0af1a84935f79fa`）下载HTTP401，根因未知。[run #934](https://github.com/Nikilua/GameSaveCenter/actions/runs/38249983091)
- main `4d166f017dcba8fbb07980ec21b690267b9ff377` 对应 run `38253621689`（#935，job `114825925174`）已终态 failure，耗时9m39s，失败步骤“编译与测试”exit1。CI SDK10.0.401；job logs HTTP403，artifact `11750360097`（478 KB，SHA-256 `805b8eff2797816cf4b8f0fded68de024da80f3dc585993c02373be29e8ef46c`）下载HTTP401。失败命令/断言/堆栈不可读，根因未知，不盲改。[run #935](https://github.com/Nikilua/GameSaveCenter/actions/runs/38253621689)
- 当前文档/evidence提交 `8e71feb41aeb20738aa80f0cbb5d05d0c6aeb0af` 对应 run `38262296773`（#936，job `114855606547`）终态 failure，耗时6m19s，“编译与测试”exit1。CI SDK10.0.401；logs API403 rate limit，job页要求登录；artifact `11752913387`、476 KB、SHA-256 `d78fb86cee5d81520fa81cebe65434cded562c18bd6fda46af0a91b8081bb021`，匿名suite路由404。根因未知，不能盲改。[run #936](https://github.com/Nikilua/GameSaveCenter/actions/runs/38262296773)
- 安装前本机只发现SDK9.0.302；仓库要求SDK8.0.423且 `rollForward=disable`。对 `3df542af` 的本机构建在sdk-baseline预检停止，未编译/测试；`validate-source.py`通过。2026-10-12后由官方 `dotnet-install.ps1` 将 SDK8.0.423 安装到隔离目录，临时前置进程PATH，系统PATH未改；clean main `4d166f01` Release 全量 `1560 passed/57 skipped/0 failed`。这不替代CI SDK10。
- R02-05 当前 main `90099a09104677708a5829cf7e6a5d22b6b414ff` 已重建 Release `0/0`、XAML24/24；生产资源 STA 几何命中测试 `2/2`，包含6 DIP间距负例、中心命中独立按钮及82 DIP换行；双主题RenderHarness `372` 图 `render-qa OK`，已归档Media 1040×700浅/深截图。源码门禁通过，WPF静态审查36 XAML `0 errors/29 warnings/177 info`。没有生产UI变更。
- R02-08 当前 main `4d166f01` 文案行为 `4/4`，全量 Release `1560/57/0`、双主题 RenderHarness `372` 图通过，TRX/截图/身份见当前复验包。R03-01 当前 main `8e71feb4` 的 GlyphRun 行为证据和 `TypographyDiagnosticsTests 11/11` 已补；探针/测试程序集身份及旧 DLL 负例见复核包。下一项 R04-01 当前 main 行为类 `6/6` 已复跑，证据待同步。R02-06 仅在 ENV-001 前置变化后重跑 fail-closed 宿主预检；真实 Windows IME 候选 UI/Playnite 输入链仍未验；Q06/R08用户原始失败日志与DLL identity仍缺。
- `.tmp/r02-03-current-recheck-20261012`、`.tmp/r02-04-current-main-20261012`、`.tmp/r02-05-current-main-20261012` 和 `artifacts/build-diagnostics` 下本轮诊断目录均已确认是仓库临时输出，所需证据已复制至 docs；递归清理请求被执行器拒绝，暂留本机。最新SDK预检诊断目录为 `artifacts/build-diagnostics/20261012T123814433Z-853a4720`，未提交。SDK下载中断后留下的空工具目标 `D:\GameSaveCenterTools\dotnet-sdk-8.0.423`，其精确非递归清理也被执行器拒绝。没有改走其他删除路径。
- Actions 权限受限期间继续不依赖该日志的独立 Q/R 小批次，不把 CI 标绿。CLOSE-HOST-01 仍受 ENV-001 限制；Q06/R08 用户原始失败日志与 DLL identity 仍缺。真实 Playnite、物理 DPI、IME/UIA、ETW 和最终呈现帧均未验。

## 2026-10-07共享UI阶段检查点（历史记录）

输入错误覆盖描边、实际Arrange行距和共享复合按钮对齐已修复；联合专项64/64、焦点可见获焦/紧凑负例4/4、完整render/source/XAML通过，Core125/Worker357/source470 passed/18原有skip。前两轮全量R02/R05失败、旧DLL/同candidate对照及干预均保留，未放宽原断言。

第三轮完整入口前36类WPF含Q14/R02/R05焦点通过，第37类R05OptionVirtualizationBehaviorTests删除回退期望Game 0000、实际Game 0020，2 passed/1 failed，后77类未执行。旧clean c35与同candidate独立均3/3；新增CLOSE-PICKER-01，先受控核对排序/20ms防抖刷新线程及集合重建，尚不归因具体修改或改断言。UI阶段源码/证据单独commit/push，完整门禁和任务仍IN_PROGRESS；下一阶段构建必须使用提交后的真实HEAD，不能把c35 dirty DLL冒充新提交。

c35 runner两项自测/SDK8.0.423已实际验证，失败artifact已取得。独立render-qa未注入env时MSBuild身份unknown已实际查询，当前render显式注入c35并核对DLL；后续修脚本注入/恢复。共享模板另命中R00-01-02/R00-05，共10项补证，baseline不改。证据：[共享UI阶段](ai/evidence/close-wrap-20261007/README.md)。
## 本轮完成

- global.json与CI固定SDK8.0.423/disable，C#12.0，构建和独立runner验证实际选择；PS5.1/7真实缺失旧SDK失败、原latestMajor对照返回8.0.423通过。Release0/0、Core125/Worker357/source470通过；完整WPF、runner与包门禁仍须按最新终态签收，SDK/CI任务不关闭。
- run37565955357/37566483862已取得终态与always上传产物；SDK10侧栏22/22，默认偏好ClientAreaAnimation=false；实际Q14错误态36→37 DIP失败。STA测量确认错误边框参与布局，独立双主题654 DIP边距失败和620/660正例均已取得。
- 补修诊断器多个PATH同名程序拼接导致启动失败；两个不同原生程序夹具在PS5.1/7验证首路径优先级，finally恢复PATH。前后诊断保留；无业务/UI修复或版本变化。

## 前阶段已记录事实（历史）

- CI诊断已接入实际native退出码、独立console/TRX、SDK/源码hash/DLL身份及always上传；PS5.1/7受控失败、stderr、缺失程序和脱敏自测通过。生产默认系统动效策略保留，实例内测试输入覆盖8组合；侧栏22/22，source470/18，Core125/125。
- 本轮WPF前23类通过，第24类Q14先在错误态高度36→37 DIP失败，后89类未执行；没有运行到原654 DIP边距断言。CI恢复仍未验，不关闭CLOSE-CI-01。新增受影响R00-03/R01-01/R01-04须跟原5项一并补证。
- CLOSE-IPC-01已完成：独立管道、握手与失败清理先排除夹具干扰，再受控复现生产取消dispose的IOException/EOF竞争；修复取消分类，保留RequestId、有限重放和未知提交语义。
- 同一最终DLL专项20轮200/200；source470通过/18原有跳过/零失败，Core125/Worker357通过，SDK8 Release 0 warning/error、XAML24/24。源码/DLL SHA、MVID、复现和负例见 [本轮证据](ai/evidence/close-ipc-20261005/README.md)。提交前dirty构建身份明确分账。
- 全量WPF在第24类Q14失败：654 DIP单行预设控件残留20 DIP bottom margin，同DLL独立复核再失败。前23类通过，后89类未执行；新增CLOSE-WRAP-01，整体门禁不通过。
- 取得最新CI run37329446647完整失败步骤：实际SDK10.0.401，两条ProductionShellChromeSourceTests活动动画断言失败，与IPC分开；旧run日志403仍是历史事实。

## 下一项如何开始

1. 保持 `main`；保留其他任务的 R04/R05/R07 未跟踪文件，显式暂存本阶段的代码/证据/文档路径，不能 `git add .`。
2. 收口 R13-08：本机 SDK `9.0.302` 定向 Release build 后行为类 `16/16`；`validate-source.py` 和 `git diff --check` 已通过。提交前归档成功 TRX/哈希并清理本阶段生成、且未被证据引用的 `.tmp` 和失败 TRX。
3. 按中文历史风格提交并 push `main`。通过 GitHub 插件查新 Actions，SDK `8.0.423` 和 `10.0.401` 分别追踪到明确终态；CI 运行中不得签收。若失败，先取得完整 job log，再按实际报错复现和修改。
4. R13-08 CI 关闭后按账本尝试 R05-03 的 fail-closed 隔离宿主预检；若 ENV-001 前置仍拒绝，不绕过权限，记录限制并转另一个依赖满足的 Q/R。
5. 外机 R09 已证实运行代码/符号行映射与当前测试源不一致，但具体是旧测试 DLL、PDB、checkout 或实际脚本尚待同次 `summary.json`/TRX/哈希。等待用户能提供时再定位，不暂停其它独立工作。
6. 保留真实 Playnite/package-host、OS UIA/IME、物理 DPI/跨屏、presented frame、ETW/宿主性能等未验边界；Demo 原目录缺失时沿用恢复生产基线。

## 验证边界

R13-08 行为测试使用合成 DTO、fake context 和隔离 STA；未启动真实 Playnite、连接真实云端、触碰存档/媒体或安装用户 Extensions。本机 SDK9 不是 SDK8 或 SDK10.0.401 CI 替代；R13-08 新改动的新 CI 尚待追踪。没有验证真实 UIA/读屏/IME、物理 DPI/跨屏或最终呈现帧。

每独立阶段编译、测试、同步文档并commit/push当前main。历史d57a613f包的clean构建/IPC/结构及六个程序集身份已记录，未安装；不能签收当前源码。当前freshness6/8，baseline未改，完整SDK/CI门禁仍受Q14阻塞。本地包不冒称稳定发布，当前阶段中间产物归档后按仓库规则清理。

## 2026-10-13 当前恢复点：R06-07

- 当前分支 `main`，当前基线 `87d27592086bbef355b9426a00614b5bb9856e8c`。R06-07 源/测试与 `73d0f6e6` 完全相同；本机 SDK `8.0.423` 用同源 Release/net472 输出隔离执行当前行为用例 `16/16`，详情及 TRX SHA 在 [R06-07 当前 main 证据包](design/reviews/ui-finesse-round3-20260915/evidence/R06-07-CURRENT-MAIN-RECHECK-20261013/README.md)。这是行为/结构复核，不包含新截图。
- 对应 Actions #962 / run `38335989087` 已 Failure。用户提供诊断包确认 Release build 通过，CI SDK `8.0.423`、VSTest `17.11.1`；失败在无关的 `R08NumericChangeBehaviorTests` 反馈计数断言（0/期望1），详见 [R08-06 CI 门控复核](design/reviews/ui-finesse-round3-20260915/evidence/R08-06-CURRENT-MAIN-RECHECK-20261013/README.md)。
- 当前 R06-07 本机行为结论不变；CI 失败原因已定位到未固定系统动效输入的 R08 测试夹具，不归因 R06-07。原 Demo `DesignShellView.xaml`/`Pages` 路径缺失，沿用恢复生产基线。旧 `.tmp/r06-07-emptytables` 不可用，旧报告绑定 `5046bf8f`，不作为当前截图。真实 Playnite、UIA/读屏、OS 输入/IME、物理 DPI/跨屏、presented frame、ETW/宿主性能未验。
- R06-08 已按当前 main 完成本机 14/14 行为复核。下一步先提交/推送 R08-06 的系统动效测试输入修正并等新 Actions 终态，再按当前续跑顺序复核 R00/R01 问题与证据，之后推进依赖已满足的 Q/R。保留其他任务 R04/R05/R07 未跟踪 TRX。
- 磁盘清理：四个旧生成目录仍在仓库 `.tmp/` 或 `artifacts/build-diagnostics/` 且被忽略；PowerShell 精确递归删除被安全策略拒绝，未尝试改走其他删除接口。不要提交生成物。新增本阶段证据仅是三份脱敏 TRX 与 README。

## 2026-10-13 当前恢复点：R06-08

- 最新代码阶段在 main `dc8f26ee` 基线完成；R06-08 只改行为夹具，SDK8.0.423 Release `0 warning / 0 error`、XAML `24/24`，定向 WPF/geometry/source suites `14/14`。长诊断展开后 10 条合成任务中至少 4 行完整可见；用户选中项、详情内容和独立详情滚动保持有效。测试源 hash、DLL SHA/MVID 与脱敏 TRX 见 [当前 main 证据包](design/reviews/ui-finesse-round3-20260915/evidence/R06-08-CURRENT-MAIN-RECHECK-20261013/README.md)。本轮没有 production UI 改动或新渲染矩阵。
- #963/run `38338090417` 同样在 `R08NumericChangeBehaviorTests` 反馈计数断言失败；用户提供的完整诊断包和 #962 的 CI SDK均为 `8.0.423`。#964/run `38339686245`（commit `83fbee97`，job `115107636301`）终态失败于“编译与测试”，公开匿名 artifact partial 404，未取得 #964 自身完整日志；修正尚未推送。
- R06-07 与 R06-08 本机行为条件已复核；R06-08 当前无截图证据。原 Demo 目录缺失，沿用恢复生产基线。真实 Playnite/Worker、UIA/读屏、OS 输入/IME、物理 DPI/跨屏、presented frame、ETW/宿主性能和真实服务失败时序未验。
- 推送 R08-06 修正后，先等对应 Actions 终态；随后按当前续跑顺序先处理 R00/R01 问题与证据校正，再推进依赖已满足的 Q/R 任务。保留其他任务未跟踪 R04/R05/R07 证据。
- 清理：本阶段沿用 `.tmp/r06-05-main-20261013` 构建输出以避免新建大型输出；已生成证据仅四份脱敏 TRX 与 README。旧 `.tmp`/`artifacts` 目录的递归删除仍被安全执行器拒绝，保持原状，不绕过。

## 2026-10-13 当前恢复点：R08-06 CI 动效门控修正

- main HEAD 仍为 `83fbee9712195afe454f6f36f07e130ecc236398`；本轮本机已用隔离 SDK `8.0.423` 完成 Release solution `0 warning / 0 error`、`R08NumericChangeBehaviorTests 5/5`、`validate-source.py` 和 diff check。当前未提交代码修改仅 `NumericChangeFeedback.cs` 与 `R08NumericChangeBehaviorTests.cs`；已新增当前证据包及同步文档，其他 R04/R05/R07 未跟踪文件仍保留。
- #962/#963 用户上传诊断包已核验：CI SDK `8.0.423`，两次 Release 构建成功，失败是 R08 数字反馈计数 `0`/期望`1`；此前 #959 日志证明同 runner `ClientAreaAnimation=False`。修正增加按 TextBlock 隔离的内部审计 provider，默认生产行为仍服从真实系统动效偏好；正例强制开、系统负例关、另验默认路径。
- #964/run `38339686245`（提交 `83fbee97`）在“编译与测试”失败，job `115107636301`，artifact partial 404；该提交早于当前修正。推送当前小批后继续查询新 Actions，直到成功或失败并按实际日志处理。完成 CI 门禁后先复核 R00/R01，再推进依赖已满足的 Q/R 小批。
- 未验真实 Playnite、UIA/读屏、OS 输入、物理 DPI/跨屏、最终呈现帧、ETW/宿主性能；未触及真实数据。清理仍受先前安全执行器拒绝限制，不绕过；未提交 `artifacts/`、`.tmp/` 或其他任务 TRX。

## 2026-10-13 当前恢复点：#968 成功与 R00/R01 校正

- 当前代码检查点 main `4aa1ec7ef9bafa95758027a9c9ea4f0c43be8c80`；#968/run `38366158855` 已终态成功。SDK8 job `115191682311` 实际 `8.0.423`，SDK10 job `115191682644` 实际 `10.0.401`。详细步骤、artifact 元数据与证据边界见 [R00/R01 复核包](design/reviews/ui-finesse-round3-20260915/evidence/R00-R01-CURRENT-MAIN-RECHECK-20261013/README.md)。
- R00/R01 freshness summary 为 `14 fresh / 0 stale`；没有按类重跑；package identity `not-provided`。#967 SDK8 日志仍受匿名 HTTP403/404 限制，上传 ZIP 只代表绿色 SDK10 job；helper BOM 修正已在 `4aa1ec7`。
- 下一项 R05-03：从已授权隔离 Playnite的 fail-closed 预检开始，只有通过后才采集真实弹层翻转帧；如果预检阻塞，保存精确错误与后续手工步骤并转其他独立 Q/R。
- 真实 Playnite/Worker、package identity、物理 DPI/跨屏、OS 输入/UIA/IME、最终呈现帧、ETW 与宿主性能均未验。保留其他任务未跟踪 R04/R05/R07 TRX，不纳入提交；不下载或安装 86.1 MB workflow preview artifact，也不触碰真实存档/媒体/云端。

## 2026-10-13 当前恢复点：#969 文档门禁与 R05-03 bootstrap 阻塞

- HEAD `d56d23e` 对应 #969/run `38377673615` 已成功；最新代码阶段仍为 `4aa1ec7`，#968 的 SDK8/SDK10 jobs 都通过。R00/R01 `14 fresh / 0 stale` 未因文档同步变化。
- #967 ZIP 是 SDK10 job `115178885908`，不是 workflow 的 SDK8 失败 job。对应 R08-01 TRX 已提取并复核 `2/2`；用户机原始 `1/2` 故障仍未定位。
- R05-03 runner 在 Playnite 扩展安装前因隔离启动进程未优雅退出而停止。到 `2026-10-13T10:35:50Z`，PID `34512` 与 4 个 CefSharp 子进程仍使用 `.tmp/r05-03-popup-profile-20261013`。不得强杀、删除该 profile 或在进程活跃时重跑；没有产生 popup/呈现证据。详见 R05-03 README 与 `host-preflight-20261013.json`。
- #960/run `38327521241` 为 terminal failure、job `115069541561` exit 1；完整 log 404、API 403，SDK/根因未知。下一项 Round2 Q23-06：用 RenderHarness 在生产基线上检查目录编辑器长路径、只读检测、错误说明和 Browse 按钮布局，合成数据仅用隔离路径，不写真实目录；离屏结果不代表真实宿主/物理跨屏/最终呈现。

## 2026-10-13 Q23-06 当前 main 交接

- 代码提交 `9e84dba305a252fea116f1c5e918f7cf15f2c89f`：修复设置路径 ComboBox 选中项显示并加入双主题/窄窗合成路径探针。证据：[Q23-06 复核包](design/reviews/ui-finesse-round2-20260913/evidence/Q23-06-CURRENT-MAIN-RECHECK-20261013/README.md)。
- 本机 SDK `8.0.423`：RenderHarness Release `0/0`、probe `8/8`、Playnite 定向 `170 passed / 0 failed / 39 skipped`、source/XAML 检查通过、WPF 静态 `0 errors / 29 warnings / 177 info`、full Render QA `0 PROBLEM`。
- #967 用户 ZIP 对应 SDK10 `10.0.401` 的单 job 通过包；整次红灯为另一 SDK8 job 源码门禁，已由 `4aa1ec7` 修复且 #968 双 job 成功。这不替代本次 Q23 代码的后续 CI。
- #970/run `38386326043` 和 #971/run `38393317198` 的用户 ZIP 已补齐部分失败材料：#970 SDK10 取消测试竞态、#971 SDK8 Q14 fixture 类型错误；已仅修测试并在 `599d2fd` 本机分别全量 Worker `357/357` 与 Q14 `1/1` 通过。SDK8/SDK10 CI 终态和 #971 SDK10 根因仍待复核。保持其他任务 R04/R05/R07 未跟踪文件。
- Q23-08 本机复核详见下方交接段；代码 `c377ab2`、测试修正 `599d2fd`。代码与证据推送后检查新 Actions 两个 SDK lane 到终态。

## 2026-10-13 当前恢复点：Q23-08 底部动作栏

- 本轮改动：`GameSaveCenterSettingsView.xaml` 只加 Reset All 测试定位名；视图代码将已有 reset/import 确认转到共享方法，并用内部测试 delegate 代替测试里的原生模态框；新增 Reset All/导入确认实际行为回归和 `settingsactionsprobe`。业务重置目录、portable DTO、导入/导出文件流程、Playnite 保存/取消没有重建。
- 本机 SDK `8.0.423`；Playnite `net462`/tests `net472` Release `0 warning / 0 error`；`599d2fd` 精确身份下 Q23 行为 `12/12`；R00/R01 受影响类 `154 passed / 39 skipped / 0 failed`，XAML `24/24`、`validate-source.py`、WPF static `0 errors / 29 warnings / 177 info`、diff check通过。R00/R01 freshness `14/14 FRESH`，current audit `168 snapshots / 116 warnings / 13 MEDIUM / 0 HIGH / 0 failed routes`，E01–E20 `20/20`。证据见对应 Q23 与 R00/R01 README。
- 用户 #970/#971 ZIP 已复核并记录在[CI 诊断及本机复核](design/reviews/ui-finesse-round3-20260915/evidence/CI-RUN-970-971-TEST-RECHECK-20261013/README.md)：#970 SDK10 cancel test race、#971 SDK8 Q14 fixture 类型错误均是测试问题；`599d2fd` 的 SDK8 本机复跑通过。#971 SDK10 diagnostics 仍缺；公开匿名日志/API 无法确认 workflow 终态，推送后检查本次新 run。
- 未验证真实 Playnite host Save/Cancel footer、原生文件对话框/文件操作、物理 DPI/跨屏、OS UIA/IME、presented frame。Demo 原目录不可用，本阶段沿用恢复生产基线。证据中的合成窗口未执行操作；未修改真实配置或用户数据。
- 下一项可执行任务：Q24-01 分数 DPI 字形。先查现有能力与验收条件，再测有限逻辑 scale；物理 DPI/跨屏单列待验。其他任务 R04/R05/R07 未跟踪文件需保留。旧 `.tmp/` 清理命令先前被拒是历史事实；本轮只清理本轮自己生成且不被证据引用的临时目录。

## 2026-10-14 当前恢复点：Q24-01 受控 DPI 验证

- main 代码提交 `3ca41ec9a5a3f3c6888db72ba3a6254b046dcd40` 新增 `Q24FractionalDpiTypographyBehaviorTests`，没有生产代码或视觉改动。隔离 SDK `8.0.423`、Playnite `net462`、测试 `net472`，提交后精确身份定向结果 `1/1`；五个目标 DPI PNG、TRX、源码/程序集 hash 在[证据包](design/reviews/ui-finesse-round3-20260915/evidence/Q24-01-CURRENT-MAIN-LOGICAL-DPI-RECHECK-20261013/README.md)。
- 五档只由 RenderTargetBitmap 的目标 DPI 栅格化；源 WPF Visual 继承本机 150% (`DpiScale=1.5`)，系统 DPI API `144`，物理桌面只枚举 `DISPLAY1`。因此只更新 Q24-01 视觉为受控通过；真实物理 DPI/窗口迁移、Playnite/Popup 与最终呈现仍待验，Host external、最终未完成。
- #972/run `38421480496` 对前置 SHA `8546acab` 已终态成功，SDK8 `8.0.423` job `115379639786` 与 SDK10 `10.0.401` job `115379639572` 均通过。该 run 不含 Q24 代码 `3ca41ec9`；推送 Q24 本批后分别跟踪新 SDK8/SDK10 jobs 到终态，CI 未结束前不报告代码阶段完成。
- 下一可执行小批 Q24-02：用当前 main 生产 `PageHost` 记录短窗真实内容几何、首尾可达和恢复宽窗；不以窗口请求尺寸代替内容区。用户至明早 09:00 不可回复，独立任务继续推进，不发问题等待。
- 保持游戏选框/滚动条、Playnite `net462`、命令/取消/错误/恢复保护和大列表性能语义。其他任务 R04/R05/R07 未跟踪 evidence 原样保留；本轮生成的 PNG/TRX 均由 README 引用，未产生新 `.tmp` 目录。

## 2026-10-14 当前恢复点：Q24-05 焦点语义已满足

- 当前分支 main，代码与证据推送于 cb31947b1148195e2b8750dbfc75ae0269b1978a；对应 origin/main。Q24-02 的 5fcd6856/74815b2b 与 Q24-04 的 87070909 均已包含在此 HEAD。
- Q24-05 复用 b20f1a4b 以来的生产实现；当前 main 隔离 SDK 8.0.423 Release 构建 0 warning / 0 error，R21 picker、R09 focus outline、R23 navigation/settings tabs/production grids 共 7/7。证据、TRX 与程序集身份见 Q24-05 复核包。
- Q24-05 受控行为已满足：Current/Selected 与键盘焦点分离、失焦/禁用负例、双主题状态，以及游戏选择层滚动/切主题/关闭回焦。真实 Playnite、Windows UIA/读屏、OS 输入、焦点环最终像素与宿主呈现仍待验。
- #970/#971 新附件均为已有 ZIP 的相同 SHA；#971 SDK10 诊断仍缺，不等待用户补充。#973/run 38429051152 页面仍 In progress；#974/run 38436999880 的 SDK8/SDK10 job 页仍显示 Re-running jobs，日志要求登录，实际 SDK/终态未核实。新提交后继续跟旧/新 run 直到状态明确。
- 用户明日 09:00 前无法回复；继续独立任务。下一项 Q24-06 当前 main UIA Name/HelpText/LabeledBy/Pattern 复核；Q24-03 仍需第二物理屏。
- Q24-04 之前自己产生且未被证据引用的 TRX 仍在 Q24-02 证据 tests 目录；.tmp/q24-04-current-main-20261014 也曾登记为本轮临时目录。精确清理请求被执行策略拒绝，保留原状，不用其他删除接口。R04/R05/R07 等其它任务的未跟踪证据保持原样。
- C 盘隔离临时构建约 46 MB。按精确路径清理时执行策略拒绝 Remove-Item，文件仍留在 C:\Users\lopmatu\AppData\Local\Temp\gsc-q24-05-build-20261014；未尝试其他删除接口。新 TRX 已脱敏并由 README 引用，其他未跟踪证据保持原样。

## 2026-10-14 当前恢复点：R08-02

- 当前分支 main，本批基线 066b9a6c01057c044ddc0d7c63ff70ce3dd7a6b3。R08-01 仅新增生产按钮 hover/press 中途反向行为测试；本机 SDK9.0.302 Release 0/0，R08 3/3、Q06 1/1、source validation、XAML 24/24、diff check 通过。详细输入与采样证据在 [R08-01 当前 main 包](design/reviews/ui-finesse-round3-20260915/evidence/R08-01-CURRENT-MAIN-RECHECK-20261014/README.md)。
- R08-01 用户机 1/2 失败仍没有具体方法、断言、堆栈/DLL；当前行为通过不能代替该问题定位。下一项 R08-02：先检查运行中的热关闭已有服务/模板与正负行为覆盖，再决定是否只补行为证据；保留系统/应用取消与错误语义、Playnite/net462 及动画时钟释放。
- 用户报告另一台机器的 R09 失败为 Expected 2 / Actual 1。当前模板分离 Chrome 1 DIP 与 ValidationStroke 2 DIP；旧测试期望 Chrome 2 已在 f13b9e05 修正；本机当前 R09 2/2。未知外机 HEAD/PDB，因此把使用旧测试源/程序集或分支记为待确认而不是已证实；材料见 [R09 外机复核](design/reviews/ui-finesse-round3-20260915/evidence/CI-R09-OTHER-MACHINE-FAILURE-RECHECK-20261014/README.md)。
- CI：#971/run 38393317198 公开状态仍 In progress（所附 ZIP 只有 SDK8 job）；#978/run 38509928015 Failure，完整日志登录限制、根因未知；#979 当前 queued。main 066b9a6 对应 run 尚未在公开列表显示。推送后逐一查 SDK8 与 SDK10.0.401 至终态；日志未取到时不盲改，继续独立 Q/R。
- 保留他任务未跟踪证据与 WPF 临时项目；只清理本轮 .tmp/r08-01-production-button-sdk9-20261014，且在 TRX/身份已复制和哈希核对后执行。真实 Playnite、物理鼠标/键盘、OS UIA/读屏/IME、物理 DPI/跨屏、presented frame、ETW/宿主性能仍未验。

## 2026-10-14 当前恢复点：R08-02 已推送，R08-03 当前 main 已复核

- 工作树在 main，当前提交 `31d64e42` 已推送。R08-02 本地 SDK `9.0.302` Release 构建 `0 warning / 0 error`；应用开关测试 `1/1`、真实 SettingsShell 系统参数处理回调的受控策略模拟 `1/1`、生产侧栏 reduced-motion `2/2`、回调订阅/卸载保护门禁 `1/1`。详细 TRX、source/assembly identity 和边界见 [R08-02 证据包](design/reviews/ui-finesse-round3-20260915/evidence/R08-02-CURRENT-MAIN-RECHECK-20261014/README.md)。
- 系统模拟使用实例级内部 provider；未修改 Windows 动画偏好，也未触发 `SystemParameters.StaticPropertyChanged`。真实设置通知待隔离宿主；UIA/读屏、Playnite、物理 DPI/呈现帧、ETW/宿主性能仍未验。R08-02 测试 exit 0 后仍有 TextServices COM shutdown 清理异常，根因未知。
- 外机 R09 最新日志的第 151 行对应历史 `3f7d0b30` 中 `Chrome.BorderThickness == 2`；当前 main 第 151 行断言错误边框颜色，第 154 行才断言 `ValidationStroke.BorderThickness == 2`。当前 main R09 `2/2`，日志中的 `libpng iCCP` 是独立 warning；没有外机 HEAD/DLL/PDB，不能具体归因旧分支、旧二进制或 PDB 错配。
- 公开 Actions 页面仍只列到 #979 (`ae3c565`) queued；#971/run `38393317198` In Progress，#978/run `38509928015` Failure 且完整日志需登录。`31d64e42` 对应 run 尚未在公开页出现。继续查 SDK8 与 SDK10.0.401 两条 lane 到终态；SDK9 结果不替代 CI。
- R08-03 已按当前 main 刷新行为证据并满足受控条件；下一项 R08-04 业务完成节奏，先核查 DTO 与现有取消/成功/失败时序再补缺口。保留他任务未跟踪证据与 WPF 临时项目；只清理本轮已验明归属的 `.tmp`。

## 2026-10-14 R08-03 当前 main 隐藏/最小化 spinner 复核

- 生产 `IndeterminateProgressBehavior` 与共享 ProgressBar 模板已存在；核对 `0243c108` 之后有共享主题/布局变化，故刷新实际行为测试而未复建服务。隐藏 Tab、窗口最小化各等待 `360ms` 时 `TranslateTransform.X` 保持三位小数不变，`IsIndeterminate` 一直 true；可见/还原均恢复移动。测试 `1/1`，脱敏 TRX 与源/程序集 SHA 见 [R08-03 当前 main 证据包](design/reviews/ui-finesse-round3-20260915/evidence/R08-03-CURRENT-MAIN-RECHECK-20261014/README.md)。
- 当前测试程序集 ProductVersion 是 `0.6.73+d3cb0b2d`（在提交前构建），源哈希与当前 `31d64e42` 一致。提交后新隔离 build 两次失败于 MSBuild ProjectReference 发现/目标阶段，exit1、无 warning/error 诊断；不将其声称为新 build pass。R08-02 代码阶段的隔离 Release build 对相同源码内容通过 `0/0`。当前 Actions 公共页只见 #979 queued、#971 In progress、#978 Failure（完整日志需登录），无当前提交 run 可核；CI 未收口。下一项 R08-04，保留真实 Playnite、Windows 动效通知、呈现帧/物理最小化、UIA/读屏、ETW 与宿主性能边界。

## 2026-10-14 当前恢复点：R08-04 本机验证完成，CI 待核

- checkout 在 `main`，阶段基线 `37bd3c97`。只新增/加强两个行为测试与对应证据/记忆，没有修改生产逻辑；完整 Release solution 在本机唯一 SDK `9.0.302` 下隔离构建 `0 warning / 0 error`。`R02BusyStateTests 5/5`、`R08BusinessFeedbackBehaviorTests 4/4`，共 `9/9`；源校验与 diff check 通过。构建和 TRX 对应文件 SHA/MVID 见 [R08-04 证据包](design/reviews/ui-finesse-round3-20260915/evidence/R08-04-CURRENT-MAIN-RECHECK-20261014/README.md)。global.json SDK `8.0.423` 未安装；SDK8/SDK10.0.401 CI 门禁尚未核实。
- WPF 静态检查 `0 errors/29 warnings/177 info`，本阶段没有 XAML 变化；检查扫到未改动的 `.tmp/r12-04-stage` 一条历史布局 warning。隔离 WPF 窗口/合成 DTO 不是 Playnite host、真实 Worker 长请求、Narrator/外部 UIA、自动通知宿主时序、呈现帧或宿主性能证明。
- 用户提供外机 R09 log 的期望/实际吻合历史 Chrome 2 DIP 断言；当前源码同一行是颜色检查，独立 `ValidationStroke` 才期望 2 DIP。`libpng iCCP` 不在失败调用栈，`TextServicesContext` COM 异常发生于失败后的 WPF 收尾；外机 HEAD/DLL/PDB 未提供，具体错配仍未证实，当前 main 未改样式/降低断言。
- 公共 Actions 页最新可见仍为 #979 queued；#971/run `38393317198` 页面仍 In progress；#978/run `38509928015` 为 Failure，完整 logs 需登录。没有 `gh` CLI；匿名浏览拿不到新提交 SDK8/SDK10 终态。用户至 2026-10-15 09:00 无法回复，不等新材料，继续独立任务并在有访问权限时再查 CI；不因 SDK9 本机通过称 CI 收口。
- 本轮生成的 `.tmp/r08-04-current-main-sdk9302` 在脱敏 TRX/程序集身份校验并归档后清理；只清理已确认归属本轮的 R08 `.tmp`，保留其他任务未跟踪证据与 WPF 临时项目。下一项 R08-05 页面切换轻量化；先复用现有页面 transition/绑定/滚动实现，分析布局与容器重建行为后再补小批行为验证。

## 2026-10-14 R09-05 外机失败当前 main 复核

- 当前 main 552b8168 的隔离 SDK 9.0.302 Release solution build 为 0 warning/0 error，R09FocusOutlineBehaviorTests 2/2。用户所附 SDK10.0.401 ZIP（commit 983fee5）与 SDK8.0.423 ZIP（commit c9f9179）内对应 R09 结果也为 2/2；commit 5a6647c 的另一 ZIP 不含 R09 TRX。
- 当前 test source SHA 为 A5AAB9E…B2CBC98；插件/测试 DLL SHA、MVID、ProductVersion 以及脱敏 TRX 已记录在 CI-R09-OTHER-MACHINE-FAILURE-RECHECK-20261014。没有更改生产模板或降低断言。
- 外机日志第 151 行、Expected 2/Actual 1 对应历史 Chrome 2 DIP 断言；当前第 151 行是错误色、第 154 行读取 ValidationStroke 2 DIP。旧测试程序集/分支或 PDB 与源码错配是推断，缺少外机 HEAD/DLL/PDB 身份，不能确认。libpng iCCP 与该断言无关；TextServices COM 异常发生在失败后的 WPF 收尾。
- #971/run 38393317198 公开页仍为 In progress，日志需登录；#978/run 38509928015 为 Failure，完整日志需登录。Actions 列表仅到 #979（ae3c565），未显示当前 HEAD run；SDK9 本机结果不替代 SDK8/SDK10.0.401 CI。
- 用户暂时不可回复，所需的外机提交、工作树、测试 DLL SHA/ProductVersion 与源码 145–160 行记录为待验，不阻塞当前 R08-05。
## 2026-10-14 R08-05 页面切换当前 main 复核

- 现有生产页缓存与 PageHost 行为已满足任务方向，没有重建页面服务或动画体系。本次没有生产代码/XAML 改动，只复核真实 shell/page 行为并刷新当前 main 证据。
- 隔离 SDK 9.0.302 Release solution build 0 warning/0 error；R08PageSwitch 4/4、ProductionShellChrome 22/22、UiFinesseFoundation 9/9、R02 Busy 5/5、R08 business feedback 4/4，共 44/44。source validation 通过，XAML 结构 24/24，文档同步后的 diff check 另行校验。详细 SHA/MVID/TRX 在 R08-05-CURRENT-MAIN-RECHECK-20261014。
- 真实 WPF 页面切换保留 DataGrid offset 10→10、任务引用、选中项与 DataContext；两次不同页面切换各 Measure/Arrange 1/1，同页重入 0/0；96 项集合和筛选/页签状态恢复，refresh command 0 次。七次快速路由后导航标题/焦点一致；PageHost 无 Blur/整页入场动画。
- ShellChrome 22 项均通过、TRX exit 0；testhost 收尾出现 TextServices COM 异常输出，根因未知。误用类名的零测试筛选器未计入 44/44。
- 本机 SDK9 不替代仓库 SDK8.0.423 或 CI SDK10.0.401。公开 Actions 仍只显示 #979（ae3c565），#971 In progress，#978 Failure 且日志需登录；推送的 R09 文档提交 8dda9995 尚未显示 run。真实 Playnite、物理 DPI/跨屏、presented frame、UIA/读屏、ETW/宿主性能仍待验。
- R08-05 当前 main 受控条件已满足，视觉不适用，不生成截图。下一可执行任务 R07-08 当前 main resize 复核；先查现有实现/测试及 #960/#968 的提交边界，不凭旧失败摘要猜修。
## 2026-10-14 R07-08 当前 main 复核与继续点

- d7f6fc42 已推送到 main；R08-05 SDK9 隔离 solution 0/0、行为 44/44，CI 公共页尚未列出该提交 run。R07-08 复用同源码基线 552b8168 的 Release test assembly，当前精确 R07 行为 1/1，TRX、DLL SHA/MVID/ProductVersion、源 SHA 和实际 PageHost 尺寸见 docs/design/reviews/ui-finesse-round3-20260915/evidence/R07-08-CURRENT-MAIN-RECHECK-20261014/README.md。
- R07 当前本机受控行为覆盖生产详情打开、GamePicker、任务表、焦点与五次 resize；不证明真实 Playnite 拖动、物理 DPI/呈现帧/宿主耗时。#960/run 38327521241 已失败但完整日志 API 403/404，CI SDK与内部根因未知；不能用 #968 历史双 lane 或 SDK9 结果替代当前 CI。
- Actions 页面最近可见 #979（ae3c565）；按 d7f6fc42 head SHA 查询公开 REST API 返回 HTTP 403 rate limit。R08/R07 当前推送 SDK8.0.423 与 SDK10.0.401 终态未确认，不能据此判断 run 不存在。继续查到成功/失败后按完整日志处理；CI 运行时不宣称阶段完成。其他任务的未跟踪证据保留。
- 下一可执行项 R10-02。R09-05 外机提交、工作树和 DLL/PDB 身份待用户 2026-10-15 09:00 后补充；期间继续独立工作。

## 2026-10-14 R10-02 当前游戏定位与 CI 继续点

- 代码提交 `13704e75234e7f8d943e15ae8380a728a277375e`。复用现有 `TaskSourceNavigationResolver`、DTO、选框与命令；测试通过实际任务命令覆盖同名 ID 正例和过期 ID 安全负例，并验证缺失 ID 的同名选框不回退。`WorkspaceLoadSchedulerOverrideForAudit` 默认 null，仅允许 fixture 拦截 Worker 加载启动，正常生产路径不变。
- SDK `9.0.302` 本机编译 Playnite `net462` / tests `net472`；R10 behavior `5/5`，相邻导航/来源组 `25/25`；source validator、diff check 通过。TRX、DLL SHA/MVID、源身份与边界见 `docs/design/reviews/ui-finesse-round3-20260915/evidence/R10-02-CURRENT-MAIN-RECHECK-20261014/README.md`。本机 SDK9 不替代 SDK8.0.423/CI SDK10.0.401。
- 用户指定 run #920（`36677346317`，`77de7f4`）当前 Failure：7m04s、无 artifact，公开页面仅显示“编译、测试与打包”exit1；logs 需登录，实际 SDK 与失败根因未知。当前公共列表最新 #972（`8546aca`）为 In progress；本阶段代码尚未推送。推送后逐一跟踪 SDK8 和 SDK10.0.401 到终态；失败先尝试取得完整 job log，不能凭摘要盲修。
- R10-02 本机条件完成但阶段仍等本次 CI 终态；未运行真实 Playnite/媒体 Worker、未验证真实呈现、物理 DPI/跨屏、OS UIA/读屏、ETW/宿主性能。CI 收口后下一可执行任务 R10-03 搜索快捷键；先核对搜索绑定、焦点、弹层/dialog 作用域并补实际正/负行为。R09 外机 HEAD/DLL/PDB 暂待用户明早回复，不阻塞。

## 2026-10-14 R10-06 筛选来源清除行为复核

- 生产来源提示与清除命令沿用 `5403d797`。本轮补实际 `TaskCenterView` 按钮调用生产 ViewModel 命令，验证来源条件清除、提示/命令状态、第二条合成任务恢复、其余任务草稿保留和当前页请求 token 取消。Release 项目构建成功；R10-06 定向 `3/3`，相邻 R09 焦点 `2/2`，本机 SDK9.0.302/VSTest17.14.1。详细源/程序集身份见 `evidence/R10-06-CURRENT-MAIN-RECHECK-20261014/README.md`。
- 最新前序 run #992（父提交 `a2fdb4f6`）Failure。SDK10.0.401 job `115852859775` 的“SDK 10.0.401 编译与测试复核”与默认 build job `115852860137` 的“编译、测试与打包”均 exit1；完整 logs/API 403，两个 artifact API 403、网页下载404，根因未知。此 run 不包含本轮 R10-06 测试。不得按通用 exit code 猜修；本轮提交触发的 Actions 必须另行跟到终态。
- 用户到明日 09:00 前无法回复。即便 logs 暂不可获取，推送后跟完新 Actions，再继续 R10-07 侧栏信息密度；等待外机 R09 HEAD/DLL/PDB 不阻塞主队列。真实 Playnite、任务服务、UIA/读屏/IME、物理 DPI/跨屏、presented frame、ETW/宿主性能仍未验。

## 2026-10-14 R11-03 恢复点

- 当前 checkout `main`，阶段基线/程序集源码版本为 `fd853380ec888ef94c112e255996b53106a0ddea`。R11-03 生产实现已存在，只增加生产 DashboardViewModel 筛选/分页/摘要行为测试与证据；R11 定向 7/7、同一 Release 测试程序集 R09 定向 2/2。SDK9.0.302/VSTest17.14.1，本机 Playnite net462/Tests net472 单项 Release 构建 0 warning / 0 error，不是完整 solution build；SDK9不得替代SDK8或CI SDK10.0.401。
- 当前阶段变更包括 `tests/GameSaveCenter.Playnite.Tests/R11DiffListSearchBehaviorTests.cs`、R11-03证据目录、R09复核记录和当前状态/记忆/日志。文档同步并提交后只纳入上述本阶段文件，保留 status 中所有其它未跟踪证据和 WPF 临时项目。
- 外机用户日志：Expected/Actual均为四边厚度2/1，stack line151；当前 main line151为颜色检查，line152 Chrome厚度1，line154 ValidationStroke厚度2。旧测试源或DLL/PDB错配只是推断；缺外机HEAD、源码和程序集身份。libpng warning与断言无关，WPF COM错误在失败后收尾阶段。当前本机 R09 2/2，未更改模板或弱化断言。
- #992/#993 失败原因未知，job日志/diagnostics API受403/登录权限阻挡。检查 R11-03 推送后的当前提交 SDK8/SDK10.0.401 Actions 并持续到终态；CI未明确成功/失败前不能宣称阶段完成。旧 Actions 列表快照不应当作新提交状态。
- 下一可执行项 R11-04：检查现有备注机制、取消及错误语义、重启读回和稳定 BackupId 选择；合成数据/隔离目录，禁止动真实存档。用户明日09:00前无法回复，不等待其外机信息，先推进独立任务。

## 2026-10-14 当前恢复点：R11-04 本机完成，待推送/CI

- 当前 `main` HEAD `40b0a980`；本阶段只改 `R11VersionNoteBehaviorTests.cs`、`R11VersionMetadataPersistenceTests.cs` 和对应证据/记忆文档。生产备注、锁定、Ludusavi metadata update、历史刷新、SQLite upsert 原有能力已确认。
- SDK `8.0.423`/VSTest `17.11.1`：Playnite `net462` 与 Tests `net472` 定向 Release 构建 `0 warning / 0 error`，R11 行为 `4/4`；Worker Tests `net8.0-windows10.0.19041.0` `1/1`。SDK `9.0.302`/VSTest `17.14.1` 相同测试 `4/4 + 1/1`。SDK8 重新构建当前 `40b0a980` 后 R09 焦点类 `2/2`。这些都是本机 SDK结果，不替代 CI SDK8/SDK10.0.401。
- R11-04 证据、TRX和程序集身份见 `docs/design/reviews/ui-finesse-round3-20260915/evidence/R11-04-CURRENT-MAIN-RECHECK-20261014/README.md`；R09 用户新日志和 SDK8 对照追加在 `evidence/CI-R09-OTHER-MACHINE-FAILURE-RECHECK-20261014/README.md`。无 XAML/生产 UI 改动，不做截图/Render QA。
- 用户外机日志的行号/值匹配旧 `3f7d0b30` Chrome 2 DIP 断言；当前第151行是错误色，第152/154行检查 Chrome 1 DIP/ValidationStroke 2 DIP。缺外机 HEAD、源码与测试 DLL/PDB，不能确诊旧源/符号错配；libpng warning 不在断言调用栈，COM 异常在断言失败后的 WPF cleanup。不要为此改生产样式或放宽断言；用户不可回复前也不等待身份材料。
- R11-04 推送后检查新提交的 SDK8 和 SDK10.0.401 Actions 到明确终态；日志不可读时记录权限限制，继续其它已满足依赖任务。下一项 R11-05：检查保护 DTO、RetentionPlanner 与删除执行器/刷新顺序，使用合成数据和隔离目录证明保护版本总被跳过并有失效 ID 负例。
- 保留其它任务的未跟踪证据和 `TestResults` 内容；本轮自己生成的 TRX 只保留脱敏且 README 引用的证据副本。本轮 `.tmp/r11-04-current-main-sdk9302` 在确认副本后按绝对路径清理。

## 2026-10-15 当前恢复点：R10-02 本机复核完成，Actions 待确认

- main 源码基线 `6eac7b90bbbc0511ef3ed942422ef0b10b54a03b`；生产导航与游戏选框未改，本阶段只增加生产 Shell 同名游戏选择交互测试及其证据/状态文档。
- 本机 SDK `8.0.423`、VSTest `17.11.1`；Playnite `net462` 和测试 `net472` 定向 Release build `0 warning / 0 error`。R10 context `5/5`、导航 `20/20`、Shell GamePicker STA `7/7`，共 `32/32`；XAML `24/24`、source validation、diff check 通过。完整 TRX、身份和边界见 `docs/design/reviews/ui-finesse-round3-20260915/evidence/R10-02-CURRENT-MAIN-RECHECK-20261015/README.md`。
- 本机受控窗口使用合成 DTO；真实 Playnite、媒体后端、物理输入/IME、UIA/读屏、物理 DPI/跨屏、最终呈现与宿主性能未验证。外机 R09 断言仍无实际 HEAD、源码、DLL/PDB 身份，根因未确认。
- SDK8 不替代 CI SDK10.0.401。此前 #1010/#1011 的日志 API 为 403、根因未知；#1012 上次观察 In progress；`6eac7b90` 和文档提交的 run ID/终态待查。
- 下一项 R10-03：复核搜索快捷键在输入框、当前游戏选框、紧凑浏览器和对话框中的焦点/弹层作用域，先复用已有实现并补实际行为正负例。用户至明早 09:00 无法回复，不等待外机信息。

## 2026-10-15 当前恢复点：R10-03 本机通过，CI 终态待确认

- 基线 `main` / `95109c221ec85a52c61c51c0a119a2f3d97efacf`。R10-03 保留现有快捷键策略和生产命令；新增 routed-event 行为夹具验证 Media 工作区 Ctrl+F 真实移动键盘焦点到 `MediaSearchTextBox`，并验证弹层/编辑键负例。SDK `8.0.423` / VSTest `17.11.1`，Playnite `net462` / Tests `net472` Release 定向 build `0/0`，R10 邻接组 `13/13`，R09 类 `2/2`。证据 `docs/design/reviews/ui-finesse-round3-20260915/evidence/R10-03-CURRENT-MAIN-RECHECK-20261015/README.md`。
- 用户外机 R09 栈指向 line151、厚度 `Expected 2 / Actual 1`；当前源码第151行是错误色，第152/154行是 Chrome 1 DIP 与外置验证环 2 DIP。历史旧断言吻合，但外机提交、工作树、测试源/DLL/PDB 仍未知，不能确认错配根因。#967 SDK10 附件对应 `983fee5`，R09 `2/2`；本机当前对照也 `2/2`。不改生产模板/测试断言。
- `95109c2` 的 Actions run `38645600070` 上次 In progress；API 请求被本机代理拒绝，`gh` CLI 缺失，Actions 页读取超时，当前状态未知。本阶段新提交的 run 也要单独跟到成功或失败；SDK8 不替代 SDK10.0.401。真实 Playnite 全局热键、物理键/IME、UIA/读屏、最终呈现和物理 DPI/跨屏未验。
- 下一项可执行任务 R10-04：先核对快捷键帮助现有命令元数据及禁用过滤，再补真实命令可用/禁用行为。外机 R09 下一次可提供的最小证据为该次 `summary.json`、`tests/wpf.R09FocusOutlineBehaviorTests/` console/TRX、HEAD/status 和实际 DLL/PDB hashes；其余工作不等待回复。

## 2026-10-15 R10-04 当前 main 快捷键帮助复核

- R10-04 生产帮助目录沿用真实 FocusWorkspaceSearchCommand、CanExecute 与当前工作区文案。本轮只复核现有实现；Shell Popup 实际点击开闭、媒体工作区 Ctrl+F 条目和生产命令 CanExecute=false 时空列表都通过，没有生产 UI/XAML 改动。
- main 基线 6cf279238d55fe3d139fa2cb0eb7b09229a7478a。本机仅 SDK9.0.302/VSTest17.14.1，global.json 固定 SDK8.0.423；用隔离输出全解方案 Release restore/build 0 warning / 0 error。R10 帮助/邻接行为 18/18，R09 焦点类 2/2；XAML 24/24、validate-source.py、diff check 通过。SDK9 不能替代 SDK8 或 CI SDK10.0.401。
- 脱敏 TRX、DLL/PDB SHA/MVID 与未验范围见 design/reviews/ui-finesse-round3-20260915/evidence/R10-04-CURRENT-MAIN-RECHECK-20261015/README.md。
- 外机 R09 仍报 Expected 2 / Actual 1、line 151。本机同源隔离输出 2/2；当前源码 line 151 是错误边框颜色，line 152 为 Chrome 1 DIP，line 154 为独立 ValidationStroke 2 DIP。外机 HEAD、工作树、测试源码、DLL/PDB/资源未知，因此旧断言/符号错配仍只是推断，未更改模板或断言。iCCP 警告不在断言栈，COM teardown 异常发生在断言失败之后。外机复核见 design/reviews/ui-finesse-round3-20260915/evidence/R09-FOCUS-CURRENT-MAIN-RECHECK-20261015/README.md。
- 当前提交对应 Actions run ID/终态未知；本机代理拒绝匿名 API，已知 run 页面 cache miss。未关闭 CI 门禁。真实 Playnite、UIA/读屏、IME、物理 DPI/跨屏、最终呈现帧、ETW/宿主性能仍未验。下一项 R10-05：盘点既有筛选预设 DTO、持久化和删除/重命名确认取消路径，再补行为。


## 2026-10-15 当前恢复点：CLOSE-WRAP 已复测，单项系统指针环境失败

- 分支 main，基线 b04660e0af2d17daae8c7dec426598e90de738b2。只改 WorkspaceTreeGovernanceTests 的过时 registry 源码契约；定向 WorkspaceTree/R08 PageHost/R10 Search focus 共8/8，生产UI未改。Q14 654 DIP 行距测试1/1通过。
- SDK8.0.423、VSTest17.11.1 的完整 Release build 0/0、XAML24/24、Core125/125、Worker356 passed/1 skipped、Playnite source455 passed/27 skipped。122 WPF类总648 passed/39 skipped/1 failed；R05TooltipTiming系统指针用例在window显示前GetCursorPos返回false，另外2/3通过。全套1584 passed/67 skipped/1 failed，本机门禁未绿。
- 完整证据与TRX在 docs/design/reviews/ui-finesse-round3-20260915/evidence/CLOSE-WRAP-CURRENT-MAIN-RECHECK-20261015/README.md。外机R09的Expected2/Actual1仍因实际HEAD、source、DLL/PDB身份缺失而未定因。用户所附CI ZIP与#962/#963/#965/#967/#970/#971现有复核包一致。
- 提交推送本阶段后查询准确Actions runs，分别跟SDK8和SDK10.0.401到success/failure；CI日志不完整时不猜根因。随后重查当前main的R00/R01 freshness并只校正有证据的条目，再推进CLOSE-OPTICAL-01。未验：交互式系统指针、真实Playnite、物理DPI/跨屏、最终呈现帧、ETW/宿主性能。

## 2026-10-15 当前恢复点：R08 动效测试夹具已本机修正，Actions 待收口

- 从 `main` / `c30b89e2053e509c24ebd4135b3641b8d152867d` 开始。#1024/run `38677622085` 已终态失败：SDK8 job `116234717488` 和 SDK10.0.401 job `116234717135` 都在编译/测试步骤遇到同一 R08 opacity 动画未启动断言。GitHub 插件已取得两份完整日志。初始主题应用按真实 Windows motion policy 写入零时长，测试在 `Show` 前设置的 1 秒资源随后被覆盖。
- 只改两个 R08 测试夹具，在 `Show`/`UpdateLayout` 完成首轮主题应用后再写入测试时长；没有生产 UI 改动。SDK8.0.423 Release 测试项目 build `0 warning / 0 error`，应用设置类 `1/1`、系统策略类 `1/1`，source validation 与 `git diff --check` 通过。TRX、源码/程序集 SHA 与 CI 失败摘要见 `docs/design/reviews/ui-finesse-round3-20260915/evidence/CI-R08-MOTION-POLICY-FIX-20261015/README.md`。
- 本阶段提交 push 后须查询两条 Actions lane，并追到明确终态。之后按用户要求在新 source checkout 重查 R00/R01 freshness，接着推进 CLOSE-OPTICAL-01。外机 R09 的 `Expected 2 / Actual 1` 仍缺同次 HEAD、测试 DLL/PDB 身份；不能据本机 `2/2` 推断外机根因。真实 Playnite、系统偏好通知、物理 DPI/跨屏、呈现帧、UIA/读屏、ETW/宿主性能未验。

## 2026-10-15 当前恢复点：Actions #1026 Worker 取消竞态

- 分支 `main`，当前推送基线 `8e6513856500505d4608f76ef098236c64e1b5b4`。已查询 #1026/run `38690846810`：SDK8.0.423 job `116276140253` 与 SDK10.0.401 job `116276140402` 均已终态失败，完整日志已从 GitHub 插件取得。
- SDK10 日志确认为 `TaskCoordinator.CancelAsync` 在 `SemaphoreSlim.Release` 遇到已 Dispose 的 Gate。当前未提交代码不 Dispose runtime Gate，并在状态终态检查前保留 `CancellationRequested` 快速返回。该修复保留取消、终态和错误语义。
- 本机 SDK8.0.423 完整 Release build `0/0`、Core `125/125`、Worker `356 passed / 1 Named Pipe 环境 skip`、目标取消用例 `1/1`、R09 高对比 `3/3`。Playnite 全量扫测中断在 122 类中的 6 类，不能宣称全量通过。证据见 [CI-WORKER-CANCEL-RACE-FIX-20261015](design/reviews/ui-finesse-round3-20260915/evidence/CI-WORKER-CANCEL-RACE-FIX-20261015/README.md)。
- `.tmp` 清理已释放约 588 MB；SDK8.0.423 必须保留供后续验证。未跟踪的其他 Q/R TRX、临时 WPF 项目和 TestResults 保持原样。
- 下一步：同步最终事实后中文 commit/push 到 `main`，通过 GitHub 插件跟踪新 SDK8 与 SDK10.0.401 Actions 至明确终态；如果失败先取完整日志。CI 阶段收口后重跑 R00/R01 freshness，再处理其行为缺口。R09 高对比 CI 断言在本机未复现，真实 Playnite、物理跨屏/呈现帧/ETW仍未验。

## 2026-10-15 当前恢复点：R09 高对比按压态夹具修正

- 当前分支 `main`；前一推送 `c0a98906` 对应 #1028/run `38701408503` 失败。#1027/run `38698959702` 与 #1028 的 SDK8.0.423 和 SDK10.0.401 jobs 都在 R09 high-contrast matrix 的合成 Space KeyDown 后报 bare `Assert.True` Expected True/Actual False。两轮完整 logs 已通过 GitHub 插件读取；diagnostics artifact ID/SHA 和本机复核见 `design/reviews/ui-finesse-round3-20260915/evidence/CI-R09-PRESSED-STATE-RECHECK-20261015/README.md`。
- 当前代码阶段只修测试夹具：用现有 `HighContrastStateProbeButton` 稳定改变 `IsPressed`，保留生产模板 press/release、overlay、focus、动效/高对比组合断言；没有改生产 UI。SDK8.0.423 / MSBuild17.11.48 / VSTest17.11.1 本机 Release 测试项目 build 成功，R09 `3/3`，Q06 routed Space state `1/1`。TextServices COM 清理输出在本机 pass 后仍可见，故不归为测试失败根因。
- 当前阶段提交/推送后，先用 GitHub 插件定位新 run，检查 SDK8 与 SDK10.0.401 jobs；只有明确终态才结束阶段。失败时读取完整 log，不能用本机 SDK8 代替 SDK10。
- CI 收口后继续 R12-04 复核：`ROUND3_PROGRESS.md` 已有“已满足”行和 2026-09-19 行为证据；先确认当前源/测试/DTO 与证据基线，再复用已有 fake/隔离夹具做需要的当前 main 复验。不得访问真实存档。后续未验证边界：真实 Playnite/package-host、物理键鼠、UIA/IME、物理 DPI/跨屏、presented frame、ETW/宿主性能。
- 临时复测 TRX 已复制进证据目录；本阶段结束时删除自己创建的 `.tmp/r09-highcontrast-ci-fix-20261015`。保留已跟踪证据和其他任务未跟踪文件。

## 2026-10-15 当前恢复点：5862856e / R00-R01 fresh

- `main` 最新推送 `5862856e508fdb0abf2478fbbc54c34b34075692`。#1026/run `38690846810` 旧提交两条 CI lane 均失败；SDK10 日志根因为取消期间释放已 Dispose 的 Gate，已修复并本机 SDK8.0.423 验证。该新提交 Actions 尚无可读终态：GitHub 插件 combined status 返回空 checks，公开列表缓存只到 #979 并报加载错误，run ID 未取得，不判断为成功或失败。
- R00/R01 current-head freshness `14/14 fresh`、`0 stale`、`0 matched paths`，package `not-provided`；这是失效检查，不是宿主验收。任务表既有行为证据保持有效。
- 下一项 R12-04：查现有 PreRestore 保护备份、DTO/锁/编排；用 fake service 和隔离目录验证备份失败阻断恢复、重试/取消按同游戏锁和最新状态，不触碰真实存档。
- 本轮 `.tmp` 净释放约 588 MB；保留 SDK8.0.423 以及被历史证据引用的输出。其他未跟踪证据与临时项目保持原样。

## 2026-10-16 当前恢复点：R13-06 行为补证与外机 R09 输入身份

- 起始推送 HEAD `2341ca59e8bca692c9e778c2e31e62ba59016768`，分支 `main`。本轮唯一代码修改是 `tests/GameSaveCenter.Playnite.Tests/R13CloudTransferStageBehaviorTests.cs`，扩展真实生产 `MaintenanceView` STA 行为；新增两种 DTO/状态只用于合成 fixture，没有改生产 UI/DTO/Worker/通知语义。
- 本机 SDK9.0.302/VSTest17.14.1，新隔离构建的 R13 WPF 类 `14/14`、Worker retry `12/12`、Core recovery `1/1`、通知 deduper `6/6`、R09 `2/2`。source validation 与 diff check 通过。TRX/SHA 已归档；本轮自建 `.tmp/r09-r13-repro-20261016`、`.tmp/r13-06-recheck-20261016` 已在确认路径位于仓库 `.tmp` 后清理，释放 `178.1 MiB`；其他 `.tmp`、用户文件、其他任务未跟踪文件保留。
- 外机 R09 新日志 run `20261016T052146719Z-d9d99ac4`、输出 `artifacts/gsc-b/fd7672ef`、WPF classes 116；期望/实际与历史旧 Chrome 2 DIP 断言一致。main 及祖先 `983fee5` 的 line151/152/154 已分别是颜色断言、Chrome 1 DIP、ValidationStroke 2 DIP。本机当前源 R09 2/2 通过。外机没有提供 HEAD/status、源码/DLL/PDB/plugin DLL SHA，根因不能确定；README 已列明从同次 run 取身份的 PowerShell 命令。
- 当前已知 CI：#1041 SDK10 成功，SDK8仍在 package；#1042 SDK10成功、SDK8仍在编译/测试；#1043 两条 lane 均在编译/测试。新代码提交仍待 commit/push，随后查新 run SDK8与SDK10.0.401至终态；旧 run 状态不得混成新阶段结果。`#1040`成功不覆盖本轮代码。
- 下一可执行任务 R13-07 队列筛选/汇总：先核对状态筛选、全局计数、分页 consistency token、过期选择恢复和现有命令；仅用合成数据/fake/隔离状态。真实 network/rclone、Playnite host/通知、OS UIA/IME、物理 DPI/跨屏、最终帧、ETW/宿主性能未验。

## 2026-10-16 最近恢复点：R11 fake host 修复待双 SDK CI

当前 `main` 起始 HEAD 为 `2341ca59e8bca692c9e778c2e31e62ba59016768`。#1041 与 #1042 的 SDK8/SDK10 jobs 均成功；#1043 SDK10 成功、SDK8 在 R11 WPF 行为测试失败。失败根因来自 synthetic host：宽度 debounce timer 触发未初始化 Playnite Plugin 的 `SavePluginSettings/GetPluginUserDataPath`。已为 SaveCenterView 行为测试增加内部 persistence callback seam，生产默认 callback 保持原样；R11 fake host 使用安全 no-op。SDK9.0.302 本机新隔离 build 下 R11 6/6、R09 2/2、R06 6/6、Q13 单类进程 1/1，source validation 与 R00/R01 freshness 均通过；不替代 SDK8/SDK10 CI。

最近外机 R09 日志的 Expected2/Actual1 与旧版第151行断言吻合；当前源码第151行是颜色、第154行才是 ValidationStroke 2 DIP。没有该次诊断 `summary.json`，外机 HEAD/status/source/DLL 身份仍未知。下一步提交并推送本批，跟踪新 SDK8 与 SDK10.0.401 job 直到终态；若失败先读完整日志。两条 lane 成功后继续 R13-07 队列筛选与汇总，并在同次诊断 `summary.json` 可用时复核外机来源。没有验真实 Playnite host、OS UIA/IME、真实 DPI/最终呈现、ETW 或宿主性能；未访问真实存档、媒体与云端。

## 2026-10-17 当前恢复点：R00/R01 证据校正与外机 R09 失败

- 当前 `main` 代码基线 `5c81a07056d64482767d546efe043012abc1e6fc`；Render QA 报告 commit `01efb189488e6d6323d9386f7ff68057c0030cbe`。R00/R01 full RenderHarness 在仓库 SDK `8.0.423` Release build/运行通过，`render-qa OK / 0 PROBLEM`、14 fresh / 0 stale / 0 matched source paths / 2,919 compared paths。旧 Task/Settings 13 个问题未复现；13 MEDIUM toolbar audit 风险仍保留。
- #1053/run `38937972835` 对 `01efb189` 已终态 success。SDK8.0.423 job `117098144434`、SDK10.0.401 job `117098144743` 均 Release `0/0`、Core125、Worker362、WPF隔离125类成功（含 R09/R21）；SDK10 完整日志确认 `dotnet --version 10.0.401`。SDK8 Render QA `0 PROBLEM`，WPF 静态审查 30 XAML 为 `0 errors / 27 warnings / 177 info`，`0.6.73` 包与诊断 artifact 上传成功。当前仍有未提交 R00/R01 文档更新和精简证据，提交只纳入本阶段明确文件；status 中其余 Q/R TRX 与 TestResults 属其它任务，保留。

- 外机失败是真实且独立：日志 R09 `1/2`、整体 exit `1`，WPF 类 `116`。第151行 `Thickness(2/1)` 与历史旧断言吻合，不对应当前源码 line151 颜色断言；测试源码或其配套符号/程序集输入至少一项与当前 main 不一致。具体是旧 checkout、旧测试 DLL、旧 PDB 或其他构建输入尚未确认。本机 SDK9 `2/2`、#1047、#1053 双 SDK成功都不覆盖外机失败。确切失败诊断目录 `D:\workplace\Github\GameSaveCenter\artifacts\build-diagnostics\20261016T052146719Z-d9d99ac4` 不在本工作区；无需重跑，明日用户方便时直接附加此目录（优先 `summary.json` 与 R09 TRX/console）。采集器已有 sourceCommit/dirtyPaths/sourceFiles/SDK/test DLL hash/MVID 信息；PDB SHA 可从失败输出下读取。
- 通过 `scripts/validate-source.py` 与 `git diff --check`；本批仅文档与小型证据摘要，无产品代码变化。R23-08 当前准入复核未发现新代码缺口；下一步中文 commit/push 本次文档校正，查询对应 Actions run 并双 SDK 追至终态，再重扫 ledger 选择首个依赖已满足的现有 Q/R 项。若没有可独立执行项则记录明确环境门禁，不发明实现。
- 未验证：外机的真实 checkout/test DLL/PDB/plugin DLL 身份、外机安装结果、真实 Playnite/UIA/IME/读屏、物理 DPI/跨屏/最终呈现、ETW/宿主性能。合成数据/隔离目录之外的真实存档、媒体和云端未访问。已经清理本任务生成的 RenderHarness `.tmp`；保留 SDK、R08/R21 其它任务目录及其他未跟踪证据。

## 2026-10-25 T00-01 最新接续

- 当前本地提交 `e1127ac0` 之后的默认根入口run `20261024T165132695Z-aadc0bbd` 因R08动画采样失败退出，Release编译0警告/错误、Core157/157、Worker400/400，WPF 74/145类，未发布/安装。修复后R08隔离类连续5轮各3/3，R09类2/2；修复前和五轮TRX归档于 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/r08-motion-window-20261025/README.md`。
- R08测试夹具先等待初始悬停离开动效结束，再把生产模板的4个按钮 hover/press故事板克隆到测试副本并延长8个DoubleAnimation至400ms。真实生产Storyboards的目标/曲线保留，连续性、中间态、方向、最终值断言没有删除；生产MotionTokens仍是fast120ms/press100ms。当前R08源变更提交后必须立即执行默认 `GameSaveCenter-Run.cmd` 并完整核对发布、ZIP/PEXT、安装DLL身份、启动。
- 外机日志确认旧 `ea926c5e` 源码包含stash冲突标记并有9个CS8300；另一附件R09实际Thickness1而期望2的run未附同次HEAD/程序集符号身份。当前本机R09在SDK8.0.423隔离输出2/2，不覆盖外机诊断。推送新main后外机安全同步仍为先 `git stash push --include-untracked`、核对clean、`git pull --ff-only origin main`，再跑标准根入口，用户本机stash保留到主线链路成功后逐项审查。
- 32项专项继续按T00-01、T01、T02、T03账本推进；T00-01保持实施中直到新提交默认根入口完整链成功。真实外机快进后全链、用户stash移植、桌面Ctrl+C、真实宿主/UIA/IME/物理DPI仍未验。

## 2026-10-25 最新交接：标准全链已通过，外机待同步复跑

- 当前产品源码身份 53ee9381d23772a60ebaf7ff16aeb81d6584d28a 的默认根命令 cmd.exe /d /c "GameSaveCenter-Run.cmd < nul" 本机退出0。build run 20261025T091123674Z-d1fdc06a，install run 20261025T091121578Z-c93b09da；SDK8.0.423、Release0/0、Core157/157、Worker400/400、总1968项1911通过/57既有skip/0失败、149 TRX一致、146 WPF类。Worker发布、ZIP/PEXT、六程序集安装身份/SHA及Playnite PID50020启动完成。证据：docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/standard-53ee9381/README.md。没有核验进程内插件加载路径。
- 用户外机最近附件中的root run 20261025T022508878Z-409c39f7 在Q06 Dark hover失败（mouseOver=true但hoverOverlay=0），未进入发布/安装。该日志发生于终端显示从ea926c5e快进至d6a401af之后，早于当前53ee9381。本机通过不能代替外机通过。
- 外机先保留 stash“保存本机 GamePicker 构建前改动”。在外机查看 git status --short --branch、git stash list -n 2；若工作树不干净，另用 git stash push --include-untracked 保存当前改动，再 git fetch origin / git pull --ff-only origin main。核对 git rev-parse HEAD 与 git rev-parse origin/main 一致，再从仓库根运行 cmd.exe /d /c "GameSaveCenter-Run.cmd < nul"。若只允许 fast-forward 的拉取拒绝，停止，不reset/merge/覆盖，返回分支与状态供诊断。保留所有stash直到最新完整链成功且逐项审阅。
- 外机验收还需要同次命令的exit code、HEAD、artifacts/build-diagnostics/<runId>/summary.json、失败/成功阶段日志与Playnite启动结果；不要只提供旧Q06 TRX。Round3用户未跟踪TRX和tests/GameSaveCenter.Playnite.Tests/TestResults/不要清理或暂存。
- 本阶段清理本机5个Q06/R08候选.tmp目录共1456文件/324453441逻辑字节，当前 artifacts/gsc-b/44f15e66、run 20261025T091123674Z-d1fdc06a完整诊断、ZIP/PEXT与安装报告保留。32项计划、真实宿主/物理输入/DPI与外机链均未整体验收。

## 2026-10-26 默认根入口历史全链（已由下方中文入口验收更新）

截至本次交接，产品源码身份为 b29c39a541ba92461e167f14f64917d889293161。默认根命令 cmd.exe /d /c "GameSaveCenter-Run.cmd < nul" 已以退出码0完成；build run 20261025T152449622Z-e85af693、install run 20261025T152447580Z-d50774fa，SDK8.0.423 Release 0警告/0错误，1968项1911通过/57既有skip/0失败，149 TRX一致、146 WPF类，发布/打包/安装/Playnite启动均成功。插件加载路径由同一Playnite会话extensions.log确认。完整证据见 docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/standard-b29c39a5/README.md。

用户外机10月25日附件的Q06失败run 20261025T040600037Z-ec604b91没有同次HEAD/sourceCommit，不能对应到当前源码。外机复跑仍待用户执行；此前stash保留，先安全保存所有本地修改并快进，禁止reset、覆盖或提前stash pop。回报同次HEAD、根命令退出码及artifacts/build-diagnostics/<runId>/summary.json后再判断。

32项专项仍有T00-07跨会话ACL、T01-04真实symlink权限、T01-08真实桌面Ctrl+C与外机复跑、T02-08真实宿主物理输入/DPI、T03-05隔离旧包/设置迁移五项未验。T02-02、T02-04至T02-07现已受控生产夹具验收，但不取代T02-08。不要关闭或终止当前Playnite/Worker会话来执行旧包审计；需在用户明确的独立隔离宿主条件下操作。
## 2026-10-26 T01-04 权限状态交接

审核提升执行上下文的Core 7.6.2路径边界复核中，13项通过、文件symlink因Windows要求Administrator privilege跳过、0失败；哨兵SHA相同，隔离.tmp已清除，未改变系统安全设置。只有当管理员或Developer Mode权限对测试进程可用后才重试，记录见docs/design/reviews/build-ui-reliability-20261022/evidence/T01-04/results-Core-elevated-20261026.json及docs/ai/ENVIRONMENT_CAPABILITY_CACHE.json。

## 2026-10-26 指定一键构建入口中间结果（已完成）

用户确认日常使用仓库根目录 `GameSaveCenter-一键构建安装运行.cmd`，后续构建验收必须直接运行该入口。真实系统指针Tooltip测试已改为默认发现阶段跳过；要验证物理指针时，显式设置 `GSC_RUN_INTERACTIVE_POINTER_TESTS=1` 单独运行。build `20261026T025648945Z-1b7d3b5c` 已完成Release0/0、Core157/157、Worker400/400、1968总计1910通过/58跳过/0失败、146 WPF类，但打包器因未提交测试源码按身份保护停止。提交此候选后必须再次运行中文 `.cmd` 完整链，确认发布、ZIP/PEXT、安装身份与Playnite启动均完成后才能报告入口通过。详细诊断身份见 `docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/r05-pointer-optin-20261026/README.md`。

## 2026-10-26 指定中文一键入口完整链通过

提交 b05e569667925b6747f5f588d1c69ef50f84a772 后，从仓库根直接运行 cmd.exe /d /c "GameSaveCenter-一键构建安装运行.cmd < nul"，完整退出码0。build run 20261026T033415954Z-814046fa、install run 20261026T033414003Z-2c4989e0。SDK8.0.423/Release、0警告/0错误、Core157/157、Worker400/400、1968总计1910通过/58跳过/0失败、146 WPF类；Worker发布、ZIP/PEXT、六程序集安装身份核验和Playnite启动成功。58个skip包含真实桌面指针Tooltip用例；需要物理输入复测时设置 GSC_RUN_INTERACTIVE_POINTER_TESTS=1。安装报告仅确认落盘身份，未读取运行进程的插件程序集加载路径。完整证据见 docs/design/reviews/build-ui-reliability-20261022/evidence/T00-01/r05-pointer-optin-20261026/README.md。

## 2026-10-26 外机4K存档历史表格问题接续

用户报告另一台4K电脑中，存档中心“历史版本”表格在窗口拉伸后仍停留原尺寸。根因为 `SaveHistoryGrid` 仍有 `560 DIP` 固定上限；本轮只移除历史表这项上限，按当前页面视口预算计算表格高度。候选表、当前游戏选择器、共享滚动条、真实命令/绑定、虚拟化和恢复安全语义未改。

提交前验证：SDK8.0.423；历史/详情/页面几何类11/11；完整 Render QA 重跑退出0，3840×2160逻辑DIP下历史表格为1741×1695 DIP、2560×1440为1101×899 DIP，两主题和缩放矩阵无PROBLEM。首轮仅侧栏快速动画探针超时，重跑到达目标；两份诊断保存在本轮临时输出，待归档后清理。离屏结果不是外机物理DPI或Playnite实机证据。

下一步：候选代码/测试提交后，直接从仓库根运行 `GameSaveCenter-一键构建安装运行.cmd` 完成标准构建、全测试、发布、打包、安装身份核验与启动；然后归档同次summary/TRX/身份信息并清理本轮自有临时产物。用户外机4K复核仍待回报。详细记录见 `docs/design/reviews/ui-history-table-4k-20261026/README.md`。
## 2026-10-27 当前接续：90bf0405存档历史表格修复

当前 `main`/`origin/main` 源码身份 `90bf040567f013f3a8d9ed8667028a4edb2ec524`。最新中文根入口全链实际退出0：build `20261027T010319835Z-7b052459`、install `20261027T010317740Z-96e7b91b`、package `20261027T012406316Z-c7e3272f`；SDK8.0.423 Release、155步全0、solution0 warning/0 error、1968项1910 pass/58 skip/0 fail，149份TRX一致、146个WPF隔离类。发布、打包哈希、安装版本/六程序集身份、Playnite启动及本次插件加载路径均核实。完整验收材料：`docs/design/reviews/ui-history-table-4k-20261026/`。

存档历史表格已移除固定560 DIP上限；RenderHarness 2560×1440逻辑DIP为1101×899，3840×2160为1741×1695，浅/深色及收缩恢复通过。用户另一台物理4K电脑尚未现场复验，不能将离屏DIP截图当作该机/真实Playnite证据。首次Worker临时SQLite目录清理失败的摘要、TRX、日志已保留；相同代码定向和Worker全组复测通过后，标准根入口整链再次成功。

后续仍有5项T任务等待权限、外机或宿主/物理输入条件：T00-07、T01-04、T01-08、T02-08、T03-05。T03-05本次核对了当前安装插件从安装目录加载，旧包隔离加载与设置往返仍待验。Round4机器状态保持40验收/2满足/21宿主待验/1权限阻塞，本次视口修复没有重复实现或关闭S01功能项。

## 2026-10-27 S02-04 当前 SDK8 标准链证据

S02-04 实现 `1b17e4a0` 已包含在 `90bf0405` 全链源码中。共享 T00-01 根入口结果退出0，SDK8.0.423；R10 上下文6/6、通知收件箱2/2、Worker精确任务查询10/10、R09焦点2/2。原始TRX与hash见 `docs/design/reviews/ui-finesse-round4-20261018/evidence/S02-04/sdk8-standard-90bf0405.json`；机器账本的 `hostVerificationState` 仍 pending，因为没有真实通知页面导航/返回交互证据。

本次完整进程名只读检查发现 `Playnite.DesktopApp` PID 39152（2026-10-27 09:24:11 启动）和 `GameSaveCenter.Worker` PID 42800（09:24:21 启动）仍在运行。前一次 `Get-Process -Name Playnite` 查询没有匹配带 `.DesktopApp` 后缀的进程名，不能据此称 Playnite 已退出。两个进程均未终止；T03-05 仍须等它们正常退出后，才可沿隔离配置流程验证旧包和设置，避免接触正常用户设置、存档或媒体。
## 2026-10-27 T03-05 90bf0405隔离启动前置复核

用户确认Playnite已退出。2026-10-27 10:36+08:00目标Playnite与Worker进程数为0；进程冲突条件解除。旧候选 `02119729651ae687f2f1e5316ba4e48a3da69045` 至当前 `90bf040567f013f3a8d9ed8667028a4edb2ec524` 的产品源码变化仅8个Playnite页面/视口文件，Settings、Contracts、Core、Worker及数据库迁移路径无变化。当前PEXT SHA-256 `D5A4970893497134188308978E111897FA3AB8E0F9AB074EA451B26CB4A48F6A`，对应完整中文根入口 build/install/package run `20261027T010319835Z-7b052459` / `20261027T010317740Z-96e7b91b` / `20261027T012406316Z-c7e3272f`，外层退出0。详细证据：`docs/design/reviews/build-ui-reliability-20261022/evidence/T03-05/source-compat-90bf0405.json`。

T03-05仍实施中：启动器的`Win32_Process.CommandLine`身份预检有历史Access Denied，本批按不重复探测规则未重试或绕过。没有启动隔离宿主、安装旧包或访问正常用户配置/真实存档。下一步需要该身份预检具备新的授权条件，再在独立用户数据和扩展目录完成旧包加载、升级和设置往返。

## 2026-10-27 T01-04进度表校正

32项进度表原T01-04行缺失任务标题，导致列错位。已按实施计划和 [T01-04证据](design/reviews/build-ui-reliability-20261022/evidence/T01-04/README.md) 补为“路径越界负例”。状态仍为代码完成待验收，提交`d2429890`；符号链接权限阻塞未改变。32条任务行的列数已统一核对。

## 2026-10-28 当前接续：Round5 U02-05/06

当前 `main` 已推送实现提交 `417bed510806f965122554beb4419082443b905e` 与完整覆盖修正 `f59fe4c86c78cb2fc11414a431aceb49821910ee`。本轮将所有 Playnite 项目 XAML 的 1 DIP 边框改用共享 `GscHairlineThickness`，增加共享圆角令牌与按 Border 实际尺寸生成、保留既有消费者Clip的圆角裁切行为。精确 SHA 的 SDK8.0.423定向测试165通过、39既有skip、0失败；source validation、XAML 26文件、WPF静态37文件/0 error和双主题 render-qa 334 PNG/0 PROBLEM通过。当前截图审计输出、逐图SHA、报告、TRX与实现摘要见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U02-05-06/`。

GitHub `windows-build.yml` run `40554157661`（初始候选）和 `40555566776`（最终源SHA）最近均在SDK基线与SDK10.0.401测试阶段；job ID和当时状态见 `ci-runs.json`。下一步查询完成状态，读取失败日志与artifact身份；若失败，按原始诊断修复并推送新代码提交。required-checks读取403，远端仍待验。真实Playnite、UIA/键盘/IME和物理DPI没有验证；不触及真实存档恢复、媒体删除或云端写入。

接续按计划进入U02-07/08独立小批。整轮最终候选提交后，以实际根入口 `GameSaveCenter-一键构建安装运行.cmd` 完成构建/测试/发布/打包/安装身份核验/启动，并按职责单独验证 `scripts/build.cmd`；当前不要用历史全链代替。本阶段的D盘空间与证据体量见U02-05/06 `BASELINE.md`；保留用户和其他任务TRX/TestResults，既有 `.tmp` 清理被策略拒绝，不换shell绕过。
## 2026-10-28 Round5 U02-07/08恢复点

U02-07/08已检查共享阴影/主题资源与R09测试，现有实现满足计划要点，本批无生产代码差异。SDK8专项9/9、0 skip；受控90秒 WPF 探针82轮/351动作/0失败，总动作P95 714.46ms；相较U00代理基线933.16ms仅能作逻辑布局参考。证据在docs/design/reviews/ui-polish-round5-20261027/evidence/U02-07-08/，任务状态保留“代码完成待验收”，真实Playnite、UIA/键盘/IME、实体DPI待验。Render QA继承U02-05/06双主题334 PNG、0 PROBLEM。

GitHub windows-build.yml：run 40554157661 SDK10 job 122365586753成功/artifact 12758905811，baseline已过render-qa与WPF静态审查、正在生成扩展包；run 40555566776（f59fe4源码）与40557567716（文档）双job仍运行。required-checks端点此前403；不推断保护状态。状态清单：docs/design/reviews/ui-polish-round5-20261027/evidence/U02-05-06/ci-runs.json。下一批继续U03-01～03共享按钮状态/忙碌/图标命中区，独立于旧S/T宿主和权限待验。最终整轮仍须提交候选后运行中文根入口完整链、单独核对scripts/build.cmd职责，并验证候选SHA的双SDK所有适用CI job。

## 2026-10-28 Round5 U03-01/02/03接续

当前HEAD为 8c927a93cff92b923a8efbedbdf28aadbc10d00b（“补齐图标按钮无障碍名称回归”），已push。U03-01～03已有共享按钮五态、忙碌状态稳定与34/36 DIP图标目标；新回归断言扫描生产XAML图标操作的AutomationProperties.Name、Command/Click与共享FocusVisual。SDK8.0.423精确SHA13/13、0 skip，双主题五态10图及TRX、失败诊断清单见 docs/design/reviews/ui-polish-round5-20261027/evidence/U03-01-03/。状态保留“代码完成待验收”，不能把合成hover/press或源码UIA断言称作物理鼠标、Narrator或真实Playnite验证。

Actions run 40561836233（baseline job 122392618285、SDK10 job 122392618705）截至2026-10-27 18:43 UTC都在编译/测试；U02源码与文档run及SDK10 artifact记录在Round5 evidence/U02-05-06/ci-runs.json，required-checks endpoint之前403。接下来推进U03-04/05：先读共享TextBox/搜索控件资源和页面输入绑定，保持IME composing不触发提交、Escape遵循各页面契约、结果数量不挤压输入；已获用户授权，无需再次询问。完整中文根入口、独立 scripts/build.cmd及整轮CI待最终候选阶段执行。保留用户/其他任务TRX、TestResults，不对既有清理策略拒绝换shell重试。

## 2026-10-28 Round5 当前接续：U03-04/05/06/07

当前main已push `d1fc1308317fb805d61d67a7dda77d71e0afff18` 与 `5300a2b5c70f7736f1f46617667de73749b8d883`。U03-04/05已完成输入禁用/错误可达语义和搜索/清除布局回归，SDK8.0.423精确SHA 32/32、Render QA双主题394 PNG、0 PROBLEM；U03-06/07复用现有下拉/勾选控件，只加ComboBox长选中项源码守护，SDK8精确SHA 13/13。证据与边界见`docs/design/reviews/ui-polish-round5-20261027/evidence/U03-04-05/BASELINE.md`和`U03-06-07/BASELINE.md`。

CI：runs `40560233057`（1324）至`40567683673`（1328）均已完成；每个精确提交的baseline与SDK10.0.401 job都成功，完整job/artifact身份见`evidence/U02-05-06/ci-runs.json`。U03-04/05另有`evidence/U03-04-05/ci-run-40566121765.json`。required-checks接口此前403，保护状态仍远端待验。继续独立控件小批；不重试旧S/T权限拒绝、不动游戏选框、滚动条或安全语义。最终整轮候选仍必须运行中文根入口完整构建/测试/发布/打包/安装身份/启动、单独验证`scripts/build.cmd`并查询该源码SHA的双SDK所有适用CI job。U03-04/05清理清单列出的Render QA副本在2026-11-09只读复查时已不存在；没有执行删除或认领空间回收，见`evidence/U03-04-05/checks/cleanup.json`；保留其它任务TRX与共享TestResults。

## 2026-10-28 Round5 U03-08/U04-01/02恢复点

当前已推送到`main`的最终源码/测试身份为`0c7c42687bd3be6f1f97192c50b5ca580e6f4545`。U03-08去重无生产差异；U04-01共享动效令牌收敛、U04-02按钮Light/Dark快速hover合成扫过与清尾行为覆盖。SDK8精确组21/21+2/2、0 skip；source validation、XAML26/26、WPF静态37文件/0 error、RenderHarness Release 0/0、Render QA双主题394 PNG/0 PROBLEM。实现/回归提交为`631b218e`、`95b5dbf9`、`0c7c4268`，报告/TRX/清理/CI身份见`docs/design/reviews/ui-polish-round5-20261027/evidence/U03-08-U04-01-02/`。

最新Windows Actions run `40572542627` 的baseline job `122430277192`和SDK10 job `122430276522`均仍在编译/测试；required-checks接口403，不能推断分支保护。下一批继续U04-03/04/05：已存在的按压逆转和取消/禁用行为复用测试；只在共享生产Tab模板加轻量可降低动态效果的选中指示过渡，并验证快速切换及焦点独立；输入焦点、校验和清除保持即时反馈。真实Playnite、Narrator/UIA、物理鼠标、IME、实体DPI及真实恢复/媒体删除/云端写入均不在视觉验收内。

阶段Render QA截图副本位于本仓库`.tmp/round5-u03-08-u04-01-02-render-95b5dbf9`，共394 PNG；有先前Remove-Item权限拒绝，因此不重试、不换Shell。只保留一份截图副本并已归档核验报告，完整记录与磁盘空间见对应`cleanup.json`。当前工作树还有先前任务/其他过程遗留的未跟踪TRX、TestResults和证据目录；不清理或纳入本次文档提交。最终Round5候选必须先提交，再由`GameSaveCenter-一键构建安装运行.cmd`执行全链、单独核验`scripts/build.cmd`，并查询候选SHA的基线SDK与SDK10所有适用job/artifact。
## 2026-10-28 Round5 U04最新交接

当前`main`已包含并推送源码/测试提交`4225eb17139a844ede87219f02a9ad97e88a12de`（`增加工作区标签选中动效`）。U04-03/04/05/07的SDK8.0.423行为15/15、Disclosure共享令牌1/1、source/XAML/WPF静态和Render QA通过；证据见`docs/design/reviews/ui-polish-round5-20261027/evidence/U04-03-05/BASELINE.md`。此前修复同批旧Disclosure 150ms断言后，源码run `40578426793`及文档run `40575315327`的baseline/SDK10 job仍需完成；required checks endpoint 403，不推断保护状态。

本次继续U04-06/08：共享`GscDisclosureCard`被禁用时直接到当前展开终态并移除进入/退出Storyboard；本地SDK8.0.423隔离行为套件正验证中，包括中断恢复及100次开合后单一Chevron/Transform稳定。测试与静态/Render验证通过后再提交推送，远端对精确提交核对所有适用job/artifact。未覆盖的取消与窗口失活情形、真实Playnite宿主需照实标记待验；不改变业务取消、安全或云写入语义。

下一批在U04-06/08完成和交接后继续本轮80项，不能等待旧S/T宿主或权限状态，也不重复试探API权限拒绝。整轮最终候选仍需中文根入口完整安装启动链与独立`scripts/build.cmd`职责检查；本批不得误用完整链替代Final gate。保留游戏选框/滚动条系统、命令/Binding、UIA/键盘/IME、虚拟化、主题/DPI及Playnite兼容约束。真实存档恢复、媒体删除、云端写入不在视觉验证范围。

## 2026-10-28 Round5 U02最新交接

## 2026-10-28 Round5 U05恢复点

源码/测试提交`237e993f9e03541f5e8056c30cab8fdb029c0a77`已推送；本地SDK8.0.423行为5/5、0 skip，Source Validation、XAML26/26、WPF静态37文件/0 errors及精确SHA Render QA 394 PNG/0 PROBLEM已通过。run `40623449222`基线job `122602679724`(SDK8.0.423)与SDK10.0.401 job `122602679492`均成功，各1982总/1924通过/0失败/58既有skip；基线扩展包生成及三个artifact的ID/大小/SHA见`docs/design/reviews/ui-polish-round5-20261027/evidence/U05-01-02/ci-run-40623449222.json`。完整证据和边界见`evidence/U05-01-02/BASELINE.md`。Required-checks API既有403仍使分支保护状态待验，不推断required checks。

继续U05-03/04时保持当前游戏选框、滚动条、命令/Binding、键盘/UIA、虚拟化、Reduced Motion与安全/取消语义；真实Playnite待验不阻断其它独立项。U05-01/02精确提交的双SDK GitHub job已闭合成功。最终硬门禁仍是中文`GameSaveCenter-一键构建安装运行.cmd`完整构建/测试/发布/打包/安装身份/启动，以及独立`scripts/build.cmd`实际职责；二者不能互相替代。保留Round3用户TRX和共享TestResults；本轮Render QA当前报告和精简前后图已归档，临时全量图清理需边界/引用核对后仅用PowerShell定点处理。

## 2026-10-28 Round5 U05-03/04 当前接续

本批只补充详情对象与弹层退出行为证据，生产实现继承237e993f。SDK8.0.423 Release定向9/9、0 skip，source/WPF静态通过；U05-03代码完成待验收，U05-04仍需菜单和所有抽屉实际开闭/回焦证据。失败夹具及缺构建身份诊断保留，详见docs/design/reviews/ui-polish-round5-20261027/evidence/U05-03-04/BASELINE.md。最终根入口完整链、独立scripts/build.cmd及当前提交CI仍待完成；不重复旧权限探测。

提交后复核：实现/测试提交18d73836e58946eb85c8db1c50a85519d14e1b3d已推送；冻结跟踪文件后SDK8.0.423 Release精确身份9/9、0 skip、退出0，见tests/u05-03-04-exact-18d73836.trx。GitHub run40638353451的baseline job122650472010及SDK10 job122650471976均仍在运行，无终态或artifact，见ci-run-40638353451.json。required-checks既有403不重试。

## 2026-10-28 Round5 U05-04说明弹层接续

生产键盘说明Popup由硬编码Fade/透明改用共享资源，增加打开焦点、Escape关闭和触发器回焦及UIA名称。SDK8.0.423 Release组合16/16、0 skip；source/XAML26/WPF静态0 error，scripts/render-qa.ps1退出0、双主题394 PNG/0 PROBLEM。证据见docs/design/reviews/ui-polish-round5-20261027/evidence/U05-04-help/BASELINE.md；U05-04代码完成待验收，提交后CI待查。继续U05-05/06加载与进度小批；整轮最终中文根入口完整链/独立scripts/build.cmd及真实宿主边界保留。

## 2026-10-28 Round5 U05-05/06当前接续

共享WorkspaceStatePresenter延迟180ms显示Loading视觉提示（Hidden保留测量槽），错误/内容状态立即切换，退出/隐藏/卸载停止计时器。生产进度语义去重保留，新增实际进度列未知/0/73/取消/成功五态宽度与右边界检查。SDK8.0.423 Release组合13/13、0 skip；source、XAML26、WPF静态0 error、scripts/render-qa.ps1退出0/双主题394图/0 PROBLEM。证据见docs/design/reviews/ui-polish-round5-20261027/evidence/U05-05-06/BASELINE.md。两项代码完成待验收；新提交CI待查询，旧S/T边界不变。已安全清理本批一份无引用中间成功TRX，保留最终/失败诊断和当前渲染。接续U05-07/08；整轮中文根入口完整安装启动链与独立scripts/build.cmd仍待最终候选执行。

## 2026-10-28 Round5 U05-07/08当前接续

生产Shell换页/卸载清理说明Popup、命令层和PageHost动画；TaskCenterView卸载取消详情退出代次/时钟。31次切页×主题×弹层×详情中断及Shell卸载组合通过，缓存/筛选/选中/滚动3项和隐藏/最小化进度1项通过，合计SDK8.0.423 Release7/7、0 skip。source/XAML26/WPF静态0 error、scripts/render-qa.ps1退出0/双主题394图0 PROBLEM。证据见docs/design/reviews/ui-polish-round5-20261027/evidence/U05-07-08/BASELINE.md。两项代码完成待验收，真实宿主及新提交CI待验；接续U06-01/02共享表格小批。最终中文根入口完整安装启动链与独立scripts/build.cmd仍是硬门禁。当前审计和有价值失败诊断保留，删除清单为空，未碰用户/其他阶段输出。

## 2026-10-28 Round5 U06-01/02当前接续

本批去重复用共享表格节奏与S01密度，无生产资源变更。补表头未排序/升/降序文字几何与箭头槽位、四页双主题三态叠加及失焦选择，并在302对象滚动后核对行容器实例承载不同Item、无旧状态串色；媒体Standard例外保留。初轮组合16/16，强化滚动专项1/1、0 skip；独立页夹具补真实Shell的有限视口调用，原失败保留。source/XAML26/WPF静态0 error；Render QA继承同生产源码U05-07/08，未制造截图副本。证据docs/design/reviews/ui-polish-round5-20261027/evidence/U06-01-02/BASELINE.md。两项代码完成待验收；提交后双SDK CI待查，真实Playnite/物理输入/UIA/DPI与最终中文完整链、独立scripts/build.cmd未验。接续U06-03/04行内动作与工具栏。

## 2026-10-28 Round5 U06-03/04当前接续

复用行内常显删除文字与目标绑定，补实际焦点、受控悬停列宽和安全对象检查；复核窄宽工具栏换行、筛选摘要和多选选择往返。SDK8.0.423 Release 7+9项通过、0 skip；source/XAML26/WPF静态0错误，生产视觉未变，Render QA继承同源码U05-07/08。证据docs/design/reviews/ui-polish-round5-20261027/evidence/U06-03-04/BASELINE.md。bca60704的run40639378202双SDK job成功，原始日志及3个artifact身份见该证据CI清单；required checks既有403不推断。U06-03/04代码完成待验收，接续U06-05/06。最终根入口完整链、独立scripts/build.cmd和真实宿主仍待验。

## 2026-10-28 Round5 U06-05/06当前接续

生产代码未改。存档历史非零滚动起点进入/清除40项多选保持偏移，Escape保留选择，双主题断点往返保持选择和焦点；实际任务页空/筛选无结果/错误区分，清筛选合成命令不触发刷新。SDK8.0.423 Release最终17/17、0 skip；首次锚点夹具缺有限视口失败已保留，修正后原断言通过。source/XAML26/WPF静态0错误，Render QA继承同生产代码。证据docs/design/reviews/ui-polish-round5-20261027/evidence/U06-05-06/BASELINE.md；两项代码完成待验收，真实宿主和新提交CI未验。未采集阶段开始前磁盘快照，证据中明确记录该限制；未删除其他任务输出。接续U06-07/08，最终中文根入口完整链及独立scripts/build.cmd仍待验。

2026-10-28 CI新失败：run40644355886 SDK10及run40645391789双SDK在ProcessMappingInlineActionBehaviorTests第87行受控IsMouseOver断言失败；原始job日志与artifact身份见ci-hover-failures.json。生产命令未执行失败；测试在注入状态后泵送后台消息，可能先收到真实桌面指针更新。夹具改为同步UpdateLayout后立即检查进入/退出悬停，保留可见性、焦点、列宽与目标断言。SDK8.0.423本地1/1、0 skip，TRX见tests/ci-hover-synchronous.trx；当时工作树另含U06-07/08候选，SDK10和新提交CI仍待验。假设尚待远端验证，不声称CI已修复。

## 2026-10-28 Round5 U06-07/08当前接续

候选路径表移除560 DIP上限，沿用有限剩余高度预算；同条件3840×2160逻辑DIP由1747×560增至1741×1665，窄短窗回缩/内部滚动通过。SDK8.0.423 Release组合4/4、0 skip；R18 2千/1万/2万夹具任务最多10实现行、媒体最多7，保留媒体Standard例外；实现行和变换无活动动画、模板无逐行Storyboard。source/XAML26/WPF静态0 error、双主题Render QA394图/0 PROBLEM。报告、前后图、失败诊断和安全清理见docs/design/reviews/ui-polish-round5-20261027/evidence/U06-07-08/BASELINE.md。969bfc20的run40640556766双SDK均成功、三个artifact身份已登记；U06-03受控悬停失败修正3ecacdc0的run40647037308尚在运行。真实Playnite/物理DPI和最终中文根入口完整链及独立scripts/build.cmd仍待验；下一批U07-01/02。

## 2026-10-28 Round5 U07-01/02当前接续

生产DialogOverlay动作区从水平StackPanel改为WrapPanel，非末项统一8 DIP间距；标题/真实对象与影响文本、独立正文滚动、危险确认安全策略保留。SDK8.0.423 Release10/10、0 skip，含220 DIP受控按钮换行、合成Escape取消回焦、重复确认保护；一次反射重载歧义失败已修正并保留。source/XAML26/WPF静态0 error，Render QA双主题394图/0 PROBLEM；证据docs/design/reviews/ui-polish-round5-20261027/evidence/U07-01-02/BASELINE.md。真实Playnite长正文/物理输入/UIA/DPI待验。悬停修正3ecacdc0的SDK10 job成功，baseline仍在运行，artifact身份已记录；最终完整中文根入口链、独立scripts/build.cmd和本批CI仍待验。接续U07-03/04。

## 2026-10-29 Round5 U09-05～08 最终门禁与接续状态

继续严格以 `docs/design/reviews/ui-polish-round5-20261027/PROGRESS.md` 为逐项状态源。Round5 冻结源码候选 `5f0eb6209ccfb33c67efac36aee68aee204de614` 已完成最终本地门禁：中文根入口发布/安装/启动退出0，独立 `scripts/build.cmd` 退出0；两次 SDK 8.0.423 Release 测试各2012项、1954通过、0失败、58个明确 skip。`windows-build.yml` run `40768381673` 的 baseline 与 SDK10.0.401 job 均成功；artifact/安装身份/TRX与精确限制见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-05-final-5f0eb620/`。

`GameSaveCenter-一键构建安装运行.cmd` → `GameSaveCenter-Run.cmd` → `scripts/dev-install-run.ps1 -Configuration Release`；`scripts/build.cmd`只覆盖解决方案构建/测试。已安装 Playnite PID `42296` 仅证明进程启动，不代表 Playnite 页面已做视觉验收。真实存档恢复、媒体删除、云端写入没有执行。

机器全局仅装 SDK `9.0.302`；仓库要求的 SDK `8.0.423` 保存在本地工具目录 `.tmp/round5-u09-01-03/dotnet-sdk8`，这是继续本地构建所需的活跃工具，必须保留；用该路径设置 `DOTNET_ROOT`/`PATH`，不可改 `global.json`、用 SDK9冒充基线或把 SDK复制进仓库。该目录其余已归档的旧测试/截图/日志和 U09-05 本批临时输出已按边界清理；清单、锁占用检查和空间前后值见 `docs/design/reviews/ui-polish-round5-20261027/evidence/U09-05-final-5f0eb620/cleanup.json`。

CI 两 job 均通过，但连接器先前读取 `main` required checks/branch protection 返回403，未重复探测；U09-06 保留“远端待验”，由有权限维护者执行 `gh api repos/Nikilua/GameSaveCenter/branches/main/protection/required_status_checks` 并核对两个 job。其余仍需真实验收的项：U07-05来源数据契约缺字段，U09-01逐批同数据双主题对照仍不完整，U09-04缺 U00 逐帧/累计分配基线；按 PROGRESS 保留状态，不声称整轮80项全结项。U09-01-03旧本地失败 TRX 已脱敏归档，当前精确SHA成功 TRX 在 U09-05-final 证据中。保留用户和其他任务的 `TestResults`。

2026-11-09 Round5接续：U03-08/U04-01/02进度和CI状态已核正；冻结整合提交`5c0c57b06aed27dc46c41ef3d655ec20dafa5ec7`的#1398双SDK job成功，具体身份见Round5 `evidence/U09-final-5c0c57b0/github-ci.json`。任务保持“代码完成待验收”，外部Playnite/UIA/实体输入/DPI未核。下一小批依PROGRESS中的U04-03/04/05等现有清单推进，勿因宿主边界停止独立工作。C盘此刻仅3,193,511,936 bytes，完整根链4 GiB预检未达；D盘20,195,618,816 bytes。仅清理已确认属于本阶段的仓库`.tmp`输出；不清系统缓存、用户TestResults或卷/盘符。启动最终中文包装器前先以PowerShell正常退出Playnite窗口，让其自行关闭自有Worker；不要用`Stop-Process -Force`。

2026-11-09 Round5第二批接续：U04-03/04/05/07历史状态已核正，旧 #1333/#1334 双SDK失败终态保留；冻结候选 #1398 双job全绿，身份见对应证据文档。U04-04的 `388c46ea` 修正已纳入冻结候选，e6只作历史配对。随后可按PROGRESS推进U04-06/08；这批本地临时输出路径均已不存在。纯文档检查不重复build。最近C盘实测3,203,391,488 bytes（距4 GiB差1,091,575,808 bytes），D盘20,194,029,568 bytes；不能因用户先前报告释放就跳过硬门槛。最终入口前给用户PowerShell正常关闭Playnite主窗的命令，由Playnite自行退出Worker；不强杀进程、不做卷/盘符操作。

2026-11-09 Round5第三批接续：U04-06/08历史终态与cleanup已核实。#1335原始源码两job failure是Q14夹具初始化，后续冻结候选#1398全链/双SDK success；真实Playnite/取消/窗口失活仍待验。四个stage-owned构建`.tmp`输出已安全删除，精确清单见Round5 `evidence/U04-06-08/cleanup.json`。最近检查C盘3,211,915,264 bytes，距4 GiB差1,083,052,032 bytes；D盘20,221,698,048 bytes。下一小批按PROGRESS推进U05-01/02，不因该空间门槛停止独立视觉任务；完整中文入口前仍须满足门槛并让用户按PowerShell命令正常关闭Playnite，不强杀Worker。

2026-11-09 Round5第四批接续：U05-01/02两SDK任务CI状态已核实，活动页重排SHA `25bcbf79…` 的#1423双job success；真实宿主仍待验。相关`.tmp`输出均不存在，归档截图/TRX/log保留。最终本地硬门禁当前缺C盘约1.08GB并且准确SDK8.0.423未安装（只有SDK9.0.302）；恢复8.0.423后继续，不改`global.json`、不替换SDK。下一批按进度推进U05-03/04。

2026-11-09 Round5第五批接续：U05-03/04的#1341/#1342/#1343/#1345基线与SDK10 job均已核为success，早先“运行中/待查”记录已更正；#1423对后续整合源码也双SDK成功。U05-04帮助弹层的开闭/ESC/回焦追补证据已归档；真实Playnite及外部UIA/IME/物理DPI仍待验。`.tmp/round5-u05-03-04`、`.tmp/round5-u05-help`及关联父目录复查不存在，无本批可安全删除输出，未碰用户/其他任务TRX/TestResults。按PROGRESS继续U05-05/06；根入口前恢复SDK8.0.423并满足C≥4GiB、D≥3GiB，禁止通过改SDK基线、清未知数据或操作卷盘符绕过。required-checks既有403标“远端待验”，不重复权限探测。

2026-11-09 Round5第六批接续：U05-05/06的生产加载延迟与任务真实进度槽位已去重核实。共同源码SHA e570f7b7的#1500双SDKworkflow成功，且当前HEAD的src/tests/scripts相对该SHA无改动；该记录不替代最新HEAD中文根入口门禁。旧阶段.tmp/round5-u05-05-06现不存在，不归因其移除，也无本批删除。检查时C盘3,102,400,512 bytes（距4GiB少1,192,566,784），D盘20,184,997,888；不清理C盘外部未知文件。两项仍代码完成待验收，下一批依PROGRESS推进U05-07/08。

2026-11-09 Round5第七批接续：U05-07/08当前代码/测试与e570f7b7共同源码SHA一致；#1500两SDK成功，6份TRX hash吻合，最终7/7、0 skip，历史失败诊断保留。旧Render QA是969bfc20、WorkingTreeClean=False；`.tmp/round5-u05-07-08/render`复核时不存在，本批没有删除。当前文档HEAD 819f99fc的#1514两job在编译/测试，#1513基线job仍打包、SDK10成功；继续监视原run。真实Playnite、UIA/IME、物理DPI及长期Worker未验。C盘复核3,105,464,320 bytes，差4GiB门槛1,189,502,976；D盘20,183,764,992 bytes。R:当前不存在映射/卷，`subst`为空；只读检查，没有改C/D或盘符。下一批U06-01/02重点是用户报告的选框右缘裁切；U06R5-2911截图含旧“今日工作台”组合，仅作历史，不得恢复或当当前UI通过证据；按Demo-first与真实生产资源验证当前页面。

2026-11-09 Round5第八批接续：U06-01/02复用共享表格和S01密度，无生产源码改动；已复核U09-05当前截图，Overview时间戳、Save History末列及Task Grid详情完整在选框内，历史U06R5“今日工作台”画面不作当前布局验收。行为11/11、R10补测3/3、资源字典140 pass与39条撤销架构断言NotExecuted（不计通过），Render QA 394图/0 PROBLEM；#1500共同源码e570f7b7双SDK成功。文档Source Validation与2份Markdown的1,013条本地链接通过，git diff-check exit 0；只移除本批自建校验日志2份/361 bytes，当前审计、最新package/build及有证据引用的旧探针保留，其他任务TestResults/TRX/存档/配置与盘符未动。C盘实测3,082,756,096 bytes、距4GiB差1,212,211,200；D盘20,182,212,608。#1513两job success；#1514 SDK10 success、基线打包中；#1515双job编译/测试中；新文档提交CI待查询。继续U06-03/04。最终中文入口仍须SDK8.0.423、C≥4GiB、D≥3GiB并由用户正常退出Playnite后验证；本批没有启动构建或宿主。

2026-11-09 Round5第九批接续：U06-03/04逐项去重。行内删除动作保留可见文字、键盘焦点、UIA名称和稳定对象参数；TRX hash匹配17/17。任务工具栏主动作保留详情入口、次要列配置收既有配置区；媒体模式/当前游戏/批量分类/详情和多选筛选语义仍可达。任务页101 passed与11条撤销架构skip、媒体页218 passed与39条撤销架构skip分别记录，skip不计通过；不执行真实删除。2026-10-30局部前后图仅作历史对照，不代表当前整页架构，不恢复“今日工作台”。当前源/测试/脚本与e570f7b7无差异，#1500双SDK full workflow、394图Render QA和WPF静态检查成功；真实Playnite/UIA/实体输入与DPI未验。C盘3,091,267,584 bytes、距4GiB缺1,203,699,712，D盘20,181,245,952；准确SDK8.0.423及用户正常关闭Playnite仍为中文入口门槛。#1513两job成功，#1514基线打包/SDK10成功，#1515基线测试/SDK10成功，#1516双job测试中；新文档提交CI待查。继续U06-05/06。

文档门禁：Source Validation exit0，6份Markdown 1,012本地链接均有效、缺失/越界0，diff-check exit0；只清理本批自建日志2份/361 bytes。C盘清理前后3,092,672,512 bytes、D盘前后20,181,188,608 bytes，没有可归因的空间回收。

2026-11-09 Round5第十批接续：U06-05/06复核完成。存档多选非零锚点进入/清除40项、Escape、双主题断点往返保持选择/焦点；最终17/17、补测3/3、0 skip，早期15通过/2失败的夹具诊断保留不计通过。TaskCenter Empty/FilterEmpty/Error语义清楚，清筛选不会误刷新，错误重试调用刷新并保留旧数据。当前源码与e570f7b7一致，#1500双SDK完整测试、Render QA和WPF静态成功；真实宿主/外部UIA/实体输入与DPI仍未验。#1513双job成功，#1514/#1515基线生成包中、SDK10成功，#1516/#1517双job测试中。C盘3,087,306,752 bytes，距离4GiB差1,207,660,544；D盘20,179,832,832。继续U06-07/08，最终中文入口仍需SDK8.0.423、空间与用户正常退出Playnite。

文档门禁：Source Validation exit0，6份Markdown的1,010条本地链接均存在、无越界，diff-check exit0；只清理自建日志2份/361 bytes。C/D清理前后分别3,085,688,832 / 20,179,759,104 bytes，没有可归因的空间回收。

2026-11-10 Round5第十一批接续：U06-07/08复核完成。高窗不再截断于560 DIP，窄窗回缩/内部滚动保留；受控窗口20k Task与Media列表实现行数有限，Media Standard例外不动。Detached scaleprobe峰值44不等同真实滚动容器或帧率。R18 TRX 1/1，当前共同源码e570f7b7的#1500双SDK全量测试、Render QA和WPF静态审查成功。其旧files.json记录checkout规范化前原始字节，3个临时构建日志缺失，19项文本当前hash/大小不同；当前sdk-version还原CRLF可匹配原清单，故将其限定为原始采集manifest，不作当前checkout hash证明。没有改产品代码或本机重跑构建。真实Playnite/物理4K/DPI/UIA/实体输入/帧率未验。#1513/#1514成功，#1515基线打包/SDK10成功，#1516/#1517/#1518测试中。C盘3,098,148,864 bytes，差4GiB 1,196,818,432；D盘20,177,862,656。继续U07-01/02。

本批文档门禁：Source Validation exit0，6份Markdown的1,013条本地链接均有效，缺失/越界0，diff-check exit0；只清理自建日志2份/361 bytes。C/D清理前后为3,097,378,816 / 20,177,711,104 bytes，没有空间回收。

2026-11-10 Round5第十二批接续：U07-01/02对话框层级和确认动作复核。真实请求标题/对象影响文本、独立正文ScrollViewer、可换行操作区仍在；危险确认不默认Enter，Escape取消并回焦。SDK8最终10/10、hash匹配，早期9/10反射重载失败保留。2026-10-30双主题双尺寸图片仅作历史，不声称当前宿主验收。当前共同源码e570f7b7的#1500双SDK完整测试、Render QA和WPF静态成功；真实Playnite长正文/UIA/键鼠IME/DPI待验，未触发恢复、删除或云写入。#1513/#1514两job成功，#1515基线打包/SDK10成功，#1516-1519双job测试中；本批CI待查。C盘3,113,365,504 bytes、距4GiB差1,181,601,792；D盘20,176,363,520。继续U07-03/04。

本批文档门禁：Source Validation exit0；6份Markdown相对链接缺失0/越界0，diff-check exit0。只生成并删除仓库.tmp内3个校验日志/1,278 bytes；C盘校验前/后3,113,865,216 / 3,117,977,600 bytes，D盘均20,176,359,424 bytes，不声称空间回收。

2026-11-10 Round5第十三批接续：U07-03/04提示框与列菜单复核。共同源码e570f7b7由#1500双SDK完整workflow覆盖；现有真实WPF Tooltip边缘组6/7、1项系统指针opt-in skip，列菜单定向5/5。确认提示下锚/显式位置优先/主屏底边翻转、必要列禁用提示与UIA、稳定顺序和循环导航配置。未增加不存在的图标/快捷键/子菜单数据；程序化Popup焦点探针仍不能代替实体方向键。Playnite、Narrator、实体输入、IME、混合DPI待验，未改源码。#1519/#1520双job运行；#1515/16/17有基线job运行、SDK10成功；#1518双job运行。继续U07-05/06。

本批文档检查：Source Validation exit0；6份Markdown 1,013条本地链接有效/越界0；diff-check exit0。3个校验临时日志/1,278 bytes在检查仓库.tmp路径与重解析点后精确删除；C/D校验前后3,109,629,952 / 20,174,999,552与3,109,355,520 / 20,174,999,552 bytes，不归因空间回收。


2026-11-10 Round5第十四批接续：U07-05/06通知来源、卡片密度与Toast堆叠退出复核。当前`src/tests/scripts`相对e570f7b7无差异，精确源码#1500双SDK全workflow成功（测试/WPF静态/394图Render QA）。通知来源仅由真实任务类别或明确会话事件写入，旧记录显示未记录；长标题保留Tooltip/UIA/详情全文。Toast最多4条且最新优先、焦点暂停计时、关闭中间项的退出动画不重排剩余卡片，完成后计时器释放有测试。1040×700 DIP历史浅深主题截图不是当前宿主截图。Playnite通知刷新、Toast实际遮挡、外部UIA/IME/实体输入和物理DPI待验，未执行恢复/删除/云写入。本批不改源码、不重复构建测试渲染。CI #1519-1521运行中，#1515/16/17 SDK10成功而baseline仍运行、#1518双job运行；required-checks远端待验。SDK8仅9.0.302可见，C 3,109,355,520 bytes/D 20,174,999,552；C尚差4GiB 1,185,611,776。继续U07-07/08。

本批文档门禁：Source Validation exit0，6份Markdown 1,025条本地链接缺失/越界均0，git diff --check exit0；只删除仓库.tmp/r5-u07-05-06-doc-check-20261110内3个本批日志共1,278 bytes，路径边界与重解析点已核对。C/D校验前3,106,439,168 / 20,173,574,144 bytes，校验后3,106,230,272 / 20,173,574,144 bytes；不把空间变化归因于临时日志清理。#1518 SDK10 job 129271907547已成功、基线job 129271907043仍运行；#1519/#1520/#1521双job仍运行。


2026-11-10 Round5第十五批接续：U07-07/08设置依赖和错误恢复入口复核。恢复巡检开关旁的说明常驻可见、依赖字段关闭时仍保留数值，全局错误汇总与草稿取消/校验保持；任务恢复卡按权限、离线、传输及未知云端结果分别说明检查步骤。未知结果先确认远端是否接收，不盲目重试；任务范围和业务命令均未变。SDK8.0.423精确恢复组10/10、0 skip；当前e570f7b7由#1500基线/SDK10完整workflow覆盖。历史浅深主题1040×700图不等于宿主验收，未执行恢复/删除/云写入。外部UIA/实体输入/IME/DPI和Playnite错误入口待验。CI #1522/#1521/#1520/#1519双job运行；#1518 baseline运行、SDK10成功；required-checks远端待验。当前SDK仅9.0.302，C盘3,105,419,264 bytes差4GiB 1,189,548,032、D盘20,172,206,080。继续U08-01/02。

本批文档门禁：Source Validation exit0，6份Markdown共1,019条本地链接缺失/越界均0，git diff --check exit0；仅生成后精确删除仓库.tmp/r5-u07-07-08-doc-check-20261110内3个日志共1,287 bytes，先核对仓库边界和无重解析点。C/D校验前3,107,606,528 / 20,172,136,448 bytes，校验后3,107,074,048 / 20,172,136,448 bytes，不将空间变化归因于小日志清理。最新已查询的#1522 baseline/SDK10 job仍运行，远端未通过也未失败。


2026-11-10 Round5第十六批接续：U08-01/02当前状态与存档阅读路径复核。旧10月30日配对图仍只用于页面结构，横向视口裁切不能代表当前选框边缘。11月9日精确源码选框捕获显示概览时间和存档行右侧徽标/备注省略文本落在圆角轮廓内；保留原横向滚动、列虚拟化。当前定向跨概览/存档/任务表/共享行模板11/11、0失败/0 skip，精确共同SHA e570f7b7 #1500双SDK全workflow成功。概览只保留当前状态和下一步，不恢复“今日工作台”；存档命令及恢复前置不变，没有真实恢复。真实宿主、UIA、IME、实体输入及DPI待验；本批无源码变更。CI #1523/#1522/#1521双job运行，#1520/#1519运行；#1518 baseline运行、SDK10成功，#1515双job成功。继续U08-03/04。

本批文档门禁：Source Validation exit0；6份Markdown共1,027条本地链接缺失/越界均0；git diff --check exit0。只生成并精确清理仓库.tmp/r5-u08-01-02-doc-check-20261110内3个本批日志共1,278 bytes，确认仓库.tmp边界及无重解析点。C/D校验前3,101,450,240 / 20,170,543,104 bytes，校验后3,100,766,208 / 20,170,543,104 bytes，不将空间变化归因于日志清理。


2026-11-10 Round5第十七批接续：U08-03/04任务行稳定与媒体占位回归复核。任务状态替换行高、阶段/进度、长名UIA和滚动锚点，以及媒体缺图/录像/缺失/损坏占位、资源恢复、2,000项虚拟列表和三档逻辑缩放现有精确行为组15/15。浅深主题历史媒体图文字可读；旧任务图只作历史，当前U09-05选框复测确认右侧详情省略完整在框内且滚动条保留。当前共同e570f7b7 #1500双SDK完整workflow成功且src/tests/scripts无差异；本批无源码/资源改动不重跑build/test/render。未执行媒体删除或原图预解码。真实Playnite/UIA/实体输入/物理DPI待验。CI #1520-1524双job运行，#1518/#1519 baseline运行而SDK10成功；required-checks远端待验。继续U08-05/06。

本批文档门禁：Source Validation exit0；6份Markdown 1,030条本地链接缺失/越界均0；git diff --check exit0。仅生成并按仓库.tmp边界核验后精确删除3个校验日志共1,300 bytes，路径无重解析点。C/D校验前3,100,958,720 / 20,168,994,816 bytes，校验后3,100,295,168 / 20,169,060,352 bytes；不将空间变化归因于临时日志。


2026-11-10 Round5第十八批接续：U08-05/06工具启动状态与维护诊断复核。工具来源/可用性/手动自动分类保留，启动中显示局部Busy+UIA状态并在成功/失败/取消清除；不可追踪时禁用关闭开关和原因说明保持。维护摘要、渐进Inspector、复制完整摘要命令与1160×520 DIP滚达摘要/操作区通过现有行为测试。SDK8定向5/5；历史双主题目标页8/8 OK，全矩阵其它既有PROBLEM照实保留。共同源码e570f7b7的#1500双SDK全workflow成功；真实工具启动/维护写入未执行，Playnite/UIA/实体输入/DPI待验，本批不改源码。CI #1525在编译测试，#1522-24双job运行；#1518-21基线job运行、SDK10已成功。继续U08-07/08。

本批文档门禁：Source Validation exit0，6份Markdown共1,031条本地链接缺失/越界均0，git diff --check exit0。仅生成并精确删除仓库.tmp/r5-u08-05-06-doc-check-20261110内3个校验日志共1,300 bytes，已核对仓库.tmp边界及无重解析点。C/D校验前3,092,197,376 / 20,167,602,176 bytes，校验后3,092,090,880 / 20,167,536,640 bytes；不把空间变化归因于校验目录清理。CI #1525 baseline/SDK10测试中；#1524/#1523/#1522双job运行；#1521/#1520/#1519/#1518基线仍运行、SDK10成功。


2026-11-10 Round5第十九批接续：U08-07/08通知无结果与跨页状态复核。清筛选只重置搜索/级别/时间并回焦，不标记已读、不删除；S02游戏/任务跳转保留。八页资源与业务状态复核确认Settings分类/全局校验、Notification空态清筛选、任务/媒体/通知共享筛选控件；Trainer永久折叠旧文本节点已移除。跨页16通过/0失败/1项已撤销旧架构skip不计通过；当前共同e570f7b7的#1500双SDK全workflow成功。旧U06R5-2911“今日工作台”布局截图不用于当前验收；用户选框边缘以U09-05 11月9日当前截图为准，滚动条保留。Playnite/UIA/实体输入/IME/物理DPI及真实跳转待验。CI #1526双job在编译测试、#1521-25有job运行，#1518/#1519 baseline运行而SDK10成功、#1515双job成功。继续U09-01剩余配对盘点。

本批文档门禁：Source Validation exit0，6份Markdown 1,038条本地链接缺失/越界均0，git diff --check exit0。只生成并精确删除仓库.tmp/r5-u08-07-08-doc-check-20261110内3个本批日志共1,281 bytes，已核对仓库.tmp边界且无重解析点。C/D校验前3,092,963,328 / 20,166,152,192 bytes，校验后3,092,529,152 / 20,166,152,192 bytes，不把变化归因于临时目录删除。

## Round5当前交接（2026-11-10）

- 当前目标继续完成Round5明确80项，不暂停。U09-07复核后只清理被同SHA更新构建替代的 `artifacts/gsc-b/e570f7b7`；D盘实测增加171,237,376 bytes，C盘不变。其它大目录均逐项保留：最新`e570f7b7-detached-full-20261109`、引用中的`799a4b5d`/`2169eb16`、当前与历史构建诊断、两个发行包及用户/其他任务TRX。清理证据见 [U09-07 cleanup](design/reviews/ui-polish-round5-20261027/evidence/U09-07-cleanup-20261110/cleanup.json)。
- 最新文档门禁后C盘空闲3,085,778,944 bytes，距离安装启动预检4GiB尚差1,209,188,352 bytes；D盘空闲20,335,882,240 bytes。仅在C预检满足且SDK8.0.423可用后，才继续中文完整入口；禁止清理全局SDK/NuGet缓存或其他项目文件来强行达标。
- 当前生产源码仍为 `e570f7b7e0d5019b7f57c411237de3abb55a6e89`；最近文档提交 `32be0baf` 的GitHub run #1527 两个适用job仍运行中。required-checks读取此前403，保持“远端待验”；不要把在途job写成通过。
- U09-04的离屏动效回调不代表真实呈现帧；U09-05安装身份/启动与用户黑窗归因、Playnite/物理输入/UIA/IME/DPI仍待真实环境。用户可先正常退出Playnite/Worker；不得强杀。

## Round5当前交接（2026-11-10，U09-08复算）

- 80项共80个唯一ID、0重复；状态6已满足、70代码完成待验收、3进行中、1远端待验。U00-01、U09-01已满足，纠正U09-08旧统计。当前源码/测试/脚本相对e570f7b7无变化；真实入口均核实存在。
- 95b2b4cf的run #1528整体仍运行：baseline job 129330520820进行Render QA；SDK10 job 129330521427已success并有artifact 13698653069。required-checks/ruleset仍受此前403限制；不得将单个job通过等同整轮通过。
- 当前C盘空闲3,083,395,072 bytes，低于4GiB门槛1,211,572,224 bytes；只看到SDK9.0.302。没有安全且足够的C盘项目临时输出可清理。达到空间门槛并备好SDK8.0.423后再由中文入口执行唯一一次完整安装启动链；用户正常退出Playnite/Worker后先重查进程，不强杀。
- cmd入口将PowerShell隐藏运行；安装完成后会启动Playnite。用户黑窗没有HWND/PID，不能确认是否由启动入口引起；不要宣称已解决，也不要为观测而反复重启宿主。接着完成文档校验、中文提交/push，并核对该SHA全部workflow jobs/artifacts。
- 本次状态证据：design/reviews/ui-polish-round5-20261027/evidence/U09-08-audit-20261110/progress-count.json。
- SDK与空间复核：系统级SDK列表仅有9.0.302，但仓库引导缓存`%LOCALAPPDATA%/GameSaveCenter/dotnet-sdk-8.0.423`存在且选择准确；不能据此把独立验证标为SDK阻塞。C盘当前2,908,860,416 bytes，离完整入口4GiB尚差1,386,106,880 bytes；只找到747-byte项目临时基准文件，SDK/安装/引用诊断均保留。源码`e570f7b7`尚未安装，最后安装身份仍是`e42da2a5`。证据：`design/reviews/ui-polish-round5-20261027/evidence/U09-08-audit-20261110/sdk-cache-recheck.json`。

## Round5 最新交接（2026-11-10，空间释放后的完整链）

本节取代本文件较早的“等待空间/SDK后再跑入口”描述；此前记录保留作历史。

- 用户确认释放至少1.1GB后，提交`1f97beafda1895ae1b84bc453828607157e1a29b`在中文包装器→`GameSaveCenter-Run.cmd`→`scripts/dev-install-run.ps1`链退出0。SDK8.0.423；C/D空间预检满足。发布zip与PEXT同为45,738,964 bytes、SHA-256 `018F813E8C373CCC1D3EC30E44BF7CEFF98519C12D34AC9378BCE099C773DB8C`；安装版本`0.6.73+1f97beaf`，程序集哈希见`evidence/U09-05-root-1f97beaf-20261110/root-chain-summary.json`。
- 独立`scripts/build.cmd`短输出路径完整运行exit0；与根链的测试/TRX分布、超长路径失败及清理证据见`evidence/U09-05-root-1f97beaf-20261110/README.md`和同目录JSON。绝不可把独立build、历史提交通过或skip当根链通过。
- Round5最新80项计数7已满足/71代码完成待验收/1进行中/1远端待验。U09-04继续；U09-05完整链完成，但真实Playnite画面和用户闪屏窗口仍待验；U09-06远端待验；U09-08审计已满足。
- #1528 / runId 42666242561（head `95b2b4cf`）两个适用job全部成功，job/artifact身份见`evidence/U09-08-audit-20261110/ci-run-1528.json`。本批文档检查已通过（Source Validation、6份Markdown/1,037条本地链接、JSON解析、git diff --check）；中文提交/push后，查询精确推送SHA的`windows-build.yml`适用job并读取步骤/artifact；工具按commit的查询空列表不等于无push run。required-checks/ruleset此前403，不重复同权限端点，也不宣称门禁完整。
- Playnite与Worker进程仍运行且主窗口句柄为0；不要强杀或为了观察而反复重启。Win32错误5的子进程desktop身份拒绝，无法据此证明用户桌面零闪。用户截图未带HWND/PID；U09-05保持代码完成待验收。
- 只清理本阶段超长路径失败build output，727文件/169,290,041 bytes；保留所有诊断、当前输出与包、用户及其他任务TestResults/存档/配置。未修改盘符/卷/映射。清理前后空间和路径检查见同目录`cleanup.json`。

## 2026-11-13 P1冻结候选宿主门禁

- 冻结产品源码候选仍是`52a57db9a4c8dacb1678fbf6fca4cac9b00e87e0`；已记录的GitHub run #1545基线和SDK10 job均成功。之后状态文档提交不改变产品源码身份。
- 本地中文根入口在SDK8.0.423下完成构建、测试、发布、身份校验和打包，安装阶段因扩展目录写入拒绝exit 1；候选未安装/启动。独立`scripts/build.cmd`因WPF输入桌面检查exit 1。原始失败和TRX索引保留在项目评估证据目录。
- 文件系统访问权限后来改变，但没有重跑真实用户profile。Worker启动会执行待处理隔离项恢复、过期检测快照清理及未完成整库备份续跑；云端重试服务也可能根据现有配置和队列上传。真实配置/队列状态未检查，遵守本轮不进行真实恢复、删除或云端写入的限制。
- 下一步需一次性Playnite profile与Worker数据、无真实存档和云端写权限的Windows验收环境；桌面可访问后再单独运行`scripts/build.cmd`。本轮未清理`artifacts/`、`.tmp/`、配置、TestResults或存档。见[完整宿主边界记录](design/reviews/project-assessment-2026-11-06/evidence/A07-A08-A11-20261112/README.md#2026-11-13-启动宿主安全边界复核)。

## 历史交接：2026-11-13 P1隔离候选验收（c2fcc804）

最新产品源码候选为`c2fcc80477b936bafbaf46e983c266365480fb5c`；入口/缺口/收益先由文档提交`56d3f30e17d8d5924710ed8fc62c7c31fd3c4cfd`记录。中文根入口SDK8.0.423 / Release在新`.tmp`profile完整安装并启动成功，160份TRX 2,042项：1,984通过、58未执行、0失败；包与安装程序集身份对应该SHA。Playnite进入首次配置且进程使用隔离profile；没有观察到Worker进程，插件运行态仍未验。

独立`scripts/build.cmd`同一SHA编译成功但exit 1：WPF隔离41/157类后，输入桌面探针拒绝检查桌面；1,351项中1,333通过、18未执行、0测试失败。不要跳过探针或计未运行类为通过。精确原始证据和包/CI身份见`docs/design/reviews/project-assessment-2026-11-06/evidence/P1-host-c2fcc804-20261113/README.md`。GitHub run #1551基线和SDK10 jobs均通过；required-checks/ruleset名单仍HTTP403未验证。

本轮没有读取真实配置/数据库/存档，也没有恢复、删除或云端写入。临时profile保留；本轮构建/测试输出的递归`Remove-Item`清理请求被执行策略拒绝且未执行，详情见同目录`cleanup.json`。下一步只在输入桌面可读取时复验`scripts/build.cmd`；如需运行插件，再完成空白profile首次配置但不接入游戏库/账号。不要重启真实profile。
# 历史交接：Round 6 C05进度列裁切修复（2026-11-16）

## 2026-12-11 舒适度目标接续：Task20

Task20 已完成当前源适用性复核，登记“已有证据满足”。滚动行为代码未变，当前源根TRX三组滚动测试12/12，fe29 的私有桌面矩阵和窄窗 Playnite 日期/Inspector 实机证据仍适用；唯一摘要见 Task20 README。此批只改文档，精确产品 SHA 17324 与 Windows #1890 门禁复用 Task18 的同SHA记录。

继续处理清单中其余独立 UI、输入、性能与稳定性任务；优先能用当前数据前后比较的视觉改进，性能仍先测量再决定。Task1–3 当前隔离宿主的 CEF/黑帧边界仍按唯一 Task1–3 README 记录，不能触碰真实库。Task13 冻结验收留到最后执行。

## 2026-12-11 舒适度目标接续：Task22 当前源复核

Task22 的业务宿主证据来自隔离合成库 SHA 87da：通知当前游戏7条批量已读、同名/全局范围保留，以及3项画廊删中间/末项后的键盘续接；4a9到当前产品SHA17324命令、VM和行为测试无差异，当前根TRX三组40/40。业务子场景“已有证据满足”，浅色/窄窗/减少动效当前源宿主与UIA/读屏客户端仍缺，整体“待验及原因”。详情/哈希/门禁沿用 Task22唯一 README 与 Task18同SHA门禁报告。

继续其他可独立完成的视觉、输入、性能和稳定性项；Task13冻结验收留到最后。
