# 第四阶段 · IPC 联动复核（2026-12-15）

云端 Linux，隔离合成目录、临时 SQLite，SDK 8.0.423，Ludusavi 0.31.0，Rclone 1.60.1-DEV 本地目录。基线 3c59ddc93108c7ff7d8f14db84164da186ad34d6；两次独立修复为 fa14d2f、f1e47af。通过 NamedPipeServerService.DispatchClientRequestAsync → IpcRequestDispatcher 走真实请求编解码、写请求防重放、业务服务与读取端；重启指销毁并重建 Worker DI 容器及 SQLite 存储，并非 Windows 进程重启或 Playnite UI。未运行真实游戏/进程探测、生产配置、安装、云端或主机窗口。

| 操作组、入口与写入 | 实际消费者、重启结果、失败回显 | 证据和结论 |
| --- | --- | --- |
| UpdateGamePolicy / SavePolicyTemplate / ApplyPolicyTemplateBatch → 游戏独立策略和模板 | 会话中将 A 改为停用，启动协调器首轮轮询读取新策略，退出 0 个预期任务；重建服务后 A=停用/71 分、同名 B=启用/43 分。重复 A 去重，缺失 ID 按条失败，101 个目标拒绝 | **已验证正常**：TemplateAppliedDuringSessionUpdatesNextPollAndExitWithoutChangingException。实际分钟级运行中定时备份不由此例证明 |
| IgnoreMediaBatch / RestoreIgnoredMediaBatch / ApplyMediaClassification / UndoMediaClassification / ReassignMediaBatch → media、分类流水、归档副本、封面 | 本地重扫未复活忽略项；恢复并归类到 A，设封面，重启撤销，转 B 后再重启。A=0、B=1；A 封面 Reclassified 且路径为空；待上传查询只剩 B；原件、归档副本字节相同 | **已验证正常**：IgnoredMediaStaysIgnoredAcrossRescanThenFollowsTheFinalOwnerAndCover。待上传媒体记录不等同于保证所有历史云端队列已删除 |
| PreviewPathRemap / PathRemap → 8 类路径、候选键、两项 Worker 设置、审计 | 已复现预览 LIMIT 500 漏掉第 501 条缺失目标而全量写、设置落盘失败后 DB 已提交、仅设置未确认缺失目标、相对路径提前绝对化、未决隔离迁移孤立。修复后全部路径计数，缺失优先限示 500 项；可选指纹绑定确认，写锁内复算，设置发布失败回滚；安全模式、冲突规则/草稿、未决隔离明确拒绝；重启后历史和新根相符，实际 ZIP 可提取，无哈希按 Warning 返回 | **已复现并修复**：remap-red.log、quarantine-red.log、remap-green.trx 48/48。SQLite 与设置文件间断电非原子；旧客户端无指纹仍需显式确认。RebuildRepository 和 MetadataRestore/Rollback 另有 RepositoryRebuildServiceTests、MetadataBackupServiceTests 实文件/坏包/确认/回滚回归。cbca0b9 增补 MetadataRestoreAndRollbackReopenTheCorrespondingCandidateAndHistory：恢复旧包再回滚，重建服务后目录、Rejected 候选、同游戏历史路径两次均对应正确，外部归档字节不变 |
| PreviewRetentionSimulation / ApplyRetentionSimulation / RecoverRetentionQuarantine → 归档、索引、隔离账本 | 重启后旧预览 RETENTION_PREVIEW_STALE；重新预览并确认后 A 归档、日历、历史、精确引用同步消失，B 同 ID 锁定版本仍可用；模拟中断的 Moved 条目未确认不写，确认恢复 SHA-256 匹配，状态 RecoveryRequired 提示复核索引 | **已验证正常**：RetentionRechecksExpiryThenAlignsCalendarHistoryAndExactReferences、QuarantineRecoveryRequiresExplicitConsentAndRestoresOriginalBytesOnly；测试中对比恢复哈希，不表示生产账本已做哈希鉴别 |
| SaveDeviceConflictDecision / SyncDeviceStates → 设备与版本对；StageRemoteBackup / RestoreRemoteBackup / UndoRestore → 暂存和保护链 | 本地 Rclone 读写合成设备摘要；重启后同一对记住 KeepBoth，远端版本变化时清空现行选择并留 PreviousDecision，决策本身不写存档。阶段一已实跑暂存、按版本恢复；RestoreOrchestratorTests 用受控客户端验证写入失败自动回滚与撤销 | **已验证正常**：DeviceDecisionSurvivesRestartButNotAChangedVersionPair；额外真实 CLI 从暂存恢复成功，但默认增量模式撤销时可能无法建立新保护快照（ipc.log），按安全约定中止。直接覆盖增量保留数为零会清除旧未锁定增量，已否决该方案（mixed-before.sha256 与 mixed-after.sha256）。后续修复见下列追加证据；真实网盘和可见取消流程仍另验 |
| RelocateGameTool / SaveProcessMapping / DeleteProcessMapping / ResolveWorklistReferences → 工具版本、进程绑定、稳定 ID 查询 | 重启工具入口与工作目录更新，移除文件后不可用，不落到同名 B；已复现进程名大小写不同重复绑定，旧目标消失时错误命中同名游戏。改成不区分大小写的事务替换/删除，刷新映射缓存，目标消失显示需重新绑定并阻断自动回退。删除 A 后精确引用 NotFound，B 仍 Indexed | **已复现并修复**：mapping-red.log、mapping-green.trx 62/62。进程匹配测试调用从生产扫描抽出的相同合并函数，不枚举或启动用户进程。通知存取由 NotificationRecordPersistenceTests 覆盖；可见通知点击和键盘导航仍待 Windows 主机验收 |

联动定向回归：linkage.trx 221 通过 / 0 失败 / 0 跳过，含真实 CLI 临时目录验证。不同定向组有重叠，数字不可累加。

## 真实 CLI 恢复、撤销和连续备份复核（追加）

- 原始策略：撤销恢复回到基础全量字节时，Ludusavi 未产生新的具名差异快照，Worker 安全中止，返回 RESTORE_PRERESTORE_FAILED（ipc.log）。强行把差异保留数降为 0 会清掉未锁定的历史差异包（unsafe-override-red.log、mixed-before.sha256 与 mixed-after.sha256），未采用。
- 独立合成 CLI 重现同秒同名归档字节被覆盖（same-second-before.sha256 与 same-second-after.sha256）。真实 BackupGame 快速连续调用两组均失败：全量第二次仍只有 1 条，差异连续第三次仍只有 2 条（rapid-red.log）。普通备份在游戏锁内等候已索引同秒槽位释放，保留策略数字不变。不保证绕过 Worker 并发写入或未索引孤儿文件。
- 候选包含 d79b79c、778370d 的 Worker / Contracts 变更，加暂存和连续备份回归。复跑 231/231（linkage-final.trx，部分测试与前文重叠）。真实 IPC 拒绝未确认恢复后当前文件不变；确认恢复后，provider 清单和 SQLite 均能找到新锁定版本；重建 Worker 后立即撤销，当前字节、范围外文件不变，旧全量、锁定差异、未锁定差异与新保护快照的版本 ID、锁状态和 SHA-256 均保留。普通连续备份分别验证全量模式与差异模式中三次不同内容均可独立索引且前序字节不被覆盖。

## 插件设置回写（追加）

- 代码确认：GameSaveCenterPlugin 的快捷备份、快捷媒体同步等再次调用 ApplySettingsCoreAsync，发送 Settings.ToWorkerSettings()。旧 RunPathRemapAsync 只更新文本。模拟插件原设置通过 IPC 在成功迁移后再发 UpdateSettings，重启读取到旧目录，新库索引仍在新目录（plugin-remap-red.log）。
- 改为 Worker 成功返回实际变化的旧/新目录，插件仅在当前值仍指向旧值时合并并保存；同时刷新维护页立即打开目录所用有效设置。期间用户单独改动的值不被覆盖；插件持久化失败保留新内存值并提示重启前核对。IPC + 共用合并逻辑联测 29/29（plugin-remap-green.trx），包括故障注入；未在 Windows Playnite 宿主实点快捷备份、验证设置落盘或重启。

### 最终追加的实际文件回归

- 暂存恢复 → 拒绝确认时不写 → 确认恢复并回读新版本锁定 → 重建服务 → 立即撤销。真实 Ludusavi 本地远端往返；旧全量、锁定差异和未锁定差异的版本 ID、锁定状态和 SHA-256 均保留。使用动态保留下限，不采用会删除未锁定差异的零值覆盖。
- 普通备份保护同秒已知版本；真实 CLI 复现锁定差异存在时报告变化却不产生新版本。仅确认到新版本之后才写历史摘要及上传。重复无变化不改上一版的历史数据，暂存中断留下的未索引旧档也不能被冒认成新版本。
- 由服务分派执行的移根用例验证插件反向同步：成功后只更新实际改动且未被新覆盖的根目录，随后再发资源设置并重建服务，迁移不会被快捷操作旧设置回滚。
- 未验证 Windows 联接点、可见确认和入口；插件内锁不覆盖用户另开的 Ludusavi 进程。保护快照不能确认或历史无法对齐时拒绝写入目标。撤销不会擅自删除恢复过程中才创建的文件。
