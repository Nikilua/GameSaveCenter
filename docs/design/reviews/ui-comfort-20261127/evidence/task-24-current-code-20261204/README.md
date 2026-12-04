# Task24 当前代码等待、取消回归

## 场景与结论

清单 Task24 要求历史查询和缩略图预览快速完成、慢等待、用户取消及结束后重试；等待期间可导航，返回后不残留旧状态。这个批次只补当前产品源码上的自动化回归，不操作真实 Playnite 窗口。快慢反馈、取消和旧作用域防护的自动化证据增加到当前提交，但带历史与画廊数据的可见宿主仍未验证，因此 Task24 保持“待验及原因”。

## 当前 SHA 的无跳过回归

测试源码 checkout SHA 为 bb03dec3899e9cf6b1208155cf15b7e3758e83e2，SDK 8.0.423，Release。结果程序集通过 GSC_BUILD_COMMIT / GSC_SOURCE_ROOT 绑定到当前 checkout，使用独立 .tmp 构建及测试输出。

- WPF 核心组：R11HistoryTimeNavigationBehaviorTests、ProgressRecapOrderBehaviorTests、LatestRequestCoordinatorTests，57/57 通过，0 失败、0 跳过；见 tests/Task24-core-57.trx 和 logs/core-console.log。
- Playnite IPC 客户端：WorkerIpcClientBehaviorTests，13/13 通过，0 失败、0 跳过；测试涵盖连接前/读取中取消、主机结束、模糊传输结果、请求重放、历史读取取消请求及断开事件退避。第一次普通沙箱运行的本地命名管道可用性探针为 false，因此切换到独立提升权限进程复跑该组；见 tests/Task24-client-pipe-13.trx 和 logs/client-pipe-console.log。
- Worker 取消注册表：IpcReadCancellationRegistryTests，3/3 通过，0 失败、0 跳过；覆盖仅筛选历史允许取消、取消先于注册及完成后释放同一 request id；见 tests/Task24-worker-cancellation-3.trx 和 logs/worker-cancellation-console.log。

三份互不重叠的通过结果合计 73/73，0 失败、0 跳过。初次宽筛选运行只作诊断留档：70 项中 59 通过、0 失败、11 个 NamedPipeFact 为 NotExecuted；这 11 项随后已全部由 IPC 客户端组实际执行并通过，初次结果不计入通过数。原始文件见 tests/Task24-initial-sandbox-70-with-11-skips.trx 与 logs/initial-sandbox-console.log。

## 产品门禁与实际宿主缺口

本批没有改源码、测试、资源或脚本，因此不重跑一键入口或为纯文档/证据提交触发 CI。被测生产实现来自产品 SHA 98b1327de2f8dfcbe8083a2a6756f3a4ef685a19；该 SHA 已由隔离根入口 run 20261204T032446044Z-944c6b3f 实际调用 GameSaveCenter-Run.cmd 并 exit 0，安装及六程序集身份一致。Windows workflow run #1730 的基线 SDK job 144726233428 与 SDK 10 job 144726232988 均成功：[workflow](https://github.com/Nikilua/GameSaveCenter/actions/runs/47239267777)、[基线 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/47239267777/job/144726233428)、[SDK 10](https://github.com/Nikilua/GameSaveCenter/actions/runs/47239267777/job/144726232988)。这些门禁属于产品 SHA 98，不声称它们验证了本次文档 SHA 的新产品代码。

当前 CUA 窗口列表没有返回 Playnite。自动化并不替代空/慢历史操作的可见证据；历史查询、缩略图等待取消、离页再入和重试的深浅主题/窄窗/键盘/减少动效真实宿主场景继续待验。具体既有空 profile 限制见 docs/ai/WORKLOG.md 的 Task24 根入口记录。

## 输出清理

四份 TRX 和四份对应控制台日志已从独立临时输出复制并逐文件 SHA-256 对照一致。原始测试构建目录随后按仓库清理规则复核并清理；只保留本 README 引用的正式证据副本。清理量与 C/D 盘余量变化记录在 docs/ai/WORKLOG.md 本批条目中。
