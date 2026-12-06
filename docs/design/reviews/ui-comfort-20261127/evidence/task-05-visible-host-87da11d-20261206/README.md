# Task 5：最终集成版本可见宿主补核

产品界面没有在本批修改。现有通知范围说明换行实现已集成于产品 SHA `87da11d21319329520af976b41e3332dcddae21c`；本次补录该最终集成版本的深色长标题与浅色窄窗可见宿主证据，并复核空结果和键盘焦点。

## 场景与结果

| 场景 | 状态 | 结果 |
| --- | --- | --- |
| 1040×700、深色、长游戏名称、通知列表至少 3 行 | **已实施并验证** | 实际 Playnite 可见窗口显示完整通知范围说明并换行，首屏可见至少 5 行；Worker 状态栏正常。 |
| 未选中游戏的通知说明 | **已实施并验证** | 同一产品 SHA 的隔离 Playnite 实际通知页显示 53/53 条记录、46 条未读和“选择游戏后可以按稳定 ID 查看对应通知。”；截图为 1040×720 像素，见下方。 |
| 浅色、980×640 的实际 GSC 通知页、关闭动效与键盘搜索焦点 | **已实施并验证** | 最终 SHA 的实际 Playnite 页面以 Light 显示；Tab 可聚焦搜索框。该 profile 当前游戏为 Bongo Cat，但当前通知视图没有可见行；截图只证明页面、窄窗和焦点状态，不证明数据筛选。 |
| 浅色窄窗长标题、搜索结果、批量范围和至少 3 行数据 | **待验及原因** | 新宿主没有通知行，无法核对命中、行数或批量操作；旧候选有这些数据操作，最终 SHA 仍缺同数据场景。 |
| 实际 UI Automation/读屏顺序 | **待验及原因** | CUA 仍只获得 `EmptyWindowAutomationPeer`。 |
| 离屏 Light 1040×700 DIP、3 行通知数据 | **已有证据满足** | RenderHarness 报告显示 3/3 行、未读 2 条；见下方离屏记录。此项不替代 Playnite 宿主操作。 |

## 可见宿主证据

产品 SHA `87da11d21319329520af976b41e3332dcddae21c`、版本 `0.6.73`，隔离 Playnite profile 位于 `.tmp/comfort-task5-final-87da`，Playnite `--userdatadir`、扩展目录及 Worker 数据目录均位于仓库 `.tmp` 内。窗口实测尺寸为 1040×700 像素。

![最终集成 SHA 深色 1040×700 长标题通知页](host/long-title-dark-1040x700.jpg)

长标题摘要在通知筛选与批量操作之前占独立行，文字完整换行；视口里能看到 5 行以上通知。图片 SHA-256：`FF221934848C695A78D5159BA49912D14E03C38BBA2866772B3F55CEB47C1F95`。

### 最终 SHA 浅色窄窗与键盘焦点

最终产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 的可见隔离 Playnite profile 为 `.tmp/comfort-task5-hostmatrix-87da11d2/profile`，ProfileId `4e4b9dca-a77e-47db-9a96-0e9637ea252a`。扩展日志记录 `theme=Light`、`windowDip=980x640`、版本 `0.6.73+87da11d21319329520af976b41e3332dcddae21c`，MVID `16d0c038-d46b-43d0-a686-1b53b476ba26`；插件配置为 Light 且关闭界面动画。Playnite、扩展安装目录、Worker 与数据均在该隔离 profile 下，状态栏显示 Worker 正常。

![浅色 980×640 通知页，Tab 键焦点位于搜索框](host/final-light-980x640-notification-search-focus.jpg)

Computer Use 实际窗口截图为 980×640；按 Tab 从页面导航移至通知搜索框，搜索框焦点边框清楚可见。当前游戏 Bongo Cat 下没有通知记录，摘要显示 0 条未读且列表为空，因此这张图只验证最终 SHA 的浅色窄窗页面和搜索焦点，不替代带数据的搜索、级别/时间筛选、批量操作或三行列表场景。截图 SHA-256：`D78269211C960F73E0FE81BD14C7BD605A8CED26777EE34A585D14F98C169279`。

Playnite 和 Worker 随后通过官方 `--shutdown --userdatadir` 正常退出；helper exit 0，profile 相关进程清零。

较早的空库复测在隔离 profile 中删除了两款合成游戏，并让 Playnite 指向新建的空 `library-empty` 路径；Worker 数据库的 `games` 记录为 0，通知记录仍有 53 条。那次冷启动页面仍将 `Bongo Cat` 显示为当前游戏、通知数为 0，故该旧图本身不是“无当前游戏”证据；后续清除隔离配置的当前游戏上下文后才取得下方真实通知页截图：

[查看空库仍带当前游戏上下文的复测截图](host/empty-library-stale-selection-dark-1040x700.jpg)（SHA-256：`D5FC00BAE2EC16121CF31F9CCFDBB1F07B3DF1E34ED74E9CCD21E0FC76FDDA68`）。

隔离配置清空 `LastSelectedGame` 后，实际 GSC 通知页在未选中游戏时显示全局 53/53 条记录、46 条未读及“选择游戏后可以按稳定 ID 查看对应通知。”；Worker 状态正常。截图分辨率为 **1040×720 像素**，未断言逻辑窗口尺寸，因此只验证未选中游戏语义，不计入 980×640 窄窗主题矩阵。SHA-256：`69AF2274F809CF9089E451844EB6476DFDF87F5B7F9C53FA17B7B791EF569727`。

随后将该隔离 profile 的主题设为 Light、关闭界面动效，并以 980×640 DIP 重启；扩展日志记录 `theme=Light` 与目标窗口尺寸，但可见 Playnite 最终停在原生空库页，没有在 GSC 通知页完成鼠标/键盘筛选。日志初始化不能替代可见宿主证据。未选中游戏子场景现为“已实施并验证”；浅色窄窗/键盘和真实 UIA 读屏顺序仍“待验及原因”，任务 5 总状态不变。

测试 profile 已通过 Playnite 官方 `--shutdown --userdatadir` 正常关闭，结束后没有遗留 Playnite/Worker 进程。此尝试未执行备份、恢复、游戏启动或通知批量操作。 六个本批一次性 Python 脚本合计逻辑 10,378 B；精确 `Remove-Item -LiteralPath` 清理请求被自动审查在 shell 启动前拒绝，逻辑删除 0 B。C/D 可用空间读取为请求前 6,087,688,192 / 7,804,284,928 B、复核后 6,094,213,120 / 7,816,613,888 B；由于没有文件删除，余量变化不归因清理。保留复现 profile 和 SQLite 前态副本供后续 Task 5 补测。

## 离屏浅色带数据补充（不计作宿主实测）

现存 RenderHarness 报告在浅色 1040×700 DIP 案例中记录 `rows=3 unread=2`，通知表 `readableRows=3/3`，最终为 `render-qa OK`。截图按窗口实际内容尺寸输出为 744×460 像素，SHA-256：`365EB86FB26E4DFC1F00E772A59C9FF46868605A3E3CBBC9AF02A2EDB861D443`。

![RenderHarness 浅色 1040×700 DIP 通知页，3 行合成数据](offscreen-light-data-1040x700.png)

该离屏结果生成于源码提交 `19a4f70d987c19088248754bb1b3e799adfd3ad8`。与产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 比较，通知视图和 RenderHarness 夹具没有变化；差异为设置页、设置专用资源令牌及相应测试，资源改动只影响设置字段/维护页帮助文字。此处仅补足离屏带数据子场景；实际浅色窄窗筛选、批量操作和 UIA 顺序仍待真实宿主验证，Task 5 总状态不变。

## 同 SHA 门禁与旧证据

产品 SHA 的根目录入口此前已实际调用 `GameSaveCenter-Run.cmd` 并以 exit 0 结束：Release 构建 0 warning/0 error，TRX 2,171 项（2,113 通过、0 失败、58 跳过），ZIP/PEXT、安装版本 `0.6.73` 与六个程序集身份匹配。Windows workflow [run #1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 的基线 SDK [job 145992891887](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891887) 和 SDK 10 [job 145992891677](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891677) 均 `completed/success`。本提交只增加证据与文档，不改产品、测试、脚本或资源，因此沿用这些同产品 SHA 门禁。

旧候选的 980×640 深色、1040×700 浅色、当前游戏键盘切换及筛选结果批量已读验证，仍见[任务 5 候选与门禁记录](../../../../../ai/WORKLOG.md#2026-12-02-舒适度任务-5-通知范围说明候选)。本次证据更新不改变任务 5 总状态：最终 SHA 的深色长标题与未选中游戏说明、浅色 980×640 页面及键盘搜索焦点子场景“已实施并验证”；浅色窄窗带数据筛选/批量范围和真实 UIA 读屏顺序仍“待验及原因”。
