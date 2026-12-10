# Task1–3 当前 SHA 可见宿主与 Worker 管道复核

日期：2026-12-10。对照清单[第1–3项](../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)。本记录只维护本次隔离宿主证据；产品构建、完整 TRX、安装与 CI 身份继续复用 Task18 README 的 SHA 545 记录。

## 本次结果

当前隔离 Playnite profile `.tmp/comfort-task1-3-current-a45723b7-20261210/profile` 已由我完成首次配置并自行关闭启动后的 GameSaveCenter 设置窗口；随后在普通用户会话中可见 GameSaveCenter 首页。窗口底部显示 Worker 正常。该宿主截图是仓库 `real-host-audit.ps1` 在真实 Playnite 嵌入页面取得的，原始截图为 1970×1347 像素、DPI 1.5；本文件保留[首页图](host/dashboard-overview.png)，SHA-256：`20857FC3831A93915EE7C44BFA61617BAF864D1068BAACE7D1B0550C1239A68B`。它显示“先完成环境准备”和空的最近任务，不能证明已有存档或通知。

通过当前 profile 的私有管道 `GameSaveCenter.Worker.Isolated.Task1to3.a457.d20b2a1c5446411ea7c8c2b84520210a` 发出只读 `dashboard.get`，响应 `Success=true`、`workerHealthy=true`，Worker 版本 `0.6.73.0`、构建身份 `0.6.73+a45723b718400e371a629509a7b1421d6f8b2538`、`managedGames=2`、`matchedGames=0`、`unknownGames=2`。管道由当前 Playnite profile 使用的 Worker 响应；这不是 UIA 读屏证据。受限字段摘要见[Worker dashboard](host/worker-dashboard.json)，播种清单见[profile manifest](host/synthetic-library-manifest.json)。

隔离 Worker DB 只读检查为 `integrity_check=ok`，有 2 条游戏记录、0 个备份版本、0 条媒体、0 条通知和 0 项任务。Playnite 侧播种清单的 ID 为 `gsc-ui-audit-r23-04-0001/0002`、名称为 `GSC Audit Synthetic 001/002`；Worker DB 对应记录使用另一组 GUID，名称也不是同名。仓库 `scripts/seed-comfort-a2c-host.py` 是依赖固定 A2C 游戏 ID、既有差异备份和媒体行的后处理脚本；当前 Worker DB 不具备这些前置条件，因此没有运行该脚本，也没有手工补写数据库伪造操作结果。

**只读隔离路径复核（2026-12-10）。** Worker `audit_log` 中的设置更新记录表明，此 profile 的备份目标仍为用户默认 Documents 位置，不在仓库 `.tmp` 内。检查时备份版本、媒体和任务仍均为 0；没有调用备份、恢复或导出命令。该 profile 只保留为首页/Worker 健康基线，不能用于后续数据操作。若继续清单1–3，须新建独立 profile，并在 Worker 首次启动前将备份目标设为该 profile 专属 `.tmp` 目录，再验证设置与私有 pipe；本次摘要见[备份目标隔离检查](host/backup-target-safety.json)。没有检查或改动用户 Documents 目录。

## 场景、已有覆盖与缺口

| 编号 | 本文件场景与已有覆盖 | 当前缺口 | 状态 |
| --- | --- | --- | --- |
| 1 | 两款同名合成游戏、双目录差异、3 张截图和 1 个离线媒体。历史 `a3c3f4cf` 实际宿主有合成游戏、媒体及路径证据；本次只证明当前 SHA 下可见首页、2 个普通合成游戏与 Worker 健康。 | 当前 profile 不是所需夹具：Playnite/Worker ID 不匹配、游戏不同名、没有目录差异、备份或媒体。 | **待验及原因** |
| 2 | 键盘交换 A/B、通知已读只影响当前游戏，以及排序第三张截图并导出。历史宿主的比较结果为 0 新增/2 修改/0 删除/+28 B，PNG 956×295、21,327 B、SHA-256 `612F8CF736D5BB892830B13490C6240A35759E54593A07E6D2AE57AD2D604F6E`。 | 当前没有差异备份、媒体或通知；本次未执行 A/B、已读范围、键盘排序或 PNG 导出。 | **待验及原因** |
| 3 | 历史页打开时后台收到 GameStopped 新版本提示，并保持旧版本选择、页面计数更新且同名游戏不串页。既有 R11 `41/41` 与 Task28 事件行为组 `44/44` 覆盖相应源码路径；根入口中的空闲心跳 `NotExecuted` 不算通过。 | 当前宿主无历史版本、没有配置可触发的保存路径，也未发生 GameStopped 备份；没有后台提示、旧选择保护或同名隔离的当前宿主结果。 | **待验及原因** |

当前“可见 GameSaveCenter 首页 + Worker 私有管道身份/健康”基线子场景：**已实施并验证**。这不升格 1–3 总项。旧 SHA 的数据操作仍为有用历史覆盖，但产品源/事件传输有后续变化，不能代替本 SHA 的实际操作。

## 构建、运行、门禁与清理边界

本次 ad-hoc `real-host-audit.ps1` 以 `-SkipInstallTests` 运行，脚本 exit 0，构建并安装了隔离扩展/Worker，随后进入 Playnite；它不是根目录产品交付门禁，跳过测试不计作测试通过。它使用产品代码未变的文档提交 `a45723b718400e371a629509a7b1421d6f8b2538`。产品 SHA `545180e884abe4b1957bd75fb8f1e56b7123f2a7` 的完整一键入口 exit 0、TRX 2,184（2,114 通过、0 失败、70 NotExecuted）、ZIP/PEXT、版本与六程序集身份，以及 Windows run [#1869](https://github.com/Nikilua/GameSaveCenter/actions/runs/48393524544) 两个成功 job，唯一记录仍见[Task18 README](../task18-calendar-isolated-host-870ee-20261206/README.md)。本批没有源码、测试、资源、脚本或打包变化，因此不重跑完整入口或 CI。

当前 Playnite profile、运行环境和本批正式诊断仍在使用，均保留；没有删除文件。ad-hoc 输出位于 `artifacts/ui-host-audit-task123-a45723b7-20261210-retry2`，首次配置失败诊断位于 `artifacts/ui-host-audit-task123-a45723b7-20261210-retry1`。Task13 冻结验收仍留在最后。
