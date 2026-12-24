# 首页 V2 / 937 正式修改前配对

GitHub [run 51001291826](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826)，SHA `937501bac9cb087aab9c6161cfded6c97474936b`（未含 V2）。8 图共覆盖 4 个尺寸、2 种主题，各图来自 Windows 隔离合成 Playnite 10.56，使用各 ZIP 内 `ui-qa/blueprint-host/workspaces-p2-embedded/workspace-captures.json` Home route：`Route=home`、`ViewType=OverviewView`、`SourceKind=EmbeddedPlaynite-HostedSyntheticWorkspace`、`FixtureGameSelected=true`、`captured-exact-content-size`、DPI=(1.0,1.0)。JSON commit 与 ZIP summary 一致，请求/实际渲染区域 DIP/PNG 像素一致；每个 PNG SHA256 与该 manifest 相符，整个 ZIP SHA256 同 GitHub API 一致。图像逐张查看，所有 k=(主题、尺寸) 的 PNG 与先前 ed 对应尺寸逐一比 SHA-256，8 张全部字节一致。1313×898 图不作为配对。

| 实际 DIP 和像素 | 暗色工件 | 浅色工件 | BEFORE 首屏位置（y 自 PNG 顶部，约 DIP） |
|---|---|---|---|
| 620×500 | 17522748184 | 17522468185 | 游戏卡 151–275；全库标题 295，数字卡 322–456；内容底 472；未见最近游玩、优先指引或任务。 |
| 980×640 | 17522748184 | 17522468185 | 游戏/全库同上；最近游玩 y482、最近活动 y552、活动行顶 578 但被内层裁切；无优先指引、风险操作和任务。 |
| 1280×800 | 17523762677 | 17524246441 | 游戏卡 108–191，统计 239–311，最近活动 433–481，优先提示（先完成环境准备）500–611，主操作 536–572，任务顶 625；独立风险栏未见。 |
| 1600×900 | 17523762677 | 17524246441 | 游戏、统计、活动和优先提示 y 与 1280 相同；独立风险栏在任务旁可见，y625–759。 |

真实画面显示：同一合成游戏 `GSC Audit Synthetic 001`，无封面，当前游戏入口「查找存档路径」，Worker 正常但 Ludusavi 不可用，全库有效值 2 / 8 / 3.18 MiB（索引）/ 0；全库「全部备份」入口与当前游戏动作不同。宽屏能看见「先完成环境准备」，窄屏在首屏完全看不见。这些是实际合成宿主图，不证明真实用户目录、云传输、物理输入或 OS 高对比度。窄浅色 lane 为减少动画；宽浅色为普通 lane。同一业务夹具适合对应阶段配对，不应以截取宽屏代替实际窄屏。

AFTER 须用真宿主相同夹具与四尺寸，逐记录 Banner 底、优先条与可操作 CTA 顶底、数字卡及滚动底。需证明优先条位于游戏下、全库上且 620/980 首屏可操作；正常时无冗余风险条但全局 Refresh 仍可用；已返回四个业务值不变，另行核首读失败/真离线/缓存模式。此文件是 BEFORE，不表示 V2 AFTER 已实施或验收。
