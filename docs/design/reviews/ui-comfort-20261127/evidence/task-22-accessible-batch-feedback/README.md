# 任务 22：批量结果范围与画廊移除焦点

## 场景与结论

计划场景是“当前游戏的可见通知已读”及“画廊移除后的位置播报”：同名游戏与筛除项保持原状态；一次操作只播报一次结果；读屏焦点可继续处理下一项；后台数量变化不持续打断阅读。

本批在 `9be88cf3dc1e083b9a9d9c1272afaadaca6fcad3` 代码基线上实现了两项反馈。批量已读捕获当时可见通知和游戏范围，只把该快照中未读记录的稳定 ID 交给既有命令；成功后经既有页面 Toast 一次性播报范围、变更条数及筛除项未变。画廊移除前记录焦点是否位于被移除卡片；若在其中，优先移至同位置的下一项（末项则前一项），全部移空时回到顺序编辑器标题；焦点目标使用按钮已有的当前位置 UI Automation 名称。实现沿用现有 Demo 对齐的 `FeedbackToast`、现有命令和滚动容器，没有增加常驻 Live Region，也没有把后台计数变化接到 Toast。

## 现有覆盖与缺口

- 既有 `NotificationInboxReadActionsTests.MarkVisibleCurrentGameSnapshotExcludesSameNameGameAndGlobalRecords` 按稳定游戏 ID 证明同名游戏与全局记录不在当前游戏快照中；`MarkVisibleUsesOnlyUnreadItemsInTheProvidedFilteredSet` 证明已读、重复和不可见记录不会重复提交。
- 既有画廊行为覆盖当前位置名称、键盘移动焦点和图像导出。本批补上移除后的焦点接续：下一项与最后一项两种路径。
- 本批尚无可见 Playnite 的屏幕阅读器/UIA 客户端事件复核；自动化 WPF 焦点和名称不等同于真实读屏体验。实际宿主需补验当前游戏批量已读 Toast 的单次 UIA 播报、同名与全局状态保持，并确认无后台计数播报。

## 自动化证据

| 阶段 | 定向类 | 结果 | TRX SHA-256 |
| --- | --- | --- | --- |
| 基线 | `NotificationInboxReadActionsTests`、`ProgressRecapOrderBehaviorTests` | 19 通过、0 失败、0 跳过 | `72AE18537A51C9559644FD278BF0CAE27771BE147398D83F3BE0310130165DC5` |
| 候选 | 同上；Light/Dark、760×640、键盘焦点、动效关闭 | 24 通过、0 失败、0 跳过 | `90DC79BC91A1902D425982D6797CFC7164A8AEFCA0D8F2DF9A396B7B7D0CD88B` |

候选进程退出码为 0，TRX 位于 [`tests/candidate-focused.trx`](tests/candidate-focused.trx)，自动化使用独立 Windows desktop `GscTask22Retry03_9be88cf3`，输入桌面前后均为 `Default`。定向用例验证批量反馈包含当前范围和变更条数、空操作说明、移除中间项后聚焦新第 2 项、移除最后项后聚焦编辑器标题；同名游戏快照测试继续通过。自动化不是可见 Playnite 实机证据。

静态检查：`scripts/validate-source.py .` exit 0；仓库 WPF 检查针对 `src/GameSaveCenter.Playnite` 扫描 27 个 XAML，0 errors、25 warnings、164 info，exit 0。该批没有 XAML 文件改动；警告为仓库现存页面/主题布局提示。

两次编译失败的原始输出已保留在 [`diagnostics/`](diagnostics/)：第一次使用了 `ItemsControl.ScrollIntoView`（该类型没有此 API），修为现有虚拟化容器子项的 `BringIntoView`；第二次测试漏引入 `UiNotificationKind` 所在命名空间，已添加 using。修正后候选编译并通过 24 项，不存在跳过测试或降低断言。

## 实际宿主与门禁状态

真实隔离 Playnite 当前仍有 PID `7988`、标题 `Startup Error`。既有任务 8 attempt 2 记录该 PID 使用 profile `.tmp/comfort-task8-visible-f95c3fbb-profile` 和私有管道 `GameSaveCenter.Worker.Audit.Comfort.Perf.9095321f62c64008a2d46a1635b68c1f`；该诊断归档在 `artifacts/comfort-task8-perf-f95c3fbb/diagnostics/visible-launch-failure-01/retry-02.json`。CUA 当前窗口枚举未暴露 Playnite。经进程窗口请求关闭后，PID 仍在运行，未强制终止。隔离根入口会拒绝已有 Playnite/Worker，因此本批尚未运行根目录一键入口，也尚无本批最终 SHA 的隔离安装、Worker IPC 主页或 GitHub Actions 双 SDK 结果。

需在该隔离进程正常退出后，在最终产品 SHA 运行 `GameSaveCenter-一键构建安装运行.cmd`，核对 `GameSaveCenter-Run.cmd`、完整构建/测试/发布/ZIP/PEXT/安装与六程序集身份、隔离 Playnite/Worker 私有管道，再完成实际宿主操作与同 SHA 的基线 SDK/SDK 10 workflow。当前任务状态为 **待验及原因**；自动化通过不替代这些宿主和交付门禁。

