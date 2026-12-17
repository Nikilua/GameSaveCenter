# 第二轮 P2：修改器中心／媒体库／待归类候选验收

基线 c94a1fbb49a855528af9b01c9dbb4fef83151425。改前真 Playnite 证据为 GitHub Actions run 49754475404，[深色](https://github.com/Nikilua/GameSaveCenter/actions/runs/49754475404/artifacts/16978271678) 与[浅色](https://github.com/Nikilua/GameSaveCenter/actions/runs/49754475404/artifacts/16978411684)，各自的 embedded-current/dashboard/viewport/{trainers,media,tab-待归类}.png。逐图对照 trainer.png / media.png / inbox.png；实际 997×786 DIP、100% DPI、没有选游戏和有档媒体/工具，只有空态/入口布局能作同条件基线。该 run 中 620/980 的历史夹具图 **不是** 这三个界面的真实窄屏证据。

| 页面 | 原入口或问题 | 迁移与真实命令 | 已核对 | 待验 |
|---|---|---|---|---|
| 已绑定工具 | 查看工具详情在列表下方，长列表先滚；无游戏称“暂无已安装工具”；更多按钮未说明可导入 | 同一 TrainerToolsCompactDetailsButton 移至列表表头，仍走 OnTrainerToolsCompactDetailsClick 并回到同一按钮；导入/目录/CT/自定义仍为 ImportTrainerCommand/ImportToolFolderCommand/ImportCheatTableCommand/ImportCustomLaunchItemCommand；自定义仍在 OnMoreToolsClick 锚定菜单且标明导入；保留拖放。区分未选择、已选择但无工具、加载三态；编辑字段/命令/粘贴/安全确认不动 | 35 个原命名控件全部保留；原事件、命令、参数、列表选择及虚拟化声明零移除 | 997 深浅复测，620/980 单栏，宽窗双栏；有列表、未选择游戏、慢加载、权限失败；Tab 选同一条→打开详情→Esc 收起→恢复焦点；只使用安全夹具文件，核对保存/放弃/取消，不运行未知文件 |
| 当前游戏媒体 | 4 项统计有独立高带；比较摘要、说明、操作三层卡片 | 保留 MediaSummaryPanel 的 4 原指标，降低面板的常规与紧凑最小高度和内边距；比较摘要与原操作组合成可自然换行的工具条，真实反馈独立可读，长摘要按宽度换行并全量提示。没有重绑 MediaGrid / MediaView、筛选、日期来源、选择、比较组/详情/评论与存档关联 | 比较 Add/Clear/Handoff/Toggle 原控件与绑定不变；稳定媒体 ID、原缩略解码与 list/grid 虚拟化代码不动 | 997 深浅同条件量首个媒体对象 y 与完整卡片行；620/980、1280/1600，夹具 9 张 + 长文件名 + 视频 + 不存在文件；第 8 张在列表/网格与筛选间保持 ID；A/B 和失败提示继续可见；按钮动作与详情／备份封面核对 |
| 待归类 | 选择信息在上方和底部无条件重复；建议状态省略后 Tooltip 仅给到期时间 | 常规摘要保留在归类目标旁（同一 SelectedGame/Identity），已选中但当前不可见的件数在原底部位置给明确警告。建议状态 Tooltip 和 UIA 朗读完整结果与到期，保留原预览/应用/忽略/恢复/批次/重试按钮及预设键盘入口 | 除一个重复摘要替换为条件警告，原所有选取、批次、业务命令/参数、表格/预览事件与虚拟化声明保持。未尝试写入归类业务数据 | 997 深浅、620/980，带 3+ 媒体及双同名游戏，Ctrl/Shift、清空、离开页/翻页、暂不可见件数及实际作用范围；归类目标切换、预览排除、1 成 1 败后失败保留、独立通知未读、批次重试/撤销；不记作只读宿主布局台账通过 |

改后真正 Playnite 截图、完整一键安装/运行、Windows 双 SDK 与实际 1280/1600、物理 DPI、高对比、缩放、键盘/动效仍待。Linux 的 Windows-targeted 编译不是 WPF 运行；静态扫描非视觉验收。未修改测试或共享样式，未接本机，未推送。
