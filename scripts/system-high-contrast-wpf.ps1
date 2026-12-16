[CmdletBinding()]
param()

# This process is the only writer of this disposable Windows session setting.
# No direct registry/profile writes, sign-out, external desktop, or synthetic keyboard.
$ErrorActionPreference = 'Stop'
if (-not $IsWindows -or $env:GITHUB_ACTIONS -cne 'true' -or
    $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or
    $env:GITHUB_REPOSITORY -cne 'Nikilua/GameSaveCenter' -or
    $env:GITHUB_EVENT_NAME -cne 'pull_request' -or
    $env:GITHUB_HEAD_REF -cne 'dot/ui-blueprint-20261215' -or
    $env:GITHUB_BASE_REF -cne 'main' -or
    $env:GITHUB_JOB -cne 'system-high-contrast') {
    throw 'Only the dedicated disposable GitHub-hosted Windows PR job may change the session setting.'
}

$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Push-Location -LiteralPath $root
try {
    $commit = (& git rev-parse --verify HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $commit -cne $env:GSC_BUILD_COMMIT -or $commit -cnotmatch '^[0-9a-f]{40}$') {
        throw 'Exact test checkout SHA was not verified.'
    }

    $evidence = Join-Path $root 'artifacts/blueprint-system-high-contrast-wpf'
    if (Test-Path -LiteralPath $evidence) { throw 'The evidence directory must be new.' }
    New-Item -ItemType Directory -Path $evidence | Out-Null
    $probe = [ordered]@{
        Commit = $commit; Source = 'Native Windows High Contrast session; standalone WPF views with synthetic rows'
        ActualPlaynite = $false; PhysicalInput = $false; ProfilePersistenceRequested = $false
        Original = $null; Active = $null; Restored = $null; Passed = $false; Failure = $null; CleanupFailure = $null
    }

    $attemptedToggle = $false
    try {
        # Build before touching the desktop. Launch a fresh VSTest host afterwards
        # so WPF has never cached the pre-change SystemParameters or SystemColors.
        & dotnet build tests/GameSaveCenter.Playnite.Tests -c Release -m:1
        if ($LASTEXITCODE -ne 0) { throw "Windows fixture build failed ($LASTEXITCODE)." }

        Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

// Microsoft Learn: SystemParametersInfoW / HIGHCONTRASTW.
// fWinIni=0 requests no profile persistence and no settings broadcast.
public static class GscSystemHighContrastProbe
{
    private const uint GetHighContrast = 0x0042;
    private const uint SetHighContrast = 0x0043;
    private const uint Enabled = 0x0001;
    private const uint HotkeyAvailable = 0x0040; // read-only per HIGHCONTRASTW

    [StructLayout(LayoutKind.Sequential)]
    private struct HighContrast
    {
        public uint Size;
        public uint Flags;
        public IntPtr DefaultScheme;
    }

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SystemParametersInfoW(uint action, uint param, ref HighContrast data, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetSysColor(int index);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr LocalFree(IntPtr pointer);

    public sealed class Snapshot
    {
        public uint Flags { get; set; }
        public string Scheme { get; set; }
        public string PaletteSignature { get; set; }
        public bool Active { get { return (Flags & Enabled) != 0; } }
    }

    private static string Rgb(int index)
    {
        uint bgr = GetSysColor(index);
        return String.Format("#{0:X2}{1:X2}{2:X2}", bgr & 0xFF, (bgr >> 8) & 0xFF, (bgr >> 16) & 0xFF);
    }

    public static Snapshot Read()
    {
        var native = new HighContrast { Size = (uint)Marshal.SizeOf(typeof(HighContrast)) };
        if (!SystemParametersInfoW(GetHighContrast, native.Size, ref native, 0))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "SPI_GETHIGHCONTRAST failed");
        try
        {
            return new Snapshot {
                Flags = native.Flags,
                Scheme = Marshal.PtrToStringUni(native.DefaultScheme),
                PaletteSignature = "window=" + Rgb(5) + "; text=" + Rgb(8) +
                                   "; selection=" + Rgb(13) + "; selectedText=" + Rgb(14) + "; control=" + Rgb(15)
            };
        }
        finally
        {
            if (native.DefaultScheme != IntPtr.Zero) LocalFree(native.DefaultScheme);
        }
    }

    public static void Set(Snapshot original, bool active)
    {
        if (String.IsNullOrWhiteSpace(original.Scheme))
            throw new InvalidOperationException("Windows did not report a configured contrast scheme.");
        var native = new HighContrast {
            Size = (uint)Marshal.SizeOf(typeof(HighContrast)),
            Flags = (original.Flags & ~(Enabled | HotkeyAvailable)) | (active ? Enabled : 0),
            DefaultScheme = Marshal.StringToHGlobalUni(original.Scheme)
        };
        try
        {
            if (!SystemParametersInfoW(SetHighContrast, native.Size, ref native, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "SPI_SETHIGHCONTRAST failed");
        }
        finally { Marshal.FreeHGlobal(native.DefaultScheme); }
    }

    public static bool Matches(Snapshot original, Snapshot current)
    {
        return (original.Flags & ~HotkeyAvailable) == (current.Flags & ~HotkeyAvailable) &&
            String.Equals(original.Scheme, current.Scheme, StringComparison.Ordinal) &&
            String.Equals(original.PaletteSignature, current.PaletteSignature, StringComparison.Ordinal);
    }
}
'@
        $probe.Original = [GscSystemHighContrastProbe]::Read()
        if ($probe.Original.Active -or [string]::IsNullOrWhiteSpace($probe.Original.Scheme)) {
            throw 'The fresh runner must begin with system contrast off and have a configured contrast scheme.'
        }

        $attemptedToggle = $true
        [GscSystemHighContrastProbe]::Set($probe.Original, $true)
        for ($i = 0; $i -lt 40; $i++) {
            $probe.Active = [GscSystemHighContrastProbe]::Read()
            if ($probe.Active.Active -and $probe.Active.PaletteSignature -cne $probe.Original.PaletteSignature) { break }
            Start-Sleep -Milliseconds 250
        }
        if (-not $probe.Active.Active -or $probe.Active.PaletteSignature -ceq $probe.Original.PaletteSignature) {
            throw 'Windows did not expose both the active system flag and a changed native color palette; not a pass.'
        }

        $env:GSC_RUN_HIGH_CONTRAST_WPF = 'system'
        $env:GSC_HIGH_CONTRAST_WPF_EVIDENCE_DIRECTORY = Join-Path $evidence 'captures'
        $filter = 'FullyQualifiedName~GameSaveCenter.Playnite.Tests.BlueprintHighContrastStaTests'
        & dotnet test tests/GameSaveCenter.Playnite.Tests -c Release -m:1 --no-build --filter $filter --logger 'trx;LogFileName=system-high-contrast-wpf.trx' --results-directory $evidence
        if ($LASTEXITCODE -ne 0) { throw "System-mode WPF tests failed ($LASTEXITCODE)." }

        [xml] $result = Get-Content -LiteralPath (Join-Path $evidence 'system-high-contrast-wpf.trx') -Raw
        $counts = $result.TestRun.ResultSummary.Counters
        if ([int] $counts.total -ne 3 -or [int] $counts.executed -ne 3 -or
            [int] $counts.passed -ne 3 -or [int] $counts.failed -ne 0 -or
            @(Get-ChildItem -LiteralPath $env:GSC_HIGH_CONTRAST_WPF_EVIDENCE_DIRECTORY -Recurse -File -Filter '*.png').Count -ne 6) {
            throw 'Require three executed test passes and six screenshots; skips are not passes.'
        }
        $activePalette = [regex]::Match($probe.Active.PaletteSignature,
            '^window=(#[0-9A-F]{6}); text=(#[0-9A-F]{6}); selection=(#[0-9A-F]{6}); selectedText=(#[0-9A-F]{6});')
        if (-not $activePalette.Success) { throw 'The changed native palette could not be decoded.' }
        $argb = @(1..4 | ForEach-Object { '#FF' + $activePalette.Groups[$_].Value.Substring(1) })
        $expectedColors = "systemWindow=$($argb[0]); systemWindowText=$($argb[1]); systemHighlight=$($argb[2]); systemHighlightText=$($argb[3])"
        foreach ($page in 'history', 'media-inbox', 'tasks') {
            $meta = Get-Content -LiteralPath (Join-Path $env:GSC_HIGH_CONTRAST_WPF_EVIDENCE_DIRECTORY "${page}-evidence.txt") -Raw
            if ($meta -cnotmatch ('(?m)^commit=' + $commit + '\r?$') -or
                $meta -cnotmatch '(?m)^source=SystemHighContrastWpfWindow-ProductionWorkspace-SyntheticRows\r?$' -or
                $meta -cnotmatch '(?m)^overrideHighContrast=false\r?$' -or
                $meta -cnotmatch '(?m)^systemHighContrast=True\r?$' -or
                $meta -cnotmatch ('(?m)^' + [regex]::Escape($expectedColors) + '\r?$')) {
                throw "System high-contrast identity not verified: $page."
            }
        }
        $probe.Passed = $true
    }
    catch {
        $probe.Failure = $_.Exception.ToString()
        throw
    }
    finally {
        try {
            if ($attemptedToggle) {
                [GscSystemHighContrastProbe]::Set($probe.Original, $false)
                for ($i = 0; $i -lt 40; $i++) {
                    $probe.Restored = [GscSystemHighContrastProbe]::Read()
                    if ([GscSystemHighContrastProbe]::Matches($probe.Original, $probe.Restored)) { break }
                    Start-Sleep -Milliseconds 250
                }
                if (-not [GscSystemHighContrastProbe]::Matches($probe.Original, $probe.Restored)) {
                    throw 'The original Windows contrast state and colors did not restore.'
                }
            }
        }
        catch {
            $probe.Passed = $false
            $probe.CleanupFailure = $_.Exception.ToString()
            throw
        }
        finally {
            $probe | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $evidence 'system-probe.json') -Encoding utf8
        }
    }
}
finally { Pop-Location }
