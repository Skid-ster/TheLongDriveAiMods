# AGENTS.md — repository instructions

This file is the operating contract for everyone working in this repository,
including human maintainers and AI coding agents. Read it before editing a mod,
running a mod, or changing the validation tools.

## 1. Non-negotiable rules

- Work with **every mod** under `mods/`, not only the most recent one.
- Each mod must have a matching test project under `tests/<ModName>/`.
- A full validation run and a genuine `net48` build must pass before a mod DLL
  is installed for a smoke test or normal use. Distribution additionally
  requires the matching in-game smoke test to pass. `--static-only` is a
  development aid, **never** a release check.
- Compilation warnings are errors. Test failures, missing references, missing
  tests, missing compiler support, and malformed projects are failures, not
  warnings to hide or tests to skip.
- Fix the reported error, then run the complete validator again. Do not use
  `|| true`, suppress warnings, delete a failing test, or change an expected
  test count merely to make the command green.
- Automated tests use deterministic doubles. They do not prove Unity rendering,
  audio, physics, save behavior, or compatibility with a particular game and
  TLDLoader build. Complete the matching in-game smoke test before release.
- Do not install reference DLLs, test doubles, source files, or build output
  folders as game mods. Install only the built mod DLL.

## 2. Repository layout

```text
mods/<ModName>/
  <ModName>.csproj          production .NET Framework 4.8 project
  <ModName>Mod.cs           production C# source (or other explicit sources)
  README.md                 controls, compatibility, build and install notes

tests/<ModName>/
  <ModName>.Tests.csproj    executable behavioral test project
  Program.cs                assertions and a truthful test summary
  README.md                 test coverage and commands
  InGameSmokeTest.md        real-game release checklist

tests/Shared/Stubs/         shared deterministic Unity/TLDLoader test doubles
libs/                       supplied reference assemblies; not game install files
tools/validate_mods.py      repository-wide static/compile/behavior gate
tools/new_mod.py            minimal mod-and-tests scaffolder
.github/workflows/          continuous integration configuration
```

A mod project and its test project are separate. Test doubles must never be
included in the production mod project, and production game/loader DLLs must
never be referenced by behavioral tests.

## 3. Required commands

Run commands from the repository root. Python 3 is required; the tools use only
the Python standard library.

```bash
# Development-only source and project checks; compilation/tests are skipped.
python3 tools/validate_mods.py --static-only

# Full gate: discover every mod, validate projects/references, compile with
# warnings as errors, compile every matching test project, and run its tests.
python3 tools/validate_mods.py

# Select a particular .NET host when more than one is installed.
python3 tools/validate_mods.py --dotnet /path/to/dotnet
# Equivalent environment setting:
DOTNET=/path/to/dotnet python3 tools/validate_mods.py

# Create a new mod and its matching tests without overwriting an existing one.
python3 tools/new_mod.py MyMod
```

The full validator exits `0` only when every discovered mod and test project
passes. It exits `1` for validation, compilation, or behavioral failures and
`2` when compiler/setup support is unavailable. Its output must be preserved
and used to correct the reported problem. `--static-only` explicitly reports
what was skipped and exits `0` only for those static checks.

The full validator's Roslyn compile is a compatibility check against the
references declared in the project. It is **not** a substitute for a genuine
`net48` MSBuild/Visual Studio build or an in-game test. Perform both of those
release gates as described below.

CI runs the full Python validator on Ubuntu and, separately, builds every mod
and test project with `dotnet build` (MSBuild) on Windows and runs every
resulting `net48` behavioral test executable. CI does not replace the manual
in-game checklist.

## 4. Human workflow

### Change or repair an existing mod

1. Read this file, the root `README.md`, and the relevant mod/test README files.
2. Inspect the mod's `.csproj`, source, declared references, test project, and
   current test summary. Check `git status` before editing.
3. Make the smallest coherent source, project, test, and documentation changes.
4. Use `--static-only` while iterating if useful, but run the **full** validator
   after every substantive change.
5. If anything fails, read the first reported error, correct the source,
   project, reference, or test as appropriate, and rerun the full validator.
   Repeat until all mods and all tests pass.
6. Build the production project as a genuine `.NET Framework 4.8` build with
   warnings as errors. On Windows, from a Visual Studio Developer Command
   Prompt:

   ```bat
   msbuild mods\DuckDisco\DuckDisco.csproj /restore /p:Configuration=Release /p:TreatWarningsAsErrors=true
   ```

   Replace `DuckDisco` with the mod name. The normal output is
   `mods\<ModName>\bin\Release\net48\<ModName>.dll`.
7. Complete `tests/<ModName>/InGameSmokeTest.md` with the actual game and a
   compatible TLDLoader using a temporary smoke-test installation. Record the
   exact versions used. If the game cannot be run, report that limitation rather
   than claiming in-game verification.
8. For normal use, install/copy only the resulting mod DLL to the TLDLoader mods
   directory. Keep `libs/`, test executables, stubs, and `bin/`/`obj/` out of
   that folder; distribution requires the smoke test to have passed.

### Create a mod as a human

1. Choose a unique folder/name and inspect existing mods and the supplied DLLs
   in `libs/`. Do not assume an API exists merely because it is common in Unity.
2. Run `python3 tools/new_mod.py MyMod` and review every generated file. The
   generated lifecycle methods are placeholders, not finished functionality.
3. Implement the requested behavior, controls, cleanup, and compatibility
   notes. Add or adjust references only after checking the actual supplied
   assembly; use relative paths such as `..\..\libs\TLDLoader.dll`.
4. Write meaningful behavioral tests in `tests/MyMod/Program.cs`. Cover the
   behavior and important failure/cleanup paths, not just source syntax or
   metadata. Update `ExpectedTestCount` only for an intentional test-count
   change and keep the test program's summary accurate.
5. Run the full validator, fix and retest every failure, then perform the real
   `net48` build and in-game smoke test before distribution.

## 5. AI-agent workflow when the user asks to create a mod

Follow this sequence literally; do not skip the verification steps to save time.

1. **Read and follow this file.** Inspect the root README, existing mods, their
   projects/tests, and the actual reference assemblies in `libs/`. Ask the user
   for missing requirements when they materially affect the design.
2. Define the requested feature and a clear meaning of “universal.” Unless the
   user asks otherwise, prefer an asset-free mod that uses TLDLoader and Unity
   APIs without depending on a particular map, save, vehicle, or
   `Assembly-CSharp` internal name. State any remaining game/TLDLoader version
   requirement; never promise cross-game support.
3. Choose a unique mod name. Use `python3 tools/new_mod.py MyMod` to create the
   standard layout, or manually create the same layout if the scaffolder is not
   suitable. Never overwrite an existing mod or its tests.
4. Implement creative, working C# behavior using the supplied references. Keep
   lifecycle cleanup and optional-feature failure handling explicit. Do not
   invent APIs: inspect the supplied assembly or ask the user when necessary.
5. Create matching behavioral tests and test doubles as needed. Use
   `tests/Shared/Stubs/` rather than production DLLs. Tests must execute real
   assertions and report failures visibly; metadata-only checks are insufficient
   for a finished mod.
6. Run `python3 tools/validate_mods.py`. If it fails, surface the error in the
   response/work log, correct the cause, and rerun the **entire** command. Do
   not report success while any mod or test is failing or skipped.
7. Perform a genuine `net48` build with warnings as errors and run the matching
   in-game smoke test when a game environment is available. If either cannot be
   performed, say exactly what remains unverified.
8. Update the root README if the repository/mod list changed, and update the
   mod's README and test documentation with accurate controls, build/install
   instructions, test coverage, and compatibility notes.
9. Report the commands run, exact pass/fail results, build output location, and
   any remaining manual verification. Do not claim that test doubles are an
   in-game test, and do not commit, push, or publish unless the user requested
   it.

If the user asks for a mod but supplies no exact game or TLDLoader version,
do not invent one. Record the versions used for any actual test.

## 6. Project and test contracts

The validator enforces these contracts for every discovered mod:

- `mods/<ModName>/<ModName>.csproj` exists; the project/folder names agree.
- `TargetFramework` is `net48`, `LangVersion` is `7.3`, and `AssemblyName`
  matches the mod folder. Warning-strict build settings are enabled.
- The mod contains C# source and a class deriving from `TLDLoader.Mod`, with at
  least one lifecycle override. It has a mod README.
- Production sources are explicitly listed with `Compile Include` items.
- Every DLL reference has a relative `HintPath` that resolves to an existing
  file inside `libs/`, with `<Private>false</Private>`. `TLDLoader` is required.
  Game or loader references must not be copied into the game's mods folder.
- `ProjectReference` and other package dependencies are not used to bypass the
  supplied `libs/` reference model. The only permitted package is the build-only
  `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3 targeting pack with
  `PrivateAssets=All`; it supplies .NET Framework compiler references, not game
  APIs. Harmony use requires an explicit `0Harmony` reference;
  `Assembly-CSharp` use requires an explicit opt-in in the project.
- `tests/<ModName>/<ModName>.Tests.csproj` exists and its name/assembly name
  agree with the mod. It is an executable, targets `net48`, and has a positive
  integer `ExpectedTestCount`.
- Test sources are explicitly included, include every corresponding production
  source file and `Program.cs`, and use test doubles rather than real
  TLDLoader/Unity/game/Harmony references. Each test directory has a README and
  an `InGameSmokeTest.md` checklist.
- The test executable exits nonzero on failure and prints exactly one summary
  in the form `Behavioral tests: N passed, N failed.`. The validator requires
  exactly the declared number of passing tests and zero failures.

When adding a mod, do not hardcode its name into the validator. Discovery and
validation are repository-wide. When changing shared stubs, run all mods'
tests because a shared API change can affect more than one suite.

## 7. Error handling and retesting

- Read the complete validator output, including compiler diagnostics and the
  failing assertion. Fix the cause rather than editing output or hiding it.
- A missing test project, missing reference DLL, missing compiler, warning, or
  failed assertion is a failed gate. Do not convert it into a silent skip.
- After a fix, rerun the full validator, not just the single test that failed.
  If validator logic itself changes, also test its failure paths (for example,
  a missing test project or an intentional assertion failure) and restore the
  clean fixture afterward.
- Keep build artifacts and temporary files out of Git. No precompiled mod DLL
  is required in the repository.

## 8. Release checklist

- [ ] Every mod was discovered and passed the full validator.
- [ ] Every matching behavioral test passed with its declared count.
- [ ] Every production project built as a genuine `net48` target with warnings
      treated as errors.
- [ ] The matching real-game smoke checklist was completed and versions were
      recorded, or the limitation was explicitly reported.
- [ ] README files accurately describe the current repository and mod.
- [ ] Only the intended mod DLL is installed/distributed; references and test
      doubles are not included.

See `README.md` for the repository overview and the individual mod/test
README files for feature-specific instructions.
