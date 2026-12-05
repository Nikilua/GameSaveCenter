# 用户图三：隔离宿主设置窗口观察

## 结论与状态

- 设置页颜色随扩展显式主题选择同步到插件主页面：已实施并验证（同一隔离宿主切换深色、保存、返回页面，再切浅色并恢复）。
- 设置窗口与缩小后的 Owner 尺寸联动：待验及原因。设置打开时宿主为 763×644 DIP、子窗约 700×600 DIP；随后主窗口缩至 643×533 DIP，但设置入口离开可见区域，未能在缩小后重开测量。Owner 自动化和离屏测试不能代替该宿主场景。
- 图三整体：待验及原因，剩余窗口缩放/恢复的可见 Playnite 证据。

## 自动化、离屏与宿主证据

产品 SHA 870ee4766823b61d1d059f4aae14995c10a5695f 的 SettingsHostWindowSizingBehaviorTests 1/1 通过；430 张离屏 Render QA 无 PROBLEM。产品同 SHA 根入口 exit 0，调用 GameSaveCenter-Run.cmd，TRX 2,170（2,112 通过、0 失败、58 跳过），安装版本和六程序集身份一致；Windows workflow [#1754](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953) 基线 [job 145690619101](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619101) 与 SDK 10 [job 145690619312](https://github.com/Nikilua/GameSaveCenter/actions/runs/47525358953/job/145690619312) 均 completed/success。本批只有文档和截图，复用同 SHA 门禁。

实际宿主为 Playnite PID 18392、Worker PID 27044、隔离 profile .tmp/comfort-task15-visible-host-870ee-9gallery-20261206/profile，私有管道 GameSaveCenter.Worker.Isolated.Task15.cd32db0edd3a408d9bd8384923509318；合成数据含 9 项画廊及 10,139 条历史版本。主窗口打开设置时为 763×644 DIP，设置子窗约 700×600 DIP。外观页提供“跟随 Playnite/浅色/深色”。

先选“深色”并保存，关闭设置约 500 ms 后历史页切为深色；重开设置确认深色已保存。随后保存“浅色”，关闭设置约 500 ms 后历史页恢复浅色；最后宿主偏好恢复浅色。截图：[763×644 Owner 上的设置外观页](appearance-light-owner-763x644.jpg)、[同 profile 深色历史页](../../task18-calendar-isolated-host-870ee-20261206/history-dark-narrow-all-history.jpg)、[恢复浅色后的窄窗](../../task18-calendar-isolated-host-870ee-20261206/host-light-restored-narrow-643x533.jpg)。早期宽窗 Follow Playnite 深色捕获为历史参照：[settings-dark-wide.jpg](settings-dark-wide.jpg)。截图 SHA、会话来源和窗口尺寸见 [manifest.json](manifest.json)。

## Owner 缩放缺口

主窗口缩至 643×533 DIP 后，设置入口不在可见区；CUA 下一次拖动端点超出当前窗口边界，没有执行重开。没有在缩小后的 Owner 中重新打开设置，因此不把 Owner 缩放说成实际通过，也不推断尺寸联动的视觉收益。接下来从设置入口仍可见的窄窗打开设置并核对最小尺寸、按钮可达和恢复行为。保留当前显式 Owner 上限/卸载恢复实现；本批未改产品代码。
