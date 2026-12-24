# V7 维护中心：67898da 修正后的真宿主再验

[8cda 正式改前](../20261223-v7-before-8cda/README.md) → [521 首批改后](../20261223-v7-521-after/README.md) → 精确 `67898da3cece9ca41cd43f4ef9733e2214a286fe`。真实隔离 Playnite 10.56 [同一次运行](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230)：[深窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17634645795)、[深宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17634811627)、[浅窄且减少动画](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17634660427)、[浅宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17635205599)。4 路由 × 4 实尺 × 2 主题全部使用 100% DIP 生产视口；[32 对原图 SHA、实际页签和计数](maintenance-paired-matrix.tsv) 亦记录相对 521 的 RGB 变化。根入口与标准双 SDK 分别按其实测作业签收，截图不是发布门禁。

| 实尺 DIP | 8cda 原首屏行数／行顶 | 678 深色 | 678 浅色 |
| --- | --- | --- | --- |
| 620×500 | 无整行 | 1 / y368 | 1 / y368 |
| 980×640 | 1 / y405 | 1 / y356 | 1 / y356 |
| 1280×800 | 1 / y332 | 1 / y332 | 1 / y332 |
| 1600×900 | 1 / y332 | 1 / y332 | 1 / y332 |

- 8 张队列原图与 521 对应实际尺寸 RGB 全同。真实 Worker 一条暂停的媒体待传行；620 首屏可读“等待队列 / 媒体”“仅确认本地副本已保留”，状态详情仍可水平滚动到达。980 起同屏可读“待上传 · 尚未重试”。980 行顶提前 49 DIP；宽屏不退化。1600 未选条目时右栏属于空详情，不表示已传或远端已验证。
- 两主题诊断概览的真实夹具为自动巡检已停用、尚无历史结果；可同时读“恢复巡检：当前未运行（自动已停用）”、独立历史标记“尚未运行”及“立即巡检”，未给已停用任务虚构下次运行。没在正式截图夹具启动巡检；主动巡检加已有历史失败状态根/双 SDK 回归另记。深色1600原画面同时显示首次环境检查“1 项失败，0 项需注意”、Ludusavi不可用、Rclone未配置、数据和存档目录通过。源码两处用同一 Ludusavi 可用性判定，不可用计一项失败，未配置 Rclone 跳过；画面未展开失败逐项详情。这是首次环境检查，不是问题列表非空证据：两表仍各实测 0。
- 浅宽 1313×898 真宿主 [原始保留策略视口](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17635205599)（`ui-qa/blueprint-host/embedded-current/dashboard/viewport/tab-保留策略.png`，SHA-256 `c26c77d1ee99f81d1d4b589a374eda1af9423aaddd2ec3899b1139bb4ee82607`）对照 521：未测的索引体积、目录文件长度、磁盘剩余和容量都为“未知”，不再显示 `0 B`。显示“尚未分析，历史逻辑新增范围未知”“尚未检查已索引版本的归档路径”，实际“刷新分析”仍在。本次宿主未触发存储扫描；真实 Worker 返回的查询零/不存在目录由独立回归覆盖。左侧 A 游戏的 1 个索引版本并非未运行的全库统计，右下全局清理仍未生成预览；没应用任何清理。独立真宿主滚动总高度由 2120 到 2104，取三段且完整性通过，不将其当成首屏。
- 问题列表和进程映射表仍是实际零记录；未用伪造错误充数，不证明非空处理、进程绑定、设备冲突或迁移。未从 100% DIP 推断实际高 DPI/实体输入/系统高对比。

## 独立真实预览与 V6 续验

- [浅窄且减少动画](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17634660427) `v7-maintenance-retention/preview.json`：`verified`，阶段 `complete`，835 ms。 真正生产按钮只调用一次只读预览，实际 SQLite A1/B7 的前后索引一致；B 索引 7、建议保留 1、候选清理 6、健康恢复点保护 0。真实 `01-B7-read-only-preview.png` 620×500 SHA-256 `8533dee93ffbbc524da6a7870f6f05e14d911d28a09d0ec8ad6d54fc524197ff`。返回原 P2 场景。预览前缓存已有 7 条，不证明冷/错缓存、跨游戏切换、实际归档文件、真实删除或全库清理。
- [深宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17634811627) `v6-trainer-draft-actions/draft-transitions.json`：`not-verified`，阶段 `verify-scope`，4 ms，`not-enough-original-host-report-time`；完成的过渡 0 个。时间保护先于任何 A/B、Picker/拟稿/Worker 写入；未启动任何工具。不可把此次辅助诊断或早期独立控件规则通过称为实际宿主 Cancel/Discard/Save。原始否定回执 SHA-256 `a554a69b045ceff88308ef266b5715e89545a96f24d5cf487e8a9c7d01b01d38`。
- 浅宽保留策略独立长滚动表面 `ui-qa/blueprint-host/embedded-current/dashboard/scroll-surfaces/embedded-current-maintenance-保留策略__scroller-0.png`，实际 995×2104 PNG，SHA-256 `06c60925cdeb3e121e33b1455db8cefd6fca72e9255059cb1bc0396e4948a39e`。多段滚动面不按首屏高度比较。

[宿主根入口与专项门禁](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230)、[Windows 双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728260) 的结果按独立日志签收，本记录没有根据截图为根入口或双 SDK 判绿。实际 OS 高对比的可选探查仍被 Windows 测试机未配置系统对比方案的前置条件阻断；[原始诊断](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17634785239) 显示原状态关闭且 Scheme 为空、未激活或恢复主题，非实体高对比或宿主通过。受控 WPF 高对比是独立门禁。
