# Runs INSIDE Windows Sandbox (Windows PowerShell 5.1, the signed-in user's
# session), started by run.ps1 through `wsb exec`. Puts the desktop in
# Windows' own dark theme, opens the window with its pretend Edge, plays the
# toy as a person would through UI Automation, and takes the screen. The
# moment is the one the iPhone's picture and the Windows app's --demo-phase
# running show: every switch on, every slider three fifths of the way along,
# and Wave chosen. Issun's tools/sandbox/test.ps1 has the same steps for
# Issun's picture, and says how each was found.
$ErrorActionPreference = "Continue"
$out = "C:\NuzzleOut"
$log = Join-Path $out "log.txt"
function Say($m) { Add-Content -Path $log -Value ("{0:HH:mm:ss.fff} {1}" -f (Get-Date), $m) -Encoding UTF8 }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
# Real pixels throughout, as UI Automation and CopyFromScreen give them.
# Windows PowerShell isn't DPI aware, and at 150% it reads a 2160 x 1350
# screen as 1440 x 900. -4 is DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2.
Add-Type -Namespace NuzzleTest -Name Dpi -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value); [DllImport("user32.dll")] public static extern uint GetDpiForSystem();'
[NuzzleTest.Dpi]::SetProcessDpiAwarenessContext([IntPtr]-4) | Out-Null
# The mouse, for a click as a person makes one.
Add-Type -Namespace NuzzleTest -Name Mouse -MemberDefinition '[DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);'
$AE = [System.Windows.Automation.AutomationElement]
$Tree = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]

function Shot($path, $el) {
    try {
        if ($el) { $r = $el.Current.BoundingRectangle; $x = [int]$r.X; $y = [int]$r.Y; $w = [int]$r.Width; $h = [int]$r.Height }
        else { $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $x = $b.X; $y = $b.Y; $w = $b.Width; $h = $b.Height }
        New-Item -ItemType Directory -Force (Split-Path (Join-Path $out $path)) | Out-Null
        $bmp = New-Object System.Drawing.Bitmap $w, $h
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size)
        $bmp.Save((Join-Path $out $path), [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
        Say "took $path (${w}x${h})"
    } catch { Say "taking $path failed: $($_.Exception.Message)" }
}

function Visible($root, $type) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $type)
    return @($root.FindAll($Tree::Descendants, $cond) | Where-Object { -not $_.Current.IsOffscreen })
}

function Dump($el) {
    Say "--- the window's visible elements"
    foreach ($e in $el.FindAll($Tree::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
        $c = $e.Current
        if ($c.IsOffscreen -or -not $c.Name) { continue }
        $extra = ""
        try { $extra = " = " + $e.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current.Value } catch {}
        try { $extra = " [" + $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState + "]" } catch {}
        try { if ($e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected) { $extra = " [selected]" } } catch {}
        Say ("  {0}: {1}{2}" -f ($c.ControlType.ProgrammaticName -replace "ControlType\.", ""), ($c.Name -replace "`r?`n", " / "), $extra)
    }
}

Say "##### the Windows app's picture for its listing"
# Windows' dark theme as Settings applies it, its wallpaper included.
$theme = "C:\Windows\Resources\Themes\dark.theme"
if (Test-Path $theme) {
    Start-Process $theme
    Start-Sleep 8
    Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep 2
    Say "applied $theme"
} else { Say "no $theme, so the desktop keeps its theme" }
# The taskbar takes the dark theme only when Explorer restarts, and the
# desktop's icons go, so the picture shows the window on the wallpaper.
Set-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" HideIcons 1 -Type DWord
Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
Start-Sleep 6
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer; Start-Sleep 6 }
Say "restarted Explorer with the desktop's icons hidden"
$screen = [System.Windows.Forms.Screen]::PrimaryScreen
Say "screen $($screen.Bounds.Width)x$($screen.Bounds.Height), work area $($screen.WorkingArea.Width)x$($screen.WorkingArea.Height), at $([NuzzleTest.Dpi]::GetDpiForSystem() * 100 / 96)%"

$p = Start-Process "C:\NuzzleIn\Nuzzle.exe" -ArgumentList "--demo" -PassThru
Say "started Nuzzle.exe --demo, process $($p.Id)"
$w = $null; $deadline = (Get-Date).AddSeconds(60)
$titled = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, "Nuzzle")
while (-not $w -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500; $w = $AE::RootElement.FindFirst($Tree::Children, $titled) }
if (-not $w) { Say "FAIL the window didn't open within 60 s"; Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; exit 1 }
$r = $w.Current.BoundingRectangle
Say "the window is at $([int]$r.X),$([int]$r.Y), $([int]$r.Width)x$([int]$r.Height)"

# The pretend toy is found 1.5 s in, then connects, and its sliders appear.
$sliders = @(); $deadline = (Get-Date).AddSeconds(30)
while ($sliders.Count -eq 0 -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500; $sliders = Visible $w $CT::Slider }
if ($sliders.Count -eq 0) { Say "FAIL the pretend toy had no sliders 30 s in"; Dump $w; Shot "unfinished.png" $null; Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; exit 1 }
Start-Sleep 1

# Every switch on.
foreach ($e in $w.FindAll($Tree::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::IsTogglePatternAvailableProperty, $true)))) {
    $toggle = $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    if ($toggle.Current.ToggleState -ne [System.Windows.Automation.ToggleState]::On) { $toggle.Toggle(); Say "turned on $($e.Current.Name)" }
}
Start-Sleep 1
# Every slider three fifths of the way along, in whole steps, with Top at 90
# and Bottom at 10, as --demo-phase running sets them (Startup/Screenshot.cs).
foreach ($e in (Visible $w $CT::Slider)) {
    $name = $e.Current.Name
    if ($name -eq "Cycle") { continue }
    $range = $e.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
    $step = if ($range.Current.SmallChange -gt 0) { $range.Current.SmallChange } else { 1 }
    $value = switch ($name) { "Top" { 90 } "Bottom" { 10 } default { [math]::Round($range.Current.Maximum * 3 / 5 / $step) * $step } }
    $range.SetValue($value)
    Say "set $name to $value of $($range.Current.Maximum)"
}
Start-Sleep 1
$wave = $w.FindFirst($Tree::Descendants, (New-Object System.Windows.Automation.AndCondition(
    (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, "Wave")),
    (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::RadioButton)))))
# Moves the pointer to x, y in steps of real mouse input, so the window under
# it sees it come and go. A jump with SetCursorPos left Wave drawn as it is
# under the pointer (run 20261217-124901). 0x8001 is MOUSEEVENTF_MOVE |
# MOUSEEVENTF_ABSOLUTE, whose coordinates run from 0 to 65535 across the
# screen.
function MoveMouse($x, $y) {
    $b = $screen.Bounds
    $p = [System.Windows.Forms.Cursor]::Position
    foreach ($i in 1..10) {
        $sx = $p.X + ($x - $p.X) * $i / 10; $sy = $p.Y + ($y - $p.Y) * $i / 10
        [NuzzleTest.Mouse]::mouse_event(0x8001, [uint32]($sx * 65535 / ($b.Width - 1)), [uint32]($sy * 65535 / ($b.Height - 1)), 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 20
    }
}

# Wave is clicked with the mouse. Chosen through UI Automation, it left the
# keyboard's focus box around Steady (run 20261217-124627), which a person
# using the mouse never sees. The pointer then goes to the wallpaper, and
# CopyFromScreen leaves the pointer out.
if ($wave) {
    $r = $wave.Current.BoundingRectangle
    MoveMouse ($r.X + $r.Width / 2) ($r.Y + $r.Height / 2)
    Start-Sleep -Milliseconds 300
    # 0x0002 and 0x0004 are MOUSEEVENTF_LEFTDOWN and MOUSEEVENTF_LEFTUP.
    [NuzzleTest.Mouse]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    [NuzzleTest.Mouse]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 300
    MoveMouse 60 ($screen.Bounds.Height / 2)
    $chosen = $wave.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected
    Say "clicked Wave at $([int]($r.X + $r.Width / 2)),$([int]($r.Y + $r.Height / 2)); chosen: $chosen"
} else { Say "no Wave, so the toy has no patterns" }
Start-Sleep 3

Dump $w
Shot "window.png" $w
Shot "listing-windows\nuzzle-windows.png" $null
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
Copy-Item "$env:LOCALAPPDATA\Nuzzle\nuzzle.log" $out -ErrorAction SilentlyContinue
Say "##### done"
