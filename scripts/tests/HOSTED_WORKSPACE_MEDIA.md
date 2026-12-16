# 托管 Playnite 带数据媒体补验（可选）

在专用 GitHub-hosted Windows 审查任务中，复用现有同仓库 UI 蓝图 PR 的全新标记、隔离 Playnite 安装和确切产品 SHA。把 `-SeedMediaFixture` 附加在原有的 `scripts/real-host-audit.ps1 … -SeedSyntheticLibrary -SeedHistoryFixture` 调用之后即可。不要给标准构建、默认截图任务、一键构建或用户机器加此选项；不要复用旧 profile。

- 夹具仅创建三张合成 PNG。通过本次命名管道执行真实 Worker 的自定义来源导入和批量归类，逐张校对原件与归档 SHA-256。期望待归类 3→2、同名 B 1 条（截图数及字节与归档一致）、同名 A 0 条。私有 Worker 和安装身份、固定隔离路径、仅本地扫描、其他来源和云开关均须通过核对。没有手工填充媒体索引。
- `hosted-media-fixture.json` 记录真实 Worker IPC 的任务、归属、稳定媒体 ID、摘要、字节和哈希。在生产嵌入面板切换至“当前游戏媒体”和“待归类”，`workspaces-p2-embedded/workspace-captures.json` 和对应 PNG 记录同 ID、实际 UI 摘要及各行可见已解码缩略；可选步骤要求这两个路由各至少一张截图达到精确行集、摘要相符和至少一张可见有效缩略，并要求宿主正常退出。每个尺寸分别保留真实缩略数量与实际 DIP；尺寸不符的覆盖不冒充。按原流程，在失败时也保留审查目录。
- 导入和归类经私有 IPC，不是用户物理点击或生产按钮测试。宿主仅执行 WPF 导航并读取现存生产绑定，不改业务状态。以上不是云端上传、实机鼠标/键盘、跨系统 DPI、异常/离线状态或正式发布门禁。运行前不可把本注记作为测试结果。
