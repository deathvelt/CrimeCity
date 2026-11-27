# Entity mutual separation (removed 2026-08-18)

Verbatim copies of the entity-vs-entity collision *response* system, removed from the game
after measurement showed its cost was structural rather than tunable. Kept here because most
of it was never committed, so git history does not hold it.

## Why it was removed

The server separated overlapping players (`ManifoldResolution`) but the client could not
predict that separation — remote players are interpolated in the past, so the client replays
its inputs with no contact in them. Measured in `DreamscapeRPG.NetSim --collision` (contact drill,
n ≈ 2400-3100 per scenario):

- The server's push was tiny and latency-independent: `corr mean ≈ 0.004` units/tick everywhere.
- Prediction error during contact scaled with the *player's own speed × RTT* — the replay
  amplifier, not the push: 0.086 max at LAN, 0.82 at 40 ms, 2.12 at 120 ms, **3.36 at 200 ms**
  (1.9 collider widths). Without collision: exactly 0.000000 at every latency, every loss rate.
- Live 39-dummy run also produced: burial ratchet (Y-manifolds teleport bodies into the floor,
  grounded skips gravity, nothing recovers), 20,539 residual overlaps (broadphase acquired once
  outside the iteration loop), 113 missed pairs (resolution moves bodies without
  `Spatial.Update`), and solver gaps (50/50 split ignoring Mass/IsKinematic, no slop).

Design direction instead: contact *detection* as ability events (tackle, backstab, leap) with
one-off authoritative impulses — see docs/notes.md, "Entities don't push each other".

## What was removed from where (restoration map)

- `DreamscapeRPG.Shared/Physics/CollisionResolution.cs` — deleted outright (`ManifoldResolution`,
  `ClampToMap`, the dead client branch).
- `DreamscapeRPG.Shared/Physics/PhaseChecking.cs` — stripped to `ContactManifold` +
  `TryComputeManifold` (now a pure function, `record` param and probe call removed).
  Removed: `ResolveCollisions`, `BroadPhaseCheck`, `NarrowPhase`, `VerifyBroadphase`,
  `CheckResiduals`, the reuse buffers.
- `DreamscapeRPG.Shared/Physics/CollisionProbe.cs` — deleted (telemetry for the deleted pipeline).
- `DreamscapeRPG.Shared/Physics/PhysicsSystem.cs` — `IsClient` field removed (only gated the deleted
  client branch of `ManifoldResolution`).
- `DreamscapeRPG.Server/serverhandler.cs` — `_physics.ResolveCollisions(iterations: 2)` call removed
  from the tick loop (after `_physics.Step`).
- `DreamscapeRPG.Server/core/ServerTickProbe.cs` — `CollisionProbe` stats field, `Drain()` call and
  `FormatReport()` embed removed from the summary.
- `DreamscapeRPG/states/game.cs` — `_physicsSystem.IsClient = true` and two `CollisionProbe.FormatReport()`
  embeds removed.
- `DreamscapeRPG.NetSim` — `--collision` mode reworked into `--entities` (verifies entity independence
  and measures view staleness instead of measuring the push model).

To restore: copy the three .cs files back into `DreamscapeRPG.Shared/Physics/`, re-add the call sites
listed above, and re-read the "Entities don't push each other" section of docs/notes.md for the known solver gaps
before trusting it in a crowd.
