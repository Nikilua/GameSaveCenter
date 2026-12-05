# Task18：隔离 Playnite 日历实机观察

## 结论与状态

- 浮动日历不再占用历史列表的一整行：已有证据满足。
- 带存档日期筛选、跨月、空日期及清除：已实施并验证。
- 实际宿主键盘选择日期并返回焦点：待验及原因；本次 Playnite 输入未能确认日期格导航或 Escape 关闭。
- Task18 整体：待验及原因，因为清单场景明确要求键盘往返；自动化覆盖不替代宿主操作。

清单场景、已有覆盖与缺口见 [UI 舒适度清单第 18 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#18-编号)。唯一生产实现仍是产品 SHA 870ee 中的 320 DIP 锚定 Popup 和共享日期控件，本批没有源码改动。

## 自动化与离屏证据

产品 SHA 870ee4766823b61d1d059f4aae14995c10a5695f 的 R11HistoryTimeNavigationBehaviorTests 为 33/33；覆盖日期选择/清除、键盘焦点、跨午夜以及深浅主题和高对比度状态。Popup 离屏高度为 320×328→320×315 DIP。以上属于自动化/离屏证据，不作为 Playnite 实际输入。

同一产品 SHA 的根目录 GameSaveCenter-一键构建安装运行.cmd 已调用 GameSaveCenter-Run.cmd 并 exit 0；TRX 2,170 项（2,112 通过、0 失败、58 跳过），发布、ZIP/PEXT、隔离安装版本和六程序集身份一致。Windows workflow [#1754](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953) 基线 job [145690619101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619101) 与 SDK 10 job [145690619312](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619312) 均 completed/success。本批只有文档与证据，没有重跑入口或 CI。

## 带数据 Playnite 宿主

Playnite 0.6.73+870ee4766823b61d1d059f4aae14995c10a5695f PID 18392 使用隔离 profile .tmp/comfort-task15-visible-host-870ee-9gallery-20261206/profile；Worker PID 27044，数据目录 worker-data，私有管道 GameSaveCenter.Worker.Isolated.Task15.cd32db0edd3a408d9bd8384923509318。合成数据为 9 项画廊和 10,139 条历史记录。窗口初始为 763×644 DIP，之后缩至 643×533 DIP。历史列表虚拟化，页面显示量不代表总量。

浅色窄窗打开 2026 年 12 月 Popup，尺寸 320×315 DIP，浮在工具栏下，没有常驻挤占历史列表一整行。选择 12 月 1 日后显示 100/10000；日期格 999+ 标记与筛选日高亮可见。选择无存档的 12 月 2 日显示 0/0；切到 11 月并选择 11 月 1 日也显示 0/0；清除范围后恢复 100/10139。深色窄窗重做 12 月 1 日筛选显示 100/10000，清除后回到 100/10139。今天蓝点、选中日期和有存档标记在宿主中可分别辨认。

## 实际宿主键盘检查及剩余缺口

对已筛选日期尝试方向键和 Tab：Right 将焦点移至清空范围工具栏，Shift+Tab 回到日历触发器，Tab 移至最近版本工具栏，没有在日期格间移动。Escape 未关闭 Popup。故实际宿主键盘选日、关闭后焦点恢复仍未验证。跨本地午夜的实时钟边界也未在宿主等待；自动化已有覆盖。减少动效属于自动化覆盖，本批没有在宿主切换后重做日历操作。

## 实际宿主截图

- 浅色窄窗，Popup 打开：[calendar-open-light-narrow.jpg](calendar-open-light-narrow.jpg)
- 浅色选择有存档的 12 月 1 日：[calendar-selected-history-day1-light.jpg](calendar-selected-history-day1-light.jpg)
- 浅色切月并选择空日期：[calendar-november-empty-day-light.jpg](calendar-november-empty-day-light.jpg)
- 浅色清除日期后：[calendar-after-clear-light-narrow.jpg](calendar-after-clear-light-narrow.jpg)
- 深色窄窗选择日期及有数据标记：[history-dark-selected-dec1.jpg](history-dark-selected-dec1.jpg)
- 深色清除后全历史：[history-dark-cleared.jpg](history-dark-cleared.jpg)
- 深色全历史及窄窗页面：[history-dark-narrow-all-history.jpg](history-dark-narrow-all-history.jpg)
- 窗口缩至 643×533 后恢复浅色：[host-light-restored-narrow-643x533.jpg](host-light-restored-narrow-643x533.jpg)
- 早期空历史宽窗截图仅作浮层布局参考：[calendar-dark-wide.jpg](calendar-dark-wide.jpg)

图像 SHA、筛选计数和宿主身份见同目录 [evidence-manifest.json](evidence-manifest.json)。CUA 主树是 EmptyWindowAutomationPeer，不声称外部 UIA 自动化覆盖；上述操作来自实际可见宿主交互。
