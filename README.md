# Nuzzle

Nuzzle is a remote for Lovense toys, with an app for the iPhone and one for Windows. It connects to the toy over Bluetooth and sets how strongly each motor vibrates, with a slider or a pattern. It needs no Lovense app or account.

The iPhone app is an alpha. It has run in the iOS Simulator but hasn't been tried with a toy yet. The Windows app has run with a Lovense Edge 2.

The iPhone app needs iOS 17 or later. To install it with AltStore or SideStore, open [Nuzzle's page](https://apps.kaydenpmd.net/nuzzle) on the iPhone, tap Add to AltStore or Add to SideStore, and install Nuzzle from Kayden's Source. For any other way to sideload, each build is in [Releases](https://github.com/kaydenpmd/Nuzzle/releases) as an unsigned `.ipa`.

[SETUP.md](SETUP.md) says how to build both apps and run the Windows one.

## App Analytics

The iPhone app asks once, on a screen of its own, whether it can share app activity and errors with Kayden, its developer, who uses them to find and fix problems. What it sends says when Nuzzle connected and disconnected, your toy's model, and what went wrong, with the date, the versions of Nuzzle and of iOS, the model of your iPhone, and the offset from UTC. It counts time from when you opened Nuzzle and leaves out the time of day. It never says what your toy was doing. To change your answer, use **Share App Analytics** on Nuzzle's page in the Settings app.

## License

Copyright (C) 2026 kaydenpmd. Nuzzle is licensed under [GPL-3.0](LICENSE).
