# V8 设置 · 9216 真实所选路径文案复验（配色遗留待复验）

改前 `de659213750fdced1fd623cb7d81097b8240b7c1`（[真宿主51280250620](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620)）；上一 [bd79 真宿主横裁复验](../20261223-v8-bd79-settings-host/README.md) `bd79ec81d244bdc477218aa8907e2128875b8771`；本次 `9216e83b1270e813432b9d481cdaa024ce872423`（[真实宿主51478072902](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902)）。三阶段八组原图 SHA-256、尺寸及 RGB 差分见 [settings-pairs.tsv](settings-pairs.tsv)。

| lane | de659 原件 | bd79 原件 | 9216 原件 |
|---|---|---|---|
| 深色普通 | [17641030879](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641030879) | [17644824411](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17644824411) | [17725145471](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17725145471) |
| 深色宽入口 | [17639359884](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639359884) | [17645822886](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17645822886) | [17725455877](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17725455877) |
| 浅色 reduced | [17639824518](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639824518) | [17645091866](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17645091866) | [17724271639](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17724271639) |
| 浅色宽入口 | [17641306951](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641306951) | [17645506562](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17645506562) | [17725216600](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17725216600) |

四个原件均真实 `EmbeddedPlaynite` / SettingsViewport / 698×529 子视图 / 100% DPI、1×渲染；并非四个不同的原生设置尺寸。在原图逐路复核选中的 Worker 路径已有实际非空合成路径，路径卡从错误的“当前字段尚未填写”改为真实被动反馈“Worker 可执行文件：可浏览、校验、打开或复制当前字段。”；没有宣称路径已通过显式校验。对比 bd79 四路整个图像的唯一 RGB 变动矩形 `[362,386,582,399)`，深色1707 px/浅色1700 px，未改动其他像素。全部原图重新下载和校验哈希；de659 同主题原图两路 SHA 完全相同，复算使用同主题真 PNG，不伪造第二样本。

七个生产路径 TextBox 均240×36（含云端目标未命名字段）、同实际有限行/表单宽404，第一真实 Worker 框 x382–622 y424–460，后五行实测 x382–622、y520/568/616/664/745。第二框首屏实际可见上边及两侧，下方按原纵向滚动。无横向裁切，搜索控件/容器317/317×36，完整右圆角，首行较改前 y606 提前182 DIP，头部103、导航156主滚动468×356及路径卡138高度收益保留。上一次几何修复未回归。

**已发现的独立既有浅色缺陷（本版仍未修）：** 在 Light-reduced 和同条件 bd79，状态文字实体像素 RGB(185,192,204) / 白(255,255,255) 实测相对亮度比约1.83:1。同源 Dark 字实体完全相同 RGB(185,192,204)，背景(27,31,41)。上方同主题动态说明文字的实际实体 RGB(101,112,134) 对白约4.98:1。测得真实旧深色笔刷在浅色残留，不是新文案导致。生产 `SetSettingsPathEditorStatus` 仍用 `(Brush)FindResource(...)` 一次性为 Foreground 赋值，本地后续改用原语义动态资源的修正需新 SHA 真图/Windows 试验。本次不计浅色配色通过。

## 原生 Playnite AddonsWindow 生命周期

[de659 原件17641200094](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641200094) · [bd79 原件17645486113](https://github.com/Nikilua/GameSaveCenter/actions/runs/51291151439/artifacts/17645486113) · [9216 原件17724442310](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17724442310)。四张实际647×512生产插件子控件：新旧 bd79 原图4/4 SHA 字节一致，且各自 runners 登记一致；实际运行独立且有活的私有 Worker 和 Playnite。
新真实 Host PID2124→3128，Worker8204→5160，两阶段+runner `passed`、正常关闭；真实配置与 IPC 初值30，非法数字被拒绝，原生取消草稿79后仍30且配置哈希不变，原生保存47后同进程重开及全新进程重启保持47。真实四图全部仍为短暂“正在校验路径 · 保存前请稍候”，不能从这一瞬态推导保存未完成；47由实际配置/IPC回执而非滚回顶部的截图。真实搜索焦点/失焦边完整，原生清除有回执，空搜索截图不呈现其单独边界。原生截图不是外层窗口/原生保存取消页脚，不冒充390 DIP或物理输入。
- `runner.json` SHA-256 `bee60cadcbc3a7cae890d372ecf77f9ee69656c93f7b48b8eca054de4512fb96`
- `round3-settings-before.json` `eeb83012fd333b2ea165e7519530d94d016413ab16e3adfc8f3eb0c5b92a0a09`
- `round3-settings-after.json` `3e24a3e1cce9468c9c226223580546b506479268858c85f63749cd022f437ab0`

四个普通 host jobs 和 backup-smoke 真实成功。封存时 [根一键](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/job/159083613671) / [双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072895)尚运行；连续两个行内错误及详情观察修正、所选路径动态编辑回执必须以相应真实 Windows STA TRX 判定，不能由正常截图推断。五类名称/路由与“巡检”搜索/无结果/真清除、健康巡检依赖禁用已有原生流程实测；所有五类逐页前后截图、全部依赖项可发现性、独立实际390子窗口、>100% DPI/系统高对比物理体验仍不可报全验收。后续配色独立修正待真实浅深两主题验证。
