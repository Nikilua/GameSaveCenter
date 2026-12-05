# 用户三图反馈 3：设置窗口尺寸与主题

## 反馈场景与已有覆盖

用户图三显示：GameSaveCenter 设置页几乎铺满整个截图，而后方插件页明显较小；用户希望设置窗口尺寸更贴近当前插件窗口，并让浅色、深色和背景保持一致。

主题已由设置页和生产外壳共用 `AdaptiveThemePaletteFactory`，设置页按“跟随 Playnite/浅色/深色”重算局部资源，没有单独设置一套背景色。本批没有复制颜色值或增加第二个主题实现。

此前设置页只响应控件本身的可用宽高，没有把设置窗口与显式 Owner 关联。Playnite 返回 `UserControl`，因此本批只在设置控件确实处于一个有明确 Owner 的子窗口中时限制该设置窗口；没有 Owner 的嵌入页面不调整窗口尺寸。

## 实施

`GameSaveCenterSettingsView` 在加载时读取当前设置窗口的显式 `Owner`，把设置窗的 `MaxWidth`/`MaxHeight` 限制在 Owner 当前尺寸和原有窗口上限中的较小值。Owner 缩小时继续收窄；Owner 变大时不主动放大用户已经缩小的设置窗。设置页卸载或窗口关系解除时，移除尺寸事件并恢复原窗口上限。没有设置 Owner 的主窗口、窗口 Chrome、启动位置、主题资源、真实命令或设置保存/取消路径都不被改写。

## 前后图与自动化

![反馈前：用户提交的设置窗](screenshots/before-user-settings-window.png)

下面两张是 WPF 测试窗口的 `RenderTargetBitmap` 离屏图，模拟了显式 Owner 尺寸；它们不是 Playnite 截图，也不证明 Playnite 实际设置窗使用了显式 Owner。

| 模拟 Owner 尺寸 | 主题与动效 | 离屏图 |
| --- | --- | --- |
| 1040×720 DIP | 浅色 | ![浅色设置页](screenshots/after-light-owner-1040x720.png) |
| 920×620 DIP | 深色、关闭动效 | ![深色窄窗设置页](screenshots/after-dark-owner-920x620-reduced-motion.png) |

定向行为测试覆盖：1040×720 初始收敛、Owner 缩至 920×620 后再次收敛、Owner 放大时设置窗不主动放大、卸载时恢复原 MaxWidth/MaxHeight、无 Owner 时保留原窗口尺寸策略，以及窄窗键盘焦点。提交前行为用例为 1/1 通过、0 失败、0 跳过；TRX SHA-256 `6B741C23E3DB0AA76BFB23C27A4C4CEC6327B54BACF1D18C2FD49F5BE7B33274`。

产品 SHA `5f9ecc12d24492e182f5804921da0adacc558a9a` 的提交后定向组为 2 项：Owner 行为测试通过，源码结构测试失败于测试期望字符串写成 `ownerWindow.SizeChanged`，而真实实现使用 `observedOwnerWindow.SizeChanged`；不是窗口行为或产品代码失败。原始 TRX 共 1 通过、1 失败、0 跳过，SHA-256 `7F166930181A56E08896673937200C1CC5DA9BAC71A0389AB55DF5B9D101C46A`，保存在 `diagnostics/final-5f9ecc12-owner-source-assertion-failure.trx`。测试断言已按真实实现修正，最终产品 SHA 上的两项回归、根入口与双 SDK CI 仍待运行。

首轮测试的两项失败来自测试夹具：WPF 要求先显示 Owner，且 `Application` 必须由同一 STA 线程拥有。对应原始 TRX 保存在 `diagnostics/settings-owner-size-initial-failure.trx`，不作为产品失败或通过证据。另一次源码测试在提交前被 `TestRepositoryContext` 的程序集/HEAD 身份保护拒绝（`diagnostics/source-identity-guard-before-commit.trx`）；提交后源码门禁曾因断言文本不匹配失败，原始 TRX 已归档，并已修正断言。

`render-qa.ps1` 对 430 张 PNG 的离屏页面渲染报告为 0 个 `PROBLEM`；报告只证明离屏 WPF 布局。WPF 静态扫描 1219 个 XAML 为 0 errors、96 warnings、649 info；警告/信息含仓库现有 Playnite 主题和模板资源，扫描器以仓库根目录运行。

## 实际宿主与状态

## 最终候选复核

产品候选 SHA `c51abd6daf3868a44da940384cdba249217c19f1` 已推送，`origin/main` 与该 SHA 相同。SDK 8.0.423 / Release 定向组为 2/2 通过、0 失败、0 跳过，见 [`settings-owner-size-final.trx`](tests/settings-owner-size-final.trx)，SHA-256 `7D3DFF79E98C1A682DECEC76D3414C1797E6D6280C6139D00D251E6A2C92E81C`。测试包含实际 WPF Owner 窗口缩放/恢复行为与显式 Owner 源码保护断言。

同一 c51 上补跑图一/图二对应的窄窗与日期集成回归：`ProgressRecapOrderBehaviorTests` 20/20、`R11HistoryTimeNavigationBehaviorTests` 33/33，合计 53/53 通过，0 失败、0 跳过；TRX 为 [`task15-task18-integration-c51abd6d.trx`](tests/task15-task18-integration-c51abd6d.trx)，SHA-256 `6429BBF3B3129EE2B933817D3719551A3D09A220F064AD28E16BC9D25E08B32F`。该结果是自动化证据，不替代可见宿主操作。

最终 SHA 离屏 Render QA 完成 430 张 PNG，报告为 0 个 `PROBLEM`，见 [`render-qa-c51abd6d.txt`](render-qa/render-qa-c51abd6d.txt)；报告绑定 c51，包含 Light/Dark 页面，输入桌面保持 `Default`。仓库源校验 exit 0。离屏图片和测试自动化不代表可见 Playnite。

已在 c51 上实际运行根目录 `GameSaveCenter-一键构建安装运行.cmd`。入口调用 `GameSaveCenter-Run.cmd`，exit 1；SDK/磁盘预检通过后，`PlayniteHostIsolation.ps1` 在构建前因 Playnite PID 23716 与 Task23 Worker PID 28200 仍运行而拒绝启动。原始控制台记录见 [`root-entry-c51abd6d-exit1.txt`](diagnostics/root-entry-c51abd6d-exit1.txt)。因此本次没有重新构建、运行全量测试、发布、生成 ZIP/PEXT、安装或启动；没有安装版本、六程序集身份或本候选私有管道结果。隔离 profile 与专属输出尚未创建，上一可用打包目录未被改动。上述两个进程属于其他已记录的隔离 profile，本批没有停止或覆盖它们。

GitHub Actions `windows-build.yml` 的 c51 run #1750 [`47453369092`](https://github.com/Nikilua/GameSaveCenter/actions/runs/47453369092) 已 `completed/success`。基线 SDK job [145460546701](https://github.com/Nikilua/GameSaveCenter/actions/runs/47453369092/job/145460546701) 与 SDK 10.0.401 job [145460546976](https://github.com/Nikilua/GameSaveCenter/actions/runs/47453369092/job/145460546976) 均 `completed/success`，验证 SHA 为 `c51abd6daf3868a44da940384cdba249217c19f1`。两 job 主测试套件各 2,170 项：2,112 通过、0 失败、58 跳过、0 错误/超时/中止，WPF 隔离类运行 159 次；基线和 SDK10 数字分别属于各自 job，不跨 job 相加。诊断采集器的合成预览自测不是产品 TRX，不计入以上数字。

run artifact 身份：Windows preview [15905453147](https://github.com/Nikilua/GameSaveCenter/actions/runs/47453369092/artifacts/15905453147)，91,007,476 B，SHA-256 `1afd33c41de58c100b2376daa82432e38a544b1d61f79a22117f93a76f3174c5`；baseline diagnostics [15905258639](https://github.com/Nikilua/GameSaveCenter/actions/runs/47453369092/artifacts/15905258639)，2,619,856 B，SHA-256 `9d6ec68c6a39088e135e160c51b747c4230dbfbb5c1492b662bec0f1ea187e90`；SDK10 diagnostics [15904848121](https://github.com/Nikilua/GameSaveCenter/actions/runs/47453369092/artifacts/15904848121)，1,326,486 B，SHA-256 `3a6da02b24cbf7543ee1a18935dd5146bf1b49667d433c1559a31bd63f616770`。前一候选 5f9 的 run [#1749](https://github.com/Nikilua/GameSaveCenter/actions/runs/47452494705) 两 job 均失败于源码结构测试期待错误的 Owner 事件变量；两个 job 的全量 TRX 都是 1,395 项、1,376 通过、1 失败、18 跳过，失败项是同一断言文本。保留的原始诊断 artifact 分别为基线 [15904031933](https://github.com/Nikilua/GameSaveCenter/actions/runs/47452494705/artifacts/15904031933)（681,195 B，SHA-256 `3271147e5bec7495ebc06938a6418003b5f552c264b34e6034bc69d9d9e87b6a`）与 SDK10 [15903607820](https://github.com/Nikilua/GameSaveCenter/actions/runs/47452494705/artifacts/15903607820)（594,107 B，SHA-256 `2aa29f8abc3745ac699d67fb05d5478f1f88ff1f5145f5f21c79c4c5ee5cadea`）。本地提交后失败 TRX 也保存在 `diagnostics/final-5f9ecc12-owner-source-assertion-failure.trx`；修正的只是该测试期望字符串，c51 定向复跑通过。

本次 Computer Use 仍未枚举到 Playnite 窗口；设置页 Owner 的实际宿主关系、合成数据首页和私有 Worker pipe 未核验。设置窗尺寸跟随显式 Owner 的代码、自动化和离屏证据已具备，但根据验收门禁整体仍登记“待验及原因”，不能标记交付完成。项目 Demo 指定目录 `GameSaveCenter.AcrylicFork/src/GameSaveCenter.Playnite/Design/` 在当前 checkout 不存在；本批只联动宿主尺寸，没有另建主题调色板或替换页面视觉体系。

本批结束清理只针对已完成的本批临时测试和离屏输出：`.tmp/comfort-settings-owner-size-final-c51abd6d`（26 文件，9,066,408 B）、`.tmp/comfort-settings-user-feedback-c51abd6d`（28 文件，8,434,080 B）和 `artifacts/ui-qa/user-ui-feedback-settings-20261205`（868 文件，75,685,686 B）。删除前确认全部在仓库 `.tmp/` 或 `artifacts/`，路径链和内容无重解析点、Git 跟踪文件或嵌套工作树；相关进程已退出，引用到的 TRX、截图、渲染报告与入口输出均已复制到本证据目录。`Remove-Item -LiteralPath -Recurse -Force` 后三个目录均消失；逻辑删除共 93,186,174 B。C 盘余量 6,622,810,112→6,622,810,112 B（0），D 盘 14,869,663,744→14,964,527,104 B（+94,863,360）。保留最新打包目录 `artifacts/GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec`、其他任务的 profile/Worker 和所有文档引用诊断；入口预检失败前没有创建本批安装 profile 或根入口输出目录。
