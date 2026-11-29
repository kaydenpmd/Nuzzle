# Context for Claude Code

This file holds the current state and the rules. Edit it to say what is true
now, in as few lines as it takes. The story of how things got this way goes at
the end of `HISTORY.md`, under a dated heading, as in Issun.

## What it is

Tuner is a personal remote for a Lovense toy, written for the owner's Edge 2.
It speaks the toy's Bluetooth LE protocol directly: no Lovense app, account or
SDK. That is the point of it, so **don't add the Lovense SDK, the Lovense
Remote/Connect APIs, or any network call.**

It is one app on two platforms, each with its own native screen:

- **iPhone** (`ios/`): SwiftUI and Core Bluetooth. Built the way Ammy is:
  XcodeGen, GitHub Actions on a macOS runner, unsigned IPA, SideStore.
- **Windows** (`windows/`): C#, WinUI 3 and Windows' own Bluetooth API. Set up
  the way Issun is: the same .NET 9 SDK, Windows App SDK 2.6.5 and toolkit, a
  Core library with xUnit tests, one self-contained single-file `.exe`.

There is no shared compiled code. The shared part is a few hundred lines
(protocol, patterns, what to send when), written once in Swift and once in C#,
and held together by the checks in `checks/`. See "Keeping the two apps in
step".

## State on 29 Nov 2026, as handed to Claude Code

**Everything was written in a Linux sandbox with no Swift compiler, no
Windows, no NuGet and no toy.** What that left checked and unchecked:

| | Compiled | Run |
|---|---|---|
| `checks/model` (Python) | n/a | Yes: 54 tests, three of them Buttplug's own Lovense cases |
| `windows/src/Tuner.Core` | Yes, in the sandbox (below) | Yes: its 51 tests pass there |
| `windows/src/Tuner` (WinUI) | **Never.** Its C# type-checks against stand-ins; its XAML has never met a compiler | **Never** |
| `ios/` | **Never.** Syntax-only parse | **Never** |
| Either app against a toy | | **Never** |

"In the sandbox" means `checks/sandbox/run.sh`: the .NET 10 SDK from Ubuntu's
archive, held to C# 13, building Tuner.Core's own sources and running its own
test sources against a stand-in for xUnit. It is not `dotnet test` with the
real .NET 9 SDK and the real xUnit, which has never been run.

### Start here, on the owner's PC

This folder is the scaffold exactly as it left the cloud session that wrote
it, on 29 Nov 2026, as a zip meant for `C:\Users\links\Repos\Tuner`. It has
no git history and is on GitHub nowhere.

1. `git init`, and commit everything exactly as it arrived before changing any
   of it, so that the first session's work is a diff against the scaffold.
2. `dotnet test windows/Tuner.sln`. Tuner.Core and its tests are expected to
   build and pass as they are; if they don't, say so before fixing anything,
   because it means the sandbox's stand-ins hid something. The `Tuner` project
   is the one that has never been compiled: expect errors there, in the XAML
   first. **Fix what is reported and don't restructure.** Where a real Windows
   or WinUI API turns out to differ from what the code assumed, correct
   `checks/sandbox/App/WindowsStubs.cs` too, so the sandbox goes on checking
   against the truth.
3. `dotnet run --project windows/src/Tuner -- --demo` runs the window against a
   pretend Edge, with no Bluetooth touched (`--demo-toy hush` for a one-motor
   toy). Issun's rule that a session never puts a window on the owner's desktop
   applies here too, and Tuner has no `--screenshot` yet: Issun's
   `Startup/Screenshot.cs` is the model, and building it comes before any work
   on how the window looks. Until then the owner runs it and says what they see.
4. The first run against the real toy is the owner's. The Log section's Copy
   button gives what to read afterwards; "Not yet checked on a real toy" lists
   what it settles.
5. When the state changes, change the table above, and put what happened at
   the end of `HISTORY.md`.

## Layout

```
ios/
  project.yml                     XcodeGen spec; no .xcodeproj is committed
  App/                            Lovense.swift, VibePattern.swift, Toy.swift, ContentView.swift, TunerApp.swift
windows/
  Tuner.sln
  Directory.Build.props           <VersionPrefix>, the only version a human sets on this side
  src/Tuner.Core/                 everything that isn't a window or Bluetooth; plain .NET, nothing Windows in it
  src/Tuner/                      the WinUI window and the Bluetooth layer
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
.github/workflows/
  build-ipa.yml                   on a push that touches ios/: unsigned IPA as an artifact
  build-windows.yml               on a push that touches windows/: test, then the single-file .exe as an artifact
  checks.yml                      on every push, on Linux: everything in checks/ and Tuner.Core's tests
SETUP.md                          build, install, run, rename, troubleshooting
HISTORY.md                        how everything got this way
README.md                         the name only; its prose is the owner's to write
```

The same thing in each place:

| iPhone | Windows | Model |
|---|---|---|
| `Lovense.swift` | `Tuner.Core/Lovense.cs` | `model/lovense.py` |
| `VibePattern.swift` | `Tuner.Core/VibePattern.cs` | `model/vibe_pattern.py` |
| `Toy.swift`, its logic | `Tuner.Core/Toy.cs`, `Outbox.cs` | `model/toy.py` |
| `Toy.swift`, its two Core Bluetooth extensions | `Tuner/Bluetooth/WindowsRadio.cs` | none |
| `ContentView.swift` | `Tuner.Core/MainViewModel.cs`, `Tuner/Views/MainView.xaml` | none |
| `TunerApp.swift` | `Tuner/App.xaml.cs`, `MainWindow.cs` | none |

On Windows the logic and the radio are separate classes so the logic can be
tested: `WindowsRadio` reports `RadioEvent`s (found, connected, notified,
ended...) and `Toy.HandleEvent` takes them. `DemoRadio` reports the same events
for a pretend toy. `MainViewModel` is in Tuner.Core, where Issun keeps its view
models beside the window, for the same reason.

## Keeping the two apps in step

**A change to the protocol, the patterns or what is sent when goes into the
Swift, the C# and the model in the same commit.** The order that works:

1. Change `checks/model`, and its tests in `checks/tests/test_model.py`. Add or
   change a session in `checks/sessions.py` if behaviour over time changed.
   `python -m unittest discover -s checks -t .`
2. `python checks/generate_parity.py` rewrites `ParityData.cs`.
3. Change `windows/src/Tuner.Core` until `dotnet test windows/Tuner.sln` passes
   again. A failing parity test names the session and the line where the C# and
   the model part ways.
4. Make the same change in `ios/App`. Nothing can run the Swift's logic, so
   this is by reading the two side by side; the files are laid out alike for it.
5. `python checks/parity.py` compares every table and timing across the three.

If `checks/sessions.py`'s `play` changes, `SessionRunner.cs` is the same
function in C# and changes with it.

A change to one platform's screen needs no counterpart, but the two say the
same things: `MainViewModel`'s wording is `ContentView.swift`'s, adapted where
the iPhone's makes no sense on a PC. Differences that are meant:

- **Closing the window stops the toy** (`App.OnClosing`). The iPhone app keeps
  a steady level going in the background; a closed Windows app can't.
- **Windows keeps the PC and screen awake while the toy is running**
  (`MainViewModel.KeepAwake`). The iPhone app only does it while a pattern runs.
- Windows' radio queues writes and drops a waiting level for a newer one
  (`Outbox`), reports failed writes, and gives up a connection after five in a
  row. Core Bluetooth has its own queue and says nothing of failures.
- A toy with no usable characteristics is given up at once on Windows; the
  iPhone app waits out its 15 seconds.

## The protocol, as verified

From the Buttplug repository (github.com/buttplugio/buttplug, commit 179b0d9
of 3 Oct 2026, read 28 Nov 2026) and buttplug.io/stpihkal/protocols/lovense:

- Names start `LVS-` or `LOVE-`.
- Services: `FFF0`, `6E400001-B5A3-F393-E0A9-E50E24DCCA9E`, or anything
  ending `-4BD4-BBD5-A6920E4C5653` (41 in Buttplug's config, all recognised).
  In every one, TX is the writable characteristic and RX the notifying one, so
  both apps pick them by property and never by UUID.
- Commands and replies are ASCII ending in `;`. Writes are **without
  response**, as Buttplug does it.
- `DeviceType;` answers `P:36:<address>;`. `P` is the Edge. Buttplug retries
  it five times at 500 ms and then falls back to the Bluetooth name; so do
  both apps.
- The Edge is a two-motor toy: `Vibrate1:N;` and `Vibrate2:N;`, N 0...20.
  One-motor toys take `Vibrate:N;`.
- `Battery;` answers `85;`, or `s85;` while the toy is busy. Some toys answer
  late or not at all.
- `PowerOff;` turns the toy off.

## Not yet checked on a real toy

- Which of `Vibrate1` / `Vibrate2` is the inside motor and which the outside
  one. The sliders say "Motor 1" and "Motor 2" until someone finds out
  (`motorNames` in `ContentView.swift`, `FirstMotorTitle` and
  `SecondMotorTitle` in `MainViewModel.cs`).
- That the toy holds its last level when the connection drops. SETUP.md
  says "expected".
- The Edge 2's exact service UUID and its advertised name. The log prints
  both on the first connection; write them here.
- Whether the Edge 2 answers `Battery;` promptly.
- On Windows: whether the PC the owner uses has Bluetooth LE at all, how long
  Windows takes to notice a toy that was switched off, and whether writes come
  back fast enough for two motors at ten a second (the `Outbox` is there in
  case they don't).
- On Windows: that the pattern picker settles. A `RadioButtons` reports -1
  until its items exist, and `MainViewModel.PatternIndex` answers that by
  telling it to read the value again; in a real window that has never been
  seen to work.

## Rules

- **Levels go out through the pump only**, ten times a second, changed values
  only. Never write from a slider: a fast drag would flood the toy. Stop calls
  the pump directly so it isn't a tick late.
- **Only a ready toy can be given a level, and losing the toy zeroes the
  sliders**, so a reconnect can never start the toy on its own. Keep both.
- **Stop is never disabled**, sits outside the scroll area, and on Windows is
  also Esc.
- iPhone: the pump timer stays in `.common` run loop mode (a default-mode
  timer stops while a finger drags a slider), and the Swift language mode stays
  5.0 (`Toy` assumes main-thread delegate callbacks).
- Windows: **everything runs on the window's thread.** `WindowsRadio` passes
  what Windows raises on other threads over with the dispatcher before
  touching anything, and `Toy` and `MainViewModel` have no locks because of
  it. Time is injected (`IClock`), as in Issun; tests use `ManualClock`.
- Windows: anything put on the wire or parsed uses the invariant culture.
- Interface text is plain and names nothing explicit; the app's name is
  deliberately bland. **None of the Windows wording has been through the
  owner**, and the window has had no look audit: it borrows Issun's styles
  without Issun's measurements.
- `README.md` stays the name only. Public text is the owner's to write.

## Working with the owner

The same as in Issun and Ammy, whose `CLAUDE.md` files say it at more length.

Limited coding experience: comfortable running commands and reading output,
not writing code. Concise, concrete instructions; when the owner has to run
something, **one command at a time**.

The owner wants Claude to do the work: run the commands, commit, verify with a
real check. **Confirm first** anything outside this folder or hard to undo.

**There is no GitHub repository yet.** Committing here is Claude's to do.
Creating a repository, choosing its name and whether it is public, and the
first push are the owner's to decide: "Tuner" is a placeholder, and this is
not an app to publish under their name by accident.

**Verify, don't assert.** Read the build output, the test run, the log. **The
owner's run against the real toy is the instrument** for anything Bluetooth:
nothing else can tell whether it works.

## Not built

- `--screenshot`, as above.
- A tray icon, single-instance lock, self-install, an icon of any kind, a
  release step in either workflow. Issun has all of these to copy from.
- Remembering the last toy and reconnecting without a scan
  (`retrievePeripherals` on the iPhone; on Windows, a toy that Windows itself
  is still connected to doesn't advertise and so is never found).
- Patterns that survive the phone locking. The toy has built-in ones
  (`Preset:N;`, 0 stops) that run without the app.
- Using the phone as the remote for a toy the PC is connected to. It would
  need a way in from the phone, which the no-network rule is there to stop
  short of; the owner's call, not a default.
