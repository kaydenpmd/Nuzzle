# History

How Tuner got the way it is: what was tried, read, measured or decided, with
dates. `CLAUDE.md` holds what is true now and the rules; the story goes here,
newest at the end.

## 28 Nov 2026, early morning: the iPhone scaffold

Written in one sitting in a Linux sandbox, before the owner's Edge 2 had
arrived, from the Buttplug project's protocol notes and its source
(`crates/buttplug_server/src/device/protocol_impl/lovense/` and
`device-config/protocols/lovense.yml`).

- `project.yml` and `build-ipa.yml` were written from Ammy's.
- No Swift compiler could be had there, so the Swift got a syntax-only parse
  (tree-sitter), and its logic was checked by porting it to Python line for
  line and running that against Buttplug's own Lovense test cases.
- The owner said they might publish it beside their music apps, so the prose
  moved out of `README.md` into `SETUP.md`: public text is theirs to write.

## 28 Nov 2026, late evening: the Windows app, and one project for both

The owner asked for a Windows port, the first time one of their projects is
the same app on two platforms.

- **Python first, then not.** A Python port (bleak for Bluetooth, tkinter for
  the window) was started because it could be run and tested in the sandbox and
  used the same evening with nothing to build. The owner, told of that choice:
  "gimme winui, will yell at claude code to make it when you have it scaffolded
  or whatever". So the Windows app is C# and WinUI 3, set up as Issun is, and
  the Python port's logic stayed on as `checks/model`.
- **No shared core.** Asked whether it is normal for two platforms to share a
  code base under native screens: it is, usually with the core in Rust, C++ or
  Kotlin. For a few hundred lines the bindings and build steps would outweigh
  the code, so it is the same design twice with one set of expected values.
  Worth looking at again if Tuner grows to more toys.
- **The layout** became `ios/`, `windows/` and `checks/`. `build-ipa.yml`
  gained a `paths` filter and a working directory; nothing else in it changed.
- **What the sandbox could do after all.** Ubuntu's archive has the .NET 10
  SDK, though NuGet could not be reached. That was enough to build
  `Tuner.Core` for real (held to C# 13) and to run its tests against a
  stand-in for the dozen xUnit calls they use. It caught one real error: a
  tuple element named `Rest`, which C# reserves. The WinUI project can't be
  built without Windows, so its C# is type-checked against stand-ins for the
  Windows types, written from memory, and each XAML binding is written out as
  a line of C# and checked the same way. `checks/sandbox/run.sh` does all of it.
- **Parity as Issun does it.** Issun freezes relay.py's answers into its C#
  tests; Tuner freezes the model's. `checks/sessions.py` holds 28 sessions as
  scripts, and the C# plays the same scripts and must produce the same
  transcripts. All 28 matched on the first run.
- **Things found** while the logic was written down a third time and tested:
  - A level set while no toy was ready stuck, and would have started the toy
    when one connected. A slider being dragged at the moment a connection
    drops could do it. Now only a ready toy can be given a level, in all three
    places; the one-line guard in `Toy.swift` is part of this.
  - Timers whose times are sums of tenths of a second landed a tick late now
    and then, because a binary fraction only comes close to a tenth. A timer
    due within a nanosecond is now due (`Toy.Slack`).
  - `floor(x + 0.5)` is not rounding: it gets the number just under a half
    wrong. The model now rounds halves away from zero the long way, which is
    what Swift's `rounded()` and C#'s `MidpointRounding.AwayFromZero` do.
  - A battery reading in digits that aren't 0 to 9 was accepted by Python and
    by nothing else. All three now take ASCII digits only.
- **bleak's Windows backend** (3.1.0, `backends/winrt/scanner.py` and
  `client.py`) was read for the order of calls `WindowsRadio` makes: check the
  adapter and its radio, watch for advertisements, get the device from its
  address, hold a `GattSession` with `MaintainConnection`, ask for services
  uncached, write the client configuration descriptor, write with
  `WriteWithoutResponse`.

## 29 Nov 2026, 3 a.m.: handed to Claude Code

The owner: "just get it ready to hand off to claude code". The project left
the cloud session as a zip for `C:\Users\links\Repos\Tuner`, with C#, XAML
and project files given Windows line endings to match the `.gitattributes`
taken from Issun. That session was linked to the PC by then but was not
allowed into the Repos folder, and the only shell it had there was a Linux
one, so nothing was built or run on the PC. `CLAUDE.md`, "Start here", is
where the next session picks up.
