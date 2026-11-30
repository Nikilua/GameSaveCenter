# 任务 20：弹层滚轮边界复核

## 场景

清单 [第 20 项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)要求在日期、长下拉和详情中验证“滚动内容 → 到达内层边界 → 继续滚页面”，覆盖短/长列表和缩放，并确认离开弹层后页面保持原滚动位置。沿用现有滚动条系统。

## 代码与自动化

- 回归时产品代码 SHA：`dd94f7c0b6e4d93e01dba3dc6b2c7c8561113b61`；本批只增文档与证据。
- SDK `8.0.423`、Release、VSTest `17.11.1`，隔离输出根 `.tmp/comfort-task20-scroll-dd94f7c0/obj`。
- 当前 SHA 的 `R07ScrollOwnershipBehaviorTests`、`R07FineScrollBehaviorTests` 与 `MediaInboxScrollBehaviorTests` 合计 `12` 项：通过 `12`、失败 `0`、未执行 `0`，dotnet test exit `0`。有效结果见 [TRX](task20-scroll-popup-inspector.trx)、[控制台](task20-scroll-popup-inspector.log)及[进程结果](task20-run-result.json)。
- 覆盖嵌套 ScrollViewer、DataGrid 到页面的边界传递、反向/细步滚动、加速滚动不越过父层末端、终端 no-op 布局，以及生产 Media Inbox 页面与 Inspector 的组合边界。Playnite 测试程序集 SHA-256：`55E025DD5E67F600EA3591795D06A74F3E1042619E6276EA465515FF337D8052`；生产程序集 SHA-256：`0C04A40401ABB00F82D0D5B04FEE6B914863EAEA8D6AADF10ECF1CAC0E7C5459`。
- 生产实现仍是 `src/GameSaveCenter.Playnite/Infrastructure/ScrollBoundaryRoutingBehavior.cs`，由共享 `GscPageScrollViewer`、Inspector 与 `GscRedesignWorkspaceDataGrid` 样式启用；没有新增并行滚轮实现或改动选框/命令。

## 证据边界与状态

- 自动化是隔离 STA WPF、合成 routed wheel 和逻辑 DIP；不是 OS 鼠标/触控板、物理缩放或真实 Playnite 呈现。本批未生成离屏截图或 Render QA。
- Computer Use 在 2026-12-01 返回 Playnite 安装条目但没有可见窗口。未启动无参数 Playnite，避免触碰默认用户 profile。
- 日期弹层、长 ComboBox Popup、窄窗/缩放、深浅主题、键盘/减少动效，以及离开弹层后页面 offset 的可见宿主往返仍未测。Inbox Inspector 集成用例不覆盖这些 Popups。
- 因为宿主场景缺失，状态为“待验及原因”；当前测试没有显示应更改共享滚动实现的可测收益。

初次尝试失败的命令/restore 诊断保留在本机 `artifacts/comfort-task20-scroll-dd94f7c0/diagnostics/`；它们不是测试断言失败，也没有计入 12 项结果。
