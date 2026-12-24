# V8 设置 · bd79 横向布局复验与真实生命周期

改前 `de659213750fdced1fd623cb7d81097b8240b7c1`（[真宿主51280250620](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620)）；[5a3c 首轮负例](../20261223-v8-5a3c-settings-host/README.md)（[真宿主51287575333](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333)）；本次 `bd79ec81d244bdc477218aa8907e2128875b8771`（[真宿主51291151439](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439)）。三阶段八组原图 SHA-256、尺寸和 RGB 差分见 [settings-pairs.tsv](settings-pairs.tsv)。

## 实际常规设置：四路 698×529 子视图

| lane | de659 原件 | 5a 原件 | bd79 原件 |
|---|---|---|---|
| 深色普通 | [17641030879](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641030879) | [17643411726](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17643411726) | [17644824411](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17644824411) |
| 深色宽窗口 | [17639359884](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639359884) | [17643574823](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17643574823) | [17645822886](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17645822886) |
| 浅色 reduced | [17639824518](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639824518) | [17644415037](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17644415037) | [17645091866](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17645091866) |
| 浅色宽窗口 | [17641306951](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641306951) | [17643966907](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17643966907) | [17645506562](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17645506562) |

全部原图为真正隔离 Playnite 插件设置子视图 `ui-qa/blueprint-host/settings/embedded-current/viewport/settings.png`（100% DPI、1×渲染），不是按宿主 lane 命名推算出的四档原生设置尺寸。实际首屏中，头部 121→103 DIP、导航栏 190→156、主滚动区 430×334→468×356、共用路径工具卡 208→138：较改前的增益保留。

- **路径框不再横向裁切。** 真图 Worker 框 5a x448–806 、右端越过表单184 DIP；bd79 x382–622、y424–460 真正画出两端完整圆角边框，保留 de659 y606→424 的182 DIP纵向提前。y472 的 Ludusavi 条首屏可见其上沿与两侧，余路径在纵向下方正常滚动。视觉树中七个原生路径 TextBox 均为240×36（包含未命名的云端目标），每个实际行 Grid 和内 StackPanel 均宽404，低于折叠线五个框对应真实几何 x382–622、y520/568/616/664/745；表单实际 x218–622、宽404，无需横向滚动，也未更改滚动设置。对比真实 5a 七框宽358、右端806；de659 七框宽366、右端622但第一框在首屏下方。
- **搜索边缘不再裁切。** 四路均为真实容器/输入框宽317/317、高36（de659为313/328，5a为317/332）。真图右侧中线 x408 有完整描边、复位按钮保持分列。原生组另覆盖有焦点与失焦。真实原生功能验证已使用清除按钮，但空搜索的八帧不展示非空状态按钮，不宣称它的实测像素边界或物理键盘覆盖。
- **另有文案问题仍存。** 实际 Worker 有合成测试路径，而路径工具卡仍写“当前字段尚未填写”。是可重复的真实同屏不一致，不影响这里的几何测量，也不是该版已修复。需要独立纠正所选编辑框的提示后再实拍确认。

## 原生 Playnite AddonsWindow 设置生命周期：四帧 647×512

[de659 原件17641200094](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641200094) · [5a 原件17642453468](https://github.com/Nikilua/GameSaveCenter/actions/runs/51287575333/artifacts/17642453468) · [bd79 原件17645486113](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17645486113)。均为实际生产设置子控件的渲染截图，不是含外层导航或原生保存/取消页脚的完整窗口。bd79 子图搜索在 `01` 有焦点及后续失焦均可见完整边框（左92/右389），与5a同组截图的 RGB 改动仅在头部。四帧短时状态都实际显示“正在校验路径 · 保存前请稍候”；`01` 真草稿79不再与“已保存”同帧，本版并未修改异步保存状态机制，不能由未重现推导出5a状态时序已修正。

- 真 Playnite PID 8608→5280、同私有配置下随应用 Worker 5728→4672、两次正常关闭、两阶段+runner `passed`。真实配置与 IPC 初值30；非法数字拒绝；原生取消草稿79保留30且文件 SHA 未变；原生保存47，实际同进程重开及全新进程重启均留存47。47从实际配置/字段/Worker回执读取，不从已滚回分类顶部的图中猜读。三个决定性 JSON SHA-256：`runner.json` `82a67b666e26052ace85896ac810588f569f4a2db0637a1d1c4131dcb70e28cb`；`round3-settings-before.json` `0d931205421c26d4672df900d49a0885ad3aec5cffb2994268cd289b961780b5`；`round3-settings-after.json` `19ed6fb1c9e7d07b7aebb514e7a8ff0dd1edef8bdfb2f5137b242ac422de84f5`。四张图哈希与 runner 登记一致。
- 原生流程核对五个实际分类及顺序，“巡检”搜索命中、无结果、真实清除、回到原类，并检查实际禁用健康巡检依赖。仅“常规与目录”和“自动化与媒体”有本批直接正文截图，无证据说所有五类或依赖提示的读屏可发现性逐场景通过。1040→698→390→698字段横向返回与连续两条主/行内错误替换属于独立受控 Windows WPF 测试，不是实际 Playnite 390 或本截图之证据。系统高对比实机、>100% DPI、物理输入仍不在本批准据内。

**结论：** bd79 修复 5a 的真实输入框与搜索裁切，实际设置保存、取消和重启保持通过；冻结本版对照，不把仍可见的所选路径文案错判或未覆盖状态写成通过。四个实际屏幕 job 和原生设置所属 backup-smoke job 均已成功；采样时同 SHA [根任务](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/job/158442547809)与[双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151359)仍在运行。
