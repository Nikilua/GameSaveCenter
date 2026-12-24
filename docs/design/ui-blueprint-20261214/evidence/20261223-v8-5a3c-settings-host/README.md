# V8 设置 · 5a3c 首轮真宿主采样（未通过视觉验收）

改前 `de659213750fdced1fd623cb7d81097b8240b7c1`（[真宿主 51280250620](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620)），改后 `5a3c32f04edc20f36fa7e3bfdf90ef412e4c1bf7`（[真宿主 51287575333](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333)）。原图 SHA-256、尺寸和 RGB 差分见 [settings-pairs.tsv](settings-pairs.tsv)。八对截图分为两组，不混用宿主和子视图尺寸。

## 常规设置子视图：四对 698 × 529，深/浅、普通/宽窗口 lane

| lane | 改前原件 | 改后原件 |
|---|---|---|
| 深色普通 | [17641030879](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641030879) | [17643411726](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17643411726) |
| 深色宽窗口 | [17639359884](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639359884) | [17643574823](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17643574823) |
| 浅色 reduced | [17639824518](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639824518) | [17644415037](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17644415037) |
| 浅色宽窗口 | [17641306951](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641306951) | [17643966907](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17643966907) |

路径 `ui-qa/blueprint-host/settings/embedded-current/viewport/settings.png`。实图四路同为 100% DPI 下 698×529 子视图，不是 4 个实际设置尺寸。改后两主题各自普通/宽窗口像素差仅同一个折叠说明标题的高亮区域 `[219,230,621,265)`，不构成键盘焦点证据。改后头部 121→103 DIP、导航栏 190→156、主滚动区 430×334→468×356、共用路径工具卡 208→138；表单起点 y164→142。第一实际 Worker 路径编辑框由 y606–642（原版需向下滚）提升至 y424–460；与上方选择路径字段的下拉框不是同一控件。路径说明入口与上述真实浏览、校验、打开、复制入口仍在。

**阻断：真实路径输入框横向裁切，四路均复现。** 改前 Worker 框 x256–622，完整容纳在 x256–622、宽366 的表单内。改后 `CoreToolFields` 与实际行的外 Grid 均为 x218–622、宽404；其内自量测的水平 StackPanel 却宽588。实际 Worker 框 x448–806、宽358，高36；右端越过表单边622达184 DIP、甚至越过子视图边698达108 DIP。余六条路径编辑器同宽同边界（首行 y424，其后 y472/520/568/616/664/745）。实际截图 Worker 路径内容/右圆角裁断，页面没有横向滚动入口。上方路径卡状态写“当前字段尚未填写”而实际编辑框内已有测试路径；只记录观察，未验证状态稳定后的表现。宽度数据来自同 ZIP 的 `settings/visual-tree-*.json`、坐标来自 `settings/gates/overflow-classification.json` 和原图；分类器把这些节点归在 `IntentionalScrollableOverflow` 并报 `RealFixedLayoutOverflow=0`，不能代替横向包含与人工复核。

**搜索：既有裁切仍在。** 实际 `SettingsSearchField` / `SettingsSearchTextBox` 均高36，改前宽313/328，改后宽317/332，两主题容器均比输入框窄15 DIP，右圆角裁断。实际原生子视图在“正在校验路径”短暂帧能看到完整右边缘，回到“已保存”帧出现右裁；原版旧原件也有同类裁切，无证据说搜索失去输入或焦点。

## 原生 Playnite AddonsWindow 设置生命周期：四对 647 × 512

[改前原件 17641200094](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641200094) · [改后原件 17642453468](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17642453468)。四张是原生窗口内的生产插件子控件，不含外层窗口及真实保存/取消页脚；调用了同窗口实际可见启用的原生按钮，不能据子图宣称页脚布局或物理指针/键盘通过。两版各套内部条件配对；改后暗色真实画面显示较早出现的媒体设置和完整换行的 `0–1439` 提示。

- 改后同一私有配置、两个真实 Playnite 进程 2040→1964、两个真实 Worker 5920→1284、两次正常关闭、两个阶段及 runner 均 `passed`。真实配置/Worker 初值30；非法数字被拒绝；真实取消丢弃草稿79，配置 SHA 不变；真实保存47，同进程重开及全新进程重启后保持47。保存后 47 依据实际字段、Worker 与文件回执，不是从被滚回表单顶部的截图读出。`runner.json` SHA-256 `853b007f59a795ac236358c83ab9e975f1dffd648f7c192e36da367e04cb93b0`；`round3-settings-before.json` `965945b3131c33c84f2c905460841c6656682b34ea84ea611f9d380cca94c748`；`round3-settings-after.json` `0e9e571193e22c43fe473948b3defc04e309333052e1022c3d444144df2bf4ac`。
- `01-discard-draft` 改后原图同时显示实际草稿79与“已保存 · 由 Playnite 保存按钮提交”，此刻真实配置/Worker 仍是30。探针在直接更新已绑定 TextBox 后同步截图，提示刷新排至 Dispatcher 后台队列，未经过自然焦点离开/等待稳定；这是已观察到的不一致帧，不当作已保存，也不足以判定稳定输入后仍显示旧提示。`02` 为校验中，`03/04` 保存/重启后相同画面。
- 原生流程实际检查五个分类名字及顺序（常规与目录、备份与恢复、外观与可访问性、自动化与媒体、设置迁移）、“巡检”命中/无结果/按真实清除并恢复原类，以及健康巡检依赖禁用。原图直接展示的正文仅常规与目录、自动化与媒体两类。连续两种不同错误的内联替换、全部依赖项的提示/键盘可发现性、独立 390 DIP 的 Windows WPF 证据都不冒充本次原生宿主截图。全部五类逐页验收、系统高对比物理体验及 >100% DPI 本批未验。

**结论：** 真实原生设置保存/取消/重启通过；普通子视图的首屏纵向收益真实，但右侧生产输入框裁断，V8 **不得验收**。布局修正须用后续 exact SHA 重拍验证；采样时同 SHA 的 [one-click 根任务](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/job/158430339549)和 [双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575312)尚未结束，不能以子任务或产物替代其结论。
