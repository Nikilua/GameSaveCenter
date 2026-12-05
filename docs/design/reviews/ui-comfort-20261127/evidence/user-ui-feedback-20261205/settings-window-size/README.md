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

本次 Computer Use 枚举到 ChatGPT、Windows 设置和 Bettbox，没有 Playnite 窗口。用户原图是反馈前的可见 UI；之后两张图和行为 TRX 只属于自动化/离屏证据。当前没有最终候选 SHA 的可见 Playnite 窗口、合成游戏主页、安装程序集身份或私有 Worker 管道证据；Playnite 中设置窗的 Owner 关系仍待实机确认。

因此设置窗尺寸适配尚不能标为交付完成，当前为“待验及原因”。最终产品提交 SHA、根目录一键入口退出码与安装运行身份、两侧 Windows CI 和可见宿主结果将在本 README 的后续提交记录中补齐。项目 Demo 的指定 `GameSaveCenter.AcrylicFork/src/GameSaveCenter.Playnite/Design/` 目录在当前 checkout 不存在；本批为宿主尺寸联动，没有替换页面视觉体系。
