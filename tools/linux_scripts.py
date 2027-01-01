#!/usr/bin/env python3
"""Linux entry points shared by the repository's shell scripts."""

from __future__ import annotations

import argparse
import csv
import datetime as dt
import hashlib
import json
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time
from pathlib import Path
from typing import Any


ROOT = Path(__file__).resolve().parents[1]
RECORDER = ROOT / "InGameTestRecorder"
DIAGNOSTICS = ROOT / "tools" / "LiquidSimulationDiagnostics"
UNITY_PROJECT = ROOT / "unity-shader-project"
GAME_DEFAULT = "/run/media/user1/CCC46898C4688714/SteamLibrary/steamapps/common/Casualties Unknown"
APP_ID_DEFAULT = "4576490"
UPDATES_PER_SECOND = 60
DEFAULT_UPDATE_BUDGET = 240 * UPDATES_PER_SECOND
UNRESPONSIVE_GAME_STALL_SECONDS = 900
UPDATE_COUNT_PATTERN = re.compile(r"(?:UPDATE_COUNT|frameCount)=(\d+)")
GLOWFRUIT_CLICK_POSITION_SCENARIO = "tutorial-glowfruit-click-position"


def fail(message: str, code: int = 1) -> None:
    print(message, file=sys.stderr)
    raise SystemExit(code)


def game_path(value: str | None) -> Path:
    path = Path(value or os.environ.get("RLT_GAME_PATH", GAME_DEFAULT)).expanduser().resolve()
    if not path.is_dir():
        fail(f"Game directory not found: {path}")
    return path


def require_command(name: str) -> str:
    command = shutil.which(name)
    if not command:
        fail(f"Required command not found in PATH: {name}")
    return command


def run(command: list[str], *, cwd: Path | None = None,
        env: dict[str, str] | None = None, check: bool = True) -> int:
    result = subprocess.run(command, cwd=cwd, env=env, check=False)
    if check and result.returncode:
        fail(f"Command failed with exit code {result.returncode}: {subprocess.list2cmdline(command)}",
             result.returncode)
    return result.returncode


def unity_editor(value: str | None = None) -> Path:
    configured = value or os.environ.get("UNITY_EDITOR")
    candidates = [Path(configured).expanduser()] if configured else []
    candidates.extend([
        Path.home() / "Unity/Hub/Editor/2022.3.62f3/Editor/Unity",
        Path("/opt/unity/Editor/Unity"),
    ])
    for candidate in candidates:
        if candidate.is_file() and os.access(candidate, os.X_OK):
            return candidate.resolve()
    fail("Unity 2022.3.62f3 Editor not found; set UNITY_EDITOR.")
    raise AssertionError


def proton_runtime() -> tuple[Path, Path, str]:
    app_id = os.environ.get("RLT_STEAM_APP_ID", APP_ID_DEFAULT)
    steam_root = Path(os.environ.get(
        "STEAM_COMPAT_CLIENT_INSTALL_PATH",
        Path.home() / ".local/share/Steam",
    )).expanduser()
    prefix = Path(os.environ.get(
        "STEAM_COMPAT_DATA_PATH",
        steam_root / "steamapps/compatdata" / app_id,
    )).expanduser()
    configured = os.environ.get("PROTON")
    candidates = [Path(configured).expanduser()] if configured else []
    candidates.extend([
        steam_root / "steamapps/common/Proton - Experimental/proton",
        steam_root / "steamapps/common/Proton 10.0/proton",
        steam_root / "steamapps/common/Proton 9.0/proton",
    ])
    for candidate in candidates:
        if candidate.is_file() and os.access(candidate, os.X_OK):
            return candidate.resolve(), prefix.resolve(), app_id
    fail("Steam Proton was not found. Set PROTON to its executable path.")
    raise AssertionError


def proton_command(game: Path, arguments: list[str],
                   extra_env: dict[str, str] | None = None) -> tuple[list[str], dict[str, str]]:
    proton, prefix, app_id = proton_runtime()
    if not (game / "CasualtiesUnknown.exe").is_file():
        fail(f"Game executable not found: {game / 'CasualtiesUnknown.exe'}")
    env = os.environ.copy()
    env.update({
        "STEAM_COMPAT_CLIENT_INSTALL_PATH": str(
            Path(os.environ.get("STEAM_COMPAT_CLIENT_INSTALL_PATH",
                                Path.home() / ".local/share/Steam")).expanduser()),
        "STEAM_COMPAT_DATA_PATH": str(prefix),
        "STEAM_COMPAT_APP_ID": app_id,
        "SteamAppId": app_id,
        "SteamGameId": app_id,
    })
    overrides = []
    has_winhttp_override = False
    for override in env.get("WINEDLLOVERRIDES", "").split(";"):
        override = override.strip()
        if not override:
            continue
        if override.split("=", 1)[0].lower() == "winhttp":
            overrides.append("winhttp=n,b")
            has_winhttp_override = True
        else:
            overrides.append(override)
    if not has_winhttp_override:
        overrides.append("winhttp=n,b")
    env["WINEDLLOVERRIDES"] = ";".join(overrides)
    if extra_env:
        env.update(extra_env)
    prefix.mkdir(parents=True, exist_ok=True)
    return [str(proton), "run", str(game / "CasualtiesUnknown.exe"), *arguments], env


def group_alive(process: subprocess.Popen[Any]) -> bool:
    try:
        os.killpg(process.pid, 0)
        return True
    except ProcessLookupError:
        return False
    except PermissionError:
        return True


def child_alive(process: subprocess.Popen[Any] | None) -> bool:
    return process is not None and (process.poll() is None or group_alive(process))


def stop_process(process: subprocess.Popen[Any] | None, timeout: int = 20) -> bool:
    if process is None:
        return True
    if process.poll() is not None and not group_alive(process):
        return True
    try:
        os.killpg(process.pid, signal.SIGTERM)
    except ProcessLookupError:
        process.poll()
        return True
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        process.poll()
        if not group_alive(process):
            return True
        time.sleep(0.1)
    try:
        os.killpg(process.pid, signal.SIGKILL)
    except ProcessLookupError:
        pass
    try:
        process.wait(timeout=timeout)
    except subprocess.TimeoutExpired:
        return False
    return not group_alive(process)


def newest(paths: list[Path]) -> Path | None:
    existing = [path for path in paths if path.is_file()]
    return max(existing, key=lambda path: path.stat().st_mtime_ns) if existing else None


def launch_game(game: Path, arguments: list[str] | None = None,
                extra_env: dict[str, str] | None = None) -> subprocess.Popen[Any]:
    command, env = proton_command(game, arguments or [], extra_env)
    return subprocess.Popen(command, cwd=game, env=env, start_new_session=True)


def launch_scenario_game(game: Path, arguments: list[str],
                         extra_env: dict[str, str] | None,
                         disable_qol: bool,
                         disable_together: bool = False,
                         disable_external_mods: bool = False) -> subprocess.Popen[Any]:
    plugin_root = game / "BepInEx/plugins"
    if disable_external_mods:
        test_plugins = {
            (plugin_root / "RealisticLiquidTransfer.dll").resolve(),
            (plugin_root / "InGameTestRecorder.dll").resolve(),
        }
        plugins = [("external plugin", [
            path for path in plugin_root.rglob("*.dll") if path.resolve() not in test_plugins
        ], True)]
    else:
        plugins = [
            ("QoL Unknown", [plugin_root / "QoL Unknown.dll"], disable_qol),
            ("Together", list(plugin_root.rglob("CasualtiesMP.dll")), disable_together),
        ]
    disabled: list[tuple[str, Path, Path]] = []
    log_path = game / "BepInEx/LogOutput.log"
    launch_time = time.time()
    try:
        for label, plugin_paths, should_disable in plugins:
            if not should_disable:
                continue
            if not plugin_paths:
                print(f"Warning: {label} is not installed; continuing without it.")
                continue
            for plugin in plugin_paths:
                if not plugin.is_file():
                    continue
                backup = Path(str(plugin) + ".disabled")
                if backup.exists():
                    backup = Path(f"{plugin}.disabled-run-{os.getpid()}-{time.time_ns()}")
                plugin.rename(backup)
                disabled.append((label, plugin, backup))
                print(f"Disabled {label} for this scenario run.")

        process = launch_game(game, arguments, extra_env)
        if disabled:
            deadline = time.monotonic() + 120
            saw_scenario_start = False
            while time.monotonic() < deadline and child_alive(process):
                if log_path.is_file() and log_path.stat().st_mtime >= launch_time:
                    try:
                        startup_log = log_path.read_text(encoding="utf-8", errors="replace")
                        if "Chainloader startup complete" in startup_log:
                            break
                        saw_scenario_start |= "Starting configured scenario '" in startup_log
                    except OSError:
                        pass
                time.sleep(1)
            else:
                if child_alive(process) and saw_scenario_start:
                    print("BepInEx startup was not confirmed; the recorder scenario started, continuing.")
                elif child_alive(process):
                    print("BepInEx startup was not confirmed; waiting for game exit before restoring plugins.")
                    process.wait()
        return process
    finally:
        restore_errors: list[str] = []
        for label, plugin, backup in reversed(disabled):
            if backup.exists():
                if plugin.exists():
                    restore_errors.append(f"Cannot restore {label}: both '{plugin}' and '{backup}' exist.")
                    continue
                try:
                    backup.rename(plugin)
                except OSError as exc:
                    restore_errors.append(f"Cannot restore {label} '{plugin}': {exc}")
        if restore_errors:
            fail("\n".join(restore_errors))


def do_run_game(argv: list[str]) -> None:
    parser = argparse.ArgumentParser(description="Launch Casualties: Unknown through Steam Proton.")
    parser.add_argument("--game-path")
    parser.add_argument("--disable-qol", action="store_true")
    parser.add_argument("--disable-together", action="store_true")
    parser.add_argument("--pass-thru", action="store_true")
    parser.add_argument("--startup-timeout-seconds", type=int, default=120)
    parser.add_argument("--window-style", choices=("normal", "minimized", "maximized", "hidden"),
                        default="normal")
    parser.add_argument("game_arguments", nargs=argparse.REMAINDER)
    args = parser.parse_args(argv)
    if not 1 <= args.startup_timeout_seconds <= 600:
        fail("--startup-timeout-seconds must be between 1 and 600.")
    game = game_path(args.game_path)
    plugins = game / "BepInEx/plugins"
    log_path = game / "BepInEx/LogOutput.log"
    candidates = [
        ("QoL Unknown", plugins / "QoL Unknown.dll", args.disable_qol),
        ("Together", plugins / "Together/CasualtiesMP.dll", args.disable_together),
    ]
    renamed: list[tuple[str, Path, Path]] = []
    process: subprocess.Popen[Any] | None = None
    try:
        for label, path, disabled in candidates:
            if not disabled:
                continue
            if not path.is_file():
                print(f"Warning: {label} plugin is missing; leaving files untouched.")
                continue
            backup = Path(str(path) + ".disabled")
            if backup.exists():
                backup = Path(f"{path}.disabled-run-{os.getpid()}-{time.time_ns()}")
            path.rename(backup)
            renamed.append((label, path, backup))
            print(f"Disabled {label} for this game run.")

        launch_time = time.time()
        game_args = args.game_arguments
        if game_args and game_args[0] == "--":
            game_args = game_args[1:]
        process = launch_game(game, game_args)
        print(f"Started Casualties: Unknown (launcher PID {process.pid}).")
        if renamed:
            deadline = time.monotonic() + args.startup_timeout_seconds
            ready = False
            while time.monotonic() < deadline and child_alive(process):
                if log_path.is_file() and log_path.stat().st_mtime >= launch_time:
                    try:
                        if "Chainloader startup complete" in log_path.read_text(
                                encoding="utf-8", errors="replace"):
                            ready = True
                            break
                    except OSError:
                        pass
                time.sleep(1)
            if ready:
                print("BepInEx finished loading plugins; restoring renamed DLLs.")
            elif child_alive(process):
                print("Warning: BepInEx startup was not confirmed; waiting for game exit.")
                process.wait()
    finally:
        for label, original, backup in renamed:
            if backup.exists():
                if original.exists():
                    fail(f"Cannot restore {label}: both '{original}' and '{backup}' exist.")
                backup.rename(original)
                print(f"Restored {label} DLL.")
    if args.pass_thru and process:
        print(process.pid)
    elif args.window_style != "normal":
        print(f"Warning: --window-style={args.window_style} is not applied by Proton.")


SCENARIOS: dict[str, dict[str, Any]] = {
    "TestCraftWithQoL": {"scenario": "tutorial-craft-glowfruit-biochem"},
    "TestCraftWithoutQoL": {"scenario": "tutorial-craft-glowfruit-biochem", "disable_qol": True},
    "RunNonSteamHostClientBottleCapsLiquidTransferScenario": {
        "scenario": "nonsteam-host-client-bottle-caps-liquid-transfer",
        "host_client": True, "caps": True, "update_budget": 300 * UPDATES_PER_SECOND},
    "RunNonSteamHostClientCerealCraftWithoutQoLScenario": {
        "scenario": "nonsteam-host-client-cereal-craft-without-qol",
        "host_client": True, "cereal": True, "disable_qol": True,
        "update_budget": 1000 * UPDATES_PER_SECOND},
    "RunNonSteamHostClientCerealCraftWithPowderedMilkAndWaterScenario": {
        "scenario": "nonsteam-host-client-cereal-craft-qol-intermediate",
        "host_client": True, "cereal": True, "update_budget": 1000 * UPDATES_PER_SECOND},
    "RunNonSteamHostClientCraftScenario": {
        "scenario": "nonsteam-host-client-craft-glowfruit-biochem",
        "host_client": True, "update_budget": 300 * UPDATES_PER_SECOND},
    "RunNonSteamHostClientGroundGlowfruitDeletionScenario": {
        "scenario": "nonsteam-host-client-ground-glowfruit-deleted",
        "host_client": True, "expected_no_craft": True,
        "update_budget": 300 * UPDATES_PER_SECOND},
    "RunNonSteamHostCraftingDisabledScenario": {
        "scenario": "nonsteam-host-crafting-disabled", "nonsteam_host": True,
        "disable_qol": True},
    "RunNonSteamHostCraftScenario": {
        "scenario": "nonsteam-host-craft-glowfruit-biochem", "nonsteam_host": True},
    "RunNonSteamHostMultiGlowfruitCraftScenario": {
        "scenario": "nonsteam-host-craft-multiple-glowfruit-tempcontainer-biochem",
        "nonsteam_host": True},
    "RunNonSteamHostMultiGlowfruitCraftWithoutQoLScenario": {
        "scenario": "nonsteam-host-multi-glowfruit-no-qol",
        "nonsteam_host": True, "disable_qol": True},
    "RunTutorialBottleCapsLiquidTransferScenario": {
        "scenario": "tutorial-bottle-caps-liquid-transfer", "caps": True,
        "update_budget": 300 * UPDATES_PER_SECOND},
    "RunTutorialCerealCraftWithoutQoLScenario": {
        "scenario": "tutorial-cereal-craft-without-qol", "disable_qol": True,
        "update_budget": 1000 * UPDATES_PER_SECOND},
    "RunTutorialCerealCraftWithPowderedMilkAndWaterScenario": {
        "scenario": "tutorial-cereal-craft-qol-intermediate",
        "update_budget": 1000 * UPDATES_PER_SECOND},
    "RunTutorialGroundGlowfruitDeletionScenario": {
        "scenario": "tutorial-ground-glowfruit-deleted", "ground_deletion": True},
    "RunTutorialGlowfruitClickPositionScenario": {
        "scenario": GLOWFRUIT_CLICK_POSITION_SCENARIO},
    "RunTutorialLiquidDrainScenario": {"scenario": "tutorial-liquid-drain-transfer"},
    "RunTutorialLiquidReceiverDeletionScenario": {"scenario": "tutorial-liquid-receiver-deletion"},
    "RunTutorialLiquidSourceDeletionScenario": {"scenario": "tutorial-liquid-source-deletion"},
    "RunTutorialMultiGlowfruitCraftScenario": {
        "scenario": "tutorial-multi-glowfruit-tempcontainer-biochem", "multi_glowfruit": True},
    "RunTutorialGlowfruitMinigameFullscreenTest": {
        "scenario": "tutorial-glowfruit-minigames-fullscreen", "multi_glowfruit": True,
        "disable_external_mods": True, "fullscreen": True},
}


def do_deploy(argv: list[str], debug: bool) -> None:
    parser = argparse.ArgumentParser(description="Build and install the mod into the mounted game folder.")
    parser.add_argument("--game-path")
    args = parser.parse_args(argv)
    game = game_path(args.game_path)
    run(["bash", str(ROOT / "build-shader-bundle.sh")], cwd=ROOT)
    build_args = [
        "dotnet", "build", str(ROOT / "RealisticLiquidTransfer.csproj"),
        "--configuration", "Release", "--nologo", f"-p:GamePath={game}",
        f"-p:EnableDebugLogging={'true' if debug else 'false'}",
    ]
    run(build_args, cwd=ROOT)
    built = ROOT / "bin/Release/net48/RealisticLiquidTransfer.dll"
    if not built.is_file():
        fail(f"Build succeeded but output was not produced: {built}")
    plugins = game / "BepInEx/plugins"
    plugins.mkdir(parents=True, exist_ok=True)
    destination = plugins / "RealisticLiquidTransfer.dll"
    shutil.copy2(built, destination)
    print(f"Built and installed: {destination}")
    if debug:
        print(f"Debug logs: {game / 'BepInEx/LogOutput/RealisticLiquidTransfer-debug-*.log'}")


def proton_prefix() -> Path:
    _, prefix, _ = proton_runtime()
    return prefix / "pfx"


def settings_file() -> Path | None:
    prefix = proton_prefix()
    candidates = list(prefix.glob("drive_c/users/*/AppData/LocalLow/Orsoniks/CasualtiesUnknown/settings.json"))
    return candidates[0] if candidates else None


def set_display_mode_for_test(path: Path, fullscreen: bool) -> None:
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    settings = [("fullscreen", fullscreen)]
    if not fullscreen:
        settings.extend((("reswidth", 1024), ("resheight", 640)))
    for name, value in settings:
        matches = [item for item in data if item.get("name") == name]
        if len(matches) != 1:
            fail(f"Expected one '{name}' preference in '{path}', found {len(matches)}.")
        matches[0]["value"] = value
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    if fullscreen:
        print("Set the saved game display mode to fullscreen for the test.")
    else:
        print("Set the saved game display mode to a 1024x640 window for the test.")


def game_processes() -> list[int]:
    found: list[int] = []
    for entry in Path("/proc").iterdir():
        if not entry.name.isdigit():
            continue
        try:
            process_state = (entry / "stat").read_text(encoding="ascii").rsplit(")", 1)[1]
            if process_state.lstrip().startswith("Z"):
                continue
            command = (entry / "cmdline").read_bytes().replace(b"\0", b" ").decode(errors="ignore")
        except OSError:
            continue
        if "CasualtiesUnknown.exe" in command:
            found.append(int(entry.name))
    return found


def find_run_log(scenario: str, started: float, excluded: set[Path] | None = None) -> Path | None:
    excluded = excluded or set()
    root = settings_file()
    if not root:
        return None
    runs = root.parent / "InGameTestRecorder/Runs"
    candidates = [
        path for path in runs.glob(f"{scenario}-*.log")
        if path not in excluded and path.stat().st_mtime >= started
    ] if runs.is_dir() else []
    return min(candidates, key=lambda path: path.stat().st_mtime_ns) if candidates else None


def newest_debug_log(game: Path, started: float) -> Path | None:
    root = game / "BepInEx/LogOutput"
    return newest([path for path in root.glob("RealisticLiquidTransfer-debug-*.log")
                   if path.is_file() and path.stat().st_mtime >= started]) if root.is_dir() else None


def build_test_binaries(game: Path) -> None:
    run([
        "dotnet", "build", str(ROOT / "RealisticLiquidTransfer.csproj"),
        "-c", "Release", f"-p:GamePath={game}", "-p:EnableDebugLogging=true",
    ], cwd=ROOT)
    run([
        "dotnet", "build", str(RECORDER / "InGameTestRecorder.csproj"),
        "-c", "Release", f"-p:GamePath={game}",
    ], cwd=ROOT)


def scenario_parser(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Run an in-game recorder scenario under Steam Proton.")
    parser.add_argument("--game-path")
    parser.add_argument("--scenario-name", default="tutorial-craft-glowfruit-biochem")
    parser.add_argument("--scenario-update-budget", type=int,
                        help="Maximum Unity frame updates before the replay fails.")
    parser.add_argument("--scenario-timeout-seconds", type=int, dest="legacy_timeout_seconds",
                        help=argparse.SUPPRESS)
    parser.add_argument("--non-steam-host", action="store_true")
    parser.add_argument("--host-client", action="store_true")
    parser.add_argument("--expected-no-craft", action="store_true")
    parser.add_argument("--tutorial-multi-glowfruit", action="store_true")
    parser.add_argument("--tutorial-ground-glowfruit-deletion", action="store_true")
    parser.add_argument("--enable-bottles-now-with-caps", action="store_true")
    parser.add_argument("--cereal-craft", action="store_true")
    parser.add_argument("--disable-qol", action="store_true")
    args = parser.parse_args(argv)
    if args.scenario_update_budget is not None and args.legacy_timeout_seconds is not None:
        fail("Use only one of --scenario-update-budget or --scenario-timeout-seconds.")
    args.update_budget = args.scenario_update_budget
    if args.update_budget is None:
        args.update_budget = (
            args.legacy_timeout_seconds * UPDATES_PER_SECOND
            if args.legacy_timeout_seconds is not None
            else DEFAULT_UPDATE_BUDGET)
    return args


def scenario_from_wrapper(wrapper: str, argv: list[str]) -> None:
    if wrapper not in SCENARIOS:
        fail(f"Unknown scenario wrapper: {wrapper}")
    config = dict(SCENARIOS[wrapper])
    parser = argparse.ArgumentParser(description=f"Run {wrapper}.")
    parser.add_argument("--game-path")
    parser.add_argument("--scenario-update-budget", type=int,
                        help="Maximum Unity frame updates before the replay fails.")
    parser.add_argument("--scenario-timeout-seconds", type=int, dest="legacy_timeout_seconds",
                        help=argparse.SUPPRESS)
    parser.add_argument("--disable-qol", action="store_true")
    args = parser.parse_args(argv)
    if args.scenario_update_budget is not None and args.legacy_timeout_seconds is not None:
        fail("Use only one of --scenario-update-budget or --scenario-timeout-seconds.")
    configured_budget = int(config.get("update_budget", DEFAULT_UPDATE_BUDGET))
    config["game_path"] = args.game_path
    config["update_budget"] = args.scenario_update_budget
    if config["update_budget"] is None:
        config["update_budget"] = (
            args.legacy_timeout_seconds * UPDATES_PER_SECOND
            if args.legacy_timeout_seconds is not None
            else configured_budget)
    config["disable_qol"] = bool(config.get("disable_qol")) or args.disable_qol
    run_craft(config)


def show_glowfruit_click_position_result(scenario: str, started: float) -> None:
    if scenario != GLOWFRUIT_CLICK_POSITION_SCENARIO:
        return
    run_log = find_run_log(scenario, started)
    if not run_log:
        print("Glowfruit position trace log was not found in the Proton prefix.")
        return

    try:
        lines = run_log.read_text(encoding="utf-8", errors="replace").splitlines()
    except OSError as exception:
        print(f"Could not read Glowfruit position/outcome log: {exception}")
        return
    trace_lines = [line for line in lines if "GLOWFRUIT_POSITION phase=" in line]
    print(f"Glowfruit position/outcome log: {run_log}")
    print(f"Glowfruit position samples: {len(trace_lines)}")
    phase_samples = {
        phase: [line for line in trace_lines if f"phase={phase} " in line]
        for phase in ("before-grab", "after-grab", "after-clicks")
    }
    if any(len(samples) != 1 for samples in phase_samples.values()):
        fail("Glowfruit click scenario must record one position before, after the grab, "
             "and after all clicks.")
    for phase, samples in phase_samples.items():
        print(f"Position {phase}: {samples[0]}")
    click_lines = [line for line in lines if "GLOWFRUIT_CLICK index=" in line]
    if len(click_lines) != 30:
        fail(f"Glowfruit click scenario sent {len(click_lines)} clicks; expected 30.")
    if not any("GLOWFRUIT_HAND_STABLE " in line for line in lines):
        fail("Glowfruit click scenario did not confirm a stable hand position.")
    for line in lines:
        if any(marker in line for marker in (
                "GLOWFRUIT_HAND_STABLE ",
                "GLOWFRUIT_CLICK_SUMMARY ",
                "Captured Glowfruit outcomes:",
                "Verified Glowfruit craft results:",
                "RESULT=")):
            print(line)


def run_craft(config: dict[str, Any]) -> None:
    game = game_path(config.get("game_path"))
    scenario = config.get("scenario", "tutorial-craft-glowfruit-biochem")
    update_budget = int(config.get("update_budget", DEFAULT_UPDATE_BUDGET))
    if not 60 <= update_budget <= 10_000_000:
        fail("--scenario-update-budget must be between 60 and 10000000.")
    if not re.fullmatch(r"[a-z0-9][a-z0-9-]*", scenario):
        fail(f"Invalid scenario name: {scenario}")
    nonsteam_host = bool(config.get("nonsteam_host"))
    host_client = bool(config.get("host_client"))
    expected_no_craft = bool(config.get("expected_no_craft"))
    caps = bool(config.get("caps"))
    cereal = bool(config.get("cereal"))
    disable_qol = bool(config.get("disable_qol"))
    disable_external_mods = bool(config.get("disable_external_mods"))
    fullscreen = bool(config.get("fullscreen"))
    if config.get("multi_glowfruit") and (nonsteam_host or host_client):
        fail("The local tutorial multi-fruit scenario cannot be combined with multiplayer.")
    if config.get("ground_deletion") and (nonsteam_host or host_client or config.get("multi_glowfruit")):
        fail("The local ground-fruit deletion scenario cannot be combined with other launch modes.")
    if caps and nonsteam_host:
        fail("The Bottles Now With Caps scenario cannot use non-Steam host-only mode.")
    if disable_external_mods and (nonsteam_host or host_client):
        fail("External mods cannot be disabled for a multiplayer launch.")
    if (expected_no_craft or cereal) and not host_client:
        fail("This scenario option requires the host/client runner.")
    if cereal and scenario not in {
        "nonsteam-host-client-cereal-craft-without-qol",
        "nonsteam-host-client-cereal-craft-qol-intermediate",
    }:
        fail("CerealCraft requires one of the registered host/client cereal scenarios.")

    exe = game / "CasualtiesUnknown.exe"
    plugins = game / "BepInEx/plugins"
    config_root = game / "BepInEx/config"
    scenario_root = config_root / "InGameTestRecorder/Scenarios"
    scenario_root_was_present = scenario_root.is_dir()
    scenario_file = scenario_root / f"{scenario}.csv"
    cfg_file = config_root / "com.liquidtransfer.ingametestrecorder.cfg"
    main_log = game / "BepInEx/LogOutput.log"
    debug_root = game / "BepInEx/LogOutput"
    scenario_source = RECORDER / "Scenarios" / f"{scenario}.csv"
    rlt_plugin = plugins / "RealisticLiquidTransfer.dll"
    recorder_plugin = plugins / "InGameTestRecorder.dll"
    saved_settings = settings_file()
    rlt_build = ROOT / "bin/Release/net48/RealisticLiquidTransfer.dll"
    recorder_build = RECORDER / "bin/Release/net48/InGameTestRecorder.dll"
    caps_source = game / "BepInEx/BottlesNowWithCaps.dll"
    caps_plugin = plugins / "BottlesNowWithCaps.dll"
    caps_cfg = config_root / "BottlesNowWithCaps.cfg"
    if not exe.is_file():
        fail(f"Game executable not found: {exe}")
    if not plugins.is_dir():
        fail(f"BepInEx plugin directory not found: {plugins}")
    if not scenario_source.is_file():
        fail(f"Crafting scenario not found: {scenario_source}")
    if caps and not caps_source.is_file():
        fail(f"Bottles Now With Caps DLL was not found at: {caps_source}")
    active = game_processes()
    if active:
        fail(f"Close Casualties: Unknown before running a crafting test (PIDs: {active}).")

    modified = [rlt_plugin, recorder_plugin, cfg_file, main_log, scenario_file]
    if caps:
        modified.extend((caps_plugin, caps_cfg))
    if saved_settings:
        modified.append(saved_settings)
    existed = {path: path.is_file() for path in modified}
    backup_dir = Path(tempfile.mkdtemp(prefix="rlt-craft-test-"))
    prior_debug = set(debug_root.glob("RealisticLiquidTransfer-debug-*.log")) if debug_root.is_dir() else set()
    processes: dict[str, subprocess.Popen[Any]] = {}
    client_game: Path | None = None
    started = time.time()
    run_dir: Path | None = None
    client_signal: Path | None = None
    host_signal: Path | None = None
    result: str | None = None
    run_logs: dict[str, Path | None] = {"host": None, "client": None}
    backups: dict[Path, Path] = {}
    installation_modified = False
    debug_build_attempted = True

    try:
        run(["dotnet", "--version"])
        build_test_binaries(game)
        if not rlt_build.is_file() or not recorder_build.is_file():
            fail("Required test DLLs were not produced by the build.")
        for path in modified:
            if existed[path]:
                backup_path = backup_dir / f"{modified.index(path)}-{path.name}"
                shutil.copy2(path, backup_path)
                backups[path] = backup_path
        installation_modified = True
        scenario_root.mkdir(parents=True, exist_ok=True)
        shutil.copy2(rlt_build, rlt_plugin)
        shutil.copy2(recorder_build, recorder_plugin)
        shutil.copy2(scenario_source, scenario_file)
        if caps:
            shutil.copy2(caps_source, caps_plugin)
            caps_cfg.write_text(
                "[General]\nEnableMod = true\nAutoSealNewContainers = true\n\n"
                "[Inventory]\nFullInventoryCapBehavior = WarnAndKeepSealed\n\n"
                "[Diagnostics]\nEnableDebugLogging = true\n",
                encoding="utf-8",
            )
        if existed[cfg_file]:
            text = cfg_file.read_text(encoding="utf-8", errors="replace")
            text, count = re.subn(r"(?m)^Auto Run Scenario =.*$",
                                  f"Auto Run Scenario = {scenario}", text)
            if count == 0:
                text = text.rstrip() + f"\n[Playback]\nAuto Run Scenario = {scenario}\n"
        else:
            text = f"[Playback]\nAuto Run Scenario = {scenario}\n"
        cfg_file.write_text(text, encoding="utf-8")
        if saved_settings:
            set_display_mode_for_test(saved_settings, fullscreen)

        if host_client:
            stamp = dt.datetime.now().strftime("%Y%m%d-%H%M%S-%f")[:-3]
            run_dir = ROOT / "obj/liquid-multiplayer-scenarios" / f"host-client-{stamp}"
            run_dir.mkdir(parents=True)
            client_signal = run_dir / "shutdown-client.signal"
            host_signal = run_dir / "shutdown-host.signal"
            host_log = run_dir / "host-unity.log"
            client_log = run_dir / "client-unity.log"
            client_game = run_dir / "client-game"
            client_game.mkdir()
            for entry in game.iterdir():
                if entry.name == "steam_appid.txt" or entry.name.startswith("preloader_"):
                    continue
                if entry.is_file():
                    shutil.copy2(entry, client_game / entry.name)
            shutil.copytree(game / "BepInEx", client_game / "BepInEx", dirs_exist_ok=True)
            for dirname in ("CasualtiesUnknown_Data", "MonoBleedingEdge"):
                os.symlink(game / dirname, client_game / dirname, target_is_directory=True)
            host_args = [
                "-screen-fullscreen", "0", "-screen-width", "640", "-screen-height", "360",
                "-screen-position", "0", "0", "-logFile", str(host_log),
                "--mp-ip-port", "127.0.0.1:7790", "--mp-setname", "RLT_Host",
                "--mp-setrule", "LateJoinAllowed", "1", "--mp-starthost",
                "--mp-immidiate-start", "--mp-nosteam", "--mp-verbose",
            ]
            host_env = {"RLT_HOST_CLIENT_SHUTDOWN_SIGNAL": str(host_signal)}
            processes["host"] = launch_scenario_game(game, host_args, host_env, disable_qol)
            host_run = wait_scenario_log(
                scenario, started, min(update_budget, 90 * UPDATES_PER_SECOND),
                processes["host"], main_log)
            if not host_run:
                fail("Host did not become ready for a client within its Unity update budget.")
            if "RESULT=FAIL" in host_run.read_text(encoding="utf-8", errors="replace"):
                fail(f"Host scenario failed before client launch; see {host_run}")
            ready_text = host_run.read_text(encoding="utf-8", errors="replace")
            if not any(marker in ready_text for marker in (
                    "WAITING_FOR=client join readiness",
                    "WAITING_FOR=non-Steam host/client gameplay",
                    "Scenario verified the non-Steam host/client session has two players")):
                fail(f"Host log did not report client readiness: {host_run}")
            client_args = [
                "-screen-fullscreen", "0", "-screen-width", "640", "-screen-height", "360",
                "-screen-position", "660", "0", "-logFile", str(client_log),
                "--mp-ip-port", "127.0.0.1:7790", "--mp-setname", "RLT_Client",
                "--mp-immidiate-start", "--mp-startclient", "--mp-nosteam", "--mp-verbose",
            ]
            processes["client"] = launch_scenario_game(
                client_game, client_args, {"RLT_HOST_CLIENT_SHUTDOWN_SIGNAL": str(client_signal)}, disable_qol)
            run_logs["host"] = host_run
            excluded = {host_run}
            client_main_log = client_game / "BepInEx/LogOutput.log"
            run_logs["client"] = wait_scenario_log(
                scenario, started, update_budget, processes["client"], client_main_log, excluded)
            result = monitor_host_client(
                scenario, update_budget, processes, run_logs, client_game,
                started, expected_no_craft or caps or cereal, game,
                {"host": main_log, "client": client_main_log})
            if result == "completed":
                client_signal.write_text("Both peers passed; client may exit.\n", encoding="utf-8")
                if not wait_exit(processes["client"], 30):
                    result = "client did not exit after coordinated shutdown"
                else:
                    host_signal.write_text("Client exited; host may exit.\n", encoding="utf-8")
                    if not wait_exit(processes["host"], 30):
                        result = "host did not exit after coordinated shutdown"
        else:
            if nonsteam_host:
                game_args = [
                    "--mp-setname", "RLT_Host",
                    "--mp-setrule", "LateJoinAllowed", "1",
                    "--mp-starthost", "--mp-immidiate-start", "--mp-nosteam",
                ]
                if scenario != "nonsteam-host-crafting-disabled":
                    game_args.append("--mp-setstarttutorial")
            elif config.get("multi_glowfruit"):
                game_args = ["--rlt-multi-glowfruit"]
            elif config.get("ground_deletion"):
                game_args = ["--rlt-ground-glowfruit-deletion"]
            else:
                game_args = []
            if not host_client:
                display_args = (["-screen-fullscreen", "1"] if fullscreen else [
                    "-screen-fullscreen", "0", "-screen-width", "1024", "-screen-height", "640",
                ])
                game_args = [*display_args, *game_args]
            started = time.time()
            processes["game"] = launch_scenario_game(
                game, game_args, None, disable_qol, disable_together=not nonsteam_host,
                disable_external_mods=disable_external_mods)
            result = monitor_single(
                scenario, update_budget, processes["game"], main_log, started)

        if result != "completed":
            fail(f"Crafting scenario did not complete successfully ({result}).")
        print(f"Crafting scenario ({'host/client' if host_client else 'single-player'}): completed.")
        if run_dir:
            print(f"Host/client run logs: {run_dir}")
        else:
            show_relevant_logs(main_log, newest_debug_log(game, started))
            show_glowfruit_click_position_result(scenario, started)
    finally:
        all_stopped = True
        if host_client and result == "completed" and client_signal and host_signal:
            if not client_signal.exists():
                client_signal.write_text("Shutdown requested.\n", encoding="utf-8")
            if not wait_exit(processes.get("client"), 30):
                all_stopped = False
            else:
                host_signal.write_text("Shutdown requested.\n", encoding="utf-8")
                if not wait_exit(processes.get("host"), 30):
                    all_stopped = False
        else:
            for process in reversed(list(processes.values())):
                if result == "completed":
                    all_stopped = wait_exit(process, 30) and all_stopped
                else:
                    all_stopped = stop_process(process) and all_stopped

        if host_client and run_dir:
            copy_host_logs(run_dir, run_logs, debug_root, client_game, started,
                           result or "unknown", scenario, processes)
        if client_game and client_game.exists() and all_stopped:
            try:
                for name in ("CasualtiesUnknown_Data", "MonoBleedingEdge"):
                    path = client_game / name
                    if path.is_symlink():
                        path.unlink()
                shutil.rmtree(client_game)
            except OSError as exc:
                print(f"Could not remove temporary client game root {client_game}: {exc}", file=sys.stderr)

        if not all_stopped:
            print(f"Game is still running; installed test files and backups were retained in {backup_dir}.",
                  file=sys.stderr)
        else:
            if installation_modified:
                for path in modified:
                    if path in backups:
                        path.parent.mkdir(parents=True, exist_ok=True)
                        shutil.copy2(backups[path], path)
                    elif path.exists():
                        path.unlink()
                if not scenario_root_was_present and scenario_root.exists() and not any(scenario_root.iterdir()):
                    scenario_root.rmdir()
                for path in (debug_root.glob("RealisticLiquidTransfer-debug-*.log")
                             if debug_root.is_dir() else []):
                    if path not in prior_debug and path.is_file():
                        path.unlink()
            if debug_build_attempted:
                try:
                    run(["dotnet", "build", str(ROOT / "RealisticLiquidTransfer.csproj"),
                         "-c", "Release", f"-p:GamePath={game}", "-p:EnableDebugLogging=false"],
                        cwd=ROOT)
                except SystemExit as exc:
                    print(f"Could not restore the normal Release build (exit {exc.code}).", file=sys.stderr)
            shutil.rmtree(backup_dir, ignore_errors=True)


def read_update_counts(path: Path | None) -> list[int]:
    if path is None or not path.is_file():
        return []
    try:
        text = path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return []
    return [int(value) for value in UPDATE_COUNT_PATTERN.findall(text)]


def wait_scenario_log(scenario: str, started: float, update_budget: int,
                      process: subprocess.Popen[Any] | None, update_log: Path,
                      excluded: set[Path] | None = None) -> Path | None:
    start_frame: int | None = None
    last_frame: int | None = None
    last_update_at = time.monotonic()
    while True:
        path = find_run_log(scenario, started, excluded)
        if path:
            return path
        if process and not child_alive(process):
            return None
        counts = read_update_counts(update_log)
        if counts:
            if start_frame is None:
                start_frame = counts[0]
            current_frame = counts[-1]
            if last_frame is None or current_frame > last_frame:
                last_frame = current_frame
                last_update_at = time.monotonic()
            if current_frame - start_frame >= update_budget:
                return None
        if time.monotonic() - last_update_at >= UNRESPONSIVE_GAME_STALL_SECONDS:
            return None
        time.sleep(0.25)


def monitor_single(scenario: str, update_budget: int, process: subprocess.Popen[Any],
                   main_log: Path, started: float) -> str:
    saw_start = False
    start_frame: int | None = None
    last_frame: int | None = None
    last_update_at = time.monotonic()
    while child_alive(process):
        try:
            text = main_log.read_text(encoding="utf-8", errors="replace") if main_log.exists() else ""
        except OSError:
            text = ""
        run_path = find_run_log(scenario, started)
        try:
            run_text = run_path.read_text(encoding="utf-8", errors="replace") if run_path else ""
        except OSError:
            run_text = ""
        saw_start |= f"Starting configured scenario '{scenario}'" in text
        if "RESULT=PASS" in run_text:
            return "completed"
        if "RESULT=FAIL" in run_text:
            return "failed"
        if saw_start and ("Replay completed:" in text or
                          f"Scenario '{scenario}' passed; exiting the game." in text):
            return "completed"
        if saw_start and "Replay failed:" in text:
            return "failed"
        count_path = run_path if run_path else main_log
        counts = read_update_counts(count_path)
        if counts:
            current_start = counts[0]
            if start_frame is None or count_path == run_path and start_frame != current_start:
                start_frame = current_start
                last_frame = None
            current_frame = counts[-1]
            if last_frame is None or current_frame > last_frame:
                last_frame = current_frame
                last_update_at = time.monotonic()
            if current_frame - start_frame >= update_budget:
                return (f"update budget exceeded ({current_frame - start_frame}/"
                        f"{update_budget} Unity updates)")
        if time.monotonic() - last_update_at >= UNRESPONSIVE_GAME_STALL_SECONDS:
            return (f"game update count stopped advancing for "
                    f"{UNRESPONSIVE_GAME_STALL_SECONDS} seconds")
        time.sleep(1)
    try:
        text = main_log.read_text(encoding="utf-8", errors="replace")
    except OSError:
        text = ""
    run_path = find_run_log(scenario, started)
    try:
        run_text = run_path.read_text(encoding="utf-8", errors="replace") if run_path else ""
    except OSError:
        run_text = ""
    if "RESULT=PASS" in run_text:
        return "completed"
    if "RESULT=FAIL" in run_text:
        return "failed"
    if saw_start and ("Replay completed:" in text or
                      f"Scenario '{scenario}' passed; exiting the game." in text):
        return "completed"
    if saw_start and "Replay failed:" in text:
        return "failed"
    return "game exited without a terminal replay result"


def wait_exit(process: subprocess.Popen[Any] | None, timeout: int) -> bool:
    if process is None:
        return True
    try:
        process.wait(timeout=timeout)
        return True
    except subprocess.TimeoutExpired:
        return stop_process(process, timeout=10)


def monitor_host_client(scenario: str, update_budget: int,
                        processes: dict[str, subprocess.Popen[Any]],
                        logs: dict[str, Path | None], client_game: Path,
                        started: float, simple_pass: bool, host_game: Path,
                        update_logs: dict[str, Path]) -> str:
    results: dict[str, bool] = {}
    start_frames: dict[str, int] = {}
    last_frames: dict[str, int] = {}
    last_update_at = {"host": time.monotonic(), "client": time.monotonic()}
    pass_frames: dict[str, int] = {}
    while True:
        for role in ("host", "client"):
            path = logs.get(role)
            if path is None:
                path = find_run_log(scenario, started, {p for p in logs.values() if p})
                logs[role] = path
            if not path or not path.is_file():
                if not child_alive(processes.get(role)):
                    return f"{role} process exited before writing a scenario result"
                continue
            try:
                text = path.read_text(encoding="utf-8", errors="replace")
            except OSError:
                continue
            scenario_update_counts = read_update_counts(path)
            update_counts = read_update_counts(update_logs.get(role)) or scenario_update_counts
            if scenario_update_counts:
                start_frames.setdefault(role, scenario_update_counts[0])
            if update_counts:
                start_frames.setdefault(role, update_counts[0])
                current_frame = update_counts[-1]
                if last_frames.get(role) != current_frame:
                    last_frames[role] = current_frame
                    last_update_at[role] = time.monotonic()
                if current_frame - start_frames[role] >= update_budget:
                    return (f"{role} exceeded the update budget "
                            f"({current_frame - start_frames[role]}/{update_budget} Unity updates)")
            elif time.monotonic() - last_update_at[role] >= UNRESPONSIVE_GAME_STALL_SECONDS:
                return f"{role} produced no Unity update count for {UNRESPONSIVE_GAME_STALL_SECONDS} seconds"
            if time.monotonic() - last_update_at[role] >= UNRESPONSIVE_GAME_STALL_SECONDS:
                return f"{role} Unity update count stopped advancing"
            if "RESULT=FAIL" in text:
                return f"{role} replay failed; see {path}"
            if "RESULT=PASS" in text:
                if simple_pass:
                    results[role] = True
                else:
                    log = newest_debug_log(client_game if role == "client" else host_game, started)
                    route = f"route={role.title()}"
                    if log and route in log.read_text(encoding="utf-8", errors="replace"):
                        results[role] = True
                    else:
                        pass_frames.setdefault(role, last_frames.get(role, 0))
                        if last_frames.get(role, 0) - pass_frames[role] >= 300:
                            return f"{role} replay passed without a completed Glowfruit result"
            elif not child_alive(processes.get(role)):
                return f"{role} process exited without a terminal replay result"
        if all(results.get(role) for role in ("host", "client")):
            return "completed"
        time.sleep(0.25)


def copy_host_logs(run_dir: Path, logs: dict[str, Path | None], debug_root: Path,
                   client_game: Path | None, started: float, result: str,
                   scenario: str, processes: dict[str, subprocess.Popen[Any]]) -> None:
    for role in ("host", "client"):
        scenario_log = logs.get(role)
        if scenario_log and scenario_log.is_file():
            shutil.copy2(scenario_log, run_dir / f"{role}-scenario.log")
        game_root = debug_root.parent.parent if role == "host" else client_game
        log = newest_debug_log(game_root, started) if game_root else None
        if log:
            shutil.copy2(log, run_dir / f"{role}-liquid.log")
    summary = [
        f"Scenario: {scenario}",
        f"Host PID: {processes['host'].pid if 'host' in processes else ''}",
        f"Client PID: {processes['client'].pid if 'client' in processes else ''}",
        f"Result: {result}",
        f"Host scenario log: {run_dir / 'host-scenario.log'}",
        f"Host liquid log: {run_dir / 'host-liquid.log'}",
        f"Host Unity log: {run_dir / 'host-unity.log'}",
        f"Client scenario log: {run_dir / 'client-scenario.log'}",
        f"Client liquid log: {run_dir / 'client-liquid.log'}",
        f"Client Unity log: {run_dir / 'client-unity.log'}",
    ]
    (run_dir / "summary.txt").write_text("\n".join(summary) + "\n", encoding="utf-8")


def show_relevant_logs(main_log: Path, debug_log: Path | None) -> None:
    patterns = re.compile(
        r"Loading \[QoL Unknown|Loading \[Together|Bottles|Bottle Cap|Scenario selected|"
        r"Scenario positioned|Scenario started|Scenario verified|Started the actual liquid-transfer|"
        r"Minigame simulation moved|Verified authentic minigame commit|Liquid-(source|receiver) deletion|"
        r"Bottle.cap|non-Steam host|prepared Basic Training|equipped .*waterbottle|"
        r"equipped .*glowplantfruit|Minigame Start entered|Committing Glowfruit|"
        r"Committed cereal crafting|cereal.*(craft|output)|QoL consumed|powdered milk|"
        r"Glowfruit source|gameYield=|minigameLoss=|drained=|Replay completed|Replay failed|passed; exiting",
        re.IGNORECASE,
    )
    if main_log.is_file():
        print("Relevant game log:")
        for line in main_log.read_text(encoding="utf-8", errors="replace").splitlines():
            if patterns.search(line):
                print(line)
    if debug_log and debug_log.is_file():
        print(f"Liquid transfer trace: {debug_log}")
        for line in debug_log.read_text(encoding="utf-8", errors="replace").splitlines():
            if re.search(r"Committing Glowfruit|Committed cereal|cereal craft|powderedmilk|"
                         r"bowlofcereal|started=|spawned=|retained=|Aborted liquid-transfer commit|"
                         r"Escape finish commit|EndMinigame", line, re.I):
                print(line)


DIAGNOSTIC_SCENARIOS = [
    "water-bottle-single-drop",
    "water-oil-density-sorting",
    "water-oil-inverted-layer-swap-velocity",
    "water-bottle-stationary-250-drops",
    "drop-collision-assignment-groups",
    "container-pose-carries-drops",
    "wall-recovery-push",
    "water-bottle-full-downward-impact",
    "square-container-movement-retains-drops",
    "assigned-wall-side-reentry",
    "static-full-minibarrel-containment",
    "minibarrel-rises-under-outside-drop",
    "bottle-lowered-into-minibarrel-dual-membership",
    "syringe-lowered-into-partially-filled-minibarrel",
    "upright-barrel-up-bottle-source",
    "water-bottle-self-drain",
    "angled-cup-opening-dwell",
    "milk-container-sideways-opening-velocity",
    "slow-bottle-20-percent-into-barrel-liquid",
    "three-container-third-ownership-physics",
    "three-container-owner-accounting",
    "three-container-third-container-carry",
]
DIAGNOSTIC_CHOICES = DIAGNOSTIC_SCENARIOS[:12] + ["funnel-wall-single-drop"] + DIAGNOSTIC_SCENARIOS[12:]


def generated_sources(source_root: Path, destination: Path, filenames: list[str]) -> list[Path]:
    destination.mkdir(parents=True)
    generated: list[Path] = []
    for filename in filenames:
        source = (source_root / filename).read_text(encoding="utf-8")
        source = "#define LIQUID_TRANSFER_DIAGNOSTICS\n" + source
        source, count = re.subn(r"(?m)^namespace RealisticLiquidTransfer;",
                                "namespace RealisticLiquidTransfer\n{", source, count=1)
        if count != 1:
            fail(f"Could not convert file-scoped namespace in {filename}.")
        generated_file = destination / Path(filename).name
        generated_file.write_text(source.rstrip() + "\n}\n", encoding="utf-8")
        generated.append(generated_file)
    return generated


def cleanup_generated(directory: Path, generated: list[Path]) -> None:
    for path in generated:
        for candidate in (path, Path(str(path) + ".meta")):
            if candidate.is_file():
                candidate.unlink()
    meta = Path(str(directory) + ".meta")
    if meta.is_file():
        meta.unlink()
    if directory.is_dir() and not any(directory.iterdir()):
        directory.rmdir()


def unity_run_command(editor: Path, log: Path, extra: list[str]) -> list[str]:
    return [
        require_command("unity"), "run", str(UNITY_PROJECT), "--editor-path", str(editor),
        "--timeout", "300", "--log-file", str(log), "--no-tail", "--",
        "-nographics", *extra,
    ]


def diagnostics_run(argv: list[str]) -> None:
    parser = argparse.ArgumentParser(description="Run one or all headless liquid simulation scenarios.")
    choice = parser.add_mutually_exclusive_group(required=True)
    choice.add_argument("--scenario", choices=DIAGNOSTIC_CHOICES)
    choice.add_argument("--all", action="store_true")
    parser.add_argument("--unity-editor-path")
    args = parser.parse_args(argv)
    scenarios = DIAGNOSTIC_SCENARIOS if args.all else [args.scenario]
    editor = unity_editor(args.unity_editor_path)
    source_root = ROOT / "src"
    generated = UNITY_PROJECT / "Assets/Editor/HeadlessLiquidDiagnostics"
    profiling = UNITY_PROJECT / "Assets/Editor/HeadlessLiquidProfiling"
    profiling_meta = Path(str(profiling) + ".meta")
    output = ROOT / "obj/liquid-simulation-diagnostics"
    backup = output / "excluded-headless-liquid-profiling"
    history = DIAGNOSTICS / "test-history.md"
    if generated.exists():
        fail(f"Temporary Unity source directory already exists; inspect it first: {generated}")
    output.mkdir(parents=True, exist_ok=True)
    if (profiling.exists() or profiling_meta.exists()) and backup.exists():
        fail(f"Profiling source backup already exists; inspect it first: {backup}")
    profiling_saved = profiling.exists() or profiling_meta.exists()
    if profiling_saved:
        backup.mkdir(parents=True)
        if profiling.exists():
            shutil.move(str(profiling), str(backup / profiling.name))
        if profiling_meta.exists():
            shutil.move(str(profiling_meta), str(backup / profiling_meta.name))
    sources = [
        "LiquidSimulation.cs", "LiquidSimulation.Physics.cs", "LiquidSimulation.ContainerShape.cs",
        "LiquidSimulation.Geometry.cs", "LiquidSimulation.DensitySwaps.cs",
        "LiquidSimulation.ContainerModule.cs", "LiquidSimulation.GraphicsModule.cs",
        "LiquidSimulation.MultiContainer.cs", "LiquidSimulation.Debug.cs",
        "LiquidContainerLayout.cs", "FunnelGeometry.cs", "ContainerShapeCollision.cs",
        "LiquidDensityCatalog.cs", "ContainerBoundaryData.cs", "Generated/ContainerBoundaries.g.cs",
    ]
    generated_files: list[Path] = []
    passed: list[str] = []
    failed: list[str] = []
    started_at = dt.datetime.now().astimezone()
    commit = subprocess.run(["git", "-C", str(ROOT), "rev-parse", "HEAD"],
                            check=True, capture_output=True, text=True).stdout.strip()
    try:
        generated_files = generated_sources(source_root, generated, sources)
        runner_source = DIAGNOSTICS / "Runner.cs"
        runner = generated / "LiquidSimulationDiagnosticsRunner.cs"
        shutil.copy2(runner_source, runner)
        generated_files.append(runner)
        for scenario in scenarios:
            stamp = dt.datetime.now().strftime("%Y%m%d-%H%M%S-%f")[:-3]
            diagnostic = output / f"{scenario}-{stamp}.log"
            unity_log = output / f"{scenario}-{stamp}-unity.log"
            print(f"Running scenario: {scenario}")
            command = unity_run_command(editor, unity_log, [
                "-executeMethod", "RealisticLiquidTransfer.LiquidSimulationDiagnosticsRunner.Run",
                "-scenario", scenario, "-diagnosticLog", str(diagnostic),
                "-repositoryRoot", str(ROOT),
            ])
            code = run(command, check=False)
            content = diagnostic.read_text(encoding="utf-8", errors="replace") if diagnostic.is_file() else ""
            if code == 0 and re.search(r"(?m)^PASS:", content):
                passed.append(scenario)
                print(f"PASS: {scenario}")
            else:
                failed.append(scenario)
                print(f"FAIL: {scenario}; see {diagnostic} and {unity_log}")
        if args.all:
            lines = [
                f"## Test run: {started_at:%Y-%m-%d %H:%M:%S %z}", "",
                f"**Commit:** `{commit}`", "",
                "> The commit identifies repository HEAD when the run started; local changes may be present on top of it.",
                "", f"**Passed:** {len(passed)} of {len(scenarios)}", "",
                "### Passed scenarios", "",
            ]
            lines += [f"- {name}" for name in passed] or ["- None"]
            if failed:
                lines += ["", "### Failed scenarios", ""] + [f"- {name}" for name in failed]
            history.open("a", encoding="utf-8").write("\n".join(lines) + "\n\n")
            print(f"Full-suite history updated: {history}")
        if failed:
            fail(f"{len(failed)} scenario(s) failed; see their diagnostic logs.")
    finally:
        cleanup_generated(generated, generated_files)
        if profiling_saved:
            if profiling.exists() and any(profiling.iterdir()):
                fail(f"Unexpected profiling assets appeared during diagnostics: {profiling}")
            if profiling.exists():
                profiling.rmdir()
            if (backup / profiling.name).exists():
                shutil.move(str(backup / profiling.name), str(profiling))
            if (backup / profiling_meta.name).exists():
                shutil.move(str(backup / profiling_meta.name), str(profiling_meta))
            if backup.exists() and not any(backup.iterdir()):
                backup.rmdir()


def profile_scenario(kind: str, argv: list[str]) -> None:
    parser = argparse.ArgumentParser(description=f"Profile the {kind} liquid simulation scenario.")
    parser.add_argument("--unity-editor-path")
    parser.add_argument("--output-directory")
    if kind != "headless":
        parser.add_argument("--duration-seconds", type=int, default=3 if kind == "fast" else 1)
    args = parser.parse_args(argv)
    editor = unity_editor(args.unity_editor_path)
    result_dir = Path(args.output_directory).expanduser().resolve() if args.output_directory else ROOT / "obj/liquid-simulation-profiling"
    generated = UNITY_PROJECT / "Assets/Editor/HeadlessLiquidProfiling"
    if generated.exists():
        fail(f"Temporary Unity source directory already exists; inspect it first: {generated}")
    result_dir.mkdir(parents=True, exist_ok=True)
    stamp = dt.datetime.now().strftime("%Y%m%d-%H%M%S")
    if kind == "headless":
        scenario, drop_count, duration, updates = "water-bottle-200-drops-idle", 200, 1, 60
    elif kind == "fast":
        duration = args.duration_seconds
        if not 1 <= duration <= 60:
            fail("--duration-seconds must be between 1 and 60.")
        scenario, drop_count, updates = "empty-water-bottle-fast-drag-left", None, 60
    else:
        duration = args.duration_seconds
        if not 1 <= duration <= 60:
            fail("--duration-seconds must be between 1 and 60.")
        scenario, drop_count, updates = "water-bottle-200-drops-drag-left", 200, 60
    capture = result_dir / f"{scenario}-{stamp}.data.raw"
    diagnostic = result_dir / f"{scenario}-{stamp}-diagnostics.log"
    unity_log = result_dir / f"{scenario}-{stamp}-unity.log"
    report = result_dir / f"{scenario}-{stamp}-report.md"
    source_list = [
        "LiquidSimulation.cs", "LiquidSimulation.Physics.cs", "LiquidSimulation.ContainerShape.cs",
        "LiquidSimulation.Geometry.cs", "LiquidSimulation.DensitySwaps.cs",
        "LiquidSimulation.ContainerModule.cs", "LiquidSimulation.GraphicsModule.cs",
        "LiquidSimulation.Debug.cs", "LiquidContainerLayout.cs", "FunnelGeometry.cs",
        "ContainerShapeCollision.cs", "LiquidDensityCatalog.cs", "ContainerBoundaryData.cs",
        "Generated/ContainerBoundaries.g.cs",
    ]
    if kind != "headless":
        source_list.insert(7, "LiquidSimulation.MultiContainer.cs")
    generated_files: list[Path] = []
    try:
        generated_files = generated_sources(ROOT / "src", generated, source_list)
        runner_source = DIAGNOSTICS / "LiquidSimulationProfilerRunner.cs"
        runner = generated / runner_source.name
        shutil.copy2(runner_source, runner)
        generated_files.append(runner)
        extra = [
            "-executeMethod", "RealisticLiquidTransfer.LiquidSimulationProfilerRunner.Run",
            "-diagnosticLog", str(diagnostic), "-repositoryRoot", str(ROOT),
            "-profileCapture", str(capture),
        ]
        if kind == "fast":
            extra += ["-profiler-maxusedmemory", "2147483647", "-moveBottle", "-emptyBottle",
                      "-bottleMoveDistance", str(200 * duration), "-durationSeconds", str(duration)]
        elif kind == "moving":
            extra += ["-profiler-maxusedmemory", "2147483647", "-moveBottle",
                      "-bottleMoveDistance", "40", "-durationSeconds", str(duration)]
        if kind == "headless":
            print(f"Profiling {drop_count} bottle drops at rest for {duration} simulated second "
                  f"({updates} updates/sec).")
        elif kind == "fast":
            print(f"Profiling an empty bottle moving 200 units/sec for {duration} simulated seconds.")
        else:
            print(f"Profiling {drop_count} bottle drops moving 40 units over {duration} simulated second(s) "
                  f"({updates} updates/sec).")
        code = run(unity_run_command(editor, unity_log, extra), check=False)
        diagnostic_text = diagnostic.read_text(encoding="utf-8", errors="replace") if diagnostic.is_file() else ""
        if not re.search(r"(?m)^PASS:", diagnostic_text):
            fail(f"Profiling scenario did not pass; see {diagnostic} and {unity_log}.")
        captures = [capture]
        if duration > 1:
            stem = capture.name.removesuffix(".data.raw")
            captures = [result_dir / f"{stem}-segment-{index:03d}.data.raw"
                        for index in range(1, duration + 1)]
        for path in captures:
            if not path.is_file() or path.stat().st_size <= 0:
                fail(f"Unity did not create a non-empty profiler capture: {path}")
        if code:
            print(f"Warning: Unity exited with code {code} after writing PASS and profiler data.")
        run([sys.executable, str(ROOT / "tools/linux_scripts.py"), "unity-profiler-report",
             "--capture-path", *map(str, captures), "--output-path", str(report),
             "--mod-identifier", "LiquidSimulation.", "--unity-editor-path", str(editor)])
        print(f"Profiler capture(s): {', '.join(map(str, captures))}")
        print(f"Diagnostic log: {diagnostic}\nUnity log: {unity_log}\nReport: {report}")
    finally:
        cleanup_generated(generated, generated_files)


def analyze_mono(argv: list[str]) -> None:
    parser = argparse.ArgumentParser(description="Analyze a Mono profiler CSV capture.")
    parser.add_argument("--csv-path")
    parser.add_argument("--output-path")
    parser.add_argument("--mod-identifier", default="RealisticLiquidTransfer")
    parser.add_argument("--top-count", type=int, default=15)
    args = parser.parse_args(argv)
    if not 1 <= args.top_count <= 100:
        fail("--top-count must be between 1 and 100.")
    if args.csv_path:
        source = Path(args.csv_path).expanduser().resolve()
        if source.is_dir():
            fail(f"--csv-path must name a profiler CSV file, not a directory: {source}")
    else:
        game = game_path(None)
        captures = [path for path in game.glob("MonoProfilerOutput*.csv")
                    if re.fullmatch(r"MonoProfilerOutput_\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2}\.csv", path.name)]
        source = newest(captures)
        if not source:
            fail(f"No MonoProfilerOutput CSV found in '{game}'. Pass --csv-path.")
    with source.open(newline="", encoding="utf-8-sig") as file:
        reader = csv.DictReader(file)
        required = ["Thread", "Call count", "Method name", "Total runtime (ns)",
                    "Self runtime (ns)", "Total allocation (bytes)"]
        missing = [key for key in required if key not in (reader.fieldnames or [])]
        if missing:
            fail(f"Profiler CSV is missing required columns: {', '.join(missing)}")
        rows = list(reader)
    if not rows:
        fail(f"Profiler CSV is empty: {source}")
    matching = [row for row in rows if args.mod_identifier.lower() in row["Method name"].lower()]
    if not matching:
        fail(f"No methods containing '{args.mod_identifier}' were found in '{source}'.")
    details: list[dict[str, Any]] = []
    for row in matching:
        try:
            calls = int(row["Call count"])
            total = int(row["Total runtime (ns)"])
            self_ns = int(row["Self runtime (ns)"])
            allocated = int(row["Total allocation (bytes)"])
        except ValueError:
            fail(f"Invalid numeric profiler data for method '{row['Method name']}'.")
        details.append({
            "Thread": row["Thread"], "Method": row["Method name"], "Calls": calls,
            "TotalRuntimeMs": total / 1e6, "SelfRuntimeMs": self_ns / 1e6,
            "TotalAllocationBytes": allocated,
        })
    grouped: dict[str, list[dict[str, Any]]] = {}
    for row in details:
        grouped.setdefault(row["Method"], []).append(row)
    summaries = []
    total_self = sum(sum(row["SelfRuntimeMs"] for row in group) for group in grouped.values())
    for method, group in grouped.items():
        calls = sum(row["Calls"] for row in group)
        runtime = sum(row["TotalRuntimeMs"] for row in group)
        self_ms = sum(row["SelfRuntimeMs"] for row in group)
        allocated = sum(row["TotalAllocationBytes"] for row in group)
        summaries.append({
            "Method": method, "Calls": calls, "ThreadCount": len({row["Thread"] for row in group}),
            "TotalRuntimeMs": runtime, "SelfRuntimeMs": self_ms,
            "SelfSharePercent": self_ms * 100 / total_self if total_self else 0,
            "AverageTotalUsPerCall": runtime * 1000 / calls if calls else 0,
            "AverageSelfUsPerCall": self_ms * 1000 / calls if calls else 0,
            "TotalAllocationBytes": allocated,
            "AllocationBytesPerCall": allocated / calls if calls else 0,
        })
    output = Path(args.output_path).expanduser().resolve() if args.output_path else source.with_name(
        f"{source.stem}-{args.mod_identifier}-report.md")
    write_mono_report(source, output, details, summaries, matching, rows, args)


def write_csv(path: Path, fields: list[str], rows: list[dict[str, Any]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8-sig") as file:
        writer = csv.DictWriter(file, fieldnames=fields, extrasaction="ignore")
        writer.writeheader()
        writer.writerows(rows)


def escape_markdown_cell(value: Any) -> str:
    return str(value).replace("|", r"\|")


def write_mono_report(source: Path, output: Path, details: list[dict[str, Any]],
                      summaries: list[dict[str, Any]], matching: list[dict[str, str]],
                      rows: list[dict[str, str]], args: argparse.Namespace) -> None:
    output.parent.mkdir(parents=True, exist_ok=True)
    base = output.with_suffix("")
    method_csv, thread_csv = Path(f"{base}-methods.csv"), Path(f"{base}-threads.csv")
    method_fields = ["Method", "Calls", "ThreadCount", "SelfRuntimeMs", "SelfSharePercent",
                     "TotalRuntimeMs", "AverageSelfUsPerCall", "AverageTotalUsPerCall",
                     "TotalAllocationBytes", "AllocationBytesPerCall"]
    method_rows = sorted(summaries, key=lambda row: row["SelfRuntimeMs"], reverse=True)
    write_csv(method_csv, method_fields, method_rows)
    write_csv(thread_csv, list(details[0]), sorted(details,
                                                  key=lambda row: row["SelfRuntimeMs"],
                                                  reverse=True))
    total_self = sum(row["SelfRuntimeMs"] for row in summaries)
    lines = [
        f"# Mono profiler report: {args.mod_identifier}", "",
        f"- Capture: `{source}`", f"- CSV rows: {len(rows)}",
        f"- Matching mod rows: {len(matching)}",
        f"- Unique mod methods: {len(summaries)}",
        f"- Sum of exclusive self runtime: {total_self:.3f} ms",
        f"- Detailed files: `{method_csv}` and `{thread_csv}`", "",
        "## Hottest methods by self runtime", "",
        "| Rank | Method | Calls | Threads | Self ms | Share of mod self time | Inclusive ms | Avg self us/call | Allocated bytes |",
        "|---:|---|---:|---:|---:|---:|---:|---:|---:|",
    ]
    for rank, row in enumerate(method_rows[:args.top_count], 1):
        method = escape_markdown_cell(row["Method"])
        lines.append(
            f"| {rank} | {method} | {row['Calls']} | "
            f"{row['ThreadCount']} | {row['SelfRuntimeMs']:.3f} | "
            f"{row['SelfSharePercent']:.2f}% | {row['TotalRuntimeMs']:.3f} | "
            f"{row['AverageSelfUsPerCall']:.3f} | {row['TotalAllocationBytes']} |"
        )
    lines += [
        "", "## All methods", "",
        "Sorted by exclusive self runtime. Inclusive runtime includes called methods and overlaps between parent/child rows; do not sum inclusive values across methods.",
        "",
        "| Method | Calls | Threads | Self ms | Self share | Inclusive ms | Avg self us/call | Avg inclusive us/call | Allocation bytes | Bytes/call |",
        "|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|",
    ]
    for row in method_rows:
        method = escape_markdown_cell(row["Method"])
        lines.append(
            f"| {method} | {row['Calls']} | "
            f"{row['ThreadCount']} | {row['SelfRuntimeMs']:.3f} | "
            f"{row['SelfSharePercent']:.2f}% | {row['TotalRuntimeMs']:.3f} | "
            f"{row['AverageSelfUsPerCall']:.3f} | {row['AverageTotalUsPerCall']:.3f} | "
            f"{row['TotalAllocationBytes']} | {row['AllocationBytesPerCall']:.2f} |"
        )
    lines += [
        "", "## Reading this report", "",
        "- Use **Self ms** to find work performed directly by a method; this avoids charging child-method time to every caller.",
        "- **Inclusive ms** includes time in methods it calls. It helps show expensive call paths but overlaps across rows.",
        "- Allocation values are shown per method as reported by Mono; allocation totals across parent and child methods may overlap.",
        "- Runtime and allocation values are summed across profiler threads. Summed CPU time can exceed elapsed capture time when threads run concurrently.",
        "- This CSV reports accumulated calls, not per-frame percentiles or worst-frame duration.",
    ]
    output.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"Report: {output}\nMethod details: {method_csv}\nPer-thread entries: {thread_csv}")
    print(f"Filtered {len(matching)} rows into {len(summaries)} unique mod methods.")


def profiler_report(argv: list[str]) -> None:
    parser = argparse.ArgumentParser(description="Export and summarize Unity Profiler captures.")
    parser.add_argument("--capture-path", nargs="+")
    parser.add_argument("--output-path")
    parser.add_argument("--mod-identifier", default="RealisticLiquidTransfer")
    parser.add_argument("--top-count", type=int, default=15)
    parser.add_argument("--unity-editor-path")
    args = parser.parse_args(argv)
    if not 1 <= args.top_count <= 100:
        fail("--top-count must be between 1 and 100.")
    captures = [Path(path).expanduser().resolve() for path in (args.capture_path or [])]
    if not captures:
        capture_dir = ROOT / "obj/unity-profiler-captures"
        captures = [newest([path for path in capture_dir.iterdir()
                            if re.search(r"\.data(?:\.raw)?$", path.name)])] if capture_dir.is_dir() else []
        captures = [path for path in captures if path]
    if not captures:
        fail("No Unity Profiler capture was supplied or found.")
    for path in captures:
        if not path.is_file() or not re.search(r"(?i)\.data(?:\.raw)?$", path.name):
            fail(f"Capture path must name an existing .data or .data.raw file: {path}")
    editor = unity_editor(args.unity_editor_path)
    generated = UNITY_PROJECT / "Assets/Editor/HeadlessLiquidProfilerReport"
    source = DIAGNOSTICS / "UnityProfilerReportExporter.cs"
    if not source.is_file():
        fail(f"Profiler report exporter source was not found: {source}")
    if generated.exists():
        fail(f"Temporary Unity source directory already exists; inspect it first: {generated}")
    output_dir = ROOT / "obj/unity-profiler-reports"
    output_dir.mkdir(parents=True, exist_ok=True)
    capture_name = captures[0].stem
    if len(captures) > 1:
        capture_name += f"-{len(captures)}-segments"
    report = Path(args.output_path).expanduser().resolve() if args.output_path else (
        output_dir / f"{capture_name}-{args.mod_identifier}-report.md")
    report.parent.mkdir(parents=True, exist_ok=True)
    base = report.with_suffix("")
    method_csv, frame_csv = Path(f"{base}-methods.csv"), Path(f"{base}-frames.csv")
    combined_csv, unity_log = Path(f"{base}-export.csv"), Path(f"{base}-unity.log")
    temp_csvs: list[Path] = []
    generated_files: list[Path] = []
    rows: list[dict[str, Any]] = []
    frame_offset = 0
    try:
        generated.mkdir(parents=True)
        generated_source = generated / source.name
        shutil.copy2(source, generated_source)
        generated_files.append(generated_source)
        for index, capture in enumerate(captures):
            segment = index + 1
            log_path = unity_log if len(captures) == 1 else Path(f"{base}-segment-{segment:03d}-unity.log")
            export_path = combined_csv if len(captures) == 1 else Path(f"{base}-segment-{segment:03d}-export.csv")
            if len(captures) > 1:
                temp_csvs.append(export_path)
            command = unity_run_command(editor, log_path, [
                "-profiler-maxusedmemory", "2147483647", "-executeMethod",
                "RealisticLiquidTransfer.UnityProfilerReportExporter.Run",
                "-profileCapture", str(capture), "-profileCsv", str(export_path),
                "-modIdentifier", args.mod_identifier,
            ])
            run(command)
            if not export_path.is_file():
                fail(f"Unity did not export profiler rows for {capture}; see {log_path}")
            with export_path.open(newline="", encoding="utf-8-sig") as file:
                segment_rows = list(csv.DictReader(file))
            if not segment_rows:
                fail(f"Unity profiler export is empty: {export_path}")
            segment_frames = max(int(row["Frame"]) for row in segment_rows) + 1
            for row in segment_rows:
                rows.append({
                    "Capture": capture.name, "Frame": int(row["Frame"]) + frame_offset,
                    "Thread": row["Thread"], "Method": row["Method"], "CallPath": row["CallPath"],
                    "Calls": float(row["Calls"]), "TotalTimeMs": float(row["TotalTimeMs"]),
                    "SelfTimeMs": float(row["SelfTimeMs"]),
                    "AllocatedBytes": float(row["AllocatedBytes"]),
                })
            frame_offset += segment_frames
        if len(captures) > 1:
            write_csv(combined_csv, list(rows[0]), rows)

        grouped_frames: dict[tuple[int, str, str], list[dict[str, Any]]] = {}
        for row in rows:
            grouped_frames.setdefault((row["Frame"], row["Thread"], row["Method"]), []).append(row)
        frame_details: list[dict[str, Any]] = []
        for (_, _, _), group in grouped_frames.items():
            first = group[0]
            frame_details.append({
                "Capture": first["Capture"], "Frame": first["Frame"],
                "Thread": first["Thread"], "Method": first["Method"],
                "Calls": sum(row["Calls"] for row in group),
                "TotalRuntimeMs": sum(row["TotalTimeMs"] for row in group),
                "SelfRuntimeMs": sum(row["SelfTimeMs"] for row in group),
                "TotalAllocationBytes": sum(row["AllocatedBytes"] for row in group),
            })
        methods: dict[str, list[dict[str, Any]]] = {}
        for row in frame_details:
            methods.setdefault(row["Method"], []).append(row)
        summaries = []
        for method, group in methods.items():
            calls = sum(row["Calls"] for row in group)
            total = sum(row["TotalRuntimeMs"] for row in group)
            self_ms = sum(row["SelfRuntimeMs"] for row in group)
            allocated = sum(row["TotalAllocationBytes"] for row in group)
            summaries.append({
                "Method": method, "Calls": calls,
                "ThreadCount": len({row["Thread"] for row in group}),
                "TotalRuntimeMs": total, "SelfRuntimeMs": self_ms,
                "MaxFrameSelfMs": max(row["SelfRuntimeMs"] for row in group),
                "AverageTotalUsPerCall": total * 1000 / calls if calls else 0,
                "AverageSelfUsPerCall": self_ms * 1000 / calls if calls else 0,
                "TotalAllocationBytes": allocated,
                "AllocationBytesPerCall": allocated / calls if calls else 0,
            })
        summaries.sort(key=lambda row: row["SelfRuntimeMs"], reverse=True)
        write_csv(method_csv, list(summaries[0]), summaries)
        write_csv(frame_csv, list(frame_details[0]), sorted(
            frame_details, key=lambda row: (row["Frame"], -row["SelfRuntimeMs"])))
        write_unity_report(report, captures, rows, frame_details, summaries, args)
        print(f"Report: {report}\nMethod details: {method_csv}\nPer-frame details: {frame_csv}")
    finally:
        cleanup_generated(generated, generated_files)
        for path in temp_csvs:
            if path.is_file():
                path.unlink()


def write_unity_report(path: Path, captures: list[Path], rows: list[dict[str, Any]],
                       frame_details: list[dict[str, Any]],
                       summaries: list[dict[str, Any]], args: argparse.Namespace) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    total_self = sum(row["SelfRuntimeMs"] for row in summaries)
    frame_count = len({row["Frame"] for row in frame_details})
    lines = [
        f"# Unity Profiler report: {args.mod_identifier}", "",
        f"- Capture(s): {', '.join(path.name for path in captures)}",
        f"- Frames with matching samples: {frame_count}",
        f"- Matching method rows: {len(rows)}",
        f"- Unique methods: {len(summaries)}",
        f"- Sum of exclusive self runtime: {total_self:.3f} ms",
        f"- Detailed files: `{path.with_suffix('')}-methods.csv` and `{path.with_suffix('')}-frames.csv`",
        "", "## Hottest methods by self runtime", "",
        "| Rank | Method | Calls | Threads | Self ms | Share of mod self time | Inclusive ms | Max frame self ms | Avg self us/call | Allocated bytes |",
        "|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|",
    ]
    for rank, row in enumerate(summaries[:args.top_count], 1):
        share = row["SelfRuntimeMs"] * 100 / total_self if total_self else 0
        method = escape_markdown_cell(row["Method"])
        lines.append(
            f"| {rank} | {method} | {row['Calls']:g} | {row['ThreadCount']} | "
            f"{row['SelfRuntimeMs']:.3f} | {share:.2f}% | {row['TotalRuntimeMs']:.3f} | "
            f"{row['MaxFrameSelfMs']:.3f} | {row['AverageSelfUsPerCall']:.3f} | "
            f"{row['TotalAllocationBytes']:.0f} |"
        )
    lines += [
        "", "## All methods", "",
        "Sorted by exclusive self runtime. Inclusive time and allocation totals can overlap between callers and callees.",
        "", "| Method | Calls | Self ms | Inclusive ms | Max frame self ms | Avg self us/call | Avg inclusive us/call | Allocation bytes | Bytes/call |",
        "|---|---:|---:|---:|---:|---:|---:|---:|---:|",
    ]
    for row in summaries:
        method = escape_markdown_cell(row["Method"])
        lines.append(
            f"| {method} | {row['Calls']:g} | {row['SelfRuntimeMs']:.3f} | "
            f"{row['TotalRuntimeMs']:.3f} | {row['MaxFrameSelfMs']:.3f} | "
            f"{row['AverageSelfUsPerCall']:.3f} | {row['AverageTotalUsPerCall']:.3f} | "
            f"{row['TotalAllocationBytes']:.0f} | {row['AllocationBytesPerCall']:.2f} |"
        )
    lines += [
        "", "## Reading this report", "",
        "- Deep Profile adds substantial overhead; use it to find hotspots, not as an absolute measure of normal runtime speed.",
        "- Self time is work in the method itself. Inclusive time includes child methods and overlaps between rows.",
        "- Max frame self time is the largest self-time value for the method in one captured frame.",
        "- Allocation values are GC allocation samples and can overlap between parent and child methods.",
        "- This report reads the Main Thread hierarchy, where the headless liquid simulation workload runs.",
    ]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def sprite_editor(argv: list[str]) -> None:
    if argv:
        fail(f"Unexpected arguments: {' '.join(argv)}")
    project = ROOT / "tools/SpriteBoundaryGenerator/SpriteBoundaryGenerator.csproj"
    output = ROOT / "tools/SpriteBoundaryGenerator/bin/Release/net48/SpriteBoundaryGenerator.exe"
    require_command("dotnet")
    require_command("mono")
    run(["dotnet", "build", str(project), "--configuration", "Release", "--nologo"], cwd=ROOT)
    if not output.is_file():
        fail(f"Sprite boundary editor build output was not produced: {output}")
    sprites = ROOT / "resources/sprites/containers"
    definitions = ROOT / "resources/container-boundaries"
    definitions.mkdir(parents=True, exist_ok=True)
    run(["mono", str(output), "--edit", str(sprites), str(definitions)], cwd=ROOT)


def true_preview(argv: list[str]) -> None:
    parser = argparse.ArgumentParser(description="Build and run the Linux TruePreview player.")
    parser.add_argument("--unity-editor-path")
    parser.add_argument("--preview-scenario")
    args = parser.parse_args(argv)
    editor = unity_editor(args.unity_editor_path)
    preview = ROOT / "TruePreview"
    generated = preview / "Assets/GeneratedPreviewSource"
    source_root = ROOT / "src"
    sprite_source = ROOT / "resources/sprites/containers"
    sprite_dest = preview / "Assets/Resources/PreviewContainers"
    audio_source = ROOT / "resources/audio"
    audio_dest = UNITY_PROJECT / "Assets/Audio"
    shader_src = UNITY_PROJECT / "Assets/Shaders"
    bundle_source = UNITY_PROJECT / "AssetBundles/Linux64/liquidshaders.bundle"
    bundle_build = bundle_source
    bundle_log = ROOT / "obj/true-preview-shader-bundle-build.log"
    fingerprint_path = ROOT / "obj/true-preview-shader-sources-linux.sha256"
    streaming = preview / "Assets/StreamingAssets"
    files = [
        "LiquidSimulation.cs", "LiquidSimulation.Physics.cs", "LiquidSimulation.ContainerShape.cs",
        "LiquidSimulation.Geometry.cs", "LiquidSimulation.DensitySwaps.cs",
        "LiquidSimulation.ContainerModule.cs", "LiquidSimulation.MultiContainer.cs",
        "LiquidSimulation.GraphicsModule.cs", "LiquidContainerLayout.cs", "FunnelGeometry.cs",
        "ContainerShapeCollision.cs", "ContainerRotationController.cs", "LiquidShaderAssets.cs",
        "LiquidDensityCatalog.cs", "ContainerBoundaryData.cs", "Generated/ContainerBoundaries.g.cs",
    ]
    for path in (preview / "Packages/manifest.json", preview / "ProjectSettings/ProjectVersion.txt", sprite_source):
        if not path.exists():
            fail(f"Required preview input was not found: {path}")
    generated.mkdir(parents=True, exist_ok=True)
    for filename in files:
        source_path = source_root / filename
        if not source_path.is_file():
            fail(f"Preview source file was not found: {source_path}")
        source = source_path.read_text(encoding="utf-8")
        source = "#define LIQUID_TRANSFER_PREVIEW\n" + source
        source, count = re.subn(r"(?m)^namespace RealisticLiquidTransfer;",
                                "namespace RealisticLiquidTransfer\n{", source, count=1)
        if count != 1:
            fail(f"Could not convert file-scoped namespace in {filename}.")
        (generated / Path(filename).name).write_text(source.rstrip() + "\n}\n", encoding="utf-8")

    sprite_dest.mkdir(parents=True, exist_ok=True)
    for path in sprite_source.glob("*.png"):
        shutil.copy2(path, sprite_dest / path.name)
    audio_dest.mkdir(parents=True, exist_ok=True)
    shutil.copytree(audio_source, audio_dest, dirs_exist_ok=True)
    streaming.mkdir(parents=True, exist_ok=True)
    shader_exts = {".shader", ".compute", ".hlsl", ".cginc", ".glsl", ".raytrace"}
    shader_files = sorted(path for path in shader_src.rglob("*")
                          if path.is_file() and path.suffix.lower() in shader_exts)
    audio_files = sorted(path for path in audio_source.rglob("*") if path.is_file())
    if not shader_files or not audio_files:
        fail("No shader sources or audio files were found for TruePreview.")
    fingerprint_items = shader_files + audio_files
    fingerprint = "\n".join(
        f"{path}|{hashlib.sha256(path.read_bytes()).hexdigest()}" for path in fingerprint_items)
    need_build = not bundle_source.is_file()
    if fingerprint_path.is_file():
        need_build = need_build or fingerprint_path.read_text(encoding="utf-8") != fingerprint
    elif bundle_source.is_file():
        latest = max(path.stat().st_mtime_ns for path in fingerprint_items)
        need_build = latest > bundle_source.stat().st_mtime_ns
    if need_build:
        audio_dest.mkdir(parents=True, exist_ok=True)
        shutil.copytree(audio_source, audio_dest, dirs_exist_ok=True)
        bundle_log.parent.mkdir(parents=True, exist_ok=True)
        command = [
            str(editor), "-batchmode", "-nographics", "-quit",
            "-projectPath", str(UNITY_PROJECT), "-buildTarget", "StandaloneLinux64",
            "-executeMethod", "RealisticLiquidTransfer.Editor.BuildLiquidShaderBundle.BuildLinuxPreview",
            "-logFile", str(bundle_log),
        ]
        build_started = time.time_ns()
        code = run(command, check=False)
        log_text = bundle_log.read_text(encoding="utf-8", errors="replace") if bundle_log.is_file() else ""
        if code != 0:
            fail(f"Unity shader bundle build failed with exit code {code}. See {bundle_log}")
        if not bundle_log.is_file() or bundle_log.stat().st_mtime_ns < build_started:
            fail(f"Unity shader bundle build did not update its log: {bundle_log}")
        if "Shader error in 'RealisticLiquidTransfer/LiquidSurface'" in log_text:
            fail(f"Unity reported shader errors. See {bundle_log}")
        if "Built Linux URP liquid shader and container impact audio bundle with Unity " not in log_text:
            fail(f"Unity did not confirm a successful shader bundle build. See {bundle_log}")
        if not bundle_build.is_file() or bundle_build.stat().st_mtime_ns < build_started:
            fail(f"Unity did not produce a fresh shader bundle: {bundle_build}")
        fingerprint_path.parent.mkdir(parents=True, exist_ok=True)
        fingerprint_path.write_text(fingerprint, encoding="utf-8")
    elif not fingerprint_path.exists():
        fingerprint_path.parent.mkdir(parents=True, exist_ok=True)
        fingerprint_path.write_text(fingerprint, encoding="utf-8")
    shutil.copy2(bundle_source, streaming / "liquidshaders.bundle")

    build_dir = preview / "Build"
    build_dir.mkdir(parents=True, exist_ok=True)
    player = build_dir / "TruePreview.x86_64"
    cli = require_command("unity")
    run([
        cli, "build", str(preview), "--target", "Linux64",
        "--execute-method", "RealisticLiquidTransfer.TruePreview.Editor.TruePreviewBuild.BuildLinuxPlayer",
        "--output", str(player), "--editor-path", str(editor),
        "--allow-dirty-build", "--no-provenance",
    ], cwd=ROOT)
    env = os.environ.copy()
    if args.preview_scenario:
        env["TRUE_PREVIEW_SCENARIO"] = args.preview_scenario
    run([cli, "build", "run", str(preview), "--build-path", str(player)], cwd=ROOT, env=env)


def main() -> None:
    if len(sys.argv) < 2:
        fail("Usage: linux_scripts.py <command> [options]")
    command, argv = sys.argv[1], sys.argv[2:]
    if command == "run-game":
        do_run_game(argv)
    elif command == "release":
        do_deploy(argv, False)
    elif command == "debug":
        do_deploy(argv, True)
    elif command == "craft":
        options = vars(scenario_parser(argv))
        run_craft({
            "game_path": options["game_path"],
            "scenario": options["scenario_name"],
            "update_budget": options["update_budget"],
            "nonsteam_host": options["non_steam_host"],
            "host_client": options["host_client"],
            "expected_no_craft": options["expected_no_craft"],
            "multi_glowfruit": options["tutorial_multi_glowfruit"],
            "ground_deletion": options["tutorial_ground_glowfruit_deletion"],
            "caps": options["enable_bottles_now_with_caps"],
            "cereal": options["cereal_craft"],
            "disable_qol": options["disable_qol"],
        })
    elif command == "scenario-wrapper":
        if not argv:
            fail("scenario-wrapper requires a wrapper name.")
        scenario_from_wrapper(argv[0], argv[1:])
    elif command == "liquid-diagnostics":
        diagnostics_run(argv)
    elif command in ("profile-headless", "profile-fast", "profile-moving"):
        profile_scenario({"profile-headless": "headless", "profile-fast": "fast",
                          "profile-moving": "moving"}[command], argv)
    elif command == "analyze-mono-profiler":
        analyze_mono(argv)
    elif command == "unity-profiler-report":
        profiler_report(argv)
    elif command == "sprite-boundaries":
        sprite_editor(argv)
    elif command == "true-preview":
        true_preview(argv)
    else:
        fail(f"Unknown Linux script command: {command}")


if __name__ == "__main__":
    main()
