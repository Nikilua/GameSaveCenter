# Task29 PNG 空间不足重试复核

## 场景与既有覆盖

清单第 29 项要求：向用户选择的 PNG 目录写入时遇到磁盘空间不足，旧目标文件保持完整，临时文件清理，选图与编排顺序不变；释放空间后可以对同一目标重试并成功。产品已实现临时文件替换保护、保留旧 PNG 和可重试反馈；旧集成 SHA `7930abb3` 的 Task29 定向回归为 44/44。

## 最终候选自动化证据

产品 SHA `ebe05f94e2d51ebcd6497365a072fb25ad5fc1a1` 的根目录一键入口测试阶段运行了 `R11HistoryTimeNavigationBehaviorTests`。SDK 8.0.423，TRX `R11HistoryTimeNavigationBehaviorTests-ebe05f94-sdk8.trx`：33/33 通过、0 失败、0 跳过；`DiskFullAfterPartialRecapWritePreservesTheTargetAndCanRetryTheSamePreview` 为 Passed。TRX SHA-256：`9C50835E63D1DEAFF614CCE2CDA255F5C3E2CCA70E9ED3A7DE1E8B9E908549BF`。这份原始 TRX 从根诊断目录复制，源路径为 `artifacts/build-diagnostics/20261204T220131140Z-37e01b98/tests/wpf.R11HistoryTimeNavigationBehaviorTests/wpf.R11HistoryTimeNavigationBehaviorTests.trx`。

同一根入口的整体汇总为 2,169 项、2,099 通过、0 失败、70 跳过；161 份 TRX 计数无差异。Release 构建、发布、ZIP/PEXT 打包及六程序集构建身份匹配该 SHA。入口确实调用 `GameSaveCenter-Run.cmd`，但隔离 profile 环境变量漏传，安装阶段写默认 `%APPDATA%\Playnite\Extensions` 被 Access Denied 拒绝，最终入口 exit 1；没有隔离安装身份、Playnite 启动或 Worker 私有 pipe 结果。原始入口诊断与安装边界见[Task23 最终候选根入口记录](../task-23-notification-scope-focus-20261205/README.md)。

Windows workflow run [#1745](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882) 对同一产品 SHA 已到终态：基线 SDK job [145362445344](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882/job/145362445344) 与 SDK 10.0.401 job [145362444623](https://github.com/Nikilua/GameSaveCenter/actions/runs/47424819882/job/145362444623) 均 completed/success。CI 不能替代本机入口 exit 0 和可见宿主证据。

## 本轮本地重跑诊断

尝试在 SDK 8.0.423 缺失的本机环境用 SDK 9.0.302 对当前代码单独重跑该测试类。首次 `dotnet test --artifacts-path ...` 在“正在确定要还原的项目”后退出 1，没有生成 TRX；第二次 `--no-restore` 重试也没有生成 TRX，并出现 50 个同一父进程的 SDK9 MSBuild `/nodemode:1 /nodeReuse:false` 子节点。已保存[原始运行诊断](diagnostics/sdk9-restore-stall-output.txt)，核对 PID/命令行/SDK 后结束这 50 个本次测试节点；没有修改代码、降低断言或把本地失败计作通过。最终候选的 33/33 通过证据来自上面的同 SHA 根入口，而非这两次本地尝试。

## 宿主缺口与判定

没有在可见 Playnite 中展示保存 PNG 对话框、空间不足提示、旧文件字节校验及同路径重试；也没有验证真实磁盘耗尽。自动化测试不冒充这些操作。Task29 保持“待验及原因”，在同 SHA 隔离根入口成功安装并完成可见重试前不算交付完成。本轮无产品源码变化。

## 本批临时产物清理

删除前核对 `.tmp/comfort-task29-current-18a2ac31` 的仓库内绝对路径、文件来源、Git 跟踪、reparse、嵌套工作树和进程引用；只使用 `Remove-Item -LiteralPath ... -Recurse -Force` 删除本轮 SDK9 重跑目录，删除后确认路径不存在。逻辑删除 3 文件、2,981 B；C 盘余量 6,643,826,688→6,643,826,688 B（0），D 盘 15,018,242,048→15,018,246,144 B（+4,096）。无本批失效 artifacts。Task23 与 Task25 隔离 profile/Worker 未触碰：仍有进程引用，保留用于当前运行/诊断追溯。
