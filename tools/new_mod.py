#!/usr/bin/env python3
"""Create a minimal, validator-ready TLDLoader mod and its matching tests.

Usage: python3 tools/new_mod.py MyMod
The generated files are placeholders; edit the mod and tests before release.
"""

from pathlib import Path
import re
import sys


ROOT = Path(__file__).resolve().parents[1]
NAME_PATTERN = re.compile(r"^[A-Za-z][A-Za-z0-9_]*$")
RESERVED = {"bin", "obj", "mods", "tests", "tools", "libs", "templates"}
CSHARP_KEYWORDS = {
    "abstract", "as", "base", "bool", "break", "byte", "case", "catch",
    "char", "checked", "class", "const", "continue", "decimal", "default",
    "delegate", "do", "double", "else", "enum", "event", "explicit", "extern",
    "false", "finally", "fixed", "float", "for", "foreach", "goto", "if",
    "implicit", "in", "int", "interface", "internal", "is", "lock", "long",
    "namespace", "new", "null", "object", "operator", "out", "override",
    "params", "private", "protected", "public", "readonly", "ref", "return",
    "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
    "struct", "switch", "this", "throw", "true", "try", "typeof", "uint",
    "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void",
    "volatile", "while",
}


def write(path, content):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(content, encoding="utf-8")


def project_xml(name):
    return f"""<Project Sdk=\"Microsoft.NET.Sdk\">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <LangVersion>7.3</LangVersion>
    <AssemblyName>{name}</AssemblyName>
    <RootNamespace>{name}</RootNamespace>
    <PlatformTarget>AnyCPU</PlatformTarget>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <Deterministic>true</Deterministic>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include=\"{name}Mod.cs\" />
  </ItemGroup>
  <ItemGroup>
    <Reference Include=\"TLDLoader\">
      <HintPath>..\\..\\libs\\TLDLoader.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include=\"UnityEngine.CoreModule\">
      <HintPath>..\\..\\libs\\UnityEngine.CoreModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include=\"UnityEngine.AudioModule\">
      <HintPath>..\\..\\libs\\UnityEngine.AudioModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include=\"UnityEngine.PhysicsModule\">
      <HintPath>..\\..\\libs\\UnityEngine.PhysicsModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include=\"Microsoft.NETFramework.ReferenceAssemblies\" Version=\"1.0.3\" PrivateAssets=\"All\" />
  </ItemGroup>
</Project>
"""


def mod_source(name):
    return f"""using TLDLoader;

namespace {name}
{{
    // Replace this placeholder with the mod's behavior.
    public sealed class {name}Mod : Mod
    {{
        public override string ID {{ get {{ return \"M_{name}\"; }} }}
        public override string Name {{ get {{ return \"{name}\"; }} }}
        public override string Author {{ get {{ return \"YourName\"; }} }}
        public override string Version {{ get {{ return \"1.0.0\"; }} }}
        public override bool LoadInMenu {{ get {{ return true; }} }}
        public override bool LoadInDB {{ get {{ return true; }} }}
        public override bool UseAssetsFolder {{ get {{ return false; }} }}
        public override bool UseHarmony {{ get {{ return false; }} }}

        public override void OnLoad() {{ }}
        public override void Config() {{ }}
        public override void Update() {{ }}
        public override void OnUnload() {{ }}
    }}
}}
"""


def test_project_xml(name):
    return f"""<Project Sdk=\"Microsoft.NET.Sdk\">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net48</TargetFramework>
    <LangVersion>7.3</LangVersion>
    <AssemblyName>{name}.Tests</AssemblyName>
    <RootNamespace>{name}.Tests</RootNamespace>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <ExpectedTestCount>2</ExpectedTestCount>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <Deterministic>true</Deterministic>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include=\"Program.cs\" />
    <Compile Include=\"..\\Shared\\Stubs\\*.cs\" />
    <Compile Include=\"..\\..\\mods\\{name}\\{name}Mod.cs\" Link=\"{name}Mod.cs\" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include=\"Microsoft.NETFramework.ReferenceAssemblies\" Version=\"1.0.3\" PrivateAssets=\"All\" />
  </ItemGroup>
</Project>
"""


def test_program(name):
    return f"""using System;
using {name};

internal static class Program
{{
    private static int Main()
    {{
        int passed = 0;
        try
        {{
            {name}Mod mod = new {name}Mod();
            if (mod.ID != \"M_{name}\" || mod.Name != \"{name}\" || mod.Version != \"1.0.0\")
            {{
                throw new InvalidOperationException(\"Mod metadata is incorrect\");
            }}
            Console.WriteLine(\"PASS: metadata\");
            passed++;

            mod.OnLoad();
            mod.Config();
            mod.Update();
            mod.OnUnload();
            Console.WriteLine(\"PASS: lifecycle smoke test\");
            passed++;
        }}
        catch (Exception exception)
        {{
            Console.WriteLine(\"FAIL: \" + exception.Message);
            Console.WriteLine(\"Behavioral tests: \" + passed + \" passed, 1 failed.\");
            return 1;
        }}

        Console.WriteLine(\"Behavioral tests: \" + passed + \" passed, 0 failed.\");
        return passed == 2 ? 0 : 1;
    }}
}}
"""


def mod_readme(name):
    return f"""# {name}

Placeholder TLDLoader mod created by `tools/new_mod.py`.

## Next steps

1. Replace the placeholder lifecycle methods in `{name}Mod.cs` with the mod's behavior.
2. Add or update behavioral tests in `tests/{name}/Program.cs` and change `ExpectedTestCount` in `tests/{name}/{name}.Tests.csproj` intentionally.
3. Document controls, installation, compatibility, and any game-version requirements in this file.
4. Run `python3 tools/validate_mods.py` from the repository root. A full passing run is required before release.
5. Complete `tests/{name}/InGameSmokeTest.md` in the actual game before distributing a DLL.

The generated project targets .NET Framework 4.8 and uses relative references in `libs/`.
"""


def test_readme(name):
    return f"""# {name} tests

The test project compiles `mods/{name}/{name}Mod.cs` against the shared test
doubles in `tests/Shared/Stubs/`. It does not reference the real game or
TLDLoader DLLs.

Run the repository-wide gate from the root:

```bash
python3 tools/validate_mods.py
```

`ExpectedTestCount` is intentionally **2** in the generated project. Update it
only when you intentionally add or remove tests, and keep the test program's
`Behavioral tests: N passed, N failed.` summary accurate.

The generated lifecycle smoke test is a starting point, not proof that the mod
works in Unity. Complete `InGameSmokeTest.md` in the real game before release.
"""


def smoke_test(name):
    return f"""# {name} in-game smoke test

1. From the repository root, run `python3 tools/validate_mods.py` and require a
   full pass. Then build `mods/{name}/{name}.csproj` as `net48` with warnings as
   errors using `dotnet build`, or MSBuild with `/restore` on Windows.
2. Install only `mods/{name}/bin/Release/net48/{name}.dll` in the TLDLoader mods
   folder; never install `libs/` or test doubles.
3. Start The Long Drive and confirm the mod loads without a TLDLoader error.
4. Exercise every control and feature added to `mods/{name}/{name}Mod.cs`.
5. Test menu/game transitions, save loading, and mod disable/reload where applicable.
6. Confirm the mod does not alter saves or introduce unintended physics behavior.
7. Record the exact game/TLDLoader versions used for testing.

Automated tests cannot replace this real-game check.
"""


def main():
    if len(sys.argv) != 2:
        print("Usage: python3 tools/new_mod.py MyMod", file=sys.stderr)
        return 2
    name = sys.argv[1]
    if (not NAME_PATTERN.fullmatch(name) or name.lower() in RESERVED
            or name in CSHARP_KEYWORDS):
        print("Mod name must be a non-keyword C# identifier and not a reserved folder name.", file=sys.stderr)
        return 2

    mod_dir = ROOT / "mods" / name
    test_dir = ROOT / "tests" / name
    if mod_dir.exists() or test_dir.exists():
        print("Refusing to overwrite an existing mod or test folder: " + name, file=sys.stderr)
        return 1

    mod_dir.mkdir(parents=True)
    test_dir.mkdir(parents=True)
    write(mod_dir / (name + ".csproj"), project_xml(name))
    write(mod_dir / (name + "Mod.cs"), mod_source(name))
    write(mod_dir / "README.md", mod_readme(name))
    write(test_dir / (name + ".Tests.csproj"), test_project_xml(name))
    write(test_dir / "Program.cs", test_program(name))
    write(test_dir / "README.md", test_readme(name))
    write(test_dir / "InGameSmokeTest.md", smoke_test(name))

    print("Created mods/" + name + " and tests/" + name + ".")
    print("Edit the placeholder mod and tests, then run:")
    print("  python3 tools/validate_mods.py")
    return 0


if __name__ == "__main__":
    sys.exit(main())
