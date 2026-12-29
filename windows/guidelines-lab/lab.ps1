param([string]$Case = "dark", [string]$Exe, [string]$Out = "C:\LabOut")
# The lab for the check of Nuzzle for Windows against Microsoft's design
# guidance. GitHub's Windows machines run it (guidelines-lab.yml). It opens
# the app with --demo, the pretend toy that touches no Bluetooth, and
# photographs the real window: its frame and title bar, text sizes, contrast
# themes, each Tab stop, sizes, the log, the scroll bar, and the message box of
# a start that fails. It is Issun's lab of Dec 27, 2026, cut down to Nuzzle's
# one window. The branch isn't for merging.
#
# Windows PowerShell 5.1 runs it, which reads a file without a byte order mark
# as ANSI, so everything here is ASCII.
#
# -Case is dark, light, dark-text225, light-text150, contrast- with a theme
# file's name, focus or log. The pictures and report.txt go to -Out.
$ErrorActionPreference = "Continue"
New-Item -ItemType Directory -Force $Out | Out-Null
$report = Join-Path $Out "report.txt"
function Say($m) { Add-Content -Path $report -Value ("{0:HH:mm:ss.fff} {1}" -f (Get-Date), $m) -Encoding UTF8 }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing, WindowsBase
Add-Type @"
using System; using System.Text; using System.Runtime.InteropServices;
public static class Lab {
    [DllImport("user32")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32")] public static extern uint GetDpiForSystem();
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32")] public static extern void mouse_event(uint f, uint x, uint y, uint d, UIntPtr e);
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool r);
    [DllImport("user32")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string c, string t);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowExW(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32")] public static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public static string Title(IntPtr h) { StringBuilder s = new StringBuilder(256); GetWindowTextW(h, s, 256); return s.ToString(); }
    public static string Inside(IntPtr h) { RECT r; GetClientRect(h, out r); return (r.Right - r.Left) + "x" + (r.Bottom - r.Top); }
    // A message box's button, pressed with BM_CLICK, which needs no focus.
    public static bool ClickBox(string title, string button) {
        IntPtr box = FindWindowW("#32770", title); if (box == IntPtr.Zero) return false;
        IntPtr b = FindWindowExW(box, IntPtr.Zero, "Button", button); if (b == IntPtr.Zero) return false;
        SendMessageW(b, 0x00F5, IntPtr.Zero, IntPtr.Zero); return true;
    }
}
"@
# Real pixels throughout, as UI Automation and CopyFromScreen give them. -4 is
# DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2.
[Lab]::SetProcessDpiAwarenessContext([IntPtr]-4) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]
$Tree = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$Any = [System.Windows.Automation.Condition]::TrueCondition
function Prop($property, $value) { return New-Object System.Windows.Automation.PropertyCondition($property, $value) }
function Both($a, $b) { return New-Object System.Windows.Automation.AndCondition($a, $b) }
function Kind($c) { return $c.ControlType.ProgrammaticName -replace "ControlType\.", "" }
function Flat($text) { return "$text" -replace "\s+", " " }

# The window that has the keyboard, by its title.
function Fore { return "'" + [Lab]::Title([Lab]::GetForegroundWindow()) + "'" }
function Focused {
    try {
        $c = $AE::FocusedElement.Current; $r = $c.BoundingRectangle
        return ("{0} '{1}' at {2:F0},{3:F0}, {4:F0}x{5:F0}" -f (Kind $c), (Flat $c.Name), $r.X, $r.Y, $r.Width, $r.Height)
    } catch { return "nothing that UI Automation can name ($($_.Exception.Message))" }
}

# A picture of an element as the screen shows it, or of the whole screen.
function Shot($name, $el) {
    try {
        if ($el) { $r = $el.Current.BoundingRectangle; $x = [int]$r.X; $y = [int]$r.Y; $wide = [int]$r.Width; $high = [int]$r.Height }
        else { $b = $screen.Bounds; $x = $b.X; $y = $b.Y; $wide = $b.Width; $high = $b.Height }
        $bmp = New-Object System.Drawing.Bitmap $wide, $high
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size)
        $bmp.Save((Join-Path $Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
        Say "picture $name.png (${wide}x${high}), in front: $(Fore)"
    } catch { Say "picture $name failed: $($_.Exception.Message)" }
}

# The pointer moves in steps of real mouse input, so the window under it sees
# it come and go. A jump with SetCursorPos left a control drawn as it is under
# the pointer (Nuzzle's pictures/windows/in-sandbox.ps1). 0x8001 is
# MOUSEEVENTF_MOVE with MOUSEEVENTF_ABSOLUTE, from 0 to 65535 across the screen.
function MoveMouse($x, $y) {
    $b = $screen.Bounds; $from = [System.Windows.Forms.Cursor]::Position
    foreach ($i in 1..10) {
        $sx = $from.X + ($x - $from.X) * $i / 10; $sy = $from.Y + ($y - $from.Y) * $i / 10
        [Lab]::mouse_event(0x8001, [uint32]($sx * 65535 / ($b.Width - 1)), [uint32]($sy * 65535 / ($b.Height - 1)), 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 20
    }
    # Where a machine doesn't take that input, the pointer is put there.
    $at = [System.Windows.Forms.Cursor]::Position
    if ([Math]::Abs($at.X - $x) -gt 3 -or [Math]::Abs($at.Y - $y) -gt 3) {
        [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point ([int]$x), ([int]$y)
        Say "the pointer was at $($at.X),$($at.Y) after moving toward $x,$y, so it was put there"
    }
}
function LeftClick { [Lab]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [Lab]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) }
# The pointer rests on the desktop at the screen's right edge, off every window.
function Park { MoveMouse ($screen.Bounds.Width - 6) ([int]($screen.Bounds.Height / 2)); Start-Sleep -Milliseconds 150 }
function Keys($k, $ms) { [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds $ms }

# A top-level window by its title. $box is $true for a message box, $false
# for any other window and $null for either: the app's window and its
# message box are both called Nuzzle.
function FindTop($name, $box, $seconds) {
    $cond = Prop ($AE::NameProperty) $name
    $deadline = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $deadline) {
        foreach ($e in $AE::RootElement.FindAll($Tree::Children, $cond)) {
            if ($null -eq $box -or (($e.Current.ClassName -eq "#32770") -eq $box)) { return $e }
        }
        Start-Sleep -Milliseconds 250
    }
    return $null
}
function IsFront($w) { return [Lab]::GetForegroundWindow() -eq [IntPtr]$w.Current.NativeWindowHandle }
# Brings a window forward. Windows may refuse a program that isn't in front
# itself, and then a click on the title bar's empty middle does it, which
# moves nothing inside the window.
function Front($w) {
    $h = [IntPtr]$w.Current.NativeWindowHandle
    if ([Lab]::GetForegroundWindow() -eq $h) { return }
    [Lab]::SetForegroundWindow($h) | Out-Null; Start-Sleep -Milliseconds 400
    if ([Lab]::GetForegroundWindow() -eq $h) { return }
    $r = $w.Current.BoundingRectangle
    MoveMouse ([int]($r.X + $r.Width / 2)) ([int]($r.Y + 16)); Start-Sleep -Milliseconds 150; LeftClick; Start-Sleep -Milliseconds 700; Park
    Say "brought forward with a click on the title bar. In front now: $(Fore)"
}

function Visible($root, $type) { return @($root.FindAll($Tree::Descendants, (Prop ($AE::ControlTypeProperty) $type)) | Where-Object { -not $_.Current.IsOffscreen }) }
function Named($root, $name, $type) { return $root.FindFirst($Tree::Descendants, (Both (Prop ($AE::NameProperty) $name) (Prop ($AE::ControlTypeProperty) $type))) }

# What the window shows, for the report.
function Dump($el, $label) {
    Say "--- ${label}: what the window shows"
    foreach ($e in $el.FindAll($Tree::Descendants, $Any)) {
        $c = $e.Current
        if ($c.IsOffscreen -or -not $c.Name) { continue }
        $extra = ""
        try { $extra = " = " + $e.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current.Value } catch {}
        try { $extra = " [" + $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState + "]" } catch {}
        try { if ($e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected) { $extra = " [selected]" } } catch {}
        Say ("  {0}: {1}{2}" -f (Kind $c), (Flat $c.Name), $extra)
    }
}
# Every element with what a screen reader and the keyboard get from it.
function Deep($el, $file) {
    $rows = @()
    foreach ($e in $el.FindAll($Tree::Subtree, $Any)) {
        $c = $e.Current; $r = $c.BoundingRectangle
        $h = ""; try { $h = "$($e.GetCurrentPropertyValue([System.Windows.Automation.AutomationElementIdentifiers]::HeadingLevelProperty))" } catch {}
        $rows += ("{0} | {1} | id={2} | help={3} | key={4}/{5} | focusable={6} | enabled={7} | off={8} | heading={9} | {10:F0},{11:F0} {12:F0}x{13:F0}" -f (Kind $c), (Flat $c.Name), $c.AutomationId, $c.HelpText, $c.AccessKey, $c.AcceleratorKey, $c.IsKeyboardFocusable, $c.IsEnabled, $c.IsOffscreen, $h, $r.X, $r.Y, $r.Width, $r.Height)
    }
    Set-Content -Path (Join-Path $Out $file) -Value $rows -Encoding UTF8
    Say "$file has $($rows.Count) elements"
}

# The page's scroller: the tallest element that can scroll.
function Scroller($w) {
    $s = $null
    foreach ($e in $w.FindAll($Tree::Descendants, (Prop ($AE::IsScrollPatternAvailableProperty) $true))) {
        try {
            $p = $e.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern); $r = $e.Current.BoundingRectangle
            if (-not $s -or $r.Height -gt $s.R.Height) { $s = @{ P = $p; R = $r } }
        } catch {}
    }
    return $s
}
function PageAt($s) { if ($s) { return "$([int]$s.P.Current.VerticalScrollPercent)%" } else { return "no page that scrolls" } }
# The window at each place the page scrolls to, from top to bottom, or one
# picture of a page that fits. Leaves the page at its top.
function Scrolls($w, $name) {
    $s = Scroller $w
    if (-not $s -or -not $s.P.Current.VerticallyScrollable) { Say "$name fits, so the page doesn't scroll"; Shot $name $w; return }
    $view = $s.P.Current.VerticalViewSize
    $n = [int][Math]::Min(5, [Math]::Max(2, [Math]::Ceiling(100 / [Math]::Max(5, $view))))
    Say "$name scrolls. The window shows $([int]$view)% of the page, so $n pictures"
    for ($i = 0; $i -lt $n; $i++) {
        $s.P.SetScrollPercent(-1, 100 * $i / ($n - 1)); Start-Sleep -Milliseconds 600; Shot "$name-$($i + 1)of$n" $w
    }
    $s.P.SetScrollPercent(-1, 0); Start-Sleep -Milliseconds 400
}
# The scroll bar, at the foot of the page: thin while the pointer is on the
# page, and wide while the pointer rests on it.
function ScrollBar($w, $name, $both) {
    $s = Scroller $w
    if (-not $s -or -not $s.P.Current.VerticallyScrollable) { Say "$name doesn't scroll, so it has no scroll bar"; return }
    $s.P.SetScrollPercent(-1, 100); Start-Sleep -Milliseconds 500
    $r = $s.R; $y = [int]($r.Y + $r.Height / 2)
    MoveMouse ([int]($r.Right - 20)) $y; Start-Sleep -Milliseconds 600
    if ($both) { Shot "$name-pointer-on-the-page" $w }
    MoveMouse ([int]($r.Right - 5)) $y; Start-Sleep -Milliseconds 1500; Shot "$name-pointer-on-the-scroll-bar" $w
    Park; Start-Sleep -Milliseconds 300
    $s.P.SetScrollPercent(-1, 0); Start-Sleep -Milliseconds 400
}

function Size($w, $x, $y, $wide, $high) {
    $h = [IntPtr]$w.Current.NativeWindowHandle
    [Lab]::MoveWindow($h, $x, $y, $wide, $high, $true) | Out-Null; Start-Sleep -Milliseconds 1200
    $r = $w.Current.BoundingRectangle
    Say "asked for ${wide}x${high} at $x,$y and got $([int]$r.Width)x$([int]$r.Height) at $([int]$r.X),$([int]$r.Y), $([Lab]::Inside($h)) inside"
}

# Tab from wherever the keyboard is until the order comes round, with each
# stop in a text file and, where asked, a picture of the window at each.
function TabWalk($w, $name, $max, $pictures) {
    Front $w; $lines = @(); $start = $null; $first = $null
    for ($i = 0; $i -lt $max; $i++) {
        try { $c = $AE::FocusedElement.Current } catch { $lines += ("{0:D2} nothing that UI Automation can name" -f $i); Keys "{TAB}" 450; continue }
        $r = $c.BoundingRectangle
        $key = "$($c.ControlType.Id) $($c.Name) $($c.AutomationId)"
        if ($i -ge 2 -and ($key -eq $start -or $key -eq $first)) { break }
        if ($i -eq 0 -and $c.IsKeyboardFocusable) { $start = $key }
        if ($i -eq 1) { $first = $key }
        $lines += ("{0:D2} {1} '{2}' id={3} at {4:F0},{5:F0}, {6:F0}x{7:F0}" -f $i, (Kind $c), (Flat $c.Name), $c.AutomationId, $r.X, $r.Y, $r.Width, $r.Height)
        if ($pictures) { Shot ("{0}-{1:D2}" -f $name, $i) $w }
        Keys "{TAB}" 450
    }
    Set-Content -Path (Join-Path $Out "$name-order.txt") -Value $lines -Encoding UTF8
    Say "${name}: $($lines.Count) lines in $name-order.txt"
}

function FocusOn($w, $name) {
    $e = $w.FindFirst($Tree::Descendants, (Both (Prop ($AE::NameProperty) $name) (Prop ($AE::IsKeyboardFocusableProperty) $true)))
    if (-not $e) { Say "FAIL nothing that takes the keyboard is called '$name'"; return $false }
    try { $e.SetFocus() } catch { Say "no focus on '$name': $($_.Exception.Message)" }
    Start-Sleep -Milliseconds 300; return $true
}
# The log's box is there only while the log is open, on screen or scrolled
# out of view.
function LogBox($w) { return Named $w "Log" ($CT::Edit) }
# What the log's box holds, by its first and last line. UI Automation gives
# the whole text as the part in view, so this doesn't say where the box is
# scrolled to. LogInView and the pictures say that.
function LogHolds($w) {
    $e = LogBox $w; if (-not $e) { return "isn't there" }
    try {
        $lines = @($e.GetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern).DocumentRange.GetText(-1) -split "[`r`n]+" | Where-Object { $_.Trim() })
        if ($lines.Count -eq 0) { return "holds no lines" }
        return "holds $($lines.Count) lines, from '$(Flat $lines[0])' to '$(Flat $lines[-1])'"
    } catch { return "can't be read ($($_.Exception.Message))" }
}
# The first and the last line that the log's box has in view, each read at a
# point 13 pixels inside the box. The pictures are the check on it.
function LogInView($w) {
    $e = LogBox $w; if (-not $e) { return "not there" }
    try {
        $r = $e.Current.BoundingRectangle
        if ($e.Current.IsOffscreen -or $r.IsEmpty) { return "out of view" }
        $text = $e.GetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern)
        $lines = @(foreach ($y in @(($r.Y + 13), ($r.Y + $r.Height - 13))) {
            $range = $text.RangeFromPoint([System.Windows.Point]::new($r.X + 60, $y))
            $range.ExpandToEnclosingUnit([System.Windows.Automation.Text.TextUnit]::Line)
            "'" + (Flat $range.GetText(200)).Trim() + "'"
        })
        return "in view from $($lines[0]) to $($lines[1])"
    } catch { return "in view, but its lines can't be read at a point ($($_.Exception.Message))" }
}
# The wheel, turned by this many notches in one piece of real mouse input.
# Down is positive here. 0x0800 is MOUSEEVENTF_WHEEL. Its amount is a signed
# number, which the declaration above takes as an unsigned one.
function Wheel($notches) {
    $d = -120 * $notches; if ($d -lt 0) { $d += 4294967296 }
    [Lab]::mouse_event(0x0800, 0, 0, [uint32]$d, [UIntPtr]::Zero)
}
# Twelve notches down with the pointer on the Log row's left end. The page
# that comes under the pointer there has no box of its own to take the wheel.
# Leaves the pointer parked.
function WheelDown($w) {
    $row = Named $w "Log" ($CT::Button)
    if (-not $row -or $row.Current.IsOffscreen) { Say "FAIL the Log row isn't in view for the wheel"; return }
    $r = $row.Current.BoundingRectangle
    MoveMouse ([int]($r.X + 25)) ([int]($r.Y + 35)); Start-Sleep -Milliseconds 300
    foreach ($i in 1..4) { Wheel 3; Start-Sleep -Milliseconds 150 }
    Start-Sleep -Milliseconds 700; Park
}
# Tab, as a person presses it, until the keyboard is on the control with this
# name and kind.
function TabTo($name, $type, $max = 14) {
    for ($i = 0; $i -le $max; $i++) {
        try { $c = $AE::FocusedElement.Current; if ($c.Name -eq $name -and $c.ControlType.Id -eq $type.Id) { return $true } } catch {}
        if ($i -lt $max) { Keys "{TAB}" 350 }
    }
    Say "FAIL Tab didn't reach '$name' in $max presses. The keyboard is on $(Focused)"; return $false
}
# Where the keyboard is at each of these times, in milliseconds from now.
function Watch($what, $at) {
    $from = Get-Date
    foreach ($ms in $at) {
        $wait = $ms - ((Get-Date) - $from).TotalMilliseconds
        if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]$wait) }
        Say "$ms ms ${what}: the keyboard is on $(Focused)"
    }
}
# Opens the log as the keyboard does, with Space on its row.
function OpenLog($w) {
    Front $w
    if (FocusOn $w "Log") { Say "focus put on the Log row: $(Focused)"; Keys " " 1200; Say "after Space on the Log row: $(Focused)" }
    if (-not (LogBox $w)) {
        foreach ($x in $w.FindAll($Tree::Descendants, (Prop ($AE::IsExpandCollapsePatternAvailableProperty) $true))) {
            try { $x.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Say "opened '$($x.Current.Name)' through UI Automation, because Space didn't" } catch {}
        }
        Start-Sleep -Milliseconds 1200
    }
    if (LogBox $w) { Say "ok the log is open" } else { Say "FAIL the log didn't open" }
}

# Wave, clicked with the mouse as a person clicks it.
function ChooseWave($w) {
    $wave = Named $w "Wave" ($CT::RadioButton)
    if (-not $wave) { Say "FAIL no Wave"; return }
    if ($wave.Current.IsOffscreen) { try { $wave.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView(); Start-Sleep -Milliseconds 600 } catch { Say "Wave couldn't be scrolled to: $($_.Exception.Message)" } }
    $r = $wave.Current.BoundingRectangle; $x = [int]($r.X + $r.Width / 2); $y = [int]($r.Y + $r.Height / 2)
    Front $w
    MoveMouse $x $y; Start-Sleep -Milliseconds 300; LeftClick; Start-Sleep -Milliseconds 500; Park
    $select = $null; try { $select = $wave.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern) } catch {}
    if ($select -and $select.Current.IsSelected) { Say "clicked Wave at $x,$y" }
    elseif ($select) { $select.Select(); Start-Sleep -Milliseconds 500; Say "Wave chosen through UI Automation, because the click at $x,$y didn't choose it" }
    else { Say "FAIL Wave can't be chosen" }
}
# Every level three fifths of the way along, as --demo-phase running has it.
function SetLevels($w) {
    foreach ($e in $w.FindAll($Tree::Descendants, (Prop ($AE::ControlTypeProperty) ($CT::Slider)))) {
        $n = $e.Current.Name; if ($n -eq "Cycle") { continue }
        try {
            $range = $e.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern)
            $step = $range.Current.SmallChange; if ($step -le 0) { $step = 1 }
            $value = [Math]::Round($range.Current.Maximum * 3 / 5 / $step) * $step
            $range.SetValue($value); Say "set $n to $value of $($range.Current.Maximum)"
        } catch { Say "FAIL couldn't set ${n}: $($_.Exception.Message)" }
    }
}

function LogLines { if (Test-Path $log) { return @(Get-Content $log -Encoding UTF8) } else { return @() } }
function Since($before) { foreach ($l in (@(LogLines) | Select-Object -Skip $before -First 14)) { Say "    log: $l" } }
function StartApp {
    $p = Start-Process $Exe -ArgumentList "--demo" -PassThru; $null = $p.Handle
    Say "started Nuzzle.exe --demo, process $($p.Id)"
    return $p
}
# The pretend toy is found a second and a half in, and its sliders come then.
function Ready($w) {
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $deadline) {
        if (@(Visible $w ($CT::Slider)).Count -gt 0) { Start-Sleep -Milliseconds 1200; return $true }
        Start-Sleep -Milliseconds 300
    }
    Say "FAIL the pretend toy had no sliders 30 s in"; Dump $w "unfinished"; Shot "unfinished" $null
    return $false
}
function CloseApp($w, $p) {
    try { $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } catch { Say "couldn't close the window: $($_.Exception.Message)" }
    if ($p.WaitForExit(8000)) { Say "ok the window closed and Nuzzle ended with code $($p.ExitCode)" }
    else { Say "FAIL Nuzzle was still running 8 s after its window was closed"; Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
}
# A start that fails: an argument the app doesn't know, which ends it with a
# message box before it makes a window or a radio.
function FailingStart($name, $screenToo) {
    $q = Start-Process $Exe -ArgumentList "--demo", "--mistyped" -PassThru; $null = $q.Handle
    Say "started Nuzzle.exe --demo --mistyped, process $($q.Id)"
    $box = FindTop "Nuzzle" $true 60
    if (-not $box) { Say "FAIL no message box from a start that fails"; Shot "$name-no-box" $null; Stop-Process -Id $q.Id -Force -ErrorAction SilentlyContinue; return }
    Start-Sleep -Milliseconds 800
    $r = $box.Current.BoundingRectangle
    Say "the message box is $([int]$r.Width)x$([int]$r.Height) at $([int]$r.X),$([int]$r.Y). In front: $(Fore). The keyboard is on $(Focused)"
    foreach ($e in $box.FindAll($Tree::Descendants, $Any)) { Say ("  {0}: {1}" -f (Kind $e.Current), ($e.Current.Name -replace "\r?\n", " / ")) }
    if (-not (IsFront $box)) { Front $box }
    Shot $name $box
    if ($screenToo) { Shot "$name-screen" $null }
    if ([Lab]::ClickBox("Nuzzle", "OK")) { Say "pressed OK" } else { Say "FAIL the box has no OK button" }
    if ($q.WaitForExit(8000)) { Say "ok Nuzzle ended after OK with code $($q.ExitCode)" }
    else { Say "FAIL Nuzzle was still running 8 s after OK"; Stop-Process -Id $q.Id -Force -ErrorAction SilentlyContinue }
}
function Finish {
    Copy-Item $log $Out -ErrorAction SilentlyContinue
    Say "##### done"
}

if ($Case -eq "selftest") { Say "definitions loaded"; return }
if (-not $Exe -or -not (Test-Path $Exe)) { Say "FAIL no app at '$Exe'"; return }

# ---- the desktop
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force | Out-Null } catch { Say "resolution: $($_.Exception.Message)" }
Start-Sleep 2
$screen = [System.Windows.Forms.Screen]::PrimaryScreen
Say "case $Case, screen $($screen.Bounds.Width)x$($screen.Bounds.Height), work area $($screen.WorkingArea.Width)x$($screen.WorkingArea.Height), scale $([Lab]::GetDpiForSystem() * 100 / 96)%, $([Environment]::OSVersion.VersionString)"
$personalize = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"
if (-not (Test-Path $personalize)) { New-Item $personalize -Force | Out-Null }
$light = [int]($Case -like "light*")
Set-ItemProperty $personalize AppsUseLightTheme $light -Type DWord; Set-ItemProperty $personalize SystemUsesLightTheme $light -Type DWord
Set-ItemProperty $personalize EnableTransparency 1 -Type DWord
if ($Case -match "text(\d+)") {
    $k = "HKCU:\Software\Microsoft\Accessibility"; if (-not (Test-Path $k)) { New-Item $k -Force | Out-Null }
    Set-ItemProperty $k TextScaleFactor ([int]$Matches[1]) -Type DWord; Say "text size $($Matches[1])%"
}
if ($Case -match "contrast-(\w+)") {
    $themes = "C:\Windows\Resources\Ease of Access Themes"
    Say "contrast themes here: $((Get-ChildItem $themes -Filter *.theme).Name -join ', ')"
    $t = Get-ChildItem $themes -Filter "$($Matches[1]).theme" | Select-Object -First 1
    if ($t) { Start-Process $t.FullName; Start-Sleep 8; Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1 } else { Say "FAIL no theme file for $Case" }
    Say "contrast theme on: $([System.Windows.Forms.SystemInformation]::HighContrast)"
    $colors = Get-ItemProperty "HKCU:\Control Panel\Colors" -ErrorAction SilentlyContinue
    if ($colors) { Say "its colors, as red green blue: Window $($colors.Window), WindowText $($colors.WindowText), Hilight $($colors.Hilight), HilightText $($colors.HilightText), HotTrackingColor $($colors.HotTrackingColor), GrayText $($colors.GrayText), ButtonFace $($colors.ButtonFace), ButtonText $($colors.ButtonText)" }
}
$full = $Case -eq "dark"
$tabPictures = @("dark", "contrast-hcwhite") -contains $Case
$log = Join-Path $env:LOCALAPPDATA "Nuzzle\nuzzle.log"
Park

$p = StartApp
$w = FindTop "Nuzzle" $false 90
if (-not $w) { Say "FAIL the window didn't open within 90 s"; Shot "no-window" $null; Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; Finish; return }
Shot "as-it-opens" $w
Say "as it opens, in front: $(Fore). The keyboard is on $(Focused)"
$ready = Ready $w
# Read once the window has its size, which it gets just after its title.
$hwnd = [IntPtr]$w.Current.NativeWindowHandle; $open = $w.Current.BoundingRectangle
Say "the window opened at $([int]$open.X),$([int]$open.Y), $([int]$open.Width)x$([int]$open.Height) with Windows' frame, $([Lab]::Inside($hwnd)) inside, at $([Lab]::GetDpiForWindow($hwnd)) dpi, class $($w.Current.ClassName)"
Say "the toy is ready: $ready. In front: $(Fore). The keyboard is on $(Focused)"
foreach ($l in (@(LogLines) | Select-Object -First 2)) { Say "    log: $l" }

if ($Case -eq "log") {
    # The log while the toy runs: the wheel, a scroll that a program asks
    # for, and the keyboard in the log's box. The first run's pictures showed
    # the box at old lines once Tab had reached it. The second showed the
    # keyboard on Turn toy off after UI Automation scrolled the page.
    ChooseWave $w; SetLevels $w
    if (-not (TabTo "Log" ($CT::Button))) { CloseApp $w $p; Finish; return }
    Keys " " 1500
    if (LogBox $w) { Say "ok Space opened the log. The keyboard is on $(Focused)" } else { Say "FAIL Space didn't open the log" }
    $s = Scroller $w
    WheelDown $w
    Say "the wheel, 12 notches down over the page: the page is at $(PageAt $s). The keyboard is on $(Focused). The log's box is $(LogInView $w), and it $(LogHolds $w)"
    Shot "log-after-the-wheel" $w
    try { $s.P.Scroll([System.Windows.Automation.ScrollAmount]::NoAmount, [System.Windows.Automation.ScrollAmount]::LargeDecrement) } catch { Say "UI Automation couldn't scroll the page: $($_.Exception.Message)" }
    Watch "after UI Automation scrolled the page up by a page" @(300, 1000)
    Say "the page is at $(PageAt $s)"
    # The log's box with the keyboard, while lines come in.
    if (TabTo "Log" ($CT::Button)) {
        Keys "{TAB}" 300; Say "Tab from the Log row: the keyboard is on $(Focused). The log's box is $(LogInView $w), and it $(LogHolds $w)"; Shot "log-box-has-the-keyboard" $w
        Start-Sleep -Milliseconds 1500; Say "1.5 s later the log's box is $(LogInView $w)"
        Keys "^{END}" 150; Say "Ctrl+End in the log's box, which is $(LogInView $w), and it $(LogHolds $w)"; Shot "log-box-after-ctrl-end" $w
        Start-Sleep -Milliseconds 1200; Say "1.2 s later the log's box is $(LogInView $w)"; Shot "log-box-a-second-after-ctrl-end" $w
        Keys "{TAB}" 400; Say "Tab from the log's box: the keyboard is on $(Focused)"
        Start-Sleep -Milliseconds 1500; Say "1.5 s after the keyboard left it, the log's box is $(LogInView $w), and it $(LogHolds $w)"; Shot "log-box-after-the-keyboard-left" $w
        # Closed and opened again from the keyboard, which loads the box anew.
        Keys "+{TAB}" 300; Keys "+{TAB}" 300
        if (TabTo "Log" ($CT::Button)) {
            Keys " " 700; Keys " " 1500; WheelDown $w
            Say "Space closed the log and Space opened it again. The keyboard is on $(Focused). The log's box is $(LogInView $w), and it $(LogHolds $w)"; Shot "log-closed-and-opened-again" $w
        }
    }
    # The same box with the toy stopped, so that no lines come in.
    $n = @(LogLines).Count; Keys "{ESC}" 1500; $stopped = @(LogLines).Count; Start-Sleep -Milliseconds 1500
    Say "Esc, which is Stop. The app's log got $($stopped - $n) lines in the 1.5 s after it and $(@(LogLines).Count - $stopped) in the 1.5 s after that. The keyboard is on $(Focused)"
    if (TabTo "Log" ($CT::Button)) {
        Say "the toy is stopped. The log's box is $(LogInView $w), and it $(LogHolds $w)"
        Keys "{TAB}" 700; Say "Tab from the Log row: the keyboard is on $(Focused). The log's box is $(LogInView $w)"; Shot "log-box-has-the-keyboard-toy-stopped" $w
        Keys "^{END}" 300; Say "Ctrl+End in the log's box, which is $(LogInView $w)"
        Start-Sleep -Milliseconds 1500; Say "1.5 s later the log's box is $(LogInView $w)"; Shot "log-box-after-ctrl-end-toy-stopped" $w
        Keys "^{HOME}" 500; Say "Ctrl+Home in the log's box, which is $(LogInView $w)"
        Keys "{TAB}" 400; Say "Tab from the log's box: the keyboard is on $(Focused)"
    }
    CloseApp $w $p; Finish; return
}

if ($Case -eq "focus") {
    # Where the keyboard is as the window opens, before anything is touched.
    Shot "focus-as-it-opens" $w
    if (-not (IsFront $w)) { Say "Nuzzle wasn't in front by itself, so keys would have gone to $(Fore)"; Front $w; Say "brought forward. The keyboard is on $(Focused)" }
    # Esc before anything has the keyboard: Stop's accelerator.
    $n = @(LogLines).Count; Keys "{ESC}" 800; Say "Esc, before any other key. What the app's log got:"; Since $n
    # The smallest window, where the page scrolls.
    Size $w ([int]$open.X) ([int]$open.Y) 200 200
    $s = Scroller $w
    Say "the page is at $(PageAt $s) before any key (-1% means that it doesn't scroll)"
    Keys "{PGDN}" 900; Say "Page Down before Tab: the page is at $(PageAt $s). The keyboard is on $(Focused)"; Shot "focus-page-down-before-tab" $w
    Keys "{TAB}" 600; Say "the first Tab: the keyboard is on $(Focused). The page is at $(PageAt $s)"; Shot "focus-first-tab" $w
    Keys "{PGDN}" 900; Say "Page Down after Tab: the page is at $(PageAt $s). The keyboard is on $(Focused)"; Shot "focus-page-down-after-tab" $w
    Keys "+{TAB}" 600; Say "Shift+Tab: the keyboard is on $(Focused). The page is at $(PageAt $s)"; Shot "focus-shift-tab" $w
    Size $w ([int]$open.X) ([int]$open.Y) ([int]$open.Width) ([int]$open.Height)
    # Another window in front, and back.
    Say "before another window comes in front, the keyboard is on $(Focused)"
    $c = Start-Process charmap.exe -PassThru; $o = FindTop "Character Map" $null 20; Start-Sleep 1
    if ($o) { Front $o; Say "Character Map is in front: $(Fore). The keyboard is on $(Focused)" } else { Say "FAIL Character Map didn't open" }
    Front $w; Start-Sleep -Milliseconds 700; Say "back in Nuzzle, in front: $(Fore). The keyboard is on $(Focused)"; Shot "focus-after-coming-back" $w
    Stop-Process -Id $c.Id -Force -ErrorAction SilentlyContinue; Start-Sleep 1
    Keys "{TAB}" 600; Say "Tab after coming back: the keyboard is on $(Focused)"; Shot "focus-tab-after-coming-back" $w
    # Turn toy off from the keyboard: its button goes with the toy, so the
    # keyboard has to go somewhere. Tab and Shift+Tab first, so that the focus
    # is the keyboard's and has its rectangle.
    if (FocusOn $w "Turn toy off") {
        Keys "{TAB}" 400; Keys "+{TAB}" 400
        Say "on Turn toy off, the keyboard is on $(Focused)"; Shot "focus-on-turn-toy-off" $w
        $n = @(LogLines).Count; Keys " " 900
        Say "Space on Turn toy off. The keyboard is on $(Focused). What the app's log got:"; Shot "focus-after-turn-toy-off" $w; Since $n
        Start-Sleep 5; Say "five seconds later, the keyboard is on $(Focused)"; Dump $w "after Turn toy off"; Shot "focus-toy-back" $w
    }
    # The log from the keyboard alone. Wave first, so that the log gets lines
    # all the time. In the first run the other cases put the keyboard on the
    # Log row through UI Automation, and the keyboard was on Turn toy off in
    # the next picture. So each thing the lab does here is followed by a watch
    # of where the keyboard is.
    ChooseWave $w; SetLevels $w
    if (TabTo "Log" ($CT::Button)) {
        Say "Tab reached the Log row: $(Focused)"; Shot "focus-log-row" $w
        Keys " " 0; Watch "after Space on the Log row" @(300, 800, 1500, 2500, 4000)
        if (LogBox $w) { Say "ok Space opened the log" } else { Say "FAIL Space didn't open the log" }
        Shot "focus-log-open" $w
        # A scroll that a program asks for, as an assistive program may. The
        # page is at its top already, so nothing moves.
        $s = Scroller $w; Say "the page is at $(PageAt $s)"; $s.P.SetScrollPercent(-1, 0)
        Watch "after UI Automation scrolled the page to its top" @(300, 1000, 2000)
        Shot "focus-after-a-program-scrolls" $w
        # Into the log's box, with what the box holds at each step. The
        # pictures show where it is scrolled to.
        if (TabTo "Log" ($CT::Button)) {
            Say "on the Log row again. The log's box $(LogHolds $w)"
            Keys "{TAB}" 700; Say "Tab from the Log row: the keyboard is on $(Focused). The log's box $(LogHolds $w)"; Shot "focus-log-box" $w
            Start-Sleep 2; Say "two seconds later the log's box $(LogHolds $w)"; Shot "focus-log-box-two-seconds-later" $w
            Keys "^{END}" 500; Say "Ctrl+End in the log's box. It $(LogHolds $w)"
            Start-Sleep 2; Say "two seconds later it $(LogHolds $w)"; Shot "focus-log-box-after-ctrl-end" $w
            Keys "{PGUP}" 600; Say "Page Up in the log's box. It $(LogHolds $w). The page is at $(PageAt $s)"
            Keys "{TAB}" 600; Say "Tab from the log's box: the keyboard is on $(Focused)"
        }
        # The same with the keyboard put on the Log row through UI Automation,
        # as the other cases do it.
        if (FocusOn $w "Log") {
            Watch "after UI Automation put the keyboard on the Log row" @(300, 1500, 2500)
            $s.P.SetScrollPercent(-1, 0)
            Watch "after UI Automation scrolled the page to its top again" @(300, 1000, 2000)
            Shot "focus-after-a-program-takes-the-keyboard-and-scrolls" $w
        }
    }
    CloseApp $w $p; Finish; return
}

if (-not (IsFront $w)) { Say "Nuzzle isn't in front after opening. In front: $(Fore)"; Front $w }
Dump $w "ready"
Shot "screen-ready" $null
Scrolls $w "ready"

# Running: Wave chosen and every level three fifths of the way along.
ChooseWave $w; SetLevels $w; Start-Sleep -Milliseconds 800
Dump $w "running"
Scrolls $w "running"
ScrollBar $w "running" $full

# Sizes. MoveWindow asks, and Windows gives what the window's minimum allows.
Size $w 60 20 200 200
Scrolls $w "smallest"
if ($full) {
    # A quarter of a 1920x1080 screen, less the taskbar.
    Size $w 0 0 960 516; Shot "asked-for-960x516-screen" $null; Scrolls $w "asked-for-960x516"
    Size $w 60 20 1800 1000; Shot "wide" $w
}
Size $w ([int]$open.X) ([int]$open.Y) ([int]$open.Width) ([int]$open.Height)

# The log open, then every Tab stop with all of the window's controls there.
OpenLog $w
Scrolls $w "log-open"
Deep $w "tree.txt"
TabWalk $w "tab" 24 $tabPictures
CloseApp $w $p
FailingStart "start-fails" $full
Finish
