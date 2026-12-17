# 第二轮 P0-A / P0-B：合成存档与真实归档

## 结论与边界

2026-12-16，Linux x64（UTC+08）。先于基线 `a84ac8d31e60f44f226e741aea8fc5926a96fb7b` 完成 22/22 定向回归，包含原 7 个规则 CLI 用例。合并既有存档详情修复后，`dde1d410e82dc71d748bf723517ce460263367a4` 的 Worker 源码及测试与该基线无差异。本候选只改变 Worker 测试 `ManagedSaveRuleTests.cs`（SHA-256 `866212f6d73d3b16b8c1db459631a88a1164ffb65595005ffb268f5b7c5fca8e`）；业务代码与原断言不变。新增 1 条真实 CLI 用例，故五组总计由 70 增至 71；未设置可信 CLI 的常规构建仍如实跳过集成用例。

- 仓库固定 SDK 8.0.423，Release，临时 HOME、XDG、SQLite 和本地假远端。Ludusavi 0.31.0 的 [官方发行](https://github.com/mtkennerly/ludusavi/releases/tag/v0.31.0) Linux tar.gz 摘要 `7322ff45d41eae7ae064a80d8c9ecccc5b8fb6fc090a603a66369cd4b054068d` 与发布元数据相符，解包文件与实际执行文件均为 `38098e1aec77d0976fc0644ce00a265392ab58ac00b949ddff437aa9b7606d43`。Rclone 1.60.1-DEV，仅本地目录及空配置。无日常 Playnite、真实游戏、用户配置和真实云端。
- 合并后复跑 14:07:09–14:08:33，**71/71，0 Failed，0 NotExecuted：规则 12（含 CLI 8）、侦测 8、Blueprint 3、存档云范围 22、媒体 26**，按 TRX 的 UnitTestResult 检查方法及 outcome，不凭退出码。基线和候选重叠，不相加。见[逐行结果](p0-save-results.csv)。
- 真实 IPC 请求处理函数 `NamedPipeServerService.DispatchClientRequestAsync` → 分派器 → SQLite/CLI → 历史读回。流程中的重建指重新创建 DI 容器及持久层，**不是实际管道传输、Worker 进程重启或 WPF 操作**。此前在相同 Worker 源码基线上，用独立 profile 和唯一管道名启动真实 Linux Worker（隔离 PID 9，`r2a3d114c70561`），存储初始化成功，但请求和事件管道均在创建 Unix socket 时遇 `SocketException (13): Permission denied`。停止本次子进程，退出码 0，未据此判定进程级重启或传输已通过。
- 下述“通过”只指列出的后端子场景。路径窗、实际点击、Windows 盘符与 ACL、UI→Worker→UI、真实命名管道与重启、Playnite 桌面截图均仍待隔离 Windows 宿主。此子场景未生成完整 A–E 宿主样本，未触发游戏进程，也不代表一键入口或 GitHub 门禁结果。

## 从忽略到旧版本恢复

用例 `IgnoredCandidateToDeferredBackupAndFreshRestoreKeepsTheOriginalScope` 以独立合成游戏 `game-one` 对应无匹配 C 的起点。只让侦测器扫描专用目录，不枚举系统 profile。

| 场景 | 已验证的实际结果 | 尚需验证 |
| --- | --- | --- |
| A1 | 目录与尾分隔符一起扫描，忽略后重扫两次，每次命中 1、新增 0、待确认 0。原有存储用例另测大小写与尾分隔符折叠 | Windows 不同大小写实目录及页面筛选 |
| A2 | 容器重建后仅忽略页含目标。原有会话用例改写 12 个合成文件，退出无任务无保护提醒；另一个游戏相同路径仍待确认 | 真实 Worker 重启、宿主提示 |
| A3 | 撤销后重扫仅一条。原有并发写与分页用例验证 16 个并发写入、偏移 100、后续发现不覆盖原决定 | UI 扫描与决定在途交错 |
| B1–B2 | 仅预览不提交，规则表为空、候选仍 Pending；再预览启用，重建后候选 Accepted 且独立规则读回 Ready，历史仍空。追加另一目录，两条 Ready、历史仍空。空目录另测 NoData | 启用/取消、暂不备份对话框及无版本说明 |
| B3 | 第二目录预览后仅改文件名而不改字节数，旧确认被拒，预览仍只含第一目录。重新确认后备份 ZIP 恰有两成员，各内容 SHA-256 匹配 | 可见的失败与重试操作 |
| B4 | 重建后同游戏历史读回唯一首版。原有用例还验证任务版本引用、日历和首页、无变化不造版本、实际一分钟定时与退出备份 | 宿主自动刷新与定位 |
| B5 | 停用第二目录后预览只有第一条。将两棵原样本目录移至旁存位置，在原映射路径**新建两棵隔离目标**，分别放入不同占位字节；按首版恢复，两文件与原样本相符，旁存样本、范围外文件和原包均未变。新锁定 PreRestore 的两个成员等于恢复前两份占位字节 | 筛选隐藏、显式定位及焦点 |
| B6 | 空目录/失效预览、临时规则目录写失败、旧规则不被冲掉，见原 CLI 用例。未使用假成功返回 | 快速切换 A/B、忙碌新增两版、可见失败提示 |

### 候选 TRX 的实际版本与 SHA-256

```text
Game=game-one; version=backup-20261216T060828Z.zip; locked=backup-20261216T060829Z.zip; archive=7EB9D26E21C6A80A61BE82005877D55F5AE67AE8DA9E8F381648AB386E21F962
Original = restored SHA-256: first.sav=8369C02EDEA1074BD2F0A92EE7A5FE67057A7756EBDEF7E11FC603B9E285DEC5, second.sav=9764650D95CA7856C6450DDF4C371D4E51CAC719A9307A41B2E81EF25313EE97; excluded.dat unchanged=513834C7D44B60F9A39368AB8676BD108B96ABEC8B83FBB57E2838A2AE5C5A6F
```

## 复测

在隔离 Linux 环境内仅为本次测试进程指定 `GSC_RULE_TEST_LUDUSAVI` 和 `GSC_SYNTHETIC_LUDUSAVI` 为已校验 CLI 路径，`GSC_SYNTHETIC_RCLONE`、`GSC_TEST_RCLONE` 为本地 Rclone，`RCLONE_CONFIG` 为空配置文件。先以固定 SDK 和 `-p:EnableWindowsTargeting=true` 恢复依赖。此环境并行 restore 曾无错误信息即退出 1，单节点 `-m:1` 从现有 NuGet 缓存成功。运行：

```sh
dotnet test tests/GameSaveCenter.Worker.Tests -m:1 --no-restore -p:EnableWindowsTargeting=true -p:UseSharedCompilation=false -c Release \
  --filter "FullyQualifiedName~ManagedSaveRule|FullyQualifiedName~SavePathDetection|FullyQualifiedName~Blueprint|FullyQualifiedName~MediaUploadScope|FullyQualifiedName~SaveCloudScope" \
  --results-directory "$PWD/artifacts/p0-save" --logger 'trx;LogFileName=full.trx'
```

原始诊断不入库。合并后运行的 `full.trx` SHA-256：`22a81036bd6e6aeb9ed944cf7f331944bd566bb32972abd6c31828afc68f5fc6`。此前基线试验的 `worker0.log` SHA-256：`fd10180d4e2e82c69044223ba42552e36e5502215e2b8bcf60eb0c0d97c01a22`（重复报道时不视作本次生成）。
