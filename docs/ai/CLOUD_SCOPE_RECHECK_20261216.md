# P0-C　传输归属与禁用复验（2026-12-16）

原始行为基线 `a84ac8d31e60f44f226e741aea8fc5926a96fb7b`（与 `b78eee24` 的 src/tests 无差异）。以下三份测试与产品源文件在 `dde1d410e82dc71d748bf723517ce460263367a4` 上重建后逐文件 SHA-256 与原始补丁一致。Linux x64 / SDK 8.0.423 / Ludusavi 0.31.0 / Rclone v1.60.1-DEV。仅使用临时 HOME、SQLite、空 Rclone 配置和临时目录作为假远端；未连接真实云、游戏库或 Playnite。这是 Worker 级结论，并非整机 UI 验收或 Windows CI。

## 行为验收与发现

- **等长媒体重扫已复现并修复。** 同一合成来源 32 KiB，改第 8193 个字节后保留文件时间，原实现只比首、中、尾三个 4 KiB 窗口，漏掉了第二份。仅加回归例验证的结果：期望 2 个，实际 1 个。修复后检查独占锁时返回 MEDIA_FILE_UNAVAILABLE、未多发复制；解除占用并改内容后本地和假远端均保留两份；第三次未改动不再复制。保留现有同长度归档损坏拒传测试。
- **混合收件箱。** 三份合成文件进入待归类；分别通过 ReassignAsync 归类给同名不同 ID 的 a（允许）和 b（禁止），第三份继续待归类。归类时无复制；随后 SyncAsync 只复制 a 一次；b 暂停，三份原件不变。另有清洗重名、旧目录、手动与排队中途禁用、IPC 和只读校验等回归。
- **真实工具链。** SaveCloudScopeTests.SelectedFilesOnlyAcrossCopyRetryVerifyAndRestore 在 Linux 启用执行。同名游戏 game-a / game-b，A 用独立匹配 Synthetic A，B 为 Synthetic B。Worker 实际向 Rclone 传入首次、增量、单项/后台重试的逐文件白名单，四次依次 2/3/3/3 条，只有 A 的映射、全量 ZIP 及增量 ZIP；未归属和未索引文件均未传。只读校验返回 RemoteVerified；暂存下载不含 B，设备摘要不含 B。恢复先预览目标，确认目标仍为空，再恢复到新隔离目录并逐项对齐源/目标和 SHA-256，含增量中未改的父文件。最后注入一次网络失败，已有本地历史保留，关闭 A 后重启重试服务，队列 Paused、旧重试移除、无新增调用、假远端全目录清单与哈希不变。
- **边界。** 未用真实网盘；完整 A1/B7 的宿主串联、Windows 盘符与大小写、共享写入冲突和跨进程竞态、可见 UI 仍需独立验收。该 Linux 用例未在 Windows 运行；不将其 Windows 跳过记为通过。

以下为原始真实 CLI 验收摘录：

```text
B before: b.dat=D28F46815377EACBCAD1D40187B720DC9FCFC4BC3B0E8F1FEE9EC861BB946ED9
Allow[0]: Synthetic A/mapping.yaml, Synthetic A/backup-20261216T023129Z.zip
Allow[1]: Synthetic A/mapping.yaml, Synthetic A/backup-20261216T023129Z.zip, Synthetic A/backup-20261216T023130Z-diff.zip
Allow[2]: Synthetic A/mapping.yaml, Synthetic A/backup-20261216T023129Z.zip, Synthetic A/backup-20261216T023130Z-diff.zip
Allow[3]: Synthetic A/mapping.yaml, Synthetic A/backup-20261216T023129Z.zip, Synthetic A/backup-20261216T023130Z-diff.zip
Remote after retries: B/b.dat=D28F46815377EACBCAD1D40187B720DC9FCFC4BC3B0E8F1FEE9EC861BB946ED9, Synthetic A/backup-20261216T023129Z.zip=981726A40E3467D3475CEBED2500851265A1F036B1BB5DFD765C21E6A24A0ADC, Synthetic A/backup-20261216T023130Z-diff.zip=FA4F5C0740CEA3E9FEEE84214E141B6DD9BDE482C3A42A21DECE2F0C489E6F9D, Synthetic A/mapping.yaml=0F94EF55F16F07A15D3B4732E228F2E547A5CA7080DFAEE3937EBC166B4774B9
A source and restored: a.dat=EBFA015966891A400BF353BDF8EF30444A71B1751E2808EF6C014DB34D168D85, unchanged.dat=6653D2A5864A258CDB5F08E194FF3747ED2378F7C1580DB47DD4C3FB74FED425
Disabled: 0 new calls; remote unchanged. B after: b.dat=D28F46815377EACBCAD1D40187B720DC9FCFC4BC3B0E8F1FEE9EC861BB946ED9
```

## 成本和适用范围

仅 Worker 的游戏专属或公共媒体来源扫描进入 ArchiveCandidateAsync。EnumerateCandidates 在一组来源内按路径去重；若同路径跨多个游戏或来源组仍可重复读取。新增验证只对已有签名、长度和时间相同且样本字段非空的候选生效：持只读共享流，整文件计算一次 SHA-256 后复核元数据，内容相同且已在索引才免去原有的 350 ms 等待。若内容不同或旧索引丢失，保留原稳定等待及重新哈希，不用等待前的旧值归档。UI 未新增文件读取，扫描不会因该改动主动遍历整个归档。读失败、长度或时间在核对中改变会按文件不可用处理；这不是对外部并发写入的原子快照保证。

临时测量使用一个独立游戏、一个合成来源、单个零填充文件，LocalOnly=true，IncludeUnassignedInbox=false。首次归档后预热一次，连续 10 次计时 SyncAsync 到返回，核对始终一份归档。Linux 临时目录热缓存，单位 ms，P50 取中间两项均值。8 KiB：1.306 → 1.073；32 MiB：2.220 → 30.949。大媒体从约 12 KiB 抽样变为顺序读全量，有明确 I/O 代价；不能外推到 Windows 实盘、网络盘或整库。不要以可能漏档的抽样替代完整校验。

## 复测与版本标识

仅在隔离目录设置进程级 GSC_SYNTHETIC_LUDUSAVI、GSC_SYNTHETIC_RCLONE、GSC_TEST_RCLONE 为相应工具绝对路径；另将 HOME、XDG_CONFIG_HOME、XDG_DATA_HOME、TMPDIR 与 RCLONE_CONFIG 指向隔离目录，使用本机 Git 作为 git.exe。原始 Release 定向测试 131 通过、0 失败、0 跳过。另取消 GSC_TEST_RCLONE，单独复验 MediaUploadScopeTests 替身 28/28，不与前者相加。按方法名和实际结果查看 TRX，不以退出码代替未执行项核对。

```sh
dotnet test tests/GameSaveCenter.Worker.Tests -c Release -p:EnableWindowsTargeting=true -m:1 --filter 'FullyQualifiedName~SaveCloudScope|FullyQualifiedName~Media|FullyQualifiedName~BackupCover|FullyQualifiedName~DashboardHealthPersistence|FullyQualifiedName~CloudTransferStateTests.BackupAndMedia|FullyQualifiedName~Rclone|FullyQualifiedName~CloudRetry' --logger 'trx;LogFileName=cloud-green.trx'
```

SHA-256（三个源文件及原始 TRX，原始运行产物不进 Git）：

```text
149e726b2db960f7c403022ecc5b4942456226e506fc23fc2a4cf75f6bee802e  src/GameSaveCenter.Worker/Services/MediaSyncService.cs
f0b7ba5403833603280c06d09f1dd37b4f633cf9475a8c072f23f778a8c1e00d  tests/GameSaveCenter.Worker.Tests/MediaUploadScopeTests.cs
b2025239440fd5f4018fad8c3531e29325ca3f8338c1f37dd291733940fce623  tests/GameSaveCenter.Worker.Tests/SaveCloudScopeTests.cs
5dd6730a7796abd2bcaca1273021a88fd98e33fd2d941db319d23cadae7b0ace  media-red.trx
f08afadfda0d1d2a33dfb9928afa014eccacaa37a86cfa1411f9b2ae5276e0b5  cloud-green.trx
2f814364add8dd631b8721a6caaf0f9202f793abbe12b34752e5df5803ad7daf  media-portable.trx
```

基于 `dde1d410` 恢复后的独立复验：真实工具链组 131/131、替身组 28/28，均无失败及跳过。
- 复测原始 TRX SHA-256（cloud-green）：`f42654e886a966ac7f41c7bf9d11dd32d193d36a7916b17b235bddfc4f7cdeda`。
- 复测原始 TRX SHA-256（media-portable）：`28cd4b318e92e2532eff4a434ee0a465f616dda0c51b629e88191ce8ef64876a`。
