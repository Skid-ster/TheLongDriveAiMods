# The Long Drive Ai Mods

A small, tested collection of C# mods for **The Long Drive** using **TLDLoader**
and the reference assemblies supplied in `libs/`.

The repository currently contains one mod: **Duck Disco**, an asset-free party
effect made from Unity primitives and procedurally generated audio. The project
is set up so additional mods can be added without changing the repository-wide
validation rules.

## Repository layout

| Path | Purpose |
| --- | --- |
| `mods/<ModName>/` | Production mod source, `.csproj`, and mod-specific guide |
| `tests/<ModName>/` | Executable behavioral tests and the real-game checklist for that mod |
| `tests/Shared/Stubs/` | Shared deterministic Unity/TLDLoader test doubles; never production code |
| `libs/` | Supplied TLDLoader, Unity, Harmony, and game reference assemblies |
| `tools/validate_mods.py` | Discovers and validates every mod and its matching tests |
| `tools/new_mod.py` | Creates a minimal mod-and-tests starting point |
| `.github/workflows/validate-mods.yml` | CI validation and Windows `net48` build/test gates |
| `AGENTS.md` | Exact instructions for humans and AI agents |

## Duck Disco

Duck Disco turns the active camera into a small rainbow duck revue:

- **F8** toggles eight orbiting, bobbing rubber ducks with party hats.
- **F9** plays a synthesized honk and releases spinning confetti.
- The duck party follows the active camera in the menu and gameplay.
- Confetti is capped and expires; decorative colliders are disabled and cleaned up.
- There are no external models, textures, audio files, asset bundles, or save-game
  changes. The ducks, confetti, and horn are generated in code.

### Controls

| Key | Action |
| --- | --- |
| `F8` | Toggle the duck party on or off |
| `F9` | Play the horn and throw confetti |

The defaults can be rebound through Duck Disco's TLDLoader settings when the
loader exposes `SettingAPI`.

**What “universal” means here:** Duck Disco uses TLDLoader and Unity APIs without
referencing `Assembly-CSharp` internals or depending on a particular map, save,
vehicle, or game-object name. It still requires The Long Drive and a compatible
TLDLoader installation; it is not a cross-game mod and is not guaranteed to work
with every game or loader version.

See [the Duck Disco guide](mods/DuckDisco/README.md) for implementation and
troubleshooting details.

## Requirements

- The Long Drive with a compatible TLDLoader installation for in-game use.
- A compatible .NET SDK or Visual Studio 2022/MSBuild with NuGet restore support
  for a real `net48` production build. The projects restore the build-only
  `Microsoft.NETFramework.ReferenceAssemblies` package when a targeting pack is
  not already installed; game and loader references still come from `libs/`.
- Python 3 and a .NET SDK containing Roslyn, a .NET reference pack, and a runtime
  for the automated validator.
- The reference DLLs in `libs/`. If they are refreshed, use matching DLLs from the
  corresponding game/TLDLoader installation.

No exact game or TLDLoader version is pinned by this repository. Record the
versions used during each real-game test.

## Build and install Duck Disco

From a Visual Studio Developer Command Prompt on Windows, run from the repository
root:

```bat
msbuild mods\DuckDisco\DuckDisco.csproj /restore /p:Configuration=Release /p:TreatWarningsAsErrors=true
```

The usual output is:

```text
mods\DuckDisco\bin\Release\net48\DuckDisco.dll
```

To install, close The Long Drive and copy **only** `DuckDisco.dll` to:

```text
%USERPROFILE%\Documents\TheLongDrive\Mods\
```

Start the game and wait for TLDLoader to load mods. Do not copy `libs/`, the
Unity/TLDLoader references, test doubles, source files, or `bin/`/`obj/` folders
into the game's mods directory. To uninstall, close the game and remove the mod
DLL (or disable it in TLDLoader's mod manager when available).

## Validate every mod

From the repository root:

```bash
python3 tools/validate_mods.py
```

The full command discovers every project under `mods/` and requires its matching
project under `tests/`. It then:

1. Checks project layout, `net48`/language settings, explicit source lists,
   lifecycle structure, relative `libs/` references, and required documentation.
2. Compiles each production source set against its declared references with
   warnings treated as errors.
3. Compiles and runs every matching behavioral test executable against test
   doubles, requiring the declared test count and zero failures.

A missing mod test project, missing reference, compiler warning, failed test, or
missing compiler is a failure. The command exits `0` only when the complete gate
passes; it exits `1` for validation/compile/test failures and `2` for missing
compiler/setup support.

For an intentionally limited development check:

```bash
python3 tools/validate_mods.py --static-only
```

That option explicitly skips compilation and behavioral tests and is **not** a
release or in-game verification pass. A particular SDK can be selected with
`--dotnet /path/to/dotnet` or the `DOTNET` environment variable.

The validator's Roslyn reference compile is a compatibility check, not a
substitute for the genuine `net48` build above or the real-game smoke test. CI
runs both kinds of gate.

## Add or change a mod

Read [AGENTS.md](AGENTS.md) before editing. It contains the exact human and
AI-agent workflows, including the required create → test → fix → retest →
`net48` build → in-game smoke-test sequence.

To create a starting point:

```bash
python3 tools/new_mod.py MyMod
```

Review the generated placeholder source and tests, implement the requested
behavior, and run the full validator. Do not overwrite an existing mod or hide a
failing test to make the command pass.

## Verification status and limitations

The current automated suite covers **one mod and 13 behavioral scenarios**. The
production source has passed the warning-strict Roslyn compile against the
supplied declared references, and all 13 behavioral tests pass. These tests use
deterministic doubles, not real Unity rendering or audio.

A genuine `net48` build and the [Duck Disco in-game smoke test](tests/DuckDisco/InGameSmokeTest.md)
remain separate release checks. No precompiled mod DLL is included in this
repository; build outputs and temporary artifacts are ignored by Git.
