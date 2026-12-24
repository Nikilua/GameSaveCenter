[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$Output = '',
    [string]$UserDataDir = '',
    [string]$PlayniteExecutable = '',
    [string]$TestTempRoot = '',
    [switch]$SeedSyntheticLibrary,
    [switch]$SeedHistoryFixture,
    [ValidateSet('none', 'cover-only', 'full')][string]$HistoryVisualArtMode = '',
    [ValidateSet('before', 'after')][string]$HistoryVisualArtPhase = 'before',
    [switch]$DisableHistoryGameArtwork,
    [switch]$SeedMediaFixture,
    [ValidateRange(1, 512)][int]$SyntheticLibraryCount = 64,
    [switch]$SkipInstallTests
)

$ErrorActionPreference = 'Stop'
if ($HistoryVisualArtMode -and -not $SeedHistoryFixture) { throw '历史图片模式仅用于显式历史夹具。' }
if (($HistoryVisualArtPhase -ceq 'after' -and -not $HistoryVisualArtMode) -or
    ($DisableHistoryGameArtwork -and ($HistoryVisualArtPhase -cne 'after' -or $HistoryVisualArtMode -cne 'full'))) {
    throw '历史改后模式须有显式夹具；关闭装饰图片的测试须保留完整真实图片源。'
}
if ($SeedMediaFixture -and -not $SeedHistoryFixture) { throw '带数据媒体验收必须使用托管历史夹具的同一隔离档。' }
if ($SeedHistoryFixture -and (-not $SeedSyntheticLibrary -or $SyntheticLibraryCount -lt 2 -or
    $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or
    $env:GITHUB_REPOSITORY -ne 'Nikilua/GameSaveCenter' -or $env:GITHUB_HEAD_REF -ne 'dot/ui-blueprint-20261215')) {
    throw '历史版面夹具仅用于一次性 Windows 托管 runner 的合成库。'
}
$root = Split-Path -Parent $PSScriptRoot
$hostIsolationHelpers = Join-Path $PSScriptRoot 'PlayniteHostIsolation.ps1'
. $hostIsolationHelpers

if ([string]::IsNullOrWhiteSpace($UserDataDir)) {
    throw 'Real-host audits require an explicit user-data profile under repository .tmp.'
}
if ([string]::IsNullOrWhiteSpace($PlayniteExecutable)) {
    throw 'Real-host audits require an explicit Playnite.DesktopApp.exe path.'
}

$PlayniteExecutable = Assert-GscPlayniteExecutable -PlayniteExecutable $PlayniteExecutable
$initialHostProcessSnapshot = @(Get-GscPlayniteConflictingProcesses)
Assert-GscNoActivePlayniteProcesses -Processes $initialHostProcessSnapshot
Assert-GscProcessCommandLineInspectionAvailable
if (-not (Test-Path -LiteralPath (Join-Path $root '.tmp') -PathType Container)) {
    New-Item -ItemType Directory -Path (Join-Path $root '.tmp') -Force | Out-Null
}
if (-not (Test-Path -LiteralPath (Join-Path $root 'artifacts') -PathType Container)) {
    New-Item -ItemType Directory -Path (Join-Path $root 'artifacts') -Force | Out-Null
}
$UserDataDir = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path $UserDataDir -ScopeRootName '.tmp'
$Output = Get-GscHostAuditOutputPath -RepositoryRoot $root -Output $Output
$isolatedProfile = Initialize-GscIsolatedPlayniteProfile -RepositoryRoot $root -UserDataDir $UserDataDir
$UserDataDir = $isolatedProfile.Path
if ($SeedHistoryFixture) {
    $fixtureProfileMarker = Get-Content -LiteralPath $isolatedProfile.MarkerPath -Raw | ConvertFrom-Json
    if ($isolatedProfile.Created -or $fixtureProfileMarker.CreatedBy -ne 'blueprint-host-ci' -or
        (Test-Path -LiteralPath (Join-Path $UserDataDir 'GameSaveCenter'))) {
        throw '历史验收必须由本次流水线预置全新隔离标记，且未启动 Worker。'
    }
}
New-Item -ItemType Directory -Path $Output | Out-Null
$artifactsRoot = [System.IO.Path]::GetFullPath((Join-Path $root 'artifacts'))

$previousWorkerDataDirectory = [Environment]::GetEnvironmentVariable('GameSaveCenter__DataDirectory', 'Process')
$previousWorkerPipeName = [Environment]::GetEnvironmentVariable('GameSaveCenter__PipeName', 'Process')
$previousWorkerEventPipeName = [Environment]::GetEnvironmentVariable('GameSaveCenter__EventPipeName', 'Process')
$previousAuditPipeName = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_PIPE_NAME', 'Process')
$previousAuditEventPipeName = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_EVENT_PIPE_NAME', 'Process')
$previousSyntheticSeedDirectory = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_SEED_DIRECTORY', 'Process')
$previousSyntheticSeedRunId = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_SEED_RUN_ID', 'Process')
$previousSyntheticSeedCount = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_SEED_COUNT', 'Process')
$previousHistoryFixture = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_HISTORY_FIXTURE', 'Process')
$previousHistoryVisualArtMode = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_HISTORY_VISUAL_ART', 'Process')
$previousHistoryVisualArtPhase = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_HISTORY_VISUAL_ART_PHASE', 'Process')
$previousHistoryGameArtDisabled = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_HISTORY_GAME_ARTWORK_DISABLED', 'Process')
$previousMediaFixture = [Environment]::GetEnvironmentVariable('GSC_UI_AUDIT_MEDIA_FIXTURE', 'Process')
$previousHistoryEnvironment = @{}
$isolatedWorkerDataDirectory = ''
$isolatedPipeName = ''
$isolatedEventPipeName = ''
$syntheticSeedDirectory = ''
$syntheticSeedManifestPath = ''
$syntheticSeedRunId = ''
$syntheticBuildOutputRoot = ''
$auditStartedUtc = [DateTime]::UtcNow.ToString('O')
try {
    $commit = (& git -C $root rev-parse HEAD 2>$null | Select-Object -First 1).Trim()
    # The native exit code is not reliable after a PowerShell pipeline has consumed
    # git's output. The non-empty SHA is the evidence we need to pass to the plugin.
    if ($commit) {
        $env:GSC_UI_AUDIT_COMMIT = $commit
        Write-Host "Audit commit: $commit" -ForegroundColor Cyan
    }
}
catch {
    $env:GSC_UI_AUDIT_COMMIT = ''
}
$runnerMetadata = [ordered]@{
    Scenario = 'real-host-audit'
    EvidenceSource = 'RealPlaynite'
    Commit = if ([string]::IsNullOrWhiteSpace($env:GSC_UI_AUDIT_COMMIT)) { 'unknown' } else { $env:GSC_UI_AUDIT_COMMIT }
    Configuration = $Configuration
    StartedUtc = $auditStartedUtc
    OutputRoot = $Output
    WindowDip = 'captured per metadata-*.json; not inferred by runner'
    DpiScale = 'captured by WPF VisualTreeHelper.GetDpi'
    Theme = 'captured per metadata-*.json'
    DataVolume = 'captured from production snapshot/diagnostic metadata when available'
    Timing = 'capture manifest includes per-surface capture status; host interaction time is not fabricated'
    UserDataMode = 'isolated-user-data'
    UserDataProfileId = $isolatedProfile.ProfileId
    UserDataProfileMarker = $isolatedProfile.MarkerPath
    ProcessIsolation = [ordered]@{
        Policy = 'refuse-existing-processes; never close user Playnite or Worker'
        InitialConflicts = @($initialHostProcessSnapshot)
        InitialCheckUtc = [DateTime]::UtcNow.ToString('O')
    }
    OutputOverwritePolicy = 'refuse-existing-path; unique default output directory'
    PlayniteStartupArguments = New-GscPlayniteUserDataArguments -UserDataDir $UserDataDir
    SyntheticLibrary = if ($SeedSyntheticLibrary) {
        [ordered]@{ Status = 'requested'; RequestedCount = $SyntheticLibraryCount; EvidenceSource = 'SyntheticPlayniteLibrary' }
    } else { [ordered]@{ Status = 'not-requested'; EvidenceSource = 'none' } }
}
Add-Type -AssemblyName System.Windows.Forms
$displayTopology = @([System.Windows.Forms.Screen]::AllScreens | ForEach-Object {
    [ordered]@{
        DeviceName = $_.DeviceName
        Primary = $_.Primary
        Bounds = [ordered]@{
            Left = $_.Bounds.Left
            Top = $_.Bounds.Top
            Width = $_.Bounds.Width
            Height = $_.Bounds.Height
        }
        WorkArea = [ordered]@{
            Left = $_.WorkingArea.Left
            Top = $_.WorkingArea.Top
            Width = $_.WorkingArea.Width
            Height = $_.WorkingArea.Height
        }
    }
})
$runnerMetadata.DisplayCount = $displayTopology.Count
$runnerMetadata.DisplayTopology = $displayTopology
$runnerMetadata.Q24_03PhysicalCrossScreen = [ordered]@{
    Status = if ($displayTopology.Count -ge 2) { 'ready-for-host-replay' } else { 'blocked-single-display' }
    Requirement = 'requires two physical displays and an open Popup while the host window crosses displays'
}
if ($displayTopology.Count -lt 2) {
    Write-Warning "Q24-03 physical cross-screen replay is blocked: only $($displayTopology.Count) display detected."
}
$installArguments = @{ Configuration = $Configuration }
if ($SkipInstallTests) {
    $installArguments.SkipTests = $true
    $runnerMetadata.InstallTests = 'skipped-by-explicit-audit-switch'
}
if (-not [string]::IsNullOrWhiteSpace($TestTempRoot)) {
    $installArguments.TestTempRoot = [System.IO.Path]::GetFullPath($TestTempRoot)
    $runnerMetadata.TestTempRoot = $installArguments.TestTempRoot
}
if (-not [string]::IsNullOrWhiteSpace($UserDataDir)) {
    $UserDataDir = [System.IO.Path]::GetFullPath($UserDataDir)
    if (-not (Test-Path -LiteralPath $UserDataDir -PathType Container)) {
        throw "UserDataDir must already exist as an isolated Playnite data directory: $UserDataDir"
    }
    if ([string]::IsNullOrWhiteSpace($PlayniteExecutable) -or -not (Test-Path -LiteralPath $PlayniteExecutable -PathType Leaf)) {
        throw "Isolated audit requires an explicit Playnite executable: $PlayniteExecutable"
    }
    $PlayniteExecutable = [System.IO.Path]::GetFullPath($PlayniteExecutable)
    $isolatedExtensionsPath = Join-Path $UserDataDir 'Extensions'
    New-Item -ItemType Directory -Path $isolatedExtensionsPath -Force | Out-Null
    $isolatedWorkerDataDirectory = Join-Path $UserDataDir 'GameSaveCenter'
    New-Item -ItemType Directory -Path $isolatedWorkerDataDirectory -Force | Out-Null
    # The production pipe names stay fixed, but an isolated audit must not connect to
    # another user-data profile's Worker. The plugin and the Worker inherit these process
    # variables, so the audit gets a private IPC pair without touching user processes.
    $auditPipeToken = [Guid]::NewGuid().ToString('N')
    $isolatedPipeName = "GameSaveCenter.Worker.Audit.$auditPipeToken"
    $isolatedEventPipeName = "$isolatedPipeName.Events"
    [Environment]::SetEnvironmentVariable('GameSaveCenter__DataDirectory', $isolatedWorkerDataDirectory, 'Process')
    [Environment]::SetEnvironmentVariable('GameSaveCenter__PipeName', $isolatedPipeName, 'Process')
    [Environment]::SetEnvironmentVariable('GameSaveCenter__EventPipeName', $isolatedEventPipeName, 'Process')
    [Environment]::SetEnvironmentVariable('GSC_UI_AUDIT_PIPE_NAME', $isolatedPipeName, 'Process')
    [Environment]::SetEnvironmentVariable('GSC_UI_AUDIT_EVENT_PIPE_NAME', $isolatedEventPipeName, 'Process')
    $installArguments.PlayniteExtensionsPath = $isolatedExtensionsPath
    $installArguments.PlayniteExecutable = $PlayniteExecutable
    $installArguments.NoStart = $true
    $installArguments.SkipPlayniteShutdownForIsolatedTarget = $true
    # Isolated audits must keep package archives and their historical hashes intact.
    $installArguments.SkipPackageArchives = $true
    $installArguments.RunLogPath = Join-Path $Output 'dev-install.log'
    $installArguments.InstallReportPath = Join-Path $Output 'dev-install-report.txt'
    $runnerMetadata.UserDataDir = $UserDataDir
    $runnerMetadata.PlayniteExecutable = $PlayniteExecutable
    $runnerMetadata.WorkerDataDirectory = $isolatedWorkerDataDirectory
    $runnerMetadata.IpcIsolation = [ordered]@{
        PipeName = $isolatedPipeName
        EventPipeName = $isolatedEventPipeName
        Scope = 'isolated-audit-process'
    }
    if ($SeedSyntheticLibrary) {
        $syntheticSeedDirectory = Join-Path $UserDataDir 'audit-fixtures'
        $syntheticSeedManifestPath = Join-Path $syntheticSeedDirectory 'synthetic-library-manifest.json'
        $syntheticBuildOutputRoot = Join-Path $syntheticSeedDirectory 'build'
        $syntheticSeedRunId = [Guid]::NewGuid().ToString('D')
        $installArguments.BuildOutputRoot = $syntheticBuildOutputRoot
        $runnerMetadata.SyntheticLibrary = [ordered]@{
            Status = 'seeder-build-and-install-pending'
            RequestedCount = $SyntheticLibraryCount
            EvidenceSource = 'SyntheticPlayniteLibrary'
            RunId = $syntheticSeedRunId
            ManifestPath = $syntheticSeedManifestPath
            BuildOutputRoot = $syntheticBuildOutputRoot
        }
    }
}

function Find-PlayniteDesktopThemeDirectory {
    param([Parameter(Mandatory = $true)][string]$ThemeId)

    $themeRoots = [System.Collections.Generic.List[string]]::new()
    if (-not [string]::IsNullOrWhiteSpace($PlayniteExecutable)) {
        $playniteExecutableDirectory = Split-Path -Parent $PlayniteExecutable
        foreach ($installDirectory in @($playniteExecutableDirectory, (Split-Path -Parent $playniteExecutableDirectory))) {
            $playniteInstallThemeRoot = Join-Path $installDirectory 'Themes\Desktop'
            if (-not $themeRoots.Contains($playniteInstallThemeRoot)) {
                $themeRoots.Add($playniteInstallThemeRoot)
            }
        }
    }

    foreach ($themeRoot in $themeRoots) {
        if (-not (Test-Path -LiteralPath $themeRoot -PathType Container)) { continue }
        foreach ($themeDirectory in Get-ChildItem -LiteralPath $themeRoot -Directory -ErrorAction SilentlyContinue) {
            $manifestPath = Join-Path $themeDirectory.FullName 'theme.yaml'
            if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) { continue }
            try {
                $idLine = Get-Content -LiteralPath $manifestPath -ErrorAction Stop |
                    Where-Object { $_ -match '^\s*Id\s*:\s*(.+?)\s*$' } |
                    Select-Object -First 1
                if ($idLine -and $idLine -match '^\s*Id\s*:\s*(.+?)\s*$') {
                    $candidateId = $Matches[1].Trim().Trim('"').Trim("'")
                    if ([string]::Equals($candidateId, $ThemeId, [System.StringComparison]::OrdinalIgnoreCase)) {
                        return $themeDirectory.FullName
                    }
                }
            }
            catch {
                # A broken user theme should not prevent trying other installed themes.
            }
        }
    }

    return $null
}

function New-IsolatedBootstrapFailureEvidence {
    param(
        [Parameter(Mandatory = $true)][System.Management.Automation.ErrorRecord]$BootstrapError,
        [Parameter(Mandatory = $true)][AllowEmptyCollection()][string[]]$CefTail,
        [Parameter(Mandatory = $true)][string]$CefLogPath,
        [Parameter(Mandatory = $true)][string]$ProfilePath,
        [Parameter(Mandatory = $true)][string]$HostExecutable,
        [string]$Commit,
        [string]$RunId
    )

    $cefAccessDeniedMatches = @($CefTail | Where-Object {
        $_ -match 'platform_channel' -and $_ -match '(Access denied|拒绝访问|0x5)'
    })
    $classification = if ($cefAccessDeniedMatches.Count -gt 0) {
        'cef-startup-access-denied-before-main-window'
    }
    else {
        'isolated-profile-bootstrap-failed-before-host-install'
    }

    return [ordered]@{
        Scenario = 'isolated-profile-bootstrap'
        EvidenceSource = 'RealPlaynite'
        Classification = $classification
        Commit = $Commit
        RunId = $RunId
        UserDataDir = $ProfilePath
        PlayniteExecutable = $HostExecutable
        ErrorType = $BootstrapError.Exception.GetType().FullName
        ErrorMessage = $BootstrapError.Exception.Message
        CefLog = $CefLogPath
        CefTail = $CefTail
        CefAccessDeniedMatches = $cefAccessDeniedMatches
        ObservedUtc = (Get-Date).ToUniversalTime().ToString('o')
        BootstrapSucceeded = $false
        VisualEvidenceCaptured = $false
        CountsAsVisualPass = $false
    }
}

function Initialize-IsolatedPlayniteConfig {
    if ([string]::IsNullOrWhiteSpace($UserDataDir)) {
        return
    }

    $configPath = Join-Path $UserDataDir 'config.json'
    if (Test-Path -LiteralPath $configPath -PathType Leaf) {
        $runnerMetadata.IsolatedProfileConfig = 'pre-existing'
        return
    }

    $bootstrapProcess = $null
    $backupConfigPath = Join-Path $UserDataDir 'Backup\config.json'
    try {
        $bootstrapConflicts = @(Get-GscPlayniteConflictingProcesses)
        Assert-GscNoActivePlayniteProcesses -Processes $bootstrapConflicts
        $bootstrapArguments = New-GscPlayniteUserDataArguments -UserDataDir $UserDataDir
        Write-Host '==> Initializing isolated Playnite profile configuration' -ForegroundColor DarkCyan
        $bootstrapProcess = Start-Process -FilePath $PlayniteExecutable `
            -WorkingDirectory (Split-Path -Parent $PlayniteExecutable) `
            -ArgumentList $bootstrapArguments `
            -PassThru
        $runnerMetadata.IsolatedProfileBootstrapProcess = Get-GscPlayniteProcessStartEvidence `
            -StartedProcess $bootstrapProcess `
            -ExpectedExecutable $PlayniteExecutable `
            -ExpectedUserDataDir $UserDataDir
        $deadline = (Get-Date).AddSeconds(45)
        while (-not (Test-Path -LiteralPath $configPath -PathType Leaf) -and
               -not (Test-Path -LiteralPath $backupConfigPath -PathType Leaf) -and
               (Get-Date) -lt $deadline) {
            Start-Sleep -Seconds 2
            try { $bootstrapProcess.Refresh() } catch { }
            if ($bootstrapProcess.HasExited -and (Get-Date) -lt $deadline) {
                Start-Sleep -Seconds 1
            }
        }

        if (Test-Path -LiteralPath $configPath -PathType Leaf) {
            $runnerMetadata.IsolatedProfileConfig = 'created-by-bootstrap'
            return
        }

        if (Test-Path -LiteralPath $backupConfigPath -PathType Leaf) {
            Copy-Item -LiteralPath $backupConfigPath -Destination $configPath -Force
            $runnerMetadata.IsolatedProfileConfig = 'restored-from-isolated-backup'
            return
        }

        throw "Playnite did not create an isolated config or backup within 45 seconds: $UserDataDir"
    }
    finally {
        if ($null -ne $bootstrapProcess) {
            try { $bootstrapProcess.Refresh() } catch { }
            if (-not $bootstrapProcess.HasExited) {
                $windowDeadline = [DateTime]::UtcNow.AddSeconds(20)
                while (-not $bootstrapProcess.HasExited -and
                       $bootstrapProcess.MainWindowHandle -eq [IntPtr]::Zero -and
                       [DateTime]::UtcNow -lt $windowDeadline) {
                    Start-Sleep -Milliseconds 250
                    try { $bootstrapProcess.Refresh() } catch { }
                }

                if (-not $bootstrapProcess.HasExited) {
                    $closeRequested = $false
                    try { $closeRequested = $bootstrapProcess.CloseMainWindow() } catch { }
                    if (-not $closeRequested) {
                        throw "Playnite isolated profile bootstrap did not expose a closable main window: $UserDataDir"
                    }

                    if (-not $bootstrapProcess.WaitForExit(20000)) {
                        throw "Playnite isolated profile bootstrap did not exit gracefully; refusing to force-stop it and leave a safe-start marker: $UserDataDir"
                    }
                }
            }

            try { $bootstrapProcess.Refresh() } catch { }
            $safeStartFlag = Join-Path $UserDataDir 'safestart.flag'
            if (-not $bootstrapProcess.HasExited -or (Test-Path -LiteralPath $safeStartFlag -PathType Leaf)) {
                throw "Playnite isolated profile bootstrap did not close cleanly: $UserDataDir"
            }
            $runnerMetadata.IsolatedProfileBootstrapShutdown = 'closed-gracefully'
        }
    }
}

try {
    Initialize-IsolatedPlayniteConfig
    Assert-GscNoReparsePointsUnderPath -Path $UserDataDir
}
catch {
    $bootstrapError = $_
    $cefLogPath = Join-Path $UserDataDir 'cef.log'
    $cefBootstrapTail = @()
    if (Test-Path -LiteralPath $cefLogPath -PathType Leaf) {
        $cefBootstrapTail = @(Get-Content -LiteralPath $cefLogPath -Tail 100 -ErrorAction SilentlyContinue)
    }
    $bootstrapFailureEvidence = New-IsolatedBootstrapFailureEvidence `
        -BootstrapError $bootstrapError `
        -CefTail $cefBootstrapTail `
        -CefLogPath $cefLogPath `
        -ProfilePath $UserDataDir `
        -HostExecutable $PlayniteExecutable `
        -Commit $runnerMetadata.Commit `
        -RunId $(if ($SeedSyntheticLibrary) { $syntheticSeedRunId } else { '' })
    $runnerMetadata.IsolatedProfileBootstrap = 'failed-before-extension-install'
    $runnerMetadata.IsolatedProfileBootstrapFailure = $bootstrapFailureEvidence
    $runnerMetadata | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $Output 'runner-metadata.json') -Encoding UTF8
    $bootstrapBlockerPath = Join-Path $Output 'host-startup-blocker.json'
    $bootstrapFailureEvidence | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $bootstrapBlockerPath -Encoding UTF8
    Write-Warning "Detected isolated bootstrap blocker: $($bootstrapFailureEvidence.Classification). Evidence: $bootstrapBlockerPath"
    throw
}
$runnerMetadata | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $Output 'runner-metadata.json') -Encoding UTF8
Write-Host "==> Starting Playnite with GSC_REAL_HOST_AUDIT=$Output" -ForegroundColor Cyan
$startedPlayniteProcess = $null

Push-Location $root
try {
    # Build and test processes must not write into the embedded host evidence directory.
    $previousAuditOutput = [Environment]::GetEnvironmentVariable('GSC_REAL_HOST_AUDIT', 'Process')
    try {
        [Environment]::SetEnvironmentVariable('GSC_REAL_HOST_AUDIT', $null, 'Process')
        & (Join-Path $root 'scripts\dev-install-run.ps1') @installArguments
    }
    finally {
        [Environment]::SetEnvironmentVariable('GSC_REAL_HOST_AUDIT', $previousAuditOutput, 'Process')
    }
    if ($LASTEXITCODE -ne 0) { throw "dev-install-run failed: $LASTEXITCODE" }

    if (-not [string]::IsNullOrWhiteSpace($UserDataDir)) {
        $playniteConfigPath = Join-Path $UserDataDir 'config.json'
        if (-not (Test-Path -LiteralPath $playniteConfigPath -PathType Leaf)) {
            throw "Isolated Playnite config was not found: $playniteConfigPath"
        }
        $playniteConfig = Get-Content -LiteralPath $playniteConfigPath -Encoding UTF8 -Raw | ConvertFrom-Json
        $playniteConfig.DatabasePath = Join-Path $UserDataDir 'library'
        $playniteConfig.AutoBackupEnabled = $false
        # Auto can expose only EmptyWindowAutomationPeer without a screen reader.
        if ($playniteConfig.PSObject.Properties['AccessibilityInterface']) {
            $playniteConfig.AccessibilityInterface = 1 # Playnite AccessibilityInterfaceOptions.AlwaysOn
        }
        $playniteConfig | ConvertTo-Json -Depth 32 | Set-Content -LiteralPath $playniteConfigPath -Encoding UTF8

        # Resolve a desktop theme only from the Playnite installation, never from
        # the user's AppData profile, then copy it into this isolated profile.
        $configuredTheme = [string]$playniteConfig.Theme
        if (-not [string]::IsNullOrWhiteSpace($configuredTheme)) {
            $sourceTheme = Find-PlayniteDesktopThemeDirectory -ThemeId $configuredTheme
            $isolatedTheme = Join-Path (Join-Path $UserDataDir 'Themes\Desktop') $configuredTheme
            if (-not [string]::IsNullOrWhiteSpace($sourceTheme) -and
                (Test-Path -LiteralPath $sourceTheme -PathType Container)) {
                New-Item -ItemType Directory -Path (Split-Path -Parent $isolatedTheme) -Force | Out-Null
                Copy-Item -LiteralPath $sourceTheme -Destination $isolatedTheme -Recurse -Force
                $runnerMetadata.ConfiguredDesktopTheme = $configuredTheme
                $runnerMetadata.ConfiguredDesktopThemeCopied = $true
            }
            else {
                $runnerMetadata.ConfiguredDesktopTheme = $configuredTheme
                $runnerMetadata.ConfiguredDesktopThemeCopied = $false
                Write-Warning "Configured Playnite desktop theme was not found in the Playnite installation: $configuredTheme"
            }
        }

        $pluginId = '66e9f2d7-67bb-43ef-b62a-b8e60734fcec'
        $pluginWorker = Join-Path $isolatedExtensionsPath "GameSaveCenter_$pluginId\Worker\GameSaveCenter.Worker.exe"
        $pluginSettingsPath = Join-Path $UserDataDir "ExtensionsData\$pluginId\config.json"
        if (-not (Test-Path -LiteralPath $pluginWorker -PathType Leaf)) {
            throw "Isolated GameSaveCenter Worker was not found: $pluginWorker"
        }
        $pluginSettings = $null
        if (Test-Path -LiteralPath $pluginSettingsPath -PathType Leaf) {
            $pluginSettings = Get-Content -LiteralPath $pluginSettingsPath -Encoding UTF8 -Raw | ConvertFrom-Json
        }
        elseif ($SeedHistoryFixture) {
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $pluginSettingsPath) | Out-Null
            $pluginSettings = [pscustomobject]@{}
        }
        if ($null -ne $pluginSettings) {
            $pluginSettings | Add-Member -NotePropertyName WorkerExecutable -NotePropertyValue $pluginWorker -Force
            if ($SeedHistoryFixture) {
                $fixtureSettings = @{
                    LudusaviBackupDirectory = Join-Path $UserDataDir 'fixture-saves'
                    MediaArchiveDirectory = Join-Path $UserDataDir 'fixture-media'
                    EnableMediaSync = [bool]$SeedMediaFixture
                    EnableSteamMedia = $false
                    EnableWindowsScreenshotMedia = $false
                    EnableXboxGameBarMedia = $false
                    EnablePlatformAdjacentMedia = $false
                    EnableCustomMedia = [bool]$SeedMediaFixture
                    EnableCloudUpload = $false
                    CloudUploadQueuePaused = $true
                    EnableLocalMirror = $false
                    EnableProcessDetection = $false
                    EnableSessionSavePathDetection = $false
                    HealthInspectionEnabled = $false
                }
                if ($HistoryVisualArtMode) { $fixtureSettings.FollowSelectedGameBackground = -not $DisableHistoryGameArtwork }
                if ($SeedMediaFixture) {
                    $fixtureSettings.RcloneExecutable = ''
                    $fixtureSettings.RcloneDestination = ''
                }
                foreach ($setting in $fixtureSettings.GetEnumerator()) {
                    $pluginSettings | Add-Member -NotePropertyName $setting.Key -NotePropertyValue $setting.Value -Force
                    # Worker initializes directories before receiving plugin settings over IPC.
                    $key = 'GameSaveCenter__' + $setting.Key
                    $previousHistoryEnvironment[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
                    [Environment]::SetEnvironmentVariable($key, [string]$setting.Value, 'Process')
                }
            }
            $pluginSettings | ConvertTo-Json -Depth 32 | Set-Content -LiteralPath $pluginSettingsPath -Encoding UTF8
        }

        if ($SeedSyntheticLibrary) {
            $seederId = '9466c3cb-4c5d-4909-8334-21c608eeb309'
            $seederDirectory = Join-Path $isolatedExtensionsPath "GameSaveCenter_AuditSeeder_$seederId"
            $seederAssembly = Join-Path (Join-Path (Join-Path (Join-Path $syntheticBuildOutputRoot 'bin') 'GameSaveCenter.Playnite.HostAuditSeeder') $Configuration) 'net462\GameSaveCenter.Playnite.HostAuditSeeder.dll'
            $seederManifest = Join-Path (Split-Path -Parent $seederAssembly) 'extension.yaml'
            if (-not (Test-Path -LiteralPath $seederAssembly -PathType Leaf) -or
                -not (Test-Path -LiteralPath $seederManifest -PathType Leaf)) {
                throw "The synthetic Playnite seeder was not built: $seederAssembly"
            }
            if (Test-Path -LiteralPath $seederDirectory -PathType Container) {
                $existingManifest = Join-Path $seederDirectory 'extension.yaml'
                if (-not (Test-Path -LiteralPath $existingManifest -PathType Leaf) -or
                    -not (Select-String -LiteralPath $existingManifest -Pattern "^Id:\s*$seederId\s*$" -Quiet)) {
                    throw "Refusing to overwrite an unrecognized isolated extension directory: $seederDirectory"
                }
            }
            else {
                New-Item -ItemType Directory -Path $seederDirectory -Force | Out-Null
            }
            Copy-Item -LiteralPath $seederAssembly -Destination (Join-Path $seederDirectory 'GameSaveCenter.Playnite.HostAuditSeeder.dll') -Force
            Copy-Item -LiteralPath $seederManifest -Destination (Join-Path $seederDirectory 'extension.yaml') -Force
            $runnerMetadata.SyntheticLibrary.SeederAssemblyIdentity = (Get-Item -LiteralPath $seederAssembly).VersionInfo.ProductVersion
            $runnerMetadata.SyntheticLibrary.ExtensionDirectory = $seederDirectory
        }

        $runnerMetadata.DatabasePath = Assert-GscPlayniteProfileDatabaseIsolation -UserDataDir $UserDataDir -Configuration $playniteConfig
        Assert-GscNoReparsePointsUnderPath -Path $UserDataDir
        $runnerMetadata.WorkerExecutable = $pluginWorker
        $runnerMetadata | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Output 'runner-metadata.json') -Encoding UTF8
        Write-Host "==> Starting Playnite with isolated user data: $UserDataDir" -ForegroundColor Cyan
        if ($SeedSyntheticLibrary) {
            [Environment]::SetEnvironmentVariable('GSC_UI_AUDIT_SEED_DIRECTORY', $syntheticSeedDirectory, 'Process')
            [Environment]::SetEnvironmentVariable('GSC_UI_AUDIT_SEED_RUN_ID', $syntheticSeedRunId, 'Process')
            [Environment]::SetEnvironmentVariable('GSC_UI_AUDIT_SEED_COUNT', $SyntheticLibraryCount.ToString([System.Globalization.CultureInfo]::InvariantCulture), 'Process')
        }
        $launchConflicts = @(Get-GscPlayniteConflictingProcesses)
        Assert-GscNoActivePlayniteProcesses -Processes $launchConflicts
        $playniteStartupArguments = New-GscPlayniteUserDataArguments -UserDataDir $UserDataDir
        if ($SeedHistoryFixture) {
            $env:GSC_UI_AUDIT_HISTORY_FIXTURE = $syntheticSeedRunId
            [Environment]::SetEnvironmentVariable('GSC_UI_AUDIT_HISTORY_VISUAL_ART', $HistoryVisualArtMode, 'Process')
            [Environment]::SetEnvironmentVariable('GSC_UI_AUDIT_HISTORY_VISUAL_ART_PHASE', $HistoryVisualArtPhase, 'Process')
            [Environment]::SetEnvironmentVariable('GSC_UI_AUDIT_HISTORY_GAME_ARTWORK_DISABLED', $(if ($DisableHistoryGameArtwork) { '1' } else { $null }), 'Process')
            if ($HistoryVisualArtMode) {
                & python (Join-Path $PSScriptRoot 'seed-history-host.py') $UserDataDir --prepare-art $HistoryVisualArtMode
                if ($LASTEXITCODE -ne 0) { throw "历史图片准备失败：$LASTEXITCODE" }
                $runnerMetadata.SyntheticLibrary.HistoryVisualArtMode = $HistoryVisualArtMode
            }
            if ($SeedMediaFixture) { $env:GSC_UI_AUDIT_MEDIA_FIXTURE = $syntheticSeedRunId }
        }
        try {
            [Environment]::SetEnvironmentVariable('GSC_REAL_HOST_AUDIT', $Output, 'Process')
            $startedPlayniteProcess = Start-Process -FilePath $PlayniteExecutable `
                -WorkingDirectory (Split-Path -Parent $PlayniteExecutable) `
                -ArgumentList $playniteStartupArguments `
                -PassThru
        }
        finally {
            [Environment]::SetEnvironmentVariable('GSC_REAL_HOST_AUDIT', $previousAuditOutput, 'Process')
        }
        $runnerMetadata.PlayniteLaunch = Get-GscPlayniteProcessStartEvidence `
            -StartedProcess $startedPlayniteProcess `
            -ExpectedExecutable $PlayniteExecutable `
            -ExpectedUserDataDir $UserDataDir
        $runnerMetadata | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $Output 'runner-metadata.json') -Encoding UTF8
        if ($SeedSyntheticLibrary) {
            # The seeder writes its nonce-bound manifest from ApplicationStarted.
            # Hosted Playnite exceeded 90 seconds on a cold light-theme runner.
            # Keep the wider budget confined to the authorized hosted blueprint fixture.
            $isHostedBlueprintFixture = $SeedHistoryFixture -and
                $env:GSC_BLUEPRINT_STAGE -in @('after', 'after-light-reduced', 'after-wide') -and
                $env:GITHUB_EVENT_NAME -eq 'pull_request' -and $env:GITHUB_BASE_REF -eq 'main' -and
                $env:GITHUB_REPOSITORY -eq 'Nikilua/GameSaveCenter' -and
                $env:GITHUB_HEAD_REF -eq 'dot/ui-blueprint-20261215'
            $seedProbeSeconds = if ($isHostedBlueprintFixture) { 120 } else { 30 }
            $runnerMetadata.SyntheticLibrary.RuntimeProbeSeconds = $seedProbeSeconds
            $runnerMetadata.SyntheticLibrary.RuntimeProbeScope = if ($isHostedBlueprintFixture) { $env:GSC_BLUEPRINT_STAGE } else { 'standard' }
            $seedDeadline = (Get-Date).AddSeconds($seedProbeSeconds)
            $seedManifest = $null
            while ((Get-Date) -lt $seedDeadline) {
                if (Test-Path -LiteralPath $syntheticSeedManifestPath -PathType Leaf) {
                    try {
                        $candidateManifest = Get-Content -LiteralPath $syntheticSeedManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
                        if ([string]::Equals([string]$candidateManifest.runId, $syntheticSeedRunId, [System.StringComparison]::OrdinalIgnoreCase)) {
                            $seedManifest = $candidateManifest
                            break
                        }
                    }
                    catch { }
                }
                try { $startedPlayniteProcess.Refresh() } catch { }
                if ($startedPlayniteProcess.HasExited) { break }
                Start-Sleep -Seconds 1
            }
            $runnerMetadata.SyntheticLibrary.RuntimeStatus = if ($null -eq $seedManifest) { 'not-observed' } else { [string]$seedManifest.status }
            $runnerMetadata.SyntheticLibrary.RuntimeManifestObserved = $null -ne $seedManifest
            if ($null -ne $seedManifest) {
                Copy-Item -LiteralPath $syntheticSeedManifestPath -Destination (Join-Path $Output 'synthetic-library-manifest.json') -Force
                $runnerMetadata.SyntheticLibrary.PresentCount = [int]$seedManifest.presentCount
                $runnerMetadata.SyntheticLibrary.AddedCount = [int]$seedManifest.addedCount
                $runnerMetadata.SyntheticLibrary.RuntimeAssemblyIdentity = [string]$seedManifest.assemblyIdentity
                $runnerMetadata.SyntheticLibrary.CopiedManifest = Join-Path $Output 'synthetic-library-manifest.json'
                if ($SeedHistoryFixture) {
                    try {
                        $artArguments = @()
                        if ($HistoryVisualArtMode) { $artArguments = @('--art-mode', $HistoryVisualArtMode) }
                        & python (Join-Path $PSScriptRoot 'seed-history-host.py') $UserDataDir $syntheticSeedRunId @artArguments
                        if ($LASTEXITCODE -ne 0) { throw "历史数据夹具失败：$LASTEXITCODE" }
                        $fixtureEvidence = Join-Path $syntheticSeedDirectory 'history-fixture.json'
                        Copy-Item -LiteralPath $fixtureEvidence -Destination (Join-Path $Output 'history-fixture.json')
                        $runnerMetadata.SyntheticLibrary.HistoryFixture = 'seeded'
                    }
                    catch {
                        # Preserve host/audit diagnostics and allow the script to shut down this verified host.
                        $runnerMetadata.SyntheticLibrary.HistoryFixture = 'failed: ' + $_.Exception.Message
                        Write-Warning $runnerMetadata.SyntheticLibrary.HistoryFixture
                    }
                    if ($SeedMediaFixture -and $runnerMetadata.SyntheticLibrary.HistoryFixture -eq 'seeded') {
                        try {
                            $mediaFixture = & (Join-Path $PSScriptRoot 'tests/Seed-HostedWorkspaceMedia.ps1') -Profile $UserDataDir -RunId $syntheticSeedRunId -PipeName $isolatedPipeName -ExpectedCommit $commit
                            Copy-Item -LiteralPath $mediaFixture -Destination (Join-Path $Output 'hosted-media-fixture.json')
                            $runnerMetadata.SyntheticLibrary.MediaFixture = 'verified-private-worker-ipc'
                        }
                        catch {
                            $runnerMetadata.SyntheticLibrary.MediaFixture = 'failed: ' + $_.Exception.Message
                            Write-Warning $runnerMetadata.SyntheticLibrary.MediaFixture
                        }
                    }
                }
            }
            else {
                $runnerMetadata.SyntheticLibrary.UnverifiedReason = "No manifest from this run was observed before the host exited or the $($seedProbeSeconds)-second startup window elapsed."
            }
            $runnerMetadata | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $Output 'runner-metadata.json') -Encoding UTF8
        }
    }
}
finally {
    Pop-Location
    if ($null -eq $previousWorkerDataDirectory) {
        Remove-Item Env:GameSaveCenter__DataDirectory -ErrorAction SilentlyContinue
    }
    else {
        $env:GameSaveCenter__DataDirectory = $previousWorkerDataDirectory
    }
    foreach ($entry in @(
        @{ Name = 'GameSaveCenter__PipeName'; Value = $previousWorkerPipeName },
        @{ Name = 'GameSaveCenter__EventPipeName'; Value = $previousWorkerEventPipeName },
        @{ Name = 'GSC_UI_AUDIT_PIPE_NAME'; Value = $previousAuditPipeName },
        @{ Name = 'GSC_UI_AUDIT_EVENT_PIPE_NAME'; Value = $previousAuditEventPipeName },
        @{ Name = 'GSC_UI_AUDIT_SEED_DIRECTORY'; Value = $previousSyntheticSeedDirectory },
        @{ Name = 'GSC_UI_AUDIT_SEED_RUN_ID'; Value = $previousSyntheticSeedRunId },
        @{ Name = 'GSC_UI_AUDIT_SEED_COUNT'; Value = $previousSyntheticSeedCount },
        @{ Name = 'GSC_UI_AUDIT_HISTORY_FIXTURE'; Value = $previousHistoryFixture },
        @{ Name = 'GSC_UI_AUDIT_HISTORY_VISUAL_ART'; Value = $previousHistoryVisualArtMode },
        @{ Name = 'GSC_UI_AUDIT_HISTORY_VISUAL_ART_PHASE'; Value = $previousHistoryVisualArtPhase },
        @{ Name = 'GSC_UI_AUDIT_HISTORY_GAME_ARTWORK_DISABLED'; Value = $previousHistoryGameArtDisabled },
        @{ Name = 'GSC_UI_AUDIT_MEDIA_FIXTURE'; Value = $previousMediaFixture }
    )) {
        if ($null -eq $entry.Value) {
            Remove-Item ("Env:" + $entry.Name) -ErrorAction SilentlyContinue
        }
        else {
            Set-Item ("Env:" + $entry.Name) $entry.Value
        }
    }
    foreach ($setting in $previousHistoryEnvironment.GetEnumerator()) {
        [Environment]::SetEnvironmentVariable($setting.Key, $setting.Value, 'Process')
    }
}

function Get-RealHostStartupBlocker {
    param(
        [string]$HostUserDataDir,
        [System.Diagnostics.Process]$StartedProcess
    )

    if ($null -eq $StartedProcess) {
        return $null
    }

    try {
        $StartedProcess.Refresh()
        if (-not $StartedProcess.HasExited) {
            return $null
        }
        $processState = 'exited-before-main-window'
    }
    catch {
        $processState = 'process-state-unavailable'
    }

    if ([string]::IsNullOrWhiteSpace($HostUserDataDir)) {
        throw 'Real-host blocker diagnostics require the explicit isolated Playnite user-data directory.'
    }

    $playniteLogPath = Join-Path $HostUserDataDir 'playnite.log'
    $cefLogPath = Join-Path $HostUserDataDir 'cef.log'
    $playniteTail = @()
    $cefTail = @()
    if (Test-Path -LiteralPath $playniteLogPath -PathType Leaf) {
        $playniteTail = @(Get-Content -LiteralPath $playniteLogPath -Tail 200 -ErrorAction SilentlyContinue)
    }
    if (Test-Path -LiteralPath $cefLogPath -PathType Leaf) {
        $cefTail = @(Get-Content -LiteralPath $cefLogPath -Tail 200 -ErrorAction SilentlyContinue)
    }

    $cefMatches = @($cefTail | Where-Object { $_ -match 'platform_channel|FATAL|Access denied|拒绝访问|0x5' })
    $playniteMatches = @($playniteTail | Where-Object { $_ -match 'Application started|MainWindow|WindowFactory' })
    if ($cefMatches.Count -eq 0 -and $playniteMatches.Count -eq 0) {
        return $null
    }

    $classification = 'host-exited-before-main-window'
    if ($cefMatches | Where-Object { $_ -match 'platform_channel|Access denied|拒绝访问|0x5' }) {
        $classification = 'cef-startup-access-denied-before-main-window'
    }

    return [ordered]@{
        Scenario = 'real-host-startup'
        EvidenceSource = 'RealPlaynite'
        Classification = $classification
        ProcessState = $processState
        ProcessId = $StartedProcess.Id
        HostUserDataDir = $HostUserDataDir
        PlayniteLog = $playniteLogPath
        CefLog = $cefLogPath
        PlayniteLogMatches = @($playniteMatches | Select-Object -Last 20)
        CefLogMatches = @($cefMatches | Select-Object -Last 20)
        ObservedUtc = (Get-Date).ToUniversalTime().ToString('o')
        VisualEvidenceCaptured = $false
        CountsAsVisualPass = $false
    }
}

function Write-RealHostStartupBlocker {
    param([object]$Blocker)

    $path = Join-Path $Output 'host-startup-blocker.json'
    $Blocker | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $path -Encoding UTF8
    Write-Warning "Detected real-host startup blocker: $($Blocker.Classification). Evidence: $path"
}

if (-not ('GscTopLevelWindowProbe' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class GscTopLevelWindowProbe
{
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int count);

    public static object[] Enumerate(uint[] processIds)
    {
        var windows = new List<object>();
        if (processIds == null || processIds.Length == 0)
        {
            return windows.ToArray();
        }

        EnumWindows((hWnd, lParam) =>
        {
            uint processId;
            GetWindowThreadProcessId(hWnd, out processId);
            if (Array.IndexOf(processIds, processId) < 0)
            {
                return true;
            }

            var title = new StringBuilder(512);
            var className = new StringBuilder(256);
            GetWindowText(hWnd, title, title.Capacity);
            GetClassName(hWnd, className, className.Capacity);
            windows.Add(new
            {
                Handle = hWnd.ToInt64(),
                HandleHex = "0x" + hWnd.ToInt64().ToString("X"),
                ProcessId = processId,
                IsVisible = IsWindowVisible(hWnd),
                Title = title.ToString(),
                ClassName = className.ToString()
            });
            return true;
        }, IntPtr.Zero);

        return windows.ToArray();
    }
}
"@
}

function Get-PlayniteProcessSnapshot {
    return @(
        Get-Process -Name 'Playnite.DesktopApp' -ErrorAction SilentlyContinue |
            ForEach-Object {
                $process = $_
                try {
                    $process.Refresh()
                    $mainWindowHandle = [Int64]$process.MainWindowHandle
                    [ordered]@{
                        ProcessId = $process.Id
                        ProcessName = $process.ProcessName
                        HasExited = [bool]$process.HasExited
                        MainWindowHandle = $mainWindowHandle
                        MainWindowHandleHex = ('0x{0:X}' -f $mainWindowHandle)
                        MainWindowTitle = [string]$process.MainWindowTitle
                    }
                }
                catch {
                    [ordered]@{
                        ProcessId = $process.Id
                        ProcessName = $process.ProcessName
                        HasExited = $true
                        MainWindowHandle = 0
                        MainWindowHandleHex = '0x0'
                        MainWindowTitle = ''
                        ProbeError = $_.Exception.Message
                    }
                }
            }
    )
}

function Write-RealHostWindowExposure {
    param(
        [bool]$SidebarAutomationFound,
        [object]$UiAutomationProbe
    )

    $processSnapshots = @(Get-PlayniteProcessSnapshot)
    $topLevelWindows = @()
    if ($processSnapshots.Count -gt 0) {
        $processIds = @($processSnapshots | ForEach-Object { [uint32]$_.ProcessId })
        $topLevelWindows = @([GscTopLevelWindowProbe]::Enumerate($processIds))
    }

    $classification = 'playnite-process-not-observed'
    if ($processSnapshots.Count -gt 0 -and $topLevelWindows.Count -eq 0) {
        $classification = 'playnite-process-without-top-level-window'
    }
    elseif ($topLevelWindows.Count -gt 0 -and -not $SidebarAutomationFound) {
        $classification = 'top-level-window-observed-ui-automation-not-confirmed'
    }
    elseif ($SidebarAutomationFound) {
        $classification = 'sidebar-automation-found-window-exposure-captured'
    }

    $evidence = [ordered]@{
        Scenario = 'real-host-window-exposure'
        EvidenceSource = 'RealPlaynite'
        Classification = $classification
        ObservedUtc = (Get-Date).ToUniversalTime().ToString('o')
        OutputRoot = $Output
        UserDataMode = if ([string]::IsNullOrWhiteSpace($UserDataDir)) { 'current-user-data' } else { 'isolated-user-data' }
        PlayniteExecutable = $PlayniteExecutable
        StartedProcessId = if ($null -eq $startedPlayniteProcess) { $null } else { $startedPlayniteProcess.Id }
        UiAutomationProbeSeconds = if ($null -eq $UiAutomationProbe) { 60 } else { $UiAutomationProbe.ProbeSeconds }
        SidebarAutomationFound = $SidebarAutomationFound
        UiAutomation = $UiAutomationProbe
        ProcessSnapshots = $processSnapshots
        TopLevelWindows = $topLevelWindows
        MainWindowHandleNonZero = @($processSnapshots | Where-Object { $_.MainWindowHandle -ne 0 }).Count
        TopLevelWindowCount = $topLevelWindows.Count
        VisualEvidenceCaptured = $false
        CountsAsVisualPass = $false
    }
    $path = Join-Path $Output 'host-window-exposure.json'
    $evidence | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $path -Encoding UTF8
    Write-Warning "Real-host window exposure evidence: $classification. Evidence: $path"
    return $evidence
}

function Get-PlayniteUiAutomationCandidates {
    $processSnapshots = @(Get-PlayniteProcessSnapshot)
    $processIds = @($processSnapshots | ForEach-Object { [uint32]$_.ProcessId })
    $topLevelWindows = @()
    if ($processSnapshots.Count -gt 0) {
        $topLevelWindows = @([GscTopLevelWindowProbe]::Enumerate($processIds))
    }

    $knownHandles = @{}
    $candidates = New-Object 'System.Collections.Generic.List[object]'
    foreach ($window in $topLevelWindows) {
        if ($null -eq $window -or [Int64]$window.Handle -eq 0) {
            continue
        }
        $handle = [Int64]$window.Handle
        if ($knownHandles.ContainsKey($handle)) {
            continue
        }
        $knownHandles[$handle] = $true
        $candidates.Add([ordered]@{
                Handle = $handle
                HandleHex = [string]$window.HandleHex
                ProcessId = [uint32]$window.ProcessId
                IsVisible = [bool]$window.IsVisible
                Title = [string]$window.Title
                ClassName = [string]$window.ClassName
                Source = 'win32-top-level-enumeration'
            })
    }

    # Keep the historical MainWindowHandle path as a candidate even when the host
    # does not expose it through EnumWindows during the same polling interval.
    foreach ($process in @($processSnapshots | Where-Object { $_.MainWindowHandle -ne 0 })) {
        $handle = [Int64]$process.MainWindowHandle
        if ($knownHandles.ContainsKey($handle)) {
            continue
        }
        $knownHandles[$handle] = $true
        $candidates.Add([ordered]@{
                Handle = $handle
                HandleHex = [string]$process.MainWindowHandleHex
                ProcessId = [uint32]$process.ProcessId
                IsVisible = $true
                Title = [string]$process.MainWindowTitle
                ClassName = ''
                Source = 'process-main-window-handle'
            })
    }

    return [ordered]@{
        ProcessSnapshots = $processSnapshots
        TopLevelWindows = $topLevelWindows
        Candidates = @($candidates.ToArray())
    }
}

function Invoke-GameSaveCenterSidebar {
    Add-Type -AssemblyName UIAutomationClient
    Add-Type -AssemblyName UIAutomationTypes
    Add-Type -AssemblyName System.Windows.Forms
    $deadline = (Get-Date).AddSeconds(60)
    $attempts = 0
    $lastCandidateWindows = @()
    $lastMatchedWindows = @()
    while ((Get-Date) -lt $deadline) {
        $attempts++
        $candidateSnapshot = Get-PlayniteUiAutomationCandidates
        $windowResults = New-Object 'System.Collections.Generic.List[object]'
        $matchedWindows = New-Object 'System.Collections.Generic.List[object]'
        foreach ($candidate in @($candidateSnapshot.Candidates)) {
            if (($SeedHistoryFixture -or $null -ne $startedPlayniteProcess) -and ($null -eq $startedPlayniteProcess -or
                $candidate.ProcessId -ne $runnerMetadata.PlayniteLaunch.ProcessId -or
                -not $candidate.IsVisible)) { continue }
            $windowResult = [ordered]@{
                Handle = [Int64]$candidate.Handle
                HandleHex = [string]$candidate.HandleHex
                ProcessId = [uint32]$candidate.ProcessId
                IsVisible = [bool]$candidate.IsVisible
                Title = [string]$candidate.Title
                ClassName = [string]$candidate.ClassName
                Source = [string]$candidate.Source
                AutomationRootFound = $false
                SidebarElementFound = $false
            }
            $window = $null
            try {
                $window = [System.Windows.Automation.AutomationElement]::FromHandle(
                    [IntPtr]$candidate.Handle)
                if ($null -ne $window) {
                    $windowResult.AutomationRootFound = $true
                    $windowResult.AutomationRootName = [string]$window.Current.Name
                    $windowResult.AutomationRootControlType = [string]$window.Current.ControlType.ProgrammaticName
                }
            }
            catch {
                $windowResult.AutomationError = $_.Exception.Message
            }
            if ($null -eq $window) {
                $windowResults.Add($windowResult)
                continue
            }

            $condition = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::NameProperty,
                'GameSaveCenter')
            # Playnite's icon-only sidebar button exposes its title as HelpText.
            if ($null -ne $startedPlayniteProcess) {
                $condition = [System.Windows.Automation.AndCondition]::new(
                    [System.Windows.Automation.PropertyCondition]::new(
                        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                        [System.Windows.Automation.ControlType]::Button),
                    [System.Windows.Automation.PropertyCondition]::new(
                        [System.Windows.Automation.AutomationElement]::IsOffscreenProperty, $false),
                    [System.Windows.Automation.OrCondition]::new($condition,
                        [System.Windows.Automation.PropertyCondition]::new(
                            [System.Windows.Automation.AutomationElement]::HelpTextProperty, 'GameSaveCenter')))
            }
            $item = $null
            try {
                $item = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
            }
            catch {
                $windowResult.AutomationError = $_.Exception.Message
            }
            if ($item) {
                $windowResult.SidebarElementFound = $true
                $windowResult.SidebarElementControlType = [string]$item.Current.ControlType.ProgrammaticName
                $windowResult.SidebarElementName = [string]$item.Current.Name
                $windowResult.SidebarElementHelpText = [string]$item.Current.HelpText
                $matchedWindows.Add($windowResult)
                $invoke = $null
                try { $invoke = $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern) } catch { }
                if ($invoke) {
                    $invoke.Invoke()
                    Write-Host 'Clicked GameSaveCenter sidebar item' -ForegroundColor Green
                    $windowResult.Action = 'invoke'
                    $windowResults.Add($windowResult)
                    return [pscustomobject]@{
                        Found = $true
                        Action = 'invoke'
                        Attempts = $attempts
                        ProbeSeconds = 60
                        CandidateWindows = @($windowResults.ToArray())
                        MatchedWindows = @($matchedWindows.ToArray())
                        ProcessSnapshots = @($candidateSnapshot.ProcessSnapshots)
                        TopLevelWindows = @($candidateSnapshot.TopLevelWindows)
                    }
                }
                $select = $null
                try { $select = $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern) } catch { }
                if ($select) {
                    $select.Select()
                    Write-Host 'Selected GameSaveCenter sidebar item' -ForegroundColor Green
                    $windowResult.Action = 'select'
                    $windowResults.Add($windowResult)
                    return [pscustomobject]@{
                        Found = $true
                        Action = 'select'
                        Attempts = $attempts
                        ProbeSeconds = 60
                        CandidateWindows = @($windowResults.ToArray())
                        MatchedWindows = @($matchedWindows.ToArray())
                        ProcessSnapshots = @($candidateSnapshot.ProcessSnapshots)
                        TopLevelWindows = @($candidateSnapshot.TopLevelWindows)
                    }
                }
                if ($SeedHistoryFixture -or $null -ne $startedPlayniteProcess) {
                    $windowResult.Action = 'no-safe-automation-pattern'
                    $windowResults.Add($windowResult)
                    continue
                }
                try {
                    $item.SetFocus()
                    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
                    Write-Host 'Focused GameSaveCenter sidebar item' -ForegroundColor Green
                    $windowResult.Action = 'focus-enter'
                    $windowResults.Add($windowResult)
                    return [pscustomobject]@{
                        Found = $true
                        Action = 'focus-enter'
                        Attempts = $attempts
                        ProbeSeconds = 60
                        CandidateWindows = @($windowResults.ToArray())
                        MatchedWindows = @($matchedWindows.ToArray())
                        ProcessSnapshots = @($candidateSnapshot.ProcessSnapshots)
                        TopLevelWindows = @($candidateSnapshot.TopLevelWindows)
                    }
                }
                catch {
                    $windowResult.ActionError = $_.Exception.Message
                }
            }
            $windowResults.Add($windowResult)
        }

        $lastCandidateWindows = @($windowResults.ToArray())
        $lastMatchedWindows = @($matchedWindows.ToArray())
        Start-Sleep -Seconds 2
    }
    Write-Warning 'Could not locate GameSaveCenter sidebar item via UI Automation.'
    return [pscustomobject]@{
        Found = $false
        Action = 'not-found'
        Attempts = $attempts
        ProbeSeconds = 60
        CandidateWindows = $lastCandidateWindows
        MatchedWindows = $lastMatchedWindows
    }
}

$sidebarProbe = Invoke-GameSaveCenterSidebar
$sidebarAutomationFound = [bool]$sidebarProbe.Found
Write-RealHostWindowExposure -SidebarAutomationFound $sidebarAutomationFound -UiAutomationProbe $sidebarProbe | Out-Null

$summary = Join-Path $Output 'summary.json'
$startupBlocker = Get-RealHostStartupBlocker -HostUserDataDir $UserDataDir -StartedProcess $startedPlayniteProcess
if ($startupBlocker) {
    Write-RealHostStartupBlocker -Blocker $startupBlocker
}
if ($null -eq $startupBlocker) {
    $deadlineSeconds = if ($SeedHistoryFixture) { 150 } else { 90 }
    Write-Host "[WAITING] 等待隔离 Playnite 的 DashboardView 验收报告；超时：$deadlineSeconds 秒。" -ForegroundColor Yellow
    $deadline = (Get-Date).AddSeconds($deadlineSeconds)
    while (-not (Test-Path -LiteralPath $summary)) {
        if ((Get-Date) -gt $deadline) {
            Write-Warning "Timed out waiting for $summary. Check Playnite extension logs."
            break
        }
        Start-Sleep -Seconds 2
        $startupBlocker = Get-RealHostStartupBlocker -HostUserDataDir $UserDataDir -StartedProcess $startedPlayniteProcess
        if ($startupBlocker) {
            Write-RealHostStartupBlocker -Blocker $startupBlocker
        }
    }
}

if ($SeedHistoryFixture) {
    $status = 'not-verified'
    try {
        $startedPlayniteProcess.Refresh()
        if ($startedPlayniteProcess.HasExited) { throw '验收进程已离开。' }
        $stopIdentity = Get-GscPlayniteProcessStartEvidence -StartedProcess $startedPlayniteProcess `
            -ExpectedExecutable $PlayniteExecutable -ExpectedUserDataDir $UserDataDir
        if ($stopIdentity.ProcessId -ne $runnerMetadata.PlayniteLaunch.ProcessId) { throw '验收进程身份已变。' }
        $shutdownArgs = '--shutdown --userdatadir "{0}"' -f $UserDataDir
        $stop = Start-Process -FilePath $PlayniteExecutable -WorkingDirectory (Split-Path -Parent $PlayniteExecutable) `
            -ArgumentList $shutdownArgs -PassThru
        if (-not $stop.WaitForExit(15000) -or $stop.ExitCode -ne 0 -or -not $startedPlayniteProcess.WaitForExit(15000)) {
            throw '隔离 Playnite 未按时正常退出；不强制关闭。'
        }
        $status = 'graceful'
    }
    catch {
        Write-Warning $_.Exception.Message
        $status = 'not-verified: ' + $_.Exception.Message
    }
    $runnerMetadata.HistoryFixtureShutdown = $status
    $runnerMetadata | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $Output 'runner-metadata.json') -Encoding UTF8
}

function Save-HostedHistoryFailureLogTails {
    # These synthetic runner logs may be uploaded in a public repo. Never read or
    # export any default Playnite path, user profile, config, or complete log tree.
    if (-not $SeedHistoryFixture -or $env:GITHUB_ACTIONS -ne 'true' -or
        $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_REPOSITORY -ne 'Nikilua/GameSaveCenter' -or
        $env:GITHUB_HEAD_REF -ne 'dot/ui-blueprint-20261215') { return }
    try {
        $profile = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path $UserDataDir -ScopeRootName '.tmp'
        if ($fixtureProfileMarker.CreatedBy -ne 'blueprint-host-ci' -or
            -not [string]::Equals($fixtureProfileMarker.ProfilePath, $profile, [StringComparison]::OrdinalIgnoreCase)) { return }
        $logDir = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path (Join-Path $Output 'host-failure-logs') -ScopeRootName 'artifacts'
        if (Test-Path -LiteralPath $logDir) { return }
        New-Item -ItemType Directory -Path $logDir | Out-Null
        $entries = @(
            @{ Input = 'playnite.log'; Output = 'playnite.tail.txt' },
            @{ Input = 'extensions.log'; Output = 'extensions.tail.txt' },
            @{ Input = 'cef.log'; Output = 'cef.tail.txt' },
            @{ Input = 'GameSaveCenter/Logs/worker-launch.log'; Output = 'worker-launch.tail.txt' }
        )
        foreach ($entry in $entries) {
            try {
                # This rejects symlinks/junctions for the leaf and its ancestors.
                $source = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path (Join-Path $profile $entry.Input) -ScopeRootName '.tmp'
                if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { continue }
                $tail = (Get-Content -LiteralPath $source -Tail 400 -ErrorAction Stop) -join "`n"
                if ($tail.Length -gt 120000) { $tail = $tail.Substring($tail.Length - 120000) }
                $tail | Set-Content -LiteralPath (Join-Path $logDir $entry.Output) -Encoding UTF8
            }
            catch {
                Write-Warning "Unable to preserve isolated audit log $($entry.Input): $($_.Exception.Message)"
            }
        }
    }
    catch {
        Write-Warning "Unable to archive isolated hosted logs: $($_.Exception.Message)"
    }
}

$zip = Join-Path $artifactsRoot 'GameSaveCenter-ui-host-audit.zip'
if (-not (Test-Path -LiteralPath $summary -PathType Leaf)) {
    Save-HostedHistoryFailureLogTails
    Write-Host "[PARTIAL] 未捕获真实 Embedded Dashboard。已生成 Controlled Host evidence，但它不是实际插件视觉真值。" -ForegroundColor Yellow
    Write-Host "Output: $Output"
    exit 2
}

try {
    $summaryJson = Get-Content -LiteralPath $summary -Raw | ConvertFrom-Json
}
catch {
    Save-HostedHistoryFailureLogTails
    throw
}
if ($HistoryVisualArtMode -and $summaryJson.EmbeddedDashboardCaptured) {
    $observed = @()
    try {
        $artEvidence = Join-Path $Output 'history-fixture-embedded/v1-art-observations.json'
        $directory = Split-Path -Parent $artEvidence
        $observed = @(Get-Content -LiteralPath $artEvidence -Raw -Encoding UTF8 | ConvertFrom-Json)
        $invalid = @($observed | Where-Object {
            $_.Status -cne 'verified' -or $_.Mode -cne $HistoryVisualArtMode -or $_.Commit -ne $commit -or
                $_.Image -notmatch '^B7-[0-9]+x[0-9]+-requested-details-open\.png$' -or
                -not (Test-Path -LiteralPath (Join-Path $directory $_.Image) -PathType Leaf)
        })
        if ($observed.Count -ne 4 -or $invalid.Count -gt 0 -or
            @($observed | Where-Object RequestedSizeMatched).Count -lt 1 -or
            $runnerMetadata.SyntheticLibrary.HistoryFixture -cne 'seeded' -or
            $runnerMetadata.HistoryFixtureShutdown -cne 'graceful') {
            throw '四组历史图片、真实选择及隔离宿主退出未完整验证。实际尺寸偏差仍须逐项单独判断。'
        }
    }
    catch {
        Save-HostedHistoryFailureLogTails
        Write-Warning "Hosted history art fixture not verified: $($_.Exception.Message)"
        exit 2
    }
}
if ($SeedMediaFixture -and $summaryJson.EmbeddedDashboardCaptured) {
    $observed = @()
    $wideMediaInteractionVerified = $true
    $requiresWideMediaInteraction = $env:GSC_BLUEPRINT_STAGE -ceq 'after-wide'
    if ($requiresWideMediaInteraction) { $wideMediaInteractionVerified = $false }
    try {
        $routeEvidence = Join-Path $Output 'workspaces-p2-embedded/workspace-captures.json'
        $routeRows = Get-Content -LiteralPath $routeEvidence -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($route in 'media', 'inbox') {
            if (@($routeRows | Where-Object {
                $_.Route -ceq $route -and $_.Commit -eq $commit -and $_.MediaFixture.Status -ceq 'verified' -and
                    $_.Image -match '^(media|inbox)-[0-9]+x[0-9]+-requested\.png$' -and
                    (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $routeEvidence) $_.Image) -PathType Leaf)
            }).Count -gt 0) { $observed += $route }
        }
        if ($requiresWideMediaInteraction) {
            $wideMediaInteractionVerified = $true
            foreach ($target in @(@{ Width = 1600; Height = 900 }, @{ Width = 1280; Height = 800 })) {
                $probe = @($routeRows | Where-Object {
                    $_.Route -ceq 'media' -and $_.Commit -eq $commit -and
                    $_.Requested.Width -eq $target.Width -and $_.Requested.Height -eq $target.Height -and
                    $_.Status -ceq 'captured-exact-content-size' -and $_.FixtureGameSelected -eq $true -and
                    $_.MediaFixture.Status -ceq 'verified' -and $_.MediaFixture.Interaction.Status -ceq 'verified' -and
                    $_.Image -ceq "media-$($target.Width)x$($target.Height)-requested.png" -and
                    (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $routeEvidence) $_.Image) -PathType Leaf)
                })
                if ($probe.Count -ne 1) {
                    $wideMediaInteractionVerified = $false
                    Write-Warning "实际宽窗媒体交互未通过：$($target.Width)x$($target.Height)；独立原图或只读阶段证据不能替代交互。"
                }
            }
        }
    }
    catch {
        if ($requiresWideMediaInteraction) { $wideMediaInteractionVerified = $false }
        Write-Warning "Hosted media route evidence unavailable: $($_.Exception.Message)"
    }
    $runnerMetadata.SyntheticLibrary.MediaVerifiedRoutes = $observed
    if ($requiresWideMediaInteraction) { $runnerMetadata.SyntheticLibrary.WideMediaInteractionVerified = $wideMediaInteractionVerified }
    $runnerMetadata | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $Output 'runner-metadata.json') -Encoding UTF8
    if ($runnerMetadata.SyntheticLibrary.MediaFixture -cne 'verified-private-worker-ipc' -or
        $observed.Count -ne 2 -or -not $wideMediaInteractionVerified -or $runnerMetadata.HistoryFixtureShutdown -cne 'graceful') {
        Save-HostedHistoryFailureLogTails
        Write-Warning '带数据媒体补验未完成；请检查 Worker、实际媒体行及可见缩略证据。'
        exit 2
    }
}
if ($summaryJson.EmbeddedDashboardCaptured) {
    Write-Host "[OK] Embedded Playnite Dashboard captured." -ForegroundColor Green
    Write-Host "Real host audit output: $Output" -ForegroundColor Green
    Write-Host "ZIP: $zip"
    exit 0
}

Save-HostedHistoryFailureLogTails
Write-Host "[PARTIAL] 未捕获真实 Embedded Dashboard（EmbeddedDashboardCaptured=false）。Controlled Host evidence 已生成，但不是真实插件视觉真值。" -ForegroundColor Yellow
Write-Host "Output: $Output"
Write-Host "ZIP: $zip"
exit 2
