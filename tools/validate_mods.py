#!/usr/bin/env python3
"""Validate every mod and its tests in this repository.

Standard layout:
    mods/<ModName>/<ModName>.csproj
    tests/<ModName>/<ModName>.Tests.csproj

The full command compiles every mod against its declared DLL references and
runs every matching behavioral test executable. It fails closed: missing mods,
missing tests, missing compiler support, warnings, and failed assertions are
all errors. No third-party Python packages are required.
"""

import argparse
import glob
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
MODS_DIR = ROOT / "mods"
TESTS_DIR = ROOT / "tests"
NET48_REFERENCE_PACKAGE = "Microsoft.NETFramework.ReferenceAssemblies"
NET48_REFERENCE_PACKAGE_VERSION = "1.0.3"
LIFECYCLE_METHODS = (
    "OnLoad", "OnMenuLoad", "DbLoad", "dbLoad", "Update", "FixedUpdate",
    "LateUpdate", "OnGUI", "SecondPassOnLoad", "Config", "OnUnload",
)


def version_key(value):
    parts = re.findall(r"\d+", value)
    return tuple(int(part) for part in parts) or (0,)


def latest_directory(parent, predicate):
    if not parent.is_dir():
        return None
    candidates = [path for path in parent.iterdir() if path.is_dir() and predicate(path)]
    if not candidates:
        return None
    return max(candidates, key=lambda path: version_key(path.name))


def run_process(command, env, timeout=180):
    try:
        result = subprocess.run(
            [str(part) for part in command],
            cwd=str(ROOT),
            env=env,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            universal_newlines=True,
            timeout=timeout,
        )
        return result.returncode, result.stdout or ""
    except (OSError, subprocess.TimeoutExpired) as error:
        return 127, str(error)


def print_failure(title, output=""):
    print("FAIL: " + title)
    if output and output.strip():
        print(output.rstrip())


def property_value(project, name):
    element = project.find(".//PropertyGroup/" + name)
    return element.text.strip() if element is not None and element.text else None


def is_within(path, directory):
    """Python 3.8-compatible path containment check."""
    try:
        path.relative_to(directory)
        return True
    except ValueError:
        return False


def relative_hint(project_path, hint_text):
    hint = Path(hint_text.replace("\\", "/"))
    if hint.is_absolute():
        return hint.resolve()
    return (project_path.parent / hint).resolve()


def reference_identity(include):
    return include.split(",", 1)[0].strip()


def validate_package_references(project, require):
    """Allow only the build-only .NET Framework targeting-pack package."""
    for package in project.findall(".//PackageReference"):
        include = package.attrib.get("Include", "")
        version = package.attrib.get("Version") or package.findtext("Version") or ""
        private_assets = package.attrib.get("PrivateAssets") or package.findtext("PrivateAssets") or ""
        require(include == NET48_REFERENCE_PACKAGE,
                "Only the build-only .NET Framework reference-assembly package is allowed: " + include)
        require(version.strip() == NET48_REFERENCE_PACKAGE_VERSION,
                "The .NET Framework reference-assembly package must use version " + NET48_REFERENCE_PACKAGE_VERSION)
        require(private_assets.strip().lower() == "all",
                "The .NET Framework reference-assembly package must have PrivateAssets=All")


def expand_compile_items(project_path, project, failures, label):
    sources = []
    removed = set()
    for item in project.findall(".//Compile"):
        remove = item.attrib.get("Remove")
        if remove:
            pattern = str((project_path.parent / remove.replace("\\", "/")).resolve())
            removed.update(Path(path).resolve() for path in glob.glob(pattern, recursive=True))
    for item in project.findall(".//Compile"):
        include = item.attrib.get("Include")
        if not include:
            continue
        pattern = str(project_path.parent / include.replace("\\", "/"))
        matches = [Path(path) for path in glob.glob(pattern, recursive=True)] if glob.has_magic(pattern) else [Path(pattern)]
        if not matches:
            failures.append(label + ": Compile Include matched no files: " + include)
        for match in matches:
            resolved = match.resolve()
            if resolved in removed:
                continue
            if not resolved.is_file():
                failures.append(label + ": Compile Include is not a file: " + str(resolved))
            else:
                sources.append(resolved)
    return sorted(set(sources))


def immediate_directories(parent):
    if not parent.is_dir():
        return []
    return sorted(
        (path for path in parent.iterdir()
         if path.is_dir() and path.name not in ("bin", "obj") and not path.name.startswith(".")),
        key=lambda path: path.name,
    )


def project_files(parent):
    if not parent.is_dir():
        return []
    return sorted(
        (path for path in parent.rglob("*.csproj")
         if not any(part in ("bin", "obj") for part in path.relative_to(parent).parts)),
        key=lambda path: str(path),
    )


def discover_projects():
    """Discover only the documented layout and fail on misplaced projects."""
    failures = []
    mod_directories = immediate_directories(MODS_DIR)
    test_directories = immediate_directories(TESTS_DIR)
    if not MODS_DIR.is_dir():
        failures.append("Missing mods/ directory")
    if not mod_directories:
        failures.append("No mod folders found; expected mods/<ModName>/<ModName>.csproj")

    expected_mod_projects = set()
    expected_test_projects = set()
    infos = []
    for mod_dir in mod_directories:
        name = mod_dir.name
        mod_project = mod_dir / (name + ".csproj")
        if not mod_project.is_file():
            failures.append("Missing mod project: " + str(mod_project))
            continue
        expected_mod_projects.add(mod_project.resolve())

        test_dir = TESTS_DIR / name
        test_project = test_dir / (name + ".Tests.csproj")
        if not test_project.is_file():
            failures.append("Missing matching test project for " + name + ": " + str(test_project))
        else:
            expected_test_projects.add(test_project.resolve())
        infos.append({
            "name": name,
            "directory": mod_dir,
            "project": mod_project,
            "test_project": test_project if test_project.is_file() else None,
        })

    # A test folder is allowed to be shared infrastructure only when named
    # Shared. Every other folder must belong to a mod and have its own project.
    for test_dir in test_directories:
        if test_dir.name == "Shared":
            continue
        if not (MODS_DIR / test_dir.name).is_dir():
            failures.append("Test folder has no matching mod folder: " + str(test_dir))
        expected = test_dir / (test_dir.name + ".Tests.csproj")
        if not expected.is_file():
            failures.append("Missing or misnamed test project: " + str(expected))

    for project in project_files(MODS_DIR):
        if project.resolve() not in expected_mod_projects:
            failures.append("Unexpected or misplaced mod project: " + str(project))
    for project in project_files(TESTS_DIR):
        if project.resolve() not in expected_test_projects:
            failures.append("Unexpected, shared, or misplaced test project: " + str(project))

    return infos, failures


def validate_static(info):
    failures = []
    name = info["name"]
    mod_project_path = info["project"]
    test_project_path = info["test_project"]
    label = "mods/" + name

    def require(condition, message):
        if not condition:
            failures.append(label + ": " + message)

    try:
        project = ET.parse(str(mod_project_path)).getroot()
    except (ET.ParseError, OSError) as error:
        return ["mods/" + name + ": invalid project XML: " + str(error)]

    require(property_value(project, "TargetFramework") == "net48", "TargetFramework must be net48")
    require(property_value(project, "LangVersion") == "7.3", "LangVersion must be 7.3")
    require(property_value(project, "AssemblyName") == name, "AssemblyName must match the mod folder")
    require(property_value(project, "EnableDefaultCompileItems") == "false",
            "Mod sources must be explicitly listed with Compile Include items")
    require(property_value(project, "TreatWarningsAsErrors") == "true",
            "TreatWarningsAsErrors must be true")
    require(property_value(project, "Deterministic") == "true",
            "Deterministic must be true")
    require((info["directory"] / "README.md").is_file(), "Mod README.md is required")

    source_files = expand_compile_items(mod_project_path, project, failures, label)
    require(bool(source_files), "Mod must contain at least one explicitly included C# source file")
    mod_directory = info["directory"].resolve()
    for source in source_files:
        require(is_within(source, mod_directory),
                "Mod Compile Include must stay inside mods/" + name + ": " + str(source))
    if any(is_within(path, info["directory"] / "tests") or
           is_within(path, info["directory"] / "Tests") for path in source_files):
        failures.append(label + ": tests must live under tests/<ModName>, not inside the mod folder")
    source_text = "\n".join(path.read_text(encoding="utf-8") for path in source_files)
    require(re.search(r"class\s+\w+\s*:\s*(?:TLDLoader\.)?Mod\b", source_text) is not None,
            "Mod must contain a class deriving from TLDLoader.Mod")
    require(any(re.search(r"override\s+void\s+" + method + r"\s*\(", source_text)
                for method in LIFECYCLE_METHODS),
            "Mod must override at least one TLDLoader lifecycle method")

    references = []
    reference_names = []
    libs_dir = (ROOT / "libs").resolve()
    for reference in project.findall(".//Reference"):
        include = reference.attrib.get("Include", "")
        identity = reference_identity(include)
        require(bool(identity), "Reference Include must not be empty")
        reference_names.append(identity)
        hint = reference.find("HintPath")
        require(hint is not None and bool(hint.text), "Reference has no HintPath: " + include)
        if hint is None or not hint.text:
            continue
        hint_text = hint.text.strip()
        hint_path = Path(hint_text.replace("\\", "/"))
        windows_absolute = re.match(r"^[A-Za-z]:[\\/]", hint_text) is not None
        require(not hint_path.is_absolute() and not windows_absolute and not hint_text.startswith(("\\\\", "//")),
                "Reference HintPath must be relative: " + include)
        resolved = relative_hint(mod_project_path, hint_text)
        require(resolved.is_file(), "Missing reference DLL: " + str(resolved))
        require(is_within(resolved, libs_dir),
                "Reference HintPath must resolve inside libs/: " + str(resolved))
        private = reference.find("Private")
        require(private is not None and private.text and private.text.strip().lower() == "false",
                "Reference must have <Private>false</Private>: " + include)
        references.append(resolved)
    require("TLDLoader" in reference_names, "Mod must reference TLDLoader")
    require(not project.findall(".//ProjectReference"), "ProjectReference is not supported; use DLL references")
    validate_package_references(project, require)
    if "Assembly-CSharp" in reference_names:
        require(property_value(project, "AllowGameAssembly") == "true",
                "Assembly-CSharp requires <AllowGameAssembly>true</AllowGameAssembly>")
    if property_value(project, "UseHarmony") == "true" or "HarmonyPatch" in source_text:
        require("0Harmony" in reference_names, "Harmony use requires a 0Harmony reference")

    info.update({
        "project_xml": project,
        "source_files": source_files,
        "references": references,
    })

    if test_project_path is None:
        return failures
    test_label = "tests/" + name
    try:
        test_project = ET.parse(str(test_project_path)).getroot()
    except (ET.ParseError, OSError) as error:
        failures.append(test_label + ": invalid test project XML: " + str(error))
        return failures

    def test_require(condition, message):
        if not condition:
            failures.append(test_label + ": " + message)

    test_require(property_value(test_project, "TargetFramework") == "net48",
                 "Test TargetFramework must be net48")
    test_require(property_value(test_project, "LangVersion") == "7.3",
                 "Test LangVersion must be 7.3")
    test_require(property_value(test_project, "OutputType") == "Exe",
                 "Test OutputType must be Exe")
    test_require(property_value(test_project, "AssemblyName") == name + ".Tests",
                 "Test AssemblyName must be <ModName>.Tests")
    test_require(property_value(test_project, "EnableDefaultCompileItems") == "false",
                 "Tests must explicitly list Compile items")
    test_require(property_value(test_project, "TreatWarningsAsErrors") == "true",
                 "Test TreatWarningsAsErrors must be true")
    test_require(property_value(test_project, "Deterministic") == "true",
                 "Test Deterministic must be true")
    expected_count = property_value(test_project, "ExpectedTestCount")
    try:
        expected_count = int(expected_count)
        test_require(expected_count > 0, "ExpectedTestCount must be positive")
    except (TypeError, ValueError):
        expected_count = 0
        test_require(False, "ExpectedTestCount must be an integer")

    test_require((test_project_path.parent / "README.md").is_file(),
                 "Test README.md is required")
    test_require((test_project_path.parent / "InGameSmokeTest.md").is_file(),
                 "InGameSmokeTest.md is required")
    test_require(not test_project.findall(".//ProjectReference"),
                 "Test ProjectReference is not supported")
    validate_package_references(test_project, test_require)
    for reference in test_project.findall(".//Reference"):
        include = reference.attrib.get("Include", "")
        identity = reference_identity(include)
        test_require(identity not in ("TLDLoader", "Assembly-CSharp", "0Harmony")
                     and not identity.startswith("UnityEngine"),
                     "Behavioral tests must use test doubles, not real game/loader references: " + include)

    test_sources = expand_compile_items(test_project_path, test_project, failures, test_label)
    test_source_set = set(test_sources)
    test_require((test_project_path.parent / "Program.cs").resolve() in test_source_set,
                 "Tests must explicitly include Program.cs")
    test_require(all(path in test_source_set for path in info["source_files"]),
                 "Tests must compile every production source file for this mod")
    for source in test_sources:
        if is_within(source, MODS_DIR.resolve()) and not is_within(source, info["directory"].resolve()):
            failures.append(test_label + ": tests must not compile another mod's production source: " + str(source))
    info.update({
        "test_project_xml": test_project,
        "test_sources": test_sources,
        "expected_test_count": expected_count,
        "test_assembly": property_value(test_project, "AssemblyName") or name + ".Tests",
    })
    return failures


def static_checks():
    infos, failures = discover_projects()
    for info in infos:
        failures.extend(validate_static(info))
    if failures:
        return infos, failures
    return infos, []


def dotnet_environment():
    env = os.environ.copy()
    env.setdefault("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "1")
    return env


def find_sdk(dotnet, env):
    dotnet_path = Path(dotnet).resolve()
    root = Path(env["DOTNET_ROOT"]) if env.get("DOTNET_ROOT") else dotnet_path.parent
    sdk_root = root / "sdk"
    sdk = latest_directory(
        sdk_root,
        lambda path: (path / "Roslyn" / "bincore" / "csc.dll").is_file(),
    )
    if sdk is None:
        info_code, info = run_process([dotnet_path, "--info"], env, timeout=30)
        if info_code == 0:
            match = re.search(r"^\s*Base Path:\s*(.+)$", info, re.MULTILINE)
            if match:
                base = Path(match.group(1).strip())
                if (base / "Roslyn" / "bincore" / "csc.dll").is_file():
                    sdk = base
                else:
                    sdk = latest_directory(
                        base,
                        lambda path: (path / "Roslyn" / "bincore" / "csc.dll").is_file(),
                    )
    if sdk is None:
        return None, None, None, "No Roslyn csc.dll found under " + str(sdk_root)

    dotnet_root = root if (root / "shared").is_dir() else sdk.parent.parent
    packs = dotnet_root / "packs" / "Microsoft.NETCore.App.Ref"
    ref_pack = latest_directory(
        packs,
        lambda path: any((path / "ref").glob("net*")),
    )
    if ref_pack is None:
        return None, None, None, "No .NET reference pack found under " + str(packs)
    ref_dirs = [path for path in (ref_pack / "ref").glob("net*") if path.is_dir()]
    if not ref_dirs:
        return None, None, None, "No .NET reference directory found under " + str(ref_pack)
    ref_dir = max(ref_dirs, key=lambda path: version_key(path.name))
    runtime_root = dotnet_root / "shared" / "Microsoft.NETCore.App"
    runtime = latest_directory(runtime_root, lambda path: True)
    if runtime is None:
        return None, None, None, "No .NET runtime found under " + str(runtime_root)
    return sdk / "Roslyn" / "bincore" / "csc.dll", ref_dir, runtime.name, None


def response_argument(value):
    value = str(value)
    if any(character.isspace() for character in value) or '"' in value:
        return '"' + value.replace('"', '\\"') + '"'
    return value


def write_response(path, target, output, references, sources):
    with path.open("w", encoding="utf-8") as response:
        response.write("-nologo\n-target:" + target + "\n")
        response.write("-langversion:7.3\n-nostdlib+\n-warnaserror+\n")
        response.write("-out:" + response_argument(output) + "\n")
        for reference in references:
            response.write("-r:" + response_argument(reference) + "\n")
        for source in sources:
            response.write(response_argument(source) + "\n")


def safe_name(value):
    return re.sub(r"[^A-Za-z0-9_.-]", "_", value)


def compile_mod(info, dotnet, csc, ref_dir, env, temp_dir):
    name = safe_name(info["name"])
    output = temp_dir / (name + ".RealReference.dll")
    response = temp_dir / (name + ".real-reference.rsp")
    references = list(ref_dir.glob("*.dll")) + info["references"]
    write_response(response, "library", output, references, info["source_files"])
    code, output_text = run_process([dotnet, csc, "@" + str(response)], env)
    if code != 0 or not output.is_file() or output.stat().st_size == 0:
        print_failure("Compile mods/" + info["name"] + " (warnings are errors)", output_text)
        return False
    print("PASS: Compile mods/" + info["name"] + " (warnings are errors)")
    return True


def compile_and_run_tests(info, dotnet, csc, ref_dir, runtime_version, env, temp_dir):
    name = safe_name(info["name"])
    assembly = safe_name(info["test_assembly"])
    output = temp_dir / (assembly + ".dll")
    response = temp_dir / (name + ".behavior-tests.rsp")
    write_response(response, "exe", output, list(ref_dir.glob("*.dll")), info["test_sources"])
    code, output_text = run_process([dotnet, csc, "@" + str(response)], env)
    if code != 0 or not output.is_file() or output.stat().st_size == 0:
        print_failure("Compile tests/" + info["name"] + " (warnings are errors)", output_text)
        return False

    runtime_config = temp_dir / (assembly + ".runtimeconfig.json")
    runtime_config.write_text(
        json.dumps({
            "runtimeOptions": {
                "tfm": ref_dir.name,
                "framework": {
                    "name": "Microsoft.NETCore.App",
                    "version": runtime_version,
                },
            }
        }, indent=2) + "\n",
        encoding="utf-8",
    )
    code, output_text = run_process([dotnet, output], env)
    print(output_text.rstrip())
    if code != 0:
        print_failure("Behavioral tests/" + info["name"], "Test executable exited with code " + str(code))
        return False
    summaries = re.findall(r"Behavioral tests:\s*(\d+)\s+passed,\s*(\d+)\s+failed\.", output_text)
    expected = info["expected_test_count"]
    if (len(summaries) != 1 or int(summaries[0][0]) != expected
            or int(summaries[0][1]) != 0):
        print_failure(
            "Behavioral tests/" + info["name"],
            "Expected exactly one summary with all " + str(expected)
            + " tests passing; summary was missing, duplicated, incomplete, or failing",
        )
        return False
    print("PASS: Behavioral tests/tests/" + info["name"] + " (" + str(expected) + "/" + str(expected) + ")")
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--dotnet",
        default=os.environ.get("DOTNET") or os.environ.get("DOTNET_HOST"),
        help="path to the dotnet executable (or set DOTNET)",
    )
    parser.add_argument(
        "--static-only",
        action="store_true",
        help="run only source/project checks; this is not a full validation run",
    )
    args = parser.parse_args()

    try:
        infos, failures = static_checks()
    except (OSError, ET.ParseError, UnicodeError) as error:
        print_failure("Repository validation", str(error))
        print("RESULT: FAIL (static checks)")
        return 1
    if failures:
        for failure in failures:
            print("FAIL: " + failure)
        print("RESULT: FAIL (static checks)")
        return 1
    print("PASS: Static validation for " + str(len(infos)) + " mod(s) and matching test project(s)")

    if args.static_only:
        print("RESULT: PASS (static checks only; compilation and behavioral tests were explicitly skipped)")
        return 0

    dotnet = args.dotnet or shutil.which("dotnet")
    if dotnet:
        dotnet = shutil.which(dotnet) or str(Path(dotnet).resolve())
    if not dotnet or not Path(dotnet).is_file():
        print("FAIL: .NET SDK not found; install .NET or pass --dotnet /path/to/dotnet")
        print("Use --static-only only when a full run is intentionally unavailable.")
        print("RESULT: FAIL (compiler unavailable)")
        return 2

    env = dotnet_environment()
    csc, ref_dir, runtime_version, error = find_sdk(dotnet, env)
    if error:
        print("FAIL: " + error)
        print("RESULT: FAIL (compiler setup)")
        return 2

    results = []
    with tempfile.TemporaryDirectory(prefix="tld-mod-validation-") as temporary:
        temp_dir = Path(temporary)
        for info in infos:
            results.append(compile_mod(info, dotnet, csc, ref_dir, env, temp_dir))
        for info in infos:
            results.append(compile_and_run_tests(
                info, dotnet, csc, ref_dir, runtime_version, env, temp_dir
            ))

    if all(results) and len(results) == len(infos) * 2:
        print("RESULT: PASS (" + str(len(infos)) + " mod(s) compiled and all matching tests passed)")
        return 0
    print("RESULT: FAIL (one or more mods or test projects failed; see above)")
    return 1


if __name__ == "__main__":
    sys.exit(main())
