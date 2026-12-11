# 隔离宿主的列宽保存崩溃

产品 6d5a6717 在独立 profile 完成 2 款通用合成游戏播种。Playnite 实际显示 GameSaveCenter 首页，日志记录 GetDashboard 提交 2 款游戏。首页随后被 Playnite 扩展崩溃窗口覆盖，见 [Windows-MCP 实机截图](visible-home.png)。[原始异常](playnite-crash.txt)为 0x80070020，调用栈指向列宽保存定时器。两款游戏不同名且无差异存档或媒体，第 1–3 项仍待验。

共享 DataGrid 控制器对文件共享冲突最多延后重试两次。配置继续不可写时保留当前列宽并写诊断。真实锁文件回归验证解锁后保存成功。首次四类合跑遇到 Dispatcher 线程冲突，原始 column-layout.trx 保留。按照仓库的 WPF 类隔离方式完整复跑 13 通过、0 失败、0 跳过。最终 SHA 一键入口、双 SDK CI 及可见宿主复验待完成。
## 同 SHA 根入口与可见复验

产品提交 `069b579133e02505f286e3bd8b8dd426aab86502` 已在 origin/main 核对。根目录一键入口调用 GameSaveCenter-Run.cmd 并实际退出 0。Release 构建、测试、Worker 发布、ZIP/PEXT 打包及隔离安装通过。两包各 45,849,241 B。安装 0.6.73，六程序集完整身份一致。根 TRX 共 2,185 项，2,127 通过、0 失败、58 跳过。见[退出码](entry-exit.txt)、[测试汇总](fixed-trx-totals.json)和[安装报告](fixed-install.txt)。

根入口启动进程 PID 5476。首次配置的推荐集成请求失败，关闭提示后可见空库，随后按隔离身份正常关闭。另建可见复验 profile，复制已安装的同 SHA 六程序集和同 SHA 合成游戏 Seeder，成功启动 PID 35756。深色约 1360×900 DIP 首页可见，页脚 Worker 正常，应用日志有两款游戏的 GetDashboard 提交。独立私有 `dashboard.get` 返回 Worker 健康、两款游戏与相同完整构建身份。见[修复后首页](fixed-home.png)、[私有响应](dashboard-response.json)和[播种清单](fixed-seeder.json)。

本次 Windows 定时关机提示遮挡后续操作。文件占用场景已有实际文件锁自动化，当前宿主只覆盖正常首页、私有管道和持续刷新。主动加锁的可见重放、浅色、窄窗、键盘、减少动效以及 Task1–3 双同名差异数据与后台新档提示仍待验。

[Windows run #48742938371](https://github.com/Nikilua/GameSaveCenter/actions/runs/48742938371) 的 [SDK 10 job](https://github.com/Nikilua/GameSaveCenter/actions/runs/48742938371/job/149839386273) 已 completed/success。[基线 job](https://github.com/Nikilua/GameSaveCenter/actions/runs/48742938371/job/149839386896) 最近一次确认仍运行，等待终态。

首次预检失败的 profile 已按路径、占用、跟踪与工作树核验后清除。逻辑删 14,150 B，C 盘余量变化 0 B，D 盘增加 16,384 B。保留首次诊断、最新包、当前宿主输出及根入口原始记录。见[清理记录](cleanup.json)。
