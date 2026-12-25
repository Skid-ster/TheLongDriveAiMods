# Duck Disco

Duck Disco is a creative, asset-free party mod for **The Long Drive** using
**TLDLoader**. Eight rainbow rubber ducks orbit in front of the active camera,
bob and spin, and wear tiny party hats. A separate key plays a procedurally
synthesized horn and releases colorful confetti.

## Controls

| Key | Action |
| --- | --- |
| `F8` | Toggle the duck party |
| `F9` | Honk and throw confetti |

The defaults can be changed in Duck Disco's TLDLoader settings window through
`SettingAPI` when that API is available.

## Why its scope is “universal”

Duck Disco does not depend on a particular save, map, vehicle, or game-object
name. It follows the active camera and uses only:

- `TLDLoader.Mod` lifecycle methods and the loader's keybind/settings APIs.
- Unity primitives, transforms, materials, cameras, and time.
- Unity audio for a horn generated at runtime.

It does **not** reference `Assembly-CSharp`, patch driving physics, modify saves,
or require an asset bundle. It requires The Long Drive and TLDLoader; it is not
a cross-game mod and no exact game/loader version is guaranteed.

## Build

Use a compatible .NET SDK or Visual Studio 2022/MSBuild with NuGet restore
support. The project restores the build-only .NET Framework reference-assembly
package when needed. From the repository root on Windows:

```bat
msbuild mods\DuckDisco\DuckDisco.csproj /restore /p:Configuration=Release /p:TreatWarningsAsErrors=true
```

The references use relative paths such as `..\..\libs\TLDLoader.dll`, so no
game-path edits are needed when building from this repository. The normal output
is:

```text
mods\DuckDisco\bin\Release\net48\DuckDisco.dll
```

The project explicitly includes its production source and treats warnings as
errors. Harmony is not used by this mod.

## Install

1. Close The Long Drive.
2. Copy only `DuckDisco.dll` into `%USERPROFILE%\Documents\TheLongDrive\Mods\`.
3. Start the game and wait for TLDLoader to finish loading mods.
4. Press `F8` or `F9`.

Do not install the project file, source code, `libs/` DLLs, test doubles, or build
output folders as mods.

## Implementation notes

- `OnLoad` registers the two keybinds and creates persistent root objects.
- `Config` connects the controls to `SettingAPI` and can run before `OnLoad`.
- `Update` handles input, positions the duck ring relative to the camera, and
  advances confetti.
- `OnUnload` destroys generated objects and the audio clip and clears registrations.
- Primitive colliders are disabled before being destroyed; decorations do not
  become driving hazards.
- Each honk creates 28 confetti pieces, with a 196-piece cap and a 4.5-second
  lifetime. Audio generation is optional; an audio failure does not disable the
  visual party.

## Verification

From the repository root, run the repository-wide gate:

```bash
python3 tools/validate_mods.py
```

The suite checks the production source against the declared references separately
from deterministic behavioral tests. All **13** Duck Disco scenarios currently
pass. The test doubles are not a substitute for Unity rendering, audio, physics,
or a real game session.

See [the test guide](../../tests/DuckDisco/README.md) for the test matrix and
[the in-game checklist](../../tests/DuckDisco/InGameSmokeTest.md) for the final
Unity rendering/audio release check. A genuine `net48` build is also required
before distribution.
