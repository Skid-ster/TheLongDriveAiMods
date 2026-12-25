# Duck Disco test suite

This directory contains two deliberately separate kinds of verification:

1. **Reference compilation** compiles `mods/DuckDisco/DuckDiscoMod.cs` against
   the declared DLLs in `libs/`, with warnings treated as errors.
2. **Behavioral tests** compile the same production source against the shared
   deterministic doubles in `tests/Shared/Stubs/` and execute assertions without
   needing the game.

The test doubles are test-only files. They are not included in
`mods/DuckDisco/DuckDisco.csproj`, are not copied into the game, and are not a
replacement for an in-game smoke test.

## Run everything

From the repository root:

```bash
python3 tools/validate_mods.py
```

Requirements for this command are Python 3 and a .NET SDK containing Roslyn, a
.NET reference pack, and a runtime. The script uses only the Python standard
library. Select another host with `--dotnet /path/to/dotnet` or `DOTNET`.

It prints each result and exits nonzero if any of these happen:

- a project/reference/source contract fails;
- the production source does not compile against the declared references;
- a compiler warning is treated as an error;
- a matching test project is missing or malformed;
- the behavioral test executable does not compile or run;
- any behavioral assertion fails or the declared test count is not met;
- the .NET compiler is unavailable.

There are no silent skips in a full run. For an intentionally limited
source-only check, use:

```bash
python3 tools/validate_mods.py --static-only
```

That option explicitly reports that compilation and behavioral tests were
skipped. It is not a release check.

## Behavioral coverage

`Program.cs` is a dependency-free test executable, not a mocked pass/fail script.
It runs the scenarios and returns exit code 1 if any test fails. The project
declares `ExpectedTestCount` as **13**; the validator requires exactly one final
summary with 13 passed and 0 failed.

| Test | What it verifies |
| --- | --- |
| Metadata and idempotent load | IDs, loader flags, two defaults, and no duplicate load objects/keybinds |
| Config can run before OnLoad | TLDLoader's config-first lifecycle order |
| Fresh mod instances replace stale keybinds | Reload consistency and unique keybind IDs |
| F8 creates exactly eight ducks and reuses them | Toggle behavior, six parts per duck, animation, and no duplication |
| Party follows camera and survives scene camera changes | Camera-relative positioning and missing-camera handling |
| F9 creates horn and 28 confetti pieces | Input, audio playback, generated sample data, and burst size |
| Repeated honks enforce the confetti cap | The 196-piece limit and destruction of old pieces |
| Confetti moves, expires, and is destroyed | Motion, gravity, lifetime, and cleanup |
| Unload cleans up and reload is safe | Root/clip destruction, cleared lists, and safe repeated unload |
| Audio failure does not break visual effects | Optional audio and no per-frame initialization retries |
| Missing camera does not create confetti | No-camera behavior without an exception |
| SettingAPI rebinds both controls | Current settings API and rebound input |
| Primitive colliders are disabled and destroyed | Decorative objects do not become physics hazards |

When adding a test intentionally, update both the assertions and
`ExpectedTestCount`; never change the count just to hide a failure.

## Windows/.NET Framework option

The test project targets `net48` and needs no external test framework. From a
Visual Studio Developer Command Prompt, run from the repository root:

```bat
msbuild mods\DuckDisco\DuckDisco.csproj /restore /p:Configuration=Release /p:TreatWarningsAsErrors=true
msbuild tests\DuckDisco\DuckDisco.Tests.csproj /restore /p:Configuration=Release /p:TreatWarningsAsErrors=true
tests\DuckDisco\bin\Release\net48\DuckDisco.Tests.exe
```

The last command must exit with code 0. The Python runner remains the easiest way
to run the reference compile and behavioral checks together on other platforms.
The Windows CI job performs these .NET SDK/MSBuild and executable checks as a
separate gate.

## Real-game coverage

Automated doubles cannot prove that Unity renders the primitives correctly, that
the game audio listener is configured, or that a particular TLDLoader/game build
behaves identically. Complete [InGameSmokeTest.md](InGameSmokeTest.md) after
building before distributing a DLL.
