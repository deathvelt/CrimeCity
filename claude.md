# CrimeCity

An audio-only game in C# on .NET 10: a MonoGame game and a shared library holding the simulation. It was copied from DreamscapeRPG (../C# games/DreamscapeRPG) on 2026-11-27, keeping its layout but none of its multiplayer: there's no server, no packets, no prediction or interpolation, and the items, inventory, weapons and cues that ran through them went with them. The physics is 3D. The engine, Spear, is at ../C# games/spear.

## Working agreement

Never modify ../C# games/DreamscapeRPG or Spear from here; they're separate projects. Read them if useful.

Use current best practices and modern C# idioms, avoid duplicated functionality and half-built systems, and think each new system through before building it. Explain code that's written, including its subtleties.

Commits come at milestones, not after every edit, and carry no attribution trailer. Notes aren't hard-wrapped: one paragraph per line. The user reads with NVDA, so write prose and short lists, not wide tables.

## Where things are

- CrimeCity/: the game. Program.cs and Game1.cs start it, Core/ registers the session's services and spawns entities, Core/Updating/ checks for, downloads and installs updates, classes/ holds the player, its controller, footsteps, sound placement and map ambience, and states/ holds the main menu, the game, the update screen and the builder menu. Map files are in areas/.
- CrimeCity.Shared/: the simulation, with no MonoGame or audio in it. Physics/ is the rigid body, colliders and the sweep, maps/ the block map, its loader and spawn placement, parser/ the map file parser, and models/ and shared data/ the entities and their templates.
- attic/: removed systems with notes on restoring them; collision-separation came from PTSD by way of DreamscapeRPG and is still 2D.
- release.ps1: builds, packages and publishes a release to GitHub, which installed copies update to, and rolls players back with -RollbackTo.
- CrimeCity.Releaser/: a Windows Forms window over release.ps1, with the release list, the choices and the script's output.

## Docs

- docs/notes.md: engineering notes, meaning rules that break quietly, reasons behind odd-looking decisions, the map format, and how updates and releases work. When a change creates one of those, add it there.

## Build and run

- Build with `dotnet build CrimeCity.slnx`. A running game, or a language server holding files, can lock them and fail the build with MSB3027; build into another folder or close what holds them. Builds use the JIT; releases are native AOT, so keep the build free of AOT and trimming warnings (IL2xxx and IL3xxx), which mean code a release can't compile.
- Run with `dotnet run --project CrimeCity/CrimeCity.csproj` from anywhere; sounds/ and areas/ are copied beside the build and found there.
- Release with the releaser window, `dotnet run --project CrimeCity.Releaser`, or `pwsh ./release.ps1`; it needs a clean tree and the GitHub CLI signed in. `-DryRun` packages without publishing.
