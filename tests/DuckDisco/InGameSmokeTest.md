# Duck Disco in-game smoke test

Perform this checklist with the actual game and TLDLoader after building
`DuckDisco.dll`. The automated suite covers source/API compatibility and logic;
this checklist covers the real Unity engine.

## Test environment

- The Long Drive version tested: ______________________
- TLDLoader version tested: ___________________________
- Tester/date: _______________________________________

If these versions are not recorded, do not claim compatibility with a specific
release.

## Setup

1. Close The Long Drive.
2. From the repository root, run the full automated gate:

   ```bat
   python tools\validate_mods.py
   ```

3. Build with warnings as errors:

   ```bat
   msbuild mods\DuckDisco\DuckDisco.csproj /restore /p:Configuration=Release /p:TreatWarningsAsErrors=true
   ```

4. Confirm `mods\DuckDisco\bin\Release\net48\DuckDisco.dll` exists.
5. Copy only that DLL to `%USERPROFILE%\Documents\TheLongDrive\Mods\`.
6. Start the game and wait for TLDLoader to finish loading mods.
7. Confirm there is no Duck Disco error in the TLDLoader log.

## Checks

| Check | Expected result | Failure action |
| --- | --- | --- |
| Press `F8` | Exactly eight ducks appear, bob, spin, and follow the camera | Fix the mod and rebuild; do not distribute |
| Press `F8` again | Ducks disappear; pressing it again does not duplicate them | Fix toggle/reuse logic |
| Drive, change camera, or load another save | The duck ring remains camera-relative and no game-object error occurs | Fix camera/scene handling |
| Press `F9` | One horn plays and 28 confetti pieces appear | Check audio and burst logic |
| Press `F9` repeatedly | Confetti remains capped at 196 pieces; old pieces disappear | Fix the cap/cleanup logic |
| Wait five seconds after confetti | Remaining confetti expires and is destroyed | Fix lifetime cleanup |
| Open Duck Disco settings and rebind both controls | Both new keys work after closing/reopening settings | Fix `SettingAPI` integration |
| Disable/re-enable or reload the mod | No duplicate keybinds or ducks; old objects are cleaned up | Fix lifecycle registration/cleanup |
| Check the game world while the effects are active | Ducks/confetti do not collide with the car or world | Fix decorative collider handling |
| Close and reload the game | No save-file changes or Duck Disco loader errors | Fix persistence/lifecycle issue |

## Release gate

Do not mark the mod verified if any check fails, if the full validator or
`net48` build reports a warning/error, or if the TLDLoader log contains a Duck
Disco exception. Automated test doubles cannot clear the real-game rendering,
audio, physics, or save-game checks.
