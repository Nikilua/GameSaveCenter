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
$a = [Guid]$history.games.A1
$b = [Guid]$history.games.B7
if ($marker.SchemaVersion -ne 2 -or $marker.CreatedBy -cne 'blueprint-host-ci' -or
    $marker.RepositoryRoot -ne $root -or $marker.ProfilePath -ne $Profile -or
    ([Guid]$marker.ProfileId) -eq [Guid]::Empty -or $marker.ProfileId -ne $history.profileId -or
    $seed -ne $env:GSC_UI_AUDIT_SEED_DIRECTORY -or $history.status -cne 'seeded' -or
    $RunId -ne [Guid]$history.runId -or $a -eq [Guid]::Empty -or $b -eq [Guid]::Empty -or $a -eq $b) {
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

New-Item -ItemType Directory -Path $inputDir | Out-Null
& python -B -c 'import importlib,sys; from pathlib import Path; sys.path.insert(0,sys.argv[1]); draw=importlib.import_module("seed-comfort-a2c-host").make_scene; [draw(i,Path(sys.argv[2]) / ("capture-%02d.png" % i)) for i in range(1,4)]' (Join-Path $root 'scripts') $inputDir
if ($LASTEXITCODE -ne 0) { throw 'Could not create the three synthetic PNGs.' }

$expected = @{}
foreach ($number in 1..3) {
    $path = Resolve-FixturePath (Join-Path $inputDir ('capture-{0:00}.png' -f $number))
    $expected[$path] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
}
if (@($expected.Values | Select-Object -Unique).Count -ne 3) { throw 'Fixture PNGs must be distinct.' }

$source = Invoke-FixtureIpc 'media.source.add' @{
    rootPath = $inputDir; sourceKind = 99; includePattern = '*.png'; enabled = $true; sharedDirectory = $true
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
        throw 'Worker media identity, ownership, or actual archive bytes did not match the isolated PNG.'
    }
    [pscustomobject]@{ MediaId = $item.mediaId; Sha256 = $item.sha256; Bytes = $item.sizeBytes; FileName = [IO.Path]::GetFileName($original) }
}

$before = Invoke-FixtureIpc 'media.inbox.page' @{limit = 10}
if ($before.totalCount -ne 3 -or @($before.items).Count -ne 3 -or $before.hasMore) { throw 'Expected exactly three real inbox imports.' }
$imports = @($before.items | ForEach-Object { Confirm-ImportedMedia $_ '' 'Inbox' })
if (@($imports.MediaId | Select-Object -Unique).Count -ne 3 -or @($imports.Sha256 | Select-Object -Unique).Count -ne 3) {
    throw 'Worker imports must have three distinct stable IDs and digests.'
}
$toAssign = @($imports | Where-Object FileName -eq 'capture-01.png')[0]
$assigned = Invoke-FixtureIpc 'media.reassign.batch' @{mediaIds = @($toAssign.MediaId); targetPlayniteId = $bId}
if (@($assigned.failures).Count -ne 0 -or @($assigned.updatedItems).Count -ne 1 -or
    $assigned.updatedItems[0].mediaId -ne $toAssign.MediaId) { throw 'The real Worker did not assign the expected ID.' }

$inbox = Invoke-FixtureIpc 'media.inbox.page' @{limit = 10}
$gameA = Invoke-FixtureIpc 'media.page' @{playniteId = $aId; limit = 10}
$gameB = Invoke-FixtureIpc 'media.page' @{playniteId = $bId; limit = 10}
$summaryA = Invoke-FixtureIpc 'media.summary' @{playniteId = $aId}
$summaryB = Invoke-FixtureIpc 'media.summary' @{playniteId = $bId}
if ($inbox.totalCount -ne 2 -or @($inbox.items).Count -ne 2 -or $inbox.hasMore -or
    $gameA.totalCount -ne 0 -or @($gameA.items).Count -ne 0 -or $summaryA.totalCount -ne 0 -or $summaryA.totalBytes -ne 0 -or
    $gameB.totalCount -ne 1 -or @($gameB.items).Count -ne 1 -or $gameB.hasMore -or
    $summaryB.totalCount -ne 1 -or $summaryB.screenshotCount -ne 1 -or $summaryB.totalBytes -ne $toAssign.Bytes) {
    throw 'Expected two inbox items, one assigned screenshot for B with real bytes, and none for A.'
}
$actualB = Confirm-ImportedMedia $gameB.items[0] $bId 'Assigned'
$actualInbox = @($inbox.items | ForEach-Object { Confirm-ImportedMedia $_ '' 'Inbox' })
if ($actualB.MediaId -ne $toAssign.MediaId -or $actualB.Sha256 -ne $toAssign.Sha256 -or
    @((Compare-Object @($imports | Where-Object MediaId -ne $toAssign.MediaId) $actualInbox -Property MediaId,Sha256)).Count -ne 0) {
    throw 'Archive reclassification must preserve every media ID and digest.'
}
$result = @{
    RunId = $RunId.ToString('D'); Commit = $ExpectedCommit; WorkerBuild = $handshake.buildIdentity
    ProfileId = $marker.ProfileId; Source = 'IsolatedRealWorkerPrivateIpc'; A = $aId; B = $bId
    ImportTaskId = $tasks[0].taskId; LocalOnly = $true; ExternalTransferEnabled = $false
    InboxBefore = 3; InboxAfter = 2; TotalA = 0; SummaryB = $summaryB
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
