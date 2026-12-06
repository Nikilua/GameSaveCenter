# Task 5：最终集成版本可见宿主补核

产品界面没有在本批修改。现有通知范围说明换行实现已集成于产品 SHA `87da11d21319329520af976b41e3332dcddae21c`；本次补录该最终集成版本的深色窄窗可见宿主证据，并重试空游戏库场景。

## 场景与结果

| 场景 | 状态 | 结果 |
| --- | --- | --- |
| 1040×700、深色、长游戏名称、通知列表至少 3 行 | **已实施并验证** | 实际 Playnite 可见窗口显示完整通知范围说明并换行，首屏可见至少 5 行；Worker 状态栏正常。 |
| 空游戏库、未选中游戏 | **待验及原因** | 隔离库清空并冷启动后，GameSaveCenter 仍显示“Bongo Cat”为当前游戏且通知列表为空；该画面不是无当前游戏证据。诊断截图只记录复测失败。 |
| 浅色、980×640、键盘及减少动效矩阵 | **待验及原因** | 既有产品候选 `fc5f95ea48bd199a2a97164721f7a4e4c4c01dc2` 有对应宿主/自动化证据；本次最终集成 SHA 只补了深色 1040×700 长标题可见场景，不能把旧 SHA 矩阵升格为本 SHA 验收。 |
| 实际 UI Automation/读屏顺序 | **待验及原因** | CUA 仍只获得 `EmptyWindowAutomationPeer`。 |

## 可见宿主证据

产品 SHA `87da11d21319329520af976b41e3332dcddae21c`、版本 `0.6.73`，隔离 Playnite profile 位于 `.tmp/comfort-task5-final-87da`，Playnite `--userdatadir`、扩展目录及 Worker 数据目录均位于仓库 `.tmp` 内。窗口实测尺寸为 1040×700 像素。

![最终集成 SHA 深色 1040×700 长标题通知页](host/long-title-dark-1040x700.jpg)

长标题摘要在通知筛选与批量操作之前占独立行，文字完整换行；视口里能看到 5 行以上通知。图片 SHA-256：`FF221934848C695A78D5159BA49912D14E03C38BBA2866772B3F55CEB47C1F95`。

空库复测在隔离 profile 中删除了两款合成游戏，并让 Playnite 指向新建的空 `library-empty` 路径；Worker 数据库的 `games` 记录为 0，通知记录仍有 53 条。冷启动后的可见页面仍将 `Bongo Cat` 显示为当前游戏，通知数为 0，故未达到“无当前游戏”前置条件。此诊断截图不作为通过证据：

[查看空库仍带当前游戏上下文的复测截图](host/empty-library-stale-selection-dark-1040x700.jpg)（SHA-256：`D5FC00BAE2EC16121CF31F9CCFDBB1F07B3DF1E34ED74E9CCD21E0FC76FDDA68`）。

测试 profile 已通过 Playnite 官方 `--shutdown --userdatadir` 正常关闭，结束后没有遗留 Playnite/Worker 进程。此尝试未执行备份、恢复、游戏启动或通知批量操作。 六个本批一次性 Python 脚本合计逻辑 10,378 B；精确 `Remove-Item -LiteralPath` 清理请求被自动审查在 shell 启动前拒绝，逻辑删除 0 B。C/D 可用空间读取为请求前 6,087,688,192 / 7,804,284,928 B、复核后 6,094,213,120 / 7,816,613,888 B；由于没有文件删除，余量变化不归因清理。保留复现 profile 和 SQLite 前态副本供后续 Task 5 补测。

## 同 SHA 门禁与旧证据

产品 SHA 的根目录入口此前已实际调用 `GameSaveCenter-Run.cmd` 并以 exit 0 结束：Release 构建 0 warning/0 error，TRX 2,171 项（2,113 通过、0 失败、58 跳过），ZIP/PEXT、安装版本 `0.6.73` 与六个程序集身份匹配。Windows workflow [run #1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 的基线 SDK [job 145992891887](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891887) 和 SDK 10 [job 145992891677](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891677) 均 `completed/success`。本提交只增加证据与文档，不改产品、测试、脚本或资源，因此沿用这些同产品 SHA 门禁。

旧候选的 980×640 深色、1040×700 浅色、当前游戏键盘切换及筛选结果批量已读验证，仍见[任务 5 候选与门禁记录](../../../../../ai/WORKLOG.md#2026-12-02-舒适度任务-5-通知范围说明候选)。本次证据更新不改变任务 5 总状态：长标题窄窗组合“已实施并验证”；空游戏库/无当前游戏、最终 SHA 完整主题与输入矩阵及真实读屏顺序仍“待验及原因”。
