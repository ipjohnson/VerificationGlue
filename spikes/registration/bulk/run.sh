#!/bin/zsh
# usage: run.sh variant shape
python3 /tmp/gensize-hold/spike/make.py $1 $2
rm -rf obj/Release bin/Release
dotnet build -c Release -p:EmitCompilerGeneratedFiles=true 2>&1 | grep -E " error " | head -3
times=()
for i in 1 2 3 4 5 6 7; do
  touch Bulk00.cs
  t=$(dotnet build -c Release --no-restore -p:EmitCompilerGeneratedFiles=true -clp:PerformanceSummary 2>&1 | grep -E "^\s+[0-9]+ ms\s+Csc\s" | awk '{print $1}')
  times+=$t
done
gen=$(cat $(find obj/Release -path '*TestGenerator*' -name 'GenSize.Bulk*.cs') /dev/null | wc -l | tr -d ' ')
hook=$(if [ $1 = meta ]; then awk '/^file static class Registration/{f=1} f' Bulk*.cs | wc -l | tr -d ' '; else echo 0; fi)
echo "$1/$2 dll=$(stat -f %z bin/Release/net10.0/GenSize.dll) csc_ms=${times[*]} generated_lines=$gen hook_lines=$hook"
