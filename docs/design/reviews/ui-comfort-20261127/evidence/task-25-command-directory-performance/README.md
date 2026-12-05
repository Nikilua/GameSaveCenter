# 任务 25：命令目录性能基线

状态：待验及原因。

## 场景与已有覆盖

对照清单第 25 项：固定同一机器与游戏库，在当前游戏切换后分别测命令目录冷/热打开、输入和首个可选结果；验证同名游戏、禁用命令与绑定上下文。生产目录是在 Shell 内打开的 overlay，本地过滤，不访问 Worker。现有自动化覆盖搜索别名、200 项过滤、结果虚拟化、动态可用性与无可用原因、命令路由、上下文预览和键盘行为；当前 checkout 的全部 CommandDirectory 系列为 68/68。

## 本次有效自动化

- 源 checkout：a5982e536b5d906c10bb56a346c3231784bbac43；SDK 8.0.423、Release、net472、VSTest 17.11.1。
- 定向筛选：FullyQualifiedName~GameSaveCenter.Playnite.Tests.CommandDirectory；退出码 0，68 通过、0 失败、0 未执行。
- 200 项别名过滤单样本 0.133 ms，结果 200 项。此前同 SHA 的 6 项搜索子集单样本为 1.199 ms；这是两次单样本而非稳定分布，不能推导端到端收益。
- 有效 TRX、console、测试程序集和 Playnite 程序集 SHA-256 见 results/test-summary.json；复核 DLL 源码身份后才计入 68 项有效结果；6 项搜索子集的 TRX 与 console 也保留在 tests/ 和 logs/。

## 原始调用诊断

首轮全目录调用使用了 --no-build，但未传隔离 GscBuildOutputRoot，VSTest 从仓库默认 tests/bin 装载旧程序集。测试保护检测到程序集 commit 2c13914e980ffe19b059d86b82f00c7eb290f07a 与 checkout HEAD 不同，表现为 67 通过、1 失败。原始日志/TRX 保存在 diagnostics/default-bin-wrong-checkout/。随后显式指定本轮隔离 build 根重新构建和运行，当前 SHA 的全部 68 项通过。该失败是旧程序集身份错配，未隐藏为通过，也不是产品断言失败。

## 宿主证据与结论

基线运行时 CUA 没有枚举到 Playnite 窗口。系统中的 PID 7988 与稍早任务 8 的隔离宿主 Startup Error 记录相同；当时无法读取命令行或确认 user-data profile，因此没有操作该进程。

当时没有离屏截图或 Render QA，也没有实际 Playnite 延迟、主题/窄窗/键盘或私有管道证据。0.133 ms 的单次过滤样本不足以说明端到端开销，因此未据此优化。基线无产品代码改动。

## 清理

本批独立输出根 .tmp/comfort-task25-baseline-a5982e53 经核对位于仓库 .tmp 内，清理前 393 个文件、逻辑 57,502,126 B；路径链及内容无重解析点、Git 跟踪文件、嵌套 .git 或 worktree 根，dotnet/testhost 均未占用。已用 PowerShell Remove-Item -LiteralPath 按目标绝对路径删除并确认消失。C 盘余量 4,701,843,456→4,701,843,456 B（0）；D 盘 11,348,557,824→11,406,946,304 B（+58,388,480 B）。逻辑删除量与卷余量变化分开记录。有效 TRX、console 和旧程序集身份错配的原始日志/TRX已复制到本证据目录；没有删除 artifacts、当前宿主进程或其他任务产物。

## 2026-12-01 当前候选复核与可见宿主观察

- 在文档候选 SHA 7b94c3c80e0b44ed9d764f619dfd84909d8431cf 上重新构建并运行同一筛选：SDK 8.0.423、Release、net472、VSTest 17.11.1，68 通过、0 失败、0 未执行，退出码 0，总用时 34.5412 s。命令目录相关生产文件和七个定向测试文件从原测试 SHA a5982e536b5d906c10bb56a346c3231784bbac43 到产品候选 7930abb329b0c756d8af7ebc74d568803de16444 无差异；当前回归也绑定 7b94c3c80e0b44ed9d764f619dfd84909d8431cf。TRX SHA-256 为 68EC4F07B8CCE36597020A25B96D472A89D01EEC0A9FDDA1BC6BECB5384FB8FD，测试与 Playnite 程序集 SHA-256 及 200 项搜索读数见 results/test-summary.json。
- 200 项别名过滤本次仍是单次 0.150 ms（匹配 200 项）；旧样本为 0.133 ms 与 1.199 ms，样本数和热身过程不足以比较性能分布或端到端响应，不能据此改代码。
- 手工 Computer Use 实机观察：唯一可操作窗口标题 Playnite，插件显示 0.6.73，深色 1360×900 首页显示 Worker 正常、0 游戏和 0 任务。页眉搜索按钮打开命令目录，空查询显示 8 条；首条“打开首页”可用，绑定当前游戏的存档/修改器/媒体命令因未选游戏显示“暂不可用”。第二次使用 API 文档支持的 Control+Shift+p 打开搜索，输入框获焦；Escape 关闭并返回首页。
- 宿主图在 artifacts/comfort-task25-host-7b94c3c8/ 下，包含鼠标打开、快捷键打开和返回后的窗口截图及 manifest.json。此为实际窗口手工观察，不是离屏渲染或自动化截图。CUA UIA 树只有 EmptyWindowAutomationPeer/短暂 Tooltip，不能检查列表控件焦点；窗口 ID 无法映射到进程 PID/profile，故不声称该窗口对应根入口的隔离安装身份。
- 空 profile 无法覆盖同名游戏、游戏切换、游戏绑定命令、输入后的首个可选结果时刻，且未测冷/热开页和键入时延；实际宿主只覆盖深色宽窗，无浅色/窄窗。没有端到端收益证据或可比较基线，不做性能优化，任务仍为“待验及原因”。没有产品代码变更；沿用产品 SHA 7930abb329b0c756d8af7ebc74d568803de16444 的根入口及双 SDK CI 成功结果，不为纯证据更新重复构建或触发 CI。

## 2026-12-05 局部过滤收益结论

本次复核的产品候选 `31e4b7d7bb002bf0d07af1d604424c298cb8226e` 未改命令目录实现；与产品 SHA `7930abb329b0c756d8af7ebc74d568803de16444` 相比，命令目录生产文件及相关定向测试文件无差异。沿用同一生产 WPF 目录的既有 200 条合成项对照：36 次首次/后续打开和输入均找到唯一可执行的 `sample.199`；首次打开 373–420 ms、首次输入 250–277 ms，热态打开中位 34–56 ms、输入中位 13–15 ms。测量含 Dispatcher 和布局。

局部搜索的 200 项单样本约 0.15 ms；另一同实现热态 1000 次 P95 0.0632 ms。这组数据不足以证明优化过滤器会缩短用户等待，故局部过滤记“实测收益不足”，未改算法。真实 Playnite 冷/热打开、真实输入时延和同名游戏上下文仍待核；Task25 总体“待验及原因”。本轮是文档测量复核，无产品构建、安装或根入口运行。

## 2026-12-05 候选扩展宿主启动未完成

为复核清单第 25 项的“当前游戏变化后打开命令目录、测冷/热打开与输入、核对同名游戏”场景，创建隔离 profile `.tmp/comfort-task25-host-48dac360/profile`（ProfileId `8e94792a-fa5b-46eb-b83e-31bb11ecfd6f`），从已有标记隔离的 synthetic Playnite library 复制合成游戏库，并把候选 SHA `ebe05f94` 的 package stage 放入 profile Extensions。`launch-identity.json` 记录首次进程参数和扩展 DLL SHA-256 `0C6BF8F166BBAD4B4C24313F864733D66AB014BDB6A06909A5CD6954874FB8C3`；此为手工准备的隔离扩展目录，不代表一键安装身份。

第一次沙箱启动在 Chromium crashpad/Mojo 报 `Access denied` 后自退。之后 CUA 显示 Playnite 安全模式提示；选择安全启动后，深色 1360×900 主机能显示 `GSC Audit Synthetic 001` 至至少 `032`。安全模式禁用了全部第三方扩展，GameSaveCenter 页面、命令目录、Worker 和私有 pipe 都没有加载，故没有命令查询或真实输入计时。后续 PID 23716 的命令行核实为本 profile 的 Playnite `--shutdown`，但 CUA `list_apps/list_windows` 不返回其窗口，正常 `--shutdown` 与主窗口关闭请求均未结束它；未强杀。旧 Worker PID 28200 仍属于 Task23 profile。

本尝试无产品代码变化，Task25 继续“待验及原因”；既有 WPF 自动化和过滤微基准不替代候选扩展的可见宿主证据。隔离目录共 431 文件、逻辑 120,854,039 B；路径内无 reparse point、Git 跟踪文件或嵌套 `.git`，因 PID 23716 仍引用该 profile 而保留，逻辑删除 0 B。此批次磁盘余量：C 盘 6,672,949,248→6,672,039,936 B（−909,312）；D 盘 15,141,822,464→15,019,732,992 B（−122,089,472）。无本批失效 artifacts 可删；临时 profile 与启动诊断保留供后续收尾。
## 2026-12-06 当前集成 SHA 复核

**场景、代码与已有性能数据。** 清单 Task25 要求游戏切换后打开命令目录、输入查询并尽快看到首个可执行结果，同时验证同名游戏和禁用项。历史对照中 200 项别名过滤约 0.15 ms，另一同实现 1,000 次热态 P95 为 0.0632 ms；多轮打开/输入总时间主要在 Dispatcher 与布局，尚无证据表明过滤算法是玩家等待主因。因此局部过滤登记“实测收益不足”，本轮不改算法。`CommandDirectory*` 生产与测试文件从产品 SHA `7930abb329b0c756d8af7ebc74d568803de16444` 到当前 a56 无差异。

**当前 SHA 自动化与门禁。** 产品 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的根 TRX 中，命令目录行为、键盘、注册路由、结果布局和复核五组分别 5/5、7/7、39/39、1/1、4/4，合计 56/56 通过、0 失败、0 跳过。根入口实际调用 `GameSaveCenter-Run.cmd` 并 exit 0；全量 TRX 2,170 项（2,112/0/58），安装、发布、ZIP/PEXT 与六程序集身份匹配。Windows workflow [#1762](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321) 基线 job [145807264720](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264720) 与 SDK 10 job [145807264886](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264886) 均 completed/success。

**实际宿主缺口与状态。** 旧可见宿主曾显示空查询 8 项、“存档”2 项并返回原页，但不含同名游戏上下文；另一次候选宿主进入 Playnite 安全模式，GameSaveCenter 未加载。今天 CUA 对隔离 Playnite 的截图仍错配为 Windows 设置页，没有进行命令目录输入、冷/热计时或命令执行。整体 Task25 保持“待验及原因”；同名游戏选择、禁用命令、冷/热打开/输入时延及首个可执行结果仍需带扩展的可见宿主验证。性能子结论与宿主证据继续统一收敛于本 README。
