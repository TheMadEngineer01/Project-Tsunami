# SPDX-License-Identifier: MPL-2.0
# Copyright (c) 2026 The Mad Engineer

"""Build a bounded Project Tsunami candidate from the existing pinned inputs."""

import argparse
import hashlib
import json
import subprocess
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "src/ProjectTsunami"
OCTOBER_SHA = "88451330B69F50E8D1717F497E665A11450572DA3FE910B4308BE6F19A585013"
GOG_MANAGED = ROOT / "Game/Torment - Tides of Numenera/TidesOfNumenera_Data/Managed"
BEP_CORE = ROOT / "build/framework/5.4.23.5/BepInEx/core"
DOTNET = Path("C:/Program Files/dotnet/dotnet.exe")
COMPILER = Path("C:/Program Files/dotnet/sdk/11.0.101/Roslyn/bincore/csc.dll")
VERSION = "5.1.0"
LOCALES = ("en", "fr", "de", "es-ES", "pl", "ru")
XML_REFERENCE = "8C3D19992320C28C2F1C1194A74F731BF3E979A36D40DBA3F8E6A4B2E502A619"
PINNED_TOOLS = {
    DOTNET: "918CD72751776DB91AE11360944A7A559235320D243751321ED04BCAA390A962",
    COMPILER: "92FB38C7FB870452872733C4A52E99BC8541A31645DB47966B3F7D3533C78CB5",
}
RUNTIME_REFS = (
    "mscorlib.dll", "System.dll", "System.Core.dll", "UnityEngine.dll", "UnityEngine.UI.dll",
    "Assembly-CSharp.dll", "Assembly-CSharp-firstpass.dll", "OEIFormats.dll", "OEICommon.dll", "0Harmony.dll",
)


def sha(data):
    return hashlib.sha256(data).hexdigest().upper()


def verify(path, digest):
    if sha(path.read_bytes()) != digest:
        raise ValueError(f"Input hash differs: {path}")
    return path


def artifact(path):
    return {"path": str(path), "bytes": path.stat().st_size, "sha256": sha(path.read_bytes())}


def save(path, obj):
    path.write_text(json.dumps(obj, indent=2) + "\n", encoding="utf-8")


def compile_module(output, refs, sources, dotnet=DOTNET, compiler=COMPILER):
    args = [str(dotnet), "exec", str(compiler), "/nologo", "/noconfig", "/target:library",
            "/platform:anycpu", "/nostdlib+", "/optimize+", "/deterministic+", "/langversion:5",
            "/warn:4", "/warnaserror+", f"/pathmap:{ROOT}=/_/ProjectTsunami", f"/out:{output}"]
    args += [f"/reference:{ref}" for ref in refs]
    args += [str(path) for path in sources]
    before = [artifact(path) for path in [*refs, *sources]]
    result = subprocess.run(args, cwd=ROOT, capture_output=True, text=True)
    save(output.with_suffix(".build.json"), {
        "arguments": args, "exitCode": result.returncode, "stdout": result.stdout, "stderr": result.stderr,
        "inputs": before, "output": artifact(output) if output.exists() else None,
    })
    if result.returncode:
        raise RuntimeError(result.stdout + result.stderr)
    if [artifact(path) for path in [*refs, *sources]] != before:
        raise RuntimeError("Build input changed during compilation")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--gog-managed", type=Path, default=GOG_MANAGED)
    parser.add_argument("--bepinex-core", type=Path, default=BEP_CORE)
    parser.add_argument("--umm-archive", type=Path)
    parser.add_argument("--dotnet", type=Path, default=DOTNET)
    parser.add_argument("--compiler", type=Path, default=COMPILER)
    args = parser.parse_args()
    out = args.output.resolve()
    if not out.is_relative_to((ROOT / "build").resolve()):
        raise ValueError("Use a fresh output directory in this project's build folder")
    tools = {args.dotnet.resolve(): PINNED_TOOLS[DOTNET], args.compiler.resolve(): PINNED_TOOLS[COMPILER]}
    for path, digest in tools.items():
        verify(path, digest)
    lock = json.loads((SOURCE / "BuildInputs.json").read_text(encoding="utf-8"))
    if lock["Version"] != VERSION:
        raise ValueError("Version and build input lock disagree.")
    reference_catalog = {
        row["Name"]: verify(
            (args.gog_managed.resolve() if row["Root"] == "GameManaged" else args.bepinex_core.resolve()) / row["Name"],
            row["Sha256"])
        for row in lock["ReferenceCatalog"]
    }
    configs = {}
    for row in lock["ConfigurationFiles"]:
        name = row["Name"]
        if Path(name).name != name or not name.endswith(".cfg"):
            raise ValueError("Unexpected configuration filename")
        configs[name] = verify(SOURCE / "Profiles" / name, row["Sha256"]).read_bytes()
    if len(configs) != 4:
        raise ValueError("The four original configuration files are required")
    xml_reference = verify(args.gog_managed.resolve() / "System.Xml.dll", XML_REFERENCE)
    catalogs = {locale + ".xml": (SOURCE / "Localization" / (locale + ".xml")).read_bytes() for locale in LOCALES}

    umm_dir = SOURCE / "UnityModManager"
    umm = json.loads((umm_dir / "bootstrap-dependencies.json").read_text(encoding="utf-8-sig"))
    stock = umm["StockArchive"]
    archive_options = [args.umm_archive.resolve()] if args.umm_archive else [
        Path(path) for path in stock.get("VerifiedLocalPaths", ()) if Path(path).is_file()
    ]
    if not archive_options:
        raise FileNotFoundError("Supply the pinned UMM 0.33.4 installer archive using --umm-archive.")
    umm_archive = verify(archive_options[0], stock["Sha256"])
    out.mkdir(parents=True, exist_ok=False)
    common = out / "ProjectTsunami.Runtime.dll"
    manager = out / "references/UnityModManager.dll"
    manager.parent.mkdir()
    harmony = manager.with_name("0Harmony.dll")
    with zipfile.ZipFile(umm_archive) as archive:
        for path in (manager, harmony):
            stock = next(row for row in umm["StockFiles"] if Path(row["Target"]).name == path.name)
            raw = archive.read(stock["Member"])
            if len(raw) != stock["Length"] or sha(raw) != stock["Sha256"]:
                raise ValueError(f"Unexpected UMM provider bytes: {path.name}")
            path.write_bytes(raw)

    refs = [harmony if name == harmony.name else reference_catalog[name] for name in RUNTIME_REFS] + [xml_reference]
    compile_module(common, refs, sorted((SOURCE / "Runtime").rglob("*.cs")), args.dotnet.resolve(), args.compiler.resolve())
    bep_adapter = out / "ProjectTsunami.BepInEx.dll"
    umm_adapter = out / "ProjectTsunami.UnityModManager.dll"
    compile_module(bep_adapter, [reference_catalog[n] for n in
                   ("mscorlib.dll", "System.dll", "UnityEngine.dll", "BepInEx.dll")] + [common],
                   sorted((SOURCE / "BepInEx").glob("*.cs")), args.dotnet.resolve(), args.compiler.resolve())
    compile_module(umm_adapter, [reference_catalog[n] for n in
                   ("mscorlib.dll", "System.dll", "System.Core.dll", "UnityEngine.dll")] + [manager, common],
                   sorted(umm_dir.glob("*.cs")), args.dotnet.resolve(), args.compiler.resolve())

    distributions = [
        (out / "bepinex-payload", "BepInEx/plugins/ProjectTsunami", "BepInEx/config", bep_adapter),
        (out / "umm-payload", "Mods/ProjectTsunami", "Mods/ProjectTsunami/Config", umm_adapter),
    ]
    for payload, plugins, config, adapter in distributions:
        dll_path = payload / plugins
        dll_path.mkdir(parents=True)
        for file in (common, adapter):
            (dll_path / file.name).write_bytes(file.read_bytes())
        localization = dll_path / "Localization"
        localization.mkdir()
        for name, data in catalogs.items():
            (localization / name).write_bytes(data)
        if adapter == umm_adapter:
            (dll_path / "Info.json").write_bytes((umm_dir / "Info.json").read_bytes())
        cfg_path = payload / config
        cfg_path.mkdir(parents=True, exist_ok=True)
        for name, data in configs.items():
            (cfg_path / name).write_bytes(data)

    save(out / "build.json", {
        "version": VERSION, "status": "BUILT_UNQUALIFIED", "octoberSourceSha256": OCTOBER_SHA, "inputLock": artifact(SOURCE / "BuildInputs.json"),
        "toolchain": [artifact(path) for path in tools],
        "standaloneUmmArchive": artifact(umm_archive), "sharedRuntime": artifact(common),
        "payloads": [artifact(path) for root, *_ in distributions for path in sorted(root.rglob("*")) if path.is_file()],
    })
    print(json.dumps({"build": str(out / "build.json"), "sharedRuntimeSha256": sha(common.read_bytes())}))


if __name__ == "__main__":
    main()
