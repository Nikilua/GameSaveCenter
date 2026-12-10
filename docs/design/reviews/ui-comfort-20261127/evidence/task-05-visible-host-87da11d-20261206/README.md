# Task 5：最终集成版本可见宿主补核

2026-12-06 的实际宿主续核子批次未修改产品；2026-12-07 的通知窄窗布局改进另见本文末尾。现有通知范围说明换行实现已集成于产品 SHA `87da11d21319329520af976b41e3332dcddae21c`；前述子批次补录该版本的深色长标题与浅色窄窗可见宿主证据，并复核空结果和键盘焦点。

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

## 旧产品 SHA 87da 门禁与旧证据

产品 SHA 的根目录入口此前已实际调用 `GameSaveCenter-Run.cmd` 并以 exit 0 结束：Release 构建 0 warning/0 error，TRX 2,171 项（2,113 通过、0 失败、58 跳过），ZIP/PEXT、安装版本 `0.6.73` 与六个程序集身份匹配。Windows workflow [run #1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 的基线 SDK [job 145992891887](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891887) 和 SDK 10 [job 145992891677](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891677) 均 `completed/success`。本提交只增加证据与文档，不改产品、测试、脚本或资源，因此沿用这些同产品 SHA 门禁。

旧候选的 980×640 深色、1040×700 浅色、当前游戏键盘切换及筛选结果批量已读验证，仍见[任务 5 候选与门禁记录](../../../../../ai/WORKLOG.md#2026-12-02-舒适度任务-5-通知范围说明候选)。本次证据更新不改变任务 5 总状态：最终 SHA 的深色长标题与未选中游戏说明、浅色 980×640 页面及键盘搜索焦点子场景“已实施并验证”；浅色窄窗带数据筛选/批量范围和真实 UIA 读屏顺序仍“待验及原因”。

## 2026-12-07 通知页窄窗布局对照

**清单场景、已有覆盖与缺口。** 对照[清单第 5 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：在 980×640、1040×700 核对范围/级别/时间/搜索/批量操作和首屏通知行数。此前当前产品 SHA `87da11d21319329520af976b41e3332dcddae21c` 的浅色 980×640 实际 Playnite 通知页无数据行；因此它只验证页面、窗口和搜索焦点，不能代表筛选、批量范围或 3 行场景。此次改进先以相同 4 条合成记录、1 条未读，在 Light/Dark 的 WPF 窗口回归中比较 980×640 与 1040×700；它是自动化/离屏证据，不冒充实际 Playnite。

**玩家可见变化与对照。** 980 DIP 以下且内容宽度至少 680 DIP 时，搜索、级别和时间筛选改为同一排，刷新和详情按钮保留在该排；游戏范围及批量操作在下一排。复用共享 `GscTableRowHeightCompact` 令牌，将该密集布局中的通知行从 52 DIP 收至 44 DIP，布局回到宽窗或更窄的堆叠态时恢复默认值。搜索框最小可用宽度、级别/时间/游戏范围选择、刷新/详情/批量已读/清已读命令、键盘顺序和现有滚动方式均保留。

| 对照窗口 | 修改前完整可见行 | 修改后完整可见行 | 修改后筛选/操作控件 |
| --- | ---: | ---: | --- |
| 980×640，Light 与 Dark | 2 | 3 | 搜索 252 DIP；级别/时间各 124 DIP；游戏范围 180 DIP；刷新 98.67 DIP、详情 122.67 DIP、批量操作 98.67 DIP |
| 1040×700，Light 与 Dark | 3 | 4 | 搜索 312 DIP；级别/时间各 124 DIP；游戏范围 180 DIP；刷新 98.67 DIP、详情 122.67 DIP、批量操作 98.67 DIP |

在同一主题和窗口下，首屏完整行数各增加 1；截图可见长通知标题/来源文字仍完整显示。该结果证明视口空间使用改善，不表示异步填充耗时或真实宿主响应变快。

![修改前浅色 980×640，2 行](automation/before-light-980x640.png)
![修改后浅色 980×640，3 行](automation/after-light-980x640.png)
![修改前深色 980×640，2 行](automation/before-dark-980x640.png)
![修改后深色 980×640，3 行](automation/after-dark-980x640.png)

![修改后浅色 1040×700，4 行](automation/after-light-1040x700.png)
![修改后深色 1040×700，4 行](automation/after-dark-1040x700.png)

同一合成筛选情境下没有当前游戏通知时，空结果状态显示“当前没有已选游戏；此范围暂时为空。”、“查看全部游戏”和“清除筛选”；没有同时露出错误的“暂无记录”面板。

![Light 无当前游戏筛选结果](automation/after-light-980x640-empty-current.png)
![Dark 无当前游戏筛选结果](automation/after-dark-980x640-empty-current.png)

上述八张 WPF 测试窗口截图和具体控件宽度集中于[布局度量](automation/layout-metrics.txt)。修改前浅色/深色图 SHA-256 分别为 `9C560EAA16850A2D2397C041F01373B90162F5D4FE62C385C554CCE0875EED46`、`21FCFA930D9BCFDCF90EDB5F97D9A7DC0851B8E043DA832905851D7BBC8B83AB`；修改后 Light/Dark 980 图为 `5C7A89B316F059316FFF4E82787DB65504954FC12005BBE14A2C4A0D68870622` / `6067EA69E5A3438CBBD09DFA5B53C56AF434BFEFABA4F7DC513CF4E95A8C14AE`，Light/Dark 1040 图为 `9B80301AD5CE6E8EB2815215053720CB6F03BD6180E50242D82943FD12047E50` / `DC65B65E86F9279315E0062AB1AF09B19ACEB069524F7A9902AD7245C2CA9090`；修改后无当前游戏 Light/Dark 图为 `151A43121F65618FFC26F0FD9DE1D56EF6542AABDB34B2D69078CE7A61515CE6` / `08AE42758B85D76AAF59F344FFA232BF359AF3AFDDB7F198D990960F432CA69D`。

**自动化、离屏与实机边界。** `NotificationInboxViewBehaviorTests` 修改前/候选工作树各为 11/11 通过、0 失败、0 跳过；二者 TRX 分别为 SHA-256 `C300DBFCD57AA430BE8B697830894BA7031518C320AD7B940E1DD00C22314A69` 与 `2FA97AA54EE28CF0C27D36B33866F1A53FDC2CFCF1C3A4A77D6413661966F5C9`。候选测试包含 Light/Dark、980/1040、过滤控件宽度、命令可见性、键盘可达/命令身份及 44/52 DIP 行高；测试夹具在 4 条记录、1 未读下验证无当前游戏筛选的正确空态。截图是自动化测试窗口。已有旧 SHA 的 RenderHarness Light 1040×700 3/3 行属于离屏数据；两者均未运行 Playnite。

实际宿主方面，最近一次最终 SHA Playnite Light 980×640 只有空通知页，证据见本 README 前文。新候选尚未在最终产品包的可见 Playnite 带合成通知页操作，真实 UIA 仍只得到 `EmptyWindowAutomationPeer`。因此窄窗自动化与视口收益子场景当前记为“待验及原因”（精确最终 SHA 根入口和 CI 尚未运行，实际带数据宿主也未核对）；现阶段任务 5 总项仍“待验及原因”。

**迭代失败与修正记录。** 以下原始 TRX 留在 `diagnostics/`，用于保留真实断言和身份失败，不计入最后通过数：

| 诊断 | 原因 | 修正 |
| --- | --- | --- |
| [测试身份错误](diagnostics/testhost-identity-mismatch.trx)（SHA-256 `49416C79E2708FCB1EDC7526BAD3DC8B3AAD4CA949FC80F38F815B14F7DBF63C`） | 运行标记 `GscBuildCommit=87da` 与当时 checkout HEAD `8e6c843e` 不一致，安全身份断言按设计阻止。 | 之后以正确 checkout identity 运行；不能把错误标记尝试算作功能回归。 |
| [首个紧凑筛选布局行数失败](diagnostics/first-dense-layout-rowcount-failure.trx)（SHA-256 `6721AFBAF607421128EE47229C41D60B0EF98AD0B432505865018A4DAB406D25`） | 控件集中到更少行后数据区仍显示 2 行，布局空间收益没有发生。 | 将搜索/筛选/操作分行重新编排，并使用共享 44 DIP 紧凑行令牌，再比较实际完整行数。 |
| [响应式行断言失败](diagnostics/responsive-row-expectation-failure.trx)（SHA-256 `FCB4AC58DBA210DBE46BA73238E94961076AA8BD5508A84735C203B6A1D3F7D6`） | 断言沿用旧筛选行位置，未跟随 dense layout 的新控件位置。 | 更新断言到实际行/列；没有降低可见控件宽度、行数或命令断言。 |

根目录 `GameSaveCenter-一键构建安装运行.cmd` 对这份产品候选的结果与触发该候选的 `windows-build.yml` 双 SDK job 会在最终 SHA 下方补记；通过之前不将产品候选标记为交付完成。实际宿主带数据操作仍然独立待核。Task 13 冻结验收继续放在任务 1–30 最后。

## 2026-12-07 最终产品 SHA 带通知数据宿主复核

**场景与状态。** 对照[清单第 5 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：980×640、1040×700 下读清通知范围、级别、时间、搜索和批量范围；含长游戏名、未选中游戏及至少三行。产品布局优化由自动化/离屏同数据对照验证：980×640 首屏完整行数 2→3，1040×700 为 3→4，窄窗改用两排控件并在密集态复用 44 DIP 行高；没有声称筛选耗时变快。

| 子场景 | 状态 | 最终 SHA 实测与缺口 |
|---|---|---|
| Light/Dark 980×640 可见通知页、三行数据 | 已实施并验证 | 最终产品 SHA `ffb461dcfe92b969c2d11021599bced6ac6b6b` 的浅色/深色隔离 Playnite 均显示 53/53 条全局通知及四行可见数据；Worker 正常。两个主题都实际进入同一通知页。 |
| 搜索、通知级别/时间、游戏范围与已读操作 | 已实施并验证 | 最终 SHA 宿主实际输入“退出备份摘要”，命中 10/53；使用通知级别、时间和“全部游戏”范围，并完成单条/批量已读，状态回到 0 未读。深色搜索框有可见焦点边框。 |
| 未选中当前游戏的通知说明 | 已有证据满足 | 最终 SHA 实际页面显示“选择游戏后可以按稳定 ID 查看对应通知。”、53/53 条全局记录；该 profile 没有当前选中游戏。旧 SHA 的 46 条未读截图仅作历史证据，不冒充最终 SHA 状态。 |
| 当前选中长游戏名下的范围说明与读屏顺序 | 待验及原因 | 最终 SHA 带数据 profile 当前无选中游戏；旧 `87da` 深色 1040×700 长标题宿主不是 `ffb461dc`，当前 UIA 仍仅暴露 `EmptyWindowAutomationPeer`，因此这两项不升格为最终 SHA 已验证。 |

本节的实机截图分别为[深色全部已读](host/final-ffb461dc-dark-980x640-all-read.jpg)（SHA-256 `87FAAC62BA70D4E506A089BBFCBD17B81F68B67D13919716E948094EC1CFE25D`）、[深色搜索 10/53](host/final-ffb461dc-dark-980x640-search-10of53.jpg)（`6BD257F5975EFD39D4B322A81EF6685B2484B1EAAC25B20535DC22C57EF23F8E`）、[浅色全部已读](host/final-ffb461dc-light-980x640-all-read.jpg)（`6AA829A012BEB2EBF44FEB44CBEC39A2F297926D690715861FEC5E454D94F01B`）。三张图均来自实际 Playnite 窗口；暗色搜索页右上显示 10/53，页面底部 Worker/Ludusavi 状态正常。

**安装身份、入口与 CI。** 宿主使用根目录一键入口产物 `0.6.73`，产品 SHA `ffb461dcfe92b969c2d11021599bced6ac6b6b`；插件、Worker 与六个程序集身份均匹配该 SHA。根目录 `GameSaveCenter-一键构建安装运行.cmd` 实际调用 `GameSaveCenter-Run.cmd` 并 exit 0；TRX 汇总 2,171 项（2,113 通过、0 失败、58 跳过），构建、测试、发布、ZIP/PEXT、隔离安装和启动完成。Windows [run #1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 的基线 [job 146280996086](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996086) 与 SDK 10.0.401 [job 146280996431](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996431) 对同 SHA 均 completed/success。

该隔离 profile 的 Worker 数据目录及私有管道与真实库分离；宿主操作只读筛选/查看并已读标记，没有执行备份或恢复。profile 使用官方 `--shutdown --userdatadir` 正常关闭。Task5 总项继续“待验及原因”，缺最终 SHA 下当前选中长名称的实际范围说明及真实 UIA/读屏证据；本次实测的 10/53 搜索结果、两主题四行和全部已读结果不替代上述缺口。

## 2026-12-07 最终 SHA 当前游戏长名浅深主题宿主补核

**清单场景、已有覆盖与缺口。** 对照[清单第 5 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：在 980×640、1040×700 读清通知范围/级别/时间/搜索/批量作用范围，并覆盖长游戏名和未选中游戏。上节已记录最终 SHA 下 980×640 两主题、53 条数据、筛选与已读操作，以及未选中游戏说明。本次专门补当前游戏已选中时的长名称显示、搜索输入与双主题；实际捕获窗口为 763×644 像素，不能替代指定尺寸的完整组合验收。

| 子场景 | 状态 | 实测结果与缺口 |
|---|---|---|
| 当前游戏长名称在通知页内可辨认 | 已实施并验证 | 最终产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b` 的浅色和深色实际 Playnite 均完整显示合成游戏长名称并自然换行；截图为 763×644 像素。 |
| 当前游戏上下文中搜索通知 | 已实施并验证 | 两主题均输入“退出备份摘要”并显示 10/53；合成库保持 53 条通知、46 条未读。该轮只筛选和查看，没有执行备份、恢复或批量已读。 |
| 指定 980×640/1040×700 下长名称、范围说明及真实读屏顺序 | 待验及原因 | 此次窄窗实际截图为 763×644 像素；现有 980×640 最终 SHA 实机证据未含当前选中长标题。UIA 只返回 `EmptyWindowAutomationPeer`，不能报告真实读屏事件顺序。Task 5 总项保持“待验及原因”。 |

![最终 SHA 浅色 Playnite：当前游戏长名称换行](host/final-ffb461dc-light-763x644-long-selected-current-game.png)
![最终 SHA 浅色 Playnite：搜索命中 10/53](host/final-ffb461dc-light-763x644-long-selected-search-10of53.png)
![最终 SHA 深色 Playnite：搜索命中 10/53](host/final-ffb461dc-dark-763x644-long-selected-search-10of53.png)

三张图的 SHA-256 依次为 `0C9FE7A487D8339BA97C818CD7C3B54F85705709B3DCF533BCB4A0AF010E50FF`、`C522801E23EB537036D337ECCE8D18BB614C3D84C4BF180B44AE74A71FAD1A18`、`959C3EA8360632D4B6E8D709A1ADD2C55C86794807240BB233F2ED55FC4C6FC1`。截图为实际隔离 Playnite 窗口，非离屏或自动化渲染。

**宿主与隔离身份。** profile `.tmp/comfort-task5-host-ffb461dc/profile` 是从 Task8 的同产品 SHA 合成 profile 独立复制，重新生成 profile/device ID；Worker 数据库在该 profile 内，manifest 记录独立的请求管道 `GameSaveCenter.Worker.Isolated.Task5.ffb461dc.b233f45e39124e978c8cad67c862c27b` 和事件管道 `GameSaveCenter.Worker.Events.Isolated.Task5.ffb461dc.b233f45e39124e978c8cad67c862c27b`。未触发首次配置/安装向导；由本轮直接完成 Playnite 菜单、主题和搜索操作。实际 Worker 启动日志指向此 profile 的扩展目录，版本 `0.6.73.0`、构建身份 `0.6.73+ffb461dcfe92b969c5c2d11021599bced6ac6b6b`；界面 Worker 状态正常。与源 profile 对比的六个 GameSaveCenter 程序集 SHA-256 全部匹配：插件 Contracts `FF11471244D0E09A23C254A773DD5521417E9356DC852C3C5F15B4180D296CD8`、插件 Core `EBD57256E3512BB8082D09C14E43CD8773C64E5F17F1BA1E753F7CF0AC95C22A`、插件 Playnite `7B932EAE34F36A0DBD07ED799214E0DB56E881C247B9FD037FB109D00AF5EEE1`、Worker Contracts `83815EF80FFC6A78EFC668A2C31435D3AC3BBAFFA04C480F93756BD3764E791E`、Worker Core `725DDE5B8AD1DD72580BD318A61648D539B98657E77F1E126AA4F0E0EEE5A2AD`、Worker `CACD59F2D3C91AB30F7BD9557214DA421BC5F7B1E035765CFE27C26CE3D32DF5`。Playnite 窗口经 Alt+F4 关闭；随后进程检查未发现该 profile 的 Playnite/Worker 进程。Worker 日志记录 owned Worker exit code `-1`，因此这里只记录进程已退出，不将其描述为官方 shutdown 或正常退出。profile 保留作唯一可追溯现场。该 profile 的 `EnableUiAnimations=false`，本次没有测量动效时长，因此不把它记作动效性能验证。

**自动化、离屏、宿主和门禁边界。** 自动化/离屏四条通知同数据的前后视口对照仍为 980×640 两主题 2→3 行、1040×700 两主题 3→4 行；定向 `NotificationInboxViewBehaviorTests` 11/11 通过、0 失败、0 跳过。实际宿主证据由本节截图与上节 980×640 操作截图分别记录。产品 SHA `ffb461dcfe92b969c5c2d11021599bced6ac6b6b` 的一键入口此前已实际调用 `GameSaveCenter-Run.cmd`、exit 0，TRX 2,171 项（2,113 通过、0 失败、58 跳过）；安装版本 `0.6.73`、六程序集身份匹配。Windows [run #1807](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242) 基线 [job 146280996086](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996086) 和 SDK 10 [job 146280996431](https://github.com/Nikilua/GameSaveCenter/actions/runs/47712434242/job/146280996431) 均 `completed/success`。本次只补最终 SHA 的宿主证据和文档，没有修改产品源码、测试、脚本或资源；不重复跑产品入口。

## 2026-12-08 最终产品 SHA 5c7161：当前长游戏名 980×640 宿主续核

**清单场景、已有覆盖与缺口。** 对照[清单第 5 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)：在 980×640、1040×700 核对通知范围、级别、时间、搜索和批量范围，并覆盖当前游戏长名称、未选中游戏与多行通知。此前唯一 README 已记录 SHA `87da11d2` 的深色 1040×700 长标题及至少 5 行、`ffb461dc` 的两主题搜索/已读操作和未选中游戏说明；这些旧宿主证据继续作为历史依据。本节只补当前产品 SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 的 980×640 当前游戏长名称与搜索，不复制实现或旧截图。

| 子场景 | 状态 | 5c7161 实测与缺口 |
| --- | --- | --- |
| 980×640 当前游戏长名称，Dark / Light | 已实施并验证 | 可见 Playnite 两主题都显示所选合成游戏的完整长名称；窗口截图为 980×640 像素。 |
| Dark 键盘搜索 | 已实施并验证 | 实际键入“退出备份摘要”，可见页面显示该搜索和 10/53 结果；真实 UIA 没有文本回读，因此以实际窗口截图记录，不声称自动化读回。 |
| 范围、级别、时间、搜索及批量操作的完整组合；1040×700 多行场景 | 待验及原因 | 本轮没有在 5c7161 宿主重做全组合；早前 SHA 的宿主操作保留在本 README 前文，不冒充本 SHA 操作。 |
| 实际 UIA / 读屏顺序 | 待验及原因 | Windows-MCP 只看到 `EmptyWindowAutomationPeer`，无法观察读屏客户端事件顺序；这不影响截图证明实际窗口中可见的文字和计数。 |

![5c7161 Dark 980×640，当前选中长游戏名](host/final-5c7161ec-dark-980x640-long-selected-visible.png)
![5c7161 Dark 980×640，键盘搜索结果 10/53](host/final-5c7161ec-dark-980x640-search-10-of-53.png)
![5c7161 Light 980×640，当前选中长游戏名](host/final-5c7161ec-light-980x640-long-selected.png)

三张实际 Playnite 窗口图 SHA-256 依次为 `8301ECFB6FE89FBBB45FB0CCA584269D00B61C5B87FE1957CB8B1C37C8F1817D`、`A3CB260C8F91E63A9E161FC0031F2F2C72380AAF3BF78D136B103FF2D5E9B709`、`0CD4173FC4F3005F6AB9423AE024B37249976A7B931652EFA4DB741B2C89A04D`。窗口缩放为 100%；截图像素尺寸为 980×640。

**隔离宿主与程序集身份。** profile `.tmp/comfort-task5-host-5c7161ec/profile`，ProfileId `98612f9e-f854-4c65-a9a7-2ab41e8d6cab`。Playnite、扩展、Worker 与 Worker 数据目录均在此独立 profile；请求/事件管道分别是 `GameSaveCenter.Worker.Isolated.Task5.5c.d2373764e5e447f9abdb99b59cd54972` 与其 `.Events` 后缀。Worker 从 profile 自带的 `Extensions/GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec/Worker/` 启动，ProductVersion 为 `0.6.73+5c7161ece05a4bff0b9cebd32e1d1cc64608df4d`；主页状态栏显示 Worker 正常。

| 程序集 | SHA-256 |
| --- | --- |
| GameSaveCenter.Contracts.dll | `9CA5F05107ACB3D7E4BF96C1566B18150F7C44271EF764A13E480667A26656CB` |
| GameSaveCenter.Core.dll | `F5732DA0E848EF201A3B9CF012289756B8D26C0711B10191872E379A54C8B51D` |
| GameSaveCenter.Playnite.dll | `78A8760EF1580DD57C6990B4BA01DAD271CF386E71FB2867DD192D778AAE512C` |
| Worker/GameSaveCenter.Contracts.dll | `D336685710272A6F4A4563B236D609315285099C93025CD90C3FC5C8B3DC54D0` |
| Worker/GameSaveCenter.Core.dll | `CC802635B58DDA3A2F4E8CD3ABB4E857393E4F0A8C182BB0868112717CACDAC0` |
| Worker/GameSaveCenter.Worker.dll | `43F9BBAA2ACFF38555A4DB98C2194401F07D693506F85CAEA0C7F0864246369B` |

Worker 可执行文件 `GameSaveCenter.Worker.exe` SHA-256 为 `B9671CD2638DA596D400AEFDDA0F70F090703EE6CF9AF5DDB41046AF983AC20D`。七个文件的 ProductVersion 均与 5c7161 SHA 一致。Worker 数据库 SHA-256 为 `F8E546DE86749C79494EE6AD724742AA341F1D4C4FE4631C8E51562D63A7C31A`，复核 `integrity=ok`，包含 2 个合成游戏、53 条通知、46 条未读。启动时 Playnite 自动对一款合成游戏执行了 Ludusavi changed/new 匹配；本轮没有执行备份、恢复或通知批量操作。

Playnite 通过该 profile 的官方 `--shutdown --userdatadir` 退出，并用 profile、可执行文件路径及命令行身份检查确认无残留 Playnite/Worker。Worker 启动日志的退出码是 `-1`（随启动器结束），不把它记作 Worker 正常退出。

**自动化、离屏、宿主与产品门禁边界。** 本节新增的是可见 Playnite 宿主证据；没有新增自动化或离屏运行。此前的自动化/离屏结果仍按本 README 原段落引用。产品 SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 的一键入口已实际调用 `GameSaveCenter-Run.cmd` 并 exit 0；TRX 2,171 项（2,101 通过、0 失败、70 跳过），ZIP/PEXT、隔离安装 `0.6.73` 和六个程序集身份一致。Windows workflow [run #1822](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294) 的基线 [job 146788796101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294/job/146788796101) 与 SDK 10 [job 146788795819](https://github.com/Nikilua/GameSaveCenter/actions/runs/47864986294/job/146788795819) 均 `completed/success`。本轮没有修改源码、测试、脚本或资源，因此沿用 5c7161 的入口与双 SDK 门禁，不为纯文档追加构建。

Task 5 总项仍为“待验及原因”：当前 980×640 长标题已补齐两主题可见宿主证据；完整组合与真实 UIA/读屏顺序尚未在该 SHA 上验证。

## 2026-12-08 窄视口通知状态列

**对应清单与既有覆盖。** 清单第 5 项要求在 980×640、1040×700 阅读通知筛选、搜索与批量范围，覆盖长游戏名、未选中游戏和多行数据。既有最终宿主证据仍是 5c7161 下的 Light/Dark 980×640 长游戏名，以及更早 SHA 的批量已读、未选中游戏与 1040×700 多行场景；完整组合、最终 SHA 带数据宿主与真实 UIA 顺序仍未满足。本次只补通知表格在更窄内容视口中的状态列可见性子场景，不把离屏图算作 Playnite 实机证据。

**变更与前后结果。** 级别、通知标题、摘要、尝试次数、问题、时间列适度收窄，长摘要改为省略显示，状态列与现有水平滚动、虚拟化不变。基线与候选均使用 20 条合成通知、Light/Dark、减少动效。800 DIP 内容宽度下，基线总列宽 825 DIP、可视区 762 DIP，状态列在视口外；候选总列宽 777 DIP、可视区仍为 762 DIP，状态表头与“未读/已读”行内文本均可见。仍有约 15 DIP 空白延伸，因此水平滚动条继续显示。684 DIP 下候选总列宽 756 DIP、可视区 646 DIP，水平滚动可用，滚至右侧后状态列完整可读。

**自动化证据。** 改动前通知行为组 11/11 通过、0 失败、0 跳过；TRX SHA-256 `DCBAA15A245EA75ECE0074056182A6C79502B729D53DA544749D2CD15DB5DD0F`。候选 SDK 9.0.302 定向组 13/13 通过、0 失败、0 跳过；TRX SHA-256 `A2E9D8AF6DB96F5515B26456EBCBD48FA9DE9BF00C33EE63EA0450F9170CD50E`。用例验证 Light/Dark 的 800/684 DIP、状态单元可见几何、右滚动后状态单元、水平 Auto 滚动和虚拟化；既有命令和选择范围没有改动。

**渲染质量检查。** `scripts/render-qa.ps1` 在隐藏桌面完成，入口 exit 0，报告末行为 `render-qa OK`，主题 Light/Dark，无切换输入桌面；报告源提交为 `33150e601fc3a3366a6d18fac25487f8583f8439`，标记 `WorkingTreeClean=false`，故作为当前工作树离屏渲染检查，不声称为已提交 SHA 的宿主证据。WPF 技能检查插件源码扫描 27 个 XAML、0 error，现有 26 warnings 与本次文件无关。

| 类型 | 证据 |
| --- | --- |
| 前后离屏图 | [Before Dark 800](offline/task05-column-fit-20261208/before-dark-800x560.png)、[Before Light 800](offline/task05-column-fit-20261208/before-light-800x560.png)、[After Dark 800](offline/task05-column-fit-20261208/after-dark-800x560.png)、[After Light 800](offline/task05-column-fit-20261208/after-light-800x560.png) |
| 窄窗横向滚动后 | [Dark 684](offline/task05-column-fit-20261208/narrow-dark-status-after-scroll.png)、[Light 684](offline/task05-column-fit-20261208/narrow-light-status-after-scroll.png) |
| 自动化、布局测量和通用渲染报告 | [前测 11/11 TRX](offline/task05-column-fit-20261208/before-11-pass.trx)、[候选 13/13 TRX](offline/task05-column-fit-20261208/after-13-pass.trx)、[前测指标](offline/task05-column-fit-20261208/before-metrics.txt)、[候选指标](offline/task05-column-fit-20261208/after-metrics.txt)、[Render QA](offline/task05-column-fit-20261208/render-qa-report.txt) |

该子场景“已实施并验证”（自动化 + 离屏）；修改后同 SHA 的真实 Playnite 页面仍需复核。Task 5 总项保持“待验及原因”，最终入口、双 SDK CI 与宿主核验结果见下节。

## 2026-12-08 Task5 d525 最终入口与门禁复核

**对应场景与既有覆盖。** 清单第 5 项要求在 980×640、1040×700 下阅读通知筛选、搜索、时间、级别和批量范围，并覆盖长游戏名、未选中游戏及多行数据。前文保留的候选实机证据覆盖旧 SHA；本轮新增的窄列宽自动化和双主题离屏证据只证明列宽子场景，不能代替 d525 最终 SHA 带数据宿主操作。

**产品入口及构件。** 最终产品 SHA `d525b7e606156567e562f91df950a57a4d25ab1d` 已推送到 `origin/main`。根目录 `GameSaveCenter-一键构建安装运行.cmd` 调用了 `GameSaveCenter-Run.cmd`，正确隔离 profile 运行退出码为 0。入口摘要位于 `artifacts/build-diagnostics/20261208T004144628Z-d7976300/summary.json`：TRX 共 2,173 项，2,115 通过、0 失败、58 跳过、0 超时/异常；162 个 TRX、159 个隔离 WPF 类运行。ZIP `artifacts/GameSaveCenter-0.6.73-playnite.zip`、PEXT `artifacts/GameSaveCenter-0.6.73.pext`、隔离安装版本 `0.6.73` 均生成；安装报告列出六个插件/Worker 程序集，身份均为 `0.6.73+d525b7e606156567e562f91df950a57a4d25ab1d`，各文件哈希见 `artifacts/build-diagnostics/comfort-task5-root-d525b7e6-20261208/attempt-2/install-report.txt`。运行摘要的 `workingTreeClean=false` 是因为工作树存在多组未跟踪历史证据与 `tests/GameSaveCenter.Playnite.Tests/TestResults/`；未将它们纳入本批提交。

**同 SHA CI。** Windows workflow [run #1830](https://github.com/Nikilua/GameSaveCenter/actions/runs/47949799413) 对 d525 的基线 [job 147084583768](https://github.com/Nikilua/GameSaveCenter/actions/runs/47949799413/job/147084583768) 和 SDK 10 [job 147084583448](https://github.com/Nikilua/GameSaveCenter/actions/runs/47949799413/job/147084583448) 均为 `completed/success`。

**隔离宿主与缺口。** 安装报告将 Playnite profile、扩展目录、Worker 数据目录及私有 pipe 指向 `.tmp/comfort-task5-root-d525b7e6-retry2-20261208/profile`，进程身份记录为 PID 31484。自行完成首次配置后，Playnite 日志确认加载 `GameSaveCenter 0.6.73`；屏幕上显示的是空库主页，没有 Task5 合成通知行。profile 的 `GameSaveCenter` 数据目录没有 Worker 文件，报告中的私有 pipe 也未出现，故不能证明主页读取到了正确 Worker，更没有完成通知筛选/批量操作。Windows-MCP UIA 只暴露 `EmptyWindowAutomationPeer`；点击 GSC 侧栏目标两次都被自动审查拒绝（未识别控件、可能误点用户窗口），随后控制状态显示用户接管桌面，因此不再操作。该实机项与真实读屏顺序均保持“待验及原因”，Task5 总状态仍为“待验及原因”。

**误装与清理边界。** 首次入口运行漏设 `GSC_ISOLATED_PLAYNITE_USER_DATA_DIR`，将 d525 安装到了真实 `%APPDATA%/Playnite/Extensions`。事务 `artifacts/install-attempts/d1e10ae33ca3419eb43411c86fe58057.json` 证明原扩展被移动到 `.__old-57af63d970ff49f69a3733efab394e0f` 后该备份路径已不存在；没有可逐字节恢复的先前安装包。未对真实库执行任何导入、备份或恢复；后续不再写入真实 profile。紧接着正确隔离入口再次通过。错误尝试的构建/安装摘要与原始诊断保存在 `artifacts/build-diagnostics/`；它们不是通过证据。

**清理核对。** C/D 余量在检查前为 4.02/18.65 GiB，检查后为 4.01/17.65 GiB；本轮未删除文件（逻辑删除 0 B），这些余量波动不计作本轮回收。唯一 `.tmp/comfort-task5-root-d525b7e6-retry2-20261208` 共 263,451,277 B / 632 个文件，因隔离 Playnite 仍运行而保留。`artifacts/gsc-b/4e4d59bc`（284,714,126 B）是当前运行对应的最新构建，保留；旧 `artifacts/gsc-b/823bdf53`（290,541,583 B / 1,033 个文件）被 `artifacts/build-diagnostics/20261208T000149796Z-49098b6b/` 的入口/测试诊断引用，按证据留存规则保留。没有发现其他 `comfort-task5-root-*` 临时目录可清理。

## 2026-12-09 当前产品源适用性复核

**场景与源比对。** 对照[清单第5项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#5-编号)：980×640/1040×700 阅读范围、级别、时间、搜索和批量范围，覆盖当前游戏长名称、未选中游戏与多行通知。产品 SHA `4a9df01d816c199aabc16512746a4dd4fab77a75` 与本次文档 checkout `c38ed518be42ec0a498889e859a37f724fc3a41b` 的 `src/tests` 一致；通知页 XAML、`NotificationInboxView.xaml.cs`、`NotificationInboxViewBehaviorTests.cs`、`NotificationInboxReadActionsTests.cs` 与宿主 SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 完全一致，业务 ViewModel/命令没有变化。后续 5c716→4a9 的差异只在日历/主题资源，不涉及通知页。

**可复用证据与边界。** 5c716 的实际 Playnite 已在 980×640 深浅主题核对当前游戏长标题；深色键盘搜索到 10/53，Worker build identity、合成 profile 和私有管道见上节。由于通知页实现与当前 4a9 相同，这些视图场景可以复用为“已有证据满足”；同一 SHA 的 Task30 checkout 又对 4a9 相同的 `src/tests` 执行 `NotificationInboxViewBehaviorTests` 13/13 通过（见[Task30当前源摘要](../task-30-upgrade-host-20261206/README.md#2026-12-09-当前产品源迁移与页面回归)）。它们不替代 4a9 的根入口/安装程序集身份，也不证明本轮没有实际重放的完整筛选组合、真实读屏顺序或未在 980×640 宿主覆盖的 1040×700 组合。

本次只比较文件身份和既有记录，没有启动 Playnite或改合成数据；4a9 的根入口此前在宿主隔离预检处退出，未调用 `GameSaveCenter-Run.cmd`，当前 UIA 仍只能得到 `EmptyWindowAutomationPeer`。因此 Task5 的相同页面/操作子场景“已有证据满足”，最终安装身份、组合宿主与真实 UIA/读屏仍“待验及原因”，总项不升格。Task13 冻结验收仍最后执行。

<a id="task5-current-source-545-20261210"></a>
## 2026-12-10 当前产品 SHA 545 通知页源适用性复核

**清单场景与文件核对。** 对照[清单第5项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#5-编号)：980×640/1040×700 阅读通知范围、级别、时间、搜索和批量范围，覆盖当前游戏长名称、未选中游戏及多行数据。当前产品代码 SHA 为 `545180e884abe4b1957bd75fb8f1e56b7123f2a7`；相对 Task5 窄视口最终代码 SHA `d525b7e606156567e562f91df950a57a4d25ab1d`，通知页 `NotificationInboxView.xaml`、后端、通知 ViewModel、过滤/已读命令及通知行为/读操作/聚合测试均无差异。`DesignTokens.xaml` 的后续差异仅涉及行内日历资源，另两份测试差异为日历导航与设置页几何。

**已有证据与适用范围。** d525 当前源的 `NotificationInboxViewBehaviorTests` 13/13 通过及 Light/Dark 800/684 DIP 状态列可见性、水平滚动、离屏 Render QA 均已在本 README 和[Task30 当前源记录](../task-30-upgrade-host-20261206/README.md#2026-12-09-当前产品源迁移与页面回归)归档；由于对应通知文件在 545 中完全相同，这些自动化/离屏子场景可登记“已有证据满足”，不复制 TRX 或截图。5c7161 可见 Playnite 的 980/1040 宿主操作只证明当时的筛选和业务命令；d525 随后修改了通知列宽、摘要省略和紧凑视口排版，因此旧截图不作 545 当前列布局的实机证据。

**当前宿主与门禁。** 产品 SHA 545 的根入口、安装身份、TRX 2,184 项（2,114通过、0失败、70跳过）及 Windows workflow [#1869](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544) 双 SDK 成功已在[Task18 唯一最终 SHA 记录](../task18-calendar-isolated-host-870ee-20261206/README.md)维护；本次没有源改动，不重跑入口或 CI。当前隔离 PID `52964` 仍为 `Playnite.DesktopApp`、响应但主窗口句柄为0，命令行 CIM 查询被拒；没有重复启动或操作真实库。因此 545 当前列布局的带数据可见宿主与真实 UIA/读屏仍“待验及原因”，Task5 总项继续“待验及原因”。Task13 冻结验收仍最后执行。此批未删除文件；隔离运行环境及诊断保留。

## 2026-12-11 Task5 当前源 17324 定向复核

**清单场景、已有覆盖与缺口。** 对照[清单第5项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md#5-编号)：在980×640和1040×700读取通知范围、级别、时间、搜索及批量范围，兼顾长名称、未选中游戏与至少三行记录。此前的浅/深宿主操作与980×640长标题图均已在上文按各自产品SHA记录；它们不是17324的列布局宿主证据。比较历史宿主SHA `5c7161ece05a4bff0b9cebd32e1d1cc64608df4d` 到当前产品SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72`，通知页XAML和行为测试有改动：级别/通知/摘要/尝试/问题/时间六列的 `MinWidth` 合计由719降至650 DIP（减少69 DIP），摘要列改为字符省略。此前5c宿主图不能证明当前列布局；本轮未重开宿主，也未把离屏/测试结果冒充实际Playnite。

**当前源自动化与状态。** 当前checkout `fdb311d9a214b75a3479ecaf9a68507e099e13de` 的 `src/tests` 与产品SHA17324一致。SDK9.0.302 Release/net472/VSTest17.14.1隔离运行 `NotificationInboxViewBehaviorTests` 与 `NotificationInboxReadActionsTests` 共20/20通过、0失败、0跳过；包含紧凑/宽布局、双主题游戏范围焦点、横向自动滚动及绑定读取命令/安全范围。定向TRX `tests/current-source-17324-20261211/notification-inbox-sdk9.trx` SHA-256 `23458F5C2D7BB043F5771CB04E556772E5171840C0E9B2666A67A94948BA1271`；测试程序集 ProductVersion `0.6.73+fdb311d9a214b75a3479ecaf9a68507e099e13de`，SHA-256 `5D88534341E61E3D272DDF7C87CA2B332089D6D443C59A487D056A6D12A1E96C`。还原exit0，只有NuGet漏洞源不可达的NU1900提示；TRX、原始还原/测试日志ZIP SHA-256 `4A2B8B0D5F80B3BF00BE70BBE4658B4DBD3C3DBAD84C0918839B179E3D5734A7`。

| 子场景 | 状态 | 证据边界 |
| --- | --- | --- |
| 当前源列最小宽度与摘要省略、绑定读取命令和横滚保留 | 已实施并验证 | 当前源行为回归20/20；自动化不能代替可见窗口。 |
| 17324下980×640/1040×700的长标题、多行实机与真实UIA/读屏次序 | 待验及原因 | 已有宿主图来自旧SHA；当前UIA曾只返回 `EmptyWindowAutomationPeer`，本轮未声称复测。 |

产品SHA17324的根一键入口exit 0并确认调用 `GameSaveCenter-Run.cmd`；TRX 2,184项（2,114通过、0失败、70跳过），安装0.6.73、ZIP/PEXT及六程序集身份匹配。Windows run [#1890](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234) 的基线job [149353278424](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353278424) 和SDK10 job [149353279478](https://github.com/Nikilua/GameSaveCenter/actions/runs/48602715234/job/149353279478) 均completed/success；这是未变产品SHA的既有门禁，本批只跑当前源定向测试/更新证据，没有重跑入口或CI，也没有产品文件变化。Task5总项仍“待验及原因”。

**本批临时产物清理。** `.tmp/comfort-task5-current-17324-20261211` 是本批隔离构建输出：328文件、54目录、30,926,274逻辑字节；无重解析点、Git跟踪文件或工作树匹配。`Get-Process` 检查329个进程中可读模块清单均完成，0个模块路径命中该输出目录；测试命令已exit 0。仅删除此精确 `.tmp` 目标，确认已消失；C盘余量5,509,177,344→5,509,177,344（0），D盘22,911,102,976→22,942,318,592（+31,215,616）。保留当前源TRX/日志ZIP作为唯一证据。