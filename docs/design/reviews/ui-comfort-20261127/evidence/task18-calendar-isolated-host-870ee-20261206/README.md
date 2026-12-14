# Task18：隔离 Playnite 日历实机观察

## 结论与状态

- 前次 280 DIP 浮动 Popup 已验证不会常驻挤占历史列表；用户 2026-12-08 再次反馈浮层仍只占部分宽度、列表空白浪费明显。本次全宽行内改版候选尚待当前 SHA 的可见 Playnite 和交付门禁，不将旧实现证据套给新候选。
- 带存档日期筛选、跨月、空日期及清除：已实施并验证。
- 实际宿主键盘选择日期并关闭浮层：已实施并验证。触发器按 Enter 打开后，Shift+Tab 依次回到 12 月 1 日，Enter 筛出 100/10000；Escape 关闭 Popup，后续 Tab 到“清空范围”、Shift+Tab 回到“日历”触发器。UIA peer 为空，焦点顺序依据实际键盘操作和可见焦点框记录，不声称 UIA focused element。
- 日期格方向键候选：已实施并验证。最终 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的可见 Playnite 在浅/深主题、982×702 DIP 窄窗、减少动效及 64 条合成游戏库中完成四向移动和月初边界核对；方向键只移焦点，日期筛选不变。
- 前次 Task18 整体：已实施并验证；前次产品 SHA 的带数据日期筛选、空日和清除见本 README 后文，真实本地日期边界由 R11 自动化覆盖。2026-12-08 全宽行内候选的整体状态另见本文最后一节。
- 前次图二紧凑化：共享宽度从 320 收至 280 DIP，日期格最小高度从 34 收至 30 DIP；最终产品 SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 的根入口、双 SDK CI、定向回归、离屏和可见深色 Playnite 均已验证。用户后续提出全宽布局反馈后，当前验收对象改为本文最后一节所述候选。

清单场景、已有覆盖与缺口见 [UI 舒适度清单第 18 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)。前次产品 SHA 870ee 的实现是 320 DIP 锚定 Popup 和共享日期控件；其后 Popup 紧凑化已在 5c7161 验证，当前全宽行内改版候选及验收状态见本文最后一节。

## 自动化与离屏证据

产品 SHA 870ee4766823b61d1d059f4aae14995c10a5695f 的 R11HistoryTimeNavigationBehaviorTests 为 33/33；覆盖日期选择/清除、键盘焦点、跨午夜以及深浅主题和高对比度状态。Popup 离屏高度为 320×328→320×315 DIP。以上属于自动化/离屏证据，不作为 Playnite 实际输入。

同一产品 SHA 的根目录 GameSaveCenter-一键构建安装运行.cmd 已调用 GameSaveCenter-Run.cmd 并 exit 0；TRX 2,170 项（2,112 通过、0 失败、58 跳过），发布、ZIP/PEXT、隔离安装版本和六程序集身份一致。Windows workflow [#1754](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953) 基线 job [145690619101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619101) 与 SDK 10 job [145690619312](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619312) 均 completed/success。本批只有文档与证据，没有重跑入口或 CI。

## 带数据 Playnite 宿主

Playnite 0.6.73+870ee4766823b61d1d059f4aae14995c10a5695f PID 18392 使用隔离 profile .tmp/comfort-task15-visible-host-870ee-9gallery-20261206/profile；Worker PID 27044，数据目录 worker-data，私有管道 GameSaveCenter.Worker.Isolated.Task15.cd32db0edd3a408d9bd8384923509318。合成数据为 9 项画廊和 10,139 条历史记录。窗口初始为 763×644 DIP，之后缩至 643×533 DIP。历史列表虚拟化，页面显示量不代表总量。

浅色窄窗打开 2026 年 12 月 Popup，尺寸 320×315 DIP，浮在工具栏下，没有常驻挤占历史列表一整行。选择 12 月 1 日后显示 100/10000；日期格 999+ 标记与筛选日高亮可见。选择无存档的 12 月 2 日显示 0/0；切到 11 月并选择 11 月 1 日也显示 0/0；清除范围后恢复 100/10139。深色窄窗重做 12 月 1 日筛选显示 100/10000，清除后回到 100/10139。今天蓝点、选中日期和有存档标记在宿主中可分别辨认。

## 实际宿主键盘检查及剩余缺口

重新把焦点放在“日历”触发器后按 Enter 打开，Playnite 可见焦点落在今天（12 月 6 日）。在日历内按 Shift+Tab 依次聚焦 12 月 5、4、3、2、1 日；焦点读取到 12 月 1 日含 10,000 个版本，按 Enter 后历史页显示 100/10000，日历仍开且该日期标记“正在筛选”。按 Escape 后 Popup 关闭；随后 Tab 到“清空范围”、Shift+Tab 返回“日历”触发器，页面仍为 100/10000。点击清空恢复 100/10139。此为实际宿主键盘操作；CUA 的 UIA 主树是 EmptyWindowAutomationPeer，因此不声称由 UIA 读取 focused element。最终键盘操作后的浅色全历史页截图：[calendar-keyboard-return-light-643x533.jpg](calendar-keyboard-return-light-643x533.jpg)。

方向键 Right 未移动日期格焦点；本次键盘日期访问使用 Shift+Tab/Enter。真实本地午夜没有等待，自动化 33/33 已覆盖本地日期边界。减少动效由自动化矩阵覆盖；后续最终候选另在可见 Playnite 以关闭动效复核日期格方向键。最终候选的带数据日期筛选与清除补证见下节。

## 日期格方向键候选（2026-12-06）

基线缺口来自上段的实际宿主操作：焦点在日期格时按 Right 没有移动。产品候选在 Popup 的既有 `PreviewKeyDown` 上补了方向映射：←/→ 按一日、↑/↓ 按七日移动焦点；不调用选日命令，不改变历史筛选。导航限定在当前可见月份，首尾日期的边界按键被控件接住，跨月继续使用既有上/下月按钮。Escape 关闭及原日期按钮命令不变。没有视觉资源或 XAML 改动，因此旧有 320×315 DIP 弹层浅/深/高对比度截图仍是页面视觉证据。

SDK 8.0.423 Release 定向测试在浅色 980 DIP、深色 620 DIP、高对比度深色 620 DIP 三种宿主视图中覆盖 Right/Down/Left/Up、首日左边界和方向操作不筛日期，TRX 3/3、0 失败、0 跳过：[task18-arrow-navigation-sdk8423.trx](tests/task18-arrow-navigation-sdk8423.trx)，SHA-256 `A7EDD8D24EF766DB10F60FE3624DE309CDCC244CB5730B489DE79588C855602D`。源校验通过，WPF 静态扫描 1,683 个本地 XAML 为 0 错误（扫描含临时 Playnite 主题，121 条既有 warning、819 条 info）。

## 最终候选 SHA：方向键实机与交付门禁（2026-12-06）

产品 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 的根目录 `GameSaveCenter-一键构建安装运行.cmd` exit 0，包装脚本确实 `call GameSaveCenter-Run.cmd`。安装运行 ID `20261205T200010399Z-cbfe094f`，安装版本 0.6.73；发布、ZIP/PEXT 打包成功，隔离扩展 `extension.yaml` 为 0.6.73、DLL 为 0.6.73.0，六程序集身份均为 `0.6.73+a56db8a11e6f2a831a5ce600aac9b9daabb04f59`。根入口 TRX 2,170 项（2,112 通过、0 失败、58 跳过），159 个 WPF 隔离类运行；正式诊断在 `artifacts/build-diagnostics/20261205T200012541Z-4fa84564/`，安装报告在 `artifacts/comfort-task18-arrows-root-a56db8a1/install-report.txt`。入口 transcript 为 `artifacts/comfort-task18-arrows-root-a56db8a1/one-click-install.log`，SHA-256 `9813BD95923A7F0A5FA1322A07AE62487C5D541CDA1803230F6557249FF2FFFB`。GitHub Windows run [#1762](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321)：基线 job [145807264720](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264720) 与 SDK 10 job [145807264886](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264886) 均 completed/success。产品箭头候选达到本批交付门禁。

最终可见候选使用隔离 profile `.tmp/comfort-task18-arrows-root-a56db8a1-profile`，Playnite PID 31396，Worker PID 22964；Worker 执行文件及数据目录均位于该 profile，主页与状态栏显示“Worker 正常”，私有管道 `GameSaveCenter.Worker.Isolated.c1458a80b1634740aeb585cadb7ddb29` 存在。HostAuditSeeder manifest 记录 64/64 合成游戏。当前游戏 `GSC Audit Synthetic 001` 没有备份版本，历史显示 0/0；本批只验证焦点导航，不伪称有历史记录。

实际方向键操作：深色窄窗中 Right 将今天 12 月 6 日焦点移到 7；随后 Down、Left、Up 回到 6，再用 Left 到 1，额外 Left 留在月首。设置动画关闭后，浅色窄窗重复 Right，焦点同样移到 7。两次均未按 Enter，页面保持“全部时间 / 0 版本”。Playnite 设置已保存 `ThemeMode=Light` 与 `EnableUiAnimations=false`；切换前也在深色窄窗进行了实机复核。UIA 主树仍是 `EmptyWindowAutomationPeer`，焦点结论来自实际键盘输入与可见日期格，不声称 UIA 读到了 focused element。浅色最终宿主截图：[主窗口](arrow-focus-candidate-a56db8a1-light-narrow-reduced-motion-host.jpg)；[完整日历弹层](arrow-focus-candidate-a56db8a1-light-narrow-reduced-motion-popup.jpg)。图像大小与 SHA-256 见同目录 manifest。

箭头子项现为“已实施并验证”；Task18 整体已达“已实施并验证”。本地午夜边界由 R11 自动化确定性覆盖，不用跨夜等待替代测试。自动化、离屏和实际 Playnite 输入分别记录，不互相替代。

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

## 清理与磁盘

根入口构建临时目录 .tmp/comfort-task18-arrows-root-a56db8a1-build（1,001 文件，277,796,384 B）与测试临时目录 .tmp/comfort-task18-arrows-root-a56db8a1-test-temp（32 文件，12,708,736 B）均已核对：解析路径位于仓库 .tmp、路径链及内容无重解析点、无 Git 跟踪/工作树/活动进程，文档无引用。精确 PowerShell Remove-Item -LiteralPath ... -Recurse -Force 被自动审查以 policy block 拒绝，未执行；逻辑删除 0 B，两路径仍存在。D 盘删除前/后空余均为 12,196,847,616 B；C 盘为 6,437,494,784 → 6,437,076,992 B（减少 417,792 B，无法归因于清理）。保留隔离宿主 profile（265,631,610 B）、最新 ZIP/PEXT、安装报告、入口 transcript 与正式诊断；不改用其他删除方式绕过审查。

## a56 当前候选带数据实机复核（2026-12-06）

复用已核身份的 Task30 隔离 profile `.tmp/comfort-task30-a56-upgrade/profile-host`：Playnite PID 28868、Worker PID 34712，插件/Worker 安装身份及私有 pipe 见[Task30 唯一证据](../task-30-upgrade-host-20261206/README.md)。窗口为深色 982×702 DIP，减少动效配置为关闭；当前游戏 `GSC Task30 Same Name Synthetic`。这个 profile 中两条旧 schema 历史记录由 SQLite fixture 写入，本次选中的 B 游戏有 1 条 2026-11-30 记录；没有把它描述成当前 Worker 生成的备份，也没有写入或删除任何存档数据。

在可见日历中，12 月默认月份显示“今天”点且当月无版本；上月按钮切到 2026 年 11 月，11 月 30 日 UIA 名称为“1 个版本”。选择 11 月 30 日后历史页显示本地日期 2026-11-30、1/1；选择 11 月 29 日空日期后显示 0/0；点击“清空范围”恢复“全部时间”、1/1 和原备注。日历为按需浮动 Popup，尺寸 320×315 DIP，不占历史页常驻行。完成后日历关闭，当前游戏、版本选择及数据不变。真实宿主外层 UIA 仍为 `EmptyWindowAutomationPeer`；此处仅记录弹层按钮名称和实际页面结果，不声称读屏器验证。

实际候选截图：[12 月今天标记](a56-dark-december-calendar-20261206.jpg)、[11 月有档日期](a56-dark-november-calendar-202611-20261206.jpg)、[选择 11 月 30 日后 1/1](a56-dark-nov30-selected-1of1-20261206.jpg)、[空日 0/0](a56-dark-nov29-empty-0of0-20261206.jpg)、[清除后恢复 1/1](a56-dark-date-cleared-1of1-20261206.jpg)。浅色/窄窗与减少动效的最终候选箭头操作见本 README 前文；日期边界 R11 33/33，Popup Light/Dark/高对比度离屏尺寸对照以及 a56 同 SHA 根入口、TRX 2,170（2,112/0/58）、CI #1762 两 job 成功均已记录。Task18 达到“已实施并验证”。
## 2026-12-08 用户图二视觉回访：紧凑日历候选

本段是 Task18 已有日期筛选/键盘场景的视觉后续；不重复建立第二份日历实现或证据。用户原始截图 [user-feedback-calendar-before-20261207.png](user-feedback-calendar-before-20261207.png) 为 1279×743 像素，SHA-256 `E1F961BFA33D0A9020042038A33C1C4522CA93B90CFCA0A1E72D145639CCDC48`。既有可见宿主弹层为 320×315 DIP。Demo 没有日历控件，继续沿用它的共享 FloatingSurface 色彩/材质；本候选保留当前锚定 Popup，不占历史列表常驻行，也保留日期选择命令、键盘与滚动行为。

候选把 `GscCalendarPopupWidth` 从 320 收到 280 DIP，把共享 `GscCalendarDayCellMinHeight` 从 34 收到 30 DIP。R11HistoryTimeNavigationBehaviorTests 在 Light 980、Dark 620、高对比度 Dark 620 DIP 覆盖三组视图、空日/选中/今天标记、日期按钮实例稳定、方向键/Enter/Escape及10,000版本计数 `999+`；最终定向 TRX 33/33、0失败、0跳过：[当前源码 TRX](tests/task18-calendar-followup-current-20261208.trx)。离屏日历页/弹层 Light、Dark、High Contrast 的选日交互前后图及 SHA 集中在[紧凑弹层 manifest](calendar-compact-20261208/manifest.json)。代表弹层离屏尺寸为 280×314 DIP；历史实机截图 320×315 DIP 来自不同宿主/视口，不把它们表述成严格同条件高度对照。最终SHA的可见Playnite已补深色宽/窄窗实际呈现；浅色/减少动效的既有宿主操作仍以此前 Task18 候选记录为准，不混称为本次SHA实机。

`python scripts/validate-source.py .` 与 `git diff --check` 通过。WPF 检查器扫描 1041 个仓库/保留隔离 profile XAML：0错误、86警告、581信息项；警告集中于现存主题模板负 Margin，信息为主题资源颜色，不来自本批日期控件。仓库 `scripts/render-qa.ps1 -Configuration Release -Output <本批 .tmp>` 在隐藏桌面结束为 `render-qa OK`、0 PROBLEM；报告 1,126,938 B、357 个根层输出文件（含报告/索引），D盘隔离输出总计 431 文件/36,215,778 B。它是通用 workspace 离屏 QA，不代表实际 Playnite Popup；报告生成时源文件已改但尚未提交，故记录为候选检查，需在最终产品 SHA 再运行。

首次 R11 尝试 30通过/3失败/0跳过，三个失败是旧 `34 DIP` 硬编码与新共享 token `30 DIP` 不一致。原始 TRX [保留](tests/task18-calendar-followup-pre-fix-failures-20261207.trx)，SHA-256 `CB03B8AB0FD080A3B1935D261492202B42217F6ACF5E5053C593796F305FCD8D`；更新断言以 token 为准后完整复跑 33/33。两次测试命令在发现阶段前分别因 PowerShell 属性参数拆分（MSB1008）和项目路径猜错（MSB1009）退出，原始诊断均保存在同目录，未计作产品测试结果。

**状态：已实施并验证。** 最终SHA根目录一键入口exit 0并确认调用 `GameSaveCenter-Run.cmd`；TRX 2,171（2,101通过/0失败/70跳过），安装版本与六程序集身份匹配，ZIP/PEXT生成。Windows run [#1822](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294) 的基线与SDK10.0.401 jobs均completed/success。定向TRX、Light/Dark/High Contrast离屏前后图和当前SHA实机图均保留在本README同一证据目录。Task13冻结验收仍最后执行。

## 2026-12-08 最终SHA实际宿主与门禁

产品SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 的根目录 `GameSaveCenter-一键构建安装运行.cmd` 实际调用 `GameSaveCenter-Run.cmd` 并exit 0。最终TRX共2,171项（2,101通过、0失败、70跳过，159个WPF隔离类均通过）；发布、ZIP/PEXT、0.6.73安装与六程序集身份完成。安装运行ID `20261207T162536050Z-37bc0341`，程序集身份及SHA详见 `artifacts/comfort-task18-root-5c7161ec-20261208/last-dev-install.txt`。GitHub [run #1822](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294) 的基线job [146788796101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294/job/146788796101) 和SDK10 job [146788795819](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294/job/146788795819) 均成功。

实机profile `.tmp/comfort-task18-visible-host-5c7161ec-20261208/profile` 的 HostAuditSeeder manifest 为64/64款合成游戏；Playnite PID 7348、Worker PID 1736，扩展与Worker执行目录、Worker数据目录和私有请求/事件pipe均独立于真实库。Worker状态栏正常。当前选中的 `GSC Audit Synthetic 001` 没有历史版本（0/0），因此当前SHA这次实机只用于观察紧凑弹层和Escape关闭，不声称重做有/无历史日筛选。可见深色Playnite在1360×900与982×702 DIP下均查看了Popup；当前SHA窄窗截图为[actual-host-task18-calendar-narrow-20261208.png](actual-host-task18-calendar-narrow-20261208.png)，宽窗截图为[actual-host-task18-calendar-20261208.png](actual-host-task18-calendar-20261208.png)。窄窗打开日历后截图中弹层仍按需浮动，不占历史列表常驻行；Escape关闭后焦点回到日历触发器。顶层UIA为 `EmptyWindowAutomationPeer`，不声称读屏器覆盖。浅色与关闭动效的实际宿主输入引用本README前述Task18候选证据；本次只有共享尺寸token变化，没有改变主题或动效行为。

最终SHA的 `scripts/render-qa.ps1` 报告 `render-qa OK`、0 PROBLEM、Release构建0警告/错误，报告位于 `.tmp/comfort-task18-renderqa-final-5c7161ec-20261208/`。清理时只移除三张已归档重复PNG（698,108 B）；旧候选 `.tmp/comfort-task18-calendar-followup-34a63d8` 仍被归档TRX的程序集 `codeBase` 引用，1,168文件/201,870,313 B因此保留。C/D盘删除前余量4,899,332,096/23,780,343,808 B，之后4,898,996,224/23,781,048,320 B；余量变化单独记录，不归因于删除。清理详见[最终Task18 Worklog](../../../../../ai/WORKLOG.md#2026-12-08-舒适度任务18用户图二日历弹层紧凑化验收)。

\n

## 2026-12-08 用户图二后续：全宽行内日历候选

**清单场景、已有覆盖与缺口。** 对照[清单第 18 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：切月、筛选有存档日和空日期、清除、键盘焦点与今天/筛选/有档标记。上一版把 Popup 从 320 缩到 280 DIP，实际宿主仍显示卡片只占列表宽度一部分；本次将日历放入历史表格内部独立行，卡片横向铺满表格并把 DataGrid 推到下一行，关闭后表格回位。日期筛选与月份命令、选框和既有滚动组件均保持原样；Escape 关闭、方向键和焦点还原继续可用。既有 10,139 条历史宿主操作仍证明有/无档日期及清除，但属于旧 Popup SHA，不能替代本候选当前 SHA 的带数据操作。

**候选自动化与离屏。** 当前工作树候选在 SDK 9.0.302 / VSTest 17.14.1 / Release/net472 下，R11 全类 40/40 通过、0 失败、0 跳过；新增日历布局/焦点主题矩阵 10/10 通过，0 失败、0 跳过。Light 1040×700、Dark 与高对比度 620×500 的全页候选离屏图、几何 TSV、两份 TRX及源码/WPF检查输出均在 `followup-inline-20261208/`。候选日历宽度占 TableFrame 的 99.3%–99.8%（Light 1040×700：660.7/663.3 DIP；窄窗 Dark 620×500：380.7/383.3 DIP），高度 322.7 DIP；窄窗继续使用原页面滚动器。离屏图片只作为布局证据，不代表 Playnite 渲染。脚本级 Render QA `render-qa OK`、0 PROBLEM；源码校验通过；WPF 扫描 77 个 XAML、0 errors、26 warnings、173 info，warning 为仓库现有模板/滚动容器提示，颜色 info 不来自本次控件。`git diff --check` 通过。

曾有两次 SDK9/MSBuild 自动并行启动命令未生成 TRX，50 个节点的进程诊断归档在 `followup-inline-20261208/diagnostics/orphan-msbuild-diagnostic.txt`；它们不计测试结果，随后从同一已编译候选程序集直接运行 VSTest 完成 40/40。当前机器没有仓库 `global.json` 指定的 SDK 8.0.423；这里的 SDK9诊断不是基线SDK交付门禁。

**当前状态：待验及原因。** 工作树尚未形成最终候选 SHA；根目录一键入口、安装/打包与六程序集身份、隔离 Playnite/Worker 私有管道、候选全宽行内布局的可见宿主复核以及该 SHA 的基线 SDK/SDK10 workflow 都未执行。上述证据只支持候选实现与自动化/离屏子场景，Task18 总项保持“待验及原因”；完成交付时在本节续记最终 SHA、根入口和 CI 终态，并核对深浅主题、窄窗、键盘、减少动效和带合成数据宿主。

## 2026-12-08 首个推送候选的 CI 回归与修正

首个候选 SHA `7035f346792f50d09a40de667220748e4f3e67fa` 已推送到 `origin/main`。Windows workflow [run #1835](https://github.com/Nikilua/GameSaveCenter/actions/runs/48049387303) 的[基线 job](https://github.com/Nikilua/GameSaveCenter/actions/runs/48049387303/job/147418838734) 与[SDK 10.0.401 job](https://github.com/Nikilua/GameSaveCenter/actions/runs/48049387303/job/147418838107) 均 completed/failure。两边在 `CompactWorkspaceTableViewportBehaviorTests` 都遇到相同 5 项失败：历史表格随窗口增高没有扩展 1 项、详情滚动不可达 2 项、批量选择后键盘焦点离开历史表格 2 项。基线原始诊断 artifact `16163210876`，SHA-256 `56d6d2d8b840fbc396eca78b8a17906af33c4530179aac5ed76cf424fecc753f`；SDK 10 artifact `16163127459`，SHA-256 `35827468a6ee3bca654ef04ca780675f246490c4371c36cb3a49d61f75fa44bc`。两份原始诊断已由 workflow 保存在 run #1835。

失败定位为日历从 Popup 改成行内之后，有两处仍沿用旧布局假设：ViewModel 缺少 `IsBackupCalendarOpen` 时 WPF Binding 会让面板默认显示；历史表格高度预算还把旧第 2 行（索引 1）当作 DataGrid，未排除新布局的数据行。修正为 Binding fallback/null 时折叠，并把 `GetTableFrameChromeHeight` 的历史表格行索引改为 2；新增 R11 回归验证无状态和缺少属性时均不保留行高。真实 DashboardViewModel 的开关、日期命令、游戏选框、滚动和恢复保护未改。

修正工作树用 SDK 8.0.423 / Release 构建 0 warning、0 error；`CompactWorkspaceTableViewportBehaviorTests` 18/18、R11 全类 41/41 通过，均为 0 失败、0 跳过。R11 内含 `NewVersionsWaitOutsideTheViewportAndRevealTogetherOnlyOnRequest` 的 Light/Dark 两个后台到达提示场景。定向 TRX 归档在本目录 `followup-inline-20261208/tests/task18-compact-workspace-ci-regression-fix-18of18.trx` 与 `task18-r11-calendar-ci-regression-fix-41of41.trx`。这只是当前未提交工作树上的自动化证据；不把它冒充为新 SHA 的 CI 或可见 Playnite 验收。

修正后将日历离屏主题/尺寸矩阵另跑 5/5（Light 980/1040、Dark 620/980、高对比度 Dark 620 DIP，均关闭动效）；表格宽 383.3/623.3/663.3 DIP 时日历卡宽 380.7/620.7/660.7 DIP，分别占 TableFrame 99.3%–99.6%，窄窗继续由页面 ScrollViewer 滚动。Light 1040、Dark 620、High Contrast 620 的修正后页面图与指标归档于 `followup-inline-20261208/offline-after-ci-fix/`；该离屏证据核对行高回归后的布局，不代表可见 Playnite。

修正后 `python scripts/validate-source.py .` exit 0；仓库 WPF skill 的 `validate_wpf_ui.py .` 扫描 77 个 XAML，0 errors、26 warnings、173 info，与原候选计数相同，警告仍为仓库现有 StackPanel/模板提示；`git diff --check` exit 0。输出分别归档于 `followup-inline-20261208/diagnostics/ci-fix-after/`。修正工作树未单独重跑完整 Render QA；修正最终 SHA 的 CI Render QA 已在 run #1836 成功（见后续终态记录）。

修正候选的真实宿主、根目录一键入口与 ZIP/PEXT/安装及六程序集身份仍待验证。入口预检发现隔离 profile `.tmp/comfort-task5-root-d525b7e6-retry2-20261208/profile` 仍有无主窗口的 Playnite `--shutdown` 进程 PID 40980 和 9648；脚本在预检阶段因任一 Playnite/Worker 进程而停止。正常 `CloseMainWindow()` 返回 false。自动审查拒绝了结束 PID 40980 的强制终止请求（先前授权仅覆盖其他 PID），已请求该 PID 的明确授权；不通过其他 API 绕开拒绝。PID 9648 是后续 `--shutdown` 请求产生的另一进程，须单独复核。Task18 修正仍登记“待验及原因”，继续后续可执行工作；Task13 冻结验收仍最后执行。

### 2026-12-08 修正 SHA 双 SDK 终态与根入口预检

修正候选已提交并推送到 `origin/main`，最终 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75`。Windows workflow [run #1836](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063) 的 head SHA 与该提交一致；基线 job [147471760018](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760018) 与 SDK 10.0.401 job [147471760653](https://github.com/Nikilua/GameSaveCenter/actions/runs/48064762063/job/147471760653) 均 completed/success。基线 job 的编译/测试、离屏 Render QA、WPF UI 静态审查、Playnite 扩展包生成和 artifact 上传步骤全成功；SDK10 Release 编译/测试成功。run #1836 的 CI 原始诊断仍保留在 GitHub：基线 artifact `16174494171`，2,628,042 B，SHA-256 `81655d9a514553f412ffdcc58580b0f61f0098e3d8e00ba11407a91a69a28103`；SDK10 artifact `16169954764`，1,328,555 B，SHA-256 `60c73e3a8df414e6acc95feba0dd5ce87e90ec326b32df65ea260a0428db36`。扩展预览 artifact 为 `16174504217`，90,009,280 B，SHA-256 `40c1a4b2eca7196ef8ca46b3b983a5286ff7c27c0a734da6ffa48279fe9e3cdb`。

当前 SHA 本机实际启动根目录 `GameSaveCenter-一键构建安装运行.cmd`，入口 exit 1，失败在 `scripts/PlayniteHostIsolation.ps1:67` Playnite 预检。控制台原始输出保留在 `artifacts/comfort-task18-root-4a9df01d-20261208/preflight-console.txt`；入口未调用 `GameSaveCenter-Run.cmd`，也未进入本机 build/test/package/install，因此不存在本机根入口 TRX 或安装身份。预检时 profile `.tmp/comfort-task5-root-d525b7e6-retry2-20261208/profile` 中 PID 40980、9648 均为 Playnite `--shutdown`。用 Windows-MCP 正常关闭可见 `Startup Error` 对话框后，PID9648 在后续复核已退出；PID40980 仍在，`MainWindowHandle=0` 且没有 Worker，`CloseMainWindow()` 返回 false。此前自动审查拒绝了强制结束 PID40980 的请求，理由为现有授权只针对另一 PID/profile；没有用别的进程工具绕过。

根入口失败后唯一临时目录 `.tmp/comfort-task18-root-4a9df01d-20261208` 为空。删除前核对绝对路径严格位于仓库、路径链及内容无 reparse point、没有跟踪文件/工作树/进程引用；PowerShell `Remove-Item -LiteralPath ... -Recurse -Force` 后路径消失。逻辑删除 0 B，C/D 盘余量均未变化（删除前后分别 5,593,223,168 / 22,478,548,992 B）。保留 `artifacts/` 中的预检失败日志、CI诊断 artifact 和最新预览包。

当前修正 SHA 的定向 CompactWorkspace 测试 18/18、R11 全类 41/41 均通过，0失败/0跳过；修正后主题/窄窗离屏矩阵 5/5。run #1836 两个 workflow job 成功，但根目录入口在测试前已退出，不能将 CI 结果写成根入口 TRX 统计。全宽行内日历的当前 SHA 可见 Playnite操作仍未完成，因此 Task18 仍登记“待验及原因”；本记录不把旧 Popup SHA 的宿主操作冒充成新布局实测。Task13 冻结验收仍最后执行。

<a id="task18-20261209-final-sha-host-status"></a>
## 2026-12-09 当前源全宽行内候选根入口与宿主状态

**场景、已有覆盖与缺口。** 清单第18项为跨本地午夜、切月、筛选有档/空日期、清除、键盘焦点及今天/筛选/有档标记。全宽行内日历自动化和离屏结果已在上文记录；旧 Popup 的 10,139 条宿主只证明未变的筛选命令，不代表本候选布局。日历仍使用真实筛选与月份命令、原游戏选框、现有滚动器和 Escape/方向键焦点回还。本候选带数据可见宿主操作仍缺。

**最终 SHA 门禁。** 根目录 `GameSaveCenter-一键构建安装运行.cmd` 在 SHA `7afd340cbb3220843fd74794a2394ee22ceca882` exit 0，入口调用 `GameSaveCenter-Run.cmd`；该 SHA 相对产品代码 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 的 `src/tests` 无差异。Release 构建 0 warning/0 error，TRX 2,181（2,111通过、0失败、70跳过；0错误/超时/中止；159个WPF类隔离通过），Worker win-x64发布，ZIP/PEXT生成，安装版本0.6.73。六程序集构建身份均为 `0.6.73+7afd340cbb3220843fd74794a2394ee22ceca882`。运行 ID `20261208T213255101Z-c5bda0af`，安装报告 `artifacts/comfort-task18-root-7afd340c-20261209-report.txt`；TRX与分组清单 `artifacts/build-diagnostics/20261208T213257379Z-5776473c/`。Windows workflow [#1852](https://github.com/Nikilua/GameSaveCenter/actions/runs/48164025729) 基线 job [147823903649](https://github.com/Nikilua/GameSaveCenter/actions/runs/48164025729/job/147823903649) 和 SDK10.0.401 job [147823902971](https://github.com/Nikilua/GameSaveCenter/actions/runs/48164025729/job/147823902971) 均 completed/success。

**隔离宿主状态。** Playnite报告进程PID44588与隔离目录 `.tmp/comfort-task18-root-7afd340c-20261209/profile` 相符，Worker数据目录和私有pipe名称均是profile内专用值。Agent 自行处理 Playnite 启动提示，随后在本地 `playnite.log` 观察到 GameSaveCenter 0.6.73 扩展和 MainWindow 创建；但 Windows-MCP 桌面持续显示 Explorer/aTrust，Playnite UIA 只有 `EmptyWindowAutomationPeer` 且子树为0。profile没有合成游戏，未见 GSC 首页、Worker进程或私有 pipe 握手。后续用官方 `--shutdown` 对该精确隔离 profile 正常退出，helper exit0、进程消失；没有强制终止或触碰真实库。安装报告、TRX、Playnite/CEF日志和根入口诊断均保留。该结果不能当作带数据宿主验收。

**空间与验收。** 开工前 C/D 余量为 `5,019,226,112 / 19,861,475,328` B，收尾为 `4,993,077,248 / 19,386,462,208` B；逻辑删除 0 B。保留当前可用包、profile、build/test 输出与诊断，卷余量变化不归因于删除。当前自动化、离屏、根入口和双 SDK 门禁已通过；可见宿主与日历真实操作待验，Task18 继续“待验及原因”。Task13 冻结验收仍最后执行。

**Windows-MCP 短时重试。** 同日再次以 `Playnite.DesktopApp.exe --startdesktop --hidesplashscreen --userdatadir` 启动此隔离 profile，进程 PID `45428`、完整路径与命令行匹配；`MainWindowTitle=Playnite`、响应正常、窗口矩形 `(260,9)-(2300,1359)`。屏幕截图和 UIA 窗口枚举仍只呈现仓库 Explorer/aTrust，未显示 Playnite 或 GSC 页面。最小化 Explorer 的 UIA label 点击被自动审核拒绝，原因是目标 ID 无法可靠识别；未通过坐标或其他方式绕过。没有向应用输入按键，也没有执行 IME/日历动作。使用相同 profile 的 Playnite `--shutdown` 正常关闭，PID 随后退出；未强制结束或修改配置/游戏数据。此尝试仅补充窗口捕获诊断，不构成带数据宿主验证。

<a id="2026-12-09-windows-mcp-host-retry"></a>
### 2026-12-09 Windows-MCP 隔离宿主重试

**对照场景。** 清单第18项的全宽行内日历需要在可见 Playnite 中用合成库检查布局、切月、日期筛选/清除、键盘与减少动效。此前 10,139 条历史宿主和 5c7161 Popup 截图只覆盖旧布局，离屏图不能替代当前宿主。

**尝试与结果。** 新建 profile `.tmp/comfort-task18-host-69d32c-20261209/profile` 时，Playnite 首次配置在 CEF `platform_channel` 报 `拒绝访问 (0x5)`，进程于主窗口前退出；原始诊断保留在 `artifacts/comfort-task18-host-69d32c-20261209/host-startup-blocker.json` 和该 profile 的 `cef.log`。随后只复制同仓库隔离 profile 的 `config.json`、`windowPositions.json`、`fullscreenConfig.json` 到新建的 `.tmp/comfort-task18-host-69d32c-retry-20261209/profile`，并把 `DatabasePath` 重定向到新 profile。此重试 SDK 8.0.423 Release 构建成功（0 警告、0 错误），Worker win-x64 发布和隔离安装成功；六个程序集磁盘身份均为 `0.6.73+69d32c4163057f71d9d6d404585d0f395b9249b0`。宿主审计显式使用 `-SkipInstallTests`，因此本次没有 TRX、也不计入产品回归或根入口门禁。

第二次以 profile 专属 `--userdatadir` 启动 PID `47808`；runner 核对可执行路径与 profile 一致，Worker 数据目录、请求/事件 pipe 和测试临时目录各自隔离。但 CEF 再次在主窗口前因同一 `0x5` 退出，Windows-MCP 的窗口暴露诊断为 `playnite-process-not-observed`，合成库 manifest 未生成；没有 GSC 页面、Worker 进程、pipe 握手或实际 UI 操作。具体诊断、安装报告和 Playnite/CEF 日志保留在 `artifacts/comfort-task18-host-69d32c-retry-20261209/` 与上述 profile。当前分支 `69d32c4163057f71d9d6d404585d0f395b9249b0` 相对产品/CI SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 只有文档差异；本次未运行根目录一键入口或触发新产品 CI。产品门禁沿用 4a9/7afd 的既有证据，不将本次隔离构建说成完整验收。

**空间与状态。** 重试前 C/D 可用 `5,005,320,192 / 19,372,834,816` B，收尾 `5,001,494,528 / 18,973,106,176` B；本次逻辑删除 0 B。保留两份启动诊断、隔离 profile、构建/Worker 输出与安装报告，供定位 CEF 权限并避免重编；空间变化来自构建或卷上其他活动，不能归因于清理。Task18 继续“待验及原因”，缺口是当前全宽候选的带数据可见 Playnite 页面及日历实机操作；本次失败不升级状态，转继续其他清单项。Task13 冻结验收仍最后执行。

## 2026-12-09 Windows-MCP 已播种宿主但可见窗口未核实

**场景、已有覆盖与缺口。** 对照清单第18项，当前全宽行内日历已有自动化和 Light/Dark/高对比度离屏证据；`7afd340cbb3220843fd74794a2394ee22ceca882` 的根入口、安装身份及 #1852 双 SDK 成功证据见上文。10,139 条历史的旧布局宿主不替代当前全宽布局的切月、有档/空日筛选、清除和焦点操作；当前 SHA 带数据可见宿主仍“待验及原因”。

**隔离启动。** 从该产品 SHA 的隔离配置复制 `config.json`、`windowPositions.json`、`fullscreenConfig.json`，并将数据库路径指向新 profile `.tmp/comfort-task18-wmcp-host-20261209/profile`。HostAuditSeeder manifest 为 `seeded`、64/64 款、assembly identity `0.6.73+7afd340cbb3220843fd74794a2394ee22ceca882`，run ID `c6c3d003-77ca-4f69-908e-1ca1d69d92c8`。Playnite PID `49896` 的完整命令行明确指向此 profile；Worker PID `38708` 的可执行文件来自该 profile 的独立扩展目录。独立 Worker 数据目录及请求/事件管道 `GameSaveCenter.Worker.Audit.1eeaf1817727dcda5e010ab36a0f9b9e`、`.Events` 已核实。这里只确认 Worker 进程和管道存在；没有读取 `dashboard.get` 响应，不记作私有管道握手或首页 Worker 身份验收。

**窗口观察与安全退出。** Windows-MCP 截图仍显示其他桌面应用而非 Playnite，UIA 根只报告 `EmptyWindowAutomationPeer`；Win32 查询虽能枚举隔离 Playnite 窗口，截图与输入桌面不一致，不能据此认定可见宿主或对日历控件操作。一次 Alt+F4 原本用于关闭隔离设置窗，实际关闭了仓库根目录 Explorer 窗口；没有文件改动。随后停止键盘操作，使用该 profile 的官方 Playnite `--shutdown --userdatadir` 正常关闭，helper exit 0，Playnite/Worker 进程均消失。保留已播种 profile 与原诊断以供后续重试；未删除文件，逻辑清理量 0 B。Task18 总项继续“待验及原因”，Task13 冻结验收仍最后执行。

<a id="task18-20261209-visible-host-replay"></a>
## 2026-12-09 Windows-MCP 当前 SHA 可见宿主复核

**场景、已有覆盖与缺口。** 清单第18项要求在当前全宽行内日历上切月、筛选有存档日和空日期、清除，并核对日期格键盘、今天/筛选/有档标记。自动化和离屏主题/窄窗矩阵、SHA `7afd340cbb3220843fd74794a2394ee22ceca882` 根入口、TRX 2,181（2,111/0/70）、ZIP/PEXT、0.6.73与六程序集身份及 Windows #1852 两 SDK 成功仍沿用上一节，不复制。本轮只补充当前源的可见页面、空历史状态和清除操作。

**可见宿主与数据。** 使用隔离 profile `.tmp/comfort-task18-wmcp-host-20261209/profile`，ProfileId `45269c10-a823-49a9-934a-ed90bff776f3`。实际 Playnite PID `50168` 的启动命令指向该 profile；其扩展目录中的 Playnite/Contracts/Core 三程序集 `ProductVersion` 均为 `0.6.73+7afd340cbb3220843fd74794a2394ee22ceca882`，Worker日志及进程路径同样指向该 profile。页面实际显示64/64款合成游戏、当前游戏 `GSC Audit Synthetic 001`、`Worker · 正常`；Ludusavi不可用。当前所选游戏没有归档版本，因此不触发任何备份、恢复或媒体写入，配置中涉及的用户文档路径未被使用。Windows-MCP截屏显示的是当前Playnite/GSC页面；本轮没有另存PNG，UIA主树仍为`EmptyWindowAutomationPeer`，没有UIA元素级读取证据，也未执行dashboard.pipe请求或声称私有IPC响应正确。

**操作与边界。** Playnite窗口约980×700 DIP时，Light主题下看到日历以行内卡片占满历史页宽度。鼠标选12月16日后页面显示 `本地日期 2026-12-16 · 显示0/0个版本`。焦点此时转至“清空范围”按钮，按Right后按Enter，范围回到“全部时间”、结果仍为0/0；这不证明Right在日期格中移动焦点。Settings弹窗随窗口缩放；浅色及关闭界面动效用于观察后，已保存恢复为`ThemeMode=0`（跟随Playnite）及`EnableUiAnimations=true`。没有核对有档标点、跨月、带数据空日与有档筛选、方向键月首边界或真实本地午夜；这些继续“待验及原因”。

**退出与状态。** 对该精确隔离profile调用Playnite官方 `--shutdown --userdatadir`；日志确认发送Shutdown，但helper等待20秒未退出并显示Startup Error，随后helper的`CloseMainWindow()`正常关闭返回true。原Playnite PID `50168` 和profile内Worker PID `48328` 仍在运行但无主窗口；未强制终止，保留profile/运行环境。Task18全宽日历整体仍“待验及原因”，因为有数据日期操作、专属截图文件与UIA证据缺失。旧Popup带10,139条历史的筛选结果只覆盖不变命令，不替代当前布局。

### 深色主题可见回放补充

**场景与数据。** 继续对照清单第18项的全宽日历在可见宿主切月、筛选空/有档日期、清除和键盘场景。使用当前已安装SHA `7afd340cbb3220843fd74794a2394ee22ceca882` 的隔离 profile `.tmp/comfort-task18-wmcp-host-20261209/profile`；同一轮身份已核实：Playnite PID `50168`、Worker PID `48328`、64/64款合成游戏、当前 `GSC Audit Synthetic 001`、Worker健康。本次页面为深色约980×700 DIP；没有更改扩展安装目录、真实库或存档。当前游戏没有归档版本，因此没有执行备份、恢复或媒体命令。

**可见操作。** 首屏显示2026年12月全宽行内日历；截图可见今天点与单独的日期边框。点上月后标题变为2026年11月；点击11月15日并向下滚动后，页面明确显示 `本地日期 2026-11-15 · 显示 0/0 个版本` 和“暂无存档历史”。截图只证明切月、选择空日期及零结果的可见反馈，不覆盖有档日期标记或数据恢复。选择日期时按Right没有可辨认的日期格焦点移动，日期格键盘仍待验。随后尝试点击“清空范围”时，Windows桌面弹出EasyConnect/VPN退出对话框；没有点击对话框中的任何按钮，也没有把这次操作记作清除成功。深色回放清除仍待验。前一浅色回放中“清空范围”按钮聚焦后Right、Enter回到“全部时间”0/0，仍只证明该浅色轮次的清除路径。

| 可见宿主截图 | 文件大小 | SHA-256 |
| --- | ---: | --- |
| [12月全宽日历与空历史](visible-7afd-full-width-dark-empty-980x700-20261209.png) | 232,419 B | `D8849CB3EA1F869C8FE94E38AF3AF18D211C2CE7CE08D8266C32EF18A312D6D3` |
| [切至11月](visible-7afd-full-width-dark-november-980x700-20261209.png) | 229,105 B | `1C46DB0383A220E5B7059C04024C3F0926802565A70CBC457D078B28B0F6A80F` |
| [选中11月15日](visible-7afd-full-width-dark-selected-nov15-empty-20261209.png) | 221,396 B | `C0F18BC0D8C68F329500404E3605C2FDBF71F8746AE00178CE0BF004F511FF8D` |
| [11月15日筛选摘要0/0](visible-7afd-full-width-dark-nov15-summary-20261209.png) | 241,015 B | `942636B0A16D44851F203DF1A9C236EFCC7E68271F6FEDB3B85CDA7798F427A0` |

截图由Windows-MCP在实际可见Playnite窗口回放期间捕获，不是RenderHarness或离屏合成。Playnite主UIA仍返回`EmptyWindowAutomationPeer`；本次没有读取Worker私有pipe dashboard响应。此前官方 `--shutdown` 留下的无窗口隔离PID `50168` 与Worker `48328` 仍在；本轮没有再次发起结束请求、没有强杀，也没有删除仍在用的profile。新增回放把“全宽布局、切月、空日期筛选”子场景登记为“已实施并验证”；当前候选的清除/日期格键盘、有档日期和午夜仍“待验及原因”，Task18总项不升格。

## 2026-12-09 用户反馈：今天点内缩微调（修正候选阶段）

**清单场景、覆盖与缺口。** 对照清单第18项“今天/筛选/有档标记”。用户指出当日圆点贴近当前日期选框的上、右边缘。此前生产 XAML 为 `Margin="0,1,1,0"`；共享令牌改为 `GscCalendarTodayMarkerMargin = 0,4,4,0`，日期按钮模板以 `DynamicResource` 读取。日期命令、选框和圆点尺寸/颜色、游戏选框、滚动器与焦点路径均未改。左图为用户提供的实际宿主截图；成对 WPF 图在同一个深色选中今天场景下先后渲染旧/新边距：

| 修改前（用户截图） | 修改前（同一 WPF 树） | 修改后（同一 WPF 树） |
| --- | --- | --- |
| ![用户提供的日历边距反馈](today-marker/user-reported-before.png) | ![原 1 DIP 圆点边距](today-marker/calendar-before-dark-980x640.png) | ![新 4 DIP 圆点边距](today-marker/calendar-after-dark-980x640.png) |

同一渲染测试先将圆点设回原来的 1 DIP 边距，再恢复共享 4 DIP 令牌，并等待 WPF 完成布局。位移断言按 `CompositionTarget.TransformToDevice` 在当前 DPI 下分别舍入前后边距，再比较准确的物理像素差；150% DPI 下 1 DIP 与 4 DIP 分别落在 2 与 6 像素，圆点上/右各内移 4 像素（2.667 DIP），100% 下为 3 像素。该方式验证真实 WPF 像素对齐，不以 1:1 DIP 换算导致误报，也未用宽泛容差弱化断言。Light 1040×700、Dark 620×500 和高对比度 620×500 的修正后结果分别见[浅色](today-marker/calendar-after-light-1040x700.png)、[窄窗](today-marker/calendar-after-dark-narrow-620x500.png)与[高对比度](today-marker/calendar-after-high-contrast-620x500.png)。这些图片来自离屏 WPF `RenderTargetBitmap`，不冒充候选 SHA 的 Playnite 实机截图。

SDK 8.0.423 / Release 下，以 `summary.json` 所列测试源码 SHA 运行修正后的 `R11HistoryTimeNavigationBehaviorTests` 为41/41通过、0失败、0未执行；测试子进程运行于私有 WinSta0 桌面并退出，输入桌面保持 `Default`。完整候选SHA上的根入口 TRX仍须重做。既有WPF图片与当前TRX、控制台和桌面身份hash由本目录的 [`summary.json`](today-marker/summary.json) 唯一维护；原始舍入断言失败留作诊断，最终断言精确匹配DPI下的像素舍入，没有跳过测试或降低产品要求。

### 2026-12-09 候选 `0e4e5224` 门禁诊断

此 SHA 的完整 Windows workflow [#1862](https://github.com/Nikilua/GameSaveCenter/actions/runs/48255008301) 中，基线 job [148134441343](https://github.com/Nikilua/GameSaveCenter/actions/runs/48255008301/job/148134441343) 与 SDK10 job [148134441533](https://github.com/Nikilua/GameSaveCenter/actions/runs/48255008301/job/148134441533) 均因 `CalendarDisplaysTodayAndTheActiveDateWithoutRecreatingTheDayButton` 的 5 个 DPI 样例预期固定 3 DIP、实际 2.667 DIP 而失败；每侧总计 1,679（1,655通过、5失败、19跳过），未执行0。原始 artifact [基线](https://github.com/Nikilua/GameSaveCenter/actions/runs/48255008301/artifacts/16260879505) ZIP SHA-256 `3fb00f0c8ef7090ed08f5ba8f9d77c32c72661777a67314c73642a6d50e7a8a2`、[SDK10](https://github.com/Nikilua/GameSaveCenter/actions/runs/48255008301/artifacts/16261073530) ZIP SHA-256 `97e5ffa23c56b1a37f18e2653b1442a5900c1146753e4b2f045c7cc203c0cfbe` 保留原始 TRX/日志。已将断言修正为按 DPI 核对 WPF 的逐边距像素舍入，当前工作树重新运行 R11 为 41/41；完整新 SHA 门禁待执行。

同一候选的根目录一键入口确实调用了 `GameSaveCenter-Run.cmd`，但入口 exit 1：Release 构建0警告/错误、TRX 2,181（2,111通过、0失败、70跳过）、Worker发布、ZIP/PEXT及六程序集身份生成；随后因为本次启动未传隔离 profile 环境变量而尝试默认 Playnite 扩展目录，在 `GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec.__new-2349d4aa8a374aed9497d5391153bd9b` 安装阶段 Access denied，未完成安装或宿主启动。诊断为 `artifacts/build-diagnostics/20261209T074848566Z-15bd0ddc`；下一轮须通过 `GSC_ISOLATED_PLAYNITE_USER_DATA_DIR`、`GSC_ISOLATED_PLAYNITE_EXECUTABLE`、独立 Worker/TEMP、日志与报告路径重跑，不能把此结果记作入口验收。该目标临时目录现已不存在；失败后没有清理真实 Playnite 数据。

**画廊按钮展示。** 用户说明其真实库没有进度数据。本轮不向真实库播种；清单第15项已有隔离的 9 项合成进度实际 Playnite 操作，按钮及窄窗排序编辑器见[Task15实机图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)。对照该宿主 SHA `870ee4766823b61d1d059f4aae14995c10a5695f` 与当前产品代码 SHA `7afd340cbb3220843fd74794a2394ee22ceca882`，共享 `GscIconOnlyInlineButton` 样式只新增了日历日期格最小高度资源绑定；回顾顺序的三按钮 XAML、命令和 32 DIP 图标按钮模板未变，因此这张实机图可用于展示当前画廊按钮外观。Task15该功能状态为“已有证据满足”。

**验收边界。** 新边距的 WPF 自动化和离屏前后证据已通过；现有实际 Playnite 图仍是旧产品 SHA 的修改前记录。需在修正断言后的最终候选 SHA 上重跑隔离根目录一键入口、可见宿主和基线/SDK10 两个 job；通过前不把离屏截图当作宿主或交付验收。Task18 总项保持“待验及原因”；“今天圆点内缩”在当前自动化/离屏证据范围内为“已实施并验证”，Task15 三按钮实机展示“已有证据满足”。

<a id="task18-final-sha-8110b6e4"></a>
## 2026-12-09 最终产品 SHA：根入口、双 SDK 与隔离宿主复核

**清单场景、已有覆盖与缺口。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：跨本地午夜、切月、空/有档日期筛选、清除、日期格键盘焦点及今天/筛选/有档标记。对照[清单第15项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：760×640 找到第8项、移到第7项、移除后重新预览。圆点已内缩且有 DPI 像素舍入回归和深浅/高对比度离屏前后图；Task15 的9项合成画廊已有实际 Playnite 8→7/移除/重预览证据。本轮没有往真实库播种。

产品 SHA `8110b6e43c4b45efe4df36673b69b9576f8b1ab7` 的根目录 `GameSaveCenter-一键构建安装运行.cmd` 完整退出码为0，并确认调用 `GameSaveCenter-Run.cmd`。SDK 8.0.423 Release 构建0警告、0错误；根入口 TRX 2,181 项（2,111通过、0失败、70跳过，159个 WPF 隔离类完成），没有将跳过计作通过。Worker 发布、ZIP `GameSaveCenter-0.6.73-playnite.zip`、PEXT `GameSaveCenter-0.6.73.pext` 均生成。安装运行 ID `20261209T101016067Z-72fa8180`，profile 为 `.tmp/comfort-task18-root-8110b6e4-profile`，安装版本0.6.73；插件、Core、Contracts、Worker、Worker Core、Worker Contracts 六个程序集版本均为 `0.6.73+8110b6e43c4b45efe4df36673b69b9576f8b1ab7`。安装报告 `artifacts/comfort-task18-root-8110b6e4-install-report.json` SHA-256 `C41B29595EC11F9C33CF33A605632D52B9508E7848ECBCCE1AB55F8F556083A4`。报告记录的首次启动 PID 49992 使用上述隔离 profile；其安装/程序集身份只证明落盘版本，不证明插件已在可见宿主加载。

GitHub Actions [run #1863](https://github.com/Nikilua/GameSaveCenter/actions/runs/48277828431) 绑定该 SHA，基线 job [148212125493](https://github.com/Nikilua/GameSaveCenter/actions/runs/48277828431/job/148212125493) 和 SDK 10.0.401 job [148212125759](https://github.com/Nikilua/GameSaveCenter/actions/runs/48277828431/job/148212125759) 均为 `completed/success`；基线的编译/测试、离屏 Render QA、WPF 静态审查、扩展包与诊断上传步骤均成功。

**隔离宿主实测边界。** 本轮由我在隔离profile内完成首次配置向导后；随后 Playnite 报启动错误并记录 CEF `platform_channel.cc:108` Access denied (0x5)。以同一隔离 profile 的安全模式进入 Playnite 主窗口（PID 51172，第三方扩展禁用），窗口报告可见/响应且非置顶，但 Windows-MCP 的整屏捕获仍全黑，UIA 只列出 `EmptyWindowAutomationPeer`。因此没有看到 GSC 页面，没有证实该 SHA 扩展加载，也没有通过私有管道读取与首页一致的 Worker dashboard；不计作 Task18 实机验收。对 PID 51172 的正常关闭请求已接受，但15秒后仍存活，本轮不强杀，profile 与现场保留。原始启动日志留在该隔离 profile 的 `playnite.log` / `cef.log`，根入口测试分组控制台诊断在 `artifacts/build-diagnostics/20261209T101018266Z-3dd4450b/`。

**画廊按钮当前外观。** Task15实机图仍为[9项合成进度回顾顺序面板](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，展示第3至第8项的圆角 `↑`、`↓`、`×` 图标按钮及8→7操作。源码对照该图宿主 SHA `870ee4766823b61d1d059f4aae14995c10a5695f` 与当前产品 SHA：进度回顾按钮 XAML、命令绑定及共享图标模板没有变化；本轮仅改日历日期格边距与该控件的最小高度资源。因此这张图可直接回答“画廊按钮是什么样子”，状态为“已有证据满足”，不复制第二份截图或实现。

本轮产品 SHA `8110b6e43c4b45efe4df36673b69b9576f8b1ab7` 已在 `origin/main`。清理前 D/C 余量分别为 `9,343,881,216` / `5,151,772,672` 字节。经解析路径、重解析点、Git跟踪、worktree和进程引用检查后，只删除 `.tmp/comfort-task18-root-8110b6e4-build`（1,001文件，逻辑 `277,846,674` 字节）；目标位于仓库 `.tmp`，没有重解析点、跟踪项、worktree或进程引用。删除后路径消失；D盘余量增加 `280,412,160` 字节，C盘余量减少 `622,592` 字节，后者记为卷上其它写入波动，不归因于删除。保留最新 ZIP/PEXT、安装 profile、根入口/CI诊断；profile 的 Playnite PID 51172仍在运行，故不删除当前运行环境。Task18 总项仍“待验及原因”；今天圆点子场景“已实施并验证”，Task15按钮“已有证据满足”，当前SHA带数据可见页面与Worker私有管道读取仍待。Task13冻结验收仍最后。

<a id="task18-final-sha-1b71cdf3"></a>
## 2026-12-10 最终产品 SHA：今天圆点内缩复核

**场景、已有覆盖与缺口。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：切月、筛选有档/空日期、清除、日期格键盘焦点及今天/筛选/有档标记。用户指出圆点仍贴近选框边缘，唯一共享令牌 `GscCalendarTodayMarkerMargin` 从4 DIP调到8 DIP，命令、游戏选框、滚动器、键盘焦点逻辑未改。R11以相同深色980×640视觉树比较4→8 DIP，渲染差异48像素；同批还覆盖深色620×500、浅色1040×700、高对比度620×500离屏画面，并关闭动效。该标记视觉子场景“已实施并验证”，离屏矩阵不代替可见宿主。Task15用户因真实库没有进度数据而看不到按钮；对照[清单第15项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)的9项合成画廊旧SHA实机图仍显示圆角↑/↓/×图标、排序、移除及重预览，当前共享样式/命令/XAML未变，按钮外观子场景“已有证据满足”；未向真实库播种。

**定向验证。** SDK 8.0.423 Release `R11HistoryTimeNavigationBehaviorTests` 41/41通过、0失败、0未执行、进程exit0。TRX、console、布局指标和一轮缺少构建身份的原始诊断只维护于 `today-marker/`：4 DIP与8 DIP同树截图、8 DIP多主题/尺寸截图、`summary-8dip-20261210.json`及其SHA-256索引。初次启动因测试未传`GSC_BUILD_COMMIT`失败，原始诊断已保存；带正确构建身份重跑完整通过，未跳过测试或降低断言。

**最终产品 SHA 门禁。** SHA `1b71cdf3ef1e6e2b09c073ca63bd82f065a3ddcb` 的根目录 `GameSaveCenter-一键构建安装运行.cmd` 实际调用 `GameSaveCenter-Run.cmd`，exit 0。SDK 8.0.423 Release构建0警告/0错误；TRX 2,181项（2,111通过、0失败、70跳过，159个WPF类隔离完成）。Worker win-x64发布，ZIP `artifacts/GameSaveCenter-0.6.73-playnite.zip`、PEXT `artifacts/GameSaveCenter-0.6.73.pext`生成；安装版本0.6.73，六程序集身份为 `0.6.73+1b71cdf3ef1e6e2b09c073ca63bd82f065a3ddcb`。GitHub Actions [run #1867](https://github.com/Nikilua/GameSaveCenter/actions/runs/48356217152) 基线 [job 148490050627](https://github.com/Nikilua/GameSaveCenter/actions/runs/48356217152/job/148490050627) 与SDK10 [job 148490042356](https://github.com/Nikilua/GameSaveCenter/actions/runs/48356217152/job/148490042356) 均completed/success；`origin/main`包含此产品SHA。

**实际宿主边界。** 隔离profile `.tmp/comfort-task18-root-1b71cdf3-profile` 启动时CEF `platform_channel.cc:108` Access denied (0x5)，未呈现当前SHA GSC页面。安装身份正确不证明扩展已在宿主运行；没有可见带数据页面、Worker dashboard或私有pipe读取，因此Task18总体及清除/键盘/有档日期/午夜当前SHA操作均“待验及原因”。用户原始日历图、4→8 DIP离屏差分和旧Task15合成画廊实机图分开记录，未将离屏或旧宿主证据冒充为当前SHA宿主结果。Task13冻结验收仍最后执行。

**本轮8 DIP证据的具体文件。** 同树前后图：[4 DIP 深色980×640](today-marker/r10-calendar-before-4dip-dark-980x640.png) → [8 DIP 深色980×640](today-marker/r10-calendar-after-8dip-dark-980x640.png)；附[8 DIP 深色窄窗620×500](today-marker/r10-calendar-after-8dip-dark-narrow-620x500.png)、[浅色1040×700](today-marker/r10-calendar-after-8dip-light-1040x700.png)、[高对比度620×500](today-marker/r10-calendar-after-8dip-high-contrast-620x500.png)、[R11 TRX](today-marker/r10-task18-calendar-marker.trx)、[测试console](today-marker/r10-task18-calendar-marker-console.txt)、[WPF布局指标](today-marker/r10-calendar-inline-layout-metrics.tsv)、[构建身份初次失败诊断](today-marker/r10-diagnostic-missing-build-identity.txt)和[机器可读汇总/哈希/清理记录](today-marker/summary-8dip-20261210.json)。画廊按钮实机图继续引用[Task15九项合成数据截图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，不重复复制。

**本批清理。** 只删除本轮隔离构建目录 `.tmp/comfort-calendar-marker-r10-20261210`：411个文件、逻辑量32,956,706 B。删除前确认解析绝对路径位于仓库 `.tmp`，路径链和内容均无重解析点、无跟踪文件、非工作树、无对应 Playnite/dotnet/testhost/MSBuild 进程；`Remove-Item -LiteralPath -Recurse -Force` 后路径消失。D盘可用空间从9,108,774,912增至9,142,796,288 B（+34,021,376 B）；C盘保持4,896,346,112 B（变化0）。逻辑删除量与卷空间变化分开记录。保留最新ZIP/PEXT、当前隔离profile及正式构建诊断。

## 2026-12-10 今天标记继续内缩：8→12 DIP

**清单场景、已有覆盖与缺口。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：用户本次仍觉得今天圆点贴近选框边缘。附图与本目录既有[用户截图](today-marker/user-reported-before.png) SHA-256 均为 `212BBC518DB919EBDC723DE5E7084D72D98C727E76C426F4A380D64234C8DBE2`，说明反馈针对同一旧版画面。第15项画廊按钮继续复用同一唯一证据；真实库没有回顾数据，本轮不播种真实 profile。

**可见变化与失败修正。** 初次把 `Margin` 从8增至12 DIP 时，WPF 将圆点的 Margin 计入日期格期望尺寸，今天标记出现后日期格高度从38增至39.33 DIP；原有“标记不改变格高”断言因此有5/41失败，原始 [TRX](today-marker/r11-12dip-first-layout-failure.trx) 保留。修正为保留8 DIP布局边距，并通过共享 `GscCalendarTodayMarkerOffsetTransform` 只在呈现时左移4、下移4 DIP，最终有效上/右间距各为12 DIP。选框、圆点颜色/尺寸、日期命令、游戏选择框、滚动和焦点路径保持不变；日期格高度回到标记显隐前值。

**自动化与离屏对照。** SDK 8.0.423 Release 的 `R11HistoryTimeNavigationBehaviorTests` 最终41/41通过、0失败、0跳过；用 `TranslatePoint` 与 `CompositionTarget.TransformToDevice` 断言同一日期格下8→12 DIP的实际位移，并验证标记出现不改变格高。原始 [最终TRX](today-marker/r11-12dip-final-41of41.trx) 和console保存在同一目录。深色980×640同树前后图及Light、Dark窄窗、高对比度代表图如下；它们来自离屏WPF渲染，不当作Playnite实机：

| 8 DIP前态 | 12 DIP后态 | 浅色 | 深色窄窗 | 高对比度窄窗 |
| --- | --- | --- | --- | --- |
| ![8 DIP 深色前态](today-marker/calendar-r11-before-8dip-dark-980x640.png) | ![12 DIP 深色后态](today-marker/calendar-r11-after-12dip-dark-980x640.png) | [浅色1040×700](today-marker/calendar-r11-after-12dip-light-1040x700.png) | [深色620×500](today-marker/calendar-r11-after-12dip-dark-narrow-620x500.png) | [高对比度620×500](today-marker/calendar-r11-after-12dip-high-contrast-620x500.png) |

图片 SHA-256：8 DIP 深色 `EC8066EFCBB7E0C719F6F8E795E5F31813AD48FBAA82B65BD2652961CB364DA1`；12 DIP 深色 `89BF8D73823B1AD9FFC3D270C17ABCF5368D8A3C1CD69445B3247C317DDD9C99`；浅色 `7ECF279FDAC826E42A9E819FAF42FAF345FE78ECDA2E3A70B27B85F22ADF5D8D`；深色窄窗 `60B5EFF77BC50EFE223E3753420B9CAC891A6E2BB04C4F3B21F05C19641D76E6`；高对比度 `9A92096482E8F3384AB28BE66473FF5AE2E847D465E6751E90309CF00B809951`。

**画廊按钮展示。** 用户说明自己的库没有进度数据。清单第15项已有隔离9项合成数据的真实Playnite截图[after 8→7](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，可看到圆角 `↑`、`↓`、`×` 按钮。与当前源码对照，画廊按钮XAML、命令绑定和共享32 DIP图标模板没有变化，因此“按钮样式展示”登记为“已有证据满足”；没有往真实库添加数据，也没有复制第二份画廊证据。

**交付边界。** 圆点视觉与日期格尺寸自动化/离屏子场景为“已实施并验证”。产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7` 的根入口、安装身份和双SDK CI已经通过；该 SHA 的可见带数据Playnite页面/Worker私有pipe仍未取得，因此Task18整体保持“待验及原因”。Task13冻结验收仍最后执行。

## 2026-12-10 SHA 545180e 最终门禁与可见宿主边界

产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7` 已推送至 `origin/main`。根目录 `GameSaveCenter-一键构建安装运行.cmd` 实际调用 `GameSaveCenter-Run.cmd` 并退出0。SDK 8.0.423 Release构建为0警告/错误；TRX共2,184项（2,114 Passed、0 Failed、70 NotExecuted）。ZIP与PEXT各45,849,099 bytes，隔离安装为 `0.6.73+545180e884abe4b1957bd75fb8f1e56b7123f2a7`，六个程序集身份一致。

GitHub Windows workflow [run #1869](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544) 的基线 job [148623560460](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544/job/148623560460) 与 SDK 10.0.401 job [148623559737](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544/job/148623559737) 均 `completed/success`。最终SHA离屏 Render QA报告保存在本机 `.tmp/comfort-ui-feedback-root-545180e8/render-final/render-qa-report.txt`，430张图、0 `PROBLEM`；这是离屏渲染证据。

根入口启动日志出现 CEF `Access denied (0x5)`。我自行完成隔离profile首次配置；随后Playnite日志确认加载 GSC `0.6.73`。但隔离 PID 52964 无主窗口和窗口句柄，当前没有可见GSC主页；没有观察到Worker，也未读到预期私有管道 `GameSaveCenter.Worker.Isolated.156bbed8c3c04c1faa41a8035fccd315` 的 dashboard。官方正常关闭请求后进程仍存活，未强制结束，profile保留于 `.tmp/comfort-ui-feedback-root-545180e8/profile`。因此 Task1–3 当前SHA合成数据操作/后台新档提示与 Task18 日历实际宿主矩阵仍“待验及原因”。

用户本次日历附件的 SHA-256 与上文 `today-marker/user-reported-before.png` 一致；当前 12 DIP 后态的深色、浅色、窄窗和高对比度离屏图及R11 41/41原始TRX继续由本目录唯一维护。画廊按钮不再重复实现或复制证据：用户真实库没有进度数据，Task15的9项合成Playnite实际截图[移除前后的顺序与按钮](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)仍展示 `↑`、`↓`、`×` 及排序、移除和重预览；相关源码路径未变，故该按钮外观子场景“已有证据满足”。

本批清理仅删除 `.tmp/comfort-ui-feedback-20261210/temp` 的125个文件、逻辑52,299,248 bytes；路径核验、0重解析点、0跟踪文件、非工作树、无文档引用及C/D卷余量变化见[工作日志](../../../../../ai/WORKLOG.md)。保留剩余截图/测试诊断、当前profile、正式构建诊断和最新包。Task13冻结验收仍最后执行。

## 2026-12-10 用户回访：今天标记 12→16 DIP

**对应场景、已有覆盖与缺口。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：切月、筛选空/有档日期、清除、日期格键盘焦点及今天/筛选/有档标记。用户再次指出当日圆点仍贴近日期选框。保留唯一共享令牌 `GscCalendarTodayMarkerMargin=0,8,8,0`，将共享 `GscCalendarTodayMarkerOffsetTransform` 从 `(-4,4)` 调为 `(-8,8)`；布局边距仍为8 DIP、只把绘制位置再向内移4 DIP，因此有效上/右内缩从12增至16 DIP，不增加格高。游戏选框、日期按钮命令、日期格键盘路径和滚动系统未改。Task15画廊排序按钮用[既有9项合成数据可见Playnite图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)展示；当前按钮模板、XAML和命令与该宿主 SHA 相同，真实库不需要播种。

**前后证据与自动化。** `R11HistoryTimeNavigationBehaviorTests` SDK 9.0.302 / Release 定向组41/41通过、0失败、0跳过、exit 0；在同一深色980×640视觉树比较12→16 DIP，并以 `CompositionTarget.TransformToDevice` 计算物理像素位移，日期格高度、选框、焦点和命令断言仍通过。Light 1040×700、Dark窄窗620×500和高对比度620×500也由同一组测试截图。截图来自离屏 `RenderTargetBitmap`，不是实际Playnite宿主图。最终产品 SHA 的根入口、可见宿主和双 SDK CI将在源代码提交后核对，Task18整体目前仍为“待验及原因”；圆点自动化/离屏子场景为“已实施并验证”，画廊按钮外观为“已有证据满足”。

| 场景 | 前态12 DIP | 后态16 DIP |
| --- | --- | --- |
| 深色980×640，同一选中日 | ![12 DIP前态](today-marker/calendar-r11-before-12dip-dark-980x640.png) | ![16 DIP后态](today-marker/calendar-r11-after-16dip-dark-980x640.png) |

其余离屏图与唯一TRX： [浅色1040×700](today-marker/calendar-r11-after-16dip-light-1040x700.png)、[深色窄窗620×500](today-marker/calendar-r11-after-16dip-dark-narrow-620x500.png)、[高对比度620×500](today-marker/calendar-r11-after-16dip-high-contrast-620x500.png)、[R11 41/41 TRX](today-marker/r11-12-to-16dip-final-41of41.trx)。

**视觉基准限制。** 按Demo-first规则核对时，当前checkout不含 `GameSaveCenter.AcrylicFork/src/GameSaveCenter.Playnite/Design/DesignShellView.xaml` 或其他 `DesignShellView.xaml`；本次仅按用户截图微调既有共享标记令牌，并保留生产主题资源。此处没有把缺失的Demo文件说成已检查。

**当前工作树回归身份。** 定向运行的测试程序集元数据为基线 HEAD `7c00f3853c615afb3c25ea16729b02cea369358f`，测试源码包含本节未提交变更；最终提交上的根入口会重新运行R11并验证正式提交身份。隔离输出位于 `.tmp/comfort-task18-marker-16dip-7c00-20261210`，TRX CodeBase仍引用其build目录，根入口和证据归档完成前保留。

## 2026-12-10 12→16 DIP 标记：最终 SHA 门禁与宿主边界

**清单场景与状态。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：跨午夜、切月、筛选空/有档日期、清除、日期格键盘焦点，以及今天/筛选/有档标记。今天圆点有效内缩12→16 DIP的唯一共享实现和41/41定向回归、深浅/窄窗/高对比度离屏前后图见本 README 前一节。圆点子场景“已实施并验证”；Task15画廊↑/↓/×继续引用唯一的9项合成宿主图，按钮外观“已有证据满足”。

**最终产品 SHA 与本地门禁。** SHA 7a2d6343e1689a773b02e406394224d37e074e85 已推送到 origin/main。根目录 GameSaveCenter-一键构建安装运行.cmd 实际调用 GameSaveCenter-Run.cmd，入口自身 exit 0。SDK 8.0.423 Release 构建、测试、Worker win-x64 发布、ZIP和PEXT打包、隔离安装均完成；TRX 2,184项（2,114通过、0失败、70跳过，159个WPF隔离类完成）。安装运行ID 20261210T093424933Z-d72b51aa，Playnite profile 为 .tmp/comfort-task18-root-7a2d6343-20261210/profile，扩展安装版本0.6.73、DLL 0.6.73.0。插件、PluginCore、PluginContracts、Worker、WorkerCore、WorkerContracts六个程序集身份均为 0.6.73+7a2d6343e1689a773b02e406394224d37e074e85。安装报告位于 artifacts/comfort-task18-root-7a2d6343-20261210/install-report.txt；完整分组TRX和诊断见 artifacts/build-diagnostics/20261210T093427113Z-7946356b/。本地包为 artifacts/GameSaveCenter-0.6.73-playnite.zip 与 artifacts/GameSaveCenter-0.6.73.pext。

GitHub Actions [run #1882](https://github.com/Nikilua/GameSaveCenter/actions/runs/48513417482) 精确绑定该SHA：基线job [149037209585](https://github.com/Nikilua/GameSaveCenter/actions/runs/48513417482/job/149037209585) 与 SDK 10.0.401 job [149037209999](https://github.com/Nikilua/GameSaveCenter/actions/runs/48513417482/job/149037209999) 均 completed/success。两个job的编译/测试、离屏QA、静态审查和打包步骤均成功。

**当前 SHA 实际宿主。** 根入口报告记录隔离Playnite PID 13336及独立profile、扩展目录、Worker数据目录和私有管道名，但同一启动日志出现 CEF Crashpad/Mojo platform_channel Access denied (0x5)。之后以相同隔离profile检查时，窗口/PID/UIA将Playnite作为前台目标，而Windows-MCP屏幕图像仍显示Brave；再次从运行对话框启动后仍未获得可见GSC页面。没有当前SHA的带数据主页、Worker dashboard私有管道响应或日历操作证据。对精确隔离profile使用官方 --shutdown 正常退出，helper exit 0，未强制终止。窗口截图与目标句柄的矛盾尚未定位，不将进程存在或安装报告当作可见宿主通过。原始CEF诊断与入口输出保留在上述 artifacts 路径。

**清理与待验。** 本轮没有删除文件；保留最新ZIP/PEXT、构建TRX/诊断和隔离profile以支持复核。Task18最终SHA的当前宿主矩阵仍“待验及原因”；Task13冻结验收仍最后执行。

## 2026-12-10 用户回访：今天圆点右侧 16→24 DIP（候选）

**场景、已有覆盖与缺口。** 对照清单第18项：切月、筛选空/有档日期、清除、日期格键盘焦点，以及今天/筛选/有档标记。用户反馈旧16 DIP圆点仍显得贴右边框。共享布局边距仍为 `0,8,8,0`，只将绘制偏移X从 `-8` 改为 `-16`，Y维持 `8`；所以右侧有效内缩从16增至24 DIP，顶部仍为16 DIP。圆点不下移进入版本计数行，不改变日期格测量高度、游戏选框、按钮命令、键盘焦点或滚动系统。旧16 DIP最终实现有根入口与同SHA双SDK证据；新候选的根入口、安装身份、可见Playnite/Worker和双SDK尚待。

**前后证据与自动化。** 当前工作树候选在 SDK 8.0.423 / Release、隔离 `WinSta0` 非输入桌面运行 R11 `R11HistoryTimeNavigationBehaviorTests`，第二次执行完整命令 exit 0，41/41通过、0失败、0未执行；测试子进程也exit 0，`Default`输入桌面前后不变。首次执行的测试子进程本身41/41通过，但外层记录器把结果写入PowerShell保留变量 `$Host` 后返回1；原始记录留在当前 `.tmp` 中，改用独立变量后未改测试或断言并重跑，以下正式计数取第二次成功运行。相同深色980×640视觉树对照16→24 DIP，Light1040×700、Dark620×500和高对比度620×500同时验证。所有截图均来自离屏WPF视觉树，不是Playnite宿主截图。

| 场景 | 16 DIP基线 | 24 DIP候选 |
| --- | --- | --- |
| 深色980×640，同一选中日 | ![16 DIP基线](today-marker/calendar-r11-after-16dip-dark-980x640.png) | ![24 DIP候选](today-marker/calendar-r11-after-24dip-dark-980x640.png) |

其他离屏图：[浅色1040×700](today-marker/calendar-r11-after-24dip-light-1040x700.png)、[深色窄窗620×500](today-marker/calendar-r11-after-24dip-dark-narrow-620x500.png)、[高对比度620×500](today-marker/calendar-r11-after-24dip-high-contrast-620x500.png)。此候选自动化/离屏子场景“已实施并验证”；完整Task18保持“待验及原因”，直到新SHA的根入口、隔离宿主与基线/SDK10 CI完成。Task15↑/↓/×按钮已有9项合成进度的真实Playnite操作图，真实库无需注入进度数据；引用唯一截图[8→7/移除/重预览](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，按钮子场景“已有证据满足”。Task13冻结验收仍最后执行。

## 2026-12-10 最终产品 SHA d9765725：24 DIP 与完整门禁

**清单场景、前后证据与已有覆盖。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：日历标记、跨月、日期筛选/清除、键盘焦点与跨午夜；当前唯一绘制偏移使今天圆点有效右侧内缩24 DIP、顶部16 DIP。R11 `R11HistoryTimeNavigationBehaviorTests` 41/41通过、0失败、0未执行；深色980×640同树16→24 DIP前后图以及浅色1040×700、深色窄窗620×500、高对比度620×500离屏证据见上一节的 `today-marker/`。圆点子场景“已实施并验证”，这些图不冒充Playnite实机。第15项进度画廊按钮外观复用[9项合成数据的实际Playnite操作图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)：↑/↓/×、排序、移除和重预览均可见；当前按钮XAML/命令/共享图标模板未变，状态“已有证据满足”，未向真实库播种。

**最终 SHA 本地门禁与安装身份。** 产品 SHA `d976572588be93bda962a74082a775b1915e7c7f` 已在 `origin/main`。首轮入口误用了默认 Playnite profile，安装步骤在复制前因访问拒绝退出；唯一事务记录 `artifacts/install-attempts/17bd7fe5119647c192ab4293e970752f.json` 显示临时目标和已有扩展均未被创建/改写。随后将Playnite用户数据、构建输出、测试临时目录、运行日志和报告分别设为仓库 `.tmp`/`artifacts` 隔离路径，实际重跑根目录 `GameSaveCenter-一键构建安装运行.cmd`；确认它调用 `GameSaveCenter-Run.cmd`，入口自身exit 0。Run ID `20261210T122135976Z-340c25f2`，诊断 `artifacts/build-diagnostics/20261210T122138020Z-eeae9355/`，安装报告 `artifacts/comfort-task18-root-d9765725-retry2-install-report.txt`。SDK 8.0.423 Release构建0警告/0错误；TRX共2,184项（2,114 Passed、0 Failed、70 Skipped/NotExecuted，159个WPF隔离类已完成）。Worker win-x64发布、ZIP和PEXT均为45,849,099字节；隔离安装版本0.6.73，DLL文件版本0.6.73.0。插件、Core、Contracts、Worker、Worker.Core、Worker.Contracts六程序集身份均为 `0.6.73+d976572588be93bda962a74082a775b1915e7c7f`。隔离profile为 `.tmp/comfort-task18-root-d9765725-profile-retry2`，专属Worker数据目录和私有管道写入安装报告。

**精确 SHA CI。** GitHub Actions [run #1884](https://github.com/Nikilua/GameSaveCenter/actions/runs/48537465539) 已 `completed/success`；[基线SDK job 149120491496](https://github.com/Nikilua/GameSaveCenter/actions/runs/48537465539/job/149120491496) 与 [SDK 10.0.401 job 149120492160](https://github.com/Nikilua/GameSaveCenter/actions/runs/48537465539/job/149120492160) 均成功，链接绑定本节产品SHA。

**可见宿主缺口。** 隔离Playnite使用上述独立profile，PID 16516；`playnite.log`确认启动目录 `D:\software\Playnite`。CEF日志在主窗口出现前报告 `mojo::public::cpp::platform_channel.cc:108` Access denied (0x5) 和Crashpad错误。没有可见GSC主页、Worker响应或私有管道 `dashboard.get`，所以安装成功不等于扩展已运行。Windows-MCP随后截图显示用户Brave浏览器，未据此进行宿主输入；根入口启动的Playnite/Worker此后均不存活。保留隔离profile和原始日志。Task18整体仍“待验及原因”；Task1–3当前SHA带数据与后台GameStopped提示场景同样仍待。Task13冻结验收仍最后执行。

**空间与清理。** 正确重试前C/D可用 `6,131,486,720 / 24,694,755,328` B；根入口结束后 `6,114,500,608 / 24,283,774,976` B。此批没有删除文件，逻辑删除0 B；卷变化分别为 −16,986,112 / −410,980,352 B，不计作清理回收。保留ZIP/PEXT、隔离profile、CEF日志、根入口/TRX诊断与失败安装事务；其它未跟踪审计输出未触碰。

## 2026-12-11 用户回访：今天圆点继续内收（24→32 DIP）

**清单场景、已有覆盖与缺口。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：今天标记、切月、筛选空/有档日期、清除与日期格键盘焦点。用户本轮图片 SHA-256 `212BBC518DB919EBDC723DE5E7084D72D98C727E76C426F4A380D64234C8DBE2` 与本目录 `today-marker/user-reported-before.png` 完全相同；该图是此前边距较小的截图，不能证明当前已安装版本。d976 源已将右侧有效内缩调至24 DIP，本候选再按本轮反馈加到32 DIP。视觉基准复核了独立 Demo checkout `D:\workplace\github\GameSaveCenter.AcrylicFork`（HEAD `b09cba6a32bb9d18bf44e71d93ce242dcea17869`，工作树干净）的 DesignShell、页面、共享令牌和浅/深色资源；Demo 没有日历控件，故继续修正生产日历唯一共享令牌。

**实现与前后证据。** `GscCalendarTodayMarkerOffsetTransform.X` 从 -16 改为 -24；原 `Margin=0,8,8,0` 保持不变，右侧有效内缩24→32 DIP、顶部16 DIP不变，不增加日期格测量高度，不改游戏选框、日期命令、焦点或滚动。`today-marker/r12-24-to-32dip-20261211/` 保存同一 WPF 视觉树的24/32 DIP深色980×640、浅色1040×700、深色窄窗620×500及高对比度620×500对照图和哈希摘要。以上属于自动化/离屏证据，不是 Playnite 实机截图。

SDK 8.0.423 Release 定向组 `R11HistoryTimeNavigationBehaviorTests` 共41项，41通过、0失败、0跳过，exit 0；候选构建身份为提交前 HEAD `9b339cc8b30b54d04fc53e428aa5ffad607d1f19`，最终产品 SHA 仍待根入口复核。首次运行忘记注入 `GSC_BUILD_COMMIT`，40通过/1失败；失败为测试仓库身份保护，不是日历断言。原始 TRX 保留在 `.tmp/comfort-calendar-marker-r12-d9765725/sdk8-isolated/results/R12CalendarMarker-sdk8.trx`，补足身份后的成功 TRX 保留在同目录 `results-identity-fixed/`。`python scripts/validate-source.py .` 通过；WPF 静态检查0 error、31 warning、207 info，未报告本次令牌的 error。

**实机、画廊与验收状态。** Windows-MCP 当前能识别默认桌面和 Playnite 任务栏项，但屏幕图像为黑屏，没拿到当前 SHA 的可见 GSC 日历或 Worker 私有管道证据；Task18 整体仍“待验及原因”。Task15 的按钮外观“已有证据满足”，继续复用[9项合成记录的实际 Playnite 图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，图中可见↑/↓/×；真实库没有进度数据，本轮没有播种或写入。最终候选根目录一键入口、安装身份/六程序集和该 SHA 的两个 CI job 尚待执行，因此不标记产品交付完成；Task13冻结验收仍最后。

**本轮空间与清理。** SDK8定向测试输出和失败/成功TRX继续保留在上述隔离 `.tmp`，供最终根入口复用核对。官方SDK元数据下载因传输EOF未产生文件；专用空目录经路径、重解析点、Git跟踪、工作树审计后删除，逻辑删除0 B，删除前后 C/D 卷余量不变。保留当前 Playnite 隔离运行现场及其诊断，不清理其他任务输出。

## 2026-12-11 SHA 17324e4f：32 DIP最终门禁与当前宿主

**场景、前态与本批状态。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#看图与阅读)，覆盖本地今天圆点、切月、有档/空档日期筛选、清除和日期格键盘焦点。用户反馈前态圆点仍贴近格边；共享 `GscCalendarTodayMarkerOffsetTransform.X` 从 -16 改为 -24，令有效右侧内缩24→32 DIP，顶部16 DIP不变。圆点尺寸/色彩、日期格测量高度、游戏选框、真实命令、焦点和滚动系统未改。相同视觉树的24/32 DIP深色980×640前后图，以及浅色1040×700、窄窗620×500、高对比度620×500矩阵在 `today-marker/r12-24-to-32dip-20261211/`；R11定向测试41/41通过、0失败/跳过。圆点子场景“已实施并验证”。

用户附图与既有 `today-marker/user-reported-before.png` SHA-256 相同；该图只作用户前态，不冒充新SHA宿主。当前候选的可见深色Playnite后态为[visible-playnite-dark-calendar-32dip-17324e4f.png](today-marker/r12-24-to-32dip-20261211/visible-playnite-dark-calendar-32dip-17324e4f.png)，SHA-256 `D236748C99547E1E14A4A191DD6FC18CC39C43562F8E8BDC1EC65998DFB13C8B`。这张图显示所选当天圆点在日期单元格内、离右缘更远；它是实际可见宿主证据，不是RenderHarness图。浅色模式切换时，UI树快照显示相同日历与内缩圆点，但后续保存图像为黑帧，故没有登记第二张浅色截图；浅色/窄窗/高对比度离屏图仍不能替代浅色宿主证据。

**Task15按钮已有证据。** 对照[清单第15项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#看图与阅读)：用户真实库没有画廊数据，所以当前页面不能自然触发排序/移除控件。复用唯一的[9项合成进度Playnite实机图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，图中可直接看到 `↑`、`↓`、`×`、排序和移除后的重新预览。当前按钮XAML、命令和共享图标模板与该宿主版本相同，外观子场景“已有证据满足”；没有给真实库播种，也没有复制第二份证据。

**最终产品门禁。** 产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 位于 `origin/main`。根目录 `GameSaveCenter-一键构建安装运行.cmd` 实际调用 `GameSaveCenter-Run.cmd`，入口自身退出0；Release构建0警告/错误。完整TRX为2,184项（2,114通过、0失败、70跳过/NotExecuted；159个WPF隔离类完成）。Core 157/157通过；Worker 445项（444通过、0失败、1跳过）。Worker win-x64发布、ZIP/PEXT（各45,849,137 bytes）和隔离安装完成，清单/DLL版本0.6.73/0.6.73.0。插件、PluginCore、PluginContracts、Worker、WorkerCore、WorkerContracts六个程序集ProductVersion均为 `0.6.73+17324e4fbfda66d7ea4254f8d3b3291ea659cd72`；逐项哈希及安装路径见 `artifacts/comfort-task18-root-17324e4f-20261211-01/install-report.txt`。运行ID `20261210T174333838Z-07364787`；构建/TRX诊断目录 `artifacts/build-diagnostics/20261210T174335820Z-5ed740e4/`。首次根入口拉起Playnite的CEF日志留有Crashpad/Mojo Access denied；我在同一隔离profile自行完成安全模式恢复/首次配置（所有库集成保持未选），随后手动启动该安装版本，未导入真实库。

**当前宿主覆盖与限制。** 该profile `.tmp/comfort-task18-root-17324e4f-20261211-01/profile` 内由合成seeder添加64/64款游戏；可见Playnite主窗口PID 36432，Worker PID 18744从同profile的扩展目录运行，主页状态“Worker · 正常”，当前选择 `GSC Audit Synthetic 001`。本月0个存档版本，因此本轮没有有档日期标记/备份数据；隔离Worker私有pipe存在，但没有保存单独的 `dashboard.get` 响应。窄窗、日期格键盘和减少动效的实际宿主覆盖尚缺；Task18总项仍“待验及原因”，不能由同SHA门禁和一张日历图替代完整场景。自动化/离屏/实际宿主三类证据分开保留。

GitHub Actions Windows workflow [run #1890](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234) 对应精确SHA：基线SDK job [149353278424](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353278424) 和SDK 10.0.401 job [149353279478](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353279478) 均 `completed/success`，构建、测试、离屏QA、WPF静态审查、扩展包步骤成功。

Task18总项保持“待验及原因”：当前SHA宿主没有归档版本可验证有档日期；清除、日期格键盘、窄窗和减少动效的实际宿主操作尚未完成。后续继续清单第1–3项的隔离带数据宿主与后台GameStopped新档提示，Task13冻结验收最后执行。

**本批清理。** 只删除本根入口创建、已被新包取代且不被profile/进程/文档引用的 `.tmp/comfort-task18-root-17324e4f-20261211-01/previous-package/`：路径在仓库`.tmp`内、链与内容0重解析点、0跟踪文件、非工作树、0进程/文档引用。删除241个文件、逻辑203,786,054 bytes；目标消失，C盘余量变化0 B，D盘增加204,374,016 B。保留最新ZIP/PEXT、当前profile、安装版本及原始启动/构建/TRX诊断。清理前/后C/D余量分别为5,776,265,216 / 23,163,510,784 B和5,776,265,216 / 23,367,884,800 B。

## 2026-12-11 用户复报：今天圆点轻微内移（36/16 DIP候选）

**清单场景与前后观察。** 对照第18项“日历显示今天、所选日期和筛选范围，日期格可用键盘选择，窄窗及不同主题下不遮挡”。用户截图中的当天圆点贴近日期格右上角。本候选只调整共享 `GscCalendarTodayMarkerOffsetTransform`：原值 X=-24/Y=8，改为 X=-28/Y=8；连同原有8 DIP右/上Margin，右侧有效内缩从32增至36 DIP，顶部仍为16 DIP。圆点仍5×5 DIP，日期格最小高度仍30 DIP；选择边框、日期命令、键盘焦点、游戏选框和滚动系统不变，布局测量不变。

**自动化与离屏前后证据。** SDK 8.0.423 Release 定向运行 `R11HistoryTimeNavigationBehaviorTests.CalendarDisplaysTodayAndTheActiveDateWithoutRecreatingTheDayButton` 为5/5通过、0失败、0跳过。测试新增对日期按钮矩形的包含与至少1 DIP边距断言，覆盖深色620×500、深色高对比度620×500、深色980×640、浅色980×640及浅色1040×700；方向键行为和日格高度断言仍在同一测试中。唯一结果与对照图位于 `today-marker/r17-36x16-20261211/`，包括32/16 DIP与36/16 DIP前后图。它们是离屏WPF自动化证据，不能代表Playnite实际宿主截图。`python scripts/validate-source.py .` 与 `git diff --check` 通过。

**最终 SHA、根入口与 CI。** 产品 SHA `6d5a6717a59739e07652e5a071f01ecaacad2e75` 已推送，`origin/main` 已包含该提交。实际运行根目录 `GameSaveCenter-一键构建安装运行.cmd`，入口 exit 0；仓库脚本确认并运行 `GameSaveCenter-Run.cmd`。Release 构建0警告/错误；TRX共2,184项（2,114 Passed、0 Failed、70 Skipped/NotExecuted；159个WPF隔离类运行），Core 157/157、Playnite 558/587（29跳过）、Worker 444/445（1跳过）、WPF隔离组955/995（40跳过）。Task18相关根TRX `R11HistoryTimeNavigationBehaviorTests` 为41/41；定向离屏用例仍为5/5。Worker win-x64发布成功，ZIP与PEXT各45,849,027字节，隔离安装清单/DLL版本0.6.73/0.6.73.0。插件、Core、Contracts、Worker、WorkerCore、WorkerContracts六个程序集的ProductVersion均为 `0.6.73+6d5a6717a59739e07652e5a071f01ecaacad2e75`。原始日志与报告仅在本机 `artifacts/one-click-install.log`、`artifacts/comfort-task18-root-6d5a6717-20261211-install-report.txt` 和 `artifacts/build-diagnostics/20261211T050630881Z-26ac155b/summary.json`。

Windows workflow [run #1908](https://github.com/Nikilua/GameSaveCenter/actions/runs/48717869664) 的基线 job [149756760071](https://github.com/Nikilua/GameSaveCenter/actions/runs/48717869664/job/149756760071) 与 SDK 10.0.401 job [149756759865](https://github.com/Nikilua/GameSaveCenter/actions/runs/48717869664/job/149756759865) 均 `completed/success`。以上门禁绑定产品 SHA `6d5a6717a59739e07652e5a071f01ecaacad2e75`。根入口进程报告只证明它启动了隔离 Playnite，不能代替主页/Worker响应：根 profile `.tmp/task18-root-6d5a6717-20261211/profile` 的 `cef.log` 记录 Mojo `platform_channel.cc:108 Access denied (0x5)`，`playnite.log` 另有 GPU 厂商 WMI 拒绝访问；入口最终仍返回0，但退出后没有 Worker进程或私有 pipe/dashboard 响应。脚本前置检查也留有 `Get-CimInstance` 拒绝访问诊断，未导致根入口失败。

**当前宿主与状态。** 根入口进程的CEF Mojo `Access denied (0x5)` 后没有Worker pipe/dashboard响应。另建隔离profile `.tmp/comfort-task18-visible-6d5a6717-20261211/profile`，从本SHA已验证安装复制扩展，Worker数据目录在该profile的`GameSaveCenter`，唯一pipe为 `GameSaveCenter.Worker.Isolated.UiComfort6d5a6717a59739e07652e5a071f01ecaacad2e75`。Playnite首次配置窗口关闭后，`playnite.log`记录GameSaveCenter 0.6.73加载及主窗显示；Worker PID 36328从同profile扩展目录启动，`worker-launch.log`身份与6d5 SHA一致。Windows-MCP将目标PID对应的Playnite主窗恢复到前台后，内容区为黑帧；本次没有发送私有dashboard请求，也没有播种游戏/存档/媒体或执行备份、恢复。CEF本轮另有GPU设备/驱动读取失败，细节、进程身份和正常关闭过程只在[Task1–3唯一宿主记录](../task-01-03-current-host-a457-20261210/README.md#2026-12-11-6d5a6717-首次配置后的宿主复核)维护，避免复制诊断。官方shutdown helper exit0后Playnite/Worker均退出，profile保留。此前48/24 DIP候选在窄窗裁切，最终36/16 DIP自动化/离屏结果仍不能冒充可见宿主验收。Task15按钮外观“已有证据满足”，复用唯一[9项合成Playnite实机图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)。Task18总项仍因标记实机、筛选/清除、日期格键盘、跨午夜/减少动效和当前宿主证据不足记“待验及原因”。Task13冻结验收仍最后执行。

**本批清理与空间。** 没有删除文件：保留最新 ZIP/PEXT、6d5a根构建/TRX/CEF原始诊断、根入口profile，以及当前启动的隔离profile/PID 38576；未触碰其他任务的未跟踪证据。逻辑删除0 B。profile启动后、文档验证前C盘可用空间 `5,402,714,112 B`、D盘 `21,984,669,696 B`；批次结束复核为C盘 `5,390,581,760 B`、D盘 `20,348,628,992 B`。这期间没有本批文件删除，卷余量变化未归因给本批操作。

## 2026-12-11 同 SHA 可见日历

产品 SHA 069b579133e02505f286e3bd8b8dd426aab86502 的深色隔离 Playnite 实测打开历史日历并点击今天。选择框与今天圆点同时可辨，圆点位于框内。两款合成游戏无历史版本，本次覆盖今天标记与空日选择。有档日、清除、跨午夜、键盘及其它展示条件仍待实机验证，Task18 整项“待验及原因”。同 SHA 根 TRX 的 R11 41/41 通过。 [今天选中实机图](calendar-dark-selected-069b5791.png)。

## 2026-12-14 今天圆点 40×20 DIP 候选与断言修正

**清单场景、已有覆盖与缺口。** 对照第18项今天标记、切月、空/有档日期、清除范围、键盘选择及不同窗口下的可辨识度。用户新截图显示圆点仍紧靠日期格右上角。共享 `GscCalendarTodayMarkerOffsetTransform` 已由X=-28/Y=8改为X=-32/Y=12；结合保留的Margin `0,8,8,0`，有效右/上内缩由36/16增至40/20 DIP，圆点仍5×5 DIP、日期格最小高度仍30 DIP。真实命令、焦点、游戏选框、日历滚动与主题令牌未改。Task15按钮外观已有证据满足，仍只引用[9项合成Playnite截图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，未向真实库加入数据。

**失败原因与保留诊断。** 产品偏移先在 `a8baba26cb71121a66e20887af8cf85543a6c477` 提交。该SHA根入口运行期间文档并行提交推进HEAD到 `cc63aa71ddfb922522b1bb1541109f848a550a75`，身份守卫正确拒绝混合SHA测试。随后cc63根入口在WPF隔离类99/159时exit 1：TRX截至该处1680项、1644通过、5失败、31跳过；R11为36/41。5个失败均来自新增断言把20 DIP顶部内缩错误比较成底部内缩，不是页面布局失败。完整TRX位于 `../../../../../../artifacts/build-diagnostics/20261214T015456258Z-d8a17019/tests/wpf.R11HistoryTimeNavigationBehaviorTests/wpf.R11HistoryTimeNavigationBehaviorTests.trx`，根入口原始日志SHA256 `8AC4F671D2F1155B721AF8F90DBA77ED789C496F368D00AEE2C5E6DFDDA1FB16` 保存在同诊断目录 `root-entry-cc63.log`。GitHub #1916 两SDK job及#1917两job均因测试失败结束；#1917 SDK10另出现 `CallerCancellationOfFilteredHistoryReadSendsWorkerCancelRequest` 超时诊断，需在修复SHA复核。

**修正后候选检查（尚非最终SHA交付）。** R11断言现在分别检查右侧40 DIP、顶部20 DIP，并要求圆点至少留1 DIP底部空间，保留日格内边界和30 DIP高度断言。SDK8.0.423 Release只跑 `CalendarDisplaysTodayAndTheActiveDateWithoutRecreatingTheDayButton`，5/5通过、0失败、0跳过；运行于隐藏桌面 `WinSta0\GscR18Retry3_c19e031cd104477ba6971d7aeb85127a`，输入桌面前后均为Default。测试程序集元数据绑定cc63 HEAD，但本地已包含尚未提交的断言改正，故这只是定向候选证据。源码校验通过；WPF静态扫描0错误/36 warnings/241 info；7页×5窗口的render-qa在隔离桌面完成、报告`render-qa OK`且无`PROBLEM`。自动化与离屏图不能替代实际Playnite宿主截图。

**候选SHA及门禁。** 产品/Demo合并候选 `574096b1ca4632c11fc1e79adef140f19e8563e6` 的根入口事务 `20261214T033313644Z-112fdbd0` 在该SHA结束并返回0，根日志 `.tmp/orbit-gate.log` 显示调用 `GameSaveCenter-Run.cmd` 后 `[OK] Build, verification, installation and Playnite startup completed.`。精确SHA摘要 `artifacts/build-diagnostics/20261214T033315764Z-504a728e/summary.json`：TRX 2,185项（2,127通过、0失败、58跳过/未执行），159个WPF隔离类运行；发布、ZIP/PEXT、隔离安装版本0.6.73与六程序集身份均为 `0.6.73+574096b1ca4632c11fc1e79adef140f19e8563e6`。ZIP/PEXT各45,849,120字节。该根事务由并行Orbit样机任务运行，计入同SHA构建/测试/安装门禁，不计作本任务独立的可见宿主操作或Worker读取。Windows workflow [#1921](https://github.com/Nikilua/GameSaveCenter/actions/runs/49205962646) completed/success；基线job [151374271427](https://github.com/Nikilua/GameSaveCenter/actions/runs/49205962646/job/151374271427) 和SDK10 job [151374271075](https://github.com/Nikilua/GameSaveCenter/actions/runs/49205962646/job/151374271075) 均completed/success。

**当前HEAD复核与状态。** 更新Demo后的HEAD `dec4576c9d7fc01b8f3734f9f67d8778ac129c76` 根入口Run ID `20261214T054409931Z-508fe770` 的构建/测试阶段通过，TRX 2,185项（2,127通过、0失败、58跳过/未执行），159个WPF隔离类；打包阶段因三份未提交文档触发工作树保护并exit 1，没有完成发布、ZIP/PEXT、安装或启动。摘要及保留的入口console/日志位于 `artifacts/build-diagnostics/20261214T054412226Z-3f5d98a6/`；提交文档后在新干净SHA重跑完整入口与双SDK CI。圆点几何自动化“已实施并验证”；Task15的↑/↓/×、合成9项排序/删除/重预览“已有证据满足”，复用唯一[实际Playnite截图](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)。当前屏幕是Demo UI Preview而非Playnite，没有本任务40×20可见图或私有Worker响应；40×20实际宿主、有档日/清除/键盘/跨午夜/浅色/窄窗/减少动效及Task18总体仍“待验及原因”。Task1–3隔离合成主页和GameStopped提示也未由Orbit根门禁覆盖。旧36/16、32/16截图不当作40/20后态；Task13冻结验收最后执行。

## 2026-12-14 当前产品 SHA 7e7d8be8 回归与宿主边界

用户指出日期格“今天”圆点靠近选框边缘。当前共享 `GscCalendarTodayMarkerOffsetTransform` 有效右/上内缩为40/20 DIP；圆点保持5×5 DIP、日期格保持30 DIP。根构建测试程序集的 `R11HistoryTimeNavigationBehaviorTests.CalendarDisplaysTodayAndTheActiveDateWithoutRecreatingTheDayButton` 在SDK 8.0.423 / VSTest17.11.1下5/5通过，0失败/0跳过；程序集 `GscBuildCommit` 为 `7e7d8be83d96c924b8457f1b7825f65915539d9a`。原始TRX与身份摘要分别见[current-SHA测试结果](today-marker/current-7e7d8be-20261214/summary.json)和[TRX](today-marker/current-7e7d8be-20261214/R11CalendarTodayInset-current-7e7d8be.trx)。这是WPF自动化证据，不冒充屏幕后态。

同SHA根入口 exit 0，TRX 2,185（2,127通过/0失败/58跳过），安装、发布、ZIP/PEXT与六程序集身份成功。Windows workflow [#1923](https://github.com/Nikilua/GameSaveCenter/actions/runs/49228008884) 基线job [151444945396](https://github.com/Nikilua/GameSaveCenter/actions/runs/49228008884/job/151444945396) 与SDK10 job [151444944909](https://github.com/Nikilua/GameSaveCenter/actions/runs/49228008884/job/151444944909) 均completed/success。

可见隔离Playnite当前SHA历史页屏幕只展示历史版本，未打开日历；Windows自动审查将ChatGPT判为前台并拒绝后续点击。因此本轮没有当前SHA 40/20 DIP圆点可见图，有档日、清除、键盘、切月、窄窗/浅色/减少动效的宿主核对仍缺。历史32/16 DIP图不作当前几何后态。圆点子场景自动化“已实施并验证”，Task18整体“待验及原因”，Task13仍最后。

## 2026-12-15 用户日历反馈：锚定浮层候选

**场景、已有覆盖与缺口。** 对照清单第18项的日期过滤和今天标记；用户最新反馈指出“今天”圆点需再离开边框、日历占据整行造成空白，并希望选择器悬浮显示。共享圆点40/20 DIP有效内缩是前一候选已有实现，本批保留5×5 DIP点、30 DIP日期格、真实日期命令、键盘焦点与页面滚动系统。新增候选把日历卡片挂在表格内的测量中性Canvas层、锚定“日历”按钮，并复用 `GscRedesignFloatingPickerCard` 主题样式；仅当浮层超出视口时，临时增加页底可滚动范围，关闭后立即复原。点击日历外的页面区域关闭浮层，含切换上方标签页。

**可前后对比的结果。** 唯一对照图和测量位于本目录 `floating-20261215/`。在浅色980×640 DIP离屏对比中，旧整行日历宽620.7 DIP，新卡片380 DIP（缩窄约39%）；历史表格在表格框内起始位置从702.7变为372 DIP，日历开启不会把表格整体向下推。620×500窄窗下卡片宽372.7 DIP，受七列日期布局所需宽度限制；浮层完整落在410 DIP页视口内，触发按钮也仍可见。候选修改后深色、浅色、高对比度和1040×700宽窗均有离屏整页PNG，测试模型含当前日期、有档日和空日，不是实际Playnite库。另保存产品SHA `7e7d8be8` 的真实隔离Playnite深色前态：日期日历全宽嵌入内容流，历史表格被推到视口下方；今天点和12月14日的归档数可见，窗口底栏显示Worker正常。该profile含同名游戏映射瑕疵（见Task1–3唯一README），故截图仅作为日历布局外观证据，不用于A/B归档正确性判断。

**候选回归。** SDK 8.0.423 / VSTest 17.11.1 对 `CalendarDisplaysTodayAndTheActiveDateWithoutRecreatingTheDayButton`、`CalendarEscapeRestoresFocusToTheEnabledToggle`、`CalendarPanelStaysCollapsedWhenOpenStateIsUnavailable` 运行11项：11通过、0失败、0跳过。覆盖深浅/高对比度、620×500 / 980×640 / 1040×700、今天圆点落在日期格内、日期方向键、筛选日期、Escape回焦、页内与其他标签区域点击关闭、浮层完整可见，以及关闭后历史表格位置与临时滚动空间复原。`scripts/render-qa.ps1` 候选渲染报告无`PROBLEM`（356张离屏PNG，`OffscreenRenderHarness`，输入桌面仍为Default）；报告注明测试时工作树有改动且基于 `1e601303a611af877e4d98f31b0ff1ebcb5d2b6a`，不算最终SHA门禁。原始TRX、完整TSV、render QA报告见该目录。当前根窗口已从黑帧恢复，实际保存了 `7e7d8be8` 旧布局前态，但候选浮层仍未在最终安装版本的可见Playnite中复核。当前是基于 `1e601303a611af877e4d98f31b0ff1ebcb5d2b6a` 的未提交候选；最终SHA的根入口、安装/六程序集、实际Playnite/Worker和Windows基线SDK+SDK10工作流尚未运行，因此不得将本候选标成产品交付完成。Task18总体“待验及原因”，Task15排序/删除按钮继续“已有证据满足”，复用本README前述9项合成Playnite截图；Task13仍最后。

![浮层修改前：浅色980×640离屏](floating-20261215/before-light-980x640-offscreen.png)

![旧布局：SHA 7e7d8be8 深色隔离Playnite实际宿主](floating-20261215/actual-host-inflow-calendar-7e7d8be-dark-20261215.png)

![浮层修改后：浅色980×640离屏](floating-20261215/after-light-980x640-offscreen.png)

![浮层修改后：深色窄窗620×500离屏](floating-20261215/after-dark-620x500-offscreen.png)

![高对比度窄窗620×500离屏](floating-20261215/after-high-contrast-620x500-offscreen.png)

## 2026-12-15 最终 SHA 652dcc03：可见 Playnite 浮层复核

**场景与已有覆盖。** 对照[清单第18项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：今天/筛选标记、日期筛选浮层、窄窗布局与键盘关闭。最终产品 SHA `652dcc0340caef524f919756a5a1fd875ba9922b` 的实际隔离 Playnite 中，存档中心选中 `GSC Audit Synthetic 001` 后打开日历；深色宿主图显示日历锚定“日历”按钮、浮在工具栏右侧，历史表格没有随日历展开而被整行推下。当前游戏为0个存档版本，卡片如实显示“本月没有存档版本”；因此此图只证明空数据浮层和今天点，不证明有存档日期的筛选结果。

| 实际 Playnite 操作 | 宿主窗口物理尺寸 | 观察结果 |
| --- | ---: | --- |
| 打开日历 | 2040×1350 px | 浮层完整显示；12月15日今天点与选中框分离，日期格高度未变。截图为屏幕捕获缩小50%后的宿主裁图：[宽窗实机图](floating-20261215/actual-host-floating-calendar-652dcc03-dark-wide.png)。 |
| 把窗口缩至窄宽后打开日历 | 1051×1350 px | 工具栏换行并启用页内滚动；浮层、月份及日期网格仍完整落在视口内。截图缩小50%：[窄窗实机图](floating-20261215/actual-host-floating-calendar-652dcc03-dark-narrow.png)。随后已恢复2040×1350 px。 |
| 按 Escape 关闭 | 2040×1350 px | 浮层关闭，焦点框留在“日历”按钮：[键盘实机图](floating-20261215/actual-host-calendar-escape-focus-652dcc03.png)。 |

这些图片来自屏幕捕获中的可见 Playnite 页面，不是 `PrintWindow` 离屏图或 `RenderTargetBitmap`；Playnite窗口尺寸由Windows-MCP UIA快照读取。Worker私有管道 `GameSaveCenter.Worker.Isolated.df0ce86dc05c4cf6909b4eace91be1fe` 的只读 `system.handshake` 和 `dashboard.get` 均成功；handshake返回 `0.6.73+652dcc0340caef524f919756a5a1fd875ba9922b`，dashboard显示2款合成游戏，Worker健康。profile为 `.tmp/comfort-task18-root-652dcc03-20261215/profile`，没有触碰真实游戏库。

**自动化与未覆盖范围。** 最终源 SHA 的 SDK 8.0.423 R11 浮层定向回归11/11通过、0失败、0跳过；覆盖Light/Dark/高对比度、620×500/980×640/1040×700、日期键盘和关闭行为。这里是WPF自动化/离屏矩阵，减少动效也只在自动化条件中验证；本轮实际Playnite只检查深色。当前合成库没有任何存档版本，故“点有存档日期筛选”“清除范围”“跨午夜有效日期”继续“待验及原因”，Task18总体“待验及原因”。浮层布局与40×20 DIP今天标记子场景为“已实施并验证”。Task15画廊排序按钮继续“已有证据满足”，唯一9项合成Playnite图仍见[Task15记录](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)，不另造第二份按钮证据。

**最终产品门禁。** 根目录 `GameSaveCenter-一键构建安装运行.cmd` 在该产品 SHA 实际调用 `GameSaveCenter-Run.cmd` 并退出0；SDK 8.0.423构建/发布/ZIP/PEXT/隔离安装与六个程序集身份均对应 `0.6.73+652dcc0340caef524f919756a5a1fd875ba9922b`。完整入口报告为 `artifacts/comfort-task18-root-652dcc03-20261215-report.txt`，TRX 2,185项（2,115通过、0失败、70跳过/未执行）。Windows workflow [#1925](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241) 的基线SDK job [151851370474](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241/job/151851370474) 与SDK 10 job [151851371111](https://github.com/Nikilua/GameSaveCenter/actions/runs/49345303241/job/151851371111) 均 `completed/success`。提交已推送 `origin/main`；本节仅归档后续实机证据和文档，不改产品代码，不重复完整入口或CI。
