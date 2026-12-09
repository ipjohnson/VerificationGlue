# Engine spike

The spike behind [Engine spike](../../docs/design/generated-data.md#engine-spike) in the generated data design, ipjohnson/VerificationGlue#466. It compares our own recorded source with CsCheck 5.0.2 and Hegel 0.4.6 against the criteria that the design page states. It ran on 2026-12-09 on macOS arm64 with the .NET SDK 10.0.403, and in Docker on Linux arm64 and x64. `results/` holds the output of each run.

## The projects

- `Source` is our recorded source: `SplitMix64`, `Pcg32`, `ChoiceSource`, which records every number and replays a choice sequence, and `Reducer`, which reduces a failing choice sequence.
- `Engines` runs each engine on the mock sequence generator of `test/Hardening.Specs`. It creates the private builder of `SequenceGenerator` by reflection and gives it a `Random` whose numbers come from the engine. It runs on the JIT only.
- `Aot` publishes the `Where(t => t.Member)` chain, the Brotli blob in `Blob.g.cs`, and our source with its reducer under Native AOT.
- `AotCsCheck` and `AotHegel` publish the same small property under Native AOT with each engine. `Shared/Lists.cs` holds the property.
- `data/words.txt` is every 80th word of `/usr/share/dict/words` on macOS, 31,174 bytes. `dotnet run --project Aot -- --make-blob data/words.txt Aot/Blob.g.cs` writes the blob from it.

## Running it

From this folder:

```sh
dotnet build Engines -c Release
dotnet Engines/bin/Release/net10.0/Engines.dll reduce 10 2000   # results/reduce-macos-arm64.txt, about 5 minutes
dotnet Engines/bin/Release/net10.0/Engines.dll draws            # results/draws-macos-arm64.txt
dotnet Engines/bin/Release/net10.0/Engines.dll hashes 10 200    # part of results/replay.txt
dotnet Engines/bin/Release/net10.0/Engines.dll replay results/saved
dotnet publish Aot -c Release -o <dir>                          # and AotCsCheck, AotHegel
```

`reduce` takes the number of seeds, the case budget and, optionally, the start of an engine's name, such as `ours` or `Hegel`. `save <dir>` writes a reduced case of each engine and fault in the engine's own replay form, and `replay <dir>` replays them in a new process and compares each sequence with the saved hash. The cases in `results/saved` were saved on macOS. A run of `replay results/saved` on Windows is the part of the replay criterion that this spike did not run.

For the Linux runs, `dotnet publish Engines -c Debug -o <dir>` made a portable build, and each platform ran it in `mcr.microsoft.com/dotnet/runtime:10.0` with `docker run --platform linux/arm64` or `linux/amd64`.
