# 隔离宿主的列宽保存崩溃

产品 6d5a6717 在独立 profile 完成 2 款通用合成游戏播种。Playnite 实际显示 GameSaveCenter 首页，日志记录 GetDashboard 提交 2 款游戏。首页随后被 Playnite 扩展崩溃窗口覆盖，见 [Windows-MCP 实机截图](visible-home.png)。[原始异常](playnite-crash.txt)为 0x80070020，调用栈指向列宽保存定时器。两款游戏不同名且无差异存档或媒体，第 1–3 项仍待验。

共享 DataGrid 控制器对文件共享冲突最多延后重试两次。配置继续不可写时保留当前列宽并写诊断。真实锁文件回归验证解锁后保存成功。首次四类合跑遇到 Dispatcher 线程冲突，原始 column-layout.trx 保留。按照仓库的 WPF 类隔离方式完整复跑 13 通过、0 失败、0 跳过。最终 SHA 一键入口、双 SDK CI 及可见宿主复验待完成。
