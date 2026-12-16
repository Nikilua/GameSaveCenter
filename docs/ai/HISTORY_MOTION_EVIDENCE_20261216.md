# P3 历史详情开关：WPF 逐帧取证

本工具不改生产动效、不改 R08 的判定。默认不生成图片，不延长标准测试。仅在原 `GSC_MOTION_EVIDENCE_PATH` 和新的 `GSC_HISTORY_MOTION_FRAME_DIRECTORY` 同时提供时，为 `SaveInspectorRapidCloseOpenContinuesFromTheCurrentVisualValue` 的**合成历史**生成有界 PNG：开始前、开/关各最多三张真实 `CompositionTarget.Rendering` 中间帧、正常收拢后的可见树（若收到绘制回调），以及关闭测试动效策略后的即时开关状态。

像素来自当前测试窗口的 `RenderTargetBitmap`，上限约 680×480；只保存当时的视觉树，不插值、不补造帧。PNG 在测试状态走完后统一编码。JSON 将 `before-toggle`、`animated-middle`、`closed-settled` 与 `reduced-state` 分开，列当时的透明度、Y 位移、是否有时钟，以及真正回调的 `RenderingMs`。普通盘点只读 CSV 即可。

**这是受控 Windows WPF 测试窗口，不是 Playnite 宿主录像或 Windows 桌面合成。** 原 R08 窗口自身近透明，图片只记录其已加载的生产页面视觉树。输入为路由按钮事件，不是物理输入。原测试把选择动效配置为 1 秒并通过测试提供器模拟减少动效，不改 OS 或用户配置。采集本身有渲染开销；不能把本报告用于测算产品动效时长、帧率或前台焦点。实际 Playnite 的开/关稳定态仍看现有宿主审计图，不与这些中间帧混算。

## 独立托管 Windows 步骤

沿用现有同仓、同分支、精确 SHA 及一次性 runner 守卫，使用仓库固定 SDK。下面只单跑一个测试；不要把两个采集变量设置给普通 Windows、一键入口或整套测试。以下例子在新的 PowerShell 步骤中执行：

```powershell
$ErrorActionPreference = 'Stop'
if (-not $IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or
    $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or
    $env:GITHUB_REPOSITORY -ne 'Nikilua/GameSaveCenter') { throw '只允许一次性托管 Windows。' }
$commit = (& git rev-parse --verify HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $commit -ne $env:GSC_UI_AUDIT_COMMIT) { throw '未核实精确 SHA。' }
$out = Join-Path $PWD 'artifacts/history-motion-wpf'
if (Test-Path -LiteralPath $out) { throw '采集根必须全新。' }
New-Item -ItemType Directory -Path $out | Out-Null
$env:GSC_BUILD_COMMIT = $commit
$env:GSC_MOTION_EVIDENCE_PATH = Join-Path $out 'clock.csv'
$env:GSC_HISTORY_MOTION_FRAME_DIRECTORY = Join-Path $out 'frames'
$case = 'GameSaveCenter.Playnite.Tests.R08MotionReverseBehaviorTests.SaveInspectorRapidCloseOpenContinuesFromTheCurrentVisualValue'
& dotnet test tests/GameSaveCenter.Playnite.Tests -c Release -m:1 --filter "FullyQualifiedName=$case" `
    --logger 'trx;LogFileName=history-motion.trx' --results-directory $out
if ($LASTEXITCODE -ne 0) { throw 'R08 动效回归未通过。' }
[xml]$trx = Get-Content -LiteralPath (Join-Path $out 'history-motion.trx') -Raw
$tests = @($trx.TestRun.Results.UnitTestResult)
if ($tests.Count -ne 1 -or $tests[0].testName -ne $case -or $tests[0].outcome -ne 'Passed') { throw '没有实际通过目标用例。' }
$reports = @(Get-ChildItem -LiteralPath $env:GSC_HISTORY_MOTION_FRAME_DIRECTORY -File -Filter '*.json')
if ($reports.Count -ne 1) { throw '缺少唯一逐帧报告。' }
$report = Get-Content -LiteralPath $reports[0].FullName -Raw | ConvertFrom-Json
if ($report.Commit -ne $commit -or $report.Source -ne 'ControlledWpfWindow-ProductionSaveCenterView-SyntheticHistory' -or
    $report.CaptureError) { throw '逐帧身份或渲染无效。' }
foreach ($phase in 'details-open', 'details-close') {
    $middle = @($report.Frames | Where-Object { $_.Phase -eq $phase -and $_.Kind -eq 'animated-middle' -and $_.Source -eq 'rendering' })
    if ($middle.Count -lt 2 -or @($middle.RenderingMs | Sort-Object -Unique).Count -lt 2) { throw "$phase 不足两张独立中间帧。" }
}
$reduced = @($report.Frames | Where-Object Kind -eq 'reduced-state')
if ($reduced.Count -ne 2 -or $reduced[0].Visibility -ne 'Visible' -or $reduced[1].Visibility -ne 'Collapsed' -or
    @($reduced | Where-Object { $_.OpacityAnimated -or $_.OffsetAnimated }).Count -ne 0) {
    throw '没有证明减少动效即时开/关且无时钟。'
}
foreach ($image in $report.Frames) {
    if ((Get-Item -LiteralPath (Join-Path $env:GSC_HISTORY_MOTION_FRAME_DIRECTORY $image.File)).Length -le 8) { throw 'PNG 缺失。' }
}
```

总是上传 `artifacts/history-motion-wpf/**`（含失败和部分帧）。少帧或不确定时保留证据但按实报告，不能通过延长原测试动画、捏造中间图或降低既有回归断言来换通过。
