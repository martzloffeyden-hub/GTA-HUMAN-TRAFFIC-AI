<p align="center"><img src="docs/media/banner.png" alt="Human Traffic AI - 60 driver personalities, self-starting street scenes, real speed limits and police stops" width="100%"></p>

<p align="center">
  <a href="https://github.com/martzloffeyden-hub/GTA-HUMAN-TRAFFIC-AI/releases/latest"><img alt="download" src="https://img.shields.io/badge/download-v1.0.0-FFC24D?style=for-the-badge&labelColor=0B1220"></a>
  <a href="#status"><img alt="status" src="https://img.shields.io/badge/status-field--tested-7CFFB2?style=for-the-badge&labelColor=0B1220"></a>
  <img alt="tests" src="https://img.shields.io/badge/tests-14%20checks-7CFFB2?style=for-the-badge&labelColor=0B1220">
  <img alt="warnings" src="https://img.shields.io/badge/warnings-0-7CFFB2?style=for-the-badge&labelColor=0B1220">
  <img alt="GTA V" src="https://img.shields.io/badge/GTA%20V-Legacy-E8F1FF?style=for-the-badge&labelColor=0B1220">
  <a href="#compatibility"><img alt="Enhanced" src="https://img.shields.io/badge/Enhanced-compiles-00D2E6?style=for-the-badge&labelColor=0B1220"></a>
  <a href="LICENSE"><img alt="license" src="https://img.shields.io/badge/license-MIT-E8F1FF?style=for-the-badge&labelColor=0B1220"></a>
</p>

<p align="center">
  <a href="https://github.com/martzloffeyden-hub/GTA-HUMAN-TRAFFIC-AI/releases/latest"><b>Download</b></a> &nbsp;·&nbsp; <a href="#install">Install</a> &nbsp;·&nbsp; <a href="#controls">Controls</a> &nbsp;·&nbsp; <a href="#configuration">Configuration</a> &nbsp;·&nbsp; <a href="docs/ARCHITECTURE.md">Architecture</a> &nbsp;·&nbsp; <a href="https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER">City life mods in Los Santos Atelier</a>
</p>

---

**Human Traffic AI** · Ambient NPC drivers get a personality, a mood and their own pace. They honk, flash indicators, brake briefly and answer each other without the player provoking anything. They follow the posted limit of the road they are on, make way for sirens, and the police occasionally pull over a speeding or drunk driver. A small sign near the minimap shows the limit and your speed.

## Highlights

- 60 hand-tuned personalities in 15 families x 4 variants, three modes: Realistic, Balanced, Chaos
- Autonomous director plays six NPC-to-NPC scenes (honk exchange, hesitation, quick departure...) unprompted
- Posted limits from the street name: Fwy 105, Hwy 89, Rd 72, Blvd/Ave 64, other streets 48 km/h
- Drunk drivers at night weave and ignore lights; distracted ones drift; everyone yields to sirens
- Police pull over speeding or drunk NPCs: lights, kerb, officer walks to the window
- FPS governor and bounded budgets scale decisions and scans down on a slow machine

## Status

> [!NOTE]
> **Field-tested.** Played in the project owner's game (GTA V Legacy) across several sessions. HumanTrafficAI.log in the game scripts folder: 1,362 lines over 7 distinct days (2026-11-09 to 2026-11-16), 16 sessions logged by the V4 build, periodic STATS lines reaching 14,128 decisions in one session, zero errors; Road Law logged 3 police stops (1 drunk, 2 speeding). The matching DLL currently sits in a disabled-scripts folder, so the last logged session was 2026-11-16.

## Install

**1. Script-mod basics** (GTA V Legacy, story mode):

|  | Version |  |
|---|---|---|
| ScriptHookV | matching your game build | [link](http://www.dev-c.com/gtav/scripthookv/) |
| ScriptHookVDotNet 3 | 3.7.0 nightly (built against nightly.188) | [link](https://github.com/scripthookvdotnet/scripthookvdotnet-nightly/releases) |
| GTA V Legacy (Story Mode) | with Script Hook V |  |

**2. [Download Human Traffic AI](https://github.com/martzloffeyden-hub/GTA-HUMAN-TRAFFIC-AI/releases/latest)** (`GTA-HUMAN-TRAFFIC-AI-v1.0.0.zip`), right-click the zip → *Properties* → *Unblock*, then copy its `scripts` folder into your GTA V folder. It adds:

```
scripts/HumanTrafficAI.dll
scripts/HumanTrafficAI.ini
```

**3. Play.** Load story mode and press <kbd>U</kbd> to cycle mode: Realistic, Balanced, Chaos (no modifier keys held).

Uninstall: delete those files (or run `scripts\uninstall.ps1 -GameDir "<GTA V>"` from a clone, which moves them aside). Your existing `.ini` is never overwritten by `scripts\install.ps1`.

> [!WARNING]
> Single-player only. Never load script mods in GTA Online.

## Controls

| Keys | Action |
|---|---|
| <kbd>U</kbd> | Cycle mode: Realistic, Balanced, Chaos (no modifier keys held) |
| <kbd>O</kbd> | Turn the mod on or off; also re-enables it after an error shutdown |
| <kbd>I</kbd> | Show or hide the inspector HUD (counters and the closest driver's personality) |

## How it works

A SHVDN script ticks every 180 ms. A scan registers up to MaxDrivers eligible ambient cars (not the player's, not missions, not emergency, no boats/aircraft/trains) with a DriverMemory and one of 60 profiles. A round-robin loop gives each actor a decision every DecisionIntervalMs: Perceive builds a TrafficSignals snapshot from natives, TrafficBrain.Sense picks one of 14 events, TrafficBrain.Think produces an action, cruise speed, driving flags, horn and temporary task from profile, mood, stress and mode. LivingRoadPolicy caps the speed by context, RoadLawPolicy bounds it by the road limit and weather, and Apply sets driver natives, optionally hands the car a TASK_VEHICLE_DRIVE_WANDER so the speed is observable, and triggers horns, brake pulses and indicators. A separate director schedules NPC-to-NPC scenes, and a Road Law state machine handles siren yielding and police traffic stops. All decision logic lives in game-free files covered by a console test bench.

The full design (main loop, engine facts it relies on, decisions and their reasons) is in **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**.

**Player safety.** Never manages the player's own vehicle, mission entities or emergency vehicles, spawns nothing and causes no deliberate collision. Drunk-weave and drift steering are cleared when the player takes the wheel. Police stops are NPC-only and abort when the player gets a wanted level. The posted limit and the fine text are informational: the player is never fined or slowed.

## Configuration

Everything lives in `scripts/HumanTrafficAI.ini` (created by the zip, commented in English, never overwritten by the installer).

<details><summary>All 28 settings</summary>

| Key | Default | Meaning |
|---|---|---|
| `[General]` `Enabled` | `true` | Master switch at startup |
| `[General]` `DefaultMode` | `Realistic` | Starting mode: Realistic, Balanced or Chaos (the code fallback is Balanced) |
| `[General]` `Notifications` | `true` | Show the startup and key-press notifications |
| `[General]` `AlwaysShowHUD` | `false` | Keep the inspector HUD visible |
| `[General]` `DebugLogging` | `false` | Write per-decision lines to the log (verbose) |
| `[Safety]` `ProtectMissions` | `true` | Skip vehicles owned by scripted missions |
| `[Safety]` `IgnoreEmergencyVehicles` | `true` | Never manage police, ambulance and fire vehicles as traffic |
| `[Behavior]` `AllowHorn` | `true` | Let NPCs sound their horns |
| `[Behavior]` `AllowTempBraking` | `true` | Allow brief brake pulses and acceleration bursts |
| `[Behavior]` `OverrideAmbientWander` | `true` | Give a subset of drivers a wander task so their speed and style show (bounded) |
| `[Behavior]` `MaxControlledWander` | `23` | Maximum cars under that wander takeover at once (3-35) |
| `[Behavior]` `DrivingControlChancePercent` | `85` | Base chance a driver is taken over, before mode and personality (0-100) |
| `[Behavior]` `StrongReactionRadiusMeters` | `110.0` | Takeover only within this distance of the player (30-130) |
| `[Autonomous]` `Enabled` | `true` | Autonomous NPC-to-NPC street scenes without player provocation |
| `[Performance]` `RadiusMeters` | `145.0` | Scan radius around the player (55-210) |
| `[Performance]` `MaxDrivers` | `48` | Maximum tracked drivers (12-65) |
| `[Performance]` `ScanIntervalMs` | `1200` | Time between vehicle scans (700-6000) |
| `[Performance]` `DecisionIntervalMs` | `1550` | Minimum time between decisions for one driver (900-6000) |
| `[Performance]` `ForgetAfterMs` | `22000` | Drop a driver not seen for this long (5000-60000) |
| `[Performance]` `MaxNeighborsToCheck` | `24` | Neighbour cars examined per perception (8-40) |
| `[Performance]` `MaxDecisionsPerTick` | `5` | Decisions per tick before the adaptive budget (1-6) |
| `[LivingRoad]` `FlowDynamics` | `true` | Context speed: follow distance, jams, lights, rain, night, sirens, horn gate, scene variety |
| `[LivingRoad]` `NaturalTurnSignals` | `true` | Light an indicator when a car visibly changes heading |
| `[LivingRoad]` `AdaptiveDirector` | `true` | Scale scans, decisions and scenes to population and FPS |
| `[LivingRoad]` `SocialReplies` | `true` | Nearby drivers answer horns and flashes according to personality |
| `[LivingRoad]` `TurnChecksPerCycle` | `14` | Cars checked for turns every 850 ms (4-30) |
| `[RoadLaw]` `Enabled` | `true` | Speed limits, drunk and distracted drivers, siren yielding, police stops |
| `[RoadLaw]` `ShowSpeedLimit` | `true` | Draw the limit and your speed near the minimap while driving |

</details>

INI key names are kept from the original release so existing configurations keep working.

## Compatibility

|  |  |
|---|---|
| GTA V Legacy | supported (built and checked against game build 1.0.3889) |
| ScriptHookVDotNet | 3.7.0 nightly (built against nightly.188) |
| GTA V Enhanced | compiles against ScriptHookVDotNet Enhanced 3.9.0; not run in game yet |

Every PC owner of GTA V Enhanced also owns GTA V Legacy (Steam, Epic and Rockstar Launcher list both), which is where the script-mod ecosystem lives.

## Build from source

```powershell
.\scripts\build.ps1 -GameDir "C:\Path\To\Grand Theft Auto V"
.\scripts\install.ps1 -GameDir "C:\Path\To\Grand Theft Auto V"
```

The build uses the .NET Framework 4 compiler that ships with Windows, treats every warning as an error, runs the test benches, checks the script entry points by reflection and writes `build\BUILD_REPORT.txt` with SHA-256 hashes. The game folder is only read, for compile-time references. Add `-ShvdnEnhancedDir <folder>` to probe the API against ScriptHookVDotNet Enhanced.

**Test bench:** 14 automated checks in `tests/HumanTraffic.Tests.cs` - Pure rules only: 60 unique profiles in 15 families, 12,600 decisions across all events and modes (finite sane speeds, at least three actions per profile), 54,000 autonomous scene selections, 9,041 LivingRoad checks (budgets, FPS governor, exclusions, speed bounds) and 22 Road Law checks. It does not exercise the game.

## Limitations

- GTA V Legacy only; Enhanced compiles but has never been run
- The wander takeover replaces a controlled car's own route and may interfere with mods that steer ambient cars
- Road type comes from English street-name abbreviations returned by the game
- Turn signals are inferred from heading changes, so some turns are missed
- Police stops are rare, need a patrol car with a cop driver nearby, and the fine is only a message
- INI is read at startup; hotkeys are fixed; no in-game FPS measurements are recorded in the project

## Roadmap

- Reload the INI without restarting the game
- Make the speed-limit table readable by other mods through an AppDomain key
- Measure per-tick cost in game and tune the shipped Performance preset
- Test under SHVDN Enhanced

## Credits

Concept, game design, rules and in-game testing by **[martzloffeyden-hub](https://github.com/martzloffeyden-hub)**. Code, test benches and documentation written with **[Claude](https://www.anthropic.com/claude)** (Anthropic) in Claude Code, as an AI pair-programmer. Decisions that shaped this mod:

- Mission statement in the project notes: make traffic visibly alive without having to provoke NPCs with horns, collisions or blockages
- Hard rule recorded in the docs: no new vehicle spawns; the mod acts only on existing ambient traffic
- Hotkeys restricted to unmodified single keys, with no F-keys, so the mod coexists with a backup-dispatch mod
- The shipped INI carries a lower-cost performance preset for the owner's mid-range laptop with integrated graphics
- The realism upgrade defined the real US-style limits table (Fwy/Hwy/Rd/Blvd/street) and the night drunk and police-stop behaviours

Part of **[Los Santos Atelier](https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER)**, an ecosystem of GTA V mods built by one player and Claude.

## Legal

Human Traffic AI is an independent, non-commercial fan project. It is not affiliated with or endorsed by Rockstar Games or Take-Two Interactive. *Grand Theft Auto* and *GTA V* are trademarks of Take-Two Interactive. This repository contains no game files; the mod uses the game you own at runtime. Code is released under the [MIT License](LICENSE).
