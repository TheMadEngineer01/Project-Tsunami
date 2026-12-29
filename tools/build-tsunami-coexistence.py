# SPDX-License-Identifier: MPL-2.0
# Copyright (c) 2026 The Mad Engineer

"""TSU-015 / COM-006,014,015. Stage the optional bridge and exact UMM payload."""

import argparse
import importlib.util
import json
from pathlib import Path


spec = importlib.util.spec_from_file_location("standalone", Path(__file__).with_name("build-tsunami-candidate.py"))
build = importlib.util.module_from_spec(spec)
spec.loader.exec_module(build)
BRIDGE = "ProjectTsunami.LoaderCoexistence.dll"
MARKER = "BepInEx/config/org.jecs.projecttsunami.coexistence.enabled"
PROFILE = "ProjectTsunami/5.1.0/BepInEx-5.4.23.5/UMM-0.33.4"
ADAPTER = "ProjectTsunami.UnityModManager.dll"
RUNTIME = "ProjectTsunami.Runtime.dll"


def compile_bridge(out, lock, managed, core, dotnet, compiler):
    build.verify(dotnet, build.PINNED_TOOLS[build.DOTNET])
    build.verify(compiler, build.PINNED_TOOLS[build.COMPILER])
    catalog = {x["Name"]: x for x in lock["ReferenceCatalog"]}
    names = ("mscorlib.dll", "System.dll", "System.Core.dll", "UnityEngine.dll", "Assembly-CSharp.dll",
             "Assembly-CSharp-firstpass.dll", "BepInEx.dll", "0Harmony.dll")
    refs = [build.verify((managed if catalog[n]["Root"] == "GameManaged" else core) / n,
                         catalog[n]["Sha256"]) for n in names]
    sources = [build.SOURCE / "LoaderCoexistence/Entry.cs", build.SOURCE / "Runtime/LoaderPolicy.cs",
               build.SOURCE / "Runtime/StorefrontProfile.cs"]
    build.compile_module(out / BRIDGE, refs, sources, dotnet, compiler)
    return (out / BRIDGE).read_bytes()


def read_standalone(source, lock):
    record = json.loads((source / "build.json").read_bytes())
    if any(version != "5.1.0" for version in (record["version"], lock["Version"], build.VERSION)):
        raise ValueError("Use the matching 5.1.0 build and input lock.")
    build.verify(build.SOURCE / "BuildInputs.json", record["inputLock"]["sha256"])
    build.verify(build.SOURCE / "UnityModManager/Config.xml",
                 "99AAEBA2B938D59AFD941803EF24D2DBB4D273E52EF40D371E459A581BA39A19")
    mod = source / "umm-payload/Mods/ProjectTsunami"
    allowed = {"Info.json", ADAPTER, RUNTIME}
    for config in lock["ConfigurationFiles"]:
        name = config["Name"]
        if not name.startswith("org.jecs.tidesmod.") or not name.endswith(".cfg") or Path(name).name != name:
            raise ValueError("Invalid config name")
        build.verify(mod / "Config" / name, config["Sha256"])
        allowed.add("Config/" + name)
    allowed.update(f"Localization/{locale}.xml" for locale in build.LOCALES)
    paths = {Path(row["path"]): row["sha256"] for row in record["payloads"]}
    if {p.relative_to(mod).as_posix() for p in mod.rglob("*") if p.is_file()} != allowed:
        raise ValueError("Unexpected UMM payload inventory.")
    data = {}
    for relative in sorted(allowed):
        path = mod / relative
        data[relative] = path.read_bytes()
        if build.sha(data[relative]) != paths.get(path):
            raise ValueError(f"Changed standalone file: {relative}")
    if build.sha(data[RUNTIME]) != record["sharedRuntime"]["sha256"]:
        raise ValueError("The UMM runtime is not the shared runtime.")
    for name in (ADAPTER, RUNTIME):
        build.verify(source / name, build.sha(data[name]))
    build.verify(source / "bepinex-payload/BepInEx/plugins/ProjectTsunami" / RUNTIME, build.sha(data[RUNTIME]))
    if data["Info.json"] != (build.SOURCE / "UnityModManager/Info.json").read_bytes():
        raise ValueError("The UMM adapter metadata is stale.")
    return data


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--standalone", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--gog-managed", type=Path, default=build.GOG_MANAGED)
    parser.add_argument("--bepinex-core", type=Path, default=build.BEP_CORE)
    parser.add_argument("--dotnet", type=Path, default=build.DOTNET)
    parser.add_argument("--compiler", type=Path, default=build.COMPILER)
    args = parser.parse_args()
    out = args.output.resolve()
    source = args.standalone.resolve()
    if not out.is_relative_to((build.ROOT / "build").resolve()) or out.is_relative_to(source):
        raise ValueError("Use a fresh output path under build and outside the standalone candidate.")
    lock = json.loads((build.SOURCE / "BuildInputs.json").read_bytes())
    data = read_standalone(source, lock)
    out.mkdir(parents=True, exist_ok=False)
    bridge = compile_bridge(out, lock, args.gog_managed.resolve(), args.bepinex_core.resolve(),
                            args.dotnet.resolve(), args.compiler.resolve())
    payload = {"Mods/ProjectTsunami/" + name: raw for name, raw in data.items()}
    payload["BepInEx/plugins/ProjectTsunamiBridge/" + BRIDGE] = bridge
    marker = [PROFILE] + [build.sha(raw) for raw in (bridge, data[RUNTIME], data[ADAPTER], data["Info.json"])]
    payload[MARKER] = ("\n".join(marker) + "\n").encode("ascii")
    staging = out / "coexistence-payload"
    receipt = []
    for relative, raw in payload.items():
        target = staging / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(raw)
        build.verify(target, build.sha(raw))
        receipt.append({"path": relative, "bytes": len(raw), "sha256": build.sha(raw)})
    build.save(out / "build.json", {
        "version": build.VERSION, "status": "BUILT_UNQUALIFIED", "profile": PROFILE,
        "requirements": ["TSU-015", "COM-006", "COM-014", "COM-015"],
        "standaloneBuildSHA256": build.sha((source / "build.json").read_bytes()),
        "sharedRuntimeSHA256": build.sha(data[RUNTIME]), "bridgeSHA256": build.sha(bridge),
        "payloads": receipt,
    })
    print(json.dumps({"payload": str(staging), "bridgeSHA256": build.sha(bridge), "files": len(receipt)}))


if __name__ == "__main__":
    main()
