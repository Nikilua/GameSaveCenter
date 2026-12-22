[CmdletBinding()]
param(
    [ValidateSet('cover-only', 'full')][Parameter(Mandatory = $true)][string]$Mode,
    [ValidateSet('Dark', 'Light')][Parameter(Mandatory = $true)][string]$Theme
)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or
    $env:GITHUB_REPOSITORY -cne 'Nikilua/GameSaveCenter' -or $env:GITHUB_EVENT_NAME -cne 'pull_request' -or
    $env:GITHUB_HEAD_REF -cne 'dot/ui-blueprint-20261215' -or $env:GITHUB_BASE_REF -cne 'main' -or
    $env:GSC_BLUEPRINT_STAGE -cne 'after-wide') {
    throw '历史图片只能在已授权 PR 的一次性宽屏 Playnite runner 中取证。'
}

$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$commit = (& git -C $root rev-parse HEAD | Select-Object -First 1).Trim()
if ($commit -cnotmatch '^[0-9a-f]{40}$' -or $commit -cne $env:GSC_BLUEPRINT_EXPECTED_SHA) {
    throw '不是已授权 PR 的精确检出。'
}
. (Join-Path $root 'scripts/PlayniteHostIsolation.ps1')
$evidenceRoot = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path (Join-Path $root 'artifacts/ui-qa/blueprint-history-art') -ScopeRootName 'artifacts'
New-Item -ItemType Directory -Path $evidenceRoot -Force | Out-Null
# The audit helper requires a nonexistent output and creates it itself.
$evidence = Get-GscHostAuditOutputPath -RepositoryRoot $root -Output (Join-Path $evidenceRoot $Mode)
$startupFailure = Join-Path $evidenceRoot "$Mode-startup-failure-$([Guid]::NewGuid().ToString('N')).json"
$proof = [ordered]@{
    Commit = $commit; Mode = $Mode; Theme = $Theme
    Status = 'not-verified'; Scope = '100% DPI; private Playnite library; in-app rendering, not desktop or OS input'
    ProfileId = $null; Checks = @(); Diagnostic = $null
}
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldInput = $env:GSC_UI_AUDIT_REAL_PICKER_POINTER
try {
    Assert-GscNoActivePlayniteProcesses -Processes @(Get-GscPlayniteConflictingProcesses)
    $prefix = Join-Path $root ".tmp/blueprint-v1-art-$Mode-$([Guid]::NewGuid().ToString('N'))"
    $temp = "$prefix-temp"
    $marker = Initialize-GscIsolatedPlayniteProfile -RepositoryRoot $root -UserDataDir "$prefix-profile" -CreatedBy 'blueprint-host-ci'
    if (-not $marker.Created) { throw '验收配置必须是本次创建。' }
    $proof.ProfileId = $marker.ProfileId
    New-Item -ItemType Directory -Path $temp | Out-Null
    $env:TEMP = $temp
    $env:TMP = $temp
    Remove-Item Env:GSC_UI_AUDIT_REAL_PICKER_POINTER -ErrorAction SilentlyContinue
    $isolatedHostConfig = @{
        FirstTimeWizardComplete = $true
        DatabasePath = Join-Path $marker.Path 'library'
        AutoBackupEnabled = $false
    }
    # The pinned host's known administrator startup modal obscures the fixture.
    # Only the freshly created private profile uses this preference, never the OS or other profiles.
    if (-not $IsWindows -or $env:GSC_UI_AUDIT_COMMIT -cne $commit) {
        throw '管理员提示偏好只适用于通过身份核验的一次性托管 Windows 隔离配置。'
    }
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    try {
        $principal = [Security.Principal.WindowsPrincipal]::new($identity)
        if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
            $isolatedHostConfig['ShowElevatedRightsWarning'] = $false
        }
    } finally { $identity.Dispose() }
    $isolatedHostConfig | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $marker.Path 'config.json') -Encoding utf8NoBOM
    $pluginConfig = Join-Path $marker.Path 'ExtensionsData/66e9f2d7-67bb-43ef-b62a-b8e60734fcec'
    New-Item -ItemType Directory -Path $pluginConfig | Out-Null
    @{
        ThemeMode = if ($Theme -ceq 'Light') { 1 } else { 2 }
        EnableUiAnimations = $true
        WorkerExecutable = ''
    } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $pluginConfig 'config.json') -Encoding utf8NoBOM

    $audit = @{
        Configuration = 'Release'; Output = $evidence; UserDataDir = $marker.Path
        PlayniteExecutable = $env:GSC_BLUEPRINT_HOST_EXE; TestTempRoot = $temp
        SeedSyntheticLibrary = $true; SyntheticLibraryCount = 64
        SeedHistoryFixture = $true; HistoryVisualArtMode = $Mode; SkipInstallTests = $true
    }
    & (Join-Path $root 'scripts/real-host-audit.ps1') @audit
    if ($LASTEXITCODE -ne 0) { throw "真实历史图片运行未通过（退出码 $LASTEXITCODE）。" }

    function Read-Evidence($path) { Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json }
    $summary = Read-Evidence (Join-Path $evidence 'summary.json')
    $appearance = Read-Evidence (Join-Path $evidence 'metadata.json')
    $fixture = Read-Evidence (Join-Path $evidence 'history-fixture.json')
    $sdk = Read-Evidence (Join-Path $evidence 'synthetic-library-manifest.json')
    $runner = Read-Evidence (Join-Path $evidence 'runner-metadata.json')
    $full = $Mode -ceq 'full'
    if (-not $summary.EmbeddedDashboardCaptured -or $summary.EmbeddedDashboardOrigin -cne 'EmbeddedPlaynite' -or
        $summary.CommitSha -cne $commit -or $appearance.CaptureOrigin -cne 'EmbeddedPlaynite' -or
        $appearance.CommitSha -cne $commit -or $appearance.ThemeMode -cne $Theme -or
        $appearance.AnimationsEnabled -ne $true -or $appearance.ThemeOverrideApplied -ne $false -or
        $runner.HistoryFixtureShutdown -cne 'graceful' -or $runner.SyntheticLibrary.HistoryFixture -cne 'seeded') {
        throw 'Playnite 宿主、主题、精确提交或隔离退出未核实。'
    }
    $art = $fixture.visualArt
    if ($sdk.status -cne 'seeded' -or $fixture.status -cne 'seeded' -or $fixture.runId -ne $sdk.runId -or
        $fixture.profileId -ne $marker.ProfileId -or $fixture.games.B7 -ne $sdk.historyGameB -or
        $fixture.games.A1 -ne $sdk.historyGameA -or $fixture.games.A1 -eq $fixture.games.B7 -or
        $fixture.rows.A1 -ne 1 -or $fixture.rows.B7 -ne 7 -or $art.mode -cne $Mode -or
        $sdk.historyArtMode -cne $Mode -or $art.gameKey -cne 'gsc-ui-audit-r23-04-0002' -or
        $art.selectedVersion -cne 'backup-20261216T071500Z.zip' -or
        [string]::IsNullOrWhiteSpace($sdk.historyGameBCover) -or $art.assets.cover.sha256 -ne $sdk.historyGameBCoverSha256 -or
        $full -ne [bool]$art.assets.background -or $full -ne [bool]$art.assets.version -or
        ($full -and ($art.assets.background.sha256 -ne $sdk.historyGameBBackgroundSha256 -or
                     $art.indexedVersion -cne $art.selectedVersion))) {
        throw '合成游戏、Playnite SDK 图片标识或指定版本关联不一致。'
    }
    $detail = Join-Path $evidence 'history-fixture-embedded'
    $observations = @(Read-Evidence (Join-Path $detail 'v1-art-observations.json'))
    $toggles = @(Read-Evidence (Join-Path $detail 'detail-captures.json'))
    foreach ($case in @(@{ Width = 1280; Height = 800 }, @{ Width = 1600; Height = 900 })) {
        $stem = "B7-$($case.Width)x$($case.Height)-requested"
        $match = @($observations | Where-Object Stem -CEQ $stem)
        $toggle = @($toggles | Where-Object stem -CEQ $stem)
        if ($match.Count -ne 1 -or $toggle.Count -ne 1) { throw "缺少匹配的真实详情观测：$stem" }
        $actual = $match[0]
        $detailToggle = $toggle[0]
        $verifiedToggle = $detailToggle.OpenCloseVerified -eq $true -or
            ($detailToggle.status -ceq 'verified-existing-toggle' -and $detailToggle.InspectorRestoredClosed -and
             $detailToggle.SelectionRestored)
        if ($actual.Commit -cne $commit -or $actual.Status -cne 'verified' -or $actual.Mode -cne $Mode -or
            $actual.GameId -ne $fixture.games.B7 -or $actual.GameKey -cne $art.gameKey -or
            $actual.SelectedBackupId -cne $art.selectedVersion -or $detailToggle.SelectedBackupId -cne $art.selectedVersion -or
            -not $actual.InspectorOpen -or -not $actual.SdkGameCoverAvailable -or
            $full -ne $actual.ShellBackgroundDecoded -or $full -ne $actual.VersionCoverDecoded -or
            -not $actual.RequestedSizeMatched -or -not $verifiedToggle -or
            [math]::Abs($actual.ActualWidth - $case.Width) -gt 2 -or [math]::Abs($actual.ActualHeight - $case.Height) -gt 2) {
            throw "真实宽屏、开合、选中 ID 或艺术状态未核实：$stem。"
        }
        foreach ($state in 'closed', 'open') {
            $name = "$stem-details-$state"
            $metric = Read-Evidence (Join-Path $detail "$name.history.json")
            $png = Join-Path $detail "$name.png"
            $bytes = [IO.File]::ReadAllBytes($png)
            if ($bytes.Length -lt 24 -or [Convert]::ToHexString([byte[]]$bytes[0..7]) -ne '89504E470D0A1A0A' -or
                [Convert]::ToHexString([byte[]]$bytes[12..15]) -ne '49484452') { throw "无效 PNG：$name。" }
            $w = [Convert]::ToInt32([Convert]::ToHexString([byte[]]$bytes[16..19]), 16)
            $h = [Convert]::ToInt32([Convert]::ToHexString([byte[]]$bytes[20..23]), 16)
            if ($metric.SourceKind -cne 'EmbeddedPlaynite-HostedSyntheticHistory' -or $metric.Commit -cne $commit -or
                $metric.Scenario -cne "B7-details-$state" -or $metric.InspectorVisible -ne ($state -eq 'open') -or
                $metric.HistoryItemCount -ne 7 -or $metric.HistorySelectionCount -ne 1 -or
                $metric.DpiScale.X -ne 1 -or $metric.DpiScale.Y -ne 1 -or $metric.RenderScale -ne 1 -or
                [math]::Abs($w - $case.Width) -gt 2 -or [math]::Abs($h - $case.Height) -gt 2 -or
                [math]::Abs($metric.ViewportDip.Width - $w) -gt 2 -or [math]::Abs($metric.ViewportDip.Height - $h) -gt 2) {
                throw "原始 PNG、真实 DIP、已选版本或七条历史不一致：$name。"
            }
            $proof.Checks += [ordered]@{
                Image = "$name.png"; Sha256 = (Get-FileHash -LiteralPath $png).Hash; Pixels = @($w, $h)
                ActualDip = $metric.ViewportDip; VisibleRows = $metric.FullyVisibleDataRows
                ParentScrollOffset = $metric.PageVerticalOffset; GridScrollOffset = $metric.GridVerticalOffset
                BackdropDecoded = $actual.ShellBackgroundDecoded; SdkCoverAvailable = $actual.SdkGameCoverAvailable
                VersionCoverInViewport = ($state -eq 'open' -and $actual.VersionCoverInViewport)
            }
        }
    }
    $proof.Status = 'verified-hosted-visual-art-fixture'
}
catch {
    $proof.Diagnostic = $_.Exception.Message
    throw
}
finally {
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
    $env:GSC_UI_AUDIT_REAL_PICKER_POINTER = $oldInput
    if (Test-Path -LiteralPath $evidence -PathType Container) {
        $validationPath = Join-Path $evidence 'v1-hosted-art-validation.json'
    }
    else {
        $validationPath = $startupFailure
    }
    $proof | ConvertTo-Json -Depth 8 | Out-File -LiteralPath $validationPath -Encoding utf8 -NoClobber
}
