#!/bin/bash
# Builds main.swift with the iPhone app's own LogFile.swift, LogMessage.swift and LogSharing.swift, and runs it with a folder of its own. It needs Swift, and runs on Linux.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
app="$here/../../ios/App"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

swift --version
# The app's language mode, as in ios/project.yml.
swiftc -swift-version 5 -o "$work/tests" "$here/main.swift" "$app/LogFile.swift" "$app/LogMessage.swift" "$app/LogSharing.swift"
LOG_TEST_DIR="$work/app" "$work/tests"
