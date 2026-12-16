# 第二轮生产入口静态核对（改前）

范围：文档快照 `a84ac8d31e60f44f226e741aea8fc5926a96fb7b`，对照产品 `b78eee24` 的 `src/`、`tests/` 无差异。本记录只确认声明与源代码位置。没有把设计稿、Orbit、旧截图或代码检索算成运行验收。

在含上述 Git 历史的仓库根执行（Python 3.9+）：

```text
python docs/design/ui-blueprint-20261214/inventory_20261216.py
python docs/design/ui-blueprint-20261214/inventory_20261216.py --output .tmp/r2-before-inventory
```

第一条只输出摘要；第二条将两份完整 JSON 写入新目录，不覆盖已有证据。读取固定提交的 Git 对象；按文件、属性行、控件、属性、原值及同键顺序匹配 XML 实例，保留 4 组同一行重复 Setter。C# 源码定位是检索提示，不验证运行时 DataContext、权限或焦点。

953 条声明全部匹配，338 条 Command。515 行可从所在控件关联命令或处理器。另有 258 条静态检查点＝65 条未进 CSV 的 XAML 事件＋4 条选中/展开绑定＋5 个表格各两种复制＋179 个代码入口或分项（含游戏、命令、历史搜索的 15 处输入法和失焦处理）。这些数字不是独立功能数，所有行为仍待验。

| 生产 XAML 文件 | 声明 / Command |
| --- | ---: |
| AcrylicProductionShellView | 44 / 6 |
| DashboardView | 65 / 16 |
| BlueprintGameBanner | 4 / 3 |
| OverviewLibraryPanel | 3 / 3 |
| OverviewView | 27 / 13 |
| SaveCenterView | 201 / 97 |
| MediaCenterView | 147 / 60 |
| TaskCenterView | 84 / 29 |
| NotificationInboxView | 27 / 9 |
| TrainerCenterView | 66 / 21 |
| MaintenanceView | 219 / 81 |
| GameSaveCenterSettingsView | 66 / 0 |

## 容易漏掉或重复计算的入口

- `DashboardView.xaml:620` 的 DashboardDemoShell 默认折叠；其 54 条声明不是可见入口。实际页面由 `AcrylicProductionShellView.xaml.cs:827–833` 创建，导航在 :650 切换 PageHost。DashboardView 的恢复确认、Toast 和焦点处理仍用，不因旧壳隐藏而删除。
- `GameSaveCenterPlugin.cs:272,318–353`：侧栏及游戏右键 6 项（立即备份、同步媒体、历史、恢复点验证、游戏工具、设置）；前五项捕获游戏集合，设置按插件 ID。命令目录有 7 个工作区和 7 个上下文动作；Ctrl+Shift+P、Ctrl+F 和弹层 Esc 分别验证。恢复和保留的命令目录仅导航到审阅页。
- 历史、候选、任务另有动态显示列、保存、另存、重命名、删除、还原和两种范围重置。必要列不可取消；恢复默认列不等于重置布局。历史 `SaveCenterView.xaml.cs:547` 动态绑定 BackupHistoryView，:193 的 Backups 是非 DashboardViewModel 分支。
- 设置无 Command 声明但有事件：43 个单项默认值、6 种路径 × 4 种操作、生成的错误链接与宿主提交/取消。生产插件未检出独立 NotifyIcon/SystemTray 或 MouseDoubleClick/ClickCount 入口，不排除 Playnite 宿主行为。

按本阶段检查 B/S 编号，补本次迁移位置、参数、焦点、取消、业务实测及截图 SHA。不要用基线脚本替代迁移反查。

## 八张设计原图逐张观察

| 稿件 | 实际观察 | 核验约束 |
| --- | --- | --- |
| home | 山景大横幅、四项总览、最近四个封面与两条活动 | B046/B516 区分当前游戏备份；B509 活动按对象跳转。无图收紧；索引量不是磁盘占用。 |
| history | 左表按今天/昨天分组，右有截图、版本对比、恢复预览 | 保留平面虚拟化及 A/B（B557/B558），四档完整行数 6/5/3/1，前三档首条上缘≤50%/55%/60%。按同数据、同窗口、同 DPI 测。 |
| paths | 四组带数字的状态切换、左三候选、右侧证据与确认/忽略 | B625 扫描、B656 忽略、B659 首备。评分不作概率，草稿不作启用，重扫重启后状态须准确。 |
| trainer | 三条导入、左绑定列表右设置，底端目录/保存/启动 | B832 更多→添加启动项另保留；保留拖放、候选确认和未保存三路退出。 |
| media | 3×3 缩略图、选中框和右侧完整预览、备注及打开/目录 | B406 带 MediaGrid.SelectedItems，B408 对比，B462/B463 文件和目录。夹具核对第八张 ID、擦除与缩放。 |
| tasks | 三个统计、队列/待办页签，选中失败记录下有本地成功时间线 | B764 人工待办不可用普通筛选代替。B786 只重试允许的阶段；云重试不多建本地版本。 |
| inbox | 选中两行，右侧预览仍是单项，底部是批量栏 | B343 用 MediaInboxGrid.SelectedItems，B395 为单项；B374 应用建议，B377 只重试失败项。B490 通知批量已读另验。 |
| maintenance | 顶部环境状态条，左问题列表和诊断，右问题详情和下一步 | B151/B152 导航与待办；不显示暂无数据源的 58%。区分未检查、检查失败、无问题；取消迁移零写入。 |

资源遵循现行 Acrylic 规则，图只对照层级。上述观察不是前后对照结果。真实宿主、主题、DPI、动画连续帧、键盘与新版本跨页联动须由各阶段另行记录。
