# Context for Claude Code

This file is the current state and the rules. Edit it to say what is true now, in as few lines as it takes. The story of how things got this way goes at the end of `HISTORY.md`, under a dated heading, as in Issun.

## What it is

Nuzzle is a personal remote for Lovense toys, written for the owner's Edge 2. It speaks their Bluetooth LE protocol directly: no Lovense app, account or SDK. That is the point of it, so **don't add the Lovense SDK, the Lovense Remote/Connect APIs, or any network call.**

Its screen builds itself from what the toy can do, as "The screen" says. That is phase 1 of the plan the owner said yes to on Dec 11, 2026, for every toy Buttplug supports, with Buttplug's own Rust library inside both apps. "Not built" has the other phases.

It is one app on two platforms, each with its own native screen:

- **iPhone** (`ios/`): SwiftUI and Core Bluetooth. Built and released the way Ammy and Albums are: XcodeGen, GitHub Actions on a macOS runner, an unsigned IPA in a GitHub Release, and Kayden's Source, the owner's AltStore and SideStore source, where it has been an alpha since Dec 11, 2026.
- **Windows** (`windows/`): C#, WinUI 3 and Windows' own Bluetooth API. Set up the way Issun is: .NET 10, Windows App SDK 2.6.5 and the same toolkit, a Core library with xUnit tests, one self-contained single-file `.exe`.

There is no shared compiled code. The shared part is the protocol, the rules for the toy's features, the patterns and what to send when, written once in Swift and once in C#, and held together by the checks in `checks/`. See "Keeping the two apps in step".

The owner named the app Nuzzle on Dec 11, 2026. It was Tuner before, and the code keeps that name: the repository's folder, the solution, the projects, the namespaces, `TunerInfo` and `TunerApp`. Nobody sees those. SETUP.md's "The name" lists every place a person sees the name.

## State on Dec 23, 2026

**Everything was first written in a Linux sandbox, where only the Python model and Tuner.Core's tests could run.** The Windows side was built on the owner's PC on Nov 29, 2026, and run there the same morning, once as the demo and twice against the owner's Edge 2. It ran against the Edge 2 again on Dec 11, 2026 (HISTORY.md). What is checked and what isn't:

| | Compiled | Run |
|---|---|---|
| `checks/model` (Python) | n/a | Yes, on the PC: 78 tests, three of them Buttplug's own Lovense cases |
| `windows/src/Tuner.Core` | Yes, by the real SDK | Yes: its 83 tests pass under `dotnet test` with the real xUnit, the 52 sessions against the model among them |
| `windows/src/Tuner` (WinUI) | Yes, with 0 errors and 0 warnings. So does the workflow's single-file `.exe` | Yes, against the Edge 2. **Both runs on Nov 29, 2026, froze** just after the toy turned off. On Dec 11, 2026, the build of 3281d67, with the screen built from the toy's features, ran for 37 minutes without a freeze, through four `POWEROFF`s and four dropped connections. The sliders, the patterns with their Cycle, Stop and Turn toy off did what they should. So did Linked motors, except after a drop, a bug fixed the same day and not yet tried on the toy ("Rules"). The window as it has been since Dec 23, 2026, hasn't run against a toy |
| `ios/` | Yes, on GitHub's macOS runner since Dec 11, 2026, with no warnings from the Swift. The PC can only parse its syntax | In iOS 27.2 simulators, by the Screens workflow on Dec 11, 2026, whose four UI tests passed. **Never on an iPhone** |
| Either app against a toy | | Windows: yes, the Edge 2 on Nov 29 and Dec 11, 2026 ("Seen on the owner's PC", below). iPhone: never |

The repository's first commit, d7d4bb9, is the scaffold exactly as it left the cloud session, so everything since is a diff against it. The repository is kaydenpmd/Nuzzle on GitHub, public since Dec 11, 2026.

## Build, test, run

```
dotnet build windows/Tuner.sln
dotnet test windows/Tuner.sln
dotnet run --project windows/src/Tuner -- --demo
```

The projects target .NET 10, since Dec 18, 2026. `global.json` asks for a .NET 10 SDK, 10.0.405 or a later 10.0 release, with no previews, as Issun's does. Every `dotnet` command outside `checks/sandbox` uses that SDK, on the PC and in CI. `checks/sandbox/global.json` takes any .NET 10 SDK, because Ubuntu's is 10.0.114. The real projects and the sandbox's stand-ins both set `LangVersion` latest, which is C# 14 with a .NET 10 SDK. x64 only.

- **`dotnet test` on the solution builds the tests and Tuner.Core and nothing else.** `dotnet build` is what builds the window. It puts the app in `windows/src/Tuner/bin/Debug/net10.0-windows10.0.22621.0/win-x64/`. `dotnet run --project` builds the project by itself, into `bin/x64/Debug/...`, as in Issun.
- `--demo` runs the window against a pretend Edge, with no Bluetooth touched. Without it the app starts looking for a real toy at once. `--demo-toy` picks another pretend toy. `hush` is a Lovense toy with one motor. `nora`, `max`, `keon` and `vibsiren` have the features Buttplug's config gives the real toys, and say what they can do, as every toy will once Buttplug's library drives it. `DemoRadio.Pretend` lists their features.
- **A session never puts a window on the owner's desktop.** That is Issun's rule, and it means a session never runs the app normally. It looks at the window with `--screenshot` instead, Issun's `Startup/Screenshot.cs` ported on Dec 6, 2026:

  ```
  windows/src/Tuner/bin/Debug/net10.0-windows10.0.22621.0/win-x64/Nuzzle.exe --screenshot shot.png --theme dark --demo-phase running
  ```

  It plays the pretend toy to the phase asked for: `searching`, `bluetooth-off`, `ready` or `running`. In `running` it moves every slider, turns every switch on and starts a pattern. `--expanded` opens the log, and `--demo-toy` picks the pretend toy, as with `--demo`. The window's content is laid out in a cloaked tool window that Windows never shows, and all of it is rendered at 1.25x to a PNG. A `.text.json` beside the PNG says where each piece of text is. It refuses a disconnected or locked session, where WinUI draws wrongly or not at all. Screenshots shown to the owner are dark. **WinUI's animated chevrons come out wrong in the render**: the arrow on an expander points up whatever its state. A probe on Dec 6, 2026, found the Log expander closed, with its icon in the state for closed, so the window itself is right. With the log open, the render also has a faint gray line under Copy log, which falls 4 px across the card's width. Nobody knows yet whether the window has it. At the window's width of 560, the picture is 701 px wide, and its last column is empty.
- The owner runs the app against the toy and says what happens, and the session reads the log.
- **The log is `%LOCALAPPDATA%\Nuzzle\nuzzle.log`.** The runs from before the rename, those of Nov 29, 2026, among them, are in `%LOCALAPPDATA%\Tuner\tuner.log`. After any run, read the log before asking the owner what happened. "Rules" says what goes in it. A window that freezes writes nothing more, and a run that ends without "[window] closing" didn't close normally. Windows' Application log then has an "Application Hang" event (1002) for Nuzzle.exe, and `C:\ProgramData\Microsoft\Windows\WER\ReportArchive` has an `AppHang_Nuzzle.exe_...` folder whose `Report.wer` names what the window's thread waited on.
- A start that fails ends the process with a message box that says where the log is (`App.FailToStart`). Left to the app's own error handler, it would leave a process with no window.
- The first run against the real toy is the owner's. "Not yet checked on a real toy" lists what it settles.
- The iPhone app has `-demo` too, for a simulator: a pretend Edge that is ready from the start and doesn't use Bluetooth. It answers DeviceType and the first Battery only. `-demo-toy` picks another pretend toy, with the Windows app's names and features. The Screens workflow, `.github/workflows/screens.yml`, builds the app and photographs it in iOS 27 simulators, an iPhone SE (3rd generation) and an iPhone 17e, in dark mode and in light, with and without `-demo`, and each other pretend toy at the top of its screen and scrolled to the end. `ios/TunerUITests/ScreenshotTests.swift` says what it photographs. It runs only when someone starts it, with `gh workflow run screens.yml`, because macOS minutes cost the most. It first ran on Dec 11, 2026 (HISTORY.md).
- The listing's pictures on apps.kaydenpmd.net come from the Listing pictures workflow, `.github/workflows/listing-pictures.yml`, Ammy's cut down to Nuzzle's demo. It installs the app as `build-ipa.yml` builds it for a release, and `pictures/ListingUITests/ListingTests.swift` photographs the pretend Edge running, its slider three fifths of the way along and Wave chosen, as `--screenshot --demo-phase running` shows it on Windows. There is one picture for each of the App Store's five iPhone screenshot classes, in dark mode at 9:41. After a release that changes what the screen shows, run it on main with `gh workflow run listing-pictures.yml`, and put the pictures on the site as kaydenpmd/apps' CLAUDE.md says, with the slug `nuzzle`.
- Since Dec 17, 2026, Nuzzle's page on the site shows the Windows and Android apps too, as the owner asked that day: "windows and android screenshots for nuzzle on my site please". Each shows the same moment as the iPhone's picture.
  - Windows: `pwsh pictures/windows/run.ps1`, from PowerShell, publishes the window as `build-windows.yml` does, with the commit's date as its version, opens it with `--demo` on the desktop of a clean Windows in Windows Sandbox, in Windows' own dark theme, and sets the controls through UI Automation, with Wave clicked by the mouse. Issun's `tools/sandbox/run.ps1` takes Issun's picture the same way. The picture is the sandbox's whole screen, 1440 x 900 view pixels, which is 2160 x 1350 at this PC's 150%. Nuzzle runs only inside the sandbox, as Issun does for its pictures, but the sandbox's own window is on the owner's desktop for the two minutes a run takes, so tell the owner before starting one. Take it again after a change to what the Windows window shows. The app's icon counts, because the title bar and the taskbar are in the picture.
  - Android: the picture of the Edge running that the Android app's screenshot test draws on the PC (`PhoneEdgeRunning` in `Pictures.kt`), 411 x 891 dp. The Android app is on the branch `claude/android-01dab3`, and the site's picture is from its f6db475. Take it again after a change to what the Android screen shows.
- Everything in `checks/` runs on the PC: the three `python` commands under "Keeping the two apps in step", `bash checks/sandbox/run.sh` (Git Bash has what it needs), and `dotnet run --project checks/stubcheck`, which needs the sandbox's build and `dotnet build`'s and compares the sandbox's stand-ins with the real Windows types. Run stubcheck after adding to `WindowsStubs.cs`.
- `python checks/parse_swift.py ios` is the only check the Swift gets on the PC, a syntax parse only. It needs tree-sitter and tree-sitter-swift, installed for the user with pip, so run it without `python -I`, which leaves the user's packages out.
- When the state changes, change the table above, and put what happened at the end of `HISTORY.md`.

## Layout

```
ios/
  project.yml                     XcodeGen spec; no .xcodeproj is committed
  App/                            Lovense.swift, Features.swift, VibePattern.swift, Toy.swift, ContentView.swift, TunerApp.swift, LogFile.swift
  App/Assets.xcassets/            the app's icon, light, dark and tinted, which scripts/make_icon.py draws
  TunerUITests/                   photographs the screen in a simulator, for screens.yml; never in the IPA
windows/
  Tuner.sln
  Directory.Build.props           <VersionSuffix>, the dev label, the one part of the version a person sets on this side
  src/Tuner.Core/                 everything that isn't a window or Bluetooth; plain .NET, nothing Windows in it
  src/Tuner/                      the WinUI window, the Bluetooth layer, --screenshot and the lock that keeps one copy open in Startup/, and the app's icon in Assets/, which scripts/make_windows_icon.py draws
  tests/Tuner.Core.Tests/         xUnit; ParityData.cs is generated, don't edit it
checks/
  model/                          the toy logic in Python: the reference both apps are held to
  tests/test_model.py             the model against Buttplug's cases and against the rules below
  sessions.py                     whole sessions as scripts; played to the model here and to the C# by SessionRunner.cs
  generate_parity.py              writes the model's answers into ParityData.cs
  parity.py                       the tables and timings in the Swift, the C# and the model are the same
  from_buttplug.py                refreshes buttplug_cases.py from a Buttplug checkout
  parse_swift.py                  syntax-only parse of the Swift
  sandbox/                        builds and tests the C# without Windows or NuGet (run.sh says how)
  stubcheck/                      on Windows: the sandbox's stand-ins compared with the real Windows and WinUI types
.github/workflows/
  build-ipa.yml                   called by publish-source.yml, or started by hand: unsigned IPA, and the app for the simulator when listing-pictures.yml asks, as artifacts
  publish-source.yml              on a push that changes the iPhone app: a GitHub prerelease, then the build in Kayden's Source
  build-windows.yml               on a push that touches windows/, global.json or the version's two scripts: test, then the single-file .exe as an artifact
  checks.yml                      on every push, on Linux: everything in checks/ and Tuner.Core's tests
  screens.yml                     started by hand: pictures of the iPhone's screen from iOS simulators
  listing-pictures.yml            started by hand: the listing's pictures, one for each iPhone screenshot class
.github/select-xcode.sh           chooses the runner's newest Xcode 27 release for the macOS workflows; Ammy's, copied
.github/day-number.sh             works out a day's release number from the release tags, for both apps' builds
.github/version.sh                works out the Windows app's version for build-windows.yml; Issun's, copied
pictures/                         the listing pictures' UI test, which drives the app as build-ipa.yml built it, and status_bar.sh, which Ammy and Albums have too
pictures/windows/                 run.ps1 and in-sandbox.ps1, the Windows app's picture for the site, taken in Windows Sandbox
scripts/make_icon.py              draws the iPhone app's three icons, run by hand; needs Pillow
scripts/make_windows_icon.py      draws the Windows app's icon with make_icon.py's functions, run by hand; needs Pillow and NumPy
global.json                       the SDK that every dotnet command here uses, outside checks/sandbox
source.config.json                the iPhone app's listing in Kayden's Source
SETUP.md                          build, install, run, rename, troubleshooting
HISTORY.md                        how everything got this way
README.md                         what the apps are, and how to install the iPhone app
```

The same thing in each place:

| iPhone | Windows | Model |
|---|---|---|
| `Lovense.swift` | `Tuner.Core/Lovense.cs` | `model/lovense.py` |
| `Features.swift` | `Tuner.Core/Features.cs` | `model/features.py` |
| `VibePattern.swift` | `Tuner.Core/VibePattern.cs` | `model/vibe_pattern.py` |
| `Toy.swift`, its logic | `Tuner.Core/Toy.cs`, `Outbox.cs` | `model/toy.py` |
| `Toy.swift`, its two Core Bluetooth extensions | `Tuner/Bluetooth/WindowsRadio.cs` | none |
| `ContentView.swift` | `Tuner.Core/MainViewModel.cs`, `ControlViewModel.cs`, `Tuner/Views/MainView.xaml` | none |
| `TunerApp.swift` | `Tuner/App.xaml.cs`, `MainWindow.cs` | none |
| `LogFile.swift` | `Tuner/Platform/LogFile.cs` | none |

On Windows the logic and the radio are separate classes so the logic can be tested: `WindowsRadio` reports `RadioEvent`s, such as found, connected, notified and ended, and `Toy.HandleEvent` takes them. `DemoRadio` reports the same events for a pretend toy. A toy that says what it can do reports `Described`, with its features, and takes each value through `IRadio.Output`. Only the demos' pretend toys do so far. `MainViewModel`, and the `ControlViewModel` of each control, are in Tuner.Core, where Issun keeps its view models beside the window, for the same reason.

## Keeping the two apps in step

**A change to the protocol, the rules for features, the patterns or what is sent when goes into the Swift, the C# and the model in the same commit.** The order that works:

1. Change `checks/model`, and its tests in `checks/tests/test_model.py`. Add or change a session in `checks/sessions.py` if behavior over time changed. `python -m unittest discover -s checks -t .`
2. `python checks/generate_parity.py` rewrites `ParityData.cs`. On Windows it writes LF line endings where git checks the file out with CRLF, so `git status` lists the file as modified even when `git diff` is empty. `git add` or `git restore` clears that.
3. Change `windows/src/Tuner.Core` until `dotnet test windows/Tuner.sln` passes again. A failing parity test names the session and the line where the C# and the model part ways.
4. Make the same change in `ios/App`. Nothing can run the Swift's logic, so this is by reading the two side by side. The files are laid out alike for it. `python checks/parse_swift.py ios` then checks the syntax of all the Swift.
5. `python checks/parity.py` compares every table and timing across the three.

If `checks/sessions.py`'s `play` changes, `SessionRunner.cs` is the same function in C# and changes with it.

A change to one platform's screen needs no counterpart, but the two say the same things: `MainViewModel`'s wording is `ContentView.swift`'s, adapted where the iPhone's makes no sense on a PC. Differences that are meant:

- **Closing the window stops the toy** (`App.OnClosing`). The iPhone app keeps a steady level going in the background; a closed Windows app can't. The close waits up to 2 seconds for the Stop to go out and holds back any other close in that time. A Stop that fails in that time is sent again.
- **Windows keeps the PC and screen awake while the toy is running** (`MainViewModel.KeepAwake`). The iPhone app only does it while a pattern runs.
- Both apps queue writes in an outbox that drops a waiting level for a newer one. Windows' radio reports failed writes and gives up a connection after five in a row. While the app closes, it puts a failed write back (`Outbox.PutBack`). Core Bluetooth says nothing of failures, so on the iPhone writes wait in the outbox only while Core Bluetooth has no room (`canSendWriteWithoutResponse`).
- A toy with no usable characteristics is given up at once on Windows; the iPhone app waits out its 15 seconds.

## The screen

Both apps build their controls from the toy's features, by the rules in `checks/model/features.py`. A feature is one part of the toy: its kind, by Buttplug's name for it, and the lowest and highest values it takes, as Buttplug's device config lists them. A Lovense toy's features come from its model (`Lovense.features`): a `vibrate` of 0 to 20 for each motor, and a `battery`.

- The status, a card on Windows and the first section on the iPhone, is the same for every toy. Turn toy off shows only for a toy that the app can turn off, which today means a Lovense toy. On Windows, a spinner is in its place while the app looks for a toy or connects to one. The owner said yes on Dec 23, 2026, to keeping the card as it is, with that spinner, so it isn't a Status row like Issun's. When Bluetooth is off, not allowed or missing, a red InfoBar at the top of the page (`Views/ProblemInfoBar.cs`) replaces the card, as Issun shows its problems.
- Each part gets one control, in the config's order, titled for what it does and numbered when the toy has two of a kind. A battery is a reading, and shows with the status.
- On the iPhone the screen is a grouped list, as Settings shows a device's controls, since Dec 17, 2026, when the owner said yes to it. Stop is a bar over the foot of the list, `safeAreaBar` from iOS 26 and `safeAreaInset` before, and the log sheet has the same bar, which the owner said yes to later that day (`stopBar` in `ContentView.swift`).
- Heat, light or spray that is only on or off gets a switch. Anything else gets a slider in the toy's own steps. A range longer than 100 gets 100 steps and shows as a percentage. Heat in degrees shows °C.
- Linked motors shows first, for two or more vibration motors. While it's on, the motors share one slider, Vibration, as the owner asked on Dec 23, 2026: "in nuzzle, collapse all sliders to one if "linked motors" is on". It is in the first motor's place, with the range of the motor with the most steps, and moving it sets each motor to the same share of its own range. Turning the switch on moves nothing in the toy, and until the slider is moved it shows the strongest motor's level. While the switch is off, each motor has its own slider.
- A rotation that turns either way gets a Reverse rotation switch.
- A stroker, `hw_position_with_duration` or `position`, gets a Stroke section with Speed, from 0 to 120 strokes a minute in steps of 5, and Top and Bottom, in percent. The pump moves it between them, one move every 30/speed seconds. A stroker's `oscillate` isn't shown.
- Patterns move the vibration motors only, and show only for a toy that has them.
- On Windows, two templates in `MainView.xaml` draw the controls, a switch as a SettingsCard with a ToggleSwitch and a slider as a card with the title, the value at its right and a Slider under them. Each new control gets a new card, and turning Linked motors replaces only the vibration motors' sliders ("Rules"). A value is in Body, 14 epx, as the number beside Settings' Volume slider is. The page has no background of its own, so it has the title bar's color, as Issun's and Settings' pages do.
- On Windows, the app's icon, `Assets/nuzzle.ico`, is the iPhone's light icon with the corner of Apple Music for Windows, a radius of 0.264 of the width with 0.6 smoothing. The 11 pictures under 72 px have wider ripples than the iPhone's, and those under 30 px have fewer, because a ripple narrower than a pixel comes out pink instead of white. It is the `.exe`'s icon, and `WindowFit.SetIcons` gives the window its big and its small one, once, in Windows' sizes for the scale the window opens at, 48 and 24 px at 150%. The title bar shows the small one, and the taskbar the big one, scaled down. The window's class has both icons too, because the taskbar reads them there when the window's thread is too busy starting to answer it (`HISTORY.md`, Dec 22, 2026). The measurements and the sources are in the design library, `cross-platform/app-icons-windows-android/NOTES.md`.

## The protocol, as verified

From the Buttplug repository (github.com/buttplugio/buttplug, commit 179b0d9 of Oct 3, 2026, read Nov 28, 2026) and buttplug.io/stpihkal/protocols/lovense:

- Names start `LVS-` or `LOVE-`.
- Services: `FFF0`, `6E400001-B5A3-F393-E0A9-E50E24DCCA9E`, or anything ending `-4BD4-BBD5-A6920E4C5653` (41 in Buttplug's config, all recognized). In every one, TX is the writable characteristic and RX the notifying one, so both apps pick them by property and never by UUID.
- Commands and replies are ASCII ending in `;`. Writes are **without response**, as Buttplug does it.
- `DeviceType;` answers `P:36:<address>;`. `P` is the Edge. Buttplug retries it five times at 500 ms and then falls back to the Bluetooth name; so do both apps.
- The Edge is a two-motor toy: `Vibrate1:N;` and `Vibrate2:N;`, N 0...20. One-motor toys take `Vibrate:N;`.
- `Battery;` answers `85;`, or `s85;` while the toy is busy. Some toys answer late or not at all.
- `PowerOff;` turns the toy off.

From the owner's Edge 2 on Nov 29, 2026, and what both apps do about it since Dec 5, 2026:

- It advertises as `LVS-Edge`. It answers `DeviceType;` with `P:243:<address>`, firmware 243. Its services are 1800, 1801, 180A, `1D14D6EE-FD63-4FA1-BFA4-8F47B42119F0`, and the Lovense one, `50300001-0023-4BD4-BBD5-A6920E4C5653`.
- It answers `Vibrate1:N;` and `Vibrate2:N;` with the command and a second semicolon (`Vibrate1:N;;`), never `OK;`. Both apps skip the empty reply between the two semicolons.
- `Vibrate1` moves its inner motor and `Vibrate2` its outer one, the owner found on Dec 11, 2026. Buttplug's device config gives neither motor a description.
- A `DeviceType;` answer's model code is one or two letters in both apps, as all 36 are that Buttplug's Lovense service UUIDs carry in their first two bytes. So the echo `Vibrate:N` that a one-motor toy would send isn't taken for a model. Whether a real one-motor toy echoes isn't known.
- It says `POWEROFF;` as it turns off, from its button or from `PowerOff;`. After its button, Windows reported the disconnect 120 to 190 ms later. After the app's own `PowerOff;`, Windows hadn't reported it 8.75 seconds later. So both apps end the connection when they read `POWEROFF`: `abandon("Turned off")` in each, which on Windows calls `IRadio.Disconnect`.
- After it had been switched off and on, its first `Battery;` answer was `s0` or `0`, three times out of three, and the next, a minute later, was real (78% and 58%). Both apps treat a first reading of 0 as not known yet and ask again 5 seconds later. On Dec 11, 2026, a first 0 came three times, and the answer 5 seconds later was real each time.
- On Dec 11, 2026, its `Battery;` answers had an `s` in front for six and a half minutes while the app ran nothing and the reading rose from 18% to 25%. So the `s` may not mean that the toy is busy.

## Seen on the owner's PC

From the logs of the three runs on Nov 29, 2026, and the run on Dec 11, 2026 (HISTORY.md has their timelines). The Edge 2:

- Connecting took 1.1 to 2.6 seconds on Nov 29, 2026, and 1.3 to 4.0 seconds on Dec 11.
- Every command sent while it was on came back, 7 to 170 ms later (median 65), with two motors changing ten times a second. No backlog built up. On Dec 11, 2026, it echoed all 1,961 levels sent, with a median of 76 ms and at most 243 ms.
- `Battery;` came back in 30 to 85 ms: `82`, or `s75` while a pattern ran.
- On Dec 11, 2026, with its battery at 14 to 31%, the connection dropped four times without a `POWEROFF`, three times with both motors at 20. Windows reported two of the drops 9 and 10 seconds after a `Battery;` that the toy never answered. The toy was advertising again within 3 seconds of each drop.

The Windows app:

- The window was 480 by 780 epx inside in these runs, which is 720 by 1170 px at 150%. Since Dec 23, 2026, it opens at 560 by 820, and its smallest size is 520 by 640, as Issun's is (`MainWindow.cs`). At 520 its cards are 472 wide, 4 under the width where the toolkit puts what is at a card's right under its title.
- The pattern picker settles. Each click reports -1 before the new index, and `MainViewModel.PatternIndex` answers the -1 by pushing the old index back first. It ended on the clicked pattern every time.
- The window froze twice on Nov 29, 2026, each time just after the toy turned off, and the owner had to close it. Disposing Windows' Bluetooth objects on the window's thread was the cause ("Rules"). On Dec 11, 2026, the window kept responding through four `POWEROFF`s, one of them from Turn toy off. Each of that run's 13 releases took 102 to 104 ms on the thread pool.
- On Dec 11, 2026, the app sent each motor 0 within 150 ms of the toy being ready, at every connection.
- The PC has Bluetooth LE through a TP-Link USB adapter. The toy isn't paired in Windows, and doesn't need to be.

## Not yet checked on a real toy

- That the toy keeps its last level when the connection drops. On Dec 11, 2026, it dropped three times with both motors at 20, and the log can't say what the toy did before the app reconnected and sent 0. SETUP.md says it may.
- Closing the window while the toy runs, with the fixes from the recheck on the evening of Dec 5, 2026 (HISTORY.md). On Dec 11, 2026, the toy was already off when the window closed.
- How long Windows takes to notice a toy that goes without saying `POWEROFF`, as one whose battery runs out would. The log's `[radio]` lines say when Windows reports each change.
- Copy log, Open log folder and Esc in the Windows app. Since Dec 11, 2026, the log writes "Esc pressed" for Esc and "Stop pressed" for a click on Stop.
- That Linked motors stays as it was through a dropped connection, with the fix of Dec 11, 2026, which gives each control a new card.
- The one slider for linked motors, since Dec 23, 2026. A test program has moved it with pretend toys in a window nobody saw.
- That opening Nuzzle again puts the open window in front. The first copy is asked each time, and a session can't look, because the window would come up on the owner's desktop.
- The Windows window rebuilt on Dec 6, 2026: Narrator's announcements and headings, the keyboard in the log box, and focus moving to the log's header when the toy goes. A program listening where Narrator does heard the status and every Bluetooth problem on Dec 23, 2026, and nobody has heard Narrator itself.
- The Windows app on .NET 10, since Dec 18, 2026. Its demo draws the same picture as on .NET 9, but no .NET 10 build has run against the Edge 2.
- Anything on the iPhone.

## Rules

- **Levels go out through the pump only**, ten times a second, changed values only. Never write from a slider: a fast drag would flood the toy. Stop calls the pump directly so it isn't a tick late.
- **Only a ready toy can be given a level, and losing the toy zeroes every slider and turns every switch off**, so a reconnect can never start the toy on its own. Stop does the same. Keep all three.
- **Stop is never disabled**, is outside the scroll area, and on Windows is also Esc.
- iPhone: the pump timer stays in `.common` run loop mode (a default-mode timer stops while a finger drags a slider), and the Swift language mode stays 5.0 (`Toy` assumes main-thread delegate callbacks).
- Windows: **everything runs on the window's thread.** `WindowsRadio` passes what Windows raises on other threads over with the dispatcher before touching anything, and `Toy` and `MainViewModel` have no locks because of it. Time is injected (`IClock`), as in Issun; tests use `ManualClock`.
- Windows: **the one exception is giving Windows' Bluetooth objects back.** `WindowsRadio.ReleaseAsync` tells the window first and then disposes them on the thread pool, after turning off `MaintainConnection`. It waits at most 5 seconds. Disposed on the window's thread, they froze the window twice on Nov 29, 2026. Windows' hang reports say AppHangXProcB1, waiting on svchost.exe. Bleak's Windows backend says closing a GATT service sometimes never returns.
- Windows: anything put on the wire or parsed uses the invariant culture.
- Windows: **each new control gets a new card** (`MainView.ShowCards`). A card binds its switch or slider both ways, so a card that had shown another control would write that control's last value into the new one, and could start a part. ItemsRepeater reuses cards, so the cards aren't in one. A control that is there before and after Linked motors is turned stays in its card, so the keyboard's focus and Narrator stay on the switch.
- Windows: **one copy runs at a time** (`Startup/SingleInstance.cs`, Issun's), because two could both send levels to the toy. A second launch signals the first copy to bring its window forward, and then ends. The demo has a lock of its own, so it can run beside the real one. The app lets go of the lock as closing starts, after the Stop, so a launch in that moment starts anew.
- Windows: **the title bar takes the theme the window's content resolved** and follows it when it changes (`WindowFit.Prepare`, as in Issun), because `TitleBarTheme.UseDefaultAppMode` follows Windows' mode and not `--theme` (HISTORY.md, Dec 22, 2026).
- Windows: **everything the app does goes in the log file**, in every build and in the demo. Each run starts with a header (version, commit, time zone, options). After it come every line of the toy's log, what the window showed, what was asked of it and which buttons were pressed (`[window]`), what the app did (`[app]`), and every error with where it was thrown (`[error]`). **A new thing the app does gets a line.** Anything in the app can call `App.Log`. How it is put together:
  - `Platform/LogFile.cs` writes on a thread of its own, so the window's thread never waits for the disk. It opens the file for appending only, so two copies of the app can share it, and it moves the file to `nuzzle.log.old` past 5 MB. A line that can't be written is lost, and the next line that reaches the file comes after a `[log]` line that says how many were lost and why, as in Issun's `LogFileWriter`.
  - `Tuner.Core` has no code for the file. `App` writes each of the toy's lines to the file as `ToyLog.Added` reports it. The file keeps the order things happened in. Its lines have the date and the milliseconds, and the log on the screen has the time to the second, as Issun's has.
  - `WindowsRadio` hands every exception it catches to a callback, which `App` points at `Log.Error`, because its events have only the exception's message. Its `note` lines (`[radio]`) say when Windows reports each change to a connection, and when each release started and finished. A release that runs out of time is an `[error]` that says which step it was on.
  - Stop, Esc, Turn toy off, Copy log and Open log folder go through `MainView`'s own code, which **acts on the press first and writes the line after**. Keep that order, so that nothing stands between Stop and the stop.
- iPhone: **everything the app does goes in `nuzzle.log`** too (`LogFile.swift`, since Dec 6, 2026). The file is in the app's Documents folder, and the Files app shows it under On My iPhone. Each run starts with a header (version, commit, time zone, iOS version, options). After it come every line of the toy's log, what the screen showed and which buttons were pressed (`[screen]`, with the Windows app's names and values), and what the app did (`[app]`). It writes on a queue of its own and synchronizes the file at most once a second. Buttons are acted on first and logged after, as on Windows. **A new thing the app does gets a line** here too.
- Interface text is plain and names nothing explicit. Both apps' wording was checked against the rulebook on Dec 5, 2026 ("Interface text", below). Neither screen has had a look audit of its own. Since Dec 6, 2026, the Windows window has Issun's layout, with the fixes from Issun's look audit of Nov 27, 2026 (`MainView.xaml` says which). On Dec 23, 2026, it was compared with Issun's window part by part (HISTORY.md), and a change to a part that both have goes into both.
- **A push to main that changes the iPhone app releases it** to Kayden's Source (`publish-source.yml`), as in Ammy and Albums. That is a change under `ios/`, apart from `ios/TunerUITests/`, or to `build-ipa.yml`, `.github/select-xcode.sh` or `publish-source.yml`. The newest commit in the push that changed `ios/` gives the release's What's New, so write that commit's message as release notes for someone using the iPhone app, as Albums' are. A change that isn't ready for the owner's phone stays out of the push. Since Dec 17, 2026, the version is the date of the commit built, with the dev label, such as 2026.12.17-dev, and there's no build number, as the owner asked ("Versions are dates" in the global CLAUDE.md). `build-ipa.yml` makes it. The label is the one part a person sets, as the `-dev` of `MARKETING_VERSION: "0.0.0-dev"` in `ios/project.yml`. A day's later releases add their number after the date, such as 2026.12.17.1-dev, which `.github/day-number.sh` works out from the `ios-v` release tags, so AltStore and SideStore offer each release. The commit's short SHA ties a build to its commit, in the release's tag, the `.ipa`'s name and the log's first line. The listing, `source.config.json`, goes live with the next release. Starting Publish to Kayden's Source by hand puts it live sooner, with a new build of the same app.
- **AppDrop.** Since Dec 17, 2026, Nuzzle's page on the site has Install with AppDrop, as the owner asked that day: "also put albums and nuzzle on appdrop and put the appdrop link with the other buttons at the top of each app's page". The link is https://appdrop.app/d/k45x2fc777. Since Dec 17, 2026, when the owner said yes to it, each release puts its build there, from the last step of `publish-source.yml`, which reads the link from the site's `public/site.json` and the link's key from the `APPDROP_MANAGE_KEY` secret. The owner's PC also keeps the key, in `~/.appdrop/drops.json`, and the link belongs to no AppDrop account. Claude read version 0.12.0 of the command before running it, so read a newer one before using it. The step runs the command outside the checkout, because in a git repository the command labels the build with the branch, and AppDrop's page shows the label after the app's name, as "Nuzzle (main)". From the PC too, run it outside a git repository.
- `README.md` says what the apps are and how to install the iPhone app, as Albums' README does. `SETUP.md` is the guide, rewritten on Dec 5, 2026, by the writing rules. Since Dec 5, 2026, both are Claude's to write ("Public-facing text" in the global CLAUDE.md), and so are the listing and the release notes. When the state changes, `SETUP.md`'s status paragraph changes with the table above.

## Interface text

Microsoft's rules apply to the Windows app and Apple's to the iPhone app (the design library's rulebook, `cross-platform/interface-text/NOTES.md`). Since Dec 5, 2026, new or changed strings go out without the owner checking the wording (global CLAUDE.md). A recheck's changes to existing text are the exception, and wait for the owner's yes. The owner said yes to the recheck's changes, the choices below, on Dec 6, 2026. Choices made here:

- A start that fails says "Nuzzle couldn't start.", then the error's own message, then "The details are in" and the log's path, in Windows' message box under the app's name. It is Issun's wording for the same thing.
- The log says "Turned off" when the toy says it is turning off, a status line in the form of "Disconnected" and "Searching", in both apps.
- The log's lines are a record for finding faults, and the parity checks keep their words the same in the model, the C# and the Swift. So they follow the writing rules alone, as a command-line tool's messages do, and not either platform's rules: straight apostrophes on the iPhone too. The words around the log, such as its empty state, are interface text.
- The log's empty state is "Nothing yet", with no period, because it isn't a sentence.
- On Windows, Copy log's result shows beside the buttons for 3 seconds: "Copied" or "Couldn't copy. Try again." Microsoft doesn't give a rule for a success message, so these are Issun's words.
- On Windows, the Log row has no description, its buttons are "Copy log" and "Open log folder", and the About card has the app's icon, its name and the version, all as in Issun. Narrator reads the value of the Cycle slider as a bare number. The help text on the slider starts "Each cycle takes this many seconds." and goes on with the caption's sentence.
- On Windows, the three Bluetooth problems are "Bluetooth is off. Turn it on in Quick Settings or Settings.", "Bluetooth isn't allowed for this app. Check Privacy & security in Settings." and "This app needs a Bluetooth 4.0 or newer adapter, and this PC doesn't have one." The first two start with the words that both phone apps have. The third is its own, because a PC can be given an adapter.
- The switch that gives the vibration motors one slider is "Linked motors" on Windows and "Linked Motors" on the iPhone. Microsoft asks for one or two words for a toggle's label, preferably nouns.
- Each control is titled for what its part does: "Vibration", "Rotation", "Oscillation", "Air pump", "Heat", "Light" or "Spray", numbered when a toy has two of a kind, and "Reverse rotation" for a rotation that turns either way. The iPhone writes them title-style, "Air Pump" and "Reverse Rotation". Buttplug's own descriptions of a toy's parts aren't used, because a third of the features have one, they don't agree with each other, and some are explicit.
- The Stroke section's sliders are "Speed", "Top" and "Bottom". A value shows as "12", "45%" or "70 per minute", and a temperature as "40 °C" on Windows and "40° C" on the iPhone. Microsoft writes a percentage with no space and doesn't cover Celsius, so Windows keeps its rule of a space before a unit. Apple writes a temperature as "104° F".
- On Windows, Narrator reads Speed's help text, "Strokes per minute.", and a temperature's, "Degrees Celsius." On the iPhone, VoiceOver reads a temperature with its unit in full, "40 degrees Celsius", and the Stroke box's footnote is "Strokes run while this screen is showing.", as the Pattern box's is for patterns.
- On the iPhone, switch rows and buttons are title-style ("Linked Motors", "Turn Toy Off"), as the rows in Apple's Settings are, because Apple gives no rule for a settings row's label. Status titles and details are sentence-style.
- The Bluetooth purpose string says "The app", as Apple's own example does, so a rename doesn't touch it.
- On the iPhone, denied Bluetooth has an "Open Settings" button, which opens the app's own page in Settings, because Apple says to give a button rather than directions. The log sheet closes with Apple's close button on iOS 26 and later, and with "Done" before that, because the sheet saves nothing.
- On the iPhone, VoiceOver reads each slider once, as its title and value. A level's value is the number shown. VoiceOver reads the value of the Cycle slider with the unit in full: "1 second", "2.5 seconds".
- Left as it is, with the reason. On Windows, the denied-Bluetooth message sends people to Privacy & security without naming a switch, because nobody has checked which switch Windows means.

## Working with the owner

The same as in Issun and Ammy, whose `CLAUDE.md` files say it at more length.

Limited coding experience: comfortable running commands and reading output, not writing code. Concise, concrete instructions; when the owner has to run something, **one command at a time**.

The owner wants Claude to do the work: run the commands, commit, verify with a real check. **Confirm first** anything outside this folder or hard to undo.

**The repository is kaydenpmd/Nuzzle on GitHub**, public since Dec 11, 2026, with the notes in, as the owner chose that day. Committing and pushing are Claude's to do, and a push can release the iPhone app ("Rules"). Making the repository private, renaming it or deleting it is the owner's call. The commits here have the PC's usual git name and email, the ones on the owner's public repositories.

**Verify, don't assert.** Read the build output, the test run, the log. **The owner's run against the real toy is the instrument** for anything Bluetooth: nothing else can tell whether it works.

## Not built

- On Windows, a tray icon, self-install and a release step. Issun has all three to copy from. A Windows release would need tags of its own, apart from the iPhone app's, which start `ios-`.
- Every toy Buttplug supports, in phases 2 to 4 of the plan of Dec 11, 2026, with Buttplug's own Rust library inside both apps. HISTORY.md's entry on phase 1 has the plan. Each phase lands by itself and is tried on the Edge 2.
  - Phase 2: Rust on the PC, and a small Rust library of Tuner's own around Buttplug's, built with Buttplug's Bluetooth LE part only. A check in `checks/` fails if a network library gets in. The Windows app drives Lovense toys through it, and Buttplug's log lines go into the app's log. The old Lovense and Bluetooth code stays until a run on the toy passes. It's built, but only on the owner's PC, on the branch `phase-2-buttplug-library` (db2521d), whose six commits are the main checkout's local `main` too. It waits for the owner's run on the Edge 2 through Buttplug's library, with Linked motors through a dropped connection and Esc. The branch needs a rebase onto origin/main, because the move to .NET 10, the app's icon and the changes of Dec 23, 2026, came after it. Main has three of its commits already (HISTORY.md, Dec 23, 2026). Of the other three, 5aad644 changes `ios/App/Toy.swift`, and a push of it releases an iPhone build.
  - Phase 3: every Bluetooth toy in Buttplug's config on Windows, and its serial ones. The old Lovense code goes. Buttplug's license, and those of the Rust libraries it brings, go under About and into SETUP.md. As Buttplug's license asks, its name stays out of the app's name, any tagline and any store text. A pressure reading gets a card of its own.
  - Phase 4: the iPhone, whose app has compiled and run in simulators since Dec 11, 2026, but not yet on an iPhone. GitHub's macOS runner builds the library for iOS.
  - Buttplug's API has no power-off and no raw writes, so Turn toy off goes with the Lovense code, unless Buttplug gains a way or the library reaches into Buttplug's internals. Buttplug doesn't act on the Edge 2's `POWEROFF`. It also reads the toy's first battery answer after power-on as 0%. The app goes on treating a first 0 as unknown.
- Remembering the last toy and reconnecting without a scan (`retrievePeripherals` on the iPhone; on Windows, a toy that Windows itself is still connected to doesn't advertise and so is never found).
- Patterns that keep running after the phone locks. The toy has built-in ones (`Preset:N;`, 0 stops) that run without the app.
- Using the phone as the remote for a toy the PC is connected to. It would need a way in from the phone, which the no-network rule is there to stop short of; the owner's call, not a default.
- Stopping the toy when Windows signs out, shuts down, restarts or sleeps. Only a close of the window sends the Stop, so at those times the app ends without one. Issun's `OnSessionEnding`, and how its tray window handles WM_ENDSESSION, are the model (the WinUI review of Dec 5, 2026).

## Checked against

The global CLAUDE.md's "Rechecks against new rules" lists the rules. Each line gives the rule's version, the date the project was checked against it, and what was left, with the reason. HISTORY.md's entries "5 Dec 2026, evening", "Dec 11, 2026: the recheck for American dates and spelling", "Dec 17, 2026: dates for versions, Xcode 27, the listing's pictures and AppDrop", "Dec 18, 2026: Nuzzle moves to .NET 10" and "Dec 23, 2026: the Windows window level with Issun's, and one slider for linked motors" say what each check found. The checks of Dec 23, 2026, cover the Windows app alone. The iPhone app's part and the Android app's are recorded on their own branches, and whoever brings the second one to main puts the lines together.

- Writing rules for everything Claude writes, Nov 26, 2026: checked Dec 5, 2026, in CLAUDE.md, SETUP.md, the code comments and the log lines. HISTORY.md's entries and the commit messages stay as written.
- One line per paragraph, Nov 18, 2026: checked Dec 5, 2026.
- American dates, Dec 7, 2026: checked Dec 11, 2026, in CLAUDE.md and SETUP.md, with Kayden's PC's `convert_dates.py`. HISTORY.md's entries and the commit messages keep their dates, and so does the quoted HISTORY.md heading above. Neither app's interface text has a date. The dates in code comments have all been American since Dec 23, 2026. Left: the date of Buttplug's commit, which `from_buttplug.py` builds.
- American spelling, Dec 11, 2026: checked Dec 11, 2026. CLAUDE.md's four British spellings and SETUP.md's one are American now. Neither app's interface text nor the log lines had any, and the code comments have had none since Dec 23, 2026. Left: the test name `test_every_service_in_buttplugs_config_is_recognised`, which keeps its spelling, as names do.
- The `commit-msg` hook with vale-ai-tells, Nov 26, 2026: checked Dec 5, 2026. The hook is in `.git/hooks`.
- Public-facing text is Claude's to write, Dec 23, 2026: checked Dec 5, 2026. SETUP.md was rewritten, and README.md was the name only until Dec 11, 2026. Checked again on Dec 23, 2026, for the Windows app alone, against that day's line on other apps' wording. SETUP.md's parts on the Windows app don't copy another app's text.
- Interface text, and the rulebook it points to, Dec 23, 2026: checked Dec 5, 2026, in both apps, and the owner said yes to the changes on Dec 6, 2026. Checked again on Dec 7, 2026, against "Ways to install", the rule the rulebook gained that day. It applies here only to SETUP.md, which names AltStore too. Checked again on Dec 17, 2026, against the rulebook of Dec 16, 2026. Its rule for the owner's text brought to another platform asks for that platform's capitals and punctuation, and the iPhone app's text already has Apple's, as in "Linked Motors" and "Turn Toy Off". Its section on Google's rules is for Nuzzle's Android app, which is on another session's branch, `claude/android-01dab3`, and not on main. Checked again on Dec 18, 2026, against the rulebook of that day. Its new sections, GNOME's and KDE's rules, are for Linux apps, and Nuzzle has none. The Microsoft and Google pages that had changed were fetched again that day, and no rule for Windows or Android changed with them. Checked again on Dec 23, 2026, for the Windows app alone, against that day's rulebook, which limits what is copied from other apps, the platform maker's included. The window's longer texts are its own. "Copy log" and "Open log folder" are Issun's words, and two of the three Bluetooth problems start with the phone apps' words. Left: one line on Windows, which waits for a check of which switch Windows means ("Interface text").
- Code gets a check too, Nov 26, 2026: checked Dec 5, 2026. `/simplify` ran over the recheck's fixes. On Dec 23, 2026, its four angles went over that day's Windows changes and the shared slider.
- The review skills, Dec 17, 2026: checked Dec 5, 2026, with SwiftUI Pro and Swift Concurrency Pro over `ios/App` and Microsoft's WinUI review over `windows/src`. What they found on screen was built on Dec 6, 2026, after the owner's yes. Checked again on Dec 17, 2026. SwiftUI Pro and Swift Concurrency Pro went over that day's Swift, the log file's first line and the listing pictures' test. SwiftUI Pro's one finding, the test's timestamp made with `String(format:)` and `Date()`, is fixed here and in Ammy's and Albums' copies of the test. The rule's change that day adds Microsoft's WinUI analyzer to each app project. `windows/src/Tuner/Tuner.csproj` has had Microsoft.Windows.SDK.BuildTools.WinUIAnalyzer 0.8.0 since Dec 23, 2026, and a full build with it gives no warnings. That day the WinUI review went over the Windows changes, and SwiftUI Pro and Swift Concurrency Pro over the shared slider's Swift, and nothing they found is left to fix. Left: stopping the toy at sign-out, shutdown and sleep, under "Not built".
- A project's CLAUDE.md is the present; HISTORY.md is the past, Nov 15, 2026: checked Dec 5, 2026.
- Log everything during development, Nov 15, 2026: checked Dec 5, 2026. Since Dec 6, 2026, the iPhone app writes a log file too, which the Files app shows.
- Keep every project level, on the screen too, Dec 23, 2026: checked Dec 5, 2026, against Issun. Checked again on Dec 23, 2026, for the Windows app alone, part by part against Issun's window and the design library's `templates/app-parts/NOTES.md`. HISTORY.md's entry of that day says what changed, what stays different and why, and what it found for Issun. Of the fixes that the first check left for Issun, five are in its build 222 of Dec 12, 2026: Copy's clipboard options, MonoBlock's named font size, the comment on `LogTail.TrimSlack`, Issun's `<Product>` line, and its `build.yml` reading `<AssemblyName>`. Issun's new log writer, a copy of `Platform/LogFile.cs`, counts the lines it couldn't write, and `Platform/LogFile.cs` took the count back the same day. Since Issun's build 225 of Dec 12, 2026, its section headers are headings at level 2, as Nuzzle's are, and neither window has a page title. The icons on the window's class, which `WindowFit.SetIcons` here has set since Dec 22, 2026, are in Issun's 056baa0, on its branch `titlebar-theme`, which isn't released yet. The review of the release workflow on Dec 11, 2026, left fixes for Albums' and Ammy's copies of `publish-source.yml`, which wait for a session in each, because a change there releases a build. The download address comes from the Release's own output, the app's name in the source's commit comes from the build, and the publish job has no `if:` of its own. Albums' also needs version 3 of the release action and version 7 of checkout, which Ammy has.
- Follow existing design standards, with its rules for other apps, pictures and app icons, Dec 23, 2026: partly checked. The reviews of Dec 5, 2026, compared the Windows window with Issun's audited layout and WinUI's own controls, and the owner said yes to the fixes, built on Dec 6, 2026. Checked again on Dec 17, 2026, against the paragraph of Dec 16, 2026, on a platform's framework as a language. The Windows window is built from WinUI's settings cards, as Issun's is. The iPhone screen has been a grouped list since Dec 17, 2026, as Settings puts a device's controls, after the owner's yes. It was cards in a scroll view. Checked again on Dec 23, 2026, for the Windows app alone. Each part of the window that changed that day is as in Issun, whose files say where it was measured, or, for the one slider, what the owner asked for. Left: a look audit of each screen against the platform's own apps and about five more released ones. `--screenshot` makes that possible on Windows, and the Screens workflow on the iPhone. The Windows window has no page title since Dec 12, 2026, when the owner chose to take it out of Nuzzle and Issun, because Windows' own pages don't repeat the title bar's words (design library, `audits/issun-2026-11-27/NOTES.md`, "Mistakes found", Dec 12, 2026). The iPhone app's icon was drawn by Apple's icon guidance in the design library, `apple/ios-app-icons/NOTES.md`. The Windows app's icon, since Dec 22, 2026, has the corner of Apple's own icons on Windows, measured in `cross-platform/app-icons-windows-android/NOTES.md`.
- Flags instead of values, Dec 7, 2026: checked Dec 5, 2026, against its version of Sept 24, 2026. The log's font size is `CaptionTextBlockFontSize`, and since Dec 6, 2026, Stop is WinUI's accent button, with no colors of its own. Checked again on Dec 11, 2026, against the change of Dec 7, 2026, which is about colors on a web page and doesn't apply, because Nuzzle has none. Left: the spacing numbers in both screens wait for the look audits. The Windows window's are Issun's, with Issun's sources.
- Artifacts look like iOS pages, Nov 26, 2026: doesn't apply. Nuzzle has no artifacts.
- App screenshots stay current, Dec 17, 2026: checked Dec 17, 2026. Nuzzle's page on the site had no pictures until that day's, and its iPhone pictures are of c8b6069, whose screen, the grouped list, is its release 2026.12.17.1-dev's, and the README and the listing in AltStore and SideStore show none. "Build, test, run" says how to take them again. Checked again on Dec 17, 2026, against that day's second change, under which an app's page shows each platform the app runs on. Nuzzle's page shows the iPhone app, which is for iPhone alone, the Windows app, which hasn't been released, and the Android app, which is being built on the branch `claude/android-01dab3`. On Dec 22, 2026, the Windows app got its icon, and its picture was taken again that day. On Dec 23, 2026, its window changed again. Left: the site still has the Windows picture from before the icon, and a new one has to be taken once the window of Dec 23, 2026, is on main. The iPhone's pictures have to be taken again once the one slider is released. The Android picture has no status bar or navigation bar, because Android's renderer draws neither.
- Versions are dates, Dec 17, 2026: checked Dec 17, 2026. The iPhone app's version is the date of the commit it's built from with the dev label, such as 2026.12.17-dev, and it has no build number. A day's later releases add their number after the date, such as 2026.12.17.1-dev, and the short commit ties a build to its commit in the tag, the IPA's name and `nuzzle.log`'s first line. The Windows app's version has been made the same way since Dec 23, 2026, by `.github/version.sh`, with the label in `windows/Directory.Build.props`.
