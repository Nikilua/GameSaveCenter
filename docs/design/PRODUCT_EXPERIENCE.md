# 产品体验精修 P01–P15

分支 codex/product-experience。与 [V1–V8](ui-blueprint-20261214/VISUAL_FOLLOWUP_20261221.md) 并行，保留其页面、共享样式推广决策、选框、滚动条与恢复协议。先复用现有实现。进度查 Git 和[工作日志](../ai/WORKLOG.md)，这里仅维护范围和验收标准。

## 2026-12-22 首轮核查（基线 9ff552e0d）

- P15 进行中。[第三轮 R10](ui-blueprint-20261214/ROUND3_RESULTS.md) 的深色宽窗 20 对截图里有 13 对完全相同。标准窗曾出现通知挡住历史按钮，后续未复现遮挡时不能证明关闭可恢复。优先复现有通知和无通知两种输入，记录按钮实际命中、关闭后焦点、操作对象。12 月 21 日离屏图无真实美术，无法判定宿主取图质量。
- P01 进行中。[BlueprintGameArtwork](../../src/GameSaveCenter.Playnite/Views/BlueprintGameArtwork.cs) 已按背景、封面顺序异步加载，宽度按 128 像素分档，上限 2048。切游戏清空旧图，以请求序号拒绝迟到结果，高对比清图。现有右对齐裁切对居中主体的竖封面是否合适需要样图验证。尺寸变化会重新计算 DPI，跨屏且逻辑宽度不变时需单独验证。
- 下一步先查现有美术测试与宿主 DPI 通知链，在隔离 WPF 用带中心标记的横图、竖图、损坏背景加有效封面和无图样本，验证 A→B→A、同宽换 DPI、卸载重载。先补可复现缺口，再修组件。隔离 Playnite 使用已授权游戏图复核，合成图不计真实素材验收。

## 现有回归覆盖与剩余实测

9c05017f5 在应用更新时中断于第 32 组，入口退出 1073807364。重新隔离运行退出 0，2353 通过、78 跳过、0 失败。以下逐组核对本机 artifacts/build-diagnostics/20261222T090341133Z-ddde8041/tests 下的 TRX。每个类目录以 wpf. 开头。复用已有回归，避免重复补测。

|编号|已核对的独立 WPF 组|通过|尚需复核|
|---|---|---|---|
|P02|R09IconSemantic、R09PixelStroke、R09HighContrast|8/8|实际主题中小图标与按钮的组合|
|P03|TypographyDiagnostics、NumericCellReadability、Q24FractionalDpiTypography、R03 全五组|34/34|长游戏名与平台在宿主的截断。Q24 的 100/125/150/175/200% 是目标位图比例，未移动实体窗口|
|P04|R08MotionHotChange、R08MotionReverse、R08SystemMotionHotChange|8/8|已覆盖按钮、侧栏和详情反向操作，仍需实体环境连续切换游戏|
|P05|R08DialogOverlay、R22ConfirmationStructure|10/10|已核对危险确认默认取消、恢复禁用默认 Enter、长文本换行。真实保护点协议留给并行分支|
|P08|R06EmptyState、WorkspaceStatePresenter、WorkspaceLoadingFeedback|14/14|已有加载拦截、空表、筛选空、重试命令检查。离线和部分失败仍需同数据复核|
|P09/P14|R05PopupBoundary、R05PopupLifecycle、R02HitAreaSpacing、R21KeyboardNavigationTrace|9/9|鼠标和键盘右键菜单目标一致性仍需单独验证|

## P02 图标目录

[深浅底图标对照图](ICON_INDEX_20261222.png) 按 [导航与动作](../../src/GameSaveCenter.Playnite/Themes/GscIconPack.xaml) 和 [按钮](../../src/GameSaveCenter.Playnite/Themes/GscIconButtonPack.xaml) 的声明顺序排列。行名补上 GscIcon 前缀即为资源键。四列分别为 16、18、20、24 DIP。使用 WPF DrawingVisual 在 96 DPI 直接绘制 Geometry，24 单位画布、1.8 圆角描边。底色用于比较，未加载 Playnite 主题。

49 个键共 42 种路径。以下六组路径相同，保留各自的绑定键和语义。

|用途|共用图形的键（省略前缀）|使用建议|
|---|---|---|
|恢复和重试|ActionRestore、BtnRetry|涉及覆盖时显示“恢复存档”和版本，重试明确失败的任务|
|错误和取消|StatusError、BtnCancel|错误显示原因，取消操作保留按钮文字与可访问名称|
|校验和成功|ActionVerify、StatusSuccess|区分“校验存档”和“已校验”|
|目录|ActionBrowseFolder、SectionGeneralDirectory、BtnFolder|按浏览动作和目录分类保留独立引用|
|刷新|ActionRefresh、BtnRefresh|保持同形|
|启动|ActionRun、BtnPlay|保持同形|

对照图中 16 DIP 的 BtnDelete 内部线条较密，SectionBackupRestore 的双箭头在小尺寸下难分辨。下一步先核对实际控件尺寸与 Demo，再决定是否改动共享路径。通知关闭已用 ActionRemove，图形 20 DIP，按钮 28 DIP。

## 执行顺序与验收

|阶段|编号|最小验收场景|
|---|---|---|
|基线|P15 实景|同游戏同状态宽窄窗深浅色对照，记录来源、DPI、输入、结果，脱敏后留证|
|基线|P14 命中|弹层边缘、图标、文字、空白与键盘各触发一次，Esc 回焦，复核遮挡|
|基线|P10 性能|复用冷进程计时，分别测首次可操作、热切换、长任务反馈，比较相同数据多次结果|
|素材|P01 美术|覆盖上述切换、降级、裁切和高对比，检查缓存与内存|
|素材|P11 品牌|独立展示图标及无图占位，16/24/32 DIP 可辨，无外部素材依赖|
|规范|P02 图标|列出重复资源和文字替代图标，深浅主题核对线宽、光学居中和焦点|
|规范|P03 排版|中英长标题、时间、大小同列对齐，125% 和 150% 无裁切|
|反馈|P05 弹窗|危险操作默认焦点安全，取消无副作用，保护说明匹配真实状态|
|反馈|P06 消息|并发、去重、关闭、失败重试不误触，不遮挡核心动作|
|反馈|P09 菜单|鼠标和键盘目标一致，禁用原因可读，关闭返回来源|
|效率|P07 搜索|同名消歧、中文检索、禁用提示、首个可执行项和回焦|
|效率|P12 首用|空库、无路径、首次成功及中途取消后重新进入|
|效率|P13 文案|逐条核对操作对象、结果、下一步，技术详情可查|
|收尾|P04 动效|快速换向以最后输入为准，减少动效保持终态，卸载无残留|
|收尾|P08 状态|加载、空、筛选无匹配、部分失败、离线可区分，重试保留输入|

每批按 AGENTS.md 验证并提交到本分支。合并前在同一候选复核实体宿主、主题、高对比、键盘、UIA、虚拟化及双 SDK。等待其他分支的接入项单列，继续独立任务。
