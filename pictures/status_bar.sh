#!/bin/bash
# Sets a simulator's status bar to Apple's 9:41, with full bars and a full battery. Usage: status_bar.sh UDID
#
# Only the time is set. An iPad's status bar also shows the date, which comes from the runner's clock (demo_clock.sh). With an ISO date in --time, iOS 27.2 showed Jan 9, 2007, a Tuesday, as "Sun Jan 9" (Ammy's run 49960701794), and iOS 26.5 kept the real date (Ammy's run 49961954961). simctl in Xcode 26.6 and 27.3 takes only the form with milliseconds, such as 2028-01-09T09:41:00.000Z (Ammy's run 49995595086).
#
# Ammy's and Albums' pictures/status_bar.sh are the same script. A fix to one goes to all three.
set -u
if xcrun simctl status_bar "$1" override --time "9:41" --dataNetwork wifi --wifiMode active --wifiBars 3 --cellularMode active --cellularBars 4 --operatorName "" --batteryState discharging --batteryLevel 100; then
  echo "status bar time: 9:41"
else
  echo "the status bar wasn't set"
fi
