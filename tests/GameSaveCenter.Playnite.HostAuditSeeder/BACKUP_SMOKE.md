# 正式宿主：新备份进入历史并安全恢复

这是测试扩展，不随正式包发货。本场景只在 Nikilua/GameSaveCenter 仓库的一次性 GitHub 托管 Windows 上运行，**禁止使用个人电脑、日常配置、真实存档或远端**。它不运行历史显示的 A1/B7 插数脚本，不向 SQLite 添历史记录，不代替正式的 SDK 测试、一键入口、全量视觉验收或物理键盘测试。

## 运行

1. 在既有 PR 分支的 GitHub runner 检出精确 head SHA，以仓库 SDK 生成扩展包（例如 `pwsh -NoProfile -File scripts/package.ps1 -Configuration Release -SkipPackageArchives`）。若同 SHA 的扩展目录已由当前 job 生成可直接复用。不要复用版本号一样但提交不同的包。
2. 准备官方 Playnite 10.56 的 `10.56.7z` 与 Ludusavi 0.31.0 的 `ludusavi-v0.31.0-win64.zip`。脚本用与现有宿主/功能门禁相同的固定 SHA-256 复核两份压缩包，不会下载工具。
3. 执行：

```powershell
pwsh -NoProfile -File scripts/tests/Test-HostedBackupHistoryRestore.ps1 `
  -PlayniteArchive <Playnite-10.56.7z> `
  -LudusaviArchive <ludusavi-v0.31.0-win64.zip> `
  -PackageDirectory artifacts/GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec
```

总是上传 `artifacts/backup-smoke-*/**`（包括失败）。只认同次 `runner.json` 的 Result=passed、Shutdown=graceful 以及测试扩展 `backup-smoke.json` 的 Status=passed。对照 run、profile、PID、私有管道、插件实际哈希和产品 SHA。不存在证盖、没有结束或失配均不通过。

## 证据与界限

- 初始化仓库 .tmp 的新标记 profile；验证 Playnite 的实际 ConfigurationPath 和独立数据库路径。遇到已有 Playnite/Worker 拒绝启动，不终止非本次进程。手工确认自动动作仅在已验证运行和精确目标上发生。关闭仅由同进程身份、同命令行路径确认的隔离宿主发起。
- Ludusavi 使用便携配置，不查真实清单、没有 root、重定向或凭据。用两个不同 GUID 的合成游戏和两个各含一项的已知路径；媒体、云端、镜像、进程侦测和更新关闭。B 的内容和历史均不变。
- 由 Playnite 自己的侧栏 View 打开正式界面。探针在 Playnite 内调用真正按钮的 WPF Invoke 接口；备份后不手动刷新，核对真实历史 DataGrid 的可见行、游戏 GUID、版本 ID 和 ZIP 内容。离开工作区、切至 B 验零历史，再回 A 确认同一行，**不是重新启动 Playnite 或 Worker**。
- 恢复前将原合成存档目录旁存，创建新的精确目标并写入不同字节。只在实际安全恢复对话框列出唯一正确目录、同一游戏和选中版本时确认。核对恢复文件 SHA-256、未触碰旁存原件、目标外文件与原 ZIP 不变，新锁定 PreRestore 的成员匹配恢复前目标字节。
- 预计有六张从**真实 Playnite 的 WPF 视觉树**导出的图。它们不证明 Windows 物理输入、前台焦点或屏幕合成。等待和失败按真实状态记录。开发时只在 Linux 完成 Windows 目标编译，以及便携 Ludusavi 的匹配、ZIP 成员和只读恢复预览前置验证；本文件不是已通过 Windows 宿主的证据。
