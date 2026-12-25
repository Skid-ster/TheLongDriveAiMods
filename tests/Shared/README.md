# Shared behavioral-test doubles

`Stubs/` contains deterministic Unity and TLDLoader test doubles used by the
mod-specific executables under `tests/<ModName>/`.

These files are **not production code**. They are not referenced by mod projects,
are not copied into the game, and do not replace a real `net48` build or in-game
smoke test. Each test project explicitly includes them with a relative
`Compile Include` path.

Extend a double only when a behavioral test needs an API that it does not already
provide. After changing shared stubs, run `python3 tools/validate_mods.py` from
the repository root so every mod's tests are checked together.
