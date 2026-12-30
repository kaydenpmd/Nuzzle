# Nuzzle setup

Nuzzle is a small remote for Lovense toys, with an iPhone app and a Windows app. Each app finds the toy over Bluetooth and sends it commands directly, in place of the Lovense app. Nothing leaves the phone or the PC, except the App Analytics that you can choose to share on the iPhone ([README.md](README.md)).

It has been tried with the Edge 2, which has two motors. With Linked motors off, Vibration 1 is its inner motor, and Vibration 2 its outer one. Other Lovense toys may work too, with a slider for each vibration motor.

**Status on Dec 11, 2026.** The Windows app builds, and it has run against an Edge 2 three times. The runs on Nov 29, 2026, both froze the window just after the toy turned off. The run on Dec 11, 2026, with the screen built from the toy's features, didn't freeze. It showed one bug, fixed the same day but not yet tried on the toy. Linked motors could turn itself off after the connection dropped. The window changed on Dec 23, 2026, and hasn't run against the toy since. The iPhone app is an alpha in Kayden's Source. GitHub builds it, and it has run in iOS simulators, but not yet on an iPhone or with a toy. `CLAUDE.md` says what is checked and what isn't.

## Features

- It finds the toy by its Bluetooth name and connects by itself.
- The screen builds itself from what the toy can do. A Lovense toy gets a slider from 0 to 20 for its motor. A toy with two motors also gets a switch, Linked motors. While it's on, one slider moves both motors. While it's off, each motor has its own. The demo's pretend toys show the controls that other toys would get, such as rotation, an air pump, oscillation, heat and strokes.
- Four patterns, Steady, Pulse, Wave and Climb, each with a cycle length you can change.
- A Stop button stays in reach. On Windows, Esc presses Stop too.
- The screen shows the battery level. To turn the toy off, the iPhone has Turn Off beside Stop, and Windows has "Turn toy off". A log keeps everything sent to the toy and everything it said back, to share on the iPhone or copy on Windows.

## Windows

Building the Windows app needs the .NET 10 SDK, version 10.0.405 or a later 10.0 release, which `global.json` asks for. The .NET 11 SDK won't build it. Running the app needs a PC with Bluetooth 4.0 or newer.

```
dotnet build windows/Tuner.sln
dotnet test windows/Tuner.sln
dotnet run --project windows/src/Tuner -- --demo
dotnet run --project windows/src/Tuner
```

The first command builds everything. The second builds Tuner.Core and its tests and runs the tests, but doesn't build the window. The third opens the window against a pretend toy and doesn't use Bluetooth. Add `--demo-toy hush` for a toy with one motor, or `nora`, `max`, `keon` or `vibsiren` in place of `hush` for toys with other controls. The fourth looks for a real toy. Turn the toy on, and the app finds it within a few seconds.

`--theme light` or `--theme dark` overrides Windows' own mode. `--screenshot shot.png` draws the window with the pretend toy into a picture and never shows it on screen. `CLAUDE.md` lists its other options.

A push to `main` that changes anything under `windows/`, or `global.json`, runs the **Build the Windows app** workflow, which leaves one self-contained `.exe` in the run's Artifacts. The `.exe` isn't code-signed, so SmartScreen warns the first time it runs. Select **More info**, then **Run anyway**.

The Windows app writes everything it does to `%LOCALAPPDATA%\Nuzzle\nuzzle.log`, in every build and in the demo.

Things to know:

- Don't pair the toy in Windows' Bluetooth settings. Nuzzle finds it by itself.
- A toy that the Lovense app on a phone is connected to doesn't appear anywhere else. Close that app, or turn off the phone's Bluetooth, first.
- Nuzzle uses Windows' own Bluetooth, so it needs an ordinary Bluetooth adapter. A Lovense USB dongle isn't one, and Nuzzle can't use it.
- The PC and its screen stay awake while the toy is running, and closing the window stops the toy first.
- Only one Nuzzle runs at a time. Opening it again brings its window forward.

## iPhone

The iPhone app is an alpha in Kayden's Source, the owner's AltStore and SideStore source. It needs iOS 17 or later.

1. On the iPhone, open [Nuzzle's page](https://apps.kaydenpmd.net/nuzzle), tap **Add to AltStore** or **Add to SideStore**, and install Nuzzle from Kayden's Source. For any other way to sideload an app, each build's `.ipa` is in the repository's Releases.
2. Open the app and allow Bluetooth when it asks. Turn the toy on.

The app builds the way Ammy and Albums do, with no Mac. A push to `main` that changes anything under `ios/`, apart from the UI tests, runs the **Publish to Kayden's Source** workflow. It builds the `.ipa` with the **Build unsigned IPA** workflow, publishes it as a GitHub prerelease and adds it to the source, which then offers it as an update. The version is the date of the commit it was built from, such as 2026.12.17-dev, so the source offers a day's first build as an update and not the ones after it. The message of the newest commit that changed `ios/` is the release's What's New. To build the app without releasing it, start **Build unsigned IPA** from the Actions tab, and download the `.ipa` from the run's Artifacts.

The iPhone app writes everything it does to `nuzzle.log`, which the Files app shows under **On My iPhone**, in the app's folder.

The **Screens** workflow builds the app and photographs its screen in iOS simulators, an iPhone SE and an iPhone 17e, in dark mode and in light. A simulator has no Bluetooth, so most of its pictures are of pretend toys, which the app shows when it's opened with `-demo`. `-demo-toy` picks the same ones as on Windows. The workflow runs only when someone starts it from the Actions tab or with `gh workflow run screens.yml`, and the pictures are in the run's Artifacts.

The **Listing pictures** workflow takes the pictures on [Nuzzle's page](https://apps.kaydenpmd.net/nuzzle): the pretend Edge running, in dark mode, in one simulator for each of the App Store's iPhone screenshot sizes. It also runs only when someone starts it, with `gh workflow run listing-pictures.yml`, and each size's picture is in the run's Artifacts.

## Build costs

All six workflows are free on a public repository. On a private one they come out of the monthly Actions allowance, at different rates. Linux minutes, which the checks and the step that adds a build to the source use, cost the least. Windows minutes cost more, and macOS minutes, which the iPhone build and the two workflows that take pictures use, cost the most. Check the plan before making the repository private. The Windows build runs only when `windows/` or `global.json` changed, the iPhone build only when the iPhone app changed, and the workflows that take pictures only when someone starts them.

## The name

The app has been called Nuzzle since Dec 11, 2026. Its code still uses Tuner, the name it had before, for the folders, the solution, the projects, the namespaces and `TunerInfo`, because nobody sees them.

The bundle ID, `com.local.nuzzle`, has to stay the same once the app is installed anywhere, because iOS treats a changed bundle ID as a different app. The name under the icon can change in any later version.

Because the code keeps Tuner, `git grep -i nuzzle` finds every place the name is written, these notes included.

The iPhone app's name is in these places:

- `name:` on the first line of `ios/project.yml`
- the target key under `targets:`, which must match `name:` and be one word
- the UI tests' `target:` under `dependencies:`, and their `TEST_TARGET_NAME`, which both match the target key
- `CFBundleDisplayName`, which the Home Screen shows and which can have spaces
- `PRODUCT_BUNDLE_IDENTIFIER`
- the log's file name and first line, in `ios/App/LogFile.swift`
- `LogSharing.app` in the same file, for the App Analytics page and the first line of what's shared
- the gray line under Share App Analytics, in `ios/App/Settings.bundle/Root.plist`

Outside this repository, the iPhone app's name is in these places:

- the repository's own name, kaydenpmd/Nuzzle
- the icon's file in kaydenpmd/apps, `public/nuzzle-icon.png`, which `iconURL` in `source.config.json` names
- the title of the deploy key on kaydenpmd/apps, "Nuzzle CI: publish to source.json"

The listing in Kayden's Source takes the name from `source.config.json` at each release. The page's address, `/app/nuzzle`, comes from the bundle ID, so it stays the same when the name changes.

The Windows app's name, where a person sees it:

- the window's title, in `windows/src/Tuner/MainWindow.cs`
- the About card, in `windows/src/Tuner/Views/MainView.xaml`
- the title and first line of the message that appears when the app can't start, in `windows/src/Tuner/App.xaml.cs`
- the `.exe`'s own name, which is `<AssemblyName>` in `windows/src/Tuner/Tuner.csproj`. The `.exe`'s Company, Product and Description fields and the name `build-windows.yml` gives its artifact come from it.
- the log's folder and file, in `windows/src/Tuner/Platform/LogFile.cs`
- the first line of the log file, in `windows/src/Tuner/App.xaml.cs`
- the first line of the toy's log, in `windows/src/Tuner.Core/TunerInfo.cs`

## Stopping it

- **Stop** sets every slider to zero and turns every switch off, at once.
- **The toy's own button always works**, whatever the phone or the PC is doing.
- When the toy turns off, from its button or from the app, the app ends the connection and goes back to looking for a toy.
- If the connection drops, the app sets its sliders back to zero and turns its switches off. A reconnect then never starts the toy by itself. The toy may keep its last level until its button is pressed. Nobody has checked that yet.
- On Windows, closing the window stops the toy first. If the app ends some other way, such as from Task Manager, after an error or in a power cut, it doesn't send anything, and the toy's button is what stops the toy.

## How it works

Lovense toys take plain-text commands over Bluetooth LE. The app writes a command such as `Vibrate1:12;` to one characteristic, and reads the toy's replies, such as `85;` for the battery, from another.

| What | iPhone (`ios/App/`) | Windows (`windows/src/`) |
| --- | --- | --- |
| The protocol: names, services, commands, replies | `Lovense.swift` | `Tuner.Core/Lovense.cs` |
| Pattern shapes, as plain math | `VibePattern.swift` | `Tuner.Core/VibePattern.cs` |
| What the toy can do, and the control each part gets | `Features.swift` | `Tuner.Core/Features.cs` |
| What is sent to the toy, and when | `Toy.swift` | `Tuner.Core/Toy.cs` |
| Bluetooth: scan, connect, carry bytes | `Toy.swift` | `Tuner/Bluetooth/WindowsRadio.cs` |
| The screen | `ContentView.swift` | `Tuner.Core/MainViewModel.cs`, `Tuner.Core/ControlViewModel.cs`, `Tuner/Views/MainView.xaml` |
| Entry point | `TunerApp.swift` | `Tuner/App.xaml.cs` |

## If it doesn't work

Open the log and read, share or copy what it says. On the iPhone it's on the page that the **Log** row opens, and the file `nuzzle.log` in the Files app has the same lines and more. On Windows it's the **Log** section of the window, and the file `%LOCALAPPDATA%\Nuzzle\nuzzle.log`, which **Open log folder** there shows in File Explorer, has the same lines and more. The lines to look for, in order: `Found LVS-…`, `Connected`, `Services: …`, `Using service …`, `→ DeviceType;`, `← P:…`.

- **Stuck on "Looking for a toy".** The toy is off, out of range, or connected to something else, such as the Lovense app on a phone.
- **"This app needs a Bluetooth 4.0 or newer adapter, and this PC doesn't have one."** A USB adapter for Bluetooth 4.0 or newer fixes that.
- **`Found`, and then `No answer from … after 15 seconds`.** Windows saw the toy and couldn't connect to it. Turn the toy off and on, and try again closer to the PC.

## The checks

`checks/` keeps the two apps doing the same thing. These two commands need Python 3.10 or later and nothing else:

```
python -m unittest discover -s checks -t .
python checks/parity.py
```

The first runs a Python model of the toy logic against the Buttplug project's own Lovense test cases and against the rules in `CLAUDE.md`. The second compares every table and timing in the Swift, the C# and the model. "Keeping the two apps in step" in `CLAUDE.md` has the rest.

`bash checks/sharedlog/run.sh` needs Swift and runs on Linux. It checks what the iPhone app keeps for App Analytics, with the app's own files.

## Credit

Everything known here about the Lovense protocol comes from the [Buttplug](https://buttplug.io) project: its [protocol notes](https://buttplug.io/stpihkal/protocols/lovense/), its device configuration and its tests. Claude wrote Nuzzle's code from these sources without copying any of Buttplug's code. The test data in `checks/buttplug_cases.py` comes from Buttplug's tests and device list, under [Buttplug's license](checks/Buttplug-LICENSE.txt). For a controller that works with many brands, use Buttplug's Intiface Central.

The order of the Windows Bluetooth calls follows the Windows backend of [bleak](https://github.com/hbldh/bleak), which Claude read for it without copying its code.

Nuzzle isn't affiliated with or endorsed by Lovense.
