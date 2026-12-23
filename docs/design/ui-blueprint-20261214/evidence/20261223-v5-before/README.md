# V5 正式版改前实拍：任务与通知

任务中心和通知收件箱是不同工作区，后者不是「媒体待归类」。以下截图来自隔离 Playnite 10.56（真实 Worker、合成媒体输入、100% DPI），不是渲染替身或用户图库。逐样本的实际 DIP、主题、真实提交、run/工件、任务 ID 和原 PNG SHA-256 见 [manifest.tsv](manifest.tsv)。阶段代码及其后续业务行为仍要独立验收。

真实原件：[e464 暗窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51226757737/artifacts/17617907971)、[e464 浅窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51226757737/artifacts/17619041708)、[e464 暗宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51226757737/artifacts/17619061971)、[e464 浅宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51226757737/artifacts/17618647973)。浅色有数据通知来自[975 浅宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51221236468/artifacts/17615194623)，[cd5 暗宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51224096554/artifacts/17617892536)另作同场景独立印证。

## 任务中心：e4646f1 八个样本

同一视觉状态：公共媒体收件箱真实扫描任务（自动归类0、待人工13）、一行已完成且选中。各跑道独立生成 Worker 任务 ID，不应要求暗浅或前后为同一 UUID；每张样本必须在本跑道真实映射同任务。

| 实际 DIP | 两主题首完整行 y | 真实首屏边界 |
|---|---:|---|
|620×500|300|状态、详情入口在；任务类型/游戏文字截断，进度值未进首屏|
|980×640|300|100%进度和详情入口在；类型/名称仍截断|
|1280×800|269|列表后才见详情开头，终态结果在折下|
|1600×900|284|右侧约 y568 才到结果，多项次级元数据在前|

e464 的暗窄 R4 六帧另证：使用现成真实任务通过查询过滤、远端筛到零、内联清除、离开与返回；不等于这八张常规图同时覆盖运行/失败/重试或实体输入。

## 通知收件箱：空态与有数据不要混配

| 状态、实际 DIP | 暗 | 浅 |
|---|---|---|
|初始真实空态，997×786|e464 / 17617907971|e464 / 17619041708|
|真实1条未读全局成功，1313×898|e464 / 17619061971|97528db / 17615194623|

两张带数据图是同种实际公共媒体扫描完成通知、同一摘要（0自动/13待人工）、同样未读、同为全部游戏，均带刚出现的暂态 toast；首行 y299。当前界面仍写「当前游戏…使用 Playnite 游戏 ID 匹配」，但筛选器是「全部游戏」，该真实全局通知无游戏 ID；不能从界面文案推断已读写入范围。两源的通知详情“最近任务 ID”分别与**该运行自身**的1600任务详情与真实 Worker `ImportTaskId` 相等：e464 暗 `f2482d5f41a640b49d77746c7af00180`、975 浅 `8440b3b07c2d424db64511024541bdc2`。cd5 暗的独立旁证对应其自己的 `f85a5298c38a46eda9106a204557fa18`。比较改后时应同主题、真实尺寸、数据状态和 scope；若没有 toast，注明而不是混算其遮挡。

e464 的997空图不证明 Worker 没有通知：现有普通捕捉只等宿主渲染，通知列表异步读真实 Worker。无需先改捕捉流程；若 V5 改后无法得到同态有数据图，再补隔离采样。宽空态不代替带数据宽图，未采997带数据也不算已验。

### 通知旧源画面为什么能对照

对 `97528db9d59edec25631166fca29318d6b5b81fd`、`cd5ee9fa360f9c493991950e2b6f2fb13e24c5e5`、`e4646f108efbf1800538236070652276247a3989` 分别读取 Git blob，下列11个相关文件逐一相同；三个 commit 不合称为同一个构建。e464 相对 cd5 是 Gallery 新测试夹具和文档修正；本轮这两页面沿用旧版 UI 和真实通知生成链路。

| 相关文件 | 三个提交共用 Git blob |
|---|---|
| `src/GameSaveCenter.Playnite/Views/NotificationInboxView.xaml` | `69f1347cffa7231e9a70b17ec074aad60031a40d` |
| `src/GameSaveCenter.Playnite/Views/NotificationInboxView.xaml.cs` | `30ff7e7f7379a8475c1eb8c13e7bfc3329a08644` |
| `src/GameSaveCenter.Playnite/ViewModels/DashboardViewModel.Notifications.cs` | `a93d9180b17eb69ea054753d8fa4a43c3fb1a69a` |
| `src/GameSaveCenter.Playnite/ViewModels/NotificationInboxFilter.cs` | `dc7bc2a44bb89a1ed62a12a1c745156636a143b2` |
| `src/GameSaveCenter.Playnite/Diagnostics/RealHostUiAuditService.cs` | `8dbd4b56dd57e8bebf4c846d690b37f1e5d56a12` |
| `src/GameSaveCenter.Playnite/Themes/WpfUiProduction.xaml` | `5c6e2def83392ca403ec16d298ad48e098d4568d` |
| `src/GameSaveCenter.Playnite/Views/TaskCenterView.xaml` | `f37f763ca0fed8bbee1586264d04e011ba510cdc` |
| `src/GameSaveCenter.Playnite/Views/TaskCenterView.xaml.cs` | `caed2a214532805d339f248f339cb45b471348b2` |
| `src/GameSaveCenter.Playnite/GameSaveCenterPlugin.cs` | `06dd01ccf77a91cfc126c1ac6f06e99b3c8ac158` |
| `src/GameSaveCenter.Worker/Ipc/IpcRequestDispatcher.cs` | `96a0f96a8a53d962e8ad76237f0720c8617edd50` |
| `scripts/tests/Seed-HostedWorkspaceMedia.ps1` | `c4480a96bd6c50491f3f08c9eb5913672b8e97b7` |
