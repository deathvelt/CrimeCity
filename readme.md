# CrimeCity

An audio-only game in C# on .NET 10 and MonoGame, built on the Spear framework. It began as a copy of DreamscapeRPG with the multiplayer parts taken out, and its physics turned 3D. See [docs/notes.md](docs/notes.md) for how it's built.

## Building and running

Spear is expected at `../C# games/spear`, beside the other C# games. Build with `dotnet build CrimeCity.slnx` using the .NET 10 SDK, and run with `dotnet run --project CrimeCity/CrimeCity.csproj`. Releases are compiled ahead of time to a native exe, which needs Visual Studio's C++ tools installed; builds and `dotnet run` don't. A copy run this way doesn't update itself; only copies installed from a release do.


## Releasing

Commit what you want to ship, then run `pwsh ./release.ps1`, optionally with `-Notes "What changed."` and `-Version 0.2.0`. Left out, the version is the last release's with its last number raised by one. The script builds a self-contained copy, packages it against the previous release so installed copies download only what changed, pushes the branch and publishes the release on GitHub. `-DryRun` builds and packages without publishing, to try it out.

To give the game to someone new, send them one of the two links the script prints at the end: the installer, or the portable zip, which they unzip into any folder they can write to, such as a games folder or a USB stick, and run CrimeCity.exe from, with nothing installed. A portable copy updates itself in place, the same as an installed one. Both are only built for the first release and when you pass `-Downloads` (or `-Installer`), because each is as big as the game; an older one still works, installing or unzipping its version, which then updates itself on first start. Passing `-Downloads` before inviting someone saves them that second download. The installer for their user, with no administrator rights, and adds a desktop shortcut.

Installed copies check for updates when they start and download a new version in the background, saying so. The update choice in the main menu shows the progress, and can pause, resume or cancel the download, or restart into the new version once it's ready. A downloaded version also installs by itself when the game is quit.
## Keys

- The arrow keys walk: up is north, down is south, left is west and right is east. Hold Control to run.
- C says where you are and which way you last moved; H says your health.
- B opens the map builder menu, and Escape closes it. Escape in the game itself returns to the main menu.
- The bracket keys move between message buffers, and comma and period move through a buffer's messages.
