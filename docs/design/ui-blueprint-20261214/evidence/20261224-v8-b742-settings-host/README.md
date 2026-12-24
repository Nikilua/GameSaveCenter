# V8 设置 · b742 真实路径反馈配色终轮复验

原始改前 `de659213750fdced1fd623cb7d81097b8240b7c1`（[真实宿主51280250620](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620)）；上一 [9216 文案对照](../20261224-v8-9216-settings-host/README.md) `9216e83b1270e813432b9d481cdaa024ce872423`；本次 `b742efddddc1809f42f7b428813458fd16486484`（[真实宿主51484319006](https://github.com/Nikilua/GameSaveCenter/actions/runs/51484319006)）。三阶段八组原图 SHA-256、尺寸及 RGB 差分见 [settings-pairs.tsv](settings-pairs.tsv)。

| lane | de659 原件 | 9216 原件 | b742 原件 |
|---|---|---|---|
| 深色普通 | [17641030879](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641030879) | [17725145471](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17725145471) | [17727480667](https://github.com/Nikilua/GameSaveCenter/actions/runs/51484319006/artifacts/17727480667) |
| 深色宽入口 | [17639359884](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639359884) | [17725455877](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17725455877) | [17727627194](https://github.com/Nikilua/GameSaveCenter/actions/runs/51484319006/artifacts/17727627194) |
| 浅色 reduced | [17639824518](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639824518) | [17724271639](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17724271639) | [17726916112](https://github.com/Nikilua/GameSaveCenter/actions/runs/51484319006/artifacts/17726916112) |
| 浅色宽入口 | [17641306951](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641306951) | [17725216600](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17725216600) | [17727251344](https://github.com/Nikilua/GameSaveCenter/actions/runs/51484319006/artifacts/17727251344) |

全部四路原件为真 Playnite SettingsViewport / 698×529 子视图 / 100% DPI、1×渲染；不是四个不同的原生设置尺寸。路径工具卡保留真实非空合成 Worker 输入及被动提示“可浏览、校验、打开或复制当前字段。”，并不假称已通过显式校验。对比真实 9216，两个浅色原图 RGB 差仅同一提示文字区域 `[229,386,582,399)`，每幅1911像素；深色原图与上一版逐字节相同。其余任何像素没有改变，不只是某些尺寸检查通过。

实测提示区域 `[229,386,582,400)` 内非抗锯齿实体字颜色与同一卡片底色（计算相对亮度比）：
- 浅色 9216 字RGB(185,192,204)/背景(255,255,255)，1.83012:1；b742 真原图字变为(86,94,110)/同底，**6.51784:1**，较前色缺陷已真实修复。实图准确文字保留，非用模拟资源值计算。
- 深色两版字(185,192,204)/背景(27,31,41)，**9.00243:1**（约9.00:1）不变。
- 正常提示/错误反馈切换的动态主题行为另以真正 Windows STA 测试结果认定；当前真实截图只包含正常提示，不宣称实际错误配色也逐图覆盖。

七个生产路径框均240×36（包括未命名的云端目标），实测表单宽404、范围x218–622、第一真实 Worker x382–622 y424–460，后五行实测 x382–622/y520、568、616、664、745，第二框首屏实际可见上缘及边界。无横向裁切，搜索317/317×36完整右圆角，首行较de659 y606 提前182 DIP，头部103、导航156、主滚动468×356及路径卡138高度收益保留。与本次前版几何完全相同。

## 真实原生设置生命周期（四图647×512）

[改前17641200094](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641200094) · [9216的17724442310](https://github.com/Nikilua/GameSaveCenter/actions/runs/51478072902/artifacts/17724442310) · [b742的17726093666](https://github.com/Nikilua/GameSaveCenter/actions/runs/51484319006/artifacts/17726093666)。原生 Playnite AddonsWindow 内实际生产插件设置子控件，非外层窗口/原生保存取消页脚。新四图与9216各自全字节相同，真实新两进程确认不是复用截图：Playnite PID1956→2292，Worker8356→7776；私有配置与 IPC 初值30，非法数字被拒绝，真实取消草稿79后仍30且配置哈希不变，原生保存47后同进程重新打开及全新进程重启保持47，两次 graceful，两阶段和runner passed。四帧实际显示短时“正在校验路径 · 保存前请稍候”，真实结果由 config/IPC而非滚回顶部的截图判断。原图哈希与runner一致：
- `runner.json` SHA256 `cc347ef7ed2ff61cfdc6a8270314e2dbf35bf3b9aa28f97f3b7646989f6d66b3`；
- `round3-settings-before.json` `f38902f055f55bb5394e5011267901082c94f55f600c3ff75b766428c7643d49`；
- `round3-settings-after.json` `fbf8785e30bdd319aa33fa597be9f6811a14df052e858353da00de7d2503ece4`。

实际原生搜索焦点与失焦各完整边缘、真实清除行为有回执，空搜索截图未展示清除按钮几何；五类名称及顺序、“巡检”搜索/无结果/真清除、健康巡检依赖禁用已有原生流程实测；非所有5类的逐页前后截图/所有依赖提示的 UIA 发现性。独立受控 Windows WPF 1040→698→390→698 不是实际 Playnite 原生390的图，>100% DPI/系统高对比物理体验及实际输入不在本批准据内。**上述真 Settings 样本的几何、文案和正常配色已通过，剩余全量及环境门禁不以主观视觉代替。** 四个普通 host jobs、backup-smoke 与 P0均成功；封存时 [根一键](https://github.com/Nikilua/GameSaveCenter/actions/runs/51484319006/job/159104315551) / [双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51484318915)仍运行。系统高对比独立探查失败，受控 WPF 高对比三页为成功，二者不得混为物理验收。
