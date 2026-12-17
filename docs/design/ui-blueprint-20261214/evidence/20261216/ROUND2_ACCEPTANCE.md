# 正式版第二轮验收证据索引

- 产品基线：`dde1d410e82dc71d748bf723517ce460263367a4`，主分支已包含原审计、首轮 UI，以及窄窗存档详情动效修复。旧动效 PR 的精确提交 [Windows 复验](https://github.com/Nikilua/GameSaveCenter/actions/runs/49701605811) 通过；它没有运行带资料的 Playnite 宿主。
- 正式第二轮以 P0 路径和传输为先，做完带数据的历史页改前基线后再改布局。等样板过首屏指标再推广，不全仓替换共享资源。
- 所有运行只用合成游戏、存档与媒体；远端是本地假目录，恢复使用另建目标。禁止运行日常 Playnite，也不改默认 Worker、Ludusavi 和真实云端。

| 目标 | 已验证 | 待验 |
| --- | --- | --- |
| 存档忽略到双路径备份与恢复 | Linux 和托管 Windows 用真实 Ludusavi 覆盖两条路径、忽略/重扫、独立恢复哈希 | 单条真实 Playnite 新建备份、重新打开历史、恢复的连贯操作；独立进程重启及部分 Windows 权限变体 |
| 云端归属与禁用 | Linux 和托管 Windows 用真实 CLI 配本地测试远端；验证白名单、禁用后不再调用、非目标 B 未变 | 宿主按钮驱动的传输链、不使用真实云账户 |
| 历史样板 | 953 条声明盘点、八张概念图逐张核对；托管 Playnite 已取同一合成 A1/B7 深浅色改前实际尺寸与首屏数据 | 同条件改后图、未达实际尺寸的宽屏、空/异常/动效 |
| 一键安装、真实 Playnite 与 Orbit | 本轮基线精确提交一键退出 0，实装隔离 Playnite；Orbit 104 项交互与布局自检及八图 | 改版最终提交及合并后 main 的门禁、物理窗口/输入/DPI |
| 其余工作区 | 未改布局，待历史样板通过 | 逐页记录入口、宽窄、深浅、空/异常、动效、DPI 与键盘 |

不以退出码、几何估算或离屏空图替代实际业务、输入或主题验收。没有实际测过的组合继续标为待验。

## 基线来源与可重复度

精确提交 `2d44421d60ca75bdf4483a29156cfdbcebc0a506`，主分支的比较基点是 `dde1d410e82dc71d748bf723517ce460263367a4`。下列产物均来自 GitHub 托管 Windows，不使用日用 Playnite、真实账号、存档或远端。

- [Windows P0 定向](https://github.com/Nikilua/GameSaveCenter/actions/runs/49733336929/artifacts/16969337884)：72 通过、0 失败、1 跳过。跳过项是明确只在 Linux 运行的真实 CLI 端到端用例；Linux 综合 125/125 的范围不同，不累加。
- [仓库根中文一键入口](https://github.com/Nikilua/GameSaveCenter/actions/runs/49733336929/artifacts/16969778924)：`GameSaveCenter-一键构建安装运行.cmd` 实际调用 Run.cmd、退出 0；TRX 共 2352 项，2279 通过、0 失败、73 跳过。ZIP / PEXT、六程序集 SHA-256、产品身份、隔离 Playnite 10.56 启动，独立 profile 和 Worker 均核实。不是用户日用配置的安装证明。
- [Orbit WPF 自检](https://github.com/Nikilua/GameSaveCenter/actions/runs/49733336929/artifacts/16969237666)：`Preview.ps1 -Check` 的 104 项自检及 8 张 1280×820 样机图。样机不代表生产 Playnite。
- [生产改前深色](https://github.com/Nikilua/GameSaveCenter/actions/runs/49733336929/artifacts/16969228496)、[生产改前浅色（减少动效）](https://github.com/Nikilua/GameSaveCenter/actions/runs/49733336929/artifacts/16969507861)：两个隔离实例、实测 100% DPI、Playnite 内嵌 WPF 视觉树。A1/B7 是同名、不同 GUID 的合成索引记录；不证明 UI 实际创建归档。维护子页标签「诊断概览」「问题列表」误采为「进程映射」，不得作为对应子页证据。常规和减少动效配置不同，不作两主题动效对照。

| 历史 B7，选中详情关闭 | 实际内容尺寸（DIP） | 首行顶部（DIP） | 首屏完整行数 |
| --- | ---: | ---: | ---: |
| 宽窗请求 1600×900 或 1280×800 | 997×786 | 684（87.02%） | 1 |
| 中窗 | 980×640 | 首屏无完整行 | 0 |
| 窄窗 | 620×500 | 首屏无完整行 | 0 |

宽窗被实际宿主工作区限制，不能按名义宽高判定通过。改版优先以相同实际尺寸和状态做前后对照；未运行物理窗口、多 DPI、读屏或物理输入，不以离屏渲染代替。
