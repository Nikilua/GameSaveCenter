# Task 5：最终集成版本可见宿主补核

产品界面没有在本批修改。现有通知范围说明换行实现已集成于产品 SHA `87da11d21319329520af976b41e3332dcddae21c`；本次补录该最终集成版本的深色窄窗可见宿主证据，并重试空游戏库场景。

## 场景与结果

| 场景 | 状态 | 结果 |
| --- | --- | --- |
| 1040×700、深色、长游戏名称、通知列表至少 3 行 | **已实施并验证** | 实际 Playnite 可见窗口显示完整通知范围说明并换行，首屏可见至少 5 行；Worker 状态栏正常。 |
| 未选中游戏的通知说明 | **已实施并验证** | 同一产品 SHA 的隔离 Playnite 实际通知页显示 53/53 条记录、46 条未读和“选择游戏后可以按稳定 ID 查看对应通知。”；截图为 1040×720 像素，见下方。 |
| 浅色、980×640、键盘及减少动效矩阵 | **待验及原因** | 既有产品候选 `fc5f95ea48bd199a2a97164721f7a4e4c4c01dc2` 有对应宿主/自动化证据；本轮最终 SHA 的浅色重开只显示 Playnite 自带空库页，未在 GSC 工作区完成可见矩阵。 |
| 实际 UI Automation/读屏顺序 | **待验及原因** | CUA 仍只获得 `EmptyWindowAutomationPeer`。 |

## 可见宿主证据

产品 SHA `87da11d21319329520af976b41e3332dcddae21c`、版本 `0.6.73`，隔离 Playnite profile 位于 `.tmp/comfort-task5-final-87da`，Playnite `--userdatadir`、扩展目录及 Worker 数据目录均位于仓库 `.tmp` 内。窗口实测尺寸为 1040×700 像素。

![最终集成 SHA 深色 1040×700 长标题通知页](host/long-title-dark-1040x700.jpg)

长标题摘要在通知筛选与批量操作之前占独立行，文字完整换行；视口里能看到 5 行以上通知。图片 SHA-256：`FF221934848C695A78D5159BA49912D14E03C38BBA2866772B3F55CEB47C1F95`。

较早的空库复测在隔离 profile 中删除了两款合成游戏，并让 Playnite 指向新建的空 `library-empty` 路径；Worker 数据库的 `games` 记录为 0，通知记录仍有 53 条。那次冷启动页面仍将 `Bongo Cat` 显示为当前游戏、通知数为 0，故该旧图本身不是“无当前游戏”证据；后续清除隔离配置的当前游戏上下文后才取得下方真实通知页截图：

[查看空库仍带当前游戏上下文的复测截图](host/empty-library-stale-selection-dark-1040x700.jpg)（SHA-256：`D5FC00BAE2EC16121CF31F9CCFDBB1F07B3DF1E34ED74E9CCD21E0FC76FDDA68`）。

隔离配置清空 `LastSelectedGame` 后，实际 GSC 通知页在未选中游戏时显示全局 53/53 条记录、46 条未读及“选择游戏后可以按稳定 ID 查看对应通知。”；Worker 状态正常。截图分辨率为 **1040×720 像素**，未断言逻辑窗口尺寸，因此只验证未选中游戏语义，不计入 980×640 窄窗主题矩阵。SHA-256：`69AF2274F809CF9089E451844EB6476DFDF87F5B7F9C53FA17B7B791EF569727`。

随后将该隔离 profile 的主题设为 Light、关闭界面动效，并以 980×640 DIP 重启；扩展日志记录 `theme=Light` 与目标窗口尺寸，但可见 Playnite 最终停在原生空库页，没有在 GSC 通知页完成鼠标/键盘筛选。日志初始化不能替代可见宿主证据。未选中游戏子场景现为“已实施并验证”；浅色窄窗/键盘和真实 UIA 读屏顺序仍“待验及原因”，任务 5 总状态不变。

测试 profile 已通过 Playnite 官方 `--shutdown --userdatadir` 正常关闭，结束后没有遗留 Playnite/Worker 进程。此尝试未执行备份、恢复、游戏启动或通知批量操作。 六个本批一次性 Python 脚本合计逻辑 10,378 B；精确 `Remove-Item -LiteralPath` 清理请求被自动审查在 shell 启动前拒绝，逻辑删除 0 B。C/D 可用空间读取为请求前 6,087,688,192 / 7,804,284,928 B、复核后 6,094,213,120 / 7,816,613,888 B；由于没有文件删除，余量变化不归因清理。保留复现 profile 和 SQLite 前态副本供后续 Task 5 补测。

## 同 SHA 门禁与旧证据

产品 SHA 的根目录入口此前已实际调用 `GameSaveCenter-Run.cmd` 并以 exit 0 结束：Release 构建 0 warning/0 error，TRX 2,171 项（2,113 通过、0 失败、58 跳过），ZIP/PEXT、安装版本 `0.6.73` 与六个程序集身份匹配。Windows workflow [run #1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 的基线 SDK [job 145992891887](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891887) 和 SDK 10 [job 145992891677](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891677) 均 `completed/success`。本提交只增加证据与文档，不改产品、测试、脚本或资源，因此沿用这些同产品 SHA 门禁。

旧候选的 980×640 深色、1040×700 浅色、当前游戏键盘切换及筛选结果批量已读验证，仍见[任务 5 候选与门禁记录](../../../../../ai/WORKLOG.md#2026-12-02-舒适度任务-5-通知范围说明候选)。本次证据更新不改变任务 5 总状态：长标题窄窗与未选中游戏通知说明子场景“已实施并验证”；最终 SHA 的浅色/窄窗/键盘矩阵及真实读屏顺序仍“待验及原因”。
