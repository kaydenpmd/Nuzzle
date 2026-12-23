# Takes the Windows app's picture for its listing on apps.kaydenpmd.net: the
# window with its pretend Edge running, on the desktop of a clean Windows in
# Windows Sandbox, in Windows' own dark theme. Issun's tools/sandbox/run.ps1
# takes Issun's picture the same way, and this is that script cut down to the
# one picture. Run it from PowerShell on the PC, not Claude Code's Bash tool:
#
#   pwsh pictures/windows/run.ps1
#
# A session never runs the app on the owner's desktop (CLAUDE.md), and the
# sandbox has a desktop of its own. It needs Windows Sandbox (Windows 11 Pro,
# the optional feature Containers-DisposableClientVM) and its wsb command.
#
# The sandbox's screen is 1440 x 900 view pixels, the size of Issun's picture,
# so at this PC's 150% the picture is 2160 x 1350. The picture, the window's
# accessibility tree and a log of every step go to
# %LOCALAPPDATA%\NuzzleSandbox\<time>\out. The picture is
# listing-windows\nuzzle-windows.png there, where kaydenpmd/apps'
# scripts/screenshots.py takes it.
param(
    # The sandbox's screen, in view pixels, which the sandbox takes from this
    # PC's scale.
    [string]$Screen = "1440x900",
    # Leave the sandbox open afterwards.
    [switch]$Keep
)
$ErrorActionPreference = "Stop"
$repo = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$work = Join-Path $env:LOCALAPPDATA ("NuzzleSandbox\" + (Get-Date -Format "yyyyMMdd-HHmmss"))
$in = Join-Path $work "in"; $out = Join-Path $work "out"; $pub = Join-Path $work "publish"
New-Item -ItemType Directory -Force $in, $out | Out-Null
function Note($m) { Write-Host ("{0:HH:mm:ss} {1}" -f (Get-Date), $m) }

if (-not (Get-Command wsb -ErrorAction SilentlyContinue)) { throw "Windows Sandbox's wsb command isn't here. Turn on the optional feature Containers-DisposableClientVM and restart." }
$running = (wsb list) | Where-Object { $_ -match '^[0-9a-f-]{36}$' }
if ($running) { throw "A sandbox is already running ($running). Windows Sandbox runs one at a time, so close it first." }

# Built as build-windows.yml builds it, one self-contained .exe that runs on a
# PC with nothing installed first. The version is the commit's date, as in CI,
# because the About card can be in the picture.
$date = (git -C $repo log -1 --format=%cd --date=format:%Y.%m.%d HEAD).Trim()
$sha = (git -C $repo rev-parse --short HEAD).Trim()
Note "publishing the Windows app, $date ($sha), from $repo"
$said = dotnet publish (Join-Path $repo "windows\src\Tuner\Tuner.csproj") -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:VersionPrefix=$date -p:TunerCommit=$sha -o $pub
if ($LASTEXITCODE) { $said | Where-Object { $_ -match "error" } | ForEach-Object { Write-Host $_ }; throw "dotnet publish failed" }
Copy-Item (Join-Path $pub "Nuzzle.exe") $in
Copy-Item (Join-Path $PSScriptRoot "in-sandbox.ps1") $in

$wsb = Join-Path $work "nuzzle.wsb"
@"
<Configuration>
  <MappedFolders>
    <MappedFolder><HostFolder>$in</HostFolder><SandboxFolder>C:\NuzzleIn</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>
    <MappedFolder><HostFolder>$out</HostFolder><SandboxFolder>C:\NuzzleOut</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder>
  </MappedFolders>
</Configuration>
"@ | Set-Content $wsb -Encoding UTF8
Note "starting Windows Sandbox ($work)"
Start-Process $wsb

# The first start of a new Sandbox version downloads updates for a minute or
# two, so wait until a command runs in the signed-in session.
$id = $null; $deadline = (Get-Date).AddMinutes(10)
while ((Get-Date) -lt $deadline) {
    Start-Sleep 5
    $id = (wsb list) | Where-Object { $_ -match '^[0-9a-f-]{36}$' } | Select-Object -First 1
    if (-not $id) { continue }
    wsb exec --id $id -r ExistingLogin -c "cmd /c echo ready> C:\NuzzleOut\ready.txt" 2>$null | Out-Null
    if (Test-Path (Join-Path $out "ready.txt")) { break }
}
if (-not (Test-Path (Join-Path $out "ready.txt"))) { throw "the sandbox didn't become ready within 10 minutes" }
Note "sandbox ready ($id)"

# The sandbox draws its screen in its window on this PC, so the window is
# sized to give the screen that much room. Issun's run.ps1 says how each step
# was found.
$want = $Screen -split "x" | ForEach-Object { [int]$_ }
Add-Type -Namespace NuzzleSandbox -Name Win -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
[DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
public struct RECT { public int Left, Top, Right, Bottom; }
'@
$window = Get-Process | Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle -match "Sandbox" } | Select-Object -First 1
if ($window) {
    $extraW = 0; $extraH = 0
    foreach ($try in 1..3) {
        $outer = New-Object NuzzleSandbox.Win+RECT; $inner = New-Object NuzzleSandbox.Win+RECT
        [NuzzleSandbox.Win]::GetWindowRect($window.MainWindowHandle, [ref]$outer) | Out-Null
        [NuzzleSandbox.Win]::GetClientRect($window.MainWindowHandle, [ref]$inner) | Out-Null
        $edgeW = ($outer.Right - $outer.Left) - $inner.Right; $edgeH = ($outer.Bottom - $outer.Top) - $inner.Bottom
        # 0x0014 is SWP_NOZORDER | SWP_NOACTIVATE.
        [NuzzleSandbox.Win]::SetWindowPos($window.MainWindowHandle, [IntPtr]::Zero, 0, 0, $want[0] + $extraW + $edgeW, $want[1] + $extraH + $edgeH, 0x0014) | Out-Null
        Start-Sleep 5
        $sizeFile = Join-Path $out "screen.txt"
        Remove-Item $sizeFile -ErrorAction SilentlyContinue
        # This probe isn't DPI aware, so it reads the screen in view pixels,
        # the unit $Screen is given in.
        wsb exec --id $id -r ExistingLogin -c "cmd /c powershell.exe -NoProfile -Command `"Add-Type -AssemblyName System.Windows.Forms; `$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; `$b.Width.ToString() + 'x' + `$b.Height | Out-File C:\NuzzleOut\screen.txt -Encoding ascii`"" | Out-Null
        $got = (Get-Content $sizeFile -ErrorAction SilentlyContinue | Select-Object -First 1)
        Note "try ${try}: the sandbox's screen is $got for $Screen"
        if (-not $got -or $got.Trim() -eq $Screen) { break }
        $have = $got.Trim() -split "x" | ForEach-Object { [int]$_ }
        $extraW += $want[0] - $have[0]; $extraH += $want[1] - $have[1]
    }
} else { Note "no sandbox window found, so the screen keeps its size" }

Note "taking the picture"
wsb exec --id $id -r ExistingLogin -c "cmd /c powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\NuzzleIn\in-sandbox.ps1 > C:\NuzzleOut\powershell.txt 2>&1" | Out-Null
$err = Get-Content (Join-Path $out "powershell.txt") -ErrorAction SilentlyContinue
if ($err) { Write-Host "  PowerShell said:"; $err | ForEach-Object { Write-Host "  $_" } }
$log = Join-Path $out "log.txt"
Get-Content $log -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  $_" }
if (-not $Keep) { wsb stop --id $id | Out-Null; Note "sandbox closed" }
$picture = Join-Path $out "listing-windows\nuzzle-windows.png"
if (Test-Path $picture) { Note "the picture: $picture" } else { throw "no picture; the log is $log" }
