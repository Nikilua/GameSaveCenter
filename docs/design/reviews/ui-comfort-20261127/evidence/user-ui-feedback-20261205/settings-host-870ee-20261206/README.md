# 用户图三：隔离宿主设置窗口观察

## 结论与状态

- 设置页颜色随扩展显式主题选择同步到插件主页面：已实施并验证（同一隔离宿主切换深色、保存、返回页面，再切浅色并恢复）。
- 设置窗口与 Owner 尺寸联动：已实施并验证。除下方 870ee 的历史缺口外，a56 实际宿主把主窗从 982×702 DIP 缩至 682×522 DIP 后重开设置，子窗随 Owner 收至 682×522 DIP；恢复 Owner 后再次打开为 700×600 DIP，并用 Win32 GW_OWNER 确认子窗归属 Playnite 主窗。
- 深浅主题：已实施并验证。a56 同一 profile 中把设置从深色切到浅色并保存，主页随之变浅；再保存深色，设置与主页均恢复深色。减少动效保持关闭。
- 图三的控件级视觉打磨：待验及原因。本批复核主题和窗口尺度，没有新增 ControlTemplate 或控件布局改版；与 Demo 的逐控件对照仍留给后续视觉批次。

- 2026-12-11 当前产品 SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的设置页宿主重试进入 Playnite 安全模式，GameSaveCenter 被 `builtInOnly` 禁用；当前设置页与紧凑头部没有实机观察，保持“待验及原因”。详见[当前源设置头部唯一记录](settings-header-density-20261210/README.md#2026-12-11-当前产品-sha-17324e4f-可见宿主重试)。

## 自动化、离屏与宿主证据

产品 SHA 870ee4766823b61d1d059f4aae14995c10a5695f 的 SettingsHostWindowSizingBehaviorTests 1/1 通过；430 张离屏 Render QA 无 PROBLEM。产品同 SHA 根入口 exit 0，调用 GameSaveCenter-Run.cmd，TRX 2,170（2,112 通过、0 失败、58 跳过），安装版本和六程序集身份一致；Windows workflow [#1754](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953) 基线 [job 145690619101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619101) 与 SDK 10 [job 145690619312](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619312) 均 completed/success。本批只有文档和截图，复用同 SHA 门禁。

实际宿主为 Playnite PID 18392、Worker PID 27044、隔离 profile .tmp/comfort-task15-visible-host-870ee-9gallery-20261206/profile，私有管道 GameSaveCenter.Worker.Isolated.Task15.cd32db0edd3a408d9bd8384923509318；合成数据含 9 项画廊及 10,139 条历史版本。主窗口打开设置时为 763×644 DIP，设置子窗约 700×600 DIP。外观页提供“跟随 Playnite/浅色/深色”。

先选“深色”并保存，关闭设置约 500 ms 后历史页切为深色；重开设置确认深色已保存。随后保存“浅色”，关闭设置约 500 ms 后历史页恢复浅色；最后宿主偏好恢复浅色。截图：[763×644 Owner 上的设置外观页](appearance-light-owner-763x644.jpg)、[同 profile 深色历史页](../../task18-calendar-isolated-host-870ee-20261206/history-dark-narrow-all-history.jpg)、[恢复浅色后的窄窗](../../task18-calendar-isolated-host-870ee-20261206/host-light-restored-narrow-643x533.jpg)。早期宽窗 Follow Playnite 深色捕获为历史参照：[settings-dark-wide.jpg](settings-dark-wide.jpg)。截图 SHA、会话来源和窗口尺寸见 [manifest.json](manifest.json)。

## 870ee 时的尺寸证据缺口（历史）

旧候选的 Owner 缩至 643×533 DIP 后，设置入口不可见，未能重开设置；该轮因此只登记主题实机通过、尺寸待验。a56 后续使用可见的隔离 Playnite 实测补齐该缺口，避免把旧候选的失败记成当前结论。

## a56 同 SHA 可见宿主复核（2026-12-06）

使用 Task30 已验明的 0.6.73+a56 安装、合成 profile 和 Worker：Playnite PID 28868，Worker PID 34712，profile 为 `.tmp/comfort-task30-a56-upgrade/profile-host`，私有 pipe 为 `GameSaveCenter.Worker.Isolated.Task30.20261206.4dfa328ba3254459b393c66977e7e4d6`。主页显示合成游戏，Worker 正常；没有访问真实库或修改存档数据。完整六程序集身份和私有 dashboard 回包引用 [Task30 唯一记录](../../task-30-upgrade-host-20261206/README.md)。

| 实际窗口状态 | Playnite Owner | 设置子窗 | 结果 |
| --- | ---: | ---: | --- |
| 初始宽窗 | 982×702 DIP | 700×600 DIP | 子窗在 Owner 内显示 |
| 缩小后 | 682×522 DIP | 682×522 DIP | 重开后与 Owner 尺寸相同，内容区和导航可滚动，保存/取消仍在窗口内 |
| 恢复后 | 982×702 DIP | 700×600 DIP | Owner 恢复后再次重开，原设置窗上限随之恢复 |

宽窗设置 HWND 25232908 的 GW_OWNER 为 Playnite HWND 21824994；窄窗尺寸由可见 Playnite/设置窗口截图直接读取。Computer Use 可以从右下角拖动缩小，但其目标点被限制在窗口边界内；恢复时仅对已核验的隔离 Playnite 进程使用 SetWindowPos，并随后在可见宿主确认 982×702 DIP。应用设置后重新打开确认已保存，最终保持原深色与原窗口尺寸。Windows 显示缩放为 150%；下方截图文件按完整窗口 CopyFromScreen 保存，像素宽高见 manifest，不与逻辑 DIP 混写。

| 宿主证据 | 图像 |
| --- | --- |
| 682×522 DIP 的浅色主页 | [a56-host-light-main-682x522dip-20261206.jpg](a56-host-light-main-682x522dip-20261206.jpg) |
| 682×522 DIP Owner 下的浅色设置页 | [a56-settings-light-owner-682x522dip-20261206.jpg](a56-settings-light-owner-682x522dip-20261206.jpg) |
| 682×522 DIP 的深色主页 | [a56-host-dark-main-682x522dip-20261206.jpg](a56-host-dark-main-682x522dip-20261206.jpg) |
| 682×522 DIP Owner 下的深色外观页 | [a56-settings-dark-owner-682x522dip-20261206.jpg](a56-settings-dark-owner-682x522dip-20261206.jpg) |
| 982×702 DIP Owner 下的深色设置页 | [a56-settings-dark-owner-982x702dip-20261206.jpg](a56-settings-dark-owner-982x702dip-20261206.jpg) |
| 恢复 982×702 DIP 后的深色主页 | [a56-host-dark-main-982x702dip-20261206.jpg](a56-host-dark-main-982x702dip-20261206.jpg) |

Computer Use 的实际键盘检查以 Alt+Down 展开主题 ComboBox，焦点停留在当前“深色”项；随后 Up 没有移动弹层选择，故不宣称键盘切换选项通过。UIA 主窗仍为 EmptyWindowAutomationPeer，自动化和离屏证据分别沿用上文，不冒充 UIA 或宿主键盘覆盖。当前 profile 的减少动效配置原本为关闭，本批未更改。

产品 SHA `a56db8a11e6f2a831a5ce600aac9b9daabb04f59` 已有根入口 exit 0 证据：实际调用 `GameSaveCenter-Run.cmd`，TRX 2,170（2,112 通过、0 失败、58 跳过），发布、ZIP/PEXT、0.6.73 隔离安装及六程序集身份匹配。Windows run [#1762](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321) 的基线 [job 145807264720](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264720) 与 SDK 10 [job 145807264886](https://github.com/Nikilua/GameSaveCenter/actions/runs/47562654321/job/145807264886) 均 completed/success。本批只有文档与被文档引用的截图，复用同一产品 SHA 门禁。

本批不删除中间文件（逻辑删除 0 B）；六张截图均作为上述宿主对照引用。其他任务已有的 untracked TRX、临时输出和箭头焦点候选未触碰。设置控件与 Demo 的整体视觉一致性仍“待验及原因”，只将 Owner 尺寸和主题同步标为“已实施并验证”。

## 设置搜索空态与清除按钮候选（2026-12-06）

**场景与原状。** 用户图三指向设置控件整体与插件主页面不够协调。此前同 SHA a56 深色 982×702 DIP 的实际设置窗口在标题下方显示一条无提示的空搜索边框，见 [前态：a56 深色设置窗](a56-settings-dark-owner-982x702dip-20261206.jpg)。Demo `DesignControls.xaml` 的 `LabInput` 为 36 DIP 高、12 DIP 水平内边距；GameSaveCenter 主页面游戏搜索已使用动态次要文字占位和 `GscSearchClearButton`。

**本轮实现。** 设置页现将搜索框包在轻量 Grid 中，以共享 `GscMutedTextBrush` 显示“搜索设置名称、用途或字段”，文本非空时显示共享圆形清除按钮。按钮使用同一 `GscSearchClearButton` 模板、自动化名称“清除设置搜索”，清空后重新走原 `OnSettingsSearchTextChanged`，并将焦点还给输入框；空搜索时隐藏清除按钮，文本为空时显示占位。TextBlock 带省略，保留既有 520 DIP 上限和运行时窄窗宽度调节。没有更换主题/背景或窗口布局，没有改真实设置 Binding、命令、游戏选框、滚动、恢复保护或业务状态，也没有性能代码变化。

**自动化与离屏证据。** SDK 8.0.423 Release 构建 0 warning/0 error。单类进程回归：R16 Settings Search 1/1、SettingsValidationSource 1/1、SettingsHostWindowSizing 1/1，合计 3/3、0 失败、0 跳过。R16 实际构造 WPF 控件并验证空态/查询/清除/分类恢复；相邻校验与 Owner 尺寸类确认既有筛选安全和尺寸行为未回退。`python scripts/validate-source.py` 通过；`validate_wpf_ui.py` 扫描 2,092 个 XAML，0 errors、154 warnings、1,093 info。屏幕阅读顺序和截图交由下一步实际宿主观察，不以离屏结果替代。

**复跑诊断。** 首次将三类放在同一测试进程，因 WPF `Application` 同域冲突以及临时测试程序集缺少 `GscBuildCommit`，2 项失败、1 项通过、0 跳过；未改断言。原始 TRX 保存在 `.tmp/comfort-settings-search-20261206/tests-final/settings-search-final-focused.trx`。以正确构建身份编译后，每类独立进程重跑并全数通过；TRX 保存在 `.tmp/comfort-settings-search-20261206/tests-isolated/`。这些临时文件没有作为源码交付。

**根入口失败与测试修正。** 产品 SHA `10d44d42ea8a19c51237ccd694ed3ae4da42aff1` 的一键入口确认经过 `GameSaveCenter-Run.cmd`，但在打包前的 WPF 回归 exit 1，TRX 1,856 项（1,835 通过、2 失败、19 跳过）。仅 `ReportedWorkspaceLayoutBehaviorTests.SettingsHeaderAndPathActionsStayAnchoredToTheirLabelsAndEachOther` 的 Light/Dark 两例失败：搜索对齐负例测得 0 DIP，要求至少 40 DIP；其他布局断言通过。根因是测试仍居中旧 TextBox，而当前输入框外新增了占位/清除容器。保留本机原始诊断于 `artifacts/build-diagnostics/20261206T022946690Z-1637e499`。Windows run [#1777](https://github.com/Nikilua/GameSaveCenter/actions/runs/47598296740) 基线 job [145920407179](https://github.com/Nikilua/GameSaveCenter/actions/runs/47598296740/job/145920407179) 和 SDK 10 job [145920406962](https://github.com/Nikilua/GameSaveCenter/actions/runs/47598296740/job/145920406962) 都 completed/failure；CI 上传的原始诊断为 [基线 artifact 15966483426](https://github.com/Nikilua/GameSaveCenter/actions/runs/47598296740/artifacts/15966483426) 与 [SDK 10 artifact 15966956917](https://github.com/Nikilua/GameSaveCenter/actions/runs/47598296740/artifacts/15966956917)。修正后负例移动整个 `SettingsSearchField`，阈值保持不变；SDK 8.0.423 两主题定向测试 2/2 通过，TRX 位于 `.tmp/comfort-settings-search-fix-20261206/test-results4/focused-default-bin.trx`。本机 focused 测试结果目录独立于其他回归；失败的根入口未打包、安装或启动当前候选。

**最终候选修正与双 SDK 门禁。** 首次产品候选 10d44d42 的根入口发现旧布局负例在搜索容器重构后失效，TRX 为 1,856 项（1,835 通过、2 失败、19 跳过）；CI #1777 两个 SDK job 也因此失败。原始本机诊断目录 artifacts/build-diagnostics/20261206T022946690Z-1637e499 及 CI run/job/artifact 身份保留。只修正测试夹具为移动整个搜索容器，继续要求至少 40 DIP 对齐；没有降低断言。最终产品 SHA 6684207e312d9f1338140b6dd3b789624b75cad9 的根目录 GameSaveCenter-一键构建安装运行.cmd 确认调用 GameSaveCenter-Run.cmd 并 exit 0。TRX 2,170 项（2,112 通过、0 失败、58 跳过，162 个 TRX、380 个测试类、159 个隔离 WPF 类运行）；Release 构建 0 warning/0 error。ZIP 与 PEXT 均生成，Playnite 安装版 0.6.73，六个程序集身份均为 0.6.73+6684207e312d9f1338140b6dd3b789624b75cad9。入口诊断摘要见 artifacts/build-diagnostics/20261206T030553898Z-52d6ea51/summary.json。

**精确 SHA 的 CI。** Windows workflow [#1778](https://github.com/Nikilua/GameSaveCenter/actions/runs/47601393357) 验证 6684207e312d9f1338140b6dd3b789624b75cad9。基线 SDK job [145930188488](https://github.com/Nikilua/GameSaveCenter/actions/runs/47601393357/job/145930188488) 与 SDK 10.0.401 job [145930188190](https://github.com/Nikilua/GameSaveCenter/actions/runs/47601393357/job/145930188190) 均 completed/success；基线 job 的离屏渲染 QA、WPF UI 静态审查、扩展包生成与诊断上传步骤也均成功。

**隔离带数据宿主。** 最终安装运行于 profile .tmp/comfort-settings-search-root-6684207/profile-host。可见 Playnite PID 36420 使用该 profile，扩展 Worker PID 33276 与 Worker 数据目录均位于同一隔离 profile；私有 pipe 为 GameSaveCenter.Worker.Isolated.9847d7184e71405eabb60f5b9c096f5a。通过该 pipe 的 dashboard.get 返回 WorkerHealthy=true、版本 0.6.73.0、build identity 对齐 SHA，ManagedGames=1；Playnite 主页可见合成游戏 GSC Comfort Synthetic 001。没有读取真实游戏库或写入真实存档。窗口 UI Automation 仍为 EmptyWindowAutomationPeer，不把它计为 UIA 覆盖。

**自动化、离屏、实际宿主分开记录。** 自动化方面，R16 Settings Search 两主题聚焦回归 2/2；完整入口 TRX 2,170 项为 2,112 通过、0 失败、58 跳过。离屏方面，同 SHA CI 的离屏渲染 QA 和 WPF 静态审查步骤成功，不替代可见应用验证。实际宿主方面，在 Playnite 可见页面完成设置搜索：深色与浅色预览输入 Worker 均显示 2 个匹配设置/2 个分类；鼠标清除恢复空态并保留焦点；设置窗收窄至约 623×600 DIP 时搜索仍可用；减少动效关闭的预览期间搜索仍返回 2 项，最后按取消退出，没有保存主题或动效临时值；Ctrl+A/Backspace 可清空并恢复占位。完整窗口截图：

| 宿主状态 | 截图 |
| --- | --- |
| 深色搜索结果，700×600 DIP | [search-worker-dark-root-host-6684207.jpg](search-worker-dark-root-host-6684207.jpg)，SHA-256 A5CA2D1C78709C70A24B59EF322D7616E4854CC9B4610E7655B569D38318E0B0 |
| 浅色搜索结果，700×600 DIP | [search-worker-light-root-host-6684207.jpg](search-worker-light-root-host-6684207.jpg)，SHA-256 449ECDC0209365D1B42C802488354AC51F9A98968C3A9F802656F5C068E39529 |

**结论与剩余范围。** 设置搜索提示和清除操作为“已实施并验证”。这解决了用户图三中空边框没有用途提示、缺少快速清除入口的问题；与 Demo 中 36 DIP 输入高度一致，并沿用主题动态资源。设置页其他表单控件的逐项 Demo 视觉对照仍待继续，不把搜索控件改进扩张成整页控件重构。Task13 冻结验收仍留在 1–30 最后。

**本批清理与保留。** 本批逻辑删除 0 B；没有失效目录可安全清理。保留仍运行的当前隔离 Playnite/Worker profile、最新 ZIP/PEXT、成功根入口摘要及原失败诊断，并保留本 README 引用的两张截图。其他任务已有 untracked 文件与目录没有触碰。写文档前 C/D 卷可用空间为 6,212,288,512 / 9,692,934,144 B；收尾 C/D 余量 6,192,271,360 / 9,692,852,224 B，变化 -20,017,152 / -81,920 B。没有执行删除，不将卷变化归因于清理。

## 图三设置路径表单布局最终验证（2026-12-06，产品 SHA 87da11d21319329520af976b41e3332dcddae21c）

**场景、已有覆盖与缺口。** 对应用户图三：设置页的路径标签占用横向空间，输入框可见路径前缀短，常规表单与插件页面不一致。Demo 的 SettingsPage 使用标签在上、输入框占满整行；先前 SHA 2927e0c 的 150→112 DIP 标签列只是中间调整，仍保留横向行，本节记录最终纵向全宽实现并取代它。设置主题/背景同步、Owner 尺寸跟随、搜索占位/清除分别沿用本 README 前文证据，不重复实现或冒充本批新验收。

**可见变化。** Worker、Ludusavi、存档目录、Rclone、云端目标、媒体目录和镜像目录七个路径框均改为标签在上、TextBox Stretch 占满可用列；本地镜像复选项也采用独立行。路径输入的绑定、GscWpfUiPathTextBox、Path/RemoteTarget 粘贴规范化、字段错误状态、工具与浏览命令、安全说明和恢复保护保留。游戏选框、原滚动系统与真实业务命令未改。本轮是表单布局，不改性能路径。前后对比使用相同隔离 profile、相同 Worker 路径、同一 681×521 窄窗口；新输入框宽度扩展到内容列，长路径可见前缀增加，代价是表单纵向更长，继续由原内容滚动区域访问。

**自动化与离屏。** SettingsPathFieldLayoutSourceTests 和 SettingsPathFieldsAreFullWidthReadableRowsPreservingEveryBinding 定向 2/2 通过（0 失败、0 跳过），覆盖全宽堆叠结构、七个文本绑定、粘贴规范化与本地镜像选项。Release 根 TRX 为 2,171（2,113 通过、0 失败、58 跳过）。Render QA 对当前 sourceCommit 87da11d21319329520af976b41e3332dcddae21c 为 render-qa OK，5,466 行、0 PROBLEM；报告 WorkingTreeClean=false，原因为并行任务未跟踪输出与本批截图，不代表产品源码 SHA 改变。仓库 WPF 技能静态审查 0 errors、154 warnings、1,093 info；警告主要在既有主题与历史证据目录。自动化、离屏与宿主截图分开记录。

**最终根入口与 CI。** 根目录 GameSaveCenter-一键构建安装运行.cmd 确认执行 GameSaveCenter-Run.cmd，成功运行 ID 20261206T071305325Z-77ce1748，入口本身 exit 0。Release 0 warning/0 error；Core 157、Worker 445、其余隔离 WPF 组完成；全套 TRX 合计 2,171（2,113/0/58）。发布包 artifacts/GameSaveCenter-0.6.73-playnite.zip 与 artifacts/GameSaveCenter-0.6.73.pext，隔离安装报告 artifacts/comfort-settings-path-stack-87da11d2-retry2/install-report.md；清单/DLL 版本 0.6.73/0.6.73.0，六程序集身份均为 0.6.73+87da11d21319329520af976b41e3332dcddae21c。原始诊断在 artifacts/build-diagnostics/20261206T071307589Z-9ce4b885。Windows run [#1782](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980) 两侧 jobs 均成功：基线 [145992891887](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891887)，SDK 10 [145992891677](https://github.com/Nikilua/GameSaveCenter/actions/runs/47621341980/job/145992891677)。

**可见合成宿主。** Playnite 0.6.73 在 .tmp/comfort-settings-path-stack-87da11d2-retry2/profile 启动；Playnite PID 33540，Worker PID 40684，扩展目录、Worker 数据目录、私有 pipe 和输出目录互相隔离且不触碰真实库。pipe 为 GameSaveCenter.Worker.Isolated.1abb302455fc4fd787a2822c58a5f30c；只读 dashboard.get 返回 Success=true、WorkerHealthy=true、WorkerVersion=0.6.73.0、BuildIdentity=0.6.73+87da11d21319329520af976b41e3332dcddae21c、ManagedGames=1、GameNames=[GSC Comfort Settings Synthetic]。可见主页显示此合成游戏和 Worker 正常。深色 Follow Playnite 与浅色即时预览均核对，浅色预览最终取消；窄窗设置子窗手动收至 681×521 截取，Owner 自动跟随行为沿用 a56 已有实机证据。Tab 从 Worker 路径输入框移到下一行 Ludusavi，焦点描边清楚、视区随焦点滚动；界面动画关闭状态核对后恢复开启并取消草稿。没有修改路径值或执行备份、恢复、媒体命令。UIA 返回 EmptyWindowAutomationPeer，本批只报告可见实机截图。

| 对照 | 截图 |
| --- | --- |
| 前态：旧横向路径行（相同 681×521） | [2927 深色前态](settings-path-fields-after-2927e0c0-dark-681x521-host.jpg)；更早基线 [6684207](settings-controls-before-6684207.jpg) |
| 后态：深色 681×521 全宽路径行 | [深色窄窗](settings-path-fields-after-87da11d2-dark-681x521-host.jpg)，SHA-256 5540C2AB88F73213FF3A0ED374367C303E9E208426387D97E8D0FC9EA3264A37 |
| 后态：浅色 681×521 全宽路径行 | [浅色窄窗](settings-path-fields-after-87da11d2-light-681x521-host.jpg)，SHA-256 E4059029F9166661B3D19C5CBA9A428FDF40AF0881F7FF6ABE56B49E0E3D2B68 |
| 深色/浅色 700×600 路径行 | [深色](settings-path-fields-after-87da11d2-dark-700x600-host.jpg) / [浅色](settings-path-fields-after-87da11d2-light-700x600-host.jpg) |
| Tab 焦点移至 Ludusavi | [键盘焦点](settings-path-fields-keyboard-tab-after-87da11d2-light-700x600-host.jpg)，SHA-256 2274E848FCD31E6B062D3EEF4A52AC84D7A1C4D139BA88AF2B6848713E5F74AD |
| 关闭界面动画的设置预览 | [减少动效](settings-reduced-motion-off-after-87da11d2-dark-681x521-host.jpg)，SHA-256 EED94DDA71BC9DDE00877CC5060073CEDA92DDA50BCF89C7597CD2292C9EFF48 |
| 合成宿主页与 Worker 状态 | [可见 Playnite 主页](settings-path-fields-host-home-87da11d2-dark-1360x900.jpg)，SHA-256 C6845A0C83B470AB37515055FDA54008E5F86C45BDE374462BA87D41B2AA3D63 |

**原始失败、清理与状态。** 首次根入口因之前的隔离 Playnite/Worker 尚在运行而停在预检；核对身份后调用 Playnite 官方 --shutdown 正常退出，之后精确 SHA 的完整入口成功，未强制结束进程。最初本机测试未选 SDK 8.0.423、一次缺 GSC_BUILD_COMMIT 的身份校验没有作为通过；保存诊断后用正确 SDK、SHA 和隔离输出定向重跑 2/2。当前运行 profile、安装版本、最新 ZIP/PEXT、构建与 TRX 原始诊断均保留；本批逻辑删除 0 B，C/D 盘余量见 WORKLOG，本批无删除量可计。其他任务的未跟踪文件未触碰。图三路径字段布局状态为“已实施并验证”；其他设置控件逐项 Demo 对照仍“待验及原因”。唯一结论与图片继续维护在本 README 与 manifest。

## 2026-12-10 设置页默认恢复入口紧凑化

**场景、已有覆盖与缺口。** 用户图三的设置页主题/背景同步、Owner 尺寸跟随、搜索提示/清除、七个路径字段全宽均沿用本 README 前文和各自唯一宿主证据；本次只收起默认折叠时占满一行的“恢复默认”卡片，给短窗口设置正文释放空间。

**前后变化。** 搜索框与“恢复默认”入口现在共用顶部工具行。默认时不保留整行空卡片；点击或键盘 Space 展开后，原全宽安全说明、单字段及全部安全默认操作仍可见。路径、云目标和设备身份保护、真实设置 Binding、Playnite 保存/取消草稿、选框、滚动和恢复保护保持。相同760/920×560 DIP测试中头部从282变为213.33 DIP，正文视口从197.33增加到266 DIP（+68.67 DIP，+34.8%）。本轮没有性能改动。

**自动化、离屏与交付缺口。** `ReportedWorkspaceLayoutBehaviorTests` 当前候选59/59通过、0失败、0跳过，覆盖浅/深/跟随Playnite、Space、UI Automation Invoke、短窗及展开后的恢复操作。真实前态是681×521深色合成Playnite截图，候选Light/Dark图是离屏渲染，分别保存，不混作同一宿主前后图。最终产品SHA根入口、六程序集安装身份、当前SHA可见合成Playnite和同SHA双SDK CI仍待；完成前此子场景为“待验及原因”。唯一测试、截图和几何记录见[设置头部密度证据](settings-header-density-20261210/README.md)。
