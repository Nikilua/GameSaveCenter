# V6 修改器中心：8cda777 真宿主再验

精确 `8cda777a40d63fc13a9fdfe78e8db2c5db8b23cf`，[真实宿主运行 51254368581](https://github.com/Nikilua/GameSaveCenter/actions/runs/51254368581)：[深窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51254368581/artifacts/17629987876)、[深宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51254368581/artifacts/17630333407)、[浅窄且减少动画](https://github.com/Nikilua/GameSaveCenter/actions/runs/51254368581/artifacts/17630011392)、[浅宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51254368581/artifacts/17629742866)。实际嵌入 Playnite 10.56，隔离 Worker，100% DIP。与[上一轮 54c 真图](../20261223-v6-54c-corrective-after/README.md) 核对 8 空＋8 有绑定数据，共 16 张 [原图路径与 SHA、逐像素对照](trainer-pixel-pairs.tsv)。16/16 RGB 一致；四档配对用原四个真实尺寸，不以截图推断当前门禁通过。

- 620×500 / 980×640 唯一绑定行 y244、h58 DIP；1280×800 / 1600×900 y200、h58 DIP。16 张均为正式生产视图；每 lane 独立真实 B 的 ToolId / VersionId 和相同的无脚本 CT SHA，A 空、存储禁用且未启动工具。
- 浅窄清楚显示原全部导入/页签、工具名、完整版本、已就绪／未启用及详情入口。深窄两条真实 R6 暂态 toast 仍盖住部分内容；未关闭或替换这些图。实际深浅宽窗原来源/运行条件行中的“手动启动”仍可见；绑定修复只让现有可见标签的 DataContext 明确取当前所选工具，没有加第二条假标签。文件就绪与持久禁用是两种不同状态。
- 签收范围限上述宿主姿态；未做实体键盘、真实读屏、实际高 DPI 或系统高对比。Windows 一键和[双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51254368577) 各自以实际 job/原件为准。

## 隔离真实辅助场景

- 取消／放弃／保存（[深宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51254368581/artifacts/17630333407) `v6-trainer-draft-actions/draft-transitions.json`）：`not-verified`；阶段 `select-B-in-real-game-picker`，357 ms，`Sequence contains no matching element`；真实完成转移 0 项；原画面恢复 False。
- 移动／缺失／恢复 CT（[浅宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51254368581/artifacts/17629742866) `v6-trainer-missing-file/missing-file.json`）：`verified`；阶段 `complete`，641 ms；原路径/字节恢复 True，有凭据画面 2 张；Worker 三次精确 A0/B1，真实缺文件提示重新导入/启动禁用，恢复原文件后正常，非外部重新定位。。

作用域仅为 GitHub 一次性托管私有 profile；没有调用外部启动、联网或复制到用户路径。辅助结果不抹去 54c 的负收据。
- 深宽实际选择器已打开，但未在生产 `ItemsView` 找到 B，前置原 A 已验证，未改草稿、未选择 B、未进入确认。原始真实选择器另图显示搜索空、状态「已安装」、平台「全部」，没有结果；生产默认安装筛选排除了当前用例未安装的 A/B，旧 `Single` 未等待这些实状态。这是采样夹具问题，不等于草稿守卫通过或失败。
- 浅宽缺文件与恢复各为实际 1280×800 PNG：`missing.png` SHA-256 `0219db36582917250318db085bf866eedbe6df36f4a5a7471088af63dd2690be`；`restored.png` `9837e440e405ae9668497cd29982042bb7cc57fa33be29d2d9a138dcb95f200e`。缺文件时较长状态使左列版本末端省略，右侧原完整版本、缺文件处理提示和禁用的启动仍清楚；恢复后原完整列表版本与「已就绪／未启用」回来。两图同一私有 B `b8dd2edc-ed28-45a0-97d5-b4cfc4893018`，真实 ToolId `28865a4ef597434bba6eca3983024733`、VersionId `6c87b11efde0407ab34c43d8fc876e27`、原摘要 `8c3426efbe49a7f925e7c5752f93096574cede5c5f4462a9c8661c640a901e19`。仅自然缺失/恢复，不把 CT 当外部启动项或调用重新定位。
