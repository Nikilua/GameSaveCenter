# 用户图三：隔离宿主设置窗口观察

## 结论与状态

- 设置页颜色随扩展显式主题选择同步到插件主页面：已实施并验证（同一隔离宿主切换深色、保存、返回页面，再切浅色并恢复）。
- 设置窗口与 Owner 尺寸联动：已实施并验证。除下方 870ee 的历史缺口外，a56 实际宿主把主窗从 982×702 DIP 缩至 682×522 DIP 后重开设置，子窗随 Owner 收至 682×522 DIP；恢复 Owner 后再次打开为 700×600 DIP，并用 Win32 GW_OWNER 确认子窗归属 Playnite 主窗。
- 深浅主题：已实施并验证。a56 同一 profile 中把设置从深色切到浅色并保存，主页随之变浅；再保存深色，设置与主页均恢复深色。减少动效保持关闭。
- 图三的控件级视觉打磨：待验及原因。本批复核主题和窗口尺度，没有新增 ControlTemplate 或控件布局改版；与 Demo 的逐控件对照仍留给后续视觉批次。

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
