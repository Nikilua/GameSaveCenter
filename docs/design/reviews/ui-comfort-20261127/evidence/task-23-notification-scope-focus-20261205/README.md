# Task 23：通知游戏范围下拉框关闭后恢复键盘焦点

## 场景、既有覆盖与缺口

清单第 23 项要求在窄窗和窗口边缘打开历史日期、通知筛选、命令目录弹层，关闭后焦点返回，并检查另一物理 DPI 屏。此前隔离 WPF 定向组 43/43 覆盖 620/860/1040 DIP、深浅色和 100%/200% 字体缩放。同 SHA \`f54d67e6cdc053e2a947ce20407fee2da5de1137\` 的可见宿主已验证历史日期及命令目录弹层完整可达、Esc 后触发按钮获得焦点；通知页的“全部游戏/当前游戏”筛选可以展开，但关闭后焦点曾留在窗口，Space 未能再次打开。上述真实宿主和单屏环境记录见[任务 23 工作日志](../../../../../ai/WORKLOG.md#2026-12-03-舒适度任务-23-窄窗弹层实机复核)。

## 本批实施

通知游戏范围 ComboBox 增加 \`PreviewKeyDown\` 处理。仅当下拉框打开且收到 Esc 时，在 WPF 完成正常关闭后，将焦点还给仍已加载、可见、启用且已关闭下拉框的控件。没有设置 \`Handled\`；筛选 Binding、游戏 ID 匹配、真实命令、选中状态、游戏选框、滚动系统及恢复保护均未改。没有视觉布局变更，因此本批不制作伪装成宿主画面的前后截图。

## 自动化对照

| 证据 | 结果 | SHA-256 / 限制 |
| --- | --- | --- |
| 旧焦点回归 \`tests/focus-before.trx\` | 1/1 失败：预期 ComboBox，实际焦点为 Window | \`3D7620435F55C57C815E8E44BD494599F7CD91A242FE21B14F3CC9019A8915E0\` |
| 中间 key-route 检查 \`tests/focus-after-key-route.trx\` | 2/2 通过 | \`967162EC29A6685513663906F32587E0713DC704CAB9200CEBFEE8445C516462\` |
| 通知视图旧候选 \`tests/notification-class-final.trx\` | 11/11 通过 | \`A81EEE301BC71F570E1A0BA2580A51FC733983FFFD7CD05EDFA581E18381E6BE\` |
| 本次前提交候选 \`tests/notification-inbox-precommit-smoke.trx\` | SDK 8.0.423 / Release，11/11 通过、0 失败、0 跳过 | \`C2530E3CFBC7ED47CB9D7B7B29679020D1F0F950CAB212B34747872557B7A25A\`；程序集标识仍为父提交 \`f76b3e232e980140257634fd819cc5c654b330e2\`，不是最终候选身份 |

新增用例在 760×640 WPF 测试窗口中分别使用 Light 与 Dark 主题并关闭动效；它发送合成 Esc 路由事件，模拟宿主将焦点留在窗口后，验证调度的焦点恢复。该测试是自动化证据，不是实体键盘或真实 Playnite 输入证据。提交后仍须在最终产品 SHA 重跑定向组并更新本节。

## 实际宿主、双屏与门禁

本轮 Computer Use 快速枚举到 3 个窗口，没有 Playnite；Playnite app 返回 \`isRunning=false\`。只读进程核对发现旧隔离实例 PID \`21284\`，路径 \`D:\\software\\Playnite\\Playnite.DesktopApp.exe\`，标题 \`Startup Error\`，响应且有主窗口句柄，但 CUA 没有返回它。没有猜句柄、强杀进程、启动默认 profile 或操作真实库。故本候选尚无实际键盘、带数据主页或私有 Worker 管道证据。

已有屏幕清点只有 \`DISPLAY1\` 2560×1440，当前无法验证另一块物理 DPI 屏；布局及字体缩放不替代此场景。最终 SHA 的根入口和 GitHub 双 SDK workflow 尚待本批完成。Task 23 总状态继续为“待验及原因”，仅本次自动化候选对照显示焦点恢复回归通过。
