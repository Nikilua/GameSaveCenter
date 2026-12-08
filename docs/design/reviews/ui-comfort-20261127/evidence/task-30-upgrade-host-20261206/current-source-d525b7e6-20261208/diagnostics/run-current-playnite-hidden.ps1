param(
    [Parameter(Mandatory=$true)][string]$RepoRoot,
    [Parameter(Mandatory=$true)][string]$BuildRoot,
    [Parameter(Mandatory=$true)][string]$RunRoot
)
$ErrorActionPreference='Stop'
. (Join-Path $RepoRoot 'scripts\windows-desktop-process.ps1')
$oldTemp=[Environment]::GetEnvironmentVariable('TEMP','Process')
$oldTmp=[Environment]::GetEnvironmentVariable('TMP','Process')
$dotnet='C:\Program Files\dotnet\dotnet.exe'
$powershell=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$testProject=Join-Path $RepoRoot 'tests\GameSaveCenter.Playnite.Tests\GameSaveCenter.Playnite.Tests.csproj'
$childScript=Join-Path $RepoRoot 'scripts\run-playnite-wpf-test-child.ps1'
$workingDirectory='D:\workplace\github'
$classes=@(
    'PortableSettingsTests',
    'PluginSettingsLoadRecoveryTests',
    'R08PageSwitchBehaviorTests',
    'R09ThemeSwitchBehaviorTests',
    'NotificationInboxViewBehaviorTests',
    'MediaWorkspaceStateCacheTests'
)
$summary=[Collections.Generic.List[object]]::new()
try {
    foreach($class in $classes) {
        $step='playnite-'+$class
        $resultDir=Join-Path $RunRoot ('results\'+$step)
        $tempDir=Join-Path $RunRoot ('temp\'+$step)
        New-Item -ItemType Directory -Path $resultDir,$tempDir -Force | Out-Null
        $env:TEMP=$tempDir
        $env:TMP=$tempDir
        $consolePath=Join-Path $RunRoot ('diagnostics\'+$step+'-console.txt')
        $resultPath=Join-Path $resultDir ($step+'-desktop-result.json')
        $specPath=Join-Path $resultDir ($step+'-desktop-specification.json')
        $trxName='Task30-current-'+$class+'.trx'
        $desktop='GscWpfTask30_'+[Guid]::NewGuid().ToString('N')
        $before=[GscHiddenDesktopProcess]::InputDesktop()
        $arguments=@(
            'test',$testProject,
            '-c','Release',
            '--no-build','--no-restore',
            '--filter',('FullyQualifiedName~GameSaveCenter.Playnite.Tests.'+$class),
            '-m:1','-nodeReuse:false',
            '-p:NuGetAudit=false',
            '-p:MSBuildEnableWorkloadResolver=false',
            ('-p:GscBuildOutputRoot='+[IO.Path]::GetFullPath($BuildRoot)),
            '--logger','console;verbosity=normal',
            '--logger',('trx;LogFileName='+$trxName),
            '--results-directory',$resultDir,
            '--','RunConfiguration.DisableAppDomain=true'
        )
        $spec=[ordered]@{
            FilePath=$dotnet
            Arguments=$arguments
            WorkingDirectory=$workingDirectory
            RepositoryRoot=$RepoRoot
            ConsolePath=$consolePath
            ResultPath=$resultPath
            ExpectedDesktop=$desktop
            TimeoutSeconds=300
        }
        [IO.File]::WriteAllText($specPath,(ConvertTo-Json -InputObject $spec -Depth 6),[Text.UTF8Encoding]::new($false))
        $childArgs=@('-NoLogo','-NoProfile','-ExecutionPolicy','Bypass','-File',$childScript,'-SpecificationPath',$specPath)
        $launch=Invoke-GscHiddenDesktopProcess -Application $powershell -Arguments $childArgs -WorkingDirectory $workingDirectory -TimeoutSeconds 360 -DesktopName $desktop
        if(-not (Test-Path -LiteralPath $resultPath -PathType Leaf)) { throw "Missing desktop result for $class." }
        $child=Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
        $after=[GscHiddenDesktopProcess]::InputDesktop()
        $valid=([bool]$launch.Exited -and -not [bool]$launch.TimedOut -and
            [int]$launch.ExitCode -eq [int]$child.exitCode -and [int]$child.exitCode -eq 0 -and
            -not [bool]$child.timedOut -and [bool]$child.outputDrained -and [bool]$child.testProcessExited -and
            $child.windowStation -eq 'WinSta0' -and $child.desktop -eq $desktop -and
            $child.inputDesktopBefore -eq $before -and $child.inputDesktopAfter -eq $before -and $after -eq $before -and
            [string]::IsNullOrWhiteSpace([string]$child.launchError))
        $trxPath=Join-Path $resultDir $trxName
        $counts=$null
        $failed=@()
        if(Test-Path -LiteralPath $trxPath -PathType Leaf) {
            $xml=[xml](Get-Content -LiteralPath $trxPath -Raw)
            $counterNode=$xml.SelectSingleNode("//*[local-name()='ResultSummary']/*[local-name()='Counters']")
            if($counterNode) {
                $counts=[ordered]@{total=[int]$counterNode.total;passed=[int]$counterNode.passed;failed=[int]$counterNode.failed;skipped=[int]$counterNode.notExecuted}
            }
            $failed=@($xml.SelectNodes("//*[local-name()='UnitTestResult'][@outcome='Failed']") | ForEach-Object { $_.testName })
        }
        if(-not $counts -or $counts.total -eq 0) { $valid=$false }
        if($counts -and ($counts.failed -gt 0 -or $counts.skipped -gt 0)) { $valid=$false }
        $row=[ordered]@{
            class=$class
            valid=$valid
            exitCode=[int]$child.exitCode
            desktop=$child.desktop
            inputDesktopBefore=$before
            inputDesktopAfter=$after
            testProcessId=$child.testProcessId
            startedUtc=$child.startedUtc
            completedUtc=$child.completedUtc
            trx=$trxPath
            counts=$counts
            failedTests=$failed
            launchError=$child.launchError
        }
        $summary.Add($row)
        $line=if($counts){"$class total=$($counts.total) passed=$($counts.passed) failed=$($counts.failed) skipped=$($counts.skipped) desktopValid=$valid"}else{"$class missing/empty TRX desktopValid=$valid"}
        Write-Output $line
        if($failed.Count -gt 0) { Write-Output ('FAILED: '+($failed -join '; ')) }
    }
}
finally {
    [Environment]::SetEnvironmentVariable('TEMP',$oldTemp,'Process')
    [Environment]::SetEnvironmentVariable('TMP',$oldTmp,'Process')
    $summaryPath=Join-Path $RunRoot 'Task30-current-playnite-hidden-summary.json'
    [IO.File]::WriteAllText($summaryPath,(ConvertTo-Json -InputObject @($summary) -Depth 8),[Text.UTF8Encoding]::new($false))
}
$bad=@($summary | Where-Object { -not $_.valid })
if($bad.Count -gt 0) { exit 1 }
