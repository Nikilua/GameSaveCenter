# 937501b 历史样板 Windows 门禁收口

生产 SHA：`937501bac9cb087aab9c6161cfded6c97474936b`。PR 构建检出合并测试 ref `d435a5e`，与生产候选比较无文件差异；不是 main 分支发布。SDK10 仅在隔离工作树采用临时 SDK 版本配置。

| 实际门禁 | 结果 | 原工件 |
|---|---|---|
| [仓库根中文一键](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/job/157454784013) | exit 0，独立安装/版本/Playnite 启动，另一次同包隔离 Worker 运行 | [delivery](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17524980786)、[Worker](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17524636249) |
| [Windows SDK8 基线](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291870/job/157454782507) | 编测、离屏、静态、打包和上传全部成功；编测及打包内各执行完整测试 | [诊断](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291870/artifacts/17528120315)、[标准包](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291870/artifacts/17526967956) |
| [Windows SDK10](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291870/job/157454782900) | 成功，完整测试 | [诊断](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291870/artifacts/17524960954) |

根入口、基线两次完整测试、SDK10 的原 TRX 独立检查均为 2439 总数、2358 通过、0 失败、81 按已有条件跳过，175 隔离 WPF STA 类。R11 各次均 42/42，先前 620 深色普通/高对比及 fractional offset 三例通过；美术开关 2/2，旧状态样式实际通过。根包 ZIP/PEXT 均 46,233,446 字节、SHA256 `37631ec8b6936eccd6fe6ad3dee4b42603c14a4ee28c1b66fb25084b10e7f12c`；安装 6 程序集版本0.6.73+937。第二独立 profile 证实相同包 Worker 运行。

此项收口的是上述 V1 候选功能门禁，不能替代后续每批实景和最终 main 的同提交根入口/双 SDK。系统高对比独立探测仍为未满足 runner 初始条件，实体 DPI 和物理输入未证；受控 WPF 高对比另列。
