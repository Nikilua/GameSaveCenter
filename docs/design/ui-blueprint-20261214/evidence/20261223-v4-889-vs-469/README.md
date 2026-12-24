# V4：真实 Playnite 四档双主题前后对照

改前 `889c29721b4b0ef413e0f4823139ac519c4bb376`（[run 51012940294](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294)）；改后 `46958db5e811a28c9f9ee2fdce229a8d60d6b830`（[run 51212725716](https://github.com/Nikilua/GameSaveCenter/actions/runs/51212725716)）。32 张原始页面 PNG 和两批合成对象的顺序、字节摘要已核验：每档相同 11 项图库（含损坏缩略图与录像）/ 2 项待归类。测量是 100% DPI 下真实嵌入内容 DIP。四条验收线路中，浅色窄窗使用减弱动效，其余正常；同组前后匹配。清单的 PNG 成员为封存包内路径；GitHub 原工件中的页面图位于 `ui-qa/blueprint-host/workspaces-p2-embedded/`。前图两档宽屏有探针“比较已清空”残留，改后 1280 也沿用先前1600的残留；不能把 1600 文案消失独立算作产品增益。

| DIP | 待归类首行 y / 完整行 | 媒体图库首卡 y / 完整外框卡 |
|---|---|---|
|620×500|383 → 349 / 1 → 2|242 → 242 / 2 → 2；下排仍只看见图片|
|980×640|356 → 298 / 2 → 2|358 → 289 / 0 → 0；两版都有三张文字可读但底缘被裁|
|1280×800|385 → 366 / 2 → 2|355 → 322 / 2 → 4；第三排只露图片|
|1600×900|394 → 349 / 2 → 2|319 → 258 / 8 → 11；异常图/录像均有实状态而非假缩图|

**1280 局限**：改后增加第二行完整卡，但原在首屏的左侧批量尾栏与右侧打开动作不再完整。外页可见边界约 y758，左侧数组只露第三行图片，右栏按钮只露最上缘；外页滚动轨仍在，尚未实测这一宽度所有尾栏操作的焦点/滚动。1600 左批量与右打开动作都仍在首屏。待归类 1600 首屏已有清空选择、重置列宽、批次历史、忽略和建议，1280 仍需下滚看部分动作。列表消息的列裁切不能当作业务能力删除。

**真宿主操作门禁仍红**：[暗宽 17612193712](https://github.com/Nikilua/GameSaveCenter/actions/runs/51212725716/artifacts/17612193712)，[浅宽 17613446838](https://github.com/Nikilua/GameSaveCenter/actions/runs/51212725716/artifacts/17613446838)。两档保留 22 条生产路由及 322/316 条阶段日志；不是前一个 f97 的整页超时。暗 1600 真实交互 verified（11773 ms）。暗 1280 12954 ms、浅 1600 14180 ms、浅 1280 15671 ms 均在 `return-to-original-game` 耗尽总预算，恢复也没有余量；三者都真实验证了正常/坏图/录像、网格/列表回切锚点、比较及同名空库，仅不能给返回和恢复原选择记过。两宽主步骤 exit 1，而同一 job 顶部选择器原生输入检查另行通过。四组宽图都在实际交互前保存，身份、11 数据、画面与 Hash 真，不可拿这些图替代红色交互门禁。一键和受控图库测试也有独立失败。这不是全阶段通过。

窄档：[暗 17611348928](https://github.com/Nikilua/GameSaveCenter/actions/runs/51212725716/artifacts/17611348928)、[浅 17612294895](https://github.com/Nikilua/GameSaveCenter/actions/runs/51212725716/artifacts/17612294895) 均绿。暗620真实 Worker 取消 0/0 → 部分完成 1/0 → 仅重试失败 1/1 → 精确目标/字节仍 1/1，另存 `round3-media-inbox-actions` 4 帧；未把程序化导航写作物理键盘验收。改前工件 [暗窄17527768566](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17527768566)、[浅窄17527427094](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17527427094)、[暗宽17531448305](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17531448305)、[浅宽17528568683](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17528568683) 可与清单校验。
