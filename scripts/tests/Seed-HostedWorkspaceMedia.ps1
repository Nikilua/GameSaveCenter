[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Profile,
    [Parameter(Mandatory)][Guid]$RunId,
    [Parameter(Mandatory)][string]$PipeName,
    [Parameter(Mandatory)][string]$ExpectedCommit
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT' -or $env:GITHUB_ACTIONS -cne 'true' -or
    $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_REPOSITORY -cne 'Nikilua/GameSaveCenter' -or
    $env:GITHUB_HEAD_REF -cne 'dot/ui-blueprint-20261215' -or $RunId -eq [Guid]::Empty -or
    $RunId -ne [Guid]$env:GSC_UI_AUDIT_SEED_RUN_ID -or $RunId -ne [Guid]$env:GSC_UI_AUDIT_MEDIA_FIXTURE -or
    $PipeName -cnotmatch '^GameSaveCenter\.Worker\.Audit\.[0-9a-f]{32}$' -or
    $PipeName -cne $env:GSC_UI_AUDIT_PIPE_NAME -or $PipeName -cne $env:GameSaveCenter__PipeName -or
    $ExpectedCommit -cnotmatch '^[0-9a-f]{40}$' -or $ExpectedCommit -cne $env:GSC_UI_AUDIT_COMMIT) {
    throw 'Only the current hosted, private, opted-in media fixture may touch Worker data.'
}
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if ($root -ne [IO.Path]::GetFullPath($env:GITHUB_WORKSPACE)) { throw 'Unexpected hosted checkout root.' }
. (Join-Path $root 'scripts/PlayniteHostIsolation.ps1')

function Resolve-FixturePath([string]$path) {
    $resolved = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path $path -ScopeRootName '.tmp'
    if (-not $resolved.StartsWith($Profile + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Media fixture path escaped the exact marked profile.'
    }
    return $resolved
}

# Do not call Initialize here: this helper must refuse, rather than create/adopt, a profile.
$Profile = Resolve-GscRepositoryScopedPath -RepositoryRoot $root -Path $Profile -ScopeRootName '.tmp'
$marker = Get-Content -LiteralPath (Resolve-FixturePath (Join-Path $Profile '.gsc-playnite-audit-profile.json')) -Raw -Encoding UTF8 | ConvertFrom-Json
$seed = Resolve-FixturePath (Join-Path $Profile 'audit-fixtures')
$history = Get-Content -LiteralPath (Resolve-FixturePath (Join-Path $seed 'history-fixture.json')) -Raw -Encoding UTF8 | ConvertFrom-Json
$library = Get-Content -LiteralPath (Resolve-FixturePath (Join-Path $seed 'synthetic-library-manifest.json')) -Raw -Encoding UTF8 | ConvertFrom-Json
$fixtureTitle = 'GSC Audit Synthetic 001'
$a = [Guid]$history.games.A1
$b = [Guid]$history.games.B7
if ($marker.SchemaVersion -ne 2 -or $marker.CreatedBy -cne 'blueprint-host-ci' -or
    $marker.RepositoryRoot -ne $root -or $marker.ProfilePath -ne $Profile -or
    ([Guid]$marker.ProfileId) -eq [Guid]::Empty -or $marker.ProfileId -ne $history.profileId -or
    $seed -ne $env:GSC_UI_AUDIT_SEED_DIRECTORY -or $history.status -cne 'seeded' -or
    $RunId -ne [Guid]$history.runId -or $a -eq [Guid]::Empty -or $b -eq [Guid]::Empty -or $a -eq $b -or
    $history.title -cne $fixtureTitle -or $library.status -cne 'seeded' -or
    -not ([string]$library.assemblyIdentity).EndsWith("+$ExpectedCommit", [StringComparison]::OrdinalIgnoreCase) -or
    [Guid]$library.runId -ne $RunId -or [Guid]$library.historyGameA -ne $a -or [Guid]$library.historyGameB -ne $b) {
    throw 'Media fixture profile and synthetic A/B identities do not match this run.'
}
$aId = $a.ToString('D')
$bId = $b.ToString('D')
$workerExe = Resolve-FixturePath (Join-Path $Profile 'Extensions/GameSaveCenter_66e9f2d7-67bb-43ef-b62a-b8e60734fcec/Worker/GameSaveCenter.Worker.exe')
$workers = @(Get-GscPlayniteConflictingProcesses | Where-Object ProcessName -eq 'GameSaveCenter.Worker')
if ($workers.Count -ne 1 -or $workers[0].Path -ne $workerExe) { throw 'Unexpected Worker process image.' }

function Invoke-FixtureIpc([string]$Type, [hashtable]$Payload = @{}) {
    $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', $PipeName, [IO.Pipes.PipeDirection]::InOut, [IO.Pipes.PipeOptions]::Asynchronous)
    try {
        $pipe.Connect(3000)
        $utf8 = [Text.UTF8Encoding]::new($false)
        $writer = [IO.StreamWriter]::new($pipe, $utf8, 1024, $true)
        $reader = [IO.StreamReader]::new($pipe, $utf8, $false, 1024, $true)
        $id = [Guid]::NewGuid().ToString('N')
        $message = @{
            protocolVersion = 1; requestId = $id; type = $Type
            payloadJson = ConvertTo-Json -InputObject $Payload -Compress -Depth 6
        }
        try {
            $writer.WriteLine((ConvertTo-Json -InputObject $message -Compress))
            $writer.Flush()
            $read = $reader.ReadLineAsync()
            if (-not $read.Wait(15000) -or [string]::IsNullOrWhiteSpace($read.Result)) { throw "No bounded reply to $Type." }
            $reply = ConvertFrom-Json -InputObject $read.Result
            if ($reply.protocolVersion -ne 1 -or $reply.requestId -cne $id -or -not $reply.isResponse -or -not $reply.success) {
                throw "Worker rejected $Type ($($reply.errorCode))."
            }
            ConvertFrom-Json -InputObject $reply.payloadJson
        }
        finally {
            $reader.Dispose()
            $writer.Dispose()
        }
    }
    finally { $pipe.Dispose() }
}

$handshake = Invoke-FixtureIpc 'system.handshake'
if (-not ([string]$handshake.buildIdentity).EndsWith("+$ExpectedCommit", [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The private Worker handshake does not match the candidate checkout.'
}
$archive = Resolve-FixturePath (Join-Path $Profile 'fixture-media')
$settings = Invoke-FixtureIpc 'settings.get'
if ($settings.dataDirectory -ne (Resolve-FixturePath (Join-Path $Profile 'GameSaveCenter')) -or
    $settings.mediaArchiveDirectory -ne $archive -or $settings.enableMediaSync -ne $true -or
    $settings.enableCustomMedia -ne $true -or $settings.cloudUploadQueuePaused -ne $true -or
    -not [string]::IsNullOrEmpty($settings.rcloneExecutable)) {
    throw 'Worker settings do not confirm a private local-only media archive.'
}
foreach ($off in 'enableSteamMedia', 'enableXboxGameBarMedia', 'enableWindowsScreenshotMedia',
    'enablePlatformAdjacentMedia', 'enableCloudUpload', 'rcloneDestinationConfigured',
    'enableLocalMirror', 'enableProcessDetection', 'enableSessionSavePathDetection', 'healthInspectionEnabled') {
    if ($settings.$off -ne $false) { throw "Private media fixture requires $off=false." }
}

$inputDir = Resolve-FixturePath (Join-Path $seed 'media-input')
$evidence = Resolve-FixturePath (Join-Path $seed 'hosted-media-fixture.json')
$pending = Resolve-FixturePath ($evidence + '.tmp')
foreach ($path in $inputDir, $evidence, $pending) {
    if (Test-Path -LiteralPath $path) { throw 'Refusing to overwrite an existing media fixture.' }
}
$emptySources = @(Invoke-FixtureIpc 'media.source.list')
$emptyInbox = Invoke-FixtureIpc 'media.inbox.page' @{limit = 10}
$emptyA = Invoke-FixtureIpc 'media.page' @{playniteId = $aId; limit = 10}
$emptyB = Invoke-FixtureIpc 'media.page' @{playniteId = $bId; limit = 10}
if ($emptySources.Count -ne 0 -or $emptyInbox.totalCount -ne 0 -or $emptyA.totalCount -ne 0 -or $emptyB.totalCount -ne 0) {
    throw 'The media fixture may only run from an empty Worker index.'
}

# The history fixture writes only version rows; its manifest can appear before
# the plugin's queued library export registers the games in the Worker catalog.
# Validate the actual catalog, and bootstrap only the two independently verified
# synthetic descriptors when absent. Never retry a failed media mutation.
function Get-VerifiedFixtureCatalog {
    $dashboard = Invoke-FixtureIpc 'dashboard.get'
    if ($dashboard.workerHealthy -ne $true -or $dashboard.workerBuildIdentity -ne $handshake.buildIdentity) {
        throw 'Unexpected Worker catalog identity.'
    }
    foreach ($id in $aId, $bId) {
        $rows = @($dashboard.games | Where-Object { $_.playniteId -eq $id })
        if ($rows.Count -gt 1 -or ($rows.Count -eq 1 -and $rows[0].name -cne $fixtureTitle)) {
            throw 'Worker catalog conflicts with the exact synthetic Playnite game.'
        }
        if ($rows.Count -eq 1) { $rows[0].playniteId }
    }
}

$knownFixtureGames = @(Get-VerifiedFixtureCatalog)
$missingFixtureGames = @(@($aId, $bId) | Where-Object { $_ -notin $knownFixtureGames })
Write-Host "[MEDIA FIXTURE] Worker catalog missing $($missingFixtureGames.Count) synthetic game(s) before import."
foreach ($id in $missingFixtureGames) {
    $sync = Invoke-FixtureIpc 'games.descriptor.sync' @{descriptor = @{playniteId = $id; name = $fixtureTitle}}
    if ($sync.accepted -ne $true -or $sync.playniteId -ne $id) { throw 'Worker did not register the exact synthetic game.' }
}
$verifiedFixtureGames = @(Get-VerifiedFixtureCatalog)
if ($verifiedFixtureGames.Count -ne 2) { throw 'The verified A/B identities are not available in the Worker catalog.' }
# Send the literal persisted identifiers to the case-sensitive Worker lookup.
$aId = @($verifiedFixtureGames | Where-Object { $_ -eq $aId })[0]
$bId = @($verifiedFixtureGames | Where-Object { $_ -eq $bId })[0]

New-Item -ItemType Directory -Path $inputDir | Out-Null
& python -B (Join-Path $PSScriptRoot 'create-hosted-media-fixture.py') $inputDir
if ($LASTEXITCODE -ne 0) { throw 'Could not create the hosted media matrix.' }

$imageNames = @(1..9 | ForEach-Object { 'capture-{0:00}.png' -f $_ })
$pendingNames = @('inbox-01.png', 'inbox-02.png')
$assignedNames = @($imageNames + @('capture-corrupt.png', 'capture-video.avi'))
$expected = @{}
$fixtureUtc = [DateTime]::UtcNow.AddMinutes(-30)
foreach ($name in ($assignedNames + $pendingNames)) {
    $path = Resolve-FixturePath (Join-Path $inputDir $name)
    # Use genuine source timestamps, not fabricated index records. SQLite sorts captures newest first.
    $captured = $fixtureUtc.AddSeconds(-1 * $expected.Count)
    [IO.File]::SetCreationTimeUtc($path, $captured)
    [IO.File]::SetLastWriteTimeUtc($path, $captured)
    $expected[$path] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
}
if (@($expected.Values | Select-Object -Unique).Count -ne 13) { throw 'Fixture media bytes must be distinct.' }

$source = Invoke-FixtureIpc 'media.source.add' @{
    rootPath = $inputDir; sourceKind = 99; includePattern = '*'; enabled = $true; sharedDirectory = $true
}
if ([string]::IsNullOrEmpty($source.sourceId) -or $source.rootPath -ne $inputDir) { throw 'Unexpected custom source.' }
$tasks = @(Invoke-FixtureIpc 'media.sync' @{sharedOnly = $true; includeUnassignedInbox = $true; localOnly = $true; uploadAfterSync = $false})
if ($tasks.Count -ne 1 -or $tasks[0].taskType -cne 'MediaInbox' -or $tasks[0].state -ne 2 -or
    [string]::IsNullOrEmpty($tasks[0].taskId)) { throw 'The actual Worker media task did not succeed.' }

function Confirm-ImportedMedia($item, [string]$owner, [string]$classification) {
    $original = Resolve-FixturePath $item.originalPath
    $copy = Resolve-FixturePath $item.archivePath
    if ([string]::IsNullOrEmpty($item.mediaId) -or $item.playniteId -ne $owner -or
        $item.source -ne 99 -or $item.classificationState -cne $classification -or
        -not $expected.ContainsKey($original) -or $item.sha256 -ne $expected[$original] -or
        -not $copy.StartsWith($archive + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
        $item.sizeBytes -ne (Get-Item -LiteralPath $original).Length -or
        (Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash -ne $item.sha256 -or
        (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash -ne $item.sha256) {
        throw 'Worker media identity, ownership, or actual archive bytes did not match the isolated fixture.'
    }
    $name = [IO.Path]::GetFileName($original)
    $preview = if ($name -eq 'capture-video.avi') { 'Video' } elseif ($name -eq 'capture-corrupt.png') { 'Failed' } else { 'Ready' }
    $kind = if ($preview -eq 'Video') { 1 } else { 0 }
    if ($item.kind -ne $kind) { throw 'Worker classified the fixture media kind incorrectly.' }
    [pscustomobject]@{ MediaId = $item.mediaId; Sha256 = $item.sha256; Bytes = $item.sizeBytes; FileName = $name; Preview = $preview }
}

$before = Invoke-FixtureIpc 'media.inbox.page' @{limit = 20}
if ($before.totalCount -ne 13 -or @($before.items).Count -ne 13 -or $before.hasMore) { throw 'Expected exactly 13 actual inbox imports.' }
$imports = @($before.items | ForEach-Object { Confirm-ImportedMedia $_ '' 'Inbox' })
if (@($imports.MediaId | Select-Object -Unique).Count -ne 13 -or @($imports.Sha256 | Select-Object -Unique).Count -ne 13) {
    throw 'Worker imports must have distinct stable IDs and digests.'
}
$toAssign = @($imports | Where-Object FileName -in $assignedNames)
$toKeep = @($imports | Where-Object FileName -in $pendingNames)
if ($toAssign.Count -ne 11 -or $toKeep.Count -ne 2) { throw 'Unexpected names in actual inbox imports.' }
$assigned = Invoke-FixtureIpc 'media.reassign.batch' @{mediaIds = @($toAssign.MediaId); targetPlayniteId = $bId}
if (@($assigned.failures).Count -ne 0) {
    $detail = ([string]$assigned.failures[0].errorMessage).Replace($Profile, '[isolated profile]') -replace '[
]', ' '
    if ($detail.Length -gt 512) { $detail = $detail.Substring(0, 512) }
    throw "Worker rejected media reassignment for the verified synthetic B: $detail"
}
if (@($assigned.updatedItems).Count -ne 11 -or @(Compare-Object @($assigned.updatedItems.mediaId) @($toAssign.MediaId)).Count -ne 0) {
    throw 'Worker media reassignment returned an unexpected set.'
}

$inbox = Invoke-FixtureIpc 'media.inbox.page' @{limit = 20}
$gameA = Invoke-FixtureIpc 'media.page' @{playniteId = $aId; limit = 20}
$gameB = Invoke-FixtureIpc 'media.page' @{playniteId = $bId; limit = 20}
$summaryA = Invoke-FixtureIpc 'media.summary' @{playniteId = $aId}
$summaryB = Invoke-FixtureIpc 'media.summary' @{playniteId = $bId}
$expectedBytes = ($toAssign | Measure-Object -Property Bytes -Sum).Sum
if ($inbox.totalCount -ne 2 -or @($inbox.items).Count -ne 2 -or $inbox.hasMore -or
    $gameA.totalCount -ne 0 -or @($gameA.items).Count -ne 0 -or $summaryA.totalCount -ne 0 -or $summaryA.totalBytes -ne 0 -or
    $gameB.totalCount -ne 11 -or @($gameB.items).Count -ne 11 -or $gameB.hasMore -or
    $summaryB.totalCount -ne 11 -or $summaryB.screenshotCount -ne 10 -or $summaryB.videoCount -ne 1 -or $summaryB.totalBytes -ne $expectedBytes) {
    throw 'Wrong media index counts or real bytes after synthetic B reassignment.'
}
$actualB = @($gameB.items | ForEach-Object { Confirm-ImportedMedia $_ $bId 'Assigned' })
$actualInbox = @($inbox.items | ForEach-Object { Confirm-ImportedMedia $_ '' 'Inbox' })
if (@(Compare-Object $toAssign $actualB -Property MediaId,Sha256,Bytes).Count -ne 0 -or
    @(Compare-Object $toKeep $actualInbox -Property MediaId,Sha256,Bytes).Count -ne 0) {
    throw 'Archive reclassification must preserve every media ID and digest.'
}
$result = @{
    RunId = $RunId.ToString('D'); Commit = $ExpectedCommit; WorkerBuild = $handshake.buildIdentity
    ProfileId = $marker.ProfileId; Source = 'IsolatedRealWorkerPrivateIpc'; A = $aId; B = $bId
    ImportTaskId = $tasks[0].taskId; LocalOnly = $true; ExternalTransferEnabled = $false
    RegisteredMissingSyntheticGameCount = $missingFixtureGames.Count
    FixtureVersion = 2; InboxBefore = 13; InboxAfter = 2; TotalA = 0; SummaryB = $summaryB
    Media = @($actualB); Inbox = $actualInbox
}
$json = ConvertTo-Json -InputObject $result -Depth 8
$file = [IO.File]::Open($pending, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
try {
    $bytes = [Text.Encoding]::UTF8.GetBytes($json)
    $file.Write($bytes, 0, $bytes.Length)
}
finally { $file.Dispose() }
[IO.File]::Move($pending, $evidence)
return $evidence
