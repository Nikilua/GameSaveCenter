# 05　五个工作视图的界面与动效实施细则

配合[主手册](README.md)的 00、01、06–08 执行。图示为宽屏深色概念稿。使用同一个生产外壳，图中游戏名、图标、统计、路径、日期、截图与错误信息均为排版样本，不能据此推断功能存在。以当前绑定、用户权限、Demo 和真实结果为准。各图独立演示状态，同名文件不代表同一条数据。

## 先搭一个可复用的工作区

1. 从 src/GameSaveCenter.Playnite/Views 中找到下列文件，记录现有控件名称、事件和 XAML 祖先绑定。先移布局，复用原控件。不要同时重写数据层。命令置于行模板时检查 DataContext，保持原 CommandParameter、CanExecute 和键盘入口。
2. 在现有内容宿主里用 Grid，标题、页签、工具栏高度 Auto，数据区星号，操作栏 Auto。数据区左右间隔 16 DIP，左右各有独立滚动范围。详情内部上方标题 Auto，中间滚动，底部按钮 Auto。不要在虚拟化列表外套纵向 ScrollViewer。
3. 使用内容净宽。达到 960 DIP 时左右并列。680–959 时列表占满，详情通过“查看详情”打开覆盖层，不随方向键移动强制弹出。小于 680 时单页切换并显示返回。切换布局前保存当前 ID、首个可见项与焦点，切换后恢复。净高不足 540 时合并标题与工具行，隐藏装饰图，主操作保持可达。
4. 用主手册现有 MotionTokens 和 GscMotion。下文数字为毫秒。动画只放在专用外层，切换请求先取消旧动画并更新命中测试。减弱动效、系统关闭动画、页面卸载时直接进入最终位置。焦点、数据提交与业务成功不能依赖 Completed。图示的紫色选中背景之外另加键盘焦点框。
5. 每页按有数据→首次加载→局部刷新→筛选为空→读取失败→恢复顺序验证。保留上次有效结果并标记过期。先完成静态布局和键盘流程，再加动画，最后做窄窗和主题对照。

## 05A　修改器中心

![修改器中心，已绑定工具与设置](trainer.png)

**落点**　TrainerCenterView.xaml。左侧选工具，右侧改选中工具。当前游戏来自顶栏。已绑定工具与在线目录切换时保留各自搜索与选择。

1. 导入工具栏保留 ImportTrainerCommand、ImportToolFolderCommand、ImportCheatTableCommand，更多菜单保留 ImportCustomLaunchItemCommand。空库展示导入入口。多个启动项时绑定 ImportEntryCandidates / SelectedImportEntryCandidate，列出实际路径与风险，ConfirmGameToolImportCommand 才提交，CancelGameToolImportCommand 返回原列表。
2. 数据区按 42/58 分栏。左侧 GameTools / SelectedGameTool，行内 40 DIP 图标、名称、版本、可用状态。右侧标签列 108 DIP，编辑列星号。窄屏标签置顶。路径保留完整复制及 RelocateGameToolCommand，不能将只读路径改为随意写入。原有工具类别、实例策略、延迟、退出后关闭等移入“更多设置”，解除绑定单列并保留原确认。
3. 底部 OpenGameToolDirectoryCommand、SaveGameToolCommand、LaunchGameToolCommand。修改未保存时突出保存，切换工具或游戏前按现有编辑流程处理脏数据。保存失败保留输入。缺主程序展示重新定位。启动忙碌时禁止连点，实际结果返回才显示成功。权限开关和自动启动沿用原值与安全限制。
4. 在线目录依次绑定 TrainerCatalogResults、SelectedTrainerCatalogItem、TrainerReleases、SelectedTrainerRelease。LoadTrainerReleasesCommand 取版本，DownloadTrainerCommand 与 CancelTrainerDownloadCommand 在同一操作位切换。区分下载、导入、绑定和启动，下载完成不自动执行。

**动效**　工具切换时选中底色 160，右侧内容淡入 120，不移动输入框。导入确认层 Y 6→0、淡入 180，取消后焦点回到原导入按钮。启动只在按钮内显示忙碌指示，失败就地显示原因，无抖动。

**验收**　用隔离夹具模拟多个入口、缺文件和启动失败。修改 A 后切 B，确保 A 配置没有写到 B。取消导入后绑定数不变。下载取消后没有自动启动。窄窗可以用 Tab 到达保存和解除绑定。

## 05B　媒体中心 · 媒体库

![媒体中心，缩略图与选中媒体](media.png)

**落点**　MediaCenterView.xaml。媒体库、媒体收件箱、媒体来源共享页头。图库突出截图本身，右侧始终对应当前选择。

1. 用 MediaView / SelectedMedia 作为列表和网格的共同选择来源。保留原筛选预设、分页、重复组和对比工作区。视图按钮只切展示方式。筛选收藏和修改单条收藏标明不同自动化名称。
2. 右栏约 32%，左栏间距 12 DIP，缩略图建议宽 180–260、比例 16:9，日期另占一行。列数按可用宽度计算，三列仅为示例。优先复用现有虚拟化面板。若只有列表虚拟化，先按行虚拟化并回收行，禁止直接把全库塞进 WrapPanel。列数变化后按首项媒体 ID 恢复位置。
3. 仅解码视口附近缩略图，按显示像素限制解码宽度。容器回收立即清旧图，异步完成校验媒体 ID 和代次。详情预览 Uniform 显示完整画面，视频用真实封面或类型占位。缺文件保留元数据与定位说明。收藏只留一个星标。备注通过 UpdateMediaMetadataCommand 落库，失败可重试。OpenSelectedMediaCommand 为主，RevealSelectedMediaCommand 为次，保留 MediaBackupLinks。
4. ToggleMediaComparisonWorkspaceCommand 进入对比，保留原候选、保留意见和退出行为。若增加沉浸预览，用独立入口，PreviousMediaCommand / NextMediaCommand 切换，Esc 恢复选中项。不要替换现有外部打开命令。

**动效**　悬停仅显示 120 的局部工具遮罩。选择框 160，详情图就绪后淡入 180。连按方向键时只有最后一个请求可以更新预览。滚动时不逐张播放入场。切换对比时容器淡入 180，不对图片做形变。

**验收**　万条记录快速滚到底再返回，核对可视容器数和内存回落。混入竖图、损坏文件和视频。网格切列表、改窗宽、退出对比后选择一致。收藏失败不能留下假星标。

## 05C　任务中心

![任务中心，上传失败与本地结果](tasks.png)

**落点**　TaskCenterView.xaml。运行中的任务、可重试结果和今日完成分别标出范围。图中 7 行为可视样例，不可用已加载行数代替总量。

1. 顶部三项摘要在低高度时缩成一行。搜索、状态、类型、范围、时间复用已有过滤器，游戏、预设、表格布局放更多，带入条件保留 ClearTaskNavigationContextCommand。人工待办使用 OpenWorklistBrowserCommand，不能用普通任务筛选模拟待办。
2. 左表 TasksView / SelectedTask 占约 68%，保留排序、列宽、加载更多。右侧 SelectedTaskTimeline 与 SelectedTaskObjectReferences 展示阶段和来源。进度未知显示阶段名与不定进度。完成行以文字和对勾为主，避免满屏绿色进度条。
3. 按任务 ID 增量更新，用户查看失败时新任务不得抢选中行。CopyTaskErrorCommand、CancelTaskCommand、RetryTaskCommand、OpenSelectedTaskSourceCommand 按实际能力显示。仅当任务和后台路由确认为上传重试才写“重试上传”。本地成功需要关联结果佐证。策略禁止时说明原因。保留批量重试和加入待办。

**动效**　真实进度变化时仅进度填充层在 120 内追到当前值，文字立即更新。失败、取消或阶段切换立即停止旧进度。终态图标交叉淡入 160。重试后原行保留，新增任务可定位。不要让列表因刷新滑回顶部。

**验收**　合成本地成功、上传失败，确认只重试上传且本地版本数不变。重复点击只发一次。取消请求未确认前显示“正在取消”。切页再回、后台更新、空筛选、失败来源被删除均有明确反馈。

## 05D　媒体收件箱

![媒体收件箱，勾选两项并指定归属](inbox.png)

**落点**　MediaCenterView.xaml 内的收件箱。侧栏保持媒体中心选中。NotificationInboxView.xaml 只处理通知。图中第二个“媒体收件箱”标题可省略，给表格更多垂直空间。

1. 保留 MediaInboxModeCombo、MediaInboxModeOptions / MediaInboxMode 和 OnMediaInboxModeSelectionChanged。待归类、已忽略按模式切换。批次历史展示 MediaClassificationHistoryItems / SelectedMediaClassificationBatch，不能当作普通待归类行。目标栏使用 MediaInboxGlobalTargetSummary 显示顶部当前游戏。图中下拉箭头若没有独立目标选择能力就移除，切勿生成第二套游戏状态。
2. 数据区 62/38。左表绑定 MediaInboxItems，载入更多用 LoadMoreMediaInboxCommand，保留 Extended、FullRow、OnMediaInboxSelectionChanged 和复制快捷键。预览缩略图约 72×40。当前预览 SelectedInboxMedia 与批量选择集合分开。勾选框和键盘多选共用同一选择源。全选标明是否仅限已加载项。
3. 底部栏显示数量、清空、IgnoreInboxMediaBatchCommand、PreviewMediaClassificationCommand、AssignInboxMediaBatchCommand。确认前固定所选媒体 ID 与目标游戏 ID，展示数量及目标。确认期间若目标变更应要求重新确认。无目标禁用归类。单项归类和忽略保留原入口。
4. 自动建议先展示 MediaClassificationPreview、依据、目标和纳入范围，ApplyMediaClassificationCommand 只应用已确认项。完成按成功、失败、跳过分列。MediaInboxBatchFailures 提供 RetryFailedMediaInboxBatchCommand。已忽略用 RestoreIgnoredMediaBatchCommand，建议批次撤销用 UndoMediaClassificationCommand，两种操作不得混淆。

**动效**　从零到有选择时操作栏 Y 6→0、淡入 160。数量变化只更新数字。预留操作栏空间，防止勾选后行位置跳动。归类成功后一次刷新成功项，失败行留选，焦点移至下一个可操作项。建议预览抽屉 X 16→0、220，Esc 返回触发按钮。

**验收**　选两项模拟一成一败，只重试失败项。核对收件箱、目标媒体库、批次记录和数量。忽略后重扫、恢复待归类、撤销建议、切游戏后确认、跨页选择均验证实际 ID。未确认的预览不得移动文件。

## 05E　维护中心

![维护中心，问题列表与处理入口](maintenance.png)

**落点**　MaintenanceView.xaml。图中 58% 圆环没有定义，实施时删除，改为上次检查时间、问题数与等级分布。未执行检查显示“尚未检查”。未配置云端与连接异常分开。仅在有本地成功证据时显示“本地备份已保留”。

1. 顶部健康摘要来自真实环境结果，RefreshDiagnosticsCommand 刷新诊断，RunEnvironmentCheckCommand 运行环境检查，CreateDiagnosticsPackageCommand 导出诊断包，保留原预览及隐私提醒。状态用图标、文字和颜色共同表达。
2. 数据区约 58/42。左侧 Findings / SelectedFinding 与 FindingTriageGroups 保留分组及排序。右侧显示影响对象、原因、建议和下一步。OpenSelectedFindingNavigationCommand 依实际目标显示文字，AddSelectedFindingToWorklistCommand 加入待办。没有有效路由时提供复制和说明，不能伪造跳转。
3. 左下常用操作 RunIntegrityCheckCommand、RunHealthInspectionCommand、CopyMaintenanceReportCommand。低高度时收进菜单。云端传输保留 CloudTransferItems / SelectedCloudTransfer 与过滤。其余分组仍需覆盖设备决策、路径迁移预览、隔离账本、存储保留模拟、进程映射、元数据灾备、首次引导与安全模式。保留原确认和权限，不把重建、回滚做成一键快捷操作。

**动效**　刷新仅按钮图标忙碌，旧结果标注时间。新结果到达后状态标识淡入 160，详情切换 120。故障消失后按原位置选下一项，清空时显示检查范围和完成时间。关键风险与确认文字立即呈现，禁用闪烁和自动消失。

**验收**　模拟 Worker 离线、媒体目录失效、云端未配置和上传超时。逐一打开对应来源再返回，保留筛选与选中。检查失败不得显示“无问题”。进入迁移或回滚预览后取消，文件与索引不变。

## 提交前逐页交证据

每页提交一张宽屏、一张窄屏及一个错误状态的实现截图，记录主题、DPI、游戏及选择 ID。追加正常与减少动画模式的操作录像或逐帧记录，重点看快速切换、焦点、任务进度和批量选择。按主手册完成全部主题、性能及 Playnite 验收。图中未出现的既有入口列出迁移位置。无法验证写明缺口，不以概念图作为实现证据。
