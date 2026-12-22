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
