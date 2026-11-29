"""The toy logic, in Python, so it can be run where neither app can be built.

Neither the iPhone app (Swift) nor the Windows app (C#) has a compiler in the
place most of this was written. This model is the same logic in a third
language that runs anywhere: the protocol, the patterns, and what is sent to
the toy when. It is checked against the Buttplug project's own Lovense test
cases (checks/tests), and checks/generate_parity.py writes its answers into
the C# tests as literals, so `dotnet test` says where the C# differs from it.

It is a check, not a product. When the logic changes, change it here, in
ios/App and in windows/src/Tuner.Core together. CLAUDE.md, "Keeping the two
apps in step".
"""
