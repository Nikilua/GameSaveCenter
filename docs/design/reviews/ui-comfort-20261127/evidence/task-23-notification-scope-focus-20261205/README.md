# Task 23：通知游戏范围筛选的 Esc 焦点与 Space 重开

## 场景、既有覆盖与缺口

清单第 23 项要求在窄窗和窗口边缘打开历史日期、通知筛选、命令目录弹层，关闭后焦点返回，并检查另一物理 DPI 屏。此前隔离 WPF 定向组 43/43 覆盖 620/860/1040 DIP、深浅色和 100%/200% 字体缩放。同 SHA `f54d67e6cdc053e2a947ce20407fee2da5de1137` 的可见宿主验证历史日期及命令目录弹层完整可达，Esc 后触发按钮获得焦点；通知页“全部游戏/当前游戏”筛选可展开，但关闭后焦点曾留在 Window，Space 无法再次打开。日期与命令目录场景和旧宿主边界见[Task 23 工作日志](../../../../../ai/WORKLOG.md#2026-12-03-舒适度任务-23-窄窗弹层实机复核)。

此前在 `31e4b7d7` 安装版上已完成 Esc 后焦点恢复候选；本次在同一隔离 Playnite profile 的 `0.6.73+521e3b4e` 宿主中重查发现：Esc 后 F4 能重开，证明焦点已回到 ComboBox，但 Space 仍不展开。真实操作前后截图在 `host/`。因此补齐关闭态 Space 展开行为，不能把 F4 结果误记成 Space 通过。

## 本批实现候选

仅通知游戏范围 ComboBox 注册能接收已处理键事件的 `PreviewKeyDown`：Esc 继续按 WPF 正常路径关闭，并在关闭后把焦点还给可用的筛选框；下拉关闭时按 Space 明确展开并标记该键已处理；下拉打开时保留原有选择行为。筛选 Binding、游戏 ID 匹配、真实命令、选中状态、游戏选框、滚动系统及恢复保护均不变。没有改变视觉布局。

新增自动化断言在 Light/Dark、760×640 和减少动效窗口中检查 Esc 后焦点返回，再按 Space 展开且不改变当前选择。离屏用例不是实体输入证据。

## 自动化与静态证据

| 证据 | 结果 | SHA-256 / 限制 |
| --- | --- | --- |
| `tests/focus-before.trx` | 1/1 失败：预期 ComboBox，实际焦点为 Window | `3D7620435F55C57C815E8E44BD494599F7CD91A242FE21B14F3CC9019A8915E0` |
| `tests/focus-after-key-route.trx` | 2/2 通过 | `967162EC29A6685513663906F32587E0713DC704CAB9200CEBFEE8445C516462` |
| `tests/notification-class-final.trx` | 11/11 通过 | `A81EEE301BC71F570E1A0BA2580A51FC733983FFFD7CD05EDFA581E18381E6BE` |
| `tests/notification-inbox-precommit-smoke.trx` | SDK 8.0.423 / Release，11/11 通过、0 失败、0 跳过 | `C2530E3CFBC7ED47CB9D7B7B29679020D1F0F950CAB212B34747872557B7A25A`；程序集仍为父提交 `f76b3e23` |
| `tests/notification-inbox-31e4b7d7.trx` | 精确产品 SHA `31e4b7d7` 通知视图组 11/11 通过、0 失败、0 跳过 | `06EE5D7C45E0563CB7730B3C5AF2E338A662BC3A346DD5D4C31A001E339E3008`；不包含本次 Space 展开补齐 |
| 本次源码结构检查 | exit 0 | JSON/XML/YAML、XAML 语义/资源、C# 分隔符及交付守卫均通过 |
| WPF 技能静态审查（仅 `src/GameSaveCenter.Playnite`） | exit 0，27 个 XAML、0 错误、26 警告、158 信息 | 警告与信息为既有源文件项；全仓扫描曾把 `.tmp` 中 Playnite 内置主题计入，故以项目范围扫描记录 |
| 本次新增行为用例 | 本机 SDK 9 定向还原未产生 TRX | 三次还原长时间无输出；观察记录保留于本机 `.tmp/comfort-task23-space-reopen/`，不计作通过。最终 SHA 必须由根入口完整测试验证 |

## 可见 Playnite 宿主基线

Playnite 使用本轮隔离 profile `.tmp/comfort-task23-root-final-31e4b7d7/profile`，HostAuditSeeder 在 Playnite 库写入 32/32 条 `GSC Audit Synthetic` 游戏。没有导入平台库、真实游戏或存档；Worker 存档和媒体目标先改为 profile 内目录。可见通知页的当前游戏为 `GSC Audit Synthetic 001`，游戏范围下拉含“全部游戏”和“当前游戏”，通知记录为空。

根入口安装报告提供唯一 Worker pipe `GameSaveCenter.Worker.Isolated.be341f7966ef438a9e7896c31a039b63`。用提升权限的只读 `dashboard.get` 实测 `WorkerHealthy=true`、版本 `0.6.73.0`、build identity `0.6.73+521e3b4eb0cbe70afa4d412690521003d4246027`。该响应的 Worker 游戏计数为 0，因此这里只证明 Playnite 可见合成库和正确 Worker 宿主，未声称 32 条已同步进 Worker 数据库。

| 实体输入顺序（暗色、2040×1350 宿主窗口） | 观察 |
| --- | --- |
| 点击游戏范围 | 下拉实际显示“全部游戏/当前游戏”，见 `host/before-open-dark-wide.png` |
| 实际 Esc | 下拉关闭，见 `host/before-esc-closed-dark-wide.png` |
| 实际 Space | 下拉仍关闭；旧候选未达到场景预期，见 `host/before-space-still-closed-dark-wide.png` |
| 实际 F4 | 下拉可重新展开；证明键盘焦点可用于标准 ComboBox 操作，见 `host/before-f4-reopened-dark-wide.png` |

此批代码候选的最终实际宿主复测、深浅主题、窄窗、减少动效、目标 SHA 根入口和双 SDK workflow 仍待完成。当前系统只有 `DISPLAY1`，没有第二块物理 DPI 屏；真实跨屏场景待硬件具备后复核。

## 继续运行前的宿主退出阻塞

2026-12-05 CUA 已重新确认当前可见画面是旧版 `0.6.73` 的隔离 Playnite 通知页。按用户此前授权正常关闭此隔离实例后，Alt+F4 关闭了可见主窗口，但进程 PID `25240` 留在后台且 `MainWindowHandle=0`；Worker PID `28200` 仍从同一 profile 下的扩展目录运行。该 PID 的启动时间与 `host-launch.json` 的 Playnite 启动记录一致，可执行文件为 `D:\software\Playnite\Playnite.DesktopApp.exe`。CUA 用旧窗口 ID 重新获取时确认窗口已不存在。

随后对该 profile 发出的 `--shutdown --userdatadir` 参数调用没有正常退出 PID 25240，反而启动了两个标题为 `Startup Error` 的辅助 Playnite 进程（PID 20384、18668）；这两个由本次操作新建的辅助进程已分别通过 `CloseMainWindow()` 正常关闭。未结束 PID 25240 或 Worker。仓库 `scripts/dev-install-run.ps1` 的隔离模式在构建前运行 `Assert-GscNoActivePlayniteProcesses`，因此该会话当前无法安全进入最终根入口。本轮不改写/绕过入口，也不把旧包当作候选验收。若旧进程自行退出或宿主能正常关闭，再对新提交 SHA 重试完整入口；否则此项保持待验并继续下一个可执行批次。

本轮没有删除 `.tmp` 或 `artifacts` 内容。宿主、profile、Worker 数据、旧包及首次启动诊断为仍需追溯/当前运行环境，其他未跟踪任务输出未触碰。根入口、最终候选 TRX、安装程序集身份、修复后真实键盘和同 SHA CI 均未完成，因此 Task 23 状态保持“待验及原因”。

## 门禁边界

已有父 SHA `521e3b4e` 的根入口 exit 0 与 workflow #1744 双 job 成功不验证本次源码改动。候选尚无最终包、候选 TRX、修复后宿主实机或候选 CI。早先 Playnite 首次配置中的 IGDB 超时和 `Plugin can be loaded only once!` 崩溃诊断保留在原 `artifacts/comfort-task23-root-final-31e4b7d7/diagnostics/`；正常重启后主页与 Worker 曾可用，不把首次启动异常隐藏为通过。只有新提交的根入口与同 SHA 基线 SDK、SDK 10 job 全部成功后，才能登记本批交付完成。
