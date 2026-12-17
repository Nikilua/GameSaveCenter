# 恢复前保护快照：真实文件数与大小补验

## 已复现

正式宿主 Playnite 10.56 在 GitHub 托管 Windows 的独立合成配置中，以基线 `c94a1fbb49a855528af9b01c9dbb4fef83151425` 完成真实备份和恢复。[Windows 宿主运行](https://github.com/Nikilua/GameSaveCenter/actions/runs/49754475404)，[证据包](https://github.com/Nikilua/GameSaveCenter/actions/runs/49754475404/artifacts/16977224126)。其中 `backup-smoke-05-restored.png` 的保护快照已锁定，但文件数和大小显示 0、0 B；同次 smoke 已验证其 ZIP 包含唯一恢复前文件且 SHA-256 匹配。不是存档丢失。

生产 Worker 先执行保护备份，再重列版本并重新核实锁定。Ludusavi 的 `backups` 输出可证实版本身份、归属和锁定，但不返回文件数量及大小。原实现只将重列条目（计数默认 0）和空清单写入历史。常规备份已有从成功的备份操作 JSON 补写文件清单的做法。

## 本次修改

仍先确认唯一新增版本和旧版本、锁定状态；仅在新版已确认锁定后，从同一次真实 Ludusavi 操作的文件清单读取该版本的文件数、字节和清单。文件数量来自有效文件条目，大小是原始文件字节之和，不是 ZIP 的压缩后大小。没有文件条目时仍用空清单标记；不推断历史旧记录，不修改恢复、回滚、锁定或云端逻辑。

## SDK 8.0.423 / Ludusavi 0.31.0 的实际回归

云端 Linux，隔离 HOME/临时目录、真实 CLI 和 SQLite，不使用个人电脑、真实存档、真实 Playnite 或实际远端。执行文件 SHA-256 `38098e1aec77d0976fc0644ce00a265392ab58ac00b949ddff437aa9b7606d43`，对应官方 v0.31.0 Linux tar.gz `7322ff45d41eae7ae064a80d8c9ecccc5b8fb6fc090a603a66369cd4b054068d`。

| 路径 | 修复前 | 修复后 |
| --- | --- | --- |
| 普通规则，1 个实际文件 | 锁定 ZIP 成员真实且恢复字节正确，DB 文件计数 0，断言预期 1 | 历史 1 个 / 39 B，已锁定 `backup-20261216T093944Z.zip`，ZIP SHA-256 `9A14B70648275F05873D103931CF61A1DA50C7B28ED0A34E4D5B7DC3188FF763` |
| 托管规则，2 个实际文件（一个 0 B） | 锁定 ZIP 成员真实且恢复字节正确，DB 文件计数 0，断言预期 2 | 历史 2 个 / 39 B，已锁定 `backup-20261216T093942Z.zip`，ZIP SHA-256 `23603CF9CDE5E28E5B351516D9D960B9A40197942940E01506DFD5255217CFCD` |

两项均验证：旧包 SHA-256、范围外文件不变；用真实备份保护不同的当前字节；再次建立 Worker 服务并强制刷新历史后，原新版、受保护清单、文件数和总字节不丢。旧测试未改。相关定向回归：166 项：165 通过、1 失败、0 跳过。 唯一失败是未改的 `ConfirmationPreviewUsesReportedRedirectsAndKeepsUnsupportedCountsUnknown`，直接调用独立的预览构建器（不经过本次修改的恢复流程），把 `D:/target/…` 当绝对路径；Linux 的 `Path.IsPathFullyQualified` 不接受盘符，返回了未知新增数。既未改测试，也未计作通过；该项随新候选在 Windows 再验。

原始 TRX SHA-256：

- `red.trx`：`b4587d398765081c2342b540cfe0d0c7b6dbd7525e83605ca85499ff0c590cbc`
- `green.trx`：`1b40c613f10997f4e29d620b783ce5d68fa39341755d10a40707ceecb9c0de5a`
- `regression.trx`：`0d218db70e2e3d562345a1b172b4d5bce83f3d547605b7fab4a6d67ccd226b47`

基线宿主证据属于旧 SHA。新候选应重新跑 Windows 双 SDK、隔离一键入口和 hosted backup-smoke，确认新版恢复后截图反映新元数据。本轮不把 Linux Dispatcher 与服务重建算作 Windows Playnite 宿主或真实进程重新打开。

- 候选 `src/GameSaveCenter.Worker/Services/RestoreOrchestrator.cs` SHA-256：`b5ea932f0f9ec63bf667ad772ed07e6ac37fdfb21bb435668c255778de205bc5`
- 候选 `tests/GameSaveCenter.Worker.Tests/ManagedSaveRuleTests.cs` SHA-256：`16b1d31e9e60d1ae9f1618816fe03e45ac16e32c8c2f94cf4b0652ce4b25d165`
