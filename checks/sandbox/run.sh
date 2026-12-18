#!/usr/bin/env bash
# Builds and tests as much of the Windows app as can be built without Windows
# and without NuGet: a Linux machine with the .NET 10 SDK and Python.
#
#   sudo apt-get install -y dotnet-sdk-10.0      (Ubuntu 24.04)
#   bash checks/sandbox/run.sh
#
# Ubuntu builds its own .NET 10 SDK, 10.0.114 on Dec 18, 2026, which is older
# than the 10.0.405 that the repository's global.json asks for. So this folder
# has a global.json of its own, which takes any .NET 10 SDK. Nothing built
# here goes into the app.
#
# What it does, and what each part proves:
#
#   Core   builds Tuner.Core's own sources for real.
#   Tests  compiles Tuner.Core.Tests' own sources against a stand-in for xUnit
#          and runs them, the parity tests against the Python model included.
#   App    type-checks the WinUI app's own C# against stand-ins for Windows and
#          WinUI, with every XAML binding written out as C#.
#
# What it can't do is compile the XAML or run anything that touches Windows.
# On a Windows PC none of this is needed: `dotnet test windows/Tuner.sln` and
# `dotnet build windows/Tuner.sln` are the real thing.
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_NOLOGO=true DOTNET_CLI_TELEMETRY_OPTOUT=true

# Quiet unless something is wrong: only errors are printed, in full.
build() {
  dotnet build "$1" -v q --no-incremental -clp:"ErrorsOnly;NoSummary"
}

python3 xaml_bindings.py

build Tests/Tests.csproj
echo "Tuner.Core and its tests build"
dotnet Tests/bin/Debug/net10.0/Tuner.Core.Tests.dll

build App/App.csproj
echo "the app's C# and its XAML bindings type-check"

echo "sandbox checks passed"
