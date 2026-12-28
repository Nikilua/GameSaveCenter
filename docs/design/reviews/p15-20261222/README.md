# P15 隔离宿主首次打开

产品提交 68f826f77。中文一键入口调用 GameSaveCenter-Run.cmd，SDK 8.0.423 退出 0，2356 通过、78 跳过、0 失败。安装报告 artifacts/p12-picker-20261222-report.txt。独立分支未触发双 SDK。

## 已验证

使用仓库 real-host-audit.ps1、全新标记配置、专用 Worker 和 8 款合成游戏。仅在审计配置预置 FirstTimeWizardComplete，关闭库更新，未操作个人库。沿用同一提交完整测试结果，审计安装使用 SkipInstallTests。首次主题配置为空导致宿主回退，另建配置指定 Playnite_builtin_DefaultDesktop 复跑，两个首页 PNG 的 SHA-256 一致。保留第二轮证据。

[宿主元数据](metadata.json) 和 [摘要](summary.json) 确认捕获的是 Playnite 中的 Dashboard 和设置。单屏 150%，插件视口 1313.33 × 898 DIP。此图是插件视口，未涵盖宿主外框。

![首次打开的首页](overview.png)

首屏顶部与工具栏均有“全部备份”，当前游戏卡突出“选择游戏”，环境检查位于全库概览、最近游玩和最近活动之后。此时底部 Worker 正常、Ludusavi 不可用。建议 V2 在首次使用时优先给出环境检查及禁用原因，保留单游戏和全库范围提示。

## 未通过与下一步

[种子清单](synthetic-library-manifest.json) 为 8/8，审计结束后只读查询专用 Worker 的 games 为 8 条、managed_save_games 为 0 条。两轮 SyntheticGameSelected 均为 false。[七个工作区](shared-picker-embedded-checks.json) 的同一选框可见且可聚焦，但没有起始选择，不能据此判断切页丢失了游戏。审计脚本退出 0 仅证明完成捕获。

下一步在 SelectSyntheticGameForCaptureAsync 分开记录 Playnite 命中、Worker 快照、选框候选、赋值后和切页后的身份匹配。保留首轮未选择结果，避免用刷新后的截图替代首次打开。未验收真实鼠标、跨屏、通知关闭后回焦和有图游戏。

## 86bd1e0f8 新库与再次打开对照

同一个隔离配置、八款合成游戏、150% 缩放，使用默认桌面主题。两次真实宿主审计均退出 0。

|观察点|[首次打开](trace-synthetic-selection.json)|[再次打开](warm-synthetic-selection.json)|
|---|---|---|
|Playnite 找到目标|是|是|
|已加载快照中的游戏数量|0|8|
|选框条目|0|8|
|选中检查|70 次检查后仍无候选，未赋值|第 1 次命中，赋值后和渲染后均匹配|
|跨工作区|[没有起始选择](trace-shared-picker-embedded-checks.json)|[七页均保留](warm-shared-picker-embedded-checks.json)|

首次选择报告写入时间为 12:58:53 UTC。第二次启动前只读核对隔离 Worker 的 games 表，8 行 descriptor_synced_utc 在 12:58:55.2741510 至 12:58:55.2749848 UTC。记录时间晚于首次采样，不能据此认定首次同步完成后页面会自动更新。下一步在同一宿主进程保留初始采样并单独观察同步后的刷新，不代替首次结果。

[再次打开的首页](warm-overview.png) 使用审计主动选择的合成游戏，不能证明自动记住上次选择或真实鼠标命中。中文一键入口调用 GameSaveCenter-Run.cmd，退出 0，2357 通过、78 跳过、0 失败。安装报告 artifacts/p15-86bd1e0f8-report.txt。独立分支未触发双 SDK。

## 0cedb91ba 同进程自动刷新

[初始检查](passive-synthetic-selection.json) 共 58 次，Playnite 已找到目标，已加载快照和选框均为 0。采集首帧后停留首页，未手动刷新或赋值选择。[逐次观测](passive-synthetic-passive-refresh.json) 起点没有选择，5393 ms 时快照与选框均为 8 项，目标在快照、列表、选框中均匹配，并已选中。这是首帧采集之后的观察时长，不能换算成应用启动耗时。

[切页记录](passive-shared-picker-embedded-checks.json) 的起点仍是未选择，随后六页均有选择。记录没有对比随后六页的具体 ID，不能替代再次打开时的七页保留验收。

中文一键入口调用 GameSaveCenter-Run.cmd，退出 0，2357 通过、78 跳过、0 失败。隔离安装及启动通过，报告 artifacts/p15-0cedb91ba-report.txt。独立分支未触发双 SDK。
