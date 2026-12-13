#!/bin/sh
# Builds GimxCockpit.exe with Mono's C# compiler (Linux/macOS). The result runs on Windows.
set -e
cd "$(dirname "$0")"
mkdir -p build
REFS="-r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Xml.dll -r:System.Xml.Linq.dll -r:System.Core.dll"
RES="-resource:assets/gt7-cars.tsv,GimxCockpit.gt7-cars.tsv -resource:assets/wheel_ps.png,GimxCockpit.wheel_ps.png -resource:assets/wheel_plain.png,GimxCockpit.wheel_plain.png"
mcs -langversion:5 -target:winexe -platform:x64 -optimize+ -sdk:4.5 -win32icon:icon/GimxCockpit.ico $RES $REFS \
    -out:build/GimxCockpit.exe $(find src -name '*.cs')
echo "Built build/GimxCockpit.exe"
# tests (run with mono): core profile logic and the GIMX runner
mcs -langversion:5 -out:build/CoreTests.exe $REFS -resource:assets/gt7-cars.tsv,GimxCockpit.gt7-cars.tsv tests/CoreTests.cs $(find src/Core -name '*.cs')
mcs -langversion:5 -out:build/RunnerTests.exe $REFS tests/RunnerTests.cs $(find src/Core -name '*.cs')
echo "Tests: mono build/CoreTests.exe; mono build/RunnerTests.exe"
