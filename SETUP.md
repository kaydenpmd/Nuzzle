# Tuner: setup notes

A small remote for a Lovense toy, for iPhone and for Windows. It talks to the
toy directly over Bluetooth, so there is no Lovense account, no Lovense app
and nothing sent to anyone's server.

Written for the Edge 2 (two motors). One-motor Lovense toys such as the Hush
should work too and get a single slider.

**Status: scaffold, written 28 Nov 2026. Neither app has been built as it will
be built, and neither has been near a toy.** The Windows app's logic has been
compiled and tested; its window and its Bluetooth code have not, and nor has
anything on the iPhone side. `CLAUDE.md` says exactly what is checked and what
isn't.

`README.md` is the name only, on purpose: what the project says about itself
in public is the owner's to write. These are working notes.

## What it does

- Finds the toy by its Bluetooth name and connects on its own.
- A slider per motor, 0 to 20, with "Move both together".
- Four patterns: Steady, Pulse, Wave, Climb, with an adjustable cycle length.
- A Stop button that is always in reach. On Windows, Esc is Stop too.
- Battery level, a "Turn toy off" button, and a log of everything sent and
  received, to share (iPhone) or copy (Windows).

## Windows

Needs the .NET 9 SDK, as Issun does, and a PC with Bluetooth 4.0 or newer.

```
dotnet test windows/Tuner.sln
dotnet run --project windows/src/Tuner -- --demo
dotnet run --project windows/src/Tuner
```

The first builds everything and runs the tests. The second opens the window
against a pretend toy, with no Bluetooth involved (`--demo-toy hush` for a
one-motor one). The third is the real thing: turn the toy on and it should be
found within a few seconds.

Pushing to `main` with a change under `windows/` runs **Build the Windows
app**, which leaves one self-contained `.exe` in the run's Artifacts. It isn't
code-signed, so SmartScreen will warn the first time: **More info**, then
**Run anyway**.

Things to know:

- **No pairing.** Don't add the toy in Windows' Bluetooth settings; Tuner
  finds it by itself.
- **One thing at a time.** A toy that is connected to the Lovense app on a
  phone doesn't show up anywhere else. Close that app, or turn the phone's
  Bluetooth off, first.
- **An ordinary Bluetooth adapter.** Tuner uses Windows' own Bluetooth. A
  Lovense USB dongle isn't that, and won't work.
- The PC and its screen stay awake while the toy is running, and closing the
  window stops the toy first.

## iPhone

Same route as Ammy: no Mac needed.

1. Push to a GitHub repository, on the `main` branch.
2. The **Build unsigned IPA** workflow runs on every push that touches
   `ios/`. Open the run in the Actions tab and download the `.ipa` from its
   Artifacts.
3. Install the `.ipa` with SideStore.
4. Open the app and allow Bluetooth when asked. Turn the toy on.

## What the builds cost

All three workflows are free on a public repository. On a private one they
come out of your monthly Actions allowance, and not at the same rate: Linux
minutes (the checks) are the cheapest, Windows minutes cost more, and macOS
minutes (the iPhone build) cost the most by a wide margin. Check your plan
before making this private. Each build only runs when its own folder changed.

## Before the first install: the name

"Tuner" is a placeholder, chosen to look like nothing on a Home Screen or a
taskbar. Rename it before the first iPhone install if you want to, because iOS
treats a changed bundle ID as a different app.

iPhone, all in `ios/project.yml`:

- `name:` on the first line
- the target key under `targets:` (must match `name:`, one word)
- `CFBundleDisplayName` (what the Home Screen shows; can have spaces)
- `PRODUCT_BUNDLE_IDENTIFIER`

Windows, for what a person sees:

- the window's title, in `windows/src/Tuner/MainWindow.cs`
- the page's title, in `windows/src/Tuner/Views/MainView.xaml`
- `<Product>` in `windows/Directory.Build.props`
- the `.exe`'s own name: `<AssemblyName>` in `windows/src/Tuner/Tuner.csproj`,
  and the two places `build-windows.yml` says `Tuner` (`publish/Tuner.exe` and
  `NAME=`)

The folder names, namespaces and `TunerInfo` can stay as they are; nobody sees
them.

## Stopping it

- **Stop** sets every motor to zero straight away.
- **The toy's own button always works**, whatever the phone or PC is doing.
- If the connection is lost, the app sets its sliders back to zero so that
  reconnecting never starts the toy by itself. The toy is expected to hold its
  last level until its button is pressed; that hasn't been checked.
- On Windows, closing the window sends Stop first. If the app is ended some
  other way (Task Manager, a crash, the PC losing power), nothing is sent, and
  the toy's button is what stops it.

## How it works

Lovense toys take plain-text commands over Bluetooth LE. The app writes
`Vibrate1:12;` to one characteristic and reads replies such as `OK;` from
another.

| What | iPhone (`ios/App/`) | Windows (`windows/src/`) |
| --- | --- | --- |
| The protocol: names, services, commands, replies | `Lovense.swift` | `Tuner.Core/Lovense.cs` |
| Pattern shapes, as plain maths | `VibePattern.swift` | `Tuner.Core/VibePattern.cs` |
| What is sent to the toy, and when | `Toy.swift` | `Tuner.Core/Toy.cs` |
| Bluetooth: scan, connect, carry bytes | `Toy.swift` | `Tuner/Bluetooth/WindowsRadio.cs` |
| The screen | `ContentView.swift` | `Tuner.Core/MainViewModel.cs`, `Tuner/Views/MainView.xaml` |
| Entry point | `TunerApp.swift` | `Tuner/App.xaml.cs` |

## If it doesn't work

Open the log (the **Log** button on the iPhone, the **Log** section on
Windows) and read, share or copy what it says. The lines to look for, in
order: `Found LVS-…`, `Connected`, `Services: …`, `Using service …`,
`→ DeviceType;`, `← P:…`.

- Stuck on "Looking for a toy": the toy is off, out of range, or connected to
  something else (see "One thing at a time" above).
- "No Bluetooth on this PC": it has none that can talk to Bluetooth LE
  devices. A Bluetooth 4.0 or newer USB adapter fixes that.
- `Found` and then `No answer from … after 15 seconds`: Windows saw the toy
  and couldn't connect. Turn the toy off and on, and try again closer.

## The checks

`checks/` is what keeps the two apps doing the same thing. With Python 3.10 or
later and nothing else:

```
python -m unittest discover -s checks -t .
python checks/parity.py
```

The first runs a Python model of the toy logic against the Buttplug project's
own Lovense test cases. The second compares every table and timing in the
Swift, the C# and the model. `CLAUDE.md`, "Keeping the two apps in step", has
the rest.

## Credit

Everything known here about the Lovense protocol comes from the
[Buttplug](https://buttplug.io) project: its
[protocol notes](https://buttplug.io/stpihkal/protocols/lovense/), its device
configuration and its tests. No code is copied from it. If you want a
controller for many brands instead of one, use their Intiface Central.

The order of Windows Bluetooth calls follows
[bleak](https://github.com/hbldh/bleak)'s Windows backend, which was read for
it. No code is copied from that either.

Not affiliated with or endorsed by Lovense.
