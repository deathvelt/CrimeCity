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

At start-up the game checks quietly and, finding a newer version, downloads it straight away. Everything the updater wants said is queued and spoken by the game on its own thread. While the update screen is open it drops that news instead, because the screen rebuilds its list on every phase change and the list announces the new status itself; otherwise everything would be said twice.

Velopack's own downloader starts every file from scratch, so ResumableDownloader replaces it. Each file goes to a partial file named by a hash of its URL, in partial-downloads under the install root, because Velopack deletes its own temporary file before every download and clears everything else from its packages folder afterwards. Resuming sends a Range request with If-Range and the file's ETag, so a release replaced since the pause comes back whole rather than spliced onto the old one's first half. Bytes without a strong ETag beside them are never resumed. A finished file is moved, not copied, to where Velopack wants it, so a file that then fails Velopack's checksum is gone and the next attempt starts clean.

Network drops, stalls of 30 seconds with no data, 5xx answers, 408 and 429 are retried up to eight times with doubling waits, each attempt resuming. A full disk and a 404 fail at once.

Pausing cancels the download and keeps the partials; cancelling also deletes them. When a delta download is cancelled, Velopack catches it and falls back to the full package with the same cancelled token, which is why the downloader checks the token before touching anything. Velopack downloads every delta again after a pause; only the interrupted file resumes, which costs little since deltas are small.

A downloaded version installs when the game quits, through WaitExitThenApplyUpdates, or at once from the update screen. Velopack replaces the installed copy's folder whole, so logs go to the install root's logs folder instead of beside the exe.

While the update screen is open, each new percentage plays sounds/UI/progress.ogg, no more than about eight times a second, at a pitch of 2 to the power of (percent - 50) / 50: an octave below at the start and an octave above at the end. Spear makes clips only from files, so the beep is synthesized once with ffmpeg rather than at runtime: `ffmpeg -f lavfi -i "sine=frequency=440:sample_rate=44100:duration=0.07" -af "afade=t=in:st=0:d=0.008:curve=hsin,afade=t=out:st=0.02:d=0.05:curve=hsin,volume=0.6" -ac 1 -c:a libvorbis -q:a 8 progress.ogg`. It peaks about 16 dB below the menu click, with an average level close to the confirm sound's.

## Releasing

The game is published as separate files rather than one exe. Velopack compares releases file by file, so a code change ships as a delta of a couple of megabytes against a full package of about 65; as a single file, the whole exe would change with every build. The publish step that tidies DLLs into lib only runs for single-file builds, since moving the runtime's own DLLs away from the exe breaks a multi-file build.

release.ps1 downloads the previous release's full package before packing, because vpk needs it to build the delta, and deletes its work folder afterwards to give the space back. It passes --runtime win-x64 to vpk, which otherwise packs as 32-bit. It refuses uncommitted changes, pushes the branch before uploading so the release tag's commit exists on GitHub, and offers to stop when the commit email isn't a GitHub noreply address, since the repository is public.

GitHub allows 60 unauthenticated API requests an hour from one address. A check costs two, and each package download one per attempt, so this only bites a household restarting the game dozens of times an hour.
