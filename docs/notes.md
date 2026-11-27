# Engineering notes

## Axes

The world has X east, Y north and Z up, in metres, and a block is one metre on a side. A character's position is the point between its feet: its box is centred on it across the ground and rises from it by its height, 0.6 by 0.6 by 1.8.

The arrows are fixed compass directions, not turns: up is north, down south, left west and right east. The listener always faces north for the same reason, so a sound to your right is east of you whichever way you last walked.

OpenAL has x right, y up and negative z ahead. SoundOptions.ToAudio is the one place world positions become audio positions: X stays, Z becomes y, and Y becomes negative z. Anything that hands a position or a size to the audio engine goes through it, or through SoundOptions.At, which calls it. A size, such as an ambience box's extent, swaps the same axes but takes no sign.

## Physics

The rigid body drives X and Y together as one ground velocity towards the input direction, scaled to length 1, so a diagonal is no faster than a straight line and the body turns and stops along a straight path. Z belongs to gravity, which only applies while the body isn't grounded.

Each step sweeps Z, then Y, then X, one axis at a time, each starting from where the last left the body. That order is part of the rule: falling settles before ground movement, and a body moving diagonally into a wall stops on one axis and slides along the other.

The sweep nudges every edge inward by a millimetre before flooring it to a block. Without that, feet resting exactly on a floor at z = 1 would count the floor block as in the way of horizontal movement, and a body exactly as wide as a gap couldn't pass through it.

A body is grounded when a solid block is under any part of its footprint, or when its feet are at the bottom of the map, which acts as a floor of its own. Landing publishes EvtOnGrounded on the entity's event bus with the fall speed and the block landed on; the footstep component turns that into a landing sound.

Every block but Air is solid. There's no stepping up and no jumping, so a rise of even one block is a wall, and every drop is one-way: a pit with no way out traps you.

## Maps

A map is held in chunks of 16 by 16 by 16 blocks, created only where something is placed. A chunk's key packs its three coordinates into one long at 21 signed bits each, which reaches about a million chunks each way per axis.

Map files live in CrimeCity/areas/ and are read with Pidgin. A file opens with header lines in any order, `map name = "main"`, `map width = 60`, `map length = 30` and `map height = 10`, giving the size east to west, north to south, and upward. Elements follow, one per line, each with a box of blocks as six whole numbers: the lowest and highest X, then Y, then Z, inclusive at both ends.

- `tile 0 60 0 30 0 0 concrete` fills the box with a block type, named as in TerrainType. `air` clears blocks.
- `sound_source 0 0 0 0 1 2 dloop.ogg` plays a sound filling the box, on a loop, heard from its nearest point and all around once you're inside.

A line with an unknown keyword is skipped with a warning. An unknown block type fails the load, and the main menu says why.

The player spawns on the map named `main`, at the solid ground nearest the map's middle with room for a whole body above it.

## Odd-looking things

ZeroLog's interpolated log messages take primitives and enums but not vectors, so a position is logged as its three coordinates.

The sounds and areas folders are copied beside the build and found from AppContext.BaseDirectory, so an installed copy started from a shortcut finds them as well as one run from the project.

## Updates

Installed copies update through Velopack from the GitHub releases of the repository named in GameUpdater.RepoUrl; the release script reads that same constant, so the two can't drift apart. A copy that isn't installed, such as one run from the project, reports NotInstalled and does nothing, so development builds never touch the network.

At start-up the game checks quietly and, finding a newer version, downloads it straight away. Everything the updater wants said is queued and spoken by the game on its own thread. While the update screen is open it drops that news instead and says the status itself, once: the screen is a Spear list of what's known with Spear buttons for what can be done, and on every phase change it rebuilds the buttons, keeping focus in the same place, so Pause becomes Resume under the cursor. With focus on the list, the list announces the new status as it's refocused; with focus on a button, the status is spoken and then the button is.

Velopack's own downloader starts every file from scratch, so ResumableDownloader replaces it. Each file goes to a partial file named by a hash of its URL, in partial-downloads under the install root, because Velopack deletes its own temporary file before every download and clears everything else from its packages folder afterwards. Resuming sends a Range request with If-Range and the file's ETag, and then also compares the ETag on the slice that comes back with the saved one, discarding the partial and starting over if they differ. The second check is what actually protects against splicing on GitHub: its asset storage honours ranges and sends strong ETags but ignores If-Range, returning the slice whatever ETag it's given. Bytes without a strong ETag beside them are never resumed, and a resume answered from the wrong offset or with a range the server can't meet also discards the partial, so retries don't repeat the same failure. A finished file is moved, not copied, to where Velopack wants it, so a file that then fails Velopack's checksum is gone and the next attempt starts clean.

Network drops, stalls of 30 seconds with no data, 5xx answers, 408 and 429 are retried up to eight times with doubling waits, each attempt resuming. A full disk and a 404 fail at once.

Pausing cancels the download and keeps the partials; cancelling also deletes them. When a delta download is cancelled, Velopack catches it and falls back to the full package with the same cancelled token, which is why the downloader checks the token before touching anything. Velopack downloads every delta again after a pause; only the interrupted file resumes, which costs little since deltas are small.

A downloaded version installs when the game quits, through WaitExitThenApplyUpdates, or at once from the update screen. Velopack replaces the installed copy's folder whole, so logs go to the install root's logs folder instead of beside the exe.

While the update screen is open, each new percentage plays a beep, no more than about eight times a second, at a pitch of 2 to the power of (percent - 50) / 50: an octave below at the start and an octave above at the end. The beep is synthesized in Tones, a 440 Hz sine rendered once into a clip through Spear's ClipLibrary.Add, and pitched rather than rendered per step. Its peak, 0.076 of full scale, sits about 16 dB below the menu click, with an average level close to the confirm sound's.

The update screen's downloaded, remaining, speed and time-left lines come from DownloadMeter, which ResumableDownloader feeds with every file's bytes on disk through BytesProgress. The total is set when a download starts by repeating Velopack's own choice between deltas and the full package (deltas when there's a local package, at most ten of them, adding up to no more than the full one), and grows if Velopack falls back mid-way. Bytes already on disk from before a pause count as downloaded. The speed is the bytes over about the last four seconds, measured up to now, so a stalled download slows to nothing instead of holding its last speed, and it starts over on resuming, so a pause doesn't drag it down. Sizes and times are written out as words, since a screen reader spells MB letter by letter.

## Releasing

Releases are compiled with native AOT: the game and the parts of .NET it uses become one native CrimeCity.exe of about 15 MB, beside the native libraries and the sounds. It starts without a JIT and never stalls compiling code mid-game. Measured once, as a snapshot to re-derive: AOT took the full package from 64 MB to 31, and leaving out unused files from 31 to 14; a small code change ships as a delta of about 1 MB, since it rewrites parts of the one exe rather than one small DLL.

Builds and dotnet run still use the JIT. PublishAot turns on the AOT and trimming analyzers in every build, so code native AOT can't compile, such as reflection over types it can't see or the reflection-based JSON serializer, shows up as a warning at build time. The map lexer reads JSON with JsonDocument for that reason, the builder menu names each form's type with typeof where it opens it, so AOT keeps that type's fields, and Program no longer loads assemblies from lib, since there are none to load. Pidgin reports one summary warning about generic types that nest beyond the depth AOT expands; the physics check, published as a native AOT program, parses main.map and passes, so the map grammar stays within it.

Published builds leave out files the game never loads, in the LeaveOutUnusedFiles step of CrimeCity.csproj: Steam Audio's four files, which come through Spear for its GraphAudio sound system and were 12 of the 31 MB, the lib folder of DreamscapeRPG's older native copies with Tolk and SoLoud, and Spear's slib copy of TolkDotNet. A published build that was played, walked and taken to the update screen had loaded only OpenAL32, prism, SDL2 and sndfile from its folder. glfw3, miniaudio and openal.dll weren't loaded either but stay, since MonoGame or a library could load them in a situation that test didn't reach. If CrimeCity starts using Spear's GraphAudio sound system, Steam Audio has to come off the list. vpk builds deltas with BestSize, which made a small AOT change's delta 1.06 MB instead of 1.8.

AOT links with Visual Studio's C++ tools, found through vswhere.exe, which release.ps1 puts on the path from the Visual Studio Installer folder. The .NET 10 SDK installed here bundles runtime 10.0.11, which has CVE-2026-111497, so the project pins the AOT compiler and the published runtime to 10.0.15; the compiler then warns that an explicit reference to it can cause versioning problems, which is expected while both are pinned to the same version. Raise the pins with each .NET 10 patch, or remove them once the installed SDK bundles a newer runtime.

Every release has to upload its full package, about 14 MB: Velopack's update check takes the newest full package in the feed as the target, so a release with only a delta would be invisible. vpk builds the delta from whatever full packages are in its output folder, so release.ps1 keeps the last released one in %LOCALAPPDATA%\CrimeCity-release-cache and uses it when its SHA-256 matches the one the latest release's feed lists, downloading it with vpk only when it doesn't. The downloads for new players, the installer and the portable zip, each as big as the full package, are uploaded only for the first release or when asked for with -Installer, -Portable or -Downloads for both; an older one installs or unzips its version, which updates itself on first start, so the script prints links to the newest release that has each. vpk refuses to skip both, so the script always lets it build them and, when one isn't wanted, deletes it and takes it off assets.win.json, the list vpk upload sends. The work folder is deleted afterwards to give the space back. It passes --runtime win-x64 to vpk, which otherwise packs as 32-bit. It refuses uncommitted changes, pushes the branch before uploading so the release tag's commit exists on GitHub, and offers to stop when the commit email isn't a GitHub noreply address, since the repository is public.

Versions only go up. The next version is the highest published release's plus one, and a -Version at or below it is refused, because Velopack keeps downloaded packages: a player who had a version could have it installed from their own disk if the number were reused. An interrupted upload leaves a draft release under its tag; the next run with that tag deletes the draft and carries on, while a published release under it stops the run. A system-wide lock keeps two runs from sharing the work folder, which each run empties first; Windows releases it when the process ends, however it ends.

Rolling back publishes an old version's build as the next version, rather than withdrawing the newer releases so players drop down to it. Withdrawing would need Velopack's downgrade setting in the game, would break the chain of deltas, which assumes each version builds on the one before, and the next release would reuse a number some players already had. With -RollbackTo the old version is built from its tag in a git worktree beside the repository, at the same depth so the relative path to Spear still works, and the release is tagged at that old commit, which is on GitHub already, so nothing is pushed. It builds against today's Spear, since Spear isn't versioned with CrimeCity, so a version from before a breaking Spear change won't build. -RestoreCode instead restores CrimeCity and CrimeCity.Shared to the old version in a commit, leaving the tooling and docs, and releases that.

CrimeCity.Releaser is a Windows Forms window over release.ps1: it reads the release list with the GitHub CLI, passes the choices as arguments, and runs the script with -NonInteractive, under which the questions it would ask in a terminal are answered no and explained. It sets NO_COLOR so PowerShell's errors arrive as plain text, takes an error's message from the last barred line of PowerShell's error block, and announces the script's step lines through UI Automation notifications. Its options, output reading and release list are separate from the form so they can be tested without opening it.

A portable copy is the zip unzipped anywhere: a small CrimeCity.exe launcher at the top, Update.exe, a .portable marker, and the game in current/. Velopack's locator then reports that folder as the root, so the updater keeps its partial downloads and the game its logs inside it, and updates replace current/ in place; the launcher starts whatever is there. Nothing in the game treats portable copies differently. They need a folder their user can write to, or updating fails with a file that couldn't be written.

GitHub allows 60 unauthenticated API requests an hour from one address. Only the list of releases goes through the API, once per check; without a token, Velopack fetches every release's feed and every package through their ordinary download links, which don't count. Velopack reads the newest 10 releases and merges their feeds, so a copy up to 10 releases behind, such as one from an older installer, chains the small deltas forward; one further behind downloads the latest full package.
