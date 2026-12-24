# V7 维护中心：521053d 第一轮真改后

[精确 8cda 改前](../20261223-v7-before-8cda/README.md) → `521053dfe639a09339add06ab9044cf91a139215`，实际隔离 Playnite 10.56 [同一次运行](https://github.com/Nikilua/GameSaveCenter/actions/runs/51261220632)：[深窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51261220632/artifacts/17633206665)、[深宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51261220632/artifacts/17632942592)、[浅窄且减少动画](https://github.com/Nikilua/GameSaveCenter/actions/runs/51261220632/artifacts/17631973838)、[浅宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51261220632/artifacts/17632757859)。4 路由 × 4 实尺 × 2 主题全部使用 100% DIP 生产视口；[32 对原图 SHA、实际页签和计数](maintenance-paired-matrix.tsv)。本提交的根一键另有巡检既有 Windows 回归，本文不以截图掩盖旧门禁，不作为已通过的发布交付。

| 实尺 DIP | 8cda 改前首屏行数／行顶 | 521 深色 | 521 浅色 |
| --- | --- | --- | --- |
| 620×500 | 无整行 | 1 / y368 | 1 / y368 |
| 980×640 | 1 / y405 | 1 / y356 | 1 / y356 |
| 1280×800 | 1 / y332 | 1 / y332 | 1 / y332 |
| 1600×900 | 1 / y332 | 1 / y332 | 1 / y332 |

- 云端队列的同一真实场景是 1 条未选中的待上传媒体、只保留本地副本、队列暂停，没有远端核验、上传、重试或确认。620 首屏行已完整露出**垂直高度**；等待队列、媒体、游戏和本地副本保证可读，最后“状态详情”列仍经原水平滚动。980 及宽窗可看到待上传/尚未重试，重复页脚无下一页时不显示；没有用空表替代原工作流。
- 窄窗诊断概览的恢复巡检卡只剩一行和原“立即巡检”，取消“下次/下轮”文案；“尚未运行”还作为摘要状态和行徽标，非冒充实际已运行。620 环境健康约 y430→367，原来折下的 Worker 第一条信息已露出。问题列表和进程映射表仍是实际零记录；Dark 980 当前宿主进程映射编辑器的目标预选已变（同一虚拟游戏，未提交绑定），不把它当作表内一条映射、迁移或非空定位证据。
- 启用/运行中巡检、非空诊断、设备冲突、隔离下载、自愈、进程映射写入、物理 DPI 和系统高对比不能由此图矩阵推断。

## 独立真实预览与 V6 续验

- [浅窄且减少动画](https://github.com/Nikilua/GameSaveCenter/actions/runs/51261220632/artifacts/17631973838) `v7-maintenance-retention/preview.json`：`verified`，阶段 `complete`，826 ms。 真正生产按钮只调用一次只读预览，实际 SQLite A1/B7 的前后索引一致；B 索引 7、建议保留 1、候选清理 6、健康恢复点保护 0。真实 `01-B7-read-only-preview.png` 620×500 SHA-256 `8533dee93ffbbc524da6a7870f6f05e14d911d28a09d0ec8ad6d54fc524197ff`。返回原 P2 场景。预览前本地缓存已有 7 条，不证明冷/错缓存、跨游戏切换、实际归档文件、真实删除或全库清理。
- [深宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51261220632/artifacts/17632942592) `v6-trainer-draft-actions/draft-transitions.json`：`not-verified`，阶段 `verify-scope`，2 ms，`not-enough-original-host-report-time`；完成的过渡 0 个。是保留宿主报告的既有时间下限在读取 A/B 与启动选择器前拦下；没有评估新筛选或草稿流程，不是产品弹窗判断。
- 浅宽保留策略独立长滚动表面 `ui-qa/blueprint-host/embedded-current/dashboard/scroll-surfaces/embedded-current-maintenance-保留策略__scroller-0.png`，995×2120→995×2120 PNG，改后 SHA-256 `c9b7b0e36f90d5a834b24dab37d2646a2d7c8257bf34f6609d2993d1d965e5a7`。多段滚动面不按首屏高度比较；负/空的估算状态不假报释放量。

独立浅宽 `tab-保留策略.png` 的真实**完整视口**另作同条件对照（1313×898@100%，不计 32 组）。8cda 改前 SHA-256 `a18c305894a459c191cf99d26a40adaad142a063841f5047f8112b875e7ce39c` → 521 改后 `6462d5aea9a16ee004b3daac5afd06a4b69d80fa55bbd274cda3ede9c8da5a92`。两图实际当前 A 一条索引、尚未预览；新版全局模拟卡只显示“尚未生成全库清理预览”，不把未跑写成 0。旁边旧“备份存储分析”卡仍在从未分析时把默认值渲染为索引及磁盘剩余/容量「0 B」，并列“目录不可用、不能按 0 解释”；源码确认这些 0 没有实测，不能作为测量结果，定点更正另待。真实正值或有测量的 0 另当别论。
