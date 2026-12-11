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
以上是 2026-12-01、产品 SHA dd94f7c0 的历史复核结论；当时可见 Playnite 不存在，故只对该次复核标记“待验及原因”。后续 fe29f276 实际宿主证据补齐日期区域、长下拉和 Inspector 场景，详见本页下方 2026-12-11 当前源适用性复核。

初次尝试失败的命令/restore 诊断保留在本机 `artifacts/comfort-task20-scroll-dd94f7c0/diagnostics/`；它们不是测试断言失败，也没有计入 12 项结果。

## 2026-12-11 当前源适用性复核

对照清单第 20 项：日期、长下拉与详情内滚到边界后继续滚页面；短/长列表、缩放，以及关闭弹层后页面位置延续。产品 SHA `17324e4fbfda66d7ea4254f8d3b3291ea659cd72` 的根入口原始 TRX 中，`MediaInboxScrollBehaviorTests` 8/8、`R07FineScrollBehaviorTests` 2/2、`R07ScrollOwnershipBehaviorTests` 2/2，共 12/12 通过、0 失败、0 未执行。没有重跑或复制测试输出；原始 TRX 位于本机 `artifacts/build-diagnostics/20261210T174335820Z-5ed740e4/tests/`，逐文件路径、计数与 SHA-256 见[当前源摘要](tests/current-source-17324e4f/summary.json)。

先核对过渡源码：`fe29f2764a48fd91b61f568a6401446041d661fd` 至产品 SHA 17324 之间，与任务相关的唯一差异是在 Redesign.xaml 新增日历星期标题文字样式。`ScrollBoundaryRoutingBehavior`、共享 ComboBox/ScrollViewer/DataGrid 样式、Inspector 与对应测试均未变化，因此旧宿主行为证据对滚动场景仍适用。已有私有桌面矩阵 16/16，覆盖 Light/Dark、减少动效、620/980 DIP、1.0×/1.5×布局变换和 3/100 项；可见 Playnite 窄窗已验证日期区域把滚轮交给父页、Inspector 先内滚到边界再传页，选择与退出后的页面位置保留。详见[滚动矩阵](../../../../../ai/WORKLOG.md#2026-12-02-舒适度任务-20-共享下拉滚轮边界)及[可见 Playnite 操作](../../../../../ai/WORKLOG.md#2026-12-02-舒适度任务-10-九图实机与最终门禁)。

结论：清单第 20 项登记“已有证据满足”；没有新的滚动实现，也没有把逻辑缩放代理说成物理 DPI。产品 SHA 的根入口、安装身份与 Windows workflow run #1890 两个 SDK job 沿用[Task18 同 SHA 门禁记录](../task18-calendar-isolated-host-870ee-20261206/README.md#2026-12-11-sha-17324e4f-32-dip-最终门禁与当前宿主)。本批仅文档；清理 0 B。
