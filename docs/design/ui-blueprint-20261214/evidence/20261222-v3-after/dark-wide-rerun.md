# V3 真实 Playnite 深色宽屏同 SHA 复验

产品 `889c29721b4b0ef413e0f4823139ac519c4bb376`，未修改源码、分支、门禁或原证据。[原首轮 job](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/job/157493538382) 的[原件 17527168584](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17527168584)仍保留：真实 V3 图和历史已采到，但晚期合成数据复核追加 `fixture-or-host-unverified / InvalidOperationException`，没有原生输入 JSON。不能把它写成通过，也不能在没有输入事件时判成产品鼠标故障。

[同一工作流 attempt 2、单独重跑 job 157514252531](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/attempts/2) `completed/success`。独立读取[真实宿主原件 17531448305](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17531448305)（ZIP SHA-256 `39756fa755ae70f040f8408e16764a196eb64ffbd70d0dac521f5fe0a80312b1`）和[显示原件 17531677389](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17531677389)（ZIP SHA-256 `26dfb0e5a9d4a58a7035f69893e0b02daf4c094a00f5d8f7456fc43ca8857a52`）。

| 实际 Playnite 内容区 | 顶部选框及独立按钮真实点击 | B7 历史详情闭 / 开完整行 |
| --- | --- | --- |
| 620×500 | 7 个选框命中点 + 命令搜索 = 8 | 2 / 2 |
| 980×640 | 本轮不触发该尺寸的原生输入 | 4 / 4 |
| 1280×800 | 7 个选框命中点 + 命令搜索 + 通知 = 9 | 7 / 5 |
| 1600×900 | 7 个选框命中点 + 命令搜索 + 通知 = 9 | 7 / 7 |

- **真正的 Windows 输入**：26/26。同一经过防护验证的 Playnite PID 9168、HWND 393384、前台 `Default` 桌面；每个点为 `HTCLIENT`，真实 `WM_LBUTTONDOWN/UP` 和 PlayniteWindow/PluginDashboard 双 WPF 路由见证一致。图标、游戏名、平台名、空隙、箭头、左右边界各确实只打开一次，搜索焦点正确、Escape 关闭回焦；独立搜索和通知没有串到选框。单独读取浅色 [17528568683](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17528568683) 另外26次也通过。两主题合计52次 Windows SendInput，不是实体鼠标/键盘输入。
- **A/B 晚期门禁和真实几何**：`history-fixture.json` 的同名 A1/B7 ID 不同，真实 Worker 合成索引为1/7；`history-fixture-embedded/fixture-captures.json` 恰八项、全 `measured-exact-content-size`、无附加 late guard error，四档同 ID 正确。托管显示从1024×768调到实测1920×1080，工作区1920×1032。显示工件的四张宽档 A/B 报告哈希与主宿主包实际 PNG 字节分别吻合；缩放1×，不是截图后放大，也不是物理高 DPI 或系统高对比验证。
- **历史与 V3 真图**：真实历史四档同 ID/focus 恢复，1280 第四行、类型/日期/搜索及清除列数 `7→7→0→7→1→0→7`，原焦点恢复。`workspaces-p2-embedded/workspace-captures.json` 内重跑的 `paths-{1280x800,1600x900}-requested.png` 与 `backup-policy-{1280x800,1600x900}-requested.png` 均真实标签/稳定 B7/实际像素/原图哈希吻合；它们独立于[首次对照表](path-policy-before-after.tsv)，不覆盖原图。两个宽档的首页 `HomeFocus` 仍是 CTA 到焦、原焦点未恢复，单独记录，不被本次选框复验改判。

同 SHA [根入口原件 17530675903](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17530675903) 的中文一键入口 exit 0，独立真 Worker 同包证据见 [17528869452](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940294/artifacts/17528869452)。其 Windows SDK 8.0.423 Worker3/3 与 WPF2/2 新增 V3 回归均实际通过；[标准 SDK10 原始 TRX 17529459077](https://github.com/Nikilua/GameSaveCenter/actions/runs/51012940287/artifacts/17529459077) 同样5/5，记录的是与产品完全同 tree `9839453c2dcd2d626cd942040bd02516686a354a` 的 PR merge SHA `d891c7bb843741a8b995ff47c440b894509c2b97`，不是最终 main 产品 SHA。本页仅关闭深色宽屏原生选框的首次失败，不覆盖其它环境、标准打包或证据缺口。
