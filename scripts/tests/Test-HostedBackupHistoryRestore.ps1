[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$PlayniteArchive,
    [Parameter(Mandatory = $true)][string]$LudusaviArchive,
    [Parameter(Mandatory = $true)][string]$PackageDirectory,
    [switch]$Round3SavePaths,
    [switch]$Round3Settings,
    [switch]$Round3DualRestore,
    [switch]$Round3ColdProcess,
    [switch]$Round4EqualCurrentRestore
)

$ErrorActionPreference = 'Stop'
if (@($Round3SavePaths, $Round3Settings, $Round3DualRestore, $Round3ColdProcess, $Round4EqualCurrentRestore).Where({ $_ }).Count -gt 1) { throw 'Select exactly one hosted fixture.' }
$round3Phases = $Round3SavePaths -or $Round3Settings
$dualNative = $Round3DualRestore -or $Round4EqualCurrentRestore
if (-not $IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or
    $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_REPOSITORY -ne 'Nikilua/GameSaveCenter') {
    throw 'Only the project on ephemeral GitHub-hosted Windows may run this smoke.'
}
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if ($root -ne [IO.Path]::GetFullPath($env:GITHUB_WORKSPACE)) { throw 'Unexpected checkout root.' }
. (Join-Path $root 'scripts/PlayniteHostIsolation.ps1')
Assert-GscNoActivePlayniteProcesses -Processes @(Get-GscPlayniteConflictingProcesses)
Assert-GscProcessCommandLineInspectionAvailable
$commit = (& git -C $root rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $commit -notmatch '^[0-9a-f]{40}$') { throw 'No exact Git identity.' }
$trackedChanges = (& git -C $root status --porcelain --untracked-files=no)
if ($LASTEXITCODE -ne 0 -or $trackedChanges) { throw 'The verification requires a clean tracked checkout.' }
if ($round3Phases -or $dualNative -or $Round3ColdProcess) {
    if ($env:GITHUB_EVENT_NAME -ne 'pull_request' -or $env:GITHUB_HEAD_REF -ne 'dot/ui-blueprint-20261215' -or
        $env:GITHUB_BASE_REF -ne 'main' -or (-not (Test-Path -LiteralPath $env:GITHUB_EVENT_PATH -PathType Leaf))) {
        throw 'Hosted fixtures may only run on the existing same-repository acceptance PR.'
    }
    $event = Get-Content -LiteralPath $env:GITHUB_EVENT_PATH -Raw | ConvertFrom-Json
    if ($event.pull_request.head.repo.full_name -ne $env:GITHUB_REPOSITORY -or $event.pull_request.head.sha -ne $commit) {
        throw 'Wrong PR or checkout for the hosted fixture.'
    }
}

$package = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path $PackageDirectory -ScopeRootName 'artifacts'
Assert-GscNoReparsePointsUnderPath -Path $package
$pluginId = '66e9f2d7-67bb-43ef-b62a-b8e60734fcec'
if (-not (Select-String -Quiet -LiteralPath (Join-Path $package 'extension.yaml') -Pattern "^Id:\s*$pluginId\s*$")) { throw 'Package manifest ID mismatch.' }
foreach ($relative in 'GameSaveCenter.Playnite.dll', 'Worker/GameSaveCenter.Worker.dll') {
    $assembly = Get-Item -LiteralPath (Join-Path $package $relative)
    if (-not ([string]$assembly.VersionInfo.ProductVersion).EndsWith("+$commit", [StringComparison]::OrdinalIgnoreCase)) {
        throw "$relative does not identify this checkout."
    }
}
foreach ($asset in @(
    @{ Path = $PlayniteArchive; Hash = '402dc4a4b818b1ebbee4f571f81585bb6bbf8e17f817c1012cded0b3d1cc565f' },
    @{ Path = $LudusaviArchive; Hash = 'f47a8ad8c708f01d2eb124704973beffab205e292f5287a10fc4a101f8d68706' }
)) {
    if ((Get-FileHash -LiteralPath $asset.Path -Algorithm SHA256).Hash -ne $asset.Hash) { throw 'An official input archive failed its pinned SHA-256.' }
}

$run = [Guid]::NewGuid()
$runKey = $run.ToString('N')
$runId = $run.ToString('D')
$temp = (New-Item -ItemType Directory -Force -Path (Join-Path $root '.tmp')).FullName
$profile = Join-Path $temp "backup-smoke-$runKey"
$marker = Initialize-GscIsolatedPlayniteProfile -RepositoryRoot $root -UserDataDir $profile -CreatedBy 'backup-smoke-ci'
if (-not $marker.Created) { throw 'Not a fresh profile.' }
$profile = $marker.Path
if ($Round4EqualCurrentRestore -or $Round3ColdProcess -or (-not ($round3Phases -or $dualNative -or $Round3ColdProcess))) {
    # Ordinary, equal-current and cold probes inspect the empty archive before Worker startup is guaranteed.
    # Seed only the archive directory of this one disposable, already marked run.
    $expectedProfile = [IO.Path]::GetFullPath((Join-Path $root ".tmp/backup-smoke-$runKey"))
    $expectedMarker = [IO.Path]::GetFullPath((Join-Path $expectedProfile '.gsc-playnite-audit-profile.json'))
    if (-not [string]::Equals($profile, $expectedProfile, [StringComparison]::OrdinalIgnoreCase) -or
        -not [string]::Equals($marker.MarkerPath, $expectedMarker, [StringComparison]::OrdinalIgnoreCase) -or
        [System.Management.Automation.WildcardPattern]::ContainsWildcardCharacters($profile)) {
        throw 'Refusing to seed an unverified fixture archive profile.'
    }
    $verifiedMarker = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path $expectedMarker -ScopeRootName '.tmp'
    Assert-GscNoReparsePointsUnderPath -Path $profile
    $profileProof = Get-Content -LiteralPath $verifiedMarker -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($profileProof.SchemaVersion -ne 2 -or $profileProof.CreatedBy -cne 'backup-smoke-ci' -or
        $profileProof.ProfileId -ne $marker.ProfileId -or $profileProof.ProfilePath -ne $expectedProfile -or
        $profileProof.RepositoryRoot -ne $root) {
        throw 'Refusing to seed an unverified fixture archive profile.'
    }
    $fixtureArchives = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path (Join-Path $profile 'fixture-saves') -ScopeRootName '.tmp'
    if (@([IO.Directory]::GetFileSystemEntries($profile) | Where-Object { [IO.Path]::GetFileName($_) -ieq 'fixture-saves' }).Count -ne 0) {
        throw 'Refusing to reuse a pre-existing fixture archive path.'
    }
    $createdArchive = New-Item -ItemType Directory -Path $profile -Name 'fixture-saves'
    Assert-GscNoReparsePointsUnderPath -Path $profile
    if ($createdArchive.FullName -ne $fixtureArchives -or [IO.Directory]::GetFileSystemEntries($fixtureArchives).Length -ne 0) {
        throw 'The verified fixture archive directory must be new and empty.'
    }
}
$artifactPrefix = if ($Round3Settings) { 'round3-settings' } elseif ($Round3SavePaths) { 'round3-path' } elseif ($Round4EqualCurrentRestore) { 'round4-equal-restore' } elseif ($Round3DualRestore) { 'round3-dual-restore' } elseif ($Round3ColdProcess) { 'round3-cold-process' } else { 'backup-smoke' }
$evidence = (New-Item -ItemType Directory -Path (Join-Path $root "artifacts/$artifactPrefix-$runKey")).FullName
$evidence = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path $evidence -ScopeRootName 'artifacts'
$staged = Join-Path $profile 'portable-host'
& (Get-Command 7z.exe -CommandType Application).Source x $PlayniteArchive "-o$staged" -y | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Failed to extract pinned Playnite 10.56.' }
$lud = Join-Path $profile 'ludusavi'
Expand-Archive -LiteralPath $LudusaviArchive -DestinationPath $lud
Assert-GscNoReparsePointsUnderPath -Path $profile
$executables = @(Get-ChildItem -LiteralPath $staged -Recurse -File -Filter 'Playnite.DesktopApp.exe')
if ($executables.Count -ne 1) { throw 'Ambiguous portable Playnite executable.' }
$exe = Assert-GscPlayniteExecutable -PlayniteExecutable $executables[0].FullName
$ludExe = (Get-Item -LiteralPath (Join-Path $lud 'ludusavi.exe')).FullName
$mainCfg = @{
    FirstTimeWizardComplete = $true
    DatabasePath = Join-Path $profile 'library'
    AutoBackupEnabled = $false
    CheckForProgramUpdates = 3
    CheckForAddonUpdates = 3
    CheckForLibraryUpdates = 0
    CheckForEmulatedLibraryUpdates = 0
}
Assert-GscPlayniteProfileDatabaseIsolation -UserDataDir $profile -Configuration ([pscustomobject]$mainCfg) | Out-Null
$mainCfg | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $profile 'config.json') -Encoding utf8NoBOM
$seed = (New-Item -ItemType Directory -Path (Join-Path $profile 'audit-fixtures')).FullName
$a = (New-Item -ItemType Directory -Path (Join-Path $profile 'source-a')).FullName
$b = (New-Item -ItemType Directory -Path (Join-Path $profile 'source-b')).FullName
$workerData = (New-Item -ItemType Directory -Path (Join-Path $profile 'GameSaveCenter')).FullName
$gameA = Join-Path $a 'slot.sav'
$gameB = Join-Path $b 'excluded.sav'
'synthetic original A' | Set-Content -LiteralPath $gameA -Encoding utf8NoBOM -NoNewline
'synthetic other game B' | Set-Content -LiteralPath $gameB -Encoding utf8NoBOM -NoNewline
$nativeTargets = @($gameA.Replace('\','/'))
if ($dualNative) {
    $z = (New-Item -ItemType Directory -Path (Join-Path $profile 'source-z')).FullName
    $gameZ = Join-Path $z 'slot.sav'
    'synthetic original Z distinct' | Set-Content -LiteralPath $gameZ -Encoding utf8NoBOM -NoNewline
    $nativeTargets += $gameZ.Replace('\','/')
    Assert-GscNoReparsePointsUnderPath -Path $profile
}
if ($Round3SavePaths) {
    $syntheticScanRoot = (New-Item -ItemType Directory -Path (Join-Path $profile 'scan-owned')).FullName
    $scanX = (New-Item -ItemType Directory -Path (Join-Path $syntheticScanRoot 'X')).FullName
    foreach ($index in 1..10) {
        "GSC isolated X payload $index" | Set-Content -LiteralPath (Join-Path $scanX "probe-$index.sav") -Encoding utf8NoBOM -NoNewline
    }
    Assert-GscNoReparsePointsUnderPath -Path $profile
}
New-Item -ItemType File -Path (Join-Path $lud 'ludusavi.portable') | Out-Null
'{}' | Set-Content -LiteralPath (Join-Path $lud 'manifest.yaml') -Encoding utf8NoBOM
@{
    release = @{ check = $false }
    manifest = @{ enable = $false; secondary = @() }
    roots = @()
    redirects = @()
    customGames = @(
        if (-not $round3Phases) {
            @{ name = 'GSC Audit Synthetic 001'; integration = 'extend'; files = $nativeTargets }
            @{ name = 'GSC Audit Synthetic 002'; integration = 'extend'; files = @($gameB.Replace('\','/')) }
        }
    )
} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $lud 'config.yaml') -Encoding utf8NoBOM
$version = 'not-run-in-settings-fixture'
if (-not $Round3Settings) {
    $version = (& $ludExe --version | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $version -ne 'ludusavi 0.31.0') { throw 'Unexpected Ludusavi version.' }
    $located = (& $ludExe --no-manifest-update config path | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or [IO.Path]::GetFullPath($located) -ne (Join-Path $lud 'config.yaml')) {
        throw 'Ludusavi did not use the isolated portable configuration.'
    }
}
if (-not $round3Phases) {
    $found = (& $ludExe --no-manifest-update find --api 'GSC Audit Synthetic 001' | Out-String | ConvertFrom-Json)
    if ($LASTEXITCODE -ne 0 -or -not $found.games.'GSC Audit Synthetic 001') { throw 'The portable CLI did not resolve the synthetic game.' }
}
if ($Round4EqualCurrentRestore) {
    $bOutput = & $ludExe --no-manifest-update find --api --multiple --backup --steam-id '2147483647' 2> (Join-Path $seed 'unmatched-b-stderr.txt')
    $bExit = $LASTEXITCODE
    $bMatch = $bOutput | Out-String | ConvertFrom-Json -AsHashtable
    if ($bExit -ne 1 -or $bMatch.games -isnot [Collections.IDictionary] -or $bMatch.games.Count -ne 0 -or
        @($bMatch.errors.unknownGames).Count -ne 1 -or $bMatch.errors.unknownGames[0] -ne '2147483647') {
        throw 'The pinned CLI did not specifically reject the separate synthetic Steam ID.'
    }
}
if ($dualNative) {
    $previewArgs = @('--no-manifest-update', 'backup', '--preview', '--api', '--no-cloud-sync',
        '--path', (Join-Path $profile 'fixture-saves'), 'GSC Audit Synthetic 001')
    $preview = (& $ludExe @previewArgs | Out-String | ConvertFrom-Json -AsHashtable)
    if ($LASTEXITCODE -ne 0 -or $preview.errors.someGamesFailed -or $preview.games.Count -ne 1) {
        throw 'The pinned portable CLI could not preview only the synthetic two-directory game.'
    }
    $previewPaths = @($preview.games['GSC Audit Synthetic 001'].files.Keys | ForEach-Object { [IO.Path]::GetFullPath($_) })
    if ($previewPaths.Count -ne 2 -or $gameA -notin $previewPaths -or $gameZ -notin $previewPaths) {
        throw 'The synthetic two-directory CLI scope did not match exactly.'
    }
}

$installed = (New-Item -ItemType Directory -Path (Join-Path $profile "Extensions/GameSaveCenter_$pluginId") -Force).FullName
Get-ChildItem -LiteralPath $package -Force | Copy-Item -Destination $installed -Recurse -Force
$worker = Join-Path $installed 'Worker/GameSaveCenter.Worker.exe'
$pluginConfig = (New-Item -ItemType Directory -Path (Join-Path $profile "ExtensionsData/$pluginId") -Force).FullName
$settings = @{
    WorkerExecutable = $worker
    LudusaviExecutable = if ($Round3Settings) { '' } else { $ludExe }
    LudusaviBackupDirectory = Join-Path $profile 'fixture-saves'
    MediaArchiveDirectory = Join-Path $profile 'fixture-media'
    RcloneExecutable = ''
    RcloneDestination = ''
    EnableMediaSync = $false
    EnableSteamMedia = $false
    EnableXboxGameBarMedia = $false
    EnableWindowsScreenshotMedia = $false
    EnablePlatformAdjacentMedia = $false
    EnableCustomMedia = $false
    EnableCloudUpload = $false
    CloudUploadQueuePaused = $true
    EnableLocalMirror = $false
    EnableProcessDetection = $false
    EnableSessionSavePathDetection = $false
    HealthInspectionEnabled = $false
    OnboardingCompleted = $true
    EnableUiAnimations = $false
    BackupFormat = 1
    Compression = 'deflate'
    DifferentialBackupLimit = 0
    FullBackupLimit = 5
}
$settings | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $pluginConfig 'config.json') -Encoding utf8NoBOM
if ($Round3SavePaths) {
    # Child processes only; do not write this opt-in to a config file or a machine/user environment.
    $settings['IsolatedSavePathScanRoot'] = $syntheticScanRoot
}
$seeder = Join-Path $root 'tests/GameSaveCenter.Playnite.HostAuditSeeder'
$seederBuild = Join-Path $profile 'seeder-build'
Push-Location $root
try {
    & dotnet build (Join-Path $seeder 'GameSaveCenter.Playnite.HostAuditSeeder.csproj') -c Release -o $seederBuild "-p:GscBuildCommit=$commit"
    if ($LASTEXITCODE -ne 0) { throw 'The host-only seeder could not be built.' }
}
finally { Pop-Location }
$seederTarget = (New-Item -ItemType Directory -Path (Join-Path $profile 'Extensions/GameSaveCenter_AuditSeeder_9466c3cb-4c5d-4909-8334-21c608eeb309')).FullName
Copy-Item -LiteralPath (Join-Path $seederBuild 'GameSaveCenter.Playnite.HostAuditSeeder.dll') -Destination $seederTarget
Copy-Item -LiteralPath (Join-Path $seederBuild 'extension.yaml') -Destination $seederTarget

function New-PrivateProcessStartInfo([string]$Arguments) {
    $startInfo = [Diagnostics.ProcessStartInfo]::new($exe, $Arguments)
    $startInfo.WorkingDirectory = Split-Path -Parent $exe
    $startInfo.UseShellExecute = $false
    Configure-GscIsolatedPlayniteProcessEnvironment -ProcessStartInfo $startInfo -WorkerDataDirectory $workerData -PipeName $pipe -EventPipeName "$pipe.Events"
    foreach ($key in $settings.Keys) { $startInfo.EnvironmentVariables["GameSaveCenter__$key"] = [string]$settings[$key] }
    $startInfo.EnvironmentVariables['GSC_UI_AUDIT_PIPE_NAME'] = $pipe
    $startInfo.EnvironmentVariables['GSC_UI_AUDIT_EVENT_PIPE_NAME'] = "$pipe.Events"
    foreach ($name in 'GSC_ROUND3_COLD_PHASE', 'GSC_ROUND3_COLD_LAUNCH_ID', 'GSC_ROUND3_COLD_START_TICKS', 'GSC_ROUND4_EQUAL_RESTORE_PHASE', 'GSC_ROUND4_EQUAL_RESTORE_LAUNCH_ID') {
        $startInfo.EnvironmentVariables.Remove($name)
    }
    return $startInfo
}
$pipe = "GscBackupSmoke.$runKey"
$launch = New-PrivateProcessStartInfo (New-GscPlayniteUserDataArguments -UserDataDir $profile)
$launch.EnvironmentVariables['GSC_UI_AUDIT_SEED_DIRECTORY'] = $seed
$launch.EnvironmentVariables['GSC_UI_AUDIT_SEED_RUN_ID'] = $runId
$launch.EnvironmentVariables['GSC_UI_AUDIT_SEED_COUNT'] = '2'
$launch.EnvironmentVariables['GSC_BACKUP_SMOKE_RUN'] = $runId
$launch.EnvironmentVariables['GSC_BUILD_COMMIT'] = $commit
if ($dualNative) { $launch.EnvironmentVariables['GSC_ROUND3_DUAL_RESTORE_RUN'] = $runId }
$guard = [ordered]@{
    RunId = $runId; ProfileId = $marker.ProfileId; Commit = $commit
    ProductPluginSHA256 = (Get-FileHash -LiteralPath (Join-Path $installed 'GameSaveCenter.Playnite.dll')).Hash
    ProductWorkerSHA256 = (Get-FileHash -LiteralPath (Join-Path $installed 'Worker/GameSaveCenter.Worker.dll')).Hash
    Ludusavi = $version; LudusaviSHA256 = (Get-FileHash -LiteralPath $ludExe).Hash
    RequestPipe = $pipe; EventPipe = "$pipe.Events"; Result = 'not-verified'; Shutdown = 'not-verified'
}
function Write-RunnerReport { $guard | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $evidence 'runner.json') -Encoding utf8NoBOM }
Write-RunnerReport
if ($Round3ColdProcess) {
    # Use the same pinned fixture but never invoke the backup command. Seed once, then restart
    # five times with exactly the same private profile. Disk/OS caches are not cleared.
    if (-not [Diagnostics.Stopwatch]::IsHighResolution) { throw 'No monotonic high-resolution Windows clock.' }
    $guard['TimingScope'] = 'Playnite 10.56, cold process, same seeded synthetic profile, read-only production backup button, observed WPF Rendering; not first physical present or cold disk'
    $guard['RunnerImage'] = "$env:ImageOS $env:ImageVersion"
    $guard['WpfReadinessPollMilliseconds'] = 200
    $guard['ResultBudgetSecondsAfterHostVerification'] = 105
    $guard['TimingSamples'] = [Collections.Generic.List[object]]::new()
    $hostIds = [Collections.Generic.HashSet[int]]::new()
    $workerIds = [Collections.Generic.HashSet[int]]::new()
    $gamePair = $null
    try {
        foreach ($number in 0..5) {
            $phase = [string]$number
            $nonce = [Guid]::NewGuid().ToString('D')
            $launch.EnvironmentVariables['GSC_ROUND3_COLD_PHASE'] = $phase
            $launch.EnvironmentVariables['GSC_ROUND3_COLD_LAUNCH_ID'] = $nonce
            $path = Join-Path $seed "round3-cold-process-$phase.json"
            if (Test-Path -LiteralPath $path) { throw 'An existing file cannot prove a new cold-process launch.' }
            $sample = [ordered]@{ Sample = $number; BootstrapOnly = ($number -eq 0); Result = 'not-verified'; Shutdown = 'not-verified' }
            $guard.TimingSamples.Add($sample)
            $proc = $null
            $observed = $null
            try {
                Assert-GscNoReparsePointsUnderPath -Path $profile
                Assert-GscNoActivePlayniteProcesses -Processes @(Get-GscPlayniteConflictingProcesses)
                $tick = [Diagnostics.Stopwatch]::GetTimestamp()
                $launch.EnvironmentVariables['GSC_ROUND3_COLD_START_TICKS'] = [string]$tick
                $proc = [Diagnostics.Process]::Start($launch)
                $observed = Get-GscPlayniteProcessStartEvidence -StartedProcess $proc -ExpectedExecutable $exe -ExpectedUserDataDir $profile
                $sample['Host'] = $observed
                $budget = [Diagnostics.Stopwatch]::StartNew()
                while (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
                    if ($proc.HasExited -or $budget.Elapsed.TotalSeconds -ge 105) {
                        throw 'No observed actionable frame within the host evidence budget, or the process exited.'
                    }
                    Start-Sleep -Milliseconds 100
                }
                $r = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
                $workers = @(Get-GscPlayniteConflictingProcesses | Where-Object ProcessName -eq 'GameSaveCenter.Worker')
                if ($r.Status -ne 'passed' -or $r.Stage -ne 'actionable-render-observed') { throw "Probe did not verify: $($r.Stage), $($r.Diagnostic)" }
                if ($r.RunId -ne $runId -or $r.ColdPhase -ne $phase -or $r.ColdLaunchId -ne $nonce -or
                    $r.ProfileId -ne $marker.ProfileId -or $r.HostPid -ne $proc.Id -or $r.Commit -ne $commit -or
                    $r.PluginSHA256 -ne $guard.ProductPluginSHA256 -or $r.PipeName -ne $pipe -or
                    $workers.Count -ne 1 -or $workers[0].Path -ne $worker -or
                    (-not $hostIds.Add($proc.Id)) -or (-not $workerIds.Add($workers[0].ProcessId)) -or
                    $r.ClockFrequency -ne [Diagnostics.Stopwatch]::Frequency -or $r.BeforeProcessStartTicks -ne $tick -or
                    $r.ObservedWindowTicks -le $tick -or $r.ActionableTicks -lt $r.ObservedWindowTicks -or
                    $r.WpfRenderingTicks -lt $r.ActionableTicks -or [string]::IsNullOrWhiteSpace($r.A) -or
                    [string]::IsNullOrWhiteSpace($r.B) -or $r.A -eq $r.B) {
                    throw 'Cold-process sample has an invalid identity, clock or private Worker.'
                }
                $pair = "$($r.A)/$($r.B)"
                if ($null -ne $gamePair -and $pair -ne $gamePair) { throw 'The two fixture game identities changed.' }
                $gamePair = $pair
                $sample['WorkerPid'] = $workers[0].ProcessId
                $sample['StartupToWindowMs'] = [Math]::Round(($r.ObservedWindowTicks - $tick) * 1000.0 / $r.ClockFrequency, 2)
                $sample['WindowToRenderedActionMs'] = [Math]::Round(($r.WpfRenderingTicks - $r.ObservedWindowTicks) * 1000.0 / $r.ClockFrequency, 2)
                $sample['StartupToRenderedActionMs'] = [Math]::Round(($r.WpfRenderingTicks - $tick) * 1000.0 / $r.ClockFrequency, 2)
                $sample.Result = 'passed'
            }
            catch {
                $sample['Diagnostic'] = $_.Exception.Message
                throw
            }
            finally {
                if ($null -ne $observed -and -not $proc.HasExited) {
                    try {
                        $identity = Get-GscPlayniteProcessStartEvidence -StartedProcess $proc -ExpectedExecutable $exe -ExpectedUserDataDir $profile
                        if ($identity.ProcessId -ne $observed.ProcessId) { throw 'Host identity changed; refusing shutdown.' }
                        $stopInfo = New-PrivateProcessStartInfo ('--shutdown --userdatadir "{0}"' -f $profile)
                        $stop = [Diagnostics.Process]::Start($stopInfo)
                        if (-not $stop.WaitForExit(15000) -or $stop.ExitCode -ne 0 -or -not $proc.WaitForExit(15000)) { throw 'Host did not stop gracefully.' }
                        Assert-GscNoActivePlayniteProcesses -Processes @(Get-GscPlayniteConflictingProcesses)
                        $sample.Shutdown = 'graceful'
                    } catch { $sample.Shutdown = $_.Exception.Message }
                }
                Write-RunnerReport
            }
            if ($sample.Shutdown -ne 'graceful') { throw 'No proven private shutdown; refusing another sample.' }
        }
        $samples = $guard['TimingSamples']
        if ($samples.Count -ne 6) { throw 'Expected the bootstrap and exactly five cold-process samples.' }
        $measurements = [Collections.Generic.List[double]]::new()
        for ($index = 0; $index -lt $samples.Count; $index++) {
            $entry = $samples[$index]
            if ($entry -isnot [Collections.IDictionary] -or $entry['Sample'] -isnot [int] -or $entry['Sample'] -ne $index -or
                $entry['BootstrapOnly'] -isnot [bool] -or $entry['BootstrapOnly'] -ne ($index -eq 0) -or
                $entry['Result'] -isnot [string] -or $entry['Result'] -cne 'passed' -or
                $entry['Shutdown'] -isnot [string] -or $entry['Shutdown'] -cne 'graceful') {
                throw "Cold-process sample $index has an invalid shape, result or shutdown."
            }
            $duration = $entry['StartupToRenderedActionMs']
            if ($duration -isnot [double] -or [double]::IsNaN($duration) -or [double]::IsInfinity($duration) -or $duration -le 0) {
                throw "Cold-process sample $index has no finite positive elapsed time."
            }
            if ($index -ne 0) { $measurements.Add($duration) }
        }
        $measured = @($measurements | Sort-Object)
        $guard['ObservedCount'] = 5
        $guard['MedianMs'] = $measured[2]
        $guard['MaxMs'] = $measured[4]
        $guard.Result = 'passed'
        $guard.Shutdown = 'graceful'
    }
    finally {
        Get-ChildItem -LiteralPath $seed -File | Where-Object Name -Match '^round3-cold-process-[0-5]\.json$' |
            Copy-Item -Destination $evidence
        Write-RunnerReport
    }
    return
}
if ($round3Phases -or $Round4EqualCurrentRestore) {
    $phaseVariable = if ($Round3Settings) { 'GSC_ROUND3_SETTINGS_PHASE' } elseif ($Round4EqualCurrentRestore) { 'GSC_ROUND4_EQUAL_RESTORE_PHASE' } else { 'GSC_ROUND3_SAVE_PHASE' }
    $launchVariable = if ($Round3Settings) { 'GSC_ROUND3_SETTINGS_LAUNCH_ID' } elseif ($Round4EqualCurrentRestore) { 'GSC_ROUND4_EQUAL_RESTORE_LAUNCH_ID' } else { 'GSC_ROUND3_SAVE_LAUNCH_ID' }
    $expectedImageCount = if ($Round3Settings) { 4 } elseif ($Round4EqualCurrentRestore) { 10 } else { 5 }
    $resultBudgetSeconds = if ($Round4EqualCurrentRestore) { 180 } else { 105 }
    $guard['Phases'] = [ordered]@{}
    $guard['Images'] = @()
    $previous = $null
    try {
        foreach ($phase in 'before', 'after') {
            $process = $null
            $observed = $null
            $launchId = [Guid]::NewGuid().ToString('D')
            $launch.EnvironmentVariables[$phaseVariable] = $phase
            $launch.EnvironmentVariables[$launchVariable] = $launchId
            $resultFile = Join-Path $seed "$artifactPrefix-$phase.json"
            if (Test-Path -LiteralPath $resultFile) { throw 'An old phase result cannot prove a new launch.' }
            $phaseResult = [ordered]@{ LaunchId = $launchId; Result = 'not-verified'; Shutdown = 'not-verified' }
            $guard.Phases[$phase] = $phaseResult
            try {
                Assert-GscNoReparsePointsUnderPath -Path $profile
                Assert-GscNoActivePlayniteProcesses -Processes @(Get-GscPlayniteConflictingProcesses)
                $process = [Diagnostics.Process]::Start($launch)
                $observed = Get-GscPlayniteProcessStartEvidence -StartedProcess $process -ExpectedExecutable $exe -ExpectedUserDataDir $profile
                $phaseResult['Launch'] = $observed
                Write-RunnerReport
                $deadline = [DateTime]::UtcNow.AddSeconds($resultBudgetSeconds)
                while (-not (Test-Path -LiteralPath $resultFile -PathType Leaf)) {
                    if ($process.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw "No current Playnite phase result: $phase." }
                    Start-Sleep -Milliseconds 250
                }
                $result = Get-Content -LiteralPath $resultFile -Raw | ConvertFrom-Json
                if ($result.RunId -ne $runId -or $result.Phase -ne $phase -or $result.LaunchId -ne $launchId -or
                    $result.ProfileId -ne $marker.ProfileId -or $result.HostPid -ne $process.Id -or $result.Commit -ne $commit -or
                    $result.PipeName -ne $pipe -or $result.PluginSHA256 -ne $guard.ProductPluginSHA256 -or $result.Status -ne 'passed') {
                    throw "The Round 3 fixture did not verify: $phase / $($result.Stage), $($result.Diagnostic)"
                }
                $workers = @(Get-GscPlayniteConflictingProcesses | Where-Object ProcessName -eq 'GameSaveCenter.Worker')
                if ($workers.Count -ne 1 -or $workers[0].Path -ne $worker -or
                    ($null -ne $previous -and ($previous.Launch.ProcessId -eq $process.Id -or $previous.Worker.ProcessId -eq $workers[0].ProcessId))) {
                    throw 'The exact private Worker and two different runtime PIDs were not verified.'
                }
                if ($Round4EqualCurrentRestore) {
                    if ($result.Fixture -ne 'two-native-paths-equal-current-v2' -or
                        $result.CanonicalZipCountBeforeUndo -ne 2 -or $result.ReusedProtectionLocked -ne $true -or
                        $result.ReusedProtectionIsPreRestore -ne $false -or
                        $result.ReusedProtectionId -ne $result.SecondBackupId -or
                        $result.OtherGameSHA256 -ne $result.OtherGameFinalSHA256 -or
                        (Get-FileHash -LiteralPath $gameB).Hash -ne $result.OtherGameSHA256) {
                        throw 'Equal-current protection identity, archive count or sentinel mismatch.'
                    }
                    $expected = if ($phase -eq 'before') {
                        if ($result.CancelWroteNothing -ne $true -or $result.V2EqualBeforeRestore -ne $true) {
                            throw 'Unchanged-current and cancellation evidence is missing.'
                        }
                        @($result.OriginalFirstSHA256, $result.OriginalSecondSHA256)
                    } else {
                        if ($result.UndoThroughProductionUI -ne $true) { throw 'Real Undo did not run.' }
                        @($result.VersionTwoFirstSHA256, $result.VersionTwoSecondSHA256)
                    }
                    if ((Get-FileHash -LiteralPath $gameA).Hash -ne $expected[0] -or
                        (Get-FileHash -LiteralPath $gameZ).Hash -ne $expected[1]) {
                        throw 'The independent runner hash did not match both restored files.'
                    }
                }
                $phaseResult['Worker'] = $workers[0]
                $phaseResult.Result = 'passed'
                $previous = $phaseResult
            }
            finally {
                if ($null -ne $observed -and -not $process.HasExited) {
                    try {
                        $identity = Get-GscPlayniteProcessStartEvidence -StartedProcess $process -ExpectedExecutable $exe -ExpectedUserDataDir $profile
                        if ($identity.ProcessId -ne $observed.ProcessId) { throw 'Host identity changed; refusing shutdown.' }
                        $stopInfo = New-PrivateProcessStartInfo ('--shutdown --userdatadir "{0}"' -f $profile)
                        $stop = [Diagnostics.Process]::Start($stopInfo)
                        if (-not $stop.WaitForExit(15000) -or $stop.ExitCode -ne 0 -or -not $process.WaitForExit(15000)) { throw 'Host did not stop gracefully.' }
                        Assert-GscNoActivePlayniteProcesses -Processes @(Get-GscPlayniteConflictingProcesses)
                        $phaseResult.Shutdown = 'graceful'
                    }
                    catch { $phaseResult.Shutdown = $_.Exception.Message }
                }
                Write-RunnerReport
            }
            if ($phaseResult.Result -ne 'passed' -or $phaseResult.Shutdown -ne 'graceful') {
                throw "A phase failed or did not stop privately; refusing another launch: $phase."
            }
        }
        $images = @(Get-ChildItem -LiteralPath $seed -Filter "$artifactPrefix-*.png" -File)
        if ($images.Count -ne $expectedImageCount -or @($images | Where-Object Length -le 8).Count -gt 0) { throw 'Missing Round 3 WPF screenshots.' }
        $guard.Result = 'passed'
        $guard.Shutdown = 'graceful'
    }
    finally {
        $guard.Images = @(Get-ChildItem -LiteralPath $seed -File -Filter "$artifactPrefix-*.png" |
            ForEach-Object { @{ Name = $_.Name; SHA256 = (Get-FileHash -LiteralPath $_.FullName).Hash } })
        Get-ChildItem -LiteralPath $seed -File | Where-Object Name -Match ("^" + [regex]::Escape($artifactPrefix) + '-[a-zA-Z0-9-]+\.(json|png)$') |
            Copy-Item -Destination $evidence -Force
        Write-RunnerReport
    }
    Write-Host "Verified opt-in Round 3 fixture and full process restart: $evidence"
    return
}
$process = $null
$observed = $null
try {
    Assert-GscNoReparsePointsUnderPath -Path $profile
    Assert-GscNoActivePlayniteProcesses -Processes @(Get-GscPlayniteConflictingProcesses)
    $process = [Diagnostics.Process]::Start($launch)
    $observed = Get-GscPlayniteProcessStartEvidence -StartedProcess $process -ExpectedExecutable $exe -ExpectedUserDataDir $profile
    $guard.Launch = $observed
    Write-RunnerReport
    $resultFile = Join-Path $seed 'backup-smoke.json'
    $deadline = [DateTime]::UtcNow.AddMinutes(6)
    while (-not (Test-Path -LiteralPath $resultFile -PathType Leaf)) {
        if ($process.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw 'Missing result from the isolated, embedded backup smoke.' }
        Start-Sleep -Milliseconds 250
    }
    $result = Get-Content -LiteralPath $resultFile -Raw | ConvertFrom-Json
    if ($result.RunId -ne $runId -or $result.ProfileId -ne $marker.ProfileId -or $result.HostPid -ne $process.Id -or
        $result.Commit -ne $commit -or $result.PipeName -ne $pipe -or $result.PluginSHA256 -ne $guard.ProductPluginSHA256 -or $result.Status -ne 'passed') {
        throw "The smoke did not verify: $($result.Stage), $($result.Diagnostic)"
    }
    $workerProcess = @(Get-GscPlayniteConflictingProcesses | Where-Object ProcessName -eq 'GameSaveCenter.Worker')
    if ($workerProcess.Count -ne 1 -or $workerProcess[0].Path -ne $worker) { throw 'The runtime Worker path was not independently verified.' }
    $guard.Worker = $workerProcess[0]
    $shots = @(Get-ChildItem -LiteralPath $seed -Filter 'backup-smoke-*.png' -File)
    if ($Round3DualRestore) {
        if ($result.Fixture -ne 'two-preconfigured-native-save-paths' -or
            $result.RestoreConfirmationMatchingSamples -lt 2 -or $result.CancelWroteNothing -ne $true -or
            $result.LockedPreRestoreFiles -ne 2 -or $result.LockedPreRestoreBytes -le 0 -or
            $result.OriginalFirstSHA256 -ne $result.RestoredFirstSHA256 -or $result.OriginalSecondSHA256 -ne $result.RestoredSecondSHA256 -or
            $result.OtherGameSHA256 -ne $result.OtherGameFinalSHA256 -or $shots.Count -ne 7) {
            throw 'The opted-in two-directory fixture did not verify.'
        }
    }
    elseif ($shots.Count -ne 6) { throw 'Incomplete WPF visual evidence.' }
    if (@($shots | Where-Object Length -le 8).Count -gt 0) { throw 'Incomplete WPF visual evidence.' }
    $guard.Images = @($shots | ForEach-Object { @{ Name = $_.Name; SHA256 = (Get-FileHash -LiteralPath $_.FullName).Hash } })
    $guard.Result = 'passed'
}
finally {
    if ($null -ne $observed -and -not $process.HasExited) {
        try {
            $identity = Get-GscPlayniteProcessStartEvidence -StartedProcess $process -ExpectedExecutable $exe -ExpectedUserDataDir $profile
            if ($identity.ProcessId -ne $observed.ProcessId) { throw 'Host identity changed; refusing shutdown.' }
            $stopInfo = New-PrivateProcessStartInfo ('--shutdown --userdatadir "{0}"' -f $profile)
            $stop = [Diagnostics.Process]::Start($stopInfo)
            if (-not $stop.WaitForExit(15000) -or $stop.ExitCode -ne 0 -or -not $process.WaitForExit(15000)) { throw 'Host did not stop gracefully.' }
            Assert-GscNoActivePlayniteProcesses -Processes @(Get-GscPlayniteConflictingProcesses)
            $guard.Shutdown = 'graceful'
        }
        catch { $guard.Shutdown = $_.Exception.Message }
    }
    Get-ChildItem -LiteralPath $seed -File | Where-Object Name -Match '^(backup-smoke[.-]|synthetic-library-manifest\.json$)' |
        Copy-Item -Destination $evidence -Force
    Write-RunnerReport
}
if ($guard.Result -ne 'passed' -or $guard.Shutdown -ne 'graceful') { throw "Smoke not verified. Read $evidence/runner.json." }
Write-Host "Verified backup smoke with WPF visual-tree captures: $evidence"
