# V5 任务、通知：真 Playnite 首屏对照（0127272）

- 改后：`0127272450e9443069ac26b6f2c2864d4bdc10fd`，[宿主运行 51233189598](https://github.com/Nikilua/GameSaveCenter/actions/runs/51233189598)。原件：[深色窄窗](https://github.com/Nikilua/GameSaveCenter/actions/runs/51233189598/artifacts/17621089154)、[浅色窄窗·减少动态](https://github.com/Nikilua/GameSaveCenter/actions/runs/51233189598/artifacts/17620792965)、[深色宽窗](https://github.com/Nikilua/GameSaveCenter/actions/runs/51233189598/artifacts/17620509189)、[浅色宽窗](https://github.com/Nikilua/GameSaveCenter/actions/runs/51233189598/artifacts/17622091633)。四个截图 job 分别成功；这是视觉证据，不替代同一 SHA [双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51233189575)和一键构建。独立 Windows 系统高对比探查仍红，受控 WPF 高对比三页为另一项。
- 改前：[同场景基线](../20261223-v5-before/README.md)，任务和初始空通知使用 `e4646f1`，真实宽窗未读通知为深 `e4646f1`、浅 `97528db`（11 个相关源码路径的 Git blob 一致，基线已列）。[measurements.tsv](measurements.tsv)按同主题/动态设置/实际尺寸匹配 12 项，逐项保留两端 SHA、原件路径、哈希与动态 Worker 任务 ID；文件和场景匹配，不假定不同隔离会话的任务 ID 相同。
- 真 Playnite 10.56 内嵌，Windows 渲染比例 100%，不是离屏、Orbit 或改尺寸后裁图。唯一任务由真实隔离 Worker 本机导入产生，为全局「公共媒体收件箱 · 媒体归类」，成功且 0 自动/13 待人工；四份改后样本和改前原件的 13 个输入文件内容/字节/预览口径 SHA-256 同为 `6ee09cdb7094d184c0187a2004f778456871a9afce6c9f10195a6c4fadbb1a9e`，未触及外部传输/用户库。

## 看见的变化（深浅一致）

| 真实内容区 | 任务完整且选中行：改前→改后（首行 y，DIP） | 首屏与取舍 |
| --- | --- | --- |
| 620×500 | 1→1（300→300） | 「媒体归类」「已完成」「成功」完整；100% 仍不在首屏，公共媒体收件箱列右缘仍收窄，详情入口可见，本常态图未验证窄窗抽屉操作。 |
| 980×640 | 1→1（300→300） | 完整任务类型、阶段、状态及 100% 可读，队列未被结果面板挤掉。 |
| 1280×800 | 1→1（269→269） | 「任务结果」「已完成」由首屏以下进入首屏（文字约 y701/725），完整摘要仍须滚动。 |
| 1600×900 | 1→1（284→284） | 右栏结果标题约 y568→265；现有真实结果摘要约 y310–340，技术详情折叠入口约 y463，其后仍有查看关联游戏、复制、重试、取消及时间线。未点击这些动作。 |

通知：997×786 深/浅均为**初次呈现 0 行**，不是 Worker 没有通知的断言；1313×898 深/浅均为 **1 条未读全局成功通知**，选中行 y299，呈现「全部游戏 · 包含未关联游戏的通知」，真实通知 Game ID 空，详情「最近任务 ID」分别等于同进程隔离 Worker 的 `bfb8106d3a044e2ba084263153a83341` / `d4b3bab153d8415683dcf64eef4369cf`。两个真实瞬时 toast 覆在界面右上角，不影响选中行和对应详情的证据；不把 997 的空场景当成 1313 的未读场景。选择并显示详情没有在此场景自动标记已读，不代表已经实测手动已读、真实同名游戏范围或者打开最近任务及返回。

## 独立真动作与保留范围

- 深色 980×640 的 [R4 原件](https://github.com/Nikilua/GameSaveCenter/actions/runs/51233189598/artifacts/17621089154) `round3-task-filters/task-filter-evidence.json`（及 6 张同 SHA PNG）在 3,473 ms 内让实际 Worker 的唯一任务 `f90df85d85af4b0193e4c8ee235cc101` 经「默认、精确 ID＋已完成、冲突状态远端 0、页内清除、离开前、返回后」得到 1→1→0→1→1→1；实际清除入口与保存的过滤快照均命中。属于受控 WPF 操作的真宿主，不是物理键盘。
- 源码对照：Task XAML 38 处／34 个唯一显式入口声明，Notification 11 处／10 个，Command、Click、KeyDown、PreviewKeyDown、MouseDoubleClick、SelectionChanged 未减少。静态清点不能替代动态验证；本证据不覆盖同名游戏 A/B 宿主写入、通知已读动作、真实失败任务重试／取消、稠密数据/滚动、物理高 DPI 或系统高对比，也不把媒体 R6 当成任务重试。术语与选择契约的受控测试，与这里的截图和 R4 操作分开计数。
