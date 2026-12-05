# Task 15：回顾顺序图标按钮视觉对照

## 对照场景与本次调整

清单第 15 项要求在 760×640 窄窗找到第 8 项、上移到第 7 项、移除并重预览，同时保持回顾图浏览区可用。用户图一指出上移、下移和叉号看起来像默认方形按钮，与项目 Demo 的按钮语言不一致。

生产页这三项共用 `GscIconOnlyInlineButton`。本次把命中区从 30×30 调到 32×32 DIP、去掉可见硬边、使用主题动态的柔和填充和控制圆角，并让三个图标继承按钮前景色与禁用状态。原 MoveUp、MoveDown、Remove 命令、参数、Tooltip、Automation Name、HelpText、键盘焦点和列表卡片宽度保持原样。布局保持原 206 DIP 卡片宽度，760×640 窗口内仍是三列三行，不增加条目级滚动。

项目 Demo 的 `LabBtnIcon` 采用填充、柔和圆角、主题化前景和悬停/焦点反馈；本次复用生产共享图标按钮基类与主题令牌，没有为截图单独写局部模板。

## 离屏前后图

图片由 `ProgressRecapOrderBehaviorTests` 在 760×640 DIP 测试窗口中从 WPF 视觉树渲染。可用内容区为 746×603 DIP，数据为九项合成进度，顺序编辑器展开并滚到第 8 项。这里是离屏 WPF 证据，不是 Playnite 宿主截图。

| 主题 | 调整前 | 调整后 |
| --- | --- | --- |
| 浅色 | ![调整前浅色](before/order-light-746x603.png) | ![调整后浅色](after/order-light-746x603.png) |
| 深色 | ![调整前深色](before/order-dark-746x603.png) | ![调整后深色](after/order-dark-746x603.png) |

前后均保留三列九项和第 8 项的直接可见性。变化集中在排序动作：原 30 DIP 带硬边按钮变为 32 DIP 柔和填充圆角按钮；卡片宽度、滚动条及周围浏览空间未变。

## 自动化证据

- 调整前基线：SDK 8.0.423 / Release，`ProgressRecapOrderBehaviorTests` 20/20 通过、0 失败、0 跳过，TRX 为 `tests/Task15-icon-baseline.trx`。
- 调整后候选：同 SDK / 配置 / 数据和窗口尺寸，20/20 通过、0 失败、0 跳过，TRX 为 `tests/Task15-icon-after-v2.trx`，控制台为 `tests/Task15-icon-after-v2-console.log`。
- 用例通过键盘焦点及实际排序按钮调用完成第 8→7、移除和预览命令路径；断言三个动作各为 32×32 DIP、无硬边并保留焦点视觉。
- 窄窗测试使用 Light/Dark，并关闭动效。它验证的是自动化 WPF 输入与离屏布局；不是物理键盘或 UI Automation 客户端实测。
- 仓库 `validate-source.py` 通过。WPF 扫描 `python .codex/skills/wpf-apple-desktop-ui/scripts/validate_wpf_ui.py src` 返回 0 errors、26 warnings、158 info；警告来自现有大型滚动容器及参考控件布局，不在本批改动行。提交前 `git diff --check` exit 0。

## 当前可见宿主与同 SHA 门禁

**状态：已实施并验证。** 在产品代码 SHA `870ee4766823b61d1d059f4aae14995c10a5695f` 的实际可见 Playnite 中，用独立合成 profile 完成清单第 15 项的窄窗回顾顺序操作。该 SHA 已包含图标按钮候选。Playnite 窗口截图为 763×644；离屏对照仍按 760×640 DIP 运行。

隔离身份核对：Playnite PID `18392` 的命令行明确使用 `.tmp/comfort-task15-visible-host-870ee-9gallery-20261206/profile`；Worker PID `27044` 来自该 profile 下独立扩展目录，数据库在独立 `worker-data`。私有管道为 `GameSaveCenter.Worker.Isolated.Task15.cd32db0edd3a408d9bd8384923509318` 和对应 `.Events`。宿主版本为 `0.6.73+870ee4766823b61d1d059f4aae14995c10a5695f`。主页已载入 9/9 画廊项；选中的合成游戏有 10,139 个历史版本。

浅色实际操作：在 9 项中选中 8 项，把第 8 项上移到第 7 项，再用叉号从回顾选择中移除该项；存档本体和媒体文件未删除。随后重新预览，状态显示 7 个进度。实际导出的 PNG SHA-256 为 `6D86F34E49197590F930FF1B77C4BB265D6CAF9CC953FDFD6F5A2C846683D060`，图中顺序与移除后预期相符；临时 PNG 保留于隔离 Worker 数据目录。

![移除前的实际回顾顺序](../task15-visible-host-870ee-20261206/before-exact-8-to-7.jpg)

![第 8 项上移到第 7 项后的实际宿主](../task15-visible-host-870ee-20261206/after-exact-8-to-7.jpg)

![移除后重新预览 7 项](../task15-visible-host-870ee-20261206/after-exact-8to7-remove-preview-7.jpg)

同一窗口在设置页切到深色、保存并实际预览，之后恢复浅色并保存。键盘实测用 `Tab` 聚焦下移、`Space` 将第 2 项移到第 3 项、`Shift+Tab` 聚焦显示“上移”的按钮、再按 `Space` 恢复原位；随后重新生成 7 项预览。减少动效设置截图显示“启用界面动画”为关闭状态，预览在关闭状态下完成。实际 Playnite UI Automation 树仅提供 `EmptyWindowAutomationPeer`，这里记录的是可见焦点环与键盘输入，不声称外部 UIA 客户端覆盖。

![深色模式下的可见宿主预览](../task15-visible-host-870ee-20261206/dark-preview-760x644.jpg)

![键盘恢复原顺序后的浅色宿主](../task15-visible-host-870ee-20261206/after-keyboard-restore-light.jpg)

![隔离 profile 中的减少动效设置](../task15-visible-host-870ee-20261206/light-reduced-motion-setting.jpg)

调整前后离屏 WPF 图、键盘/窄窗行为组和本节真实 Playnite 证据分开记录；既有自动化 `ProgressRecapOrderBehaviorTests` 在同一安装 SHA 的入口 TRX 中为 20/20 Passed、0 Failed、0 NotExecuted。调整前后图与规则见本 README 上文。

产品集成 SHA `870ee4766823b61d1d059f4aae14995c10a5695f` 的根目录 `GameSaveCenter-一键构建安装运行.cmd` 已实际调用 `GameSaveCenter-Run.cmd` 并以 exit 0 结束。Release 构建、全量测试、发布、ZIP/PEXT、隔离安装版本 `0.6.73+870ee...` 和六程序集身份均与该 SHA 相符；TRX 2,170 项（2,112 Passed、0 Failed、58 NotExecuted）。Windows workflow [run #1754](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953) 的基线 job [145690619101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619101) 与 SDK 10.0.401 job [145690619312](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619312) 均 completed/success。

根入口的 `artifacts/comfort-ui-feedback-c7-run-20261205/install-report.txt` 与当前隔离宿主中的程序集信息版本逐一核对：`GameSaveCenter.Playnite.dll`、`GameSaveCenter.Core.dll`、`GameSaveCenter.Contracts.dll`、`Worker/GameSaveCenter.Worker.dll`、`Worker/GameSaveCenter.Core.dll`、`Worker/GameSaveCenter.Contracts.dll` 六项均为 `0.6.73+870ee4766823b61d1d059f4aae14995c10a5695f`。Playnite/Worker 运行身份及私有 pipe 也指向本节隔离环境。

紧凑纵向列表会增加条目滚动，前测没有显示玩家收益，仍记“实测收益不足”；本批保留当前卡片和滚动系统。离屏对照显示的 32 DIP 柔和主题按钮、命令/绑定及恢复保护未改。

## 历史门禁与宿主记录（2026-12-05，已由以上复核更新）

带数据的可见 Playnite 操作尚未在本证据归档时完成。既有可见宿主记录不能替代当前按钮候选的实机核对。需要在本批最终 SHA 上确认隔离 profile、安装扩展和 Worker 身份、主页私有管道响应，并实际执行 8→7、移除与重新预览；不能把离屏测试记成宿主覆盖。

产品提交 SHA 为 `89948898f2be2f3d0e703dbdf4055670e5470281`，已推送并核实 `origin/main` 指向同一 SHA。该 SHA 的 Windows workflow [run #1735](https://github.com/Nikilua/GameSaveCenter/actions/runs/47372720179) 已启动；[基线 job 145179609291](https://github.com/Nikilua/GameSaveCenter/actions/runs/47372720179/job/145179609291) 与 [SDK 10.0.401 job 145179608863](https://github.com/Nikilua/GameSaveCenter/actions/runs/47372720179/job/145179608863) 在本次查询时都为 `in_progress`，需追到终态。

根目录 `GameSaveCenter-一键构建安装运行.cmd` 尚未启动，因此没有入口退出码、安装包或本批运行身份可报告。预检发现旧的合成 profile `.tmp/comfort-task15-host-recheck-20261203` 仍有 Playnite PID `21284`，路径为 `D:\software\Playnite\Playnite.DesktopApp.exe`，窗口标题 `Startup Error`、窗口句柄 `394942`、进程报告响应。对该 profile 的官方 `--shutdown --userdatadir` helper exit 0；`CloseMainWindow()` 返回 true，但 PID 仍存活。Computer Use 没有返回这个 Playnite 窗口，未发送任何猜测坐标/窗口输入，也没有强杀。为保持批次隔离，新 profile 复制与根入口均在进程退出前停止；原 profile、数据与诊断保持不动。

预检观察到 C/D 盘可用空间为 `6,803,251,200 / 16,204,288,000 B`；未创建本批 root 输出、未删除文件，逻辑清理量 `0 B`。即使 CI 成功，根入口和带数据宿主仍未验之前，本批产品变化不标为交付完成，Task 15 继续“待验及原因”。

## 临时输出与保留

调整前后离屏图及定向 TRX 已归档到本目录。原始隔离构建与测试目录仍作为当前工作输出保留，待门禁结束、确认引用和运行进程后再按仓库清理规则复核；不清理其他任务目录或既有合成 profile。
