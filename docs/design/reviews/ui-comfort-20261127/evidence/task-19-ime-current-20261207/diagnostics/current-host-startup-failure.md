# Task19：5c7161 隔离宿主启动诊断

对照清单第 19 项，目标是核对历史搜索、命令目录与游戏选框中的 Microsoft Pinyin 候选 Enter/Esc 次序，并检查粘贴、清空、英文和显式搜索。本次只记录当前包宿主启动边界；搜狗候选操作仍按 Task19 摘要中的控制组记录。

- 产品包：`0.6.73+5c7161ece05a4bff0b9cebd32e1d1cc64608df4d`；七个扩展/Worker 文件从当前隔离包复制，并逐个与源 SHA 对齐。
- Playnite PID `23712`：仓库 helper 核验可执行文件与 `--userdatadir` 命令行后标记 `verified-isolated-process`。隔离 profile：`.tmp/comfort-task19-ime-5bf8aad5/profile`，ProfileId `406cfbee-4802-4ae8-9bb2-f5d6ceb928b5`；Worker 数据、请求/事件 pipe 均配置在该 profile。
- Playnite 日志先记 `Application started`；CEF 随即在 `mojo::public::cpp::platform_channel.cc:108` fatal，Win32 错误为 Access Denied（0x5）。进程随后退出，Windows-MCP Snapshot 只列桌面，没有活动 Playnite 窗口；未向搜索框发送键盘输入，也未尝试 Microsoft Pinyin。未观察到 Worker 主页或私有 pipe 响应。
- Windows 默认输入法覆盖仍为“中文(简体，中国) - 搜狗拼音输入法”。Microsoft Pinyin 的候选排序没有在本次启动失败中得到验证。

## 原始日志

CEF 原始日志完整内容如下，源/归档 SHA-256 相同：

```text
[23712:11940:1208/034514.759:FATAL:mojo\public\cpp\platform_channel.cc:108] Check failed: . : 拒绝访问。 (0x5)
```

- `cef.log` SHA-256：`C675AAEEA170CAF39000399CE18374C3984A20B2BCD1E10B6B3F0CEA8A228281`（125 B）。
- `playnite.log` SHA-256：`BF1D719CBDBEA064CD07A448F33C68F2BA93387AFD803380819E726ED2FC08AB`（66,045 B）。支持行记录启动参数、GPU 信息查询 Access Denied 和 Playnite 应用开始；CEF 完整失败行以上方原始日志为准。
- 两份完整原始日志仍保存在隔离 profile `profile/cef.log`、`profile/playnite.log`；本地摘要目录也有原始副本。当前已将易读诊断与哈希纳入版本控制证据。

本次宿主子场景为“待验及原因”。启动器身份检查通过不等于 Playnite 窗口/输入法行为验证。