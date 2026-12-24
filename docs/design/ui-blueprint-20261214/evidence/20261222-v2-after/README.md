# 首页 V2：正式改前和真实宿主改后对照

- BEFORE：`937501bac9cb087aab9c6161cfded6c97474936b`，[run 51001291826](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826)。
- AFTER：`cc754301856e1e018f576dae36b04a61d4ac9ee0`，[run 51006542141](https://github.com/Nikilua/GameSaveCenter/actions/runs/51006542141)，独立 Playnite 10.56，使用合成 GSC Audit Synthetic 001、独立 Worker/数据；不是用户真实存档。四档请求=实际内容DIP=PNG像素，100%，两主题。窄浅色仍是同条件减少动画，宽浅色是普通。
- 逐项核对 ZIP API SHA-256、ZIP 内文件 SHA-256、人工看图、`Route=home`、`OverviewView`、`FixtureGameSelected=true`、实际尺寸与 `EmbeddedPlaynite-HostedSyntheticWorkspace`。`y` 为原始 PNG 座标，100% 时与内容 DIP 一致；按钮颜色内部的可重复测量略缩于实际边框。

| 内容尺寸 | BEFORE 风险 CTA y（半开区间，颜色内区） | AFTER 风险 CTA y（颜色内区） | AFTER 真值/可读性 |
|---|---|---|---|
| 620×500 Dark / Light | 首屏不可见 | 328–362；外框约327–363，完整首屏 | 保持当前游戏「查找存档路径」与分开的全库「全部备份」。风险卡 y283–370。全库卡 y411 开始，前两数字底自然越过内层 y458，后两在下方；右栏滚动条实际可见。不能把这张首屏当作四指标实图。 |
| 980×640 Dark / Light | 首屏不可见 | 328–362；外框约327–363 | 同样的风险卡 y283–370，真实全库指标 y411–545，2／8／3.18 MiB（索引）／0 完整，最近游玩空状态与「查看全部」一行。 |
| 1280×800 Dark / Light | 537–571 | 224–258，提前313个像素；外框约223–259 | 风险卡约 y200–281，四真指标同一行 y322–394 完整，实际最近活动与最近任务首屏可读；低频风险详情自然向下滚。 |
| 1600×900 Dark / Light | 537–571 | 224–258，提前313个像素；外框约223–259 | 四真指标同一行完整；近期任务与原“风险与提醒／启用所选保护”“需关注事项／打开维护中心”并排保留，风险按钮没有取代原保护卡。 |

## 工件及配对

| 尺寸 / 主题 | BEFORE 工件 | AFTER 工件 |
|---|---|---|
| 620×500、980×640 深色 | [17522748184](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17522748184) | [17525851272](https://github.com/Nikilua/GameSaveCenter/actions/runs/51006542141/artifacts/17525851272) |
| 620×500、980×640 浅色 reduced | [17522468185](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17522468185) | [17525875039](https://github.com/Nikilua/GameSaveCenter/actions/runs/51006542141/artifacts/17525875039) |
| 1280×800、1600×900 深色 | [17523762677](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17523762677) | [17524768886](https://github.com/Nikilua/GameSaveCenter/actions/runs/51006542141/artifacts/17524768886) |
| 1280×800、1600×900 浅色 | [17524246441](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17524246441) | [17526520758](https://github.com/Nikilua/GameSaveCenter/actions/runs/51006542141/artifacts/17526520758) |

配对 TSV 每行记录同主题同宽高的前后 SHA、精确截图与 ZIP 双哈希、CTA 像素测量和局部证据边界。原始 BEFORE 与 AFTER PNG 字节均随配对证据 ZIP 交付，不是重制、裁剪、拼贴图。两种主题均逐张查看对应四原图。

## 620 下折的证据边界

两份 cc 窄工件额外已有 `ScrollSurfaceFull` 原图：真实 `OverviewStackScrollSurface` 在起始约 997×786 宿主读取完整内容，679×1065 px、viewport 653 DIP、extent 1077 DIP、`EmbeddedPlaynite` / `CapturedAndValidated` / `CompletenessValidated=true`。暗色 SHA `37184a7b5498ecfac51c02f59b3bc975dc0f16288a33c7c04f3882a5c8ee5007`；浅色 SHA `84d69bc226b0d38cc4dc59c8186a25de01514056a7e69f9765eb7a9071326bd9`。两张全滚动图的四项统计都完整可读，无静态文本咬边；证明数据仍在真实滚动容器，**但不是精确 620 DIP 的滚动/输入证据**。与 620 配对图相同的任务夹具并不等于同一时刻业务快照（全滚动图早阶段云状态为“未启用”，620 route 同夹具显示“待上传”）。

原 routine 保持顶部全库按钮与 Banner 当前游戏动作，不为了让 620 四统计全挤在初屏而缩字或去除风险操作。新独立诊断补丁不计入 cc 成绩；下一候选由真 UIA Focus 检测首屏命中、区分两条实际命令、逐个读四真 TextBlock（允许只读页滚动，再恢复原 offset/焦点），不调用环境检查、备份或其它业务。

## Windows 验证状态

四个指定主题/尺寸 Playnite 截图 job 均已通过，独立 V2 STA 与根入口/双 SDK 的原始产物另核，不由截图代替。host run 内另外的 OS 高对比三页（独立 WPF，非 Playnite）探查 job 157472069394 为失败，受控 WPF 高对比 job 157472068896 成功；与本报告常规主题分开。截图没有物理键鼠、实际业务命令执行、真实云账户或 OS 模式验收。
