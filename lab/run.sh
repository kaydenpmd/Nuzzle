#!/bin/bash
# LAB (app-analytics-lab, Dec 29, 2026): never merged. Usage: run.sh TAG "DEVICE NAME PATTERN" RUNTIME
# A test that fails still leaves its pictures, so nothing here stops the run.
set -uo pipefail
TAG=$1; PATTERN=$2; RUNTIME=$3
OUT="$PWD/out/$TAG"; mkdir -p "$OUT"
TYPE=$(xcrun simctl list devicetypes -j | PATTERN="$PATTERN" python3 -c '
import json, os, re, sys
ts = [t for t in json.load(sys.stdin)["devicetypes"] if re.fullmatch(os.environ["PATTERN"], t["name"])]
ts.sort(key=lambda t: [int(n) for n in re.findall(r"\d+", t["name"])], reverse=True)
print(ts[0]["identifier"])')
UDID=$(xcrun simctl create "Analytics $TAG" "$TYPE" "$RUNTIME")
xcrun simctl boot "$UDID"; xcrun simctl bootstatus "$UDID" -b > /dev/null
{ echo "device type: $TYPE"; echo "runtime: $RUNTIME"; xcodebuild -version; for A in Ammy Nuzzle; do echo "$A"; plutil -p "apps/$A.app/Info.plist" | grep -E "GitCommit|CFBundleShortVersionString"; done; } | tee "$OUT/device.txt"
xcrun simctl ui "$UDID" appearance dark
bash pictures/status_bar.sh "$UDID"

id_of() { echo "com.local.$(echo "$1" | tr '[:upper:]' '[:lower:]')"; }
fresh() {
  xcrun simctl terminate "$UDID" "$(id_of "$1")" 2>/dev/null
  xcrun simctl uninstall "$UDID" "$(id_of "$1")" 2>/dev/null
  xcrun simctl privacy "$UDID" reset all "$(id_of "$1")" 2>/dev/null
  xcrun simctl install "$UDID" "apps/$1.app"
}
# run_test APP TEST SUFFIX [SCROLL]
run_test() {
  fresh "$1"
  local LOG="$OUT/xcodebuild-$1-$2$3.log"
  TEST_RUNNER_LAB_OUT="$OUT" TEST_RUNNER_LAB_APP="$1" TEST_RUNNER_LAB_SUFFIX="$3" TEST_RUNNER_LAB_SCROLL="${4:-0}" xcodebuild test-without-building \
    -project lab/AnalyticsLab.xcodeproj -scheme Host -destination "id=$UDID" -derivedDataPath lab/dd \
    -parallel-testing-enabled NO -only-testing:"AnalyticsUITests/AnalyticsTests/$2" CODE_SIGNING_ALLOWED=NO > "$LOG" 2>&1 || echo "$1 $2$3: xcodebuild exited $?"
  grep -E "Test Case.*(passed|failed)|error:" "$LOG" | tail -5
}
# What the app kept: its log, its outbox and its settings.
save() {
  local TO="$OUT/kept-$1-$2"; mkdir -p "$TO"
  local DATA; DATA=$(xcrun simctl get_app_container "$UDID" "$(id_of "$1")" data 2>/dev/null)
  find "$DATA/Documents" "$DATA/Library/Application Support" -maxdepth 2 \( -name '*.log' -o -name 'log-*.txt' \) -exec cp {} "$TO/" \; 2>/dev/null
  plutil -p "$DATA/Library/Preferences/$(id_of "$1").plist" > "$TO/defaults.txt" 2>&1
  for F in "$TO"/*.log "$TO"/log-*.txt; do echo "--- $1 $2 $(basename "$F")"; tail -30 "$F"; done
}

if [ "$TAG" = ipad ]; then
  run_test Nuzzle testPage -dark
else
  run_test Nuzzle testShare -dark; save Nuzzle share
fi
run_test Nuzzle testVersion -dark; save Nuzzle version
{ echo "the pasteboard after Copy:"; xcrun simctl pbpaste "$UDID"; echo; } | tee "$OUT/pasteboard.txt"
run_test Ammy testPage -dark
if [ "$TAG" = se ]; then
  xcrun simctl ui "$UDID" content_size extra-extra-extra-large
  run_test Nuzzle testPage -dark-xxxl 1
  xcrun simctl ui "$UDID" content_size accessibility-large
  run_test Nuzzle testPage -dark-ax2 1
  xcrun simctl ui "$UDID" content_size large
fi
xcrun simctl shutdown "$UDID"
ls "$OUT" | wc -l
