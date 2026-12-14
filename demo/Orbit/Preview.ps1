param([switch]$Playnite,[switch]$Check,[string]$HostPath='D:\software\Playnite\Playnite.DesktopApp.exe')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$root=(Resolve-Path ../..).Path
$sdk=Join-Path $env:LOCALAPPDATA 'GameSaveCenter\dotnet-sdk-8.0.423'
if(Test-Path "$sdk\dotnet.exe") { $env:Path="$sdk;$env:Path" }
$config=if($Playnite){'Release'}else{'Standalone'}
dotnet build Orbit.csproj -c $config -p:NuGetAudit=false
if($LASTEXITCODE){throw 'Build failed'}
$bin="$PSScriptRoot\bin\$config\net462"
if($Playnite){
    if(Get-Process Playnite.DesktopApp,Playnite.FullscreenApp -ErrorAction SilentlyContinue){throw 'Exit Playnite before starting the isolated preview.'}
    if(!(Test-Path -LiteralPath $HostPath)){throw 'Set -HostPath to Playnite.DesktopApp.exe'}
    $profile="$root\.tmp\orbit-preview"
    $ext=New-Item -Force -ItemType Directory "$profile\Extensions\OrbitPreview"
    Copy-Item -LiteralPath "$bin\OrbitPreview.dll","$bin\extension.yaml" -Destination $ext.FullName
    Start-Process -FilePath $HostPath -ArgumentList ('--userdatadir "'+$profile+'"')
}elseif($Check){
    $out=New-Item -Force -ItemType Directory "$root\.tmp\orbit-check"
    & "$bin\OrbitPreview.exe" $out.FullName | Out-Null
    if($LASTEXITCODE){throw 'Layout check failed'}
    Get-Content "$out\result.txt"
}else{
    Start-Process "$bin\OrbitPreview.exe"
}
