# Task18：隔离 Playnite 日历实机观察

## 结论与状态

- 浮动日历不再占用历史列表的一整行：已有证据满足。
- 带存档日期筛选、跨月、空日期及清除：已实施并验证。
- 实际宿主键盘选择日期并关闭浮层：已实施并验证。触发器按 Enter 打开后，Shift+Tab 依次回到 12 月 1 日，Enter 筛出 100/10000；Escape 关闭 Popup，后续 Tab 到“清空范围”、Shift+Tab 回到“日历”触发器。UIA peer 为空，焦点顺序依据实际键盘操作和可见焦点框记录，不声称 UIA focused element。
- Task18 整体：待验及原因；可见宿主已覆盖鼠标/键盘日期操作、浅深主题和窄窗，未在本批显式切换减少动效设置后重做，也未等真实本地午夜。跨午夜逻辑由同 SHA 自动化覆盖。

清单场景、已有覆盖与缺口见 [UI 舒适度清单第 18 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#18-编号)。唯一生产实现仍是产品 SHA 870ee 中的 320 DIP 锚定 Popup 和共享日期控件，本批没有源码改动。

## 自动化与离屏证据

产品 SHA 870ee4766823b61d1d059f4aae14995c10a5695f 的 R11HistoryTimeNavigationBehaviorTests 为 33/33；覆盖日期选择/清除、键盘焦点、跨午夜以及深浅主题和高对比度状态。Popup 离屏高度为 320×328→320×315 DIP。以上属于自动化/离屏证据，不作为 Playnite 实际输入。

同一产品 SHA 的根目录 GameSaveCenter-一键构建安装运行.cmd 已调用 GameSaveCenter-Run.cmd 并 exit 0；TRX 2,170 项（2,112 通过、0 失败、58 跳过），发布、ZIP/PEXT、隔离安装版本和六程序集身份一致。Windows workflow [#1754](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953) 基线 job [145690619101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619101) 与 SDK 10 job [145690619312](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619312) 均 completed/success。本批只有文档与证据，没有重跑入口或 CI。

## 带数据 Playnite 宿主

Playnite 0.6.73+870ee4766823b61d1d059f4aae14995c10a5695f PID 18392 使用隔离 profile .tmp/comfort-task15-visible-host-870ee-9gallery-20261206/profile；Worker PID 27044，数据目录 worker-data，私有管道 GameSaveCenter.Worker.Isolated.Task15.cd32db0edd3a408d9bd8384923509318。合成数据为 9 项画廊和 10,139 条历史记录。窗口初始为 763×644 DIP，之后缩至 643×533 DIP。历史列表虚拟化，页面显示量不代表总量。

浅色窄窗打开 2026 年 12 月 Popup，尺寸 320×315 DIP，浮在工具栏下，没有常驻挤占历史列表一整行。选择 12 月 1 日后显示 100/10000；日期格 999+ 标记与筛选日高亮可见。选择无存档的 12 月 2 日显示 0/0；切到 11 月并选择 11 月 1 日也显示 0/0；清除范围后恢复 100/10139。深色窄窗重做 12 月 1 日筛选显示 100/10000，清除后回到 100/10139。今天蓝点、选中日期和有存档标记在宿主中可分别辨认。

## 实际宿主键盘检查及剩余缺口

重新把焦点放在“日历”触发器后按 Enter 打开，Playnite 可见焦点落在今天（12 月 6 日）。在日历内按 Shift+Tab 依次聚焦 12 月 5、4、3、2、1 日；焦点读取到 12 月 1 日含 10,000 个版本，按 Enter 后历史页显示 100/10000，日历仍开且该日期标记“正在筛选”。按 Escape 后 Popup 关闭；随后 Tab 到“清空范围”、Shift+Tab 返回“日历”触发器，页面仍为 100/10000。点击清空恢复 100/10139。此为实际宿主键盘操作；CUA 的 UIA 主树是 EmptyWindowAutomationPeer，因此不声称由 UIA 读取 focused element。最终键盘操作后的浅色全历史页截图：[calendar-keyboard-return-light-643x533.jpg](calendar-keyboard-return-light-643x533.jpg)。

方向键 Right 未移动日期格焦点；本次键盘日期访问使用 Shift+Tab/Enter。真实本地午夜没有等待，自动化 33/33 已覆盖本地日期边界。减少动效由自动化/离屏矩阵覆盖，但本批未在可见 Playnite 显式切换后重做日历；这是 Task18 仍“待验及原因”的剩余项。

## 日期格方向键候选（2026-12-06）

基线缺口来自上段的实际宿主操作：焦点在日期格时按 Right 没有移动。产品候选在 Popup 的既有 `PreviewKeyDown` 上补了方向映射：←/→ 按一日、↑/↓ 按七日移动焦点；不调用选日命令，不改变历史筛选。导航限定在当前可见月份，首尾日期的边界按键被控件接住，跨月继续使用既有上/下月按钮。Escape 关闭及原日期按钮命令不变。没有视觉资源或 XAML 改动，因此旧有 320×315 DIP 弹层浅/深/高对比度截图仍是页面视觉证据。

SDK 8.0.423 Release 定向测试在浅色 980 DIP、深色 620 DIP、高对比度深色 620 DIP 三种宿主视图中覆盖 Right/Down/Left/Up、首日左边界和方向操作不筛日期，TRX 3/3、0 失败、0 跳过：[task18-arrow-navigation-sdk8423.trx](tests/task18-arrow-navigation-sdk8423.trx)，SHA-256 `A7EDD8D24EF766DB10F60FE3624DE309CDCC244CB5730B489DE79588C855602D`。源校验通过，WPF 静态扫描 1,683 个本地 XAML 为 0 错误（扫描含临时 Playnite 主题，121 条既有 warning、819 条 info）。

候选代码的最终根目录入口、安装身份、同 SHA 基线/SDK 10 CI 和可见 Playnite 方向键操作尚待本批终验；在这些结果补齐前不把方向键改动标为交付完成。Task18 整体仍因减少动效宿主复核和真实午夜未覆盖而“待验及原因”。

## 实际宿主截图

- 浅色窄窗，Popup 打开：[calendar-open-light-narrow.jpg](calendar-open-light-narrow.jpg)
- 浅色选择有存档的 12 月 1 日：[calendar-selected-history-day1-light.jpg](calendar-selected-history-day1-light.jpg)
- 浅色切月并选择空日期：[calendar-november-empty-day-light.jpg](calendar-november-empty-day-light.jpg)
- 浅色清除日期后：[calendar-after-clear-light-narrow.jpg](calendar-after-clear-light-narrow.jpg)
- 深色窄窗选择日期及有数据标记：[history-dark-selected-dec1.jpg](history-dark-selected-dec1.jpg)
- 深色清除后全历史：[history-dark-cleared.jpg](history-dark-cleared.jpg)
- 深色全历史及窄窗页面：[history-dark-narrow-all-history.jpg](history-dark-narrow-all-history.jpg)
- 窗口缩至 643×533 后恢复浅色：[host-light-restored-narrow-643x533.jpg](host-light-restored-narrow-643x533.jpg)
- 键盘选日、Escape 返回并清空后恢复全历史：[calendar-keyboard-return-light-643x533.jpg](calendar-keyboard-return-light-643x533.jpg)
- 早期空历史宽窗截图仅作浮层布局参考：[calendar-dark-wide.jpg](calendar-dark-wide.jpg)

图像 SHA、筛选计数和宿主身份见同目录 [evidence-manifest.json](evidence-manifest.json)。CUA 主树是 EmptyWindowAutomationPeer，不声称外部 UIA 自动化覆盖；上述操作来自实际可见宿主交互。
