# Task 15：760×640 回顾顺序宿主复核

## 场景与结论

目标场景是 760×640 窄窗中找到回顾顺序第 8 项、移到第 7 项、移除该项并重新预览。现有固定卡片布局在 746×603 DIP 内容区把九项排成三列三行，第 8 项可见；纵向紧凑列表会把当前场景变成额外的条目滚动，前后测量没有证明收益，故紧凑列表方案登记为“实测收益不足”，本轮没有改 UI 实现。

自动化复核通过，但真实宿主中的换位、移除和重预览没有完成。因此 Task 15 整体继续登记为“待验及原因”，不可用自动化或首页截图替代这三个实际操作。

## 自动化回归

- 仓库提交：afb8c0fc6b3ad624ae0f90e081f89c329278b948。
- SDK：8.0.423；Release；使用单 MSBuild 节点并禁用持久构建服务器。
- 定向组：ProgressRecapOrderBehaviorTests。
- TRX 计数：20 total，20 passed，0 failed，0 skipped，0 not executed。
- 控制台摘要：tests/console.log；完整 TRX：tests/ProgressRecapOrderBehaviorTests.trx。
- 两份文件均为本轮回归输出的归档副本；原始 .tmp 输出随后按仓库规则清理。

同 SHA 前已有 Light/Dark 窄窗布局用例 2/2。目标视图、控件、资源与回顾顺序 ViewModel 从 f54d67e6 到本轮测试提交没有变化；实际安装包版本为 0.6.73+f54d67e6cdc053e2a947ce20407fee2da5de1137。

## 隔离宿主证据与边界

隔离 profile 位于 .tmp/comfort-task15-host-recheck-20261203，ProfileId 为 ba3446b5-1d02-467f-b102-1c224fdf40b8。安装扩展、Worker 可执行文件、Ludusavi、媒体和存档夹具均指向此 profile 内路径；数据库完整性为 ok。未使用默认 Playnite 库。已归档的 host/dashboard-isolated.png 是路径修正后的有效宿主首页：760×640 DIP、144% DPI（1140×960 像素），显示合成游戏和 Worker 正常、Ludusavi 可用。它没有显示回顾顺序操作，不构成目标场景的前后图。

2026-12-04 再次以 D:/software/Playnite/Playnite.DesktopApp.exe 启动该 profile，参数为 --startdesktop --hidesplashscreen --userdatadir 加上带引号的 profile 绝对路径。首次配置已在 profile 配置中标记完成；这次没有要求用户点击安装向导。启动进程 PID 21284 属于该 Playnite 路径、会话 1，进程响应但主窗口标题为 Startup Error。CUA 的 Playnite 窗口列表为空；桌面可见窗口列表只有 ChatGPT 和 Bettbox。发出任何游戏、存档或顺序操作前，截图调用两次返回 -32602 unknown or expired node_repl continuation，第二次是在重置并重新初始化 node_repl 后。未使用猜测的 HWND、坐标或旧句柄，也没有向其他窗口输入。

对同一隔离 profile 的官方 --shutdown --userdatadir helper PID 11168 退出码为 0，但 Playnite PID 21284 随后仍存在且没有 Worker 进程。没有强制终止。保留 profile 及其原始日志，避免破坏仍可诊断的启动现场；当前宿主不能判定为通过。

## 清理记录

归档后仅清理本轮 .tmp/comfort-task15-tests-afb8c0fc-20261204，删除前确认目标在仓库 .tmp 内、路径链与内容均无重解析点、无嵌套 Git、无跟踪文件、无运行测试进程、无文档引用；Git 工作树根规范化后与仓库根一致。逻辑删除 33,204 B（console.log 与 TRX）；目录已消失。D 盘可用空间从 16,239,497,216 B 变为 16,239,534,080 B（+36,864 B），C 盘保持 6,818,570,240 B。保留 Task15 隔离 Playnite profile（988 个文件、308,188,406 B），因为 PID 21284 仍在运行且 profile 日志是当前启动诊断；未删除或覆盖该 profile。

本批只更新文档和归档证据，没有产品源码、资源、测试或脚本改动，故不重跑根目录一键构建入口，也不为纯文档提交新增 CI 结论。原始宿主输入缺口仍待 CUA 可见目标窗口后重试。
