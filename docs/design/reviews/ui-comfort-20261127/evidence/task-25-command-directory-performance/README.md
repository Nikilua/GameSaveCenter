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

CUA 当前没有枚举到 Playnite 窗口。系统仍有 Playnite.DesktopApp PID 7988；该 PID 与稍早任务 8 的隔离宿主 Startup Error 记录相同，但本会话权限不能读取它的命令行，不能确认其 user-data profile。为避免碰真实库、打断其他运行或启动第二个实例，本批没有操作该进程，也没有运行隔离安装/启动脚本。

本批自动化包含 WPF 行为测试，但没有离屏截图或 Render QA；没有实际 Playnite 的窗口图、冷/热延迟、主题/窄窗/物理键盘或 Worker 私有管道证据。0.133 ms 的纯过滤样本不足以说明打开、布局、焦点及首项可用的端到端开销，也不足以支持代码优化。因此保持待验及原因，无产品代码改动；按纯文档/证据批次处理，不运行根目录一键安装入口。待 PID 7988 可安全退出且隔离窗口可见后，再测同一合成 profile 的冷/热打开和游戏切换。

## 清理

本批独立输出根 .tmp/comfort-task25-baseline-a5982e53 经核对位于仓库 .tmp 内，清理前 393 个文件、逻辑 57,502,126 B；路径链及内容无重解析点、Git 跟踪文件、嵌套 .git 或 worktree 根，dotnet/testhost 均未占用。已用 PowerShell Remove-Item -LiteralPath 按目标绝对路径删除并确认消失。C 盘余量 4,701,843,456→4,701,843,456 B（0）；D 盘 11,348,557,824→11,406,946,304 B（+58,388,480 B）。逻辑删除量与卷余量变化分开记录。有效 TRX、console 和旧程序集身份错配的原始日志/TRX已复制到本证据目录；没有删除 artifacts、当前宿主进程或其他任务产物。
