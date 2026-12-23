# V6 修改器中心：首次真宿主改后（74d1d8e）

[改前 154c4f9](../20261223-v6-154c-before/README.md) 和改后 74d1d8e63f5ab5b7f77f7835f46442f0f0b8af1e 都是真 Playnite 10.56 内嵌、100% DIP、隔离真实 Worker。改后 [运行 51243479172](https://github.com/Nikilua/GameSaveCenter/actions/runs/51243479172) 原件：[深窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51243479172/artifacts/17625980988)、[浅窄且减少动画](https://github.com/Nikilua/GameSaveCenter/actions/runs/51243479172/artifacts/17625816097)、[深宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51243479172/artifacts/17625134377)、[浅宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51243479172/artifacts/17626510989)。改后 16 张逐张打开、核对 PNG SHA：[trainer-comparison.tsv](trainer-comparison.tsv)。8 个空态配对、6 个带数据配对；改前浅色 620/980 的诊断没有绑定行证据，两张改后原图不能填作旧样本。

| 实际尺寸 | 同状态数据行位置（行顶，DIP） | 改后首屏核验 |
| --- | --- | --- |
| 620×500 / 980×640 | 深：326→244；浅：无实测带工具改前→244。行高 66→58 | 浅色无 toast 时，名称、类型、来源、完整版本、文件状态、详情入口均可见；深色原图中真实 R6 toast 覆盖较高的行，620 挡住大部分名称和状态、980 右侧状态被挡。保留取证，不关闭或抹掉 toast。 |
| 1280×800 | 深浅均 282→200，h66→58 | 左侧完整一行，列表版本尾部略裁，右侧版本完整；来源、文件可用、实际启用和随游戏启动关闭可见，复制路径/文件夹/保存/启动/解绑入口保留，管理员权限及更多设置需滚动。 |
| 1600×900 | 深浅均 240→200，h66→58 | 完整名称、类型、来源、版本，实际三开关均关闭，更多设置、复制路径及原工作入口可见。 |

空态仍有四真实页签和四种可发现导入入口，重复当前游戏身份退回顶部，共享空态卡靠上且不吞整屏。与 [trainer.png](../../trainer.png) 一样展示设置与条目分工，不用概念图的模拟三条代替真一条。此 SHA 列表第二行只绑定 AutoStartDisplay，第一行只绑定 FileStateDisplay；「已就绪 · 手动启动」不是启用证据，620/980 确实未见显式「未启用」；宽窗关闭开关和真实持久化共同证明禁用。手动入口不等于已执行工具。

四份带数据收据核对真实 B GUID、ToolId/VersionId、相同空白无脚本 CT SHA-256 8c3426efbe49a7f925e7c5752f93096574cede5c5f4462a9c8661c640a901e19、A 仍零、禁用、无随游戏启动/管理员权限、原宿主恢复；没有启动、外传或未知程序。深/浅窄诊断调用既有只读刷新，1528/2083 ms；深/浅宽自然读回，2209/1930 ms。只证明各自真实会话；GUID 不跨会话复用。

## 未收口，门禁与真实动作独立

- [一键入口原始诊断](https://github.com/Nikilua/GameSaveCenter/actions/runs/51243479172/artifacts/17624887721) 以及两个 [Windows SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51243479150) 在两条旧源码断言止步：支持拖拽格式提示原契约及真实工具栏响应式对齐；不以四宿主截图代替。根原件是真正 74d1d8e，两 SDK 的诊断源为内容同树、可追溯的 PR 合并 SHA 91e3724。
- 三份源码 TRX 的 9 个新 V6 草稿决策／身份／合同行通过；未执行 5 个产品 Windows STA 视觉/抽屉条目（CI 的合成诊断自测不计）。设计要求的真实未保存取消、放弃、保存，当前原图没有执行；后续独立同程序 UIA 真弹窗诊断需证明 B 的唯一禁用惰性工具与 A 独立，不能借源码测试宣称真实操作。
- 保留四档截图的原始遮挡、1280 滚动取舍和当前紧凑状态缺口。后续布局/提示/禁用文案修订必须绑定新的真机证据。本阶段不覆盖真实工具启动、线上下载、系统高对比或物理高 DPI。
