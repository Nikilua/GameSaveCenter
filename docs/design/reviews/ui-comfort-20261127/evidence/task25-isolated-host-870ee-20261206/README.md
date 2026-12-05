# Task25：隔离 Playnite 命令目录实机观察

状态：局部过滤“实测收益不足”；全场景“待验及原因”。

## 对照场景与既有覆盖

清单 Task25 要求固定同一机器与游戏库，测冷/热打开、输入和首个可选结果，并核对同名游戏、禁用命令和绑定上下文。命令目录定向自动化已有 68/68；200 项 WPF 目录输入分布和局部过滤微基准在既有唯一证据中，未显示过滤算法是用户等待的主要来源，故不改代码。根入口相同产品 SHA 870ee4766823b61d1d059f4aae14995c10a5695f exit 0，TRX 2,170 项（2,112 通过、0 失败、58 跳过），安装版本和六程序集身份一致；Actions #1754 基线与 SDK10 jobs 均 completed/success。

## 本次实际宿主证据

隔离 Playnite PID 12152 使用 .tmp/comfort-ui-feedback-c7-run-20261205/profile；Worker PID 30012 和私有管道 GameSaveCenter.Worker.Audit.981a8d48c05d461f903d6cfd4d8c1ca3 已核对。主页面可见 64 款合成游戏，选中 GSC Audit Synthetic 001。用 Ctrl+Shift+P 打开命令目录，输入框获焦；空查询显示 8 项，输入“存档”后显示 2 项，作用对象为存档中心与当前合成游戏，结果列表可见“打开存档中心”和“审阅存档恢复”。实际截图：[command-search-save.jpg](command-search-save.jpg)，SHA-256 93e75dbb0ccbee5eb36d25ac27ad6a801d748cbcf74e35cb4c87f112c6798170。

快捷键打开后到截图的 CUA 往返为 170.06 ms；输入后到截图为 264.04 ms。它们包括 Computer Use 调度和屏幕捕获，并非应用端纯延迟，不用于与 WPF 分布做数值比较或据此优化。

## 9 项画廊合成 profile 的窄窗补充

另一隔离 profile 由 Playnite PID 18392、Worker PID 27044 使用，产品版本 0.6.73+870ee4766823b61d1d059f4aae14995c10a5695f；profile、Worker 数据和私有 pipe 身份见 [Task18 manifest](../task18-calendar-isolated-host-870ee-20261206/evidence-manifest.json)。在 643×533 DIP 浅色可见宿主再次按 Ctrl+Shift+P 打开目录，空查询 8 项，输入“存档”后显示 2 项；作用对象明确为存档中心及当前游戏 GSC Audit Synthetic 001。执行首项“打开存档中心”只返回当前历史页，未写入存档；Escape 关闭命令目录，历史页仍显示 100/10139。实际筛选截图：[command-search-save-synthetic-870ee-20261206.jpg](command-search-save-synthetic-870ee-20261206.jpg)，SHA-256 FC7025093CD2EC8760ED0839F5765B778E1124ECA001006A8A32486C00354F48，47,038 B。

这次仅核对窄窗打开、过滤、当前游戏绑定及命令执行/关闭；没有用 CUA 调度耗时代表应用延迟。profile 当前只有一个合成游戏，未验证同名游戏切换。

## 缺口与状态

当前隔离 profile 有 10,139 条历史记录，但只有一个合成游戏；未覆盖同名游戏切换、冷/热开页分布、首个可执行结果计时及禁用命令。历史自动化和局部过滤微基准已有；局部过滤记“实测收益不足”，Task25 全场景仍“待验及原因”。没有源码改动。
