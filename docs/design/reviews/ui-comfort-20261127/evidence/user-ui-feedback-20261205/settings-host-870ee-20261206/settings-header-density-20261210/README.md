# 设置页默认恢复入口紧凑化（2026-12-10）

## 场景、已有覆盖与缺口

对应用户图三：设置窗口应与 Playnite 插件页面协调，首屏给设置字段留出空间。主题/背景同步与 Owner 尺寸跟随已由早期可见合成宿主覆盖；搜索占位/清除和七个路径字段堆叠也各有唯一记录，分别见[父 README](../README.md)。这批只处理默认折叠时横跨整行的“恢复默认”卡片。

设置页仍是真实 Playnite WPF `UserControl`，搜索、保存状态、校验摘要、真实设置 Binding 和 Playnite 保存/取消都保留。默认折叠时只显示主题工具按钮；展开后仍显示全宽安全说明、单字段和全部安全默认操作。路径、云端目标、设备身份保护以及恢复操作仅修改当前草稿的语义保持。没有修改业务层、选框、滚动或性能代码。

## 自动化前后几何

同一个 `ReportedWorkspaceLayoutBehaviorTests.ShortSettingsPageKeepsCategoryAndBodyViewports` 条件下，旧头部一行折叠卡片空占68.67 DIP：

| 760×560 / 920×560 DIP | 修改前 | 候选修改后 | 变化 |
| --- | ---: | ---: | ---: |
| 设置头部高度 | 282 DIP | 213.33 DIP | −68.67 DIP |
| 设置正文视口 | 197.33 DIP | 266 DIP | +68.67 DIP（+34.8%） |

前态几何与定向TRX见 [baseline-short-layout.trx](baseline-short-layout.trx)；候选整类回归见 [candidate-short-layout.trx](candidate-short-layout.trx)，59/59通过、0失败、0跳过。覆盖760/920短页、恢复面板默认隐藏/展开时全宽显示、Light/Dark/FollowPlaynite、键盘Space展开、UI Automation Invoke收起与UIA名称状态。

## 离屏与实际宿主证据分开

| 类型 | 证据 | 结论 |
| --- | --- | --- |
| 前态：实际合成 Playnite，681×521 | [深色前态](before-dark-681x521-host.jpg) | 修改前设置头部显示独立全宽“恢复默认”条；该设置页源自SHA 87da，后续到基线父提交 `dd402fe` 的设置视图没有变更。 |
| 候选后态：离屏 Light，1040×700 | [浅色图](after-light-1040x700-offscreen.png) | 搜索与恢复按钮共用工具行，浅色共享主题可读。 |
| 候选后态：离屏 Dark，1040×700 | [深色图](after-dark-1040x700-offscreen.png) | 错误摘要保留在搜索下方，恢复按钮没有遮挡校验反馈。 |
| 候选 Render QA | [报告](render-qa-precommit-report.txt) | 5466行，0 PROBLEM；这是提交前报告，报告记录父SHA `dd402feffd030e53ab1567ef4b511ecae28961cf` 且 `WorkingTreeClean=false`。完整最终 SHA 门禁后将更新为最终报告。 |
| 静态质量 | `python scripts/validate-source.py .` 与 WPF skill validator | Source validation 通过；扫描161个XAML，0 errors、31 warnings、207 info。警告/信息来自既有资源、开发页和隔离Playnite profile，没有本批error。 |

离屏图不算实际宿主结果；最终产品 SHA 的可见 Playnite 深浅、窄窗、键盘和减少动效操作仍待记录。根入口、安装/六程序集身份和同 SHA Windows baseline/SDK10 jobs也仍待，因此本子场景此阶段状态为 **待验及原因**，不能作为完整交付。

## 首轮失败诊断

[诊断 TRX](diagnostics-first-mixed-filter.trx) 保留了第一次混跑的两个启动类失败（共6项：4通过、2失败）：一个 WPF 类并行争用 `Application` Dispatcher，源码类测试程序集缺少 `GscBuildCommit`。没有改断言；使用锁定 SDK、当前 checkout SHA、隔离测试临时目录并逐类运行后最终整类59/59通过。

最终产品SHA与宿主状态见下方补充。本轮用户资料和真实 Playnite profile 未被读取或修改。

## 2026-12-10 最终 SHA 门禁与当前宿主状态

本批图三设置首屏调整包含在产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7`。该SHA根目录一键入口调用 `GameSaveCenter-Run.cmd` 并exit 0；SDK 8.0.423 Release构建0警告/错误，TRX 2,184项（2,114 Passed、0 Failed、70 NotExecuted）；ZIP/PEXT、隔离安装版本与六程序集身份匹配。Windows #1869 基线 job [148623560460](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544/job/148623560460) 和 SDK 10.0.401 job [148623559737](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544/job/148623559737) 均成功。

根入口隔离profile的向导已由我完成，Playnite日志加载了0.6.73插件，但无可见GSC主页/设置页，Worker和私有pipe dashboard也未观察到。当前真实宿主的设置窗口浅深主题、缩放跟随、键盘、减少动效及Owner尺寸操作仍“待验及原因”；59/59设置行为与首屏几何、离屏浅深图为“已实施并验证”。Task18同SHA宿主缺口与完整包身份见[Task18唯一门禁记录](../../../task18-calendar-isolated-host-870ee-20261206/README.md)。

设置候选 Render QA 报告仍只保留其提交前记录；最终SHA报告由Task18唯一README引用，430图、0 `PROBLEM`，离屏结果不冒充Playnite实机。Task13冻结验收仍最后执行。
