# History

How Nuzzle got the way it is: what was tried, read, measured or decided, with dates. It was called Tuner until Dec 11, 2026, so the entries before that say Tuner. `CLAUDE.md` holds what is true now and the rules; the story goes here, newest at the end.

## 28 Nov 2026, early morning: the iPhone scaffold

Written in one sitting in a Linux sandbox, before the owner's Edge 2 had arrived, from the Buttplug project's protocol notes and its source (`crates/buttplug_server/src/device/protocol_impl/lovense/` and `device-config/protocols/lovense.yml`).

- `project.yml` and `build-ipa.yml` were written from Ammy's.
- No Swift compiler could be had there, so the Swift got a syntax-only parse (tree-sitter), and its logic was checked by porting it to Python line for line and running that against Buttplug's own Lovense test cases.
- The owner said they might publish it beside their music apps, so the prose moved out of `README.md` into `SETUP.md`: public text is theirs to write.

## 28 Nov 2026, late evening: the Windows app, and one project for both

The owner asked for a Windows port, the first time one of their projects is the same app on two platforms.

- **Python first, then not.** A Python port (bleak for Bluetooth, tkinter for the window) was started because it could be run and tested in the sandbox and used the same evening with nothing to build. The owner, told of that choice: "gimme winui, will yell at claude code to make it when you have it scaffolded or whatever". So the Windows app is C# and WinUI 3, set up as Issun is, and the Python port's logic stayed on as `checks/model`.
- **No shared core.** Asked whether it is normal for two platforms to share a code base under native screens: it is, usually with the core in Rust, C++ or Kotlin. For a few hundred lines the bindings and build steps would outweigh the code, so it is the same design twice with one set of expected values. Worth looking at again if Tuner grows to more toys.
- **The layout** became `ios/`, `windows/` and `checks/`. `build-ipa.yml` gained a `paths` filter and a working directory; nothing else in it changed.
- **What the sandbox could do after all.** Ubuntu's archive has the .NET 10 SDK, though NuGet could not be reached. That was enough to build `Tuner.Core` for real (held to C# 13) and to run its tests against a stand-in for the dozen xUnit calls they use. It caught one real error: a tuple element named `Rest`, which C# reserves. The WinUI project can't be built without Windows, so its C# is type-checked against stand-ins for the Windows types, written from memory, and each XAML binding is written out as a line of C# and checked the same way. `checks/sandbox/run.sh` does all of it.
- **Parity as Issun does it.** Issun freezes relay.py's answers into its C# tests; Tuner freezes the model's. `checks/sessions.py` holds 28 sessions as scripts, and the C# plays the same scripts and must produce the same transcripts. All 28 matched on the first run.
- **Things found** while the logic was written down a third time and tested:
  - A level set while no toy was ready stuck, and would have started the toy when one connected. A slider being dragged at the moment a connection drops could do it. Now only a ready toy can be given a level, in all three places; the one-line guard in `Toy.swift` is part of this.
  - Timers whose times are sums of tenths of a second landed a tick late now and then, because a binary fraction only comes close to a tenth. A timer due within a nanosecond is now due (`Toy.Slack`).
  - `floor(x + 0.5)` is not rounding: it gets the number just under a half wrong. The model now rounds halves away from zero the long way, which is what Swift's `rounded()` and C#'s `MidpointRounding.AwayFromZero` do.
  - A battery reading in digits that aren't 0 to 9 was accepted by Python and by nothing else. All three now take ASCII digits only.
- **bleak's Windows backend** (3.1.0, `backends/winrt/scanner.py` and `client.py`) was read for the order of calls `WindowsRadio` makes: check the adapter and its radio, watch for advertisements, get the device from its address, hold a `GattSession` with `MaintainConnection`, ask for services uncached, write the client configuration descriptor, write with `WriteWithoutResponse`.

## 29 Nov 2026, 3 a.m.: handed to Claude Code

The owner: "just get it ready to hand off to claude code". The project left the cloud session as a zip for `C:\Users\links\Repos\Tuner`, with C#, XAML and project files given Windows line endings to match the `.gitattributes` taken from Issun. That session was linked to the PC by then but was not allowed into the Repos folder, and the only shell it had there was a Linux one, so nothing was built or run on the PC. `CLAUDE.md`, "Start here", is where the next session picks up.

## 29 Nov 2026, before dawn: the first build on the owner's PC

The owner pasted the handoff into a Claude Code session that was open in another folder, and then pointed it at the zip in Downloads: "omfg i didn't realize i need to send you the zip". The handoff asked for four things: commit the scaffold untouched, run the tests, fix what the window's build reported without restructuring, and give the owner the two commands to run. The owner runs the app. A session never does.

- **The scaffold, untouched.** `Tuner.zip` (SHA-256 `5A830535F1DCA737ACD983EA57373AC6AAF3189287864CE039ED4555EFB33C0C`, 72 files, 458,753 bytes) was unpacked into `C:\Users\links\Repos\Tuner` and committed as d7d4bb9. After the commit each of the 72 files on disk still matched its copy in the zip.
- **Tuner.Core and its tests passed as written.** `dotnet test windows/Tuner.sln`, with the PC's .NET SDK 10.0.404 and the real xUnit 2.9.2, passed all 51 in 210 ms. The sandbox's stand-in for xUnit had hidden nothing.
- **That command never built the window.** `dotnet test` on a solution builds the test projects and what they reference. It restored the `Tuner` project and left it unbuilt. "Start here" in CLAUDE.md and a comment in `build-windows.yml` both expected the window's errors to show there. `dotnet build windows/Tuner.sln` builds it, and in the workflow the publish step does.
- **The window built as written.** The first build took 20 seconds and gave no errors and no warnings, the XAML included. The project also built by itself, as `dotnet run` builds it. The workflow's single-file publish works as well. Run on this session's finished code (b62a0f3), it took 29 seconds and made a 90.8 MB `.exe` with file version 1.0.0.4, where 4 is the commit count. Its Company field reads "Tuner", because with no Authors set the SDK uses the project's name. Nothing that was built was run.
- **The other checks hold on the PC.** The model's 54 tests pass on Python 3.14.7 and `parity.py` agrees. `generate_parity.py` writes the same `ParityData.cs`, with LF line endings where git had checked the file out with CRLF. `checks/sandbox/run.sh` runs under Git Bash with the PC's .NET 10 SDK and gives the result it gave in the cloud.
- **One stand-in was wrong, and no build could have shown it.** The real compiler checks the app's code against the real types and never reads `WindowsStubs.cs`. A new check, `checks/stubcheck`, reads the sandbox's build and the real assemblies beside the built app (Windows App SDK 2.6.5 and the Windows SDK's projection) without running either. It compares each stand-in type and member with the real one. Of 56 types it found one wrong. `TitleBarTheme` starts with `Legacy` at 0, which the stand-in lacked, so its other three values were each one too low. The app refers to `UseDefaultAppMode` and never to its number, so it built either way. A read of the stand-ins from memory, done first, had passed that enum. The check also found 25 stand-in classes that could be made with `new` where Windows has no public constructor. Their constructors aren't public now. Since then the stand-ins and the real types match (9677a08).
- **A log on disk.** The scaffold's only log was the 200 lines in memory that the window shows. The owner's rule for anything in development is a log in a file that survives a crash, and the first run of a window that has never opened is where that matters most. So the app now writes `%LOCALAPPDATA%\Tuner\tuner.log` (b62a0f3). CLAUDE.md, "Rules", says what goes in it and how it is put together. What was tried on the way:
  - `LogFile` was run on its own by a throwaway harness outside the repository, since no session can open the window. Lines from four threads arrived whole and in order. Lines were on disk and readable while the file was still open. A file past 5 MB was moved aside at the start and in the middle of a run, with every one of 70,000 lines in one file or the other. An unwritable path cost its lines and nothing else.
  - Two writers on ordinary write handles lost half of 10,000 lines, because each wrote at the place it had last left off. With the file opened for appending only (`FileSystemRights.AppendData`), all 10,000 arrived whole. Tuner has no single-instance lock, so the file is opened that way.
  - `Tuner.Core` was left as it is. The app copies the toy's log across by its revision count. An event on `ToyLog` would do the same with less code.
- **A failed start now ends.** The scaffold's handler marks every unexpected error on the window's thread as handled, so that one bad refresh doesn't close the window while the toy is running. An error thrown as the app starts would have been handled the same way, and would have left a process with no window and nothing to close it with. A comment in Issun's `App.OnLaunched` warns of that. `App.FailToStart` writes the error to the log, shows Windows' message box with Issun's wording for the same thing, and exits. The words are new interface text that the owner hasn't seen.
- **`/simplify` ran on the log and the guard**, four reviewers in parallel, and changed this much. Bluetooth errors reached the log as a bare message, without the exception's type or its stack, so `WindowsRadio` now hands each exception it catches to the app. A press of Stop, Turn toy off or Copy wasn't written anywhere. Those buttons go through the view's code now, which acts on the press before it writes the line. A repeated error wrote a line each time, in the file and in the window's log, and is now counted. The toy's lines waited for the next tick, and are now copied as soon as the view model reports them. The file's writer lost its hand-kept byte count. The reviewers also suggested opening and closing the file for every line, as Issun does. That was turned down, because it loses a line whenever another program has the file open, and Tuner writes up to 40 lines a second.
- **The PC has Bluetooth LE.** `Get-PnpDevice` lists a TP-Link Bluetooth USB adapter and Windows' Bluetooth LE enumerator, both OK. It doesn't list a device named `LVS-` or `LOVE-`. The session didn't scan or connect.
- **The notes are one line per paragraph.** The cloud session had wrapped CLAUDE.md and this file at 80 columns. A script joined the lines and didn't change a word (163562d). SETUP.md is as it arrived.
- **The app has not run.** The owner's `--demo` run comes first, and until then how the window opens and looks isn't known. The single-file `.exe` was built and not run. The project has no GitHub repository, and the session pushed nothing.

## 4 Dec 2026: the first runs, read from the log

On 29 Nov 2026, a few minutes after the build, the owner ran the demo and then the app against their Edge 2. On 4 Dec they answered "It opened" to the session's last question, which asked whether the window opened for the demo. The log, `%LOCALAPPDATA%\Tuner\tuner.log`, has 677 lines in three runs and no `[error]` line.

- **The demo** (04:35:06 to 04:35:25). The window opened 720 by 1170 px inside at 144 dpi, which is 480 by 780 epx at 150% on the 3840 by 2160 display. The pretend Edge was found and connected and answered as the demo should, the sliders went up and down together, and the window closed with "[window] closing" and "[app] closed".
- **The first run against the toy** (from 04:35:35). The app found `LVS-Edge` 24 seconds after it started looking and connected 2.6 seconds later. The owner tried the patterns, the Cycle slider and Move both together. Turn toy off sent `PowerOff;`, and the toy answered `POWEROFF` 85 ms later and turned off. Windows didn't report a disconnect, so the app went on showing the toy. Three more presses of Turn toy off, and a slider moved up to 16, went out with nothing coming back. The log stops at 04:36:34.720.
- **The second run against the toy** (from 04:37:25). The app found the toy at once. Steady levels up to 9, Wave and Climb ran, and each motor was run alone up to 20. Then the toy's own button turned it off three times, and the owner turned it on again after each. Each time it said `POWEROFF`, and Windows reported the disconnect 120 to 189 ms later. The sliders went to zero, and once the toy was back on the app connected to it again. The fourth `POWEROFF`, at 04:48:55.827, is the last line in the log.
- **Both runs ended frozen.** Windows' Application log has an "Application Hang" event (1002) for Tuner.exe at 04:37:13 and at 04:53:42: "The program Tuner.exe version 1.0.0.0 stopped interacting with Windows and was closed." Windows Error Reporting kept both reports, in `C:\ProgramData\Microsoft\Windows\WER\ReportArchive`. Both are AppHangXProcB1, waiting on svchost.exe, with the same hang signature, b74b. The window's thread was waiting on a call into another process both times, the second time for almost five minutes before the owner closed the window. In the first run a battery reading was due at 04:37:02 and never came, so that window had frozen before then.
- **Why.** At a disconnect, the only work on the window's thread before the "Disconnected" line is `Connection.HangUp`, which takes its event handlers off and disposes the services, the session and the device. Each of those calls waits on Windows' Bluetooth service. Bleak's Windows backend (3.1.0, `backends/winrt/client.py`, read on 4 Dec 2026 from its develop branch) closes them in the same order. It waits a tenth of a second first, with the comment "HACK: sometimes GattDeviceService.Close() hangs forever". The first run's disconnect would have come whenever Windows noticed the toy had gone, which it hadn't 8.75 seconds after the toy turned off.
- **The fix.** `WindowsRadio` now tells the window first, then releases the connection on the thread pool (`ReleaseAsync`), and goes back to looking for a toy after at most 5 seconds. `HangUp` turns off `MaintainConnection` before it disposes anything. Microsoft's page for it says that while it is on, "the system waits indefinitely for a connection, and it will connect when the device is available", and a toy Windows has reconnected doesn't advertise. `HangUp` then waits bleak's tenth of a second. What arrives after a connection was given up is disposed on the thread pool too. New `[radio]` lines in the log say when Windows reports each change to a connection, and when each release started and finished. A release that runs out of time is an `[error]` that says which step it was on, and a line follows if it finishes late. A throwaway harness, outside the repository, ran the new code from the sandbox's build with stand-ins for the Bluetooth objects, and all 20 of its checks passed. The caller got its task back within 5 ms. A release that blocked was given up after 5.0 seconds with an error that said which step was stuck, and its late finish was logged. Every dispose ran on a pool thread, none on the caller's. Nobody has run it against the toy yet.
- **`/simplify` ran on the fix**, four reviewers in parallel. From them came the step in the error, turning `MaintainConnection` off first, releasing even if telling the window throws, one helper for the dispose-and-ignore code, and shorter comments. The stopwatch went, because the log's timestamps give the same time. The reviewers also suggested `Task.WaitAsync` in place of `Task.WhenAny`. It isn't shorter, and its error says only "The operation has timed out." They suggested skipping the tenth of a second when no services were found, which would save 0.1 seconds after a failed connect. Neither was taken.
- **What the toy showed.** CLAUDE.md, "Seen on the owner's PC", lists it. The toy echoed all 100 commands sent while it was on, 7 to 170 ms later, each with a second semicolon and never with `OK`. That gave the log 100 empty reply lines. The battery readings, in order: 85 (the demo), 82, 82, s75, s0, s78, s61, s0, s58, s53, s51, s48, s42, s36, 0. The fourth service, `1D14D6EE-FD63-4FA1-BFA4-8F47B42119F0`, has the UUID of Silicon Labs' OTA update service.
- **For the owner.** Which end each motor moved. And three changes to the toy logic that the toy's answers suggest, which wait for their word (CLAUDE.md, "Waiting on the owner").

## 5 Dec 2026: three changes from the toy's answers

Asked whether to make the three toy-logic changes now or after a rerun on the toy, the owner chose "Yes, make them". Each went into the model, the C# and the Swift in one commit, model first, as "Keeping the two apps in step" says.

- **`POWEROFF` ends the connection.** The parser has a new reply kind for it. The toy logic then does what Toy.swift's `abandon` already did: it logs why ("Turned off"), forgets the toy and tells the radio to let the connection go. The C# and the model gained an `abandon` of the same name and a `disconnect` callback. On Windows that callback is the new `IRadio.Disconnect`, which `WindowsRadio` answers by clearing `_active`, so that `CarryAsync` returns and the release runs. Before this, after Turn toy off the app showed the toy as connected until Windows noticed it was gone, which on 29 Nov 2026 it hadn't 8.75 seconds later.
- **A first battery reading of 0 isn't shown**, and the battery is asked again 5 seconds later, then once a minute from there. On the iPhone this moves the battery timer's next fire date. Only a reading taken while the battery is still unknown counts. Every connection starts unknown, and all three zeros on 29 Nov 2026 came first.
- **Empty replies are skipped**, so each echo of the Edge 2's is one line in the log, where it had been two.
- **A bug found on the way.** The demo toy now answers as the Edge 2 did: it echoes each command with a second semicolon and answers `PowerOff;` with `POWEROFF;`. The pretend one-motor Hush then showed "LVS-Hush11" in place of "Lovense Hush". Its echo, `Vibrate:0`, is letters, a colon and a number, the form of a `DeviceType;` answer, and the parser took "Vibrate" for its model. A model code is now one or two letters in all three parsers. Checked by decoding the first two bytes of Buttplug's 39 third-generation Lovense service UUIDs, which give 36 codes, all one or two letters ("P0" is P). `model_from_bluetooth_name` already assumed the same. Whether a real one-motor toy echoes isn't known.
- **Tests.** The model has 57 tests, 3 more than before, and 32 sessions with 4 new ones. The C# has 54 tests, 3 more, and plays the same 32 sessions with the same transcripts. A transcript line now records each call the toy logic makes to `disconnect`. `parity.py` compares the battery retry's 5 seconds across the three. The Swift parsed with no errors under `checks/parse_swift.py`, which ran on the PC for the first time once tree-sitter 0.27.0 and tree-sitter-swift 0.7.4 were installed for the user with pip. The Swift is still uncompiled, and none of this has run against the toy.
- **`/simplify` ran**, four reviewers in parallel. From them came the length rule for model codes, which replaced a check for the word "Vibrate", the shared name `abandon`, `_active` in place of a new field in `WindowsRadio`, a `Toy` constructor that takes the radio itself, so the app and the demo can't miss `disconnect`, and the iPhone's battery retry as one moved fire date in place of a rebuilt timer. A test and a session that repeated others were dropped. The efficiency reviewer found two older costs outside the change. `MainViewModel` joins all 200 log lines whenever the log grows, up to 30 times a second. `DemoRadio.Written` grows for as long as the demo runs, about 4 MB an hour while a pattern runs.
- **Which end each motor moves is still unknown.** Asked which end moved when Motor 1 ran alone on 29 Nov 2026, the owner didn't know. The sliders keep "Motor 1" and "Motor 2" until the owner moves one slider alone on the next run with the toy and says which end moves.

## 5 Dec 2026, evening: the first recheck against the rules

The owner asked Claude to "run all your checks over tuner". Then they made it a rule that each project is checked against the rules it hasn't been checked against, the first time Claude works on it (the global CLAUDE.md, "Rechecks against new rules"). Tuner was the first project checked, and CLAUDE.md's new "Checked against" section records the result.

- **What ran.** The project's own checks: the model's tests, `dotnet build`, `dotnet test`, `parity.py`, the Swift parse, the sandbox build and the stub check. Vale over CLAUDE.md and SETUP.md. The interface-text rulebook over both apps' strings. Review agents, one for correctness across the three implementations, one with SwiftUI Pro and Swift Concurrency Pro over `ios/App`, and one with Microsoft's WinUI review checklist over `windows/src`. Then `/simplify` over the fixes.
- **Wording.** The switch is "Linked motors" on Windows and "Linked Motors" on the iPhone, where it was "Move both together". The iPhone's "Turn toy off" is "Turn Toy Off", as the rows in Apple's Settings are written. The log's empty state lost its period. The Windows details for denied and missing Bluetooth say what to do and name the app. The Windows caption is in the active voice, with a numeral. The iPhone's Bluetooth purpose string is a whole sentence. Under the rule of the same day these are frontend changes, so they wait in the working tree for the owner's yes.
- **Prose.** SETUP.md was rewritten by the writing rules. CLAUDE.md's counts of tests and sessions were wrong and were corrected.
- **Fixed without asking**, as the rule allows for anything that changes nothing on screen:
  - Windows: a second close during the 2-second wait for the Stop closed the window at once. A close that comes during the wait is held back now, until the app closes the window itself.
  - Windows: a write that failed while the window closed was never sent again, because the pump stops on a close. It goes back at the front of the outbox now and is tried again 100 ms later, within the limit of five failures in a row. A failed level is dropped instead when a newer one for its motor is waiting, such as the Stop's zero (`Outbox.PutBack`, in the C# and the model, with a test in each).
  - Windows: Copy didn't flush the clipboard, or try again while another program held it. It is Issun's `CopyAsync` now, with clipboard history and the cloud clipboard turned off, because the log has the toy's address.
  - Windows: the log file counted an error as a repeat however long after the last one it came, so an error that came back went unwritten after its first time. A repeat has to come within 5 seconds now.
  - Windows: a failed read of a service's characteristics gets a `[radio]` line. MonoBlock's font size is `CaptionTextBlockFontSize`.
  - iPhone: a write without response that fails says nothing, and Core Bluetooth calls `peripheralIsReady(toSendWriteWithoutResponse:)` "after a failed call" to write (Apple's pages, read on 5 Dec 2026). Writes wait now in an outbox like the Windows one while `canSendWriteWithoutResponse` is false, and that call sends them. A waiting level gives way to a newer one, as on Windows. Turn Toy Off, DeviceType and Battery wait there too, where before they could be lost.
  - iPhone: patterns ran on the wall clock, which a change to the phone's time moves. They run on `systemUptime` now, as the C#'s run on a Stopwatch. The log's time stamp has the `en_US_POSIX` locale (Apple's Technical Q&A QA1480).
  - iPhone: a second DeviceType chain could start. There is one `DispatchWorkItem` now, as Toy.cs keeps one time. Discovery errors go in the log. The model names are `KeyValuePairs`, because a Dictionary's order changes from run to run and "Nora" is both A and C.
  - All three: a change of Cycle in the middle of a pattern jumped it to another place in its cycle, at every step of the slider. The pattern keeps its place now and goes on at the new speed. A model test covers it, and so does the "wave" session's change of Cycle.
  - New sessions cover the toy turned off from the app, the toy turning off before it is ready, and a reply behind `POWEROFF`.
- **What `/simplify` changed.** Its reviewers went over the fixes, one each for reuse, simplification, efficiency and altitude. The altitude review found that the first close retry could put a failed level in place of the Stop's zero, which `PutBack` fixes. It also found that the iPhone lost Turn Toy Off while Core Bluetooth was full, which the iPhone's outbox fixes. The other reviews made the fixes smaller. The characteristics line prints its service as the other lines do (`Toy.ShortUuid`). The log file times repeats by the app's `IClock`. The Cycle setters return early when nothing changed. The iPhone has one `uptime()`, and its `session` counter is the one way a delayed block goes stale. The window holds back a second close by unsubscribing from `Closing`, not with a second flag. A failed Copy writes one line, not two. The sandbox's stand-ins gained the clipboard calls Copy uses, and its list of WinUI's own resources gained `CaptionTextBlockFontSize`, checked in WinUI 2.6.5's `generic.xaml`.
- **What `/simplify` left.** Issun's half of the Copy findings waits for a session in Issun: its clipboard options for the pairing key, and a line-for-line copy of its `CopyAsync` in Tuner. A work item for the iPhone's connect timeout, which would let the `session` counter go, wasn't made, because the counter already covers both delayed blocks.
- **Left, with the reason.**
  - Stopping the toy at sign-out, shutdown, restart and sleep, the WinUI review's one error. It needs a window hook and a way to get the Stop out while Windows ends the app, and only signing out with the toy running can test it. CLAUDE.md, "Not built".
  - A zero sent as soon as a connection can be written to. The first pump after a reconnect sends zeros already, and nothing reaches the toy before the connection does.
  - A Stop that writes even when the app last sent zeros. Windows sends a failed write again already, and on the iPhone a level waits in the outbox until Core Bluetooth has room for it.
  - Matching Core Bluetooth's callbacks by identifier, not by object. The reviewer's confidence was low, and nothing shows a problem.
  - The date on a toy log line copied into the file across midnight. Only a line copied within about 50 ms of midnight can get the wrong date, and its time and its place in the file are still right.
  - Three of Windows' Bluetooth calls on the window's thread, which no hang report names. AutomationIds, which no UI test uses yet. The WinUI analyzer, which isn't installed: the reviewer checked its rules by hand.
  - `import UIKit` in ContentView.swift, which the Swift review called redundant. It is harmless, and SwiftUI's re-export of UIKit isn't documented.
- **Waiting for the owner.** The wording above, and what the reviews found on screen: Stop's colours and size, the page's width, the log, the status card, labels and announcements for VoiceOver and Narrator, tap targets, and the iPhone's way to Settings. A log file on the iPhone needs a share button or a folder in the Files app, which a person sees, so it waits too. Fixes for Issun wait for a session there: Copy's clipboard options, heading levels on its heading styles, and MonoBlock's named font size.
- **Tests.** The model has 59 tests, two more, and 35 sessions, three more. The C# has 55 tests, one more, and plays the same 35 sessions with the same transcripts. `dotnet build` gives 0 errors and 0 warnings. The sandbox build and its tests pass, the stub check finds no differences, and the Swift parses. None of it has run against the toy, and the Swift is still uncompiled.

## 6 Dec 2026, after midnight: the owner's yes, and both screens rebuilt

The owner answered the list of waiting changes with "apply and build everything!!!! good boy". The list had the recheck's wording, eight changes to the Windows window, and the iPhone's screen changes from the reviews of 5 Dec 2026.

- **Wording.** Committed as 4223f69, as the recheck left it.
- **The Windows window.** It has Issun's layout now, with the fixes from Issun's look audit of 27 Nov 2026 (`design-research\audits\issun-2026-11-27`). `MainView.xaml` names the source of each part.
  - Stop is WinUI's accent button, with no colours of its own. It is in a command area at the bottom of the window, laid out as a ContentDialog's: the page above it on `ContentDialogTopOverlay`, a line in `ContentDialogSeparatorBorderBrush`, `ContentDialogPadding` around it, and two columns `ContentDialogButtonSpacing` apart. Stop is in the right column, where a dialog with one button puts it. That placement is the audit's S1. Esc still presses Stop, and the command area goes with the toy, as Stop did before.
  - The page is a column at most 1000 epx wide, as the content of Windows' Settings is (`windows11-settings-content-width` in the design library).
  - The log is Issun's: a SettingsExpander, "Log", with a read-only text box 320 epx high that the keyboard can scroll, and Copy under it. The box takes new lines at most 5 times a second, and only while the log is open. A log opened after lines came in takes the whole log once.
  - The version is in an About card, the app's name with the version beside it, as in Issun.
  - The status is a SettingsCard with Segoe Fluent Icons' Bluetooth glyph. When Bluetooth is off, not allowed or missing, InfoBar's warning icon sits beside the detail, drawn with InfoBar's own two glyphs and brushes.
  - Turn toy off is in the status card, where Settings puts "Rename this PC" in System > About.
  - Copy's result shows beside it for 3 seconds: "Copied" or "Couldn't copy. Try again."
  - Narrator announces status changes and Copy's result, through Issun's `Announce`, ported as `Views/Announce.cs`. "Tuner" is a level 1 heading, and "Intensity", "Pattern" and "About" are level 2. Narrator reads each slider's number once, from the slider, where it had read the number beside the slider as well. The Cycle slider's help text says what a cycle is. When the toy goes, a control that goes with it hands its focus to the log's header.
- **`--screenshot`.** Issun's `Startup/Screenshot.cs` is ported, with Issun-style argument parsing in `Tuner.Core/StartupOptions.cs`. `--theme light` or `--theme dark` overrides Windows' own mode. `--screenshot` lays the window out in a cloaked tool window that Windows never shows, renders it at 1.25x to a PNG, and writes a `.text.json` that says where each piece of text is. `--demo-phase` plays the pretend toy to `searching`, `ready` or `running`, and `--expanded` opens the log. The before and after pictures sent to the owner came from it, in dark mode, on the 3840 by 2160 display at 150%.
- **A render quirk.** In the render, the arrow on the Log expander points up whether the log is open or closed. A probe build read the expander's state during the render: closed, with its chevron in the state for closed. So WinUI's animated chevron draws one fixed frame in RenderTargetBitmap, and the window itself is right. CLAUDE.md says so beside the command.
- **The log file.** `ToyLog.Added` reports each line as the toy's log takes it, and `App` writes the line to the file then. That replaces `CopyToyLog`, which counted the log's `Revision` to find new lines whenever the window's log changed or the app wrote a line of its own. It also ends a cost the efficiency reviewer found on 5 Dec 2026: `MainViewModel` joined all 200 lines whenever the log grew. Now the box gets only the new lines, and the whole log only when it has grown 60 lines past 200 or when the log opens after a change.
- **The sandbox and the stub check.** The sandbox's stand-ins gained what the new code uses: the render, the cloaked window, focus, automation peers and the toolkit's SettingsExpander. `xaml_bindings.py` knows InfoBar's glyph resources, checked in WinUI 2.6.5's `generic.xaml`, and `IsExpanded`.
- **`/simplify` on the Windows side**, four reviewers in parallel. From them:
  - `xaml_bindings.py` writes InitializeComponent and a field for each element with an `x:Name`, of the element's own type, so `XamlStubs.cs` went. A renamed or retyped element can't leave the sandbox checking the code against an old type now.
  - The stub check compares everything the sandbox's Tuner.dll exports outside Tuner's own namespaces. Before, it had a list of namespaces, which a new stand-in could fall outside of with no message.
  - The pretend toys are an enum, `DemoToy`, which `DemoRadio` takes. They were strings, spelled in two places.
  - The log box's 5 times a second and Copy's 3 seconds use `Toy.Due`, as the toy's timers do. It counts a time a nanosecond away as come, because sums of tenths of a second aren't exact in binary. Under the tests' clock the box had waited one extra tick at 192 of 480 start times, as the reuse reviewer counted.
  - `TakeLog` lost its line count and a special case. A box that shows "Nothing yet" counts as stale, and lines that come while the log is closed only mark it stale.
  - `StartupOptions.UsesDemo` went, because `App.Launch`, which read it, doesn't run for a screenshot. The `MonoBlock` style went, because nothing used it.
  - The toy log's first line comes from one place, `TunerInfo.LogTitle`, which the app and the screenshot both call. The 50 ms tick is `MainViewModel.TickEvery`, which the window's timer, the screenshot and the tests read.
  - The stand-ins lost two enum members the C# doesn't use, and four properties that the app only reads lost their setters, as the file's own rule asks. `xaml_bindings.py` lost the property type for `Glyph`, whose only binding went with the old status glyph.
  - The comment on `LogSlack` gave the wrong reason, because an append rewrites the whole box too. The reason is the reader's place. Issun's `LogTail` has the same comment, and its fix waits for a session in Issun.
  - CLAUDE.md still named `App.Fault` and `MonoBlock`, which had gone.
  - Left, with the reason. One class for the pretend session could serve the screenshot and the tests' helpers. The helpers have members of their own, so only the tick is shared. The log box reads its text back before each append, and `Announce` keeps its TextBlock in a closure. Issun's copies do the same, and neither cost can be measured. The toolkit's `FindDescendant` could replace `FindScroller` and the focus loop. Tuner gets the toolkit's extensions only through SettingsControls, though, and the sandbox would need stand-ins for them.
- **The iPhone.** A helper agent built the approved changes and ran its own `/simplify` pass, four reviewers, over them. This session then read every file it changed.
  - VoiceOver reads each slider once, as its title and value, and Cycle's value with the unit in full. Magic Tap stops the toy, on the screen and in the log sheet. The log sheet has Stop at its foot while a toy is ready, and opens at its newest line.
  - Log, Turn Toy Off and Open Settings are at least 44 by 44 points to tap, as Apple's Buttons page asks. The status row reads as one element, with its symbol hidden from VoiceOver.
  - Denied Bluetooth shows an "Open Settings" button, which opens the app's page in Settings, in place of directions. The log sheet closes with Apple's close button on iOS 26 and later, and with "Done" before that.
  - `LogFile.swift` writes `tuner.log` in the app's Documents folder, which the Files app shows: a header, every line of the toy's log, `[screen]` lines with the Windows app's names and values, and `[app]` lines for the start and each change of scene phase. Past 5 MB it moves to `tuner.log.old`.
  - With `-demo` the app shows a ready pretend Edge and doesn't use Bluetooth. `ios/TunerUITests` and `.github/workflows/screens.yml` photograph the screen in iOS 27 simulators, with and without `-demo`, in dark mode and in light. They are the Barq mock-up's, cut down. Neither has run, because the repository isn't on GitHub.
  - From the review here: `LevelSlider`'s value has a property of its own, because tree-sitter can't confirm how Swift reads a line that starts with `(`. `parse_swift.py` looks in subfolders now, so `parse_swift.py ios` covers the UI tests too, and a folder with no Swift fails where it passed.
- **Tests.** The C# has 61 tests, 6 more. The arguments have four of them, and the log box's 5 times a second and Copy's 3 seconds have one each. The model has 59 tests and 35 sessions, the same as before. `dotnet build` gives 0 errors and 0 warnings. The sandbox build and its tests pass, and the stub check finds the 104 types and 241 members it compares the same as the real ones. `parity.py` finds the three in step, and all 7 Swift files parse. The owner hasn't run the new window, none of it has run against the toy, and the Swift is still uncompiled.

## 6 Dec 2026, early morning: Kayden's Source, waiting for a name

The owner asked: "i want you to fully publish the ios version of tuner (as a beta (or even alpha? you decide what label) on my altstore source, same as my other two ios apps". The label was Claude's to choose, and alpha fits an app that has never been compiled: version 0.1, with "alpha" in its listing.

Claude asked about the name first. Publishing puts the name in front of everyone who installs the app, and iOS treats a changed bundle ID as a different app, while "Tuner" is a placeholder. The owner chose "Wait on publishing". Claude also asked to give Tuner's CI a deploy key on Ammy's repository, where the source was. The owner answered: "decenter from ammy's repository. give everything its own copy of whatever this thing is or make a repo just for it". Then they chose a private repository for the source. The source and its site went to kaydenpmd/apps, whose `HISTORY.md` has the move.

Nothing in Tuner changed but these notes. CLAUDE.md's "Not built" says what Tuner needs once it has its name.

## 7 Dec 2026: AltStore beside SideStore

During the recheck of Ammy and Albums, the owner corrected a proposal that named SideStore alone: "don't name just sidestore. altstore and other sideloading methods exist too. in fact most people are probably using altstore currently". SETUP.md's install step named SideStore alone too. It now names AltStore, SideStore and any other way to sideload an app, and so does CLAUDE.md's line on how the iPhone app is built. The same correction gave the design library's interface-text rulebook a rule, "Ways to install", so the rulebook's version moved to 7 Dec 2026, and CLAUDE.md's "Checked against" records the check against it.

## Dec 11, 2026: the name Nuzzle

The owner asked for name ideas. The first ones kept to the reason SETUP.md gave for "Tuner", a name that doesn't say what the app is for on a Home Screen or a taskbar. The owner turned them down: "oh fuck all those i don't want to avoid being explicit give me cute stuff". They liked the butt and bakery ideas, didn't want a name about their own toy, and asked for soft names. They liked Mochi, then wrote "GIMME NUZZLE", and said yes to renaming the app Nuzzle.

Web searches that day found Mochi already in use for sex toys: Satisfyer's Mochi, Doc Johnson's Mochi Mushroom Vibe and Loveline's Mochi Mini. None of them found a toy called Nuzzle.

In the same conversation the owner asked for every toy that Buttplug supports, with a screen that adapts to each one: "i think i want everything from buttplug to be supported because that sounds fun and easy and gives the app more of a purpose. and i want to see how we can make ui that can adapt". They chose a session of its own for it, which plans first and waits for the owner's yes before any code.

Everything a person sees says Nuzzle now: the window's title, the page's title and the About card on Windows, the message box for a start that fails, the `.exe` and its Company, Product and Description fields, the Home Screen name, the first line of each log, the log's folder and file, and the name of the Windows workflow's artifact. The bundle ID is `com.local.nuzzle`, in the form of Ammy's `com.local.ammy` and Albums' `com.local.albums`, so a page in Kayden's Source would be `/app/nuzzle`.

The code keeps Tuner: the repository's folder, the solution, the projects, the namespaces, `TunerInfo`, `TunerApp`, `TunerBuild`, `TunerCommit` and the sandbox's assemblies. Renaming those would change almost every file, and nobody sees them.

The Windows log is now `%LOCALAPPDATA%\Nuzzle\nuzzle.log`. The app doesn't move the old file, so the runs of Nov 29, 2026, stay in `%LOCALAPPDATA%\Tuner\tuner.log`.

The stub check leaves out every assembly whose name starts with Tuner, because the sandbox's stand-ins are in assemblies named Tuner and Tuner.Core. It now loads the app's own Nuzzle.dll with the real assemblies. That does no harm, because it compares only the types outside the app's own namespaces.

All the checks passed after the rename. `dotnet build` gave 0 errors and 0 warnings, and the 61 tests passed. The model's 59 tests passed, `parity.py` found the three in step, `generate_parity.py` wrote `ParityData.cs` with no change, and all 7 Swift files parsed. The sandbox build and the stub check passed. `--screenshot` drew the window with Nuzzle as its title and in the About card. A single-file publish, made as `build-windows.yml` makes it, gave `Nuzzle.exe`, with Nuzzle as its Company, Product and Description. Nobody has run the renamed app on the desktop or against the toy, and the iPhone app has still never been compiled.

## Dec 11, 2026: the recheck for American dates and spelling

The rename was the project's first change since four rules took versions it hadn't been checked against. American dates and Hex colors written plain are of Dec 7, 2026, American spelling is of Dec 11, 2026, and Flags instead of values changed on Dec 7, 2026.

- **American dates.** `convert_dates.py`, from Kayden's PC's `american-dates` folder, rewrote 58 dates in CLAUDE.md and 1 in SETUP.md. Claude read every change in a dry run first. The script kept the quoted HISTORY.md heading "5 Dec 2026, evening" as it was. HISTORY.md's entries and the commit messages keep their dates. So do the code comments, in 18 files, until the next real change to their code, and the date of Buttplug's commit, which `from_buttplug.py` builds day first.
- **American spelling.** CLAUDE.md's "behaviour", "recognised", "grey" and "colours" and SETUP.md's "maths" are now "behavior", "recognized", "gray", "colors" and "math". Neither app's interface text nor the log lines had a British spelling. Seven files have one in a code comment, and a test's name has "recognised", which stays because names keep their spelling.
- **Hex colors written plain.** No Markdown file here names a color by its hex code.
- **Flags instead of values.** Its change of Dec 7, 2026, is about colors on a web page, and Nuzzle has none.

Nothing the recheck changed is in either app, so none of it waited for the owner.

## Dec 11, 2026: the review of the rename

`/simplify` ran four reviewers over the rename, one each for reuse, simplification, efficiency and altitude.

- **Changed.** `Directory.Build.props` no longer sets `<Product>`. The .NET SDK gives an empty Product the assembly's name, so the `.exe`'s Product still reads Nuzzle, as `dotnet msbuild -getProperty` showed, and nothing in the code reads it. `build-windows.yml` reads `<AssemblyName>` the way it reads `<VersionPrefix>`, and names the `.exe` and its artifact with it, where it wrote Nuzzle twice. Its lines, run on the PC, gave `Nuzzle-1.0.0-b22-da4abfc`. The comments the rename wrote in `project.yml`, `Tuner.csproj` and the stub check are shorter.
- **Left as it is.** The reuse reviewer asked for one source of the name in each app: a `TunerInfo.Name` read from the assembly's Product and bound into the XAML, and `CFBundleDisplayName` read in `LogFile.swift`. The altitude reviewer weighed the same idea and advised against it. Issun, which this app copies, writes its name the same way. The XAML would need a view-model property, and the sandbox's build has no Product to read. Because the code keeps Tuner, `git grep -i nuzzle` finds every place the name is written. `LogFile.swift` stays in step with Ammy's and Albums', which write their names the same way. The log file's first line keeps its own words, though `TunerInfo.LogTitle(false)` gives the same text today, because the two lines are for different things.
- **Efficiency.** The reviewer found nothing to change. The stub check now loads Nuzzle.dll beside the real assemblies, one of 41, and the reviewer's timings with and without it were within run-to-run noise.

Issun has the same `<Product>` line and writes `Issun.exe` twice in its `build.yml`. Both wait for a session there, in CLAUDE.md's "Checked against".

## Dec 11, 2026: phase 1, a screen built from the toy's features

A session started that day planned support for every toy Buttplug supports, with a screen that adapts to what each toy can do. The plan counted Buttplug's device config at commit 179b0d9 of Oct 3, 2026: 873 devices in 149 protocols, 824 of them Bluetooth LE toys that Buttplug has code for. It weighed porting Buttplug's protocols into the Swift and the C# against putting Buttplug's own Rust library inside both apps. It recommended the library, because a port is a second copy of Buttplug in two languages, which every Buttplug release would have to reach twice. The owner chose the library the same day. The plan has four phases, each tried on the Edge 2: the screen, then Windows on Buttplug for Lovense toys, then every toy on Windows, then the iPhone. CLAUDE.md's "Not built" has the last three.

Phase 1 didn't change the protocol or the Bluetooth code.

- `checks/model/features.py` turns a toy's features into its controls, by the rules in CLAUDE.md's "The screen". Each feature names a kind of part, in Buttplug's words, and the lowest and highest values that part takes. `Features.cs` and `Features.swift` are the same code, name for name. `Lovense.features` gives a Lovense toy's list from its model. So the Edge's sliders are "Vibration 1" and "Vibration 2", where they were "Motor 1" and "Motor 2", and a one-motor toy's slider is "Vibration", where it was "Level".
- The toy logic in all three languages works on features. A toy that isn't Lovense's says what it can do with a `described` event and takes each value through `output`, with the time a stroke's move should take. The pump sends every part's level and every switch, and moves a stroker between Top and Bottom at the speed asked for.
- The pretend toys Lovense Nora, Lovense Max, Kiiroo Keon and JoyHub VibSiren have the features Buttplug's config gives the real ones, for `--demo-toy` on Windows and `-demo-toy` on the iPhone. They are described toys, so they have no Turn toy off, though the plan's pictures gave the Nora and the Max one.
- On Windows, one DataTemplate in `MainView.xaml` draws every control from a `ControlViewModel`, and `--screenshot` with `--demo-phase running` moves every control. On the iPhone, `ContentView` draws the same controls in its Intensity and Stroke boxes, and the Screens workflow photographs each pretend toy.
- `checks/sessions.py` has 11 new sessions, for described toys, 46 in all, which `generate_parity.py` writes into `ParityData.cs` for the C#. `parity.py` compares the tables, titles and units for features, and the pretend toys, across the three. It no longer compares the two apps' versions, which have differed since b400d5e made the iPhone app 0.1.

The checks, all on the PC: 75 model tests, 81 C# tests under `dotnet test`, `dotnet build` with 0 errors and 0 warnings, `bash checks/sandbox/run.sh`, `parity.py`, the Swift parse, and `--screenshot` of all six pretend toys in dark mode with every control moved. Nothing has run against the toy, and the iPhone app has still never been compiled.

`/simplify` ran four reviewers over phase 1, one each for reuse, simplification, efficiency and altitude.

- **Changed.** The toy keeps a list of its vibration motors, which Linked motors, the patterns and the Lovense commands use. `position` and `set_position` on the toy, in all three languages, replace the role switches each screen had. The units are named constants, `PutBack` moved into `Observable`, and `MainViewModel.Controls` lists every control. The parity data has one Controls row for each list of features. `VibePattern.level` no longer clamps a strength that is always 0 to 1.
- **A bug.** The Windows log wrote a slider's previous value, because the value's text changed after the value was announced. `ControlViewModel.ValueText` is worked out from the value now, and a test holds it.
- **Left as it is.** A helper for the names in `StartupOptions`, which would change the wording of other messages. Moving the `described` checks into the Lovense code, which phase 3 removes. A unit type in place of the constants. The model's iPhone titles, which state what the Swift is read against.

Code comments in the files phase 1 changed have American dates and spellings, and the new name `levelled` is `leveled` in all three languages.

## Dec 11, 2026: the Edge 2 on the screen built from its features

The owner asked to try phase 1 on their Edge 2, and the session that built it opened a build of 3281d67 on the owner's PC. The run went from 06:00:55 to 06:38:07, with the window at 144 dpi on the 3840 by 2160 display at 150%. The log has 5,033 lines for the run and no `[error]` line.

- **Settled.** `Vibrate1` moves the inner motor and `Vibrate2` the outer one. The owner turned Linked motors off, moved each slider alone and said so. Turn toy off sent `PowerOff;` at 06:38:03.470, the toy answered `POWEROFF` 142 ms later, and the window kept responding, so the fix of Dec 4, 2026, works. Three more connections ended with a `POWEROFF` that the toy sent on its own. Each of the run's 13 releases took 102 to 104 ms on the thread pool. The window closed with "[window] closing" and "[app] closed", but the toy was off by then, so the close had nothing to stop.
- **The toy's answers.** It echoed all 1,961 levels, with a median of 76 ms and at most 243 ms. The log has no empty reply, so the change of Dec 5, 2026, that skips it works. A first battery reading of 0 came three times, and the answer 5 seconds later was real each time. From 06:19:27 to 06:25:57 the answers had an `s` in front, while the app ran nothing and the reading rose from 18% to 25%.
- **Dropped connections**, at 06:16:07, 06:18:19, 06:18:55 and 06:19:54, none with `POWEROFF`. Both motors were at 20 for the first three, and the battery read 14 to 24% around them. Windows reported the first two 9 and 10 seconds after a `Battery;` that the toy never answered. The toy was advertising again 0.1 to 3.0 seconds after each drop, and the app had it ready 1.8 to 7.1 seconds after. At every connection, the app sent each motor 0 within 150 ms of the toy being ready. One reconnect began with a battery reading of 0, as after a power-on, so the toy may have restarted itself. At 06:35, after 10 minutes off, four connections failed before the fifth held.
- **A bug in Linked motors.** It turned itself off 2 ms after the controls came back from each of the three drops with the motors running, and twice it went on for 1 ms first. `MainView.xaml` draws every control from one DataTemplate, which holds a ToggleSwitch and a Slider and hides the one the control doesn't use. Both are bound two ways. ItemsRepeater reuses the cards of the old controls, and the code that x:Bind generates sets a slider's Maximum before its Value. So when a reused card whose slider stood at 20 became Linked motors' card, the Maximum of 1 pulled the hidden slider down to 1, and the binding turned Linked motors on. The Value of 0 then turned it off. Between sliders of different ranges, a reused slider's old level could reach a new slider the same way and start a part, which CLAUDE.md's rules forbid. That can't happen on a real toy yet, because every Lovense slider runs from 0 to 20. The pretend toys have other ranges, but their connection can't drop.
- **Still to check on the toy.** The log can't say whether the toy kept its last level between a drop and the reconnect. Nobody closed the window with the toy running, or used Copy. Stop was pressed twice, 2 seconds apart, and the log writes the same line for Esc as for a click, so whether Esc works isn't known.

The owner also asked whether Buttplug says which motor is which. Its device config, version 5.57, gives neither of the Edge's motors a description, and gives none to any motor of 155 of the 213 toys with two or more vibration motors. The owner chose not to take it to Buttplug for now.

## Dec 11, 2026: the iPhone app in Kayden's Source

A session started by the session that named the app put the iPhone app in Kayden's Source as an alpha, version 0.1. The owner chose a public repository with the notes in, said yes to the deploy key, and picked the icon.

- **The repository.** kaydenpmd/Nuzzle, public, first pushed at 3281d67 after a scan of every commit for secrets.
- **The first compile and the first pictures.** Build unsigned IPA run 48776384045 built 3281d67 with no warnings from the Swift. Screens run 48776652796 photographed the app in iOS 27.2 simulators with Xcode 27.2, and its four UI tests passed. Without `-demo` the app says there is no Bluetooth, each pretend toy gets its own controls, and the SE scrolls. In light mode the cards are light gray on a white page, which waits for the look audit.
- **The icon.** Six rounds of drafts are in the design library, `apple/ios-app-icons/nuzzle-icon-2026-12-11/`. The owner drew the idea in Paint and asked for it redrawn, not traced. They picked "ripples pink" from round 6, a white shape in the lower-left corner with three ripples, on a pink gradient. `scripts/make_icon.py` draws the light, dark and tinted icons.
- **The release workflow.** `publish-source.yml` is Albums', with the differences CLAUDE.md's "Rules" lists. The deploy key on kaydenpmd/apps is "Nuzzle CI: publish to source.json", and its private half is the `SOURCE_DEPLOY_KEY` secret. A dry-run push with it was accepted by kaydenpmd/apps and refused by this repository.
- **The review.** `/simplify`'s four reviewers found a download address rebuilt from the file's name, version 2 of the release action, the app's name written into the workflow, a repeated `if:`, What's New taken from HEAD, tags that didn't name the platform, and releases for pushes that changed only the UI tests. All of those changed. The icon script lost two settings that did nothing, and its three icons came out byte for byte the same. Left: `build_source.py` reading the privacy string and the minimum iOS from the `.ipa`, download-artifact's `skip-decompress` in place of the second upload, and one outline for each ripple, which would move pixels.
- **The release.** ios-v0.1-b30, from 82a076e, by run 48790061610: 349,609 bytes, and the SHA-256 in the source matches GitHub's file. Nuzzle's page at apps.kaydenpmd.net showed the icon, the listing and the release notes at 375 px in dark mode, with no errors in the console. The README and the repository's homepage came after.

## Dec 11, 2026: Linked motors after a dropped connection

The owner said yes to fixing the bug that the run on the Edge 2 showed in Linked motors. The session worked in copies of the repository made with `git archive`, because other sessions were working in the checkout, and checked the fix on 7f1afed and again on ab5f937, after phase 2 was committed.

- **Reproduced.** A throwaway change to `--screenshot`, never committed, dropped the pretend toy once the page had loaded and let it reconnect. On the old code, the pretend Edge's Linked motors turned itself off at the reconnect, as on the real toy. The pretend VibSiren's Heat switched on and back off within one update, too fast for the pump to send. The other four pretend toys changed nothing on their own.
- **Why not ItemsRepeater.** ItemsRepeater takes an element factory in place of a template, and a factory that made a new card each time would have kept it. Such a factory has to take each old card out of the repeater's children itself, and WinUI's source, `controls/dev/Repeater/ViewManager.cpp`, clears those children after a new list in a loop by index, so taking a card out there skips the next one. A DataTemplateSelector with a template for each kind would still give one slider's card to another slider, and an old level above the new slider's Maximum would still reach the new control.
- **The fix.** `MainView.xaml` has two templates, SwitchCard and SliderCard, and each section is a StackPanel. `MainView.ShowCards` makes a new card for each control whenever `MainViewModel.Intensity` or `Stroke` changes, and gives the card its control before the card goes on the page. A new slider starts at 0, below any Maximum, so setting its Maximum never cuts a value down. The code that x:Bind generates binds a card in one of two methods. ItemsRepeater calls `ProcessBindings` (`ViewManager.cpp`, line 828), which turns on the card's writes to its control before the first update. In that update the hidden slider wrote the cut-down level into Linked motors. ShowCards gives a card its control through DataContext, and that method runs the first update before it turns the writes on. A new card doesn't write to its control while it is set up. ItemsRepeater also put a group around the cards for Narrator, which its `RepeaterAutomationPeer` reports. A StackPanel puts none, as the old comment in `MainView.xaml` wanted.
- **Esc.** The accelerator on Stop has its own handler, `MainView.OnStopKey`. It stops the toy, marks the key as handled and writes "[window] Esc pressed". Microsoft's page on keyboard accelerators says that marking it handled keeps the accelerator from invoking the button, so Stop isn't pressed a second time.
- **Checked.** On both commits: the build with 0 warnings, Tuner.Core's tests (81, then 82), the sandbox, stubcheck with no differences, the Python tests and `parity.py`. The reconnect test ran on all six pretend toys on 7f1afed and on three of them on ab5f937, and every control came back as the rules say, with Linked motors, Top and Bottom as they were and every other control at 0 or off. Screenshots of all six, dark and running, are identical to the pixel before and after the fix, and so are the positions of their text. The sandbox has stand-ins for Panel, UIElementCollection, DataTemplate, KeyboardAccelerator and its Invoked event's arguments, and `xaml_bindings.py` checks each event handler against its own delegate.
- **The review.** `/simplify`'s four reviewers found that `ControlViewModel.IsSlider` and two checks in `App.OnControlChanged` no longer did anything, because a card now has a switch or a slider, not both. The checks had also kept the hidden slider's write to Linked motors out of the log, so a write like it would now show there. They also found a comment about a DataContext the page doesn't have. All of those went. After the changes, the build, the 82 tests and the sandbox passed again. The reconnect test, which now wrote down every change of every control, wrote the same lines as before for three pretend toys, and the six screenshots were identical to the pixel. Left: naming each event's own delegate in `xaml_bindings.py`, which checks the same thing either way.
- **Other projects.** None has the same code. Issun's setup page binds two radio buttons both ways, but nothing reuses them. FluentFlyout is someone else's project, and the design library's templates have no WinUI code.
- **Still to check on the toy.** That Linked motors stays as it was through a dropped connection, and that Esc stops the toy.

## Dec 12, 2026: Issun's log writer and Copy, kept level

A session working in Issun brought five of the six fixes this file left for Issun into Issun's build 222 (kaydenpmd/Issun, c5fee07): Copy's clipboard options, MonoBlock's named font size, the comment on `LogTail.TrimSlack`, Issun's `<Product>` line, and its `build.yml` reading `<AssemblyName>`. Heading levels on Issun's two heading styles change what Narrator reads, so they wait for the owner's yes.

Issun writes its log from a thread of its own now, with a copy of `Platform/LogFile.cs` that counts the lines it couldn't write. `Platform/LogFile.cs` took that count back. A line that fails is still lost, and the next line that reaches the file comes after a `[log]` line such as "3 lines before this one couldn't be written to this file", followed by the error's message. Any exception counts as a failed write, where only IOException and UnauthorizedAccessException were caught before, because an exception that ended the writer's thread would end the app. `Stamp` puts the time on both lines. The comment on `MainView.CopyAsync` no longer says Issun's Copy differs, because Issun's keeps its text out of clipboard history and the cloud clipboard too.

The checks were on the PC. `dotnet build windows/Tuner.sln` gave 0 warnings and 0 errors with cargo on the PATH, the 82 C# tests passed, and a `--screenshot` run wrote its four lines to `nuzzle.log`, with no `[log]` line.

The owner asked the same day whether Issun's page title, its own name under a title bar with the same name, is the standard on Windows. It isn't, and Nuzzle's window has the same layout. Windows' own pages are titled with the page's name, under a title bar that names the app (design library, `audits/issun-2026-11-27/NOTES.md`, "Mistakes found"). A change waits for the owner's choice.

This work wasn't pushed. The main branch is four commits ahead of GitHub, and 5aad644 changes `ios/App/Toy.swift`, so a push would release an iPhone build before the owner's run of phase 2 on the Edge 2.

## Dec 12, 2026: no page title in the Windows window

The owner answered "do all of it" to taking the page title out of Nuzzle's window and Issun's. `MainView.xaml` no longer has Nuzzle under the title bar's Nuzzle, and the page starts with the status card, 13 epx under the title bar, where Windows Settings starts its page's title. The `PageTitle` style went too, since nothing else used it. Issun's build 225 (kaydenpmd/Issun, 1735845) took out its own title the same day, and gave its section headers heading level 2, as Nuzzle's have.

`dotnet build windows/Tuner.sln` had no warnings, and `dotnet test` passed 82 of 82. This PC's own session was disconnected, so `--screenshot` refused, and a self-contained build rendered in Windows Sandbox instead, in dark mode, with `--demo-phase running` and with no phase. The commit stays on this PC with the five unpushed commits before it.

## Dec 17, 2026: dates for versions, Xcode 27, the listing's pictures and AppDrop

The owner asked on Dec 17, 2026, for dates as versions on every app: "change all my versioning to yyyy.mm.dd with a dev label on all my apps. no build number, at least not right there in the version number", and later that day, "take the build number OUT". The same message asked for Xcode 27 and for pictures of each app on its page at apps.kaydenpmd.net. That afternoon the owner asked to "put albums and nuzzle on appdrop and put the appdrop link with the other buttons at the top of each app's page".

- **The iPhone app's version.** `build-ipa.yml` makes it from the date of the commit, in its committer's time zone, and the dev label after the hyphen in `ios/project.yml`'s `MARKETING_VERSION`, `0.0.0-dev`, as Ammy's and Albums' do. The bundle version is the date alone. The tag is `ios-v<version>-<commit>`, the IPA is `Nuzzle-<version>-<commit>.ipa`, the release is named "Nuzzle <version>", and `nuzzle.log`'s first line names the commit. The release before was ios-v0.1-b30, version 0.1 with build 30.
- **Xcode 27.** `.github/select-xcode.sh`, a copy of Ammy's, picks the `xcode-27` runner's newest Xcode 27 release, so iPhone Duo shows Nuzzle on its whole display. The listing pictures' build of 9ae66cf came from `Xcode_27.3_Release_Candidate.app`, because `Xcode_27.3.app` is a link to it on that runner and the script read only the names. 482a08c makes the script judge each folder by where its link leads, before the release, and adds the script to the paths that release the iPhone app (Ammy's HISTORY.md, Dec 17, 2026, "The release candidate").
- **The listing's pictures.** `listing-pictures.yml` is Ammy's, cut down to Nuzzle's demo, which needs no receiver and no Bluetooth. Its UI test opens the pretend Edge, moves Vibration 1 three fifths of the way along and chooses Wave, and photographs the screen in dark mode in one simulator for each of the App Store's five iPhone screenshot classes. It waits until Wave reads as selected, so no picture shows another pattern. iPhone Duo is left out, because a run can't unfold its simulator (Ammy's HISTORY.md, Dec 17, 2026).
- **The review.** `/simplify`'s four reviewers went over the change. `pictures/status_bar.sh` is now Ammy's and Albums' script, and `screens.yml` calls it too, so the Screens workflow's status bar is the listing's. The UI test logs and captures as theirs do. `build-ipa.yml` builds the app for the simulator only when `listing-pictures.yml` asks, so a release doesn't wait for a build it doesn't use. `parity.py` says why the two apps' versions aren't compared. SwiftUI Pro found the test's timestamp made with `String(format:)` and `Date()`, and all three copies of the test now make it with `Date.now` and an ISO 8601 format. Left: the UI test is built again for each class, as in Ammy's and Albums' runs, because the minutes are free on a public repository. The test moves a slider and taps Wave to show the toy running, where the Windows app has `--demo-phase running` for the same picture. A `-demo-phase running` argument in `Toy.swift` would make that one launch, and it waits for the next change to the iPhone app.
- **The Windows app, on a branch.** `date-versions-windows`, on the six commits held on local main, makes the Windows app's version the same way: the date of the commit, with the dev label `Directory.Build.props` sets, worked out by `.github/version.sh`, a copy of Issun's. It also adds Microsoft's WinUI analyzer 0.8.0 to `Tuner.csproj`. A full build with it on Dec 17, 2026, gave no warnings, the 82 tests passed, and the sandbox checks passed. It goes out with the held commits.
- **The recheck.** CLAUDE.md's "Checked against" has the five rules that changed since Dec 11, 2026. Under the rulebook of Dec 16, 2026, the iPhone app's text already has Apple's capitals, and Google's rules wait for the Android app, which is on another session's branch. Under the design rule of Dec 16, 2026, the iPhone screen keeps the Windows window's cards, where iOS's Settings puts a device's controls in a grouped list. That change waits for the owner's yes, because it changes what people see.
- **The release.** Pushing the branch to main released 2026.12.17-dev from 482a08c in run 50108500077, tagged `ios-v2026.12.17-dev-482a08c` and named "Nuzzle 2026.12.17-dev", with 217b12b's message as What's New. Its build log says it chose `/Applications/Xcode_27.2.app`, Xcode 27.2 (27B52). Kayden's Source lists the version alone, with no build number. The Checks workflow passed on the push too, and on the PC beforehand the model's 75 tests passed, `parity.py` agreed, and `generate_parity.py` made the committed `ParityData.cs` again, apart from its line endings.
- **AppDrop.** The release went up on AppDrop with version 0.12.0 of its command, at https://appdrop.app/d/k45x2fc777, whose page read "Install Nuzzle" in Playwright's WebKit as an iPhone 15 shows it. Nuzzle's page on the site has Install with AppDrop after its .ipa.
- **The pictures on the site.** Run 50095595056 of `listing-pictures.yml` took the five pictures on 9ae66cf. 482a08c changes only the Xcode script and the paths that release the app, so the screen is the release's. In the first attempt GitHub cancelled the job for the 1206 x 2622 class, because no Mac runner took it, and `gh run rerun 50095595056 --failed` took it in a second attempt, with the same build. They have been on Nuzzle's page since that day, as WebP files (kaydenpmd/apps' HISTORY.md, Dec 17, 2026, "Nuzzle's release, pictures and AppDrop link, and no build numbers").

## Dec 17, 2026: a grouped list on the iPhone, the day's number and a new subtitle

**The grouped list.** The owner said yes to laying the iPhone screen out as a grouped list, as Settings shows a device's controls. `ContentView` is a `Form`: the status first, then Intensity, Stroke and Pattern sections for the toy's controls, Log, and Turn Toy Off for a Lovense toy. Stop is a bar over the foot of the list, `safeAreaBar` from iOS 26 and `safeAreaInset` with the list's background before. The log sheet keeps its own Stop, in a `safeAreaInset`, so on iOS 26 it doesn't fade the list under it as the main screen's bar does. Sharing the bar would change how the sheet looks, so it waits for the owner's yes. A comment that said where Settings puts Forget This Device came out, because the design library has no capture of iOS's Bluetooth device page to check it against.

**The subtitle.** The owner asked for the listing's subtitle to read "Remote for sex toys". It was "Alpha remote for Lovense toys".

**A number for a day's later releases.** The owner asked for a number when a day has more than one release, in the form 2026.12.17.1-dev (global HISTORY.md, Dec 17, 2026). `build-ipa.yml` asks `.github/day-number.sh`, a copy of Ammy's, which counts the `ios-v` release tags of that date and label on origin, and hands the release its tag. A release made again from the same commit keeps its number. Each release also puts its build on the AppDrop link the site offers, which the owner said yes to that day.

## Dec 17, 2026: the Windows and Android apps on the site

The owner asked: "windows and android screenshots for nuzzle on my site please. just include all platforms for every app in general". Nuzzle's page had shown the iPhone app alone.

**Windows.** `pictures/windows/run.ps1` is Issun's sandbox picture step cut down to Nuzzle. It publishes the window as `build-windows.yml` does, starts Windows Sandbox with a screen of 1440 x 900 view pixels, puts the desktop in Windows' dark theme with its icons hidden, opens Nuzzle with `--demo`, and sets every switch on, every slider to three fifths and Wave, as `--demo-phase running` does. Linked motors was already on in the demo. The first run, `20261217-124627` in `%LOCALAPPDATA%\NuzzleSandbox`, chose Wave through UI Automation, which left the keyboard's focus box around Steady. The second, `20261217-124901`, clicked Wave with the mouse after moving the pointer with SetCursorPos, which left Wave drawn as it is under the pointer. The third, `20261217-125121`, moved the pointer with real mouse input, and its picture is the site's. Each run took about two minutes.

**Android.** The Android app is on the branch `claude/android-01dab3`, in another session's folder. A detached checkout of its f6db475 in this session's scratchpad ran `:app:updateDebugScreenshotTestDefaultTestSuite` in 73 s, with the JDK and SDK that the branch's CLAUDE.md names, and drew all 13 of `Pictures.kt`'s pictures. The site's is `PhoneEdgeRunning`, 1079 x 2339 px, with no status bar, because Android's renderer draws none.

## Dec 17, 2026: the grouped list released, and its pictures on the site

Nuzzle 2026.12.17.1-dev, tag `ios-v2026.12.17.1-dev-2ccf75d`, has the grouped list, the subtitle "Remote for sex toys" and the day's number. Its release notes are c8b6069's message, because the notes come from the newest commit that changes `ios/`. Kayden's Source and the site's AppDrop link have it.

The iPhone pictures on the site are from run 50127377475 of c8b6069, which shows the same screen as the release. On the first attempt, GitHub found no runner for the build job, so the pictures waited for the second. The Windows and Android pictures stayed as they were, site commit 4f116bc.

## Dec 17, 2026: no label on AppDrop builds

With no `--label`, AppDrop's command labels a build with the git branch of the folder it runs in (`gitBranch` in version 0.12.0's `lib.mjs`), and AppDrop's page shows the label after the app's name. The release step ran it in the checkout of `main`, so Nuzzle's link reads "Nuzzle (main)", as Ammy's reads "Ammy (main)", and the owner asked that day: "how much of this dumb shit in parentheses was added by you". The release step now runs the command from the runner's temp folder, where it sends no label. A link keeps its label when a build comes without one, as Ammy's 2026.12.17.3-dev showed, and no version of the command up to 0.14.0 clears one, so Nuzzle's link still reads "Nuzzle (main)". A new link made outside a repository would have none, which waits for the owner.

## Dec 17, 2026: Stop's bar in the log sheet

The log sheet had Stop in a `safeAreaInset` with the system background behind it, so on iOS 26 the log ended at a solid band, where the main screen's list scrolls under a `safeAreaBar` and fades at the bar's edge. Claude proposed the same bar for the log, and the owner answered "yes". The log sheet now uses the main screen's `stopBar`, which takes the background that the button sits on before iOS 26: the grouped background on the main screen and the plain one in the log. The listing's pictures show only the main screen, so none was taken again.

## Dec 18, 2026: Nuzzle moves to .NET 10

Microsoft's support for .NET 9 ended on Nov 10, 2026. The Windows app's .exe has its own copy of the .NET runtime, and Microsoft no longer fixes security problems in the .NET 9 runtime. Issun moved to .NET 10 on Dec 18, 2026, in its commit 225edb8. Nuzzle's Windows app is set up the way Issun is, and "Keep every project level" in the global CLAUDE.md asks for the same move here.

**What CI built with.** `build-windows.yml` and `checks.yml` asked `setup-dotnet` for 9.0.x. With no `global.json`, `dotnet` takes the newest SDK on the machine. In the last Windows build, run 48776312300 of 3281d67 on Dec 11, 2026, `setup-dotnet` set up SDK 9.0.321, and the build used `C:\Program Files\dotnet\sdk\11.0.100`, .NET 11's SDK. That SDK warned NETSDK1244 about `IncludeAllContentForSelfExtract`, and the .exe was 95,264,113 bytes. Its tests ran on `net9.0`, as did those of the last Checks run on main, 50172225599 of 2eb7f8f.

**The change.** d691b6b moves the window to `net10.0-windows10.0.22621.0`, and Tuner.Core, its tests and stubcheck to `net10.0`. `global.json` asks for SDK 10.0.405 or a later .NET 10 SDK, with no previews, as Issun's does. Both workflows' `setup-dotnet` steps read it with `global-json-file`. A change to `global.json` now starts the Windows build too, because it can change the .exe. Stubcheck's MetadataLoadContext moved from 9.0.0 to 10.0.16, the version of the .NET 10 runtime on this PC and the runners. These were real changes to `Tuner.csproj`, `stubcheck/Program.cs` and `build-windows.yml`. The dates in their comments are American now, as the rule on American dates asks for a real change. The held branch `date-versions-windows` makes the same change to `Tuner.csproj`'s comment.

**The sandbox.** On Dec 18, 2026, packages.ubuntu.com listed Ubuntu 24.04's own `dotnet-sdk-10.0` as 10.0.114. The root `global.json` refuses that SDK. `checks/sandbox/global.json` takes any .NET 10 SDK instead, and `run.sh` says why. To see which file `dotnet` uses in the sandbox, the root file asked for 10.0.999 for a moment. `dotnet` then failed in the root folder, and the sandbox still built with 10.0.405. The sandbox had set `LangVersion` 13 for its stand-ins, and d691b6b set 14.

**Breaking changes.** Claude read Microsoft's list of breaking changes in .NET 10, last updated Nov 12, 2026, against the code on main, and none of its entries changes what Nuzzle does. On Windows, CTRL_CLOSE_EVENT and CTRL_SHUTDOWN_EVENT no longer raise ProcessExit. The window is a `WinExe`, with no console to get them. Nothing in Nuzzle handles ProcessExit, and `App` closes the log itself. A single-file app no longer adds the .exe's folder to the folders the runtime searches for native libraries. Nuzzle's P/Invokes on main name only Windows' own DLLs, which Windows finds in its system folder. Phase 2, in the six commits held on local main, adds `[DllImport("tuner_toys")]` for a DLL that goes inside the .exe, and no .NET 10 build of phase 2 has run. C# 14 can bind a call on an array to a new overload for spans. The only `Reverse` call in the code is `Enumerable.Reverse(_held)`, a static call on its class, and the code has no expression trees. Before this change, `dotnet` on the PC already used SDK 10.0.405 and compiled the code as C# 14. System.Text.Json now throws when two properties of a type map to the same name. The `.text.json` file that `--screenshot` writes has five properties with five different names: text, x, y, w and h. NuGet now audits the packages that other packages bring in, and no build gave a warning about any of them. The rest of the list is about ASP.NET, WPF, Windows Forms, containers, cryptography, Unix or packages Nuzzle doesn't use.

**Checks on this PC.** With SDK 10.0.405 and runtime 10.0.16, all 81 tests of `dotnet test windows/Tuner.sln` passed on `net10.0`. `dotnet build windows/Tuner.sln` gave no warnings and no errors. `bash checks/sandbox/run.sh` passed, with its 81 tests. Stubcheck compared 104 stand-in types and 241 of their members with the 41 real assemblies, and it printed "No differences". The model's 75 tests, `parity.py` and `parse_swift.py` passed. `generate_parity.py` wrote the same `ParityData.cs`, apart from its line endings. Published as one file, the way CI publishes it, the .exe was 96,387,808 bytes, with no warnings. The .exe from origin/main on .NET 9, published the same way, was 95,260,990 bytes. Each .exe drew its demo with `--screenshot --theme dark --demo-phase running`, and their logs named .NET 10.0.16 and .NET 9.0.23. The pictures were 600 x 1451 and the same to the pixel, with the same 27 pieces of text in the same places. The window looks the same on .NET 10, and the site's Windows picture stays as it is. Both runs added their lines to the PC's `%LOCALAPPDATA%\Nuzzle\nuzzle.log`.

**The branch's runs.** On the branch `dotnet10`, Build the Windows app, run 50262261643, and Checks, run 50262266489, passed on Dec 18, 2026. Both found SDK 10.0.405 and runtime 10.0.16 already on the runner. Each ran the 81 tests on `net10.0`. The .exe, `Nuzzle-1.0.0-b45-d691b6b.exe`, was 96,387,702 bytes, and its build gave no NETSDK1244 warning.

**The review.** The usage limit stopped this work on Dec 18, 2026, and it started again on Dec 22, 2026, with /simplify's four reviews of d691b6b. The sandbox's `LangVersion` 14 was a copy of what `latest` gives the real projects, as three of the reviews found. b3f9fd3 sets `latest` in the sandbox too. Both global.json files allow only a .NET 10 SDK, and with it both compile as C# 14. Comments in `build-windows.yml`, `checks.yml` and `run.sh` repeated the 10.0.405 in `global.json`, as two of them found. b3f9fd3 has them name the file instead. The altitude review found that the floor of 10.0.405 doesn't change which SDK CI uses, because `setup-dotnet` installs the newest .NET 10 SDK with `latestFeature`, whatever patch the file names. It suggested 10.0.100 and no sandbox file. The floor stays as Issun's file has it, and on a PC it refuses an older .NET 10 SDK. Searching for stubcheck's build folder in place of naming it would change the folder stubcheck reads, and it stays out. So does one shared target framework, which Issun's HISTORY.md of Dec 18, 2026, rejected. The efficiency review found nothing to cut. With b3f9fd3, `bash checks/sandbox/run.sh` passed again. On the branch, Build the Windows app, run 51216403274, and Checks, run 51216407420, passed on b3f9fd3 on Dec 22, 2026. Each ran the 81 tests on `net10.0`, and the .exe, `Nuzzle-1.0.0-b46-b3f9fd3.exe`, was 96,387,704 bytes. Both commits went to main that day.

**The recheck.** The rulebook for interface text changed on Dec 18, 2026. Its new sections, GNOME's and KDE's rules, are for Linux apps, and Nuzzle has none. The rulebook's 38 pages from Microsoft and 24 from Google were fetched again that day, and its rules for Windows and Android stayed as they were. Nuzzle's interface text stays as it is.

**Held work.** The six commits on the shared checkout's main that aren't on GitHub, and the branch `date-versions-windows`, start from a main on .NET 9. They leave every `TargetFramework` line as it was. ab5f937, one of the six, changes `build-windows.yml`, `checks.yml` and `Tuner.csproj`. `git merge-tree` merged local main and `date-versions-windows` each with d691b6b, with no conflict in those files. Both already conflicted with GitHub's main in CLAUDE.md, HISTORY.md and SETUP.md before this change, and still do.

## Dec 22, 2026: the Windows app gets its icon

The Windows app had no icon, so its title bar and its taskbar button showed Windows' own pictures for a program without one. Claude drew the iPhone's icon again for Windows and for Android, and on Dec 22, 2026, the owner saw both and said yes to putting them in. The Android one is on the branch `claude/android-01dab3`.

**The drawing.** It is the iPhone's light icon with the corner that Apple Music 1.1795 has on Windows, a radius of 0.264 of the width with 0.6 smoothing. A ripple is 20 of the iPhone icon's 1024 units wide, which is 0.3 px in a 16 px picture. So a picture under 20 px has one ripple, 1.15 px wide, and one under 30 px has two, 1.2 px wide. One under 48 px has three, 1.2 px wide, and a larger one has three that are at least 1.35 px wide. The design library's `cross-platform/app-icons-windows-android/` has the pictures the owner saw, the measurements, and Microsoft's and Google's guidance.

**The script.** `scripts/make_windows_icon.py` writes `windows/src/Tuner/Assets/nuzzle.ico` in the 16 sizes of Issun's icon, from 16 to 256 px, with the `.ico` writer from Issun's `tools/make_icon.py`. It draws with `scripts/make_icon.py`, whose drawing was split into functions for it. The changed `make_icon.py` still writes the iPhone's three icons byte for byte as they were, and nothing in `ios/` changed. Each of the `.ico`'s 16 pictures is the same to the pixel as the one from the script that drew what the owner saw.

**The app.** `ApplicationIcon` puts the `.ico` in the `.exe`. `WindowFit.SetIcons` loads the window's big and its small icon from there, in the sizes Windows gives for the window's DPI, and sets both with WM_SETICON, as Issun does. The log says `[window] icons 48 and 24 px at 144 dpi`.

**What Windows shows.** The `.ico` put together again from the published `.exe`'s resources is the file in the repository, byte for byte. At 100, 125, 150, 200, 225, 250, 300 and 400%, the `.ico` has a picture of the size Windows uses for each of the window's two icons, and Windows loads it as it is. At 175% those sizes are 56 and 28 px, and at 350% they are 112 and 56 px. The `.ico` has none of the three, so Windows scales another picture there. In Windows Sandbox at 150%, WM_GETICON gave back the 48 px picture and the 24 px one, each the same as the `.ico`'s to the pixel. The title bar shows the 24 px picture as it is, within 1 of 255. The taskbar's icon is 36 px. The 48 px picture scaled down comes closest to it, 1.4 of 255 away on average, and the `.ico`'s own 36 px picture is 3.0 away. So the taskbar of Windows 11, build 26100, draws the window's big icon and not the 36 px picture.

**The site's picture.** `pictures/windows/run.ps1` took it again with the icon, 2160 x 1350, in the run `20261222-210718`. It isn't on the site yet.

**The reviews.** /simplify's four reviews went over this change and the Android one together. The window's DPI is read once now, the script's angle limit is gone, and a ripple's width is in the icon's units. Left, with the reasons:

- The Windows App SDK's own `AppWindow.SetTaskbarIcon` and `SetTitleBarIcon` take an icon each, and could replace the calls to Windows in Issun and here. Nobody has tried them yet.
- The icons are set once, as Issun's are. A window moved to a display at another scale keeps the ones it opened with.
- The build also puts `nuzzle.ico` in the single-file `.exe` as a loose file, about 48 KB compressed. An icon on the About card would read it from there, as Issun's does.

Microsoft's WinUI review found nothing to fix. Its analyzer didn't run, because main doesn't have the package yet.

**Checks.** `dotnet build windows/Tuner.sln` gave no warnings and no errors, and all 81 tests passed. The model's 75 tests, `parity.py`, `parse_swift.py` and `bash checks/sandbox/run.sh` passed. Stubcheck compared 104 stand-in types and 241 of their members with the 41 real assemblies, and it printed "No differences".

## Dec 22, 2026: the taskbar's icon after a slow start

A picture of 671b4ed in Windows' light theme, taken in Windows Sandbox at 9:49 PM on Dec 22, 2026, showed Nuzzle's icon in the title bar and Windows' default picture on the taskbar button. The log said 13 seconds earlier that both icons were set. The other three starts in the sandbox that evening had the right icon in both places.

**Why.** The taskbar gets a new window's icon by sending it WM_GETICON, and in the test below it stopped waiting for the answer after 300 to 600 ms. When there is no icon from the window, Microsoft's page on that message says to try the one of the window's class next, and then Windows' default picture. WinUI's window class has no icon. `WindowFit.SetIcons` runs before the window opens, so the window had its icons, but its thread was still busy with the first drawing and didn't answer in time.

**The test.** Three builds of the app were held up on purpose for 0, 300, 600, 1200 and 3000 ms right after the window opened. Each was started ten times in the sandbox, twice at each length, and its taskbar button was photographed 5 seconds after the window answered again.

- 671b4ed had Windows' default picture in all six starts of 600 ms or more, and its own icon in the other four.
- A build that sent the icons again once its thread was free had the right icon in all ten.
- So did a build that also put them on the window's class.

In one more start of each, held up for 3 seconds, the button was photographed after the first second too. Only the third build had the right icon by then. The other two had Windows' default picture, and got their own icon after the window answered.

**The fix.** `SetIcons` puts both icons on the window's class too, with `SetClassLongPtr`. In the sandbox's next four starts, two in the light theme and two in the dark one, the title bar and the taskbar had the right icon. The icons read back from the window and from its class are the `.ico`'s 48 and 24 px pictures, with no pixel different. Issun sets its icons as 671b4ed did, so its taskbar button may have the same fault. The fix for it is in CLAUDE.md, under "Checked against".

**The site's picture.** `pictures/windows/run.ps1` took it again with this build, in the run `20261222-220612`. Its icons are the same to the pixel as in the 9:09 PM picture, and it isn't on the site yet.

**Checks.** `dotnet build windows/Tuner.sln` gave no warnings and no errors, and all 81 tests passed. The model's 75 tests, `parity.py`, `parse_swift.py` and `bash checks/sandbox/run.sh` passed, and stubcheck printed "No differences".

## Dec 22, 2026: the title bar takes the window's theme

The Windows window set `TitleBarTheme.UseDefaultAppMode`, under the comment "The title bar follows the app's theme." It is Issun's code, and Issun's HISTORY.md of the same day says how the fault was found: Microsoft's new advice on title bars, its reference for `UseDefaultAppMode`, and the lab in Windows Sandbox that showed the setting follows Windows' mode and not `--theme`. Started with `--theme dark` on a light Windows, Nuzzle's dark window, #262d32, had a light title bar, #eef4f9, with black buttons. Started with `--theme light` on a dark Windows, its white window had a dark title bar, #1b202d, with white buttons.

**The change.** `WindowFit.Prepare` now sets `PreferredTheme` to `Light` or `Dark` from the content's `ActualTheme`, and sets it again on `ActualThemeChanged`. The handler goes when the window closes, as Issun's does. Each time, it writes a line such as `[window] title bar Dark, the theme of its content`. In the lab, the change gave the title bar #1a2228 with white buttons on a light Windows under `--theme dark`, and #f1f3f9 with black buttons on a dark Windows under `--theme light`. Inactive, it was #202020 and #f3f3f3. With no `--theme`, the title bar was the same before and after, and it followed a change of Windows' mode while the app ran. In hcblack.theme and hcwhite.theme, Windows drew the theme's own colors for every build. The lab's builds were 2eb7f8f on .NET 9, before the change and with it.

**The stand-ins.** The sandbox's stand-ins gained `ElementTheme`, `FrameworkElement.ActualTheme` and `ActualThemeChanged`, `WindowEventArgs` and `Window.Closed`. `TitleBarTheme` keeps only the two values the app uses, `Light` and `Dark`, with their real numbers, 2 and 3. Stubcheck's first run, on Nov 29, 2026, had found the stand-in's values one out. The date in that comment is American now, and `WindowFit.cs` says "centered" in place of "centred".

**Checks.** On .NET 10, after the day's move, `dotnet build windows/Tuner.sln` gave no warnings, all 81 tests passed, and `bash checks/sandbox/run.sh` passed. Stubcheck compared 106 stand-in types and 243 of their members with the 41 real assemblies and printed "No differences". Main has no WinUI analyzer yet, because it comes with the held branch `date-versions-windows`, and Issun's build of the same code with the analyzer gave no warnings. /simplify's four reviews and Microsoft's WinUI review went over both apps' change together, as Issun's HISTORY.md says.

**The pictures.** The site's Windows picture comes from `pictures/windows/run.ps1`, in Windows' dark theme without `--theme`, where the title bar is the same before and after, so it stays. `--screenshot` draws the page with `RenderTargetBitmap`, without Windows' title bar.

## Dec 23, 2026: the Windows window level with Issun's, and one slider for linked motors

The owner wrote on Dec 23, 2026: "also you haven't been keeping my apps uniform enough. nuzzle was missing its title on ios. issun and nuzzle for windows have different logs and diagnostics buttons in terms of text (nuzzle has more text on the buttons I believe). and the stop button's behind area looks different between ammy and nuzzle on ios currently". Then: "what i wrote for inconsistencies were just examples. i want you to be better about this in general". This entry is about the Windows window, on the branch `uniform-windows`. The iPhone app's part is on the branch `title-and-expiry`.

**The commits held on the PC.** The branch `phase-2-buttplug-library` (db2521d) and the main checkout's local `main` have the same six commits of Dec 11 and 12, 2026, which are only on the owner's PC. They have phase 2, in which the app drives toys through Buttplug's library. They wait for the owner's run on the Edge 2 through that library, with Linked motors through a dropped connection and Esc. `date-versions-windows` has four more commits on top of them. Seven of the ten don't need the library, so this branch has them under new hashes:

- 79e9f19 is bd72077, a new card for each control. The bug it fixes happened on the owner's Edge 2 on Dec 11, 2026, with the build of 3281d67, which doesn't have Buttplug's library. So GitHub's main has had the bug too.
- 7bad648 is 58a250e, the count of the lines the log couldn't write.
- 6c54e9a is db2521d, which took out the page's title.
- 188fd51, 548930e and d91fdc6 are f03a469, acc1dd7 and dbe735d, the commit's date as the version.
- 019b44a is b817bda, Microsoft's WinUI analyzer.

That leaves 5aad644, ab5f937 and 2cd414e of phase 2. Its branch needs a rebase onto origin/main, because the move to .NET 10, the app's icon and this work came after it, and the rebase leaves out the three commits that are here. In a trial on Dec 23, 2026, 5aad644 and ab5f937 went on top of this branch without a conflict, and 2cd414e had conflicts in CLAUDE.md, HISTORY.md and SETUP.md alone. Nobody has built the result. 5aad644 changes `ios/App/Toy.swift`, and a push of it releases an iPhone build.

**When this branch is on main, two local branches can go.** `date-versions-windows` has nothing that isn't here or on `phase-2-buttplug-library`. `listing-pictures-lab` has two commits that GitHub's copy of it doesn't have. 50f4550, which makes the pictures' test wait for Wave, has been on main since Dec 17, 2026, and de37ab4 merges it into the lab. The lab's push trigger, e5f476c, is on GitHub's copy.

**The size.** Since the scaffold, d7d4bb9, the window opened at 480 by 780, and its smallest size was 360 by 420. No comment, note or entry says why. Its cards were 432 wide, and the toolkit puts what is at a card's right under the title when the card is narrower than 476. So Turn toy off, the switches and the version were under their titles. The window opens at 560 by 820 now, and its smallest size is 520 by 640, as Issun's is. Its cards are 512 wide. At 520 they are 472 wide, so what is at the right goes under the title there, in both apps, and at 524 it stays at the right.

**What else a person sees.**

- The page has the title bar's color. It was ContentDialogTopOverlay over the window's backdrop, #262c35 beside a title bar of #1b202c, and it stayed so when Stop was gone.
- The numbers beside the sliders are in Body, 14. They were in Caption, 12.
- A Bluetooth problem is a red banner at the top of the page, as the owner asked for Issun on Dec 16, 2026. It was a yellow warning in the status card, and Narrator was told only its first line.
- A spinner is in Turn toy off's place while the app looks for a toy or connects to one.
- The log has no "What was sent and received" under its title. The button there says "Copy log" where it said "Copy", and "Open log folder" is beside it. The times on the screen end at the second, and the file keeps the milliseconds.
- The log's box gets wider with the window. It stayed as narrow as it had been, because the toolkit's card gave it the width it asked for.
- About has the app's icon, and the commit's date as the version. The icon had waited for the owner's yes since Dec 22, 2026, and the rule that the owner's message became gives every app on a platform the same About.
- The page has no title. The title bar above it says Nuzzle.
- Opening Nuzzle again brings its window to the front. It opened a second Nuzzle, and two of them could both send levels to the toy.

**The words for a Bluetooth problem.** Issun's banner has one message and no title, so each title and its detail became one message:

- "Bluetooth is off" and "Turn it on in Settings or in Quick Settings." became "Bluetooth is off. Turn it on in Quick Settings or Settings."
- "Bluetooth isn't allowed" and "Windows is keeping this app from using Bluetooth. Check Privacy & security in Settings." became "Bluetooth isn't allowed for this app. Check Privacy & security in Settings."
- "No Bluetooth on this PC" and "This app needs a Bluetooth 4.0 or newer adapter." became "This app needs a Bluetooth 4.0 or newer adapter, and this PC doesn't have one."

The first two start with the words that the iPhone and Android apps have.

**One slider for linked motors.** The owner asked on Dec 23, 2026: "in nuzzle, collapse all sliders to one if "linked motors" is on". 3859f79 does it in the model, the C# and the Swift. It's on the branch `linked-slider`, cut from main so that the iPhone's branch and Android's can take it too, and here it's ea81f1e. 27e03e9 replaces only the vibration motors' cards when the switch is turned, without an animation, so the keyboard's focus and Narrator stay on the switch. A Windows build of main needs 79e9f19 and 27e03e9 as well as 3859f79, because main's window reuses its cards, and a reused card can write its last value into another control.

**The status card stays.** Issun has a row that says Status, with the state at its right. The owner was asked on Dec 23, 2026: "Do you want me to make Log a page with an arrow in Nuzzle's iPhone app, and keep the status card as it is, with a spinner added while it looks for a toy?" The answer was "yes". It holds for the Windows window too. The card keeps the toy's name and battery, and there's no Status row. The Log page is for the iPhone alone. On Windows, Log stays an expander, as in Issun.

**The same already.** The backdrop, the title bar and the rest of the frame in `WindowFit.cs`, the page's margins and its 1000 epx column, the styles `Card`, `Row`, `SectionHeader`, `RowTitle`, `Caption` and `MonoFont`, the log's box following its last line, and `Announce.cs`.

**Different for a reason.**

- Nuzzle's first card has no header over it, as the first card of Settings' System > About page has none.
- Linked motors is a switch, because it works at once. Issun's check boxes wait for Apply.
- Stop fills the right half of the column, where ContentDialog puts its only button. Issun's setup buttons are at the right and at least 120 wide, by Microsoft's guidance for wizards.
- Open log folder is in the Log section, because Nuzzle has no Diagnostics section, where Issun has it.
- Closing Nuzzle's window stops the toy and ends the app. Issun goes on in the notification area.

**For Issun.** Nothing in Issun changed. This work found:

- Setup's buttons don't show their keys (`SetupView.xaml`, 209 and 222). Stop shows Esc in a tooltip, as Microsoft advises.
- The log's card and Diagnostics' are built as the log's card was here (`MainView.xaml`, 414 and 387), so Issun's log box may stay narrow too. `ContentAlignment="Vertical"` fixed it here, and nobody has tried it there.
- A banner whose message changes while it's open, or the first one to open, may not be read out. The copy of `ProblemInfoBar` here closes the bar, makes its automation peer and opens it again, and a program listening where Narrator does heard every message.
- Issun lets go of its lock only once its host has stopped. Opening it again in those seconds signals the copy that is quitting, and nothing opens. Nuzzle lets go of its lock as closing starts.
- At a smallest width of 524, what is at a card's right would stay there, in both apps.
- The icons on the window's class are in Issun's 056baa0, on its branch `titlebar-theme`, which isn't released yet.

**Checks.** `dotnet build windows/Tuner.sln` gave no warnings and no errors, with Microsoft's analyzer in it, and all 83 tests passed. The model's 78 tests, `parity.py`, `parse_swift.py` and `bash checks/sandbox/run.sh` passed. Stubcheck compared 112 stand-in types and 268 of their members with the 41 real assemblies, and it printed "No differences". The lines of `pictures/windows/run.ps1` published the `.exe`, whose About says 2026.12.23-dev.

A test program that isn't in the repository moved the controls of the app's own window with pretend toys, where nobody saw it, and all 58 of its checks passed:

- The one slider moves both motors, and turning the switch keeps its card and the keyboard's focus. Motors at 12 and 5 stay there when it's turned on, and the slider shows 12.
- Three motors, ranges of 3, 100 and 100, and two motors beside a rotation each get the right sliders. A toy with one motor has no switch.
- After each of three dropped connections with both motors at 20, Linked motors was still on, both motors were at 0 and every card was new.
- The listening program heard every status and every banner.

The log's box had the right width at nine widths of the page, both after the page got wider and after it got narrower. `--screenshot` showed the Edge, nora, max, keon, vibsiren and hush at 560 wide with nothing cut off, in light and dark. A trial merge with `titlebar-theme` (ce31056) had conflicts in the notes, in one comment of `WindowFit.cs` and in two neighboring stand-ins of `WindowsStubs.cs`. With both sides kept, it passed the same checks.

**Still to check.** The Edge 2 hasn't run with this window, and nobody has heard Narrator in it. A session can't look at whether a second launch puts the window in front, or whether Open log folder opens File Explorer, because either would put a window on the owner's desktop. The site still has the picture of the window from before the icon.

## Dec 23, 2026: the iPhone's screen level with Ammy's

The owner asked on Dec 22, 2026, for a title, "add a title to the top of nuzzle on ios btw", and for the sliders, "and make nuzzle's bars slide smoothly and then snap to the nearest point after letting go". On Dec 23, 2026, they wrote "also you haven't been keeping my apps uniform enough. nuzzle was missing its title on ios ... and the stop button's behind area looks different between ammy and nuzzle on ios currently / please fix this". Later that day, through the Everything session, they asked "in nuzzle, collapse all sliders to one if "linked motors" is on", which is the commit both apps share, ea81f1e.

The title is `.navigationTitle("Nuzzle")` in a `NavigationStack`. From iOS 26 Stop is a `safeAreaBar` on the stack, because one on the list makes the large title jump, as Ammy's lab of Nov 2, 2026, found. The stack's bar doesn't give its room to the pages inside it (FB23732628), so `BarRoom`, copied from Ammy, gives each page the bar's height as UIKit's safe area. The list's last row then scrolls clear of Stop, and iOS keeps Picture in Picture above it. Stop moved to where iOS puts its own wide button, 38 pt from each side and from the bottom, in Medium, as Ammy's buttons are, and its red stays.

Stop became a glass button, as Ammy's are, which took away the strip behind it that the owner saw. The first bar lab, run 51295478009, changed the button and the place one at a time. In iOS 27.2 the system drew a strip with a line along its top behind the filled button, in the old place and in the new one, and nothing behind the glass one, as it draws nothing behind Ammy's glass buttons in their listing pictures. The lab's variant that asked for the soft edge effect, `scrollEdgeEffectStyle(.soft, for: .bottom)`, showed the rows fading out under Stop. Neither app asks for it.

During a drag, `LevelSlider` keeps the thumb's place in its own state, and it shows and sends the nearest step. When the finger lifts, the thumb slides to that step. A UI test couldn't check its VoiceOver steps, as CLAUDE.md says.

The owner said yes on Dec 23, 2026, through the Everything session, to "Do you want me to make Log a page with an arrow in Nuzzle's iPhone app, and keep the status card as it is, with a spinner added while it looks for a toy?", after seeing mock-ups. The Log row is a `NavigationLink` to `LogView`, as Ammy's History row is. The page gets the bar's room from a `BarRoom` of its own, through the environment value `stopBarRoom`. The spinner is a `ProgressView` at the end of the status's row while the app looks for a toy or connects to one, the states in which Windows shows its spinner. The empty log says "No Entries" under clock.fill, as Ammy's History says "No History". Denied Bluetooth gives the purpose string as its reason, and the status's two lines are 4 pt apart, `CGFloat.rowLineGap`, as Ammy's are.

The same day the Everything session asked for a short log to start at the top of its page, as it does in the Windows app. The old sheet put a short log at the foot, and so did the page at first, because both open at the newest line with `.defaultScrollAnchor(.bottom)`. From iOS 18, `.defaultScrollAnchor(.topLeading, for: .alignment)` after it puts a short log at the top, and the page still opens at its newest line. Apple's page for `defaultScrollAnchor(_:for:)` has the same two lines as its example. iOS 17 has no anchor for the alignment alone, and there a short log is still at the foot.

The Everything session also asked for the times on the Log page to end at the second, as they do in Issun, in Nuzzle's Windows app since that day's Windows work, and in its Android app since the same day. `ToyLog`'s clock went from "HH:mm:ss.SSS" to "HH:mm:ss". `LogFile` still stamps each of the file's lines with the date and the milliseconds.

The pictures. The first bar lab, run 51295478009, photographed Stop before the change on the SE and the 17 Pro. On the SE Stop covered Wave, so the listing test's tap on Wave pressed Stop, and the test now drags the list until Wave is clear of Stop. The second bar lab never got a runner. The third, run 51338547119, photographed the release's code on the SE and on an iPhone 18 Pro simulator, whose screen is the 17 Pro's, 402 by 874 pt. On both, Stop is 38 pt from each side and from the bottom, on the main page and on the Log page. It's 299 pt wide and 50.5 pt tall on the SE, and 326 pt wide and 50.33 pt tall on the 17 Pro. On the SE, at rest the Log row shows under Stop with nothing drawn behind it, as Ammy's Version row does, and after a drag the list's last row ends above Stop. The Log page opens at its newest line, above Stop. On the 17 Pro, with Linked Motors on, the list ends above Stop, so nothing is under Stop as the app opens.

The Screens lab, run 51348688988 on the branch screens-after-lab, photographed the release's code on the SE and the 17e, in dark and in light. On both phones a short log starts at the top of its page, and its times end at the second. With Linked Motors off, the 17e's list runs under Stop, and nothing is drawn behind Stop. The empty log's page was blank, with a gray box behind the title. Its accessibility tree showed the log's empty scroll view 0 pt wide. `ContentUnavailableView`, an overlay on it, was 64 pt wide, and its own scroll view was scrolled 996 pt to its foot. In run 51359150873 the scroll anchors came before the overlay, and the page was still blank. The empty state now takes the scroll view's place in a `Group`, as "No History" takes the list's place in Ammy's History. Run 51382107255, on lab commit 157d4a3, photographed "No Entries" under its clock in the middle of the page on both phones. Run 51348688988 was the first to photograph the empty log. The old sheet's scroll view held "Nothing yet" while the log was empty, so it was never empty itself.

On the SE, Stop covers the bottom half of the Log row as the app opens. The test's tap at the row's middle, 4.5 pt above Stop's top edge, pressed Stop, as nuzzle.log's "[screen] Stop pressed" shows. A person scrolls first, and so does the test now. The simulator's iOS 27.2 never asked about Bluetooth, so no answer could put the app in the denied state. A lab-only `-demo-toy denied` puts the demo in that state for its picture, as a lab-only `-demo-toy none` keeps the demo looking for a toy, for the spinner's. Run 51375460321, on the branch screens-before-lab, photographed the same steps on b2fc647's code, which had the Log sheet, for the owner's pictures of before and after.

The reviews. `/simplify`'s four angles went over the Log page, the spinner and the status, and these findings are fixed:
- The denied-Bluetooth line reads the purpose string from Info.plist in place of a copy.
- The main page has a Magic Tap of its own, as the log's page has, because each page of the stack is in a hosting controller of its own, which the action outside the stack may not reach. The one outside the stack stays for Stop.
- The log's page makes its text once for each update, not twice.

These were left, each with its reason:
- A shorter walk up to the page in `BarRoom`. It waits for the next change to `BarRoom` in both apps, because the code is the same as Ammy's.
- Stop's action through the environment in place of `LogView`'s parameter. It would add an entry to save one parameter, and it would move the path before iOS 26, which no lab runs.
- `looking` repeating a case of `statusSymbol`, an unused background argument in `StopBar` on iOS 26, and the slider's 4 pt gap. They are small, and the gap is between a label and its slider, not between two lines.

SwiftUI Pro's one finding, `NavigationLink` with a destination, stays, because Ammy's History row is built the same way.

The release went on top of the Windows branch, windows-release at 0824067, as one commit after the two test commits. A push of the Windows work alone would have released an iPhone build without this part, and What's New is the message of the newest commit that changed `ios/`.

The empty log on Windows said "Nothing yet". It says "No entries" now, as the iPhone's says "No Entries" and Android's "No entries" on its branch.

## Dec 23, 2026: log sharing's lab on the iPhone

The log sharing lab, branch log-sharing-ios-lab-2 at 3544ab0, run 51397475943, photographed the Log Sharing page and the switch Share Log with Developer on an iPhone SE (3rd generation) and an iPhone 18 Pro, iOS 27.2, in dark mode. It gave Nuzzle the address https://127.0.0.1:9, where nothing answers, so nothing left the simulators. On one fresh install, Share with Developer turned the switch on. On another, Don't Share left it off until the test turned it on. Each time the outbox had only the run's first line, because Nuzzle shares only the lines whose call gives `shared`, and none was written after the yes. The lab's main screen is b2fc647's, with the Log button that opened a sheet.

When Nuzzle left the screen, each run took a try, and three of the four logged "[logs] nothing to send" 0.4 to 1 s later. The SE's Share with Developer run didn't log a line for its try, although the test waited 8 s before it ended. `sendIfDue` ended its background task as soon as `send()` returned, and `send()` hands its line to LogFile's queue, which writes it on another thread. iOS may suspend the app as soon as the task ends. If the app is then ended before it runs again, as it is at the end of a test, a line still on the queue is lost. Since then, `sendIfDue` waits for `LogFile.waitUntilWritten()` before it ends the task. Ammy and Albums have the same change, because LogSharing.swift is the same file in the three apps.

## Dec 23, 2026: log sharing on af51acc, and three fixes to the shared file

log-sharing-ios now sits on af51acc, the look release. The lab, branch log-sharing-ios-lab-3 at a6ac98c, run 51479107785, photographed it again on the iPhone SE (3rd generation) and the iPhone 18 Pro, iOS 27.2. Each outbox had only the run's first line, without the [signing] line. All four tries logged "[logs] nothing to send", the SE's Share with Developer run's too, so the `waitUntilWritten` change above holds.

LogSharing.swift, the file Ammy and Albums share, got three fixes the same day. Ammy's tests on Linux checked each one, and a proof branch in Ammy with the code from before each fix failed the new checks:

- **The trim ends.** The session that built Nuzzle's log sharing for Android found that the trim never ended when a file came down to its run's first line and one or two lines that passed the limit together. Since 549b760, each pass cuts at least one line besides the run's first line, and a line that can't fit with the run's first line takes the file with it. Runs 51488980992 and 51488986326, proof branch log-sharing-trim-lab.
- **A no stops a try that is under way**, as on Android. The post starts in the same step that moves the outbox aside, so a no always finds it. Runs 51491918787 and 51491923493, proof branch log-sharing-stop-lab.
- **A try doesn't follow a redirect**, as on Android and Windows. The session's delegate turns redirects down, because Swift's Foundation on Linux, version 6.4.3, asks only the session's delegate about one, never a delegate given to `upload`. Runs 51494574349 and 51494578329, proof branch log-sharing-redirect-lab.

CLAUDE.md gained the exception to the rule against network calls, in the Android branch's words, and a "Log sharing" section whose first paragraph is the Android branch's. At the merge, README.md has three "Log sharing" parts to keep, from this branch, log-sharing-android and log-sharing-windows. CLAUDE.md's section has bullets from this branch and from the Android branch.

## Dec 23, 2026: the site's pictures of 2026.12.23-dev

Run 51503423664 of the Listing pictures took the five iPhone pictures again from af51acc, 2026.12.23-dev, in iOS 27.2, as the Everything session asked that day: "Nuzzle's iPhone listing pictures from main, with Linked Motors on". They show the large title and the one slider, Vibration, at 13. Since Dec 23, 2026, the site shows them in place of c8b6069's, which had no title and two sliders. Since the same day, the site's Windows picture is of af51acc, with the window level with Issun's, and its Android picture is of 3816e03 on the branch `android-uniform`, with one slider. kaydenpmd/apps' HISTORY.md, Dec 23, 2026, says how each went up.

The Windows and Android pictures show the slider at 12, and the iPhone's show 13. The Everything session left them so: "Leave Nuzzle's iPhone Vibration at 13. Nobody compares that number between platforms, and a retake costs Macs."

CLAUDE.md still named the screenshot test as the source of the site's Android picture. The site has had a picture from the Android emulator since Dec 17, 2026, with Android's own status bar and gesture bar (kaydenpmd/apps' HISTORY.md, "Dec 17, 2026: Nuzzle's Android picture from the emulator"), and CLAUDE.md says so now.

## Dec 25, 2026: the list and the log blur as they pass behind Stop

The owner asked for the blur that Apple's welcome pages have behind their wide button, which Ammy's buttons and Nuzzle's Stop copy: "GAAA GIVR MR THAT BLUR I WANT IT I'VE BEEN WAITING FOR AN EXCUSE IT LOOKS LIKE SHIT WITHOUT THE BLUR I NEED IT COPY IT". Ammy and Nuzzle both got it that evening, by the global rule that the apps match on the screen.

It's one line in `StopBarPage`, `.scrollEdgeEffectStyle(.soft, for: .bottom)`, which covers the list and the Log page. The bar lab of Dec 23, 2026 (run 51295478009), had tried the same line, and neither app asked for it then. Ammy's lab of Dec 25, 2026, compared the styles with Apple's own page, and Ammy's HISTORY.md of that day and the design library's `apple/ios-bottom-bar-widths/NOTES.md` have the measurements.

Until then the rows showed sharp around the glass Stop. The Screens workflow, run 51882451039 on the branch `soft-edge`, photographed the change on the SE and the 17e with iOS 27.2, in dark and in light, with six pretend toys. The row behind Stop is soft above it and fades out below it on each. iOS drew no strip there. The Log page's pictures have too few lines to pass behind Stop, so the blur there hasn't been seen yet.

2026.12.25-dev (56f0c4c) released it at 8:50 PM on Dec 25, 2026.

## Dec 25, 2026: the blur starts above Stop

The owner looked at Ammy's new blur on their iPhone SE: "blur doesn't start above the button like apple's examples". Most of that was a fault of Ammy's alone, which its HISTORY.md of that day tells. Over Nuzzle's glass Stop the blur was where iOS puts it by itself, with rows half blurred 14 pt above the button. On iOS's own welcome pages they are half blurred from 24 pt above it.

Both apps have the same `BlurStart.swift` now, a clear word of 1 pt behind the button, which moves the blur up to about Apple's height. Nuzzle got it so that the two match on the screen.

Run 51899565285 photographed the app with pretend toys on an iPhone SE and an iPhone 17e with iOS 27.2, in dark and light mode, 60 pictures in all. Beside the same pictures of 2026.12.25-dev, nothing higher than 114 pt above the screen's foot changed but the log's times, and a row right above Stop is softer. The app has no text field, so the keyboard never brings the blur over text being typed, as it did in Ammy that night. Claude pushed the release before these pictures were in. It was out within two minutes, and the pictures came 13 minutes after it.

2026.12.25.1-dev (3cfbbe7) released it at 11:19 PM.

## Dec 26, 2026: Stop and Turn Off side by side

The owner asked for it on the iPhone after midnight: "in nuzzle ios i want bottom button to be a split stop/turn off situation", then "so that would mean remove the inline turn toy off button", "also make stop the same style as ammy's" and "and start if it isn't". Nuzzle has no Start, because moving a slider starts the toy.

Until then Stop was alone at the foot of the screen, in red, and Turn Toy Off was a red row at the end of the list. `BarButtons` in `ContentView.swift` has both now, on the main screen and on the Log page. The log's line for a press is "[screen] Turn Off pressed". Windows and Android still have Turn toy off in the card, because the owner asked for the iPhone alone.

The first version gave Turn Off the destructive role, and iOS 27.2 drew its word white, the same as Stop's. So the lab photographed four looks: the role, no color, a red word and a red button. The owner saw three of them and picked the red word.

Run 51907551081 on the branch `stop-and-turn-off-lab` took the pictures with the pretend Edge, on an iPhone SE and an iPhone 17e with iOS 27.2, in dark and light mode. Both buttons have the same size, 145.5 x 50.5 pt each on the SE and 153 x 50.3 pt on the 17e, 8 pt apart. At the largest regular text size they are still side by side, 57.5 pt tall. At the accessibility sizes they are stacked, as wide as the old Stop. Turn Off sent `PowerOff;` and set the slider to 0, and Stop worked after it. The SE's first try ended because the simulator couldn't close the app, and its second passed.

It's the first change of Nuzzle's that was built on the owner's PC before GitHub built it (`ios-builds` in Kayden's PC).

2026.12.26-dev (ab85b6f) released it at 12:42 AM.

The site has had new iPhone pictures of it since 1:15 AM that night (run 51910960731, on the release's tag).

## Dec 26, 2026: App Analytics on the iPhone, with the owner's words and the switch in Settings

The owner settled the wording of the page that asks about log sharing for all three iPhone apps, and moved the switch to each app's page in the Settings app. Ammy's HISTORY.md of that day has the owner's words and how the page was built. Nuzzle has it on the branch `app-analytics`, which is main at c7da946 with the work of `log-sharing-ios` in one commit (0aad3b5), and `log-sharing-ios` stays as it was at 3c961cc.

- **The page** says "Help Kayden improve Nuzzle by choosing to share app activity and errors with him. What your toy was doing is never shared. You can change your decision later in Settings." It no longer says that the log has the toy's model. README.md does.
- **The switch** left the last section of Nuzzle's screen, where Version is alone now.
- **iOS's question about Bluetooth waits** (df7add8). On a new install Nuzzle made its `CBCentralManager` as it opened, so iOS's alert would have come up over the page. No simulator showed it, because a simulator has no Bluetooth to ask about. `Toy` makes the manager after the answer now. Whoever has allowed Bluetooth before gets it at once, as before.

**Seen in simulators** with Ammy and Albums, on an iPhone SE and an iPhone 18 Pro with iOS 27.2 (runs 51914681411 and 51924461146 in kaydenpmd/Ammy). The page came first. The switch was on after Share with Kayden, turning it off deleted the outbox, and turning it on started a new one. The outbox had only its first line, because Nuzzle had nothing to share yet. After Don't Share there was no outbox, and the page didn't come at the second start. Whether iOS's question about Bluetooth waits hasn't been seen yet, because that takes a real iPhone. Nothing is released.

## Dec 26, 2026: larger text, more contrast and VoiceOver on the iPhone

The owner asked for an Accessibility section on each app's page on apps.kaydenpmd.net, which may name only what an app does by Apple's own criteria. So Claude tested Ammy, Albums and Nuzzle in iOS 27.2 simulators, on branches of kaydenpmd/Ammy whose names start with `accessibility`.

- Steady, Pulse, Wave and Climb were in a segmented control, whose words were as small at the third accessibility text size as at the usual one. They're rows with a check mark at the accessibility sizes now.
- The battery and the sliders' values ignored Increase Contrast. They're `Color.secondary` now, which is also a little lighter at the usual settings.
- VoiceOver, driven by the test service that Xcode 27 has for it, read every screen and pressed Stop, Turn Off, the patterns, a slider and the Log row (run 51987190842). Linked Motors looked wrong in an earlier run. In this one it worked the same as a plain switch beside it.
- Larger Text, Dark Interface, Differentiate Without Color Alone, Sufficient Contrast, Reduced Motion and VoiceOver passed. Voice Control doesn't run in a simulator, so nobody has tested it.

The owner said yes to the release at 1:04 PM, and 2026.12.26.1-dev (3ff4da3) had it at 1:16 PM. The site's iPhone pictures are still those of ab85b6f, with the slightly darker gray.

## Dec 26, 2026: the iPhone app checked against all of Apple's guidelines

The owner asked at 12:20 PM whether Claude had been following Apple's design guidelines, and then why the rule for rechecks didn't have them. Until then Claude had compared the apps with Apple's own and opened only the pages for the part it was changing. So the 72 of Apple's 172 pages that can apply were read against Ammy, Albums and Nuzzle. The design library's `apple/hig/NOTES.md` names the pages, how the check was made and what was left. The owner saw what people would notice as a table of 14 changes and said at 1:17 PM: "yes to all 14, and add select to albums".

In Nuzzle, number 14 changed what people see. iOS shows a plain screen while an app opens, white in light mode, and Nuzzle's page has the light gray of a grouped list, so it opened with a white flash. The plain screen has that gray now, through the color set `LaunchBackground`, which refers to the system's color. In a lab the released app flashed in all three launches and the new one in none. The icon's files also say that their colors are sRGB now, with every pixel unchanged.

Number 7, Copy on the version, isn't in Nuzzle yet, because its Version row is only on the branch `app-analytics`.

The owner answered "ship it all" at 12:35 AM on Dec 27, 2026, and 2026.12.27-dev (8597d8e) had it at 12:38 AM.

## Dec 29, 2026: App Analytics on the iPhone made ready to release

The owner answered a numbered list of open items that day. "9: yes" was to "The App Analytics page goes out in Albums and in Nuzzle, as Ammy has it.", and "7: yes" to "Nuzzle's shared log leaves out the time of day." The branch `app-analytics` has both.

**The rebase.** The branch was 12 commits ahead of main and 2 behind. It starts from main at 0ce5fbe now, with 7 of the 12. Main already had two of them, the patterns as rows and a comment in `BlurStart.swift`, and the three merges went. The entries of Dec 26 name commits from before: 0aad3b5 is ce5f9d1 now, and df7add8 is 82b4a51.

**Compared with Ammy's page** (Ammy's main at fb40f6c). The files that the apps share, `LogSharing.swift` and `AppAnalyticsPage.swift` among them, were the same, byte for byte. So the layout, the buttons, when the page comes and when a log is sent are Ammy's. The page in the Settings app differs only in the app's name. Nuzzle differs from Ammy on purpose in these places:

- Its page has the sentence "What your toy was doing is never shared."
- A line is shared only where the code gives words to share. Ammy shares its lines with the private parts taken out.
- Its copy has no number, so that nobody can put its logs together into a record of when one person used a toy.
- What it sends has no time of day.

Ammy's page had one thing more, Copy on the version. It's in Nuzzle now, with Ammy's `copyMenu`: touch and hold the Version row, and Copy copies the whole version. That closes number 7 of the changes of Dec 26.

**The time of day.** What Nuzzle keeps for the receiver had the date and the clock time on each line. Now a line starts with the time since Nuzzle was opened, such as `+00:12:05.250`, and a run's first line ends in the date it started. The count comes from the clock times of the log's own lines, and it never goes below zero when the iPhone's clock is set back. Nuzzle's own log keeps its full times.

**What the receiver still has.** The receiver, `logs/worker.js` in kaydenpmd/apps, names each log by the time it came. The script that brings it to the owner's PC puts that time in the file's name too. A log's last count and the time it came give about the time Nuzzle was opened. To leave that out, the receiver would name Nuzzle's logs by their date and a random part. It would round the 30 days before it deletes a log to whole days. The script would fetch a log only after its day is over. That's proposed to the owner and isn't built. Another question for the owner is whether the first line still needs the offset from UTC, since the lines don't have clock times now.

**Checks.** `checks/sharedlog` is new. It runs the app's own `LogFile.swift`, `LogMessage.swift` and `LogSharing.swift` on Linux and reads what they keep for the receiver. Its 12 checks pass, and with the clock times put back, two of them fail. GitHub's Checks workflow runs it with the others. Ammy's `tests/log-sharing` passes with the changed `LogSharing.swift`. SwiftUI Pro and Swift Concurrency Pro found nothing to fix in the branch's Swift, and it builds in the PC's Ubuntu without a warning. No text on the iPhone's screen shows an error's own message, so the rulebook's rule of Dec 27, 2026, on errors holds.

**Seen in simulators** with iOS 27.2, in dark mode, on an iPhone SE, an iPhone 18 Pro and an 11-inch iPad Air (run 52619194044, on the branch `app-analytics-lab`, which never goes to main). On the iPhone SE the page is Ammy's, pixel for pixel, outside the text between the title and the buttons. On the iPad it fills Nuzzle's window. At the largest regular text size on the iPhone SE, the last line of the text rests on the edge of the buttons, where it's a little blurred until the page is scrolled, because Nuzzle's text is a sentence longer than Ammy's. After Share with Kayden the outbox had the run's first line with the date, and lines such as `+00:00:23.530  Found a toy`, where Nuzzle's own log had the clock times. The lab's build sends to an address that doesn't answer, so the log waited for the next try. Copy put the whole version on the pasteboard on all three.

The test then stopped in the Settings app, whose list of apps was empty in the simulators. So the switch there was last seen on Dec 26, on the same page. Nobody has seen any of this on a real iPhone. A simulator has no Bluetooth to ask about, so whether iOS's question waits for the page isn't seen yet.

**The release and the license.** That evening the Everything session read the diff and the labs' pictures and released the branch as 2026.12.29-dev. With it came GPL-3.0, which the owner chose the same day: "i want gpl-3.0 i think for everything. use kaydenpmd, and then my government name where necessary". The check before that found one gap. `checks/buttplug_cases.py` holds data from Buttplug's tests and device list, and Buttplug's BSD license asks that its notice goes with it. The notice was missing, and it's in `checks/Buttplug-LICENSE.txt` now. The Windows app's libraries are under the MIT license or Microsoft's own terms, which let an app ship them.

## Dec 30, 2026: the iPhone app has no title

On Dec 30, 2026, the owner had Ammy's name taken off its main screen. Apple's Toolbars page says "Don’t title windows with your app name", and that the title area can stay empty where a title isn't needed. Nuzzle's large title was the owner's own request of Dec 22, 2026, so Claude asked, and the answer was: "take it out. same for albums right now".

**What changed.** The list has no `.navigationTitle`, so iOS draws no bar above it. That leaves two things to do, and `UntitledPageTop.swift`, the same file as Ammy's and Albums', does both. On iOS 26 the rows would run sharp under the clock, and in an iPad's window the window's buttons would cover the first row. The App Analytics page never had a bar and had both faults, so it has the same modifier. Behind a window's buttons the rows are blurred too, on iPadOS 27 in a strip with a line under it, as in Settings. Ammy's HISTORY.md, Dec 30, 2026, has the measurements. Before iOS 26 the modifier does nothing.

**The bar with Stop stays on the stack.** It went there on Dec 22, 2026, because on the list it made the large title jump. There's no title to jump now, and on the stack Stop still stays where it is while the Log page slides in.

**Seen in simulators**, on branches of kaydenpmd/Ammy that never go to main. The main screen, the Log page and the App Analytics page were right on an iPhone SE (3rd generation) and an iPhone 17 Pro with iOS 26.5, an iPhone 18 Pro with iOS 27.2 (run 52854094743), an SE with iOS 27.2 (run 52865060586) and an iPhone 16 Pro with iOS 18.6 (run 52856251263), where the modifier does nothing. They were also right on an iPad Pro 11-inch with iPadOS 26.5 (run 52854094743) and 27.2 (run 52870111115), and in a small window there (run 52874221139).

## Dec 30, 2026: after Stop, a slider's thumb is at 0

The labs for turning sideways showed a slider's thumb that stayed at its old level after Stop, while the number said 0 and the toy had stopped. The released app, 2026.12.29-dev, does it upright too. The toy never starts by itself then. But a drag of that thumb sends the old level at once.

**Why.** Since 2026.12.23-dev `LevelSlider` keeps the place where the finger has the thumb, between steps. It let go of that place when iOS said that the drag had ended, and iOS doesn't always say so. In 46 of 129 lifts on iOS 26.5, it said that the drag had ended, then that one had begun, and then sent one last value, all within 3 ms. It never said that this second drag ended. On iOS 27.2 it said nothing at the end of about half the drags. So the app believed that a finger still had the thumb, and drew the thumb there whatever the level was. Up to 2026.12.17.2-dev the slider was SwiftUI's own stepped one, and the app gave it only the level. So the fault is in every release from 2026.12.23-dev to 2026.12.29-dev.

**What a touch of that thumb sent.** Run 52871151387 in kaydenpmd/Albums, whose branch `albums-lab` never goes to main, had the release's code with log lines on an iPhone SE with iOS 26.5. The thumb stayed in 16 of 30 tries. A tap on it, 3 tries, and a long press, 5 tries, didn't send a level, and the thumb went to 0. A drag of it, 4 tries, sent the old level at once, such as 13 of 20 three seconds after Stop.

**The fix** has two parts. The slider lets go of the thumb after that last value. The thumb then slides to its step after those lifts too. And the finger's place counts only while the level is still the one it gave, so Stop, Turn Off and a lost toy take the thumb to 0 whatever iOS says. The place is set before the level. SwiftUI draws the slider for each of the two changes, and in the first form of the fix the new level with the old place put the thumb up to half a step off the finger for a moment.

**Tested** with the app's own pretend toy in simulators. A finger lifts in one of several ways, then comes Stop, Turn Off, or a toy that disconnects and comes back. Then one finger drags at the thumb's old place, and another drags the thumb.

| iOS | iPhone | Build | Run | The thumb stayed | A drag at its old place sent a level |
|---|---|---|---|---|---|
| 18.6 | SE | 2026.12.29-dev | 52887269625 | 0 of 3 | 0 of 3 |
| 18.6 | SE | the fix | 52887269625 | 0 of 17 | 0 of 17 |
| 26.5 | SE | 2026.12.29-dev | 52880956907 | 4 of 17 | 4 of 17 |
| 26.5 | SE | the fix | 52887269614 | 0 of 17 | 0 of 17 |
| 26.5 | 17 Pro Max | the fix | 52887269614 | 0 of 16 | 0 of 16 |
| 27.2 | SE | 2026.12.29-dev | 52881401065 | 8 of 16 | 8 of 16 |
| 27.2 | SE | the fix's first form | 52881401065 | 0 of 17 | 0 of 17 |
| 27.2 | SE | the fix | 52895072368 | 0 of 15 | 0 of 15 |

The value after the end came in 16 of the fix's 33 lifts on iOS 26.5, and the thumb went to 0 after each. iOS 27.2 left the end out in 12 of the first form's 17 lifts and in 2 of the fix's 15, and the thumb went to 0 after each of those too. The last run has 15 tries, because the simulator didn't close the app after them. iOS 18.6 gave an end for every drag, so the fault is one of iOS 26 and 27.

**A normal drag is as it was.** Slow, usual and fast drags there and back, and drags of the strokes' Top and Bottom, ran in the same labs. A slow drag gave every level in order, and the toy got each one. The last value of every drag gave the final level. In its final form the fix drew the thumb at the finger's place in every frame but one, where it was 1 pt off (Top, on the Pro Max). Three of its drags on the SE with iOS 26.5 can't be read, because the app's log came late on that slow Mac.

**What stays as it was.** On iOS 27.2 the thumb rests where the finger lifted when iOS leaves the end out, up to half a step from its own step, until the next touch. The level is right. And a finger that's still on the slider when the toy goes and comes back takes the level along with its next move, on iOS 26.5 and 27.2 alike. A finger that rests there while another one presses Stop may do the same. That isn't tested.

**The other apps.** On Android the thumb follows the finger while Material's own `isDragging` is true (`SteppedSlider` in `PageKit.kt`). By Material's code, that ends whenever a drag stops or is canceled. The Windows app leaves the thumb to WinUI's own slider and has no state like this one. All of that comes from reading the code, and no lab has tried it.

## Dec 30, 2026: the iPhone app's icon in layers

Ammy's, Albums' and Nuzzle's icons are made of layers now, as Apple prefers. The owner said yes to that on Dec 29, 2026, and wanted to see each one first. They saw them beside the old ones on Dec 30, 2026, and wrote the next day: "ship new icons too". Ammy's HISTORY.md, the same date, has the reasons and the runs.

`ios/App/AppIcon.icon` is an Icon Composer document with one SVG for the shape in the corner and one for each ripple. The drawing is the same. The three pictures that were in the asset catalog are gone.

**White in Clear and Tinted.** The shape and the ripples were gray there, because iOS makes a gray of the dark icon's pink. Apple asks for a white main part in those two looks (WWDC25, session 361), and its own apps have one. So the figure is white there now, as it is in the light icon.

**iOS 17 and 18 get pictures that Xcode draws from the layers.** On an iPhone SE (3rd generation) with iOS 18.6, the dark icon has a light rim that is thicker at the corners, because Xcode draws it for the rounder icons of iOS 26 (run 52893634531). An icon set beside the layered icon doesn't change that, because Xcode uses the layered one alone.

**The Windows icon is the same file.** `make_windows_icon.py` takes the corner's shape from `app_icon.py` now, and it still writes the same bytes. The site's `nuzzle-icon.png` is the same too.

## Dec 30, 2026: Nuzzle turns sideways on an iPhone

On Dec 29, 2026, the owner said yes to "Ammy, Albums and Nuzzle turn sideways, as most of Apple's iPhone apps do", which the check of Dec 26 against Apple's guidelines had left for them. Of the 19 Apple iPhone apps in iOS 27.2's simulator, 16 turn to both sides, and none turns upside down on an iPhone with Face ID. So `ios/project.yml` gives upright and both sides. The labs ran in kaydenpmd/Albums, on its branch `albums-lab`, which never goes to main. They used the app's own pretend toys, on an iPhone SE (3rd generation) and the largest iPhone of each iOS.

**What a turn does to a toy that runs.** The rule for this work was that Stop is on the screen at all times and that a turn never sends the toy a value. The first lab had the setting alone, on iOS 27.2 (run 52822229739). It turned each phone 40 times, ten of them each for a steady level, Pulse, strokes and a stopped toy. Stop was in reach after every turn. The steady level and the stopped toy didn't get a command. Pulse and the strokes sent their own commands and nothing else. Two of 42 beats of Pulse came late while the screen turned, by 0.4 and 0.1 seconds, and the ones after them were on time.

**A finger on a slider.** The same lab pressed the Vibration slider while the phone turned. The turn moved the slider from under the finger, and the level went to wherever the finger then was, from 9 to 4 on the SE and to 5 and 6 on the Pro Max. From a side to upright it could have gone up in the same way. Trusting SwiftUI's `onEditingChanged` to leave that finger out failed twice in later labs. In the first form the level went from 9 to 0 as a finger lifted after a turn that began on a side (iOS 27.2, run 52847498351). In the second a value that came 46 ms after the lift did the same, and the next finger's whole drag was left out (iOS 26.5, run 52881200354). So `SliderTouches` gets the fingers from UIKit's touches, in a gesture recognizer on the window that never recognizes anything. After a turn, after Stop or Turn Off and after the toy has gone and come back, a finger that's still on a slider moves nothing until it lifts and touches the slider again. The direction comes from the window (`effectiveGeometry.interfaceOrientation`), because SwiftUI's size classes are the same on both sides.

**The buttons.** On an iPhone's side Stop and Turn Off are at most 326 pt wide and in the middle, as Ammy's buttons are, because iOS's own wide button is that wide there. They were 591 pt wide on an SE with the setting alone. At the accessibility text sizes the two are side by side there and span the gaps, because a stack would take 248 of an SE's 375 pt. Ammy's HISTORY.md, that date, says where Apple's button was measured.

**Where the bar starts.** With the page at its top, an SE's side has the first slider right over Stop. iOS 26 doesn't give the page a touch from the bar's top down, and the bar had iOS's own 16 pt over its buttons. So on iOS 26.5 one of six drags moved the slider there (run 52891738184). With 8 pt a drag through the thumb's middle worked, and one through its lower half didn't. With no room over the buttons all six did, and again in run 52896365604. So the bar starts at its buttons on an iPhone's side, in Ammy too. The page then ends about 20 pt over Stop, where it was 36. A drag that starts beside the buttons still doesn't scroll the page on iOS 26, for the same reason. On iOS 27.2 it does.

**iOS 17 and 18.** The bar has the page's own background there. On a side it was only as wide as the buttons, so it was a box in the middle, and the rows showed on both sides of it (iOS 18.6, run 52896988558). It spans the page now, as it does upright. The pictures of an SE and an iPhone 16 Pro Max with iOS 18.6 are right since then (runs 52901828604 and 52905192033). iOS 17 isn't tested.

**The finished build in the labs.** It ran on iOS 18.6 (runs 52901828604 and 52905192033), on iOS 26.5 (runs 52901828543 and 52915539407) and on iOS 27.2 (runs 52901915919 and 52934432061), on an iPhone SE and the largest iPhone of each. The slider's part on iOS 18.6 and 26.5 ran with earlier commits of the branch that have the same slider code (runs 52896988558, 52890958602, 52891738184 and 52896365604).

- Stop was in reach after all 240 turns, 80 on each iOS. A steady level and a stopped toy didn't get a command, except the battery question that Nuzzle asks by itself. Pulse and strokes sent only their own.
- A finger held a slider over a turn 44 times, and the level didn't change. iOS gave the app up to 59 values after the turn, and none of them reached the toy. The next touch moved the slider every time.
- A finger lifted from a slider while the toy stopped or disconnected 123 times. The thumb was at 0 after each, and a touch at its old place didn't do anything.
- The release's fix, fa5afb6, ran on an iPhone 18 Pro Max with iOS 27.2 too, which its own table lacks (run 52901915919). The thumb stayed in 0 of 17 tries, and iOS left out the end of 11 of those drags. A finger that rested on a slider while the toy was away took the level along with its next move there as well, 2 of 2 times. On this branch it doesn't.
- A page keeps its place over a turn. Every page fits on both sides, on iOS 26.5 and 27.2 at the largest text size too. On iOS 26.5 many of the tests' drags started on the buttons and didn't scroll, so those pictures never showed the rest of a page. Run 52965145783 showed it, with five other pretend toys and at the largest text size, on an SE and an iPhone 17 Pro Max. Each page scrolls to its end there, and Stop is on the screen in every picture.
- Upright, the pictures from before and after are the same to the pixel on iOS 26.5, 42 of 42. On iOS 18.6 43 of 47 are, and on an SE with iOS 27.2 7 of 10. Six of the others are the log's pages, whose entries have other times. In the last one, on iOS 27.2, the slider's thumb is 1 pt to the side. It settles at its level after every lift now, also where iOS leaves out the end of a drag.

iPhone Duo isn't tested, because the simulators on GitHub's Macs can't make one with iOS 27.2. By Apple's Tech Talk 111461 its outer display has the size classes of other iPhones, upright and on its side, and its inner display has an iPad's.

## Dec 31, 2026: the site's iPhone pictures of 2026.12.31-dev

Since 2:40 AM, the five iPhone pictures on apps.kaydenpmd.net are of 2026.12.31-dev (62bdbd9, run 52919381305), without the app's name at the top. The Windows and Android pictures stay.

## Dec 31, 2026: no broken words in the first row at the accessibility text sizes

A word of Ammy's Status row broke in two at the largest text size on an iPhone SE, so Claude looked at Nuzzle's first row, which also has a spinner. In a simulator of an iPhone SE with iOS 26.5 it said "Look-ing for a toy" and "Con-nect-ing to Love-nse Edge". The released versions do that too, since the spinner came on Dec 23, 2026.

At the accessibility text sizes the words now come first, and the symbol and the spinner share a line below them. Apple's Typography page suggests that at large sizes, a stacked layout with the text above secondary items, such as glyphs. The first try had the symbol above the words and the spinner below, which isn't Apple's order. An iPhone on its side has the room, and keeps the row as it was.

iOS's own apps do it another way. In the Settings app of iOS 26.5 at the largest text size, a row's icon stays beside its words, which break ("Gener-al", "Ac-count"), and the General page starts with its icon above the words.

A simulator can't be in these states. The lab's build takes them from a launch argument (`-labLink`, never merged). The pictures are of the four states without a toy at three text sizes, upright and on both sides (runs 53002005719 and 53008078868 of kaydenpmd/Albums). At the regular size and on the sides nothing changed.

On Jan 1, 2027, the same was seen on an iPhone SE with iOS 27.2 (run 53008078958). Every word is whole in the four states and with a pretend toy, and on the sides nothing changed beside the version before. With Bold Text on, every word is whole too, on iOS 26.5 and on iOS 27.2, at the first and at the largest accessibility size (runs 53199313546 and 53199313603). "Connecting" has the least room. It's 307 pt wide then, and the row has 311 on iOS 26.5 and 303 on iOS 27.2, where it just fits.

The owner said yes to this and to turning sideways on Jan 1, 2027: "okay. release all 4 besides the stuff that's getting replaced". The four were Nuzzle, Ammy, Issun and the site.
