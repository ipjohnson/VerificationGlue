#!/bin/zsh
# usage: measure.sh attr rows params
python3 - "$1" "$2" "$3" <<'PY'
import sys
attr, rows, params = sys.argv[1], sys.argv[2], sys.argv[3]
lines = ["using VerificationGlue.Tests;", "namespace GenSize;", "public sealed class Bulk", "{"]
for i in range(100):
    lines.append(f"    {attr}{rows} public void T{i:03}({params}) {{ }}")
lines.append("}")
open("Bulk.cs","w").write("\n".join(lines)+"\n")
PY
rm -rf obj/Release bin/Release
dotnet build -c Release -p:EmitCompilerGeneratedFiles=true 2>&1 | grep -E " error " | head -2
dll=bin/Release/net10.0/GenSize.dll
g=$(find obj/Release -name 'GenSize.Bulk.Tests.g.cs')
echo "dll=$(stat -f %z $dll) lambdas=$(strings -a $dll | grep -cE '^<Register>b__') genlines=$( [ -n "$g" ] && wc -l < $g || echo 0) genbytes=$( [ -n "$g" ] && wc -c < $g || echo 0)"
