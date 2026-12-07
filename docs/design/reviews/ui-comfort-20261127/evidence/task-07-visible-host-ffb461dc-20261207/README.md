# 任务 7：最终产品 SHA 带数据宿主复核

## 场景与状态

对照[舒适度清单第 7 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：列表与详情往返、回顾图跨行换位、搜索或筛选后定位，并检查窄窗、焦点和选择。

| 子场景 | 状态 | 证据与边界 |
|---|---|---|
| 紧凑视口、回顾编排、调整大小、日期导航 | 已实施并验证 | [当前代码定向回归](../task-07-current-checkout-20261207/summary.json)：72/72 通过，0 失败、0 跳过。测试 checkout `06dcc46c28c82625c943b6de2a1e3dc20c12f1b8` 的源码/测试与其记录的产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 相同；本轮最终宿主包为 `ffb461dcfe92b969c2d11021599bced6ac6b6b`，另由该 SHA 的根入口完整回归覆盖。 |
| 窄窗历史搜索、选中详情和恢复保护 | 已实施并验证 | 浅色实机页显示 100 / 10,139 条；全历史精确查询命中 1/1，打开版本详情可见“先创建引导当前快照、完成后可撤销”的安全恢复提示。只查看提示，没有执行备份或恢复命令。 |
| 进度图选择及深浅主题 | 已实施并验证 | 实机图库载入 9/9，回顾选择 3/9；在隔离设置页保存深色后，插件页面实际切为深色。设置页实际显示“启用界面动画”关闭，并保留深色主页面证据。 |
| 最终产品 SHA 下的跨行换位结果 | 待验及原因 | 本轮在回顾顺序卡片尝试鼠标及键盘操作；窄窗中各卡片名称被截断为相同前缀，且 Playnite UIA 仅暴露 `EmptyWindowAutomationPeer`，无法确认操作后所选记录的实际顺序，因此不计为换位通过。旧 f95 宿主曾验证鼠标跨行及 Tab/Enter 换位，保留为历史证据，不替代当前包复核。 |
| UI Automation / 读屏顺序 | 待验及原因 | 当前最终包的可见宿主树仍只有 `EmptyWindowAutomationPeer`，未取得控件顺序或屏幕阅读器播报实证。 |

任务 7 总项仍为“待验及原因”。本轮没有修改产品代码、资源或测试，也没有可声称的前后产品布局改进；本轮目标是把最终产品 SHA 的真实数据宿主证据补齐并明确保留剩余缺口。未生成新的独立离屏帧；自动化、已有离屏结果和实际 Playnite 宿主不互相代替。

## 实际 Playnite 宿主

- 产品/安装身份：最终产品 SHA `ffb461dcfe92b969c2d11021599bced6ac6b6b`，版本 `0.6.73`；插件与 Worker 均报告 `0.6.73+ffb461dcfe92b969c2d11021599bced6ac6b6b`。根入口安装的六个程序集身份与该版本及 SHA 一致，实际插件 DLL 从本隔离 profile 的扩展目录加载。
- 隔离 profile：`.tmp/comfort-task7-visible-ffb461dc-profile`。Worker 数据位于该 profile 的 `GameSaveCenter`，请求与事件私有管道分别为 `GameSaveCenter.Worker.Isolated.task7.ffb461dc.1c88fe17`、`GameSaveCenter.Worker.Events.Isolated.task7.ffb461dc.1c88fe17`。没有访问真实游戏库。
- 实机窗口截图为 763×644。浅色页面完成历史列表、搜索和详情操作；深色设置保存后，同一插件图库显示深色页面和 3/9 选择。Worker 状态显示“正常”，Ludusavi 显示“可用”。
- 关闭前身份核对：Playnite PID 45364，命令行 `--userdatadir` 指向上述 profile；Worker PID 46020 的可执行文件及父进程均属于该 profile/Playnite。使用官方 `--shutdown --userdatadir` 正常退出，入口 exit 0；确认两个 PID 均退出，没有强制结束进程。
- 实际界面操作、当前图片及其 SHA-256：

| 视图 | 截图 | SHA-256 |
|---|---|---|
| 初始浅色插件页 | [initial-light-760x640-dashboard.png](host/initial-light-760x640-dashboard.png) | `f697d0246fc4de22978902caf0e45e525bc74dcc9c86166e8d58838f6d4e46b3` |
| 浅色历史列表 | [save-history-light-760x640-initial.png](host/save-history-light-760x640-initial.png) | `9e1b0cf33e7c99de19f078b6a52cad96820cdb5eabaad8ba44e9b68c607b2cee` |
| 全历史搜索 1/1 | [save-history-light-760x640-search-all-1of1.png](host/save-history-light-760x640-search-all-1of1.png) | `c03ddf228ad5ebbad84fb63ba4e28f5bfce90cd9a214975c314804fe41cd880b` |
| 选中版本与安全恢复提示 | [save-history-light-760x640-selected-details.png](host/save-history-light-760x640-selected-details.png) | `449de3c0744ff0c0d1cfdaf0cd830fe9cae0ec60e35c785dd0dbce250744bedf` |
| 浅色图库 3/9 与键盘焦点 | [progress-gallery-light-760x640-3of9-order.png](host/progress-gallery-light-760x640-3of9-order.png) | `bba19d623aae8b40f084e5bb46aa80e2f7498f6ea5d0b1246651a86f14fe2561` |
| 深色图库 3/9 | [progress-gallery-dark-760x640-3of9-after-theme.jpg](host/progress-gallery-dark-760x640-3of9-after-theme.jpg) | `a50594cf0a5005788dbd5ce31c547d813b5e422f3cab357b9ea54d03b5a5ca34` |
| 深色设置、界面动画关闭 | [settings-dark-reduced-motion-off-700x600.jpg](host/settings-dark-reduced-motion-off-700x600.jpg) | `32fd3b8c2c7335afa144ef1e22b46c1a9aa6cb515ffa8a51c0dec5cd340b37ed` |

## 根入口与 CI

产品 SHA `ffb461dcfe92b969c2d11021599bced6ac6b6b` 已实际运行仓库根目录 `GameSaveCenter-一键构建安装运行.cmd`，入口调用 `GameSaveCenter-Run.cmd` 并以 exit 0 结束；构建、测试、发布、ZIP/PEXT 打包、隔离安装和启动完成。TRX 汇总 2,171 项：2,113 通过、0 失败、58 跳过。安装版本为 `0.6.73`，六个程序集的版本及 build identity 均匹配 `0.6.73+ffb461dcfe92b969c2d11021599bced6ac6b6b`。隔离 Playnite 的主页及本页记录的历史/图库均由已安装该 SHA 的插件实际显示。

Windows [run #1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 对同一产品 SHA 的两个 job 均 completed/success：基线 [job 146280996086](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996086)，SDK 10.0.401 [job 146280996431](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996431)。

## 磁盘与临时数据

本批没有删除文件，逻辑删除 0 B，没有可归因于清理的卷余量回收。收尾 C 盘可用 `5,797,683,200` B，D 盘可用 `4,081,029,120` B。最终宿主 profile 继续保留，供下一个独立性能批次从同一合成数据种子复制；历史 Task7 测试目录 `.tmp/comfort-task7-current-06dcc46c-tests` 仍保留，其既有精确清理请求曾在 PowerShell 启动前被自动审查拒绝，未换其他删除方式。其已归档 TRX 见上方定向回归摘要。
