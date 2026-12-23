# V4 复验：46958db → 95c4b73 的真实 Playnite 首屏

`46958db5e811a28c9f9ee2fdce229a8d60d6b830`（[run 51212725716](https://github.com/Nikilua/GameSaveCenter/actions/runs/51212725716)）对 `95c4b733eee35d9dc6550d35ceb4342371678a9f`（[run 51217394529](https://github.com/Nikilua/GameSaveCenter/actions/runs/51217394529)）。同主题、实际 DIP、路由、动效及相同合成媒体顺序/字节摘要；原始 PNG SHA-256 及工件见 [TSV](measurements.tsv)。所有图取加载生产控件的隔离 Playnite 10.56，1.0 倍缩放，非用户库/实体 DPI 复验。95c4 原件：[暗窄17614357766](https://github.com/Nikilua/GameSaveCenter/actions/runs/51217394529/artifacts/17614357766)、[浅窄17615465884](https://github.com/Nikilua/GameSaveCenter/actions/runs/51217394529/artifacts/17615465884)、[暗宽17616235117](https://github.com/Nikilua/GameSaveCenter/actions/runs/51217394529/artifacts/17616235117)、[浅宽17615401023](https://github.com/Nikilua/GameSaveCenter/actions/runs/51217394529/artifacts/17615401023)。

| 实测 DIP | 图库首卡 y / 完整外框卡 | 待归类首行 y / 完整行 |
|---|---|---|
|620×500|242→242 / 2→2|349→349 / 2→2|
|980×640|289→289 / 0→0；三张主要文字始终可读，卡底裁|298→298 / 2→2|
|1280×800|322→322 / 4→2；另两张第二行文字可读，卡底最后约10 DIP裁|366→366 / 2→2|
|1600×900|258→258 / 11→11（含正常图/损坏图/录像）|349→349 / 2→2|

深浅合计 **8/8 窄图与469字节完全相同**。1280 深浅右侧「打开媒体」「打开所在目录」由裁切变成完整，约 y701–735；左侧「收藏所选」「取消收藏」完整，第三个「应用当前备注」只露 x784–806 左边，横向仍裁。1600左右动作保持可见。截图不能证明实体键盘/点击，也不是后续左页脚候选的证据。

## 真交互与视口，分别判定

| 真实宽窗交互 | 469 | 95 |
|---|---:|---:|
|Dark 1600|11773 ms 通过|11693 ms 通过|
|Dark 1280|12954 ms 未通过|12762 ms 未通过|
|Light 1600|14180 ms 未通过|9925 ms 通过|
|Light 1280|15671 ms 未通过|11043 ms 通过|

95 暗色 1280 在 `return-to-original-game` 耗尽原总预算，恢复也无预算；同窗预交互原图、完整媒体 ID / 字节、真实最后卡被选中且全部可见都成立，不能代替返回原游戏及原选择的门禁。八次切游戏追踪里最大同步间隔均 `picker-icon-updated→picker-background-request-returned`，样本全在探针 dispatcher：去空同名/返回的主要间隔对为 Dark1600 4.724/4.455、Dark1280 5.301/4.994、Light1600 3.833/3.665、Light1280 4.290/4.107 秒；不把这段 UI 同步耗时直接归给 Worker 内部。

95 深浅两个成功的真实 1600 宿主均记录同宽窗口高 900→828→900 DIP。List 实高 520→448→520；真实 Presenter、ScrollOwner 和 Panel **三个值均** 518→446→518 DIP；图库宽806和extent516不变，滚动余量0→70→0，最后卡整高可见 True→False→True（原 `workspace-progress.jsonl` 的额外几何记录，非三张截图）。独立受控 Gallery 夹具请求 440 却仍为 Actual513、Measure/Arrange=False，不能当作真实宿主视口缺陷。95 根入口和暗色 1280 门禁未通过，**V4 未收口，后续左页脚修改尚待新的真实宿主截图**。
