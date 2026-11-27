# CrimeCity

An audio-only game in C# on .NET 10 and MonoGame, built on the Spear framework. It began as a copy of DreamscapeRPG with the multiplayer parts taken out, and its physics turned 3D. See [docs/notes.md](docs/notes.md) for how it's built.

## Building and running

Spear is expected at `../C# games/spear`, beside the other C# games. Build with `dotnet build CrimeCity.slnx` using the .NET 10 SDK, and run with `dotnet run --project CrimeCity/CrimeCity.csproj`. Releases are compiled ahead of time to a native exe, which needs Visual Studio's C++ tools installed; builds and `dotnet run` don't. A copy run this way doesn't update itself; only copies installed from a release do.

## Releasing

The easy way is the releaser window: `dotnet run --project CrimeCity.Releaser`. It lists the releases on GitHub, fills in the next version, and has a notes box, checkboxes for the installer, the portable zip and a dry run, a Release button, and a rollback section. It announces each step as it happens and ends with a message giving the result and the download links; Ctrl+C copies a message box's text. It runs `release.ps1`, which works the same from a terminal.

Commit what you want to ship, then run `pwsh ./release.ps1`, optionally with `-Notes "What changed."` and `-Version 0.2.0`. Left out, the version is the highest release's with its last number raised by one; a version at or below one already released is refused. The script builds the game, packages it against the previous release so players download only what changed, pushes the branch and publishes the release on GitHub. `-DryRun` builds and packages without publishing, to try it out.

To give the game to someone new, send them a link the script prints at the end: the installer, which installs for their user with no administrator rights and adds a desktop shortcut, or the portable zip, which they unzip into any folder they can write to, such as a games folder or a USB stick, and run CrimeCity.exe from, with nothing installed. A portable copy updates itself in place, the same as an installed one. Each is as big as the game, so they're only uploaded for the first release and when asked for: `-Installer`, `-Portable`, or `-Downloads` for both. An older one still works, installing or unzipping its version, which then updates itself on first start; uploading a new one before inviting someone saves them that second download.

To put players back on an older version, roll back: `pwsh ./release.ps1 -RollbackTo 0.1.3`. That version's build is published as the next version, so players get it as an ordinary update and later releases carry on from it. Your code stays as it is; add `-RestoreCode` to also restore the game's folders to that version in a new commit, so your next changes start from it.

Installed copies check for updates when they start and download a new version in the background, saying so. The update choice in the main menu lists the status, how much is downloaded and left, the speed and time left, and the versions, and has buttons to pause, resume or cancel the download, or to restart into the new version once it's ready. A downloaded version also installs by itself when the game is quit.

## Keys

- The arrow keys walk: up is north, down is south, left is west and right is east. Hold Control to run.
- C says where you are and which way you last moved; H says your health.
- B opens the map builder menu, and Escape closes it. Escape in the game itself returns to the main menu.
- The bracket keys move between message buffers, and comma and period move through a buffer's messages.
