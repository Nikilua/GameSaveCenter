# V4 改后首轮：真实 Playnite 窄窗（f97eed5）

这份记录只覆盖 `f97eed5fec5df7b628f20a1127455c4756018adf`，是 **V4 首轮改后证据，不是 V4 最终通过**。来源：[隔离 Playnite 10.56，run 51022794529](https://github.com/Nikilua/GameSaveCenter/actions/runs/51022794529) 的[暗色正常动效](https://github.com/Nikilua/GameSaveCenter/actions/runs/51022794529/artifacts/17532357336)和[浅色减弱动效](https://github.com/Nikilua/GameSaveCenter/actions/runs/51022794529/artifacts/17532186281)。来源均为 `EmbeddedPlaynite-HostedSyntheticWorkspace`、实际缩放 1.0；不是用户图库、离屏样机、高 DPI 或系统高对比验证。

## 首屏（两主题一致，单位 DIP）

| 区域 | 620×500 | 980×640 |
|---|---|---|
| 当前游戏媒体 | 网格控件与搜索、分类同屏；首张 y242–415，两张完整卡。第二行只露图，已解码且与视口相交的 4 张不是 4 张完整卡 | 首张 y289 起；三张的缩略图、文件名、时间和状态可读，但 y442 处卡片底缘被内滚动视口截掉，不能算 3 张外框完整卡。加入比较、收藏/备注及「查看媒体详情」可见 |
| 媒体收件箱（待归类） | 首个选中行描边 y335–383，两条都完整显示；批量区、当前分类目标和主动作可见，全部列与尾部入口不在首屏 | 首个选中行描边 y287–335，两条都完整显示；批量入口同一行，表内水平滚动可见，原因尾部仍截断；两行下方有较多空白 |

逐张打开了 8 张未修改 PNG；[TSV](measurements.tsv) 保留真实路由、原 ZIP / PNG SHA-256、尺寸、主题和观察。表格是实际的 **2 条样本中有 2 条完整**，不能推断 4 行容量。图库的 `VisibleDecodedThumbnails` 是和视口有交集的已解码项，不是整卡计数。两主题均保留在合成游戏下接收的真实 11 条图库记录（截图 10、录像 1，摘要 365392 字节）；按各自运行中的稳定 ID、内容哈希和 Worker 数据核验，跨宿主不硬比随机 ID。

### 独立真实 Worker 流程（暗色 620×500）

同一[暗色窄窗工件](https://github.com/Nikilua/GameSaveCenter/actions/runs/51022794529/artifacts/17532357336)的 `ui-qa/blueprint-host/round3-media-inbox-actions/` 中，`result.json` 和 4 张 PNG 哈希已核验。通过生产控件的程序化交互，取消保留 2 条待归类且写入 `0/0`；制造隔离样本的文件占用后，一条成功、一条失败（写入 `1/0`），只保留失败项供重试；仅重试失败项后收件箱清空，写入 `1/1`，最终按相同目标 ID、媒体 ID 和原字节核验。它不验证实体按键或后续原生导航按钮的 UIA/焦点；按钮修复后应重跑。

### 宽窗未验收

[暗色宽窗 job](https://github.com/Nikilua/GameSaveCenter/actions/runs/51022794529/job/157526806985)、[浅色宽窗 job](https://github.com/Nikilua/GameSaveCenter/actions/runs/51022794529/job/157526806977) 均等不到完整宿主审计 `summary.json`（超时，退出 2）。[暗色 PARTIAL](https://github.com/Nikilua/GameSaveCenter/actions/runs/51022794529/artifacts/17532891402)和[浅色 PARTIAL](https://github.com/Nikilua/GameSaveCenter/actions/runs/51022794529/artifacts/17533955122)不含同批有数据、已校验的 1280×800 / 1600×900 V4 图，也不证明原生输入失败或成功。显式无美术宽窗用的是不同数据条件，不能代替有数据的 V4 验收。在修正提交上应重新采集双主题宽档，并以相同条件复测窄窗完整行/卡及失败项操作。f97 的一键入口和双 SDK 构建都未通过；本记录不放行后续阶段。
