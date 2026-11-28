# Human Traffic AI - architecture

## Problem

Ambient traffic in GTA V Story Mode is uniform: every driver cruises at the same pace, nobody has a temper,
and a street scene only happens when the player causes one (horn, crash, blockage). Human Traffic AI gives
ambient NPC drivers a personality, a mood, and a set of small, readable behaviours (horns, indicators, brief
braking, letting others through), and makes them happen on their own, without the player provoking anything.
A second layer ("Road Law", added later) makes drivers respect the posted limit of the road they are on,
yield to sirens, and lets police pull over speeding or drunk NPCs.

The mod never spawns vehicles or peds, never causes deliberate collisions, and never touches mission
entities, emergency vehicles or the player's own car.

## Source layout

| File | Role | Needs the game? |
|---|---|---|
| `src/HumanTraffic.Core.cs` | 60 driver profiles, events, `TrafficBrain` (Sense / Think), control and autonomous-scene policies | no |
| `src/HumanTraffic.LivingRoad.cs` | `LivingRoadPolicy`: context speed, smoothing, horn gate, FPS budgets, scene variety, social replies, turn-signal rule | no |
| `src/HumanTraffic.RoadLaw.cs` | `RoadLawPolicy`: street classification, limits, personal overspeed, drunk/distracted rolls, siren path, fines | no |
| `src/HumanTraffic.Game.cs` | `HumanTrafficScript` (SHVDN `Script`), config loader, scan, perceive, apply, HUD, keys | yes |
| `src/HumanTraffic.Autonomy.cs` | autonomous scene director, partner replies, recovery after temporary actions | yes |
| `src/HumanTraffic.LivingRoad.Game.cs` | natural turn-signal probe | yes |
| `src/HumanTraffic.RoadLaw.Game.cs` | per-vehicle law state, siren yielding, police traffic stops, speed-limit sign | yes |
| `tests/*.cs` | console test bench over the three pure files | no |

The split is deliberate: everything that decides *what* to do is a pure function over plain numbers and is
tested without the game. The `*.Game.cs` files only translate game state into those numbers and the result
back into natives.

## Main loop

`HumanTrafficScript` runs with `Interval=180` ms. Each tick (`OnTick`) it:

1. Skips when disabled, paused, or after an error. A drop of `Game.GameTime` (reload or new save) clears
   all state.
2. **Scan** (every `ScanIntervalMs`, stretched by `LivingRoadPolicy.ScanDelay` and `FpsScanDelay`): takes
   `World.GetNearbyVehicles` within `RadiusMeters`, keeps eligible vehicles with a living non-player driver,
   and registers up to `MaxDrivers` of them as `TrafficActor`s, each with a `DriverMemory` and a profile from
   `ProfileCatalog.Choose` (mode and vehicle class bias the family; trucks and buses lean to families 5/6).
   Actors not seen for `ForgetAfterMs` are released.
3. Runs pending transitions (delayed partner replies, recovery after temporary actions), the turn-signal
   probe, and Road Law.
4. Runs the autonomous director when its timer is due.
5. **Decide**: a round-robin cursor processes up to `budget` actors, where
   `budget = FpsBudget(DecisionBudget(live, MaxDecisionsPerTick), fps)`. An actor decides at most every
   `DecisionIntervalMs`.
6. Switches off expired indicators and draws the optional HUD.

Any exception in the tick is logged, indicators are cleared, and the mod disables itself
(`disabledByError`) instead of re-throwing every frame. Pressing `O` re-enables it.

## Decision pipeline (per actor)

`Perceive` builds a `TrafficSignals` snapshot from natives: clock (night = 21:00-06:00), rain level,
`IS_VEHICLE_STOPPED_AT_TRAFFIC_LIGHTS`, speed, braking delta, horn and siren of vehicles within 26 m,
nearest vehicle ahead and behind (a 0.55 cosine cone), low engine health nearby as "near collision", and
"mood contagion" (nearby managed actors that honked or yielded in the last 5 s).

`TrafficBrain.Sense` maps signals to one of 14 `TrafficEvent`s by fixed priority (crash, siren, player horn,
other horn, blocked, jam, tailgating, sudden braking, then probabilistic light/rain/night/social/fast road).

`TrafficBrain.Think` turns event + profile + mode into a `Decision`: an action (14 `DriverAction`s), a cruise
speed, a driving-style flag set, an optional horn length and an optional temporary task. Inputs are the eight
profile attributes (patience, aggression, skill, law, focus, social, unpredictability, pace) plus per-driver
`Mood`, `Stress` and `Resentment` that evolve from events. Every one of the 15 families has its own switch
case and every variant has signature rules, so profiles differ in behaviour, not only in name.
Mode scales severity: Realistic 0.70, Balanced 1.0, Chaos 1.4.

`Apply` then, in order:

- skips vehicles owned by Road Law (police stop, siren yield);
- with `FlowDynamics`: `LivingRoadPolicy.ContextSpeed` caps speed by distance to the car ahead, jam, siren,
  crash, rain, night, and `SmoothTarget` limits the change to 5.5 m/s per decision;
- with Road Law: `RoadLawAdjust` replaces the cruise speed by the legal/personal target;
- sets driver ability, aggressiveness, driving style and cruise speed natives;
- for a limited subset of drivers (`VisibleDrivingPolicy.ShouldControl`, at most `MaxControlledWander`
  at once, only near the player) issues `TASK_VEHICLE_DRIVE_WANDER` with the chosen speed and style so the
  decision becomes observable;
- plays horn (gated by `LivingRoadPolicy.AllowHorn`), a 24-action brake pulse via
  `TASK_VEHICLE_TEMP_ACTION`, and indicators for yield/hesitate/detour/panic.

## Autonomous director

`RunAutonomousDirector` fires every `SceneDelay` (8.5 s Realistic, 3.2 s Balanced, 1.85 s Chaos, tripled or
doubled when few actors are live). It scores eligible actors (preferring about 35 m from the player, so the
scene is visible, with a random term and an aggression term), asks
`AutonomousTrafficPolicy.Select` for one of six scenes (horn exchange, hesitation, quick departure, courtesy
signals, impatient flashes, cautious pulse) and `LivingRoadPolicy.VariedScene` to avoid repeating one.
`PlayAutonomousScene` performs it with `AutoHorn`, `AutoBlink` and `AutoTemporary`. Brake and acceleration
bursts are only allowed with enough free distance, away from lights and in dry weather (`MayBrake`,
`MayAccelerate`). Horn and flash scenes call `InviteAutoResponse`: the nearest managed car within 26 m
answers 0.5-1.4 s later, with a reply kind (indicator, horn, both) chosen from its personality
(`LivingRoadPolicy.Reply`). After a temporary action the driver is put back on a wander task at a stored
recovery speed.

## Natural turn signals

Every 850 ms the probe visits `TurnChecksPerCycle` actors, compares the heading with the one stored less than
4.8 s earlier and, for a change of 10-55 degrees at 2.5-18 m/s away from lights and with a cooldown
(`LivingRoadPolicy.TurnIndicator`), lights the matching indicator for 1.2-1.9 s. It does not steer anything:
it only reflects a turn the game's own AI already makes.

## Road Law

- **Limits.** `RoadLawPolicy.Classify` reads the street name from `World.GetStreetName` and matches whole
  words (` fwy `, ` hwy `, ` blvd `, ` ave `, ` rd `...). Limits: Freeway 105, Highway 89, Rural 72,
  Avenue 64, other streets 48 km/h (the US 65/55/45/40/30 mph posted values). The table is re-read every 3 s
  per vehicle and the same table drives the HUD sign. Other mods reuse these numbers.
- **Personal speed.** `PersonalOverspeed` = 4 % + (aggression - law)/300, clamped to -12 % .. +30 %.
  `TargetKmh` then applies rain (up to -18 %), fog (-25 %), night (+3 %), rush hour 07-10 and 16-19 (-25 %)
  and drunk (+20 %). The AI's own slowdowns are kept: the target only replaces the cruise speed when that is
  at least 60 % of it.
- **Impaired and distracted drivers.** At roll time about 6 % of drivers between 22:00 and 04:00 are drunk
  (0.5 % otherwise); 8 % of the rest are distracted. Drunk drivers get the "rushed" driving style (ignores
  lights) and a sinusoidal steer bias (`Weave`, via `SET_VEHICLE_STEER_BIAS`); distracted drivers drift by
  +-0.08 for 1.2 s every 15-35 s. The bias is reset when the car is released or when the player takes the wheel.
- **Sirens.** Every 500 ms active sirens within 120 m are listed. A managed car in the path of one (ahead
  within 70 m, lateral offset under 12 m) gets cruise speed 0 for 2.5 s (`YieldUntil`).
- **Police stops.** Every 15 s `FindStop` looks for a patrol car (class Emergency, siren off, cop driver,
  not in combat) with a speeding (`Speeding`: over 115 % of limit + 5 km/h) or drunk non-persistent driver
  ahead within 70 m. `TrafficStop` is a seven-stage state machine: siren on and escort, pull to the kerb
  (`GET_POSITION_BY_SIDE_OF_ROAD`), patrol car parks behind, officer walks to the window and plays an
  investigate scenario, a notification shows the outcome, then both cars drive off (a drunk driver is made to
  step out with hands up and the car stays). Only one stop runs at a time, and it aborts if the player gets a
  wanted level or any actor dies or flees. The fine amount is only text (`FineDollars`): no money moves.
- **Sign.** While the player is in a vehicle a `TextElement` near the minimap shows `LIMIT n | speed km/h`,
  red when more than 10 km/h over.

## Game facts relied on

- `World.GetNearbyVehicles`, `Vehicle.ClassType` (13 cycles, 14 boats, 15 helicopters, 16 planes, 21 trains are
  skipped; 18/19 are emergency/service classes).
- Driving-style presets 786603 (normal), 262275 (strict), 1074528293 (rushed), 786468 (avoid traffic).
- `TASK_VEHICLE_TEMP_ACTION` action 24 is a brake, 9 an acceleration burst.
- Changing cruise speed and style on an ambient driver only has a visible effect if the driver has a drive
  task, hence the wander takeover.
- `IS_ENTITY_A_MISSION_ENTITY` identifies vehicles that scripted missions own.
- San Andreas street names carry the road type as an abbreviation (Fwy, Hwy, Blvd, Ave, Rd).
- `GTA.Chrono.GameClock.Hour` (SHVDN 3.7 nightly) for the in-game hour.

## Interop

The mod publishes and reads no `AppDomain` keys. Its only outward contract is the speed-limit table above
(copied by other mods, not shared at runtime) and the INI file name. Single-key bindings (`U` cycle mode,
`O` on/off, `I` inspector) ignore Ctrl/Alt/Shift so they coexist with mods that use modified keys, and no
F-key is used.

## Performance controls

Everything is bounded: scan list capped at 170 vehicles, `MaxDrivers` 12-65, decisions per tick 1-6,
neighbour checks 8-40. The adaptive director lowers the per-tick decision budget with the live population and
with FPS (below 42, 32, 22 fps: 3, 2, 1) and slows scans below 34 and 24 fps. Config numbers are clamped and
NaN/Infinity are rejected. The shipped INI documents a lower-cost preset in comments.

## Test bench

`tests/` compiles `Core`, `LivingRoad` and `RoadLaw` with three test files into a console program (no game).
It checks:

- the catalog: 60 unique names, 15 families x 4, all attributes in 0..100;
- 12,600 decisions (60 profiles x 3 modes x 14 events x 5 seeds): sane finite speeds, memory updated, at
  least three distinct actions per profile, all 14 events and at least 10 actions reached, Chaos faster than
  Realistic;
- all 60 profiles reachable in every mode; rain slows a cautious profile;
- control policy: never at traffic lights, never when blocked or stationary, radius and controller caps,
  Realistic < Balanced <= Chaos control ratio;
- 54,000 autonomous scene selections (never `None`, at least 5 scene types) and the brake/accelerate/select
  safety predicates;
- 9,041 LivingRoad checks (budgets, FPS governor, smoothing, turn rule, mission/emergency/player exclusion,
  context speed bounds) and 22 Road Law checks (classification, limits, weather, rush hour, drunk hours,
  siren path, fines).

They prove the pure rules and their bounds. They do not prove what the game does with the resulting tasks.

## Limitations

- GTA V Legacy with SHVDN 3 only. It compiles against SHVDN Enhanced but has not been run there.
- The wander takeover replaces the driver's own route for that car, so interference with other mods that
  steer ambient cars is possible.
- Config is read once at startup; hotkeys are fixed.
- Street classification depends on English street-name abbreviations returned by the game.
- Turn signals are inferred from heading changes, so some real turns are missed and some lane drifts light up.
- Police stops need a patrol car with a cop already driving nearby; they are rare (three in the sample log).
- No fine is charged and nothing is applied to the player; the sign is information only.
