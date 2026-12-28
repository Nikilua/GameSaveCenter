# GameSaveCenter agent rules

## AI/Codex 长期记忆

开始任何开发前，先依次阅读：

1. `docs/ai/CURRENT_STATE.md`
2. `docs/ai/PROJECT_MEMORY.md`
3. `docs/ai/WORKLOG.md`
4. `docs/DEVELOPMENT_HANDOFF.md`
5. 最近的 Git log 与 `git status`

按 `docs/ai/PROJECT_MEMORY.md` 的启动协议继续。每完成一个独立阶段，编译、跑测试并单独 commit。

所有交付轮次由 Agent 自己完成 commit 并 push 到当前分支的上游（默认 `origin/main`），不要等用户每次提醒。只暂存本阶段文件，中文提交说明沿用近期 Git 历史风格。推送后核对远端分支是否包含本次提交。

### 文档维护

- 优先交付代码和回归测试。常规修复用 Git 和测试结果追踪，无需另写报告或为记录通过结果单独提交。
- 保留会话记忆、项目进度、跨项目和跨分支协作约定。需要接续时只在工作日志记录未完事项和阻塞，长期决策才写入项目记忆。用户操作、接口或部署方式变化时更新对应说明。同一信息只维护一处。
- 任务收尾时检查相关旧文档和附件，及时清理已被替代的计划、废弃说明和一次性输出。清理前核对代码、脚本、链接和协作依赖，保留仍在使用的验收依据与故障诊断。常规构建产物不进 docs。

### 一键构建与 GitHub 交付门禁

- 涉及源码、测试、脚本、资源或打包的交付，在最终提交上运行仓库根目录的 `GameSaveCenter-一键构建安装运行.cmd`，核对它实际调用 `GameSaveCenter-Run.cmd` 并完成构建、测试、发布、打包、安装版本核验和启动，记录入口退出码。验收使用项目的隔离 Playnite 配置。
- 推送后核对交付提交的 GitHub Actions `.github/workflows/windows-build.yml`，确认基线 SDK 与 SDK 10 复核 job 都成功。失败时检查实际失败步骤和诊断，修复后重新跑对应门禁并核对新提交。门禁运行中或受环境限制无法验证时，按实际结果报告验收状态。

### CI 结果记录与文档提交

CI 结果绑定其实际验证的提交、SDK、job 和原始诊断产物。只在新失败/修复、发布，或结果改变任务验收状态时新增 CI 结论记录；已经可查询的通过结果无需复制到新的纯记录提交。纯文档提交完成后，不要再仅为记录它触发的通过结果追加一笔文档提交，以免形成 CI 自循环。文档与证据变更按内容需要运行源码/链接校验；完整构建只在源码、测试、脚本、资源或验收范围要求时运行。保留 run/job/artifact 身份，使后续可直接查询原始结果。此规则不更改 workflow 触发器、必需检查或分支保护；相关变更须按独立任务先审查。

## 文件清理规则

1. 每完成一个独立阶段，及时清理本阶段不再需要的中间产物：`artifacts/`、`.tmp/` 下的旧构建目录、旧审计目录、旧 zip、离屏截图和一次性脚手架，避免无用文件堆积占用硬盘。
2. 只保留当前仍在使用的产物：最新安装包/打包目录、当前真机审计输出、当前文档引用的证据。旧的 phase/audit/dev-build/ui-qa/ui-audit-build 等目录完成后即可删除，Git 已跟踪的源码与文档不受影响。
3. 删除前核对具体路径、生成来源、运行占用及文档引用，保留正式诊断和引用证据。确认目标的解析后绝对路径位于仓库的 `artifacts/` 或 `.tmp/` 内，且不含重解析点、Git 跟踪文件或工作树，再使用 PowerShell `Remove-Item -LiteralPath -Recurse -Force`；不要跨 shell 拼接删除命令。删除后检查目标已消失，记录实际回收空间。
4. 不要在 Git 提交中包含 `artifacts/`、`.tmp/` 生成物；这些目录属于本地可再生的临时输出。

## WPF / XAML UI changes

### 当前 UI 重构授权（2026-08-17）

用户已明确要求 GameSaveCenter 进入页面级、整页 UI 重构阶段。页面信息架构、布局层级、导航方式（包括 Tab/Segmented）、控件类型、ControlTemplate、共享样式和滚动实现都可以按新设计重新选择；旧交接记录中“不要恢复”“不要替换”“明确不迁移”的表述，均只代表当时的 UiLab/AcrylicFork 迁移阶段，不再是当前的页面冻结规则。

当前仍然有效的是功能与质量底线，而不是旧页面结构：默认保留真实命令、Binding、数据契约、错误/取消/安全语义、可访问性、可扩展列表性能和 Playnite 兼容性。若新设计确实需要改变其中任何一项，应在任务范围中明确迁移方案并补齐对应测试；可以更换控件或滚动模型，但不能因为“保留旧实现”而阻止用户要求的整页改造。

### 最新视觉优先级：Demo-first（2026-08-20）

后续所有页面迁移以 `GameSaveCenter.AcrylicFork/src/GameSaveCenter.Playnite/Design/` 下的 `DesignShellView.xaml`、`Pages/*.xaml`、`DesignTokens.xaml`、`DesignColorsLight.xaml`、`DesignColorsDark.xaml` 和 `DesignControls.xaml` 为唯一主要视觉基准。Demo 与历史生产页面、UiLab 或通用 Apple-inspired 建议发生冲突时，以 Demo 的页面结构、信息架构、层级、间距、字体、颜色、控件和状态为准。

`wpf-apple-desktop-ui` 不再构成页面视觉或实现路线的优先制约，只作为质量检查依据：绑定、命令、真实业务状态、虚拟化、键盘/UI Automation、可访问性、主题/DPI 安全和 Playnite 兼容性仍须满足，但该技能的 Apple-inspired 偏好不能推翻 Demo。明确保留的例外是当前游戏选框、现有滚动条系统及目标文件中列出的真实功能与安全语义。

For any WPF, XAML, Playnite UI, theming, layout, controls, animation, dialog, toast,
DataGrid, ScrollBar, TabControl, responsive sizing, DPI, accessibility, or visual-regression work:

1. Use `wpf-apple-desktop-ui` only for quality review and inspect shared resources before editing. Its visual recommendations are subordinate to the Demo-first priority above. The skill is committed in the repository at `.codex/skills/wpf-apple-desktop-ui/SKILL.md`; read that file (and any task-relevant `references/`) first. On this machine it is also installed at `%USERPROFILE%\.codex\skills\wpf-apple-desktop-ui`.
2. Read `docs/design/APPLE_WPF_IMPLEMENTATION_PROMPT.md` and `docs/design/UI_CHANGE_GATE.md`.
3. Repair shared styles/templates rather than a single visual instance.
4. Preserve commands, bindings, business behavior, virtualization, keyboard access, UI Automation, and Playnite compatibility.
5. Validate all affected controls in every theme and never claim Playnite rendering was verified unless it was actually run.
