# Task12 当前源码复核

清单第12项涵盖 Worker 读中断恢复、迟到响应隔离、硬重启对账及重复提交保护。测试 checkout 为 `081a4e26a7cc76641c8ca5ff01af10c9f43768e9`，与产品 `6d5a6717a59739e07652e5a071f01ecaacad2e75` 的 src、tests、scripts 一致。

- SDK 8.0.423 Release 复跑合计 25 通过、0 失败、0 跳过。Worker 的账本、后台会话与真实硬重启共 8 项，Playnite 的 IPC 与会话通知共 17 项。两次成功命令退出 0，输出和 TEMP 隔离。见 [Worker TRX](worker-current-checkout-081a4e26.trx)、[Playnite TRX](playnite-native-retry.trx)和[运行日志](playnite-native-retry.log)。
- 首次还原未生成 TRX。直接运行旧程序集触发源码身份保护，本地命名管道能力探测也产生跳过。首次本机 Playnite 调用在自动审批超时后未生成 TRX。原始诊断见[还原](attempt1-restore.txt)、[身份保护](worker-product-binary-mismatch.trx)、[管道受限](playnite-product-binary-restricted-context.trx)和[首次本机尝试](native-playnite-attempt.txt)。随后用已有离线还原资产重建，并在本机运行完整定向组。
- 历史带数据 Playnite 覆盖 A→B→A 和 Worker 中断后同页重读。当前产品的可见重复备份、恢复提交和 UI Automation 仍待验，当前宿主内容区黑帧。Task12 自动化子场景为“已实施并验证”，整项为“待验及原因”。
- 沿用产品 SHA 的根入口 exit 0（调用 GameSaveCenter-Run.cmd）、安装 0.6.73 和六程序集身份。根 TRX 为 2,114 通过、0 失败、70 跳过。[CI #1908](https://github.com/Nikilua/GameSaveCenter/actions/runs/48717869664) 的[基线](https://github.com/Nikilua/GameSaveCenter/actions/runs/48717869664/job/149756760071)与 [SDK 10](https://github.com/Nikilua/GameSaveCenter/actions/runs/48717869664/job/149756759865)均 completed/success。
- 继续前 C/D 余量为 5,072,232,448 / 19,785,723,904 B，归档后为 5,069,631,488 / 19,756,240,896 B。逻辑删除量 0 B。保留被诊断和 TRX 引用的输出、最新安装包与宿主 profile。
