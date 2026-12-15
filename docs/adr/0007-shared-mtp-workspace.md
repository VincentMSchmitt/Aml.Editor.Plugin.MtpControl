# 7. One workspace entry per MTP container, held by an open lock file and repacked on every save

## Status

Accepted (2026-12-14)

## Context

[The shared MTP base](0002-shared-mtp-base.md) keeps one MTP workspace on disk for every MTP plugin, because each plugin loads its own copy of the base and nothing is shared in memory. Every plugin opens through the same open step, finds every open MTP and its container origin, and may save and repack it.

What the editor and today's code do (research on concurrent access, 2026-12-14):

- Several AML Editor processes may run, each showing one document. The editor locks nothing: it reads an `.aml` and closes it, and saves by rewriting it in place. It tells plugins `DocumentSaved` after closing the file, in load order on the UI thread, also after a failed save.
- MTP Control unpacks into `%TEMP%\aml.editor.plugin.mtpcontrol\session-<process ID>-<GUID>\mtp-aml-<GUID>.aml`, keeps the container origin in its own memory, and on each save asks "Repack …?" unless the setting *Auto-repack on save* is on (off by default). The repack builds a `.tmp` beside the container, checks it, and calls `File.Replace` with a `.bak`. Nothing checks that the container is unchanged, and nothing stops two editors repacking one container. MTP Verification has a copy of the workspace code with its own folder, and also unpacks `.amlx` and `.zip`.
- Windows closes every handle of a process when it ends, also after a crash, so file share modes release themselves. A named mutex cannot separate two plugins, because all plugin callbacks run on the editor's one UI thread. An owner file, as Office's `~$` file, stays behind after a crash.
- Disk Cleanup removes temporary files unchanged for a week.
- The editor shows a document by its path, shortened in the middle to 70 characters, with the file name always kept. It adds every opened path to its recent-files list, and a plugin cannot change that list through the plugin contract.
- Each plugin may carry a different version of the base ([MTP base delivery](0006-mtp-base-delivery.md)), so the workspace format must hold between base versions that run side by side.

## Decision

**Place.** The workspace is `%LOCALAPPDATA%\Engineerium.Mtp\Workspace\`, owned by `Engineerium.Mtp`. Its name does not change between base versions.

**One entry per container.** The entry for a container is the folder named by the first 16 hex characters of the SHA-256 of the container's full path, as Windows resolves it. It holds the unpacked document, named after the container (`Pump.mtp` gives `Pump.aml`), and `origin.json`, the container origin record. A plugin learns the origin of any document whose path lies inside an entry by reading that entry's `origin.json`; there is no list in memory. Opening a container that already has an entry in the same editor uses it again.

**The container origin record** holds the container's path, the manifest entry's name, the container's SHA-256 when it was opened (updated after each repack the workspace makes), and a format version.

**The editor lock.** Each MTP plugin in the editor that shows the document holds a handle on `editor.lock` in the entry. The file is deleted when the last handle closes, and Windows closes the handles when the editor ends, also after a crash, so the lock never goes stale. The file names its holder: process ID and process start time (one editor run), plugin, user and time. A plugin that finds the lock held by its own editor run works on the entry; one that finds it held by another editor refuses to open the container: "Pump.mtp is open for editing in another AML Editor (vincent, since 14:02)." There is no read-only copy. The container file itself is not locked.

**The repack.** Every save of a workspace document repacks the container, with no prompt; the prompt and the setting *Auto-repack on save* go away. Every plugin that hears the save repacks, and the repack is idempotent:

1. It takes `repack.lock` in the entry, a file held open with no sharing for the length of the repack, waiting up to 10 s.
2. It checks that the saved document parses as CAEX: the editor also reports a failed save.
3. If the SHA-256 of the saved document equals that of the manifest inside the container, it stops: another plugin has done it.
4. It hashes the container. If the hash differs from the record, another program changed the container since it was opened, and nothing is overwritten. The user sees "Pump.mtp was changed by another program since you opened it at 14:02. Your saved changes are not in it yet." with **Save as a copy…** (default), **Overwrite** (the other version is kept as `Pump.mtp.bak`) and **Cancel** (the changes stay in the entry).
5. It builds and checks the new container as a `.tmp` beside it, swaps it in with `File.Replace` and a `.bak`, and records the new hash. If `File.Replace` leaves the container's name empty (`ERROR_UNABLE_TO_MOVE_REPLACEMENT_2`), it moves the new container into place; if that fails too, the message names both files.

A failed repack says "Repack failed: …" and leaves the change in the entry.

**Save As** detaches: the new file is an ordinary AML document, the container keeps its last repack, the entry closes, and the panel says once "Saved as a plain AML file. Pump.mtp was not changed."

**Clean-up.** An entry is removed when its editor stops showing the document: closed, another document opened, the editor closed, or the plugin deactivated. When an MTP plugin starts, it looks at entries whose lock is gone. One whose document equals the container's manifest is deleted. One that differs (a crash between save and repack, a failed repack, a cancelled conflict) is kept and never deleted automatically; the next open of that container says "Changes saved on 14 Dec at 20:10 never reached Pump.mtp." with **Open those changes** (default; the next save repacks them, with the change check) and **Discard them**.

**Files.** The workspace opens `.mtp` only. `.amlx` stays with the editor's own container handling; `.zip` is not an MTP file.

**Format versions.** `origin.json` and `editor.lock` carry a format version. Fields may be added freely, and a base ignores fields it does not know. A change that an older base would misread raises the version, and a base that finds a newer version than its own treats the entry as held by another editor.

**MTP Control's logs** are not part of the workspace, because they outlive its entries. MTP Control's Core writes the action log and the alarm log under `%LOCALAPPDATA%\Aml.Editor.Plugin.MtpControl\Logs\<PEA>\`. `<PEA>` is the MTP's module name plus the endpoint's host and port, for example `Bohrmodul (192.168.0.20-4840)`, with characters Windows does not allow in file names replaced by `-`. The format is JSON Lines (one JSON object per line, UTF-8, times in RFC 3339 with offset, a format version per line), one file per day and kind (`2026-12-14 actions.jsonl`, `2026-12-14 alarms.jsonl`), never deleted automatically. Each line is written through a file opened for appending only, so two editors connected to one PEA never mix lines.

Options weighed and rejected:

- **Keeping `%TEMP%`.** Disk Cleanup can remove a document that is still open.
- **One entry per open.** Two opens of one container never meet, so "one editor per container" cannot be checked.
- **A named mutex** does not separate two plugins on the editor's one UI thread. **An owner file** stays after a crash and blocks the next open.
- **A read-only copy for the second editor.** The user chose a plain refusal.
- **Keeping the repack prompt.** It would come once per plugin for one save, or need shared state for one yes or no. The editor writes its own `.amlx` containers on every save without asking.
- **Last-write time and size** to judge "up to date" or "changed on disk". The editor rewrites a file on every save, and Windows updates the time only when the writer closes the file.
- **Removing the workspace path from the recent-files list** by reflection into the editor's internal settings, or opening through a stream. The first breaks with any editor update; the second leaves the document without a path, so it cannot be saved in place.
- **CSV or plain-text logs.** CSV breaks on commas and quotes in values; plain text cannot be evaluated.

## Consequences

- Saving means "save my MTP", as it does for `.amlx`. The previous container is always one step back in `.bak`.
- No change made on disk by another program is overwritten silently, and no saved change is lost to a crash.
- The editor's recent-files list shows workspace paths; a line whose entry is gone gives "file not found". Accepted.
- The editor header shows `…\Workspace\...\Pump.aml` instead of a GUID name.
- When MTP Verification moves onto the base, it drops its own `.amlx` and `.zip` unpacking.
- MTP Control 2.0.0 deletes its old `%TEMP%\aml.editor.plugin.mtpcontrol\` folder once.
- If a plugin forgets to close its `editor.lock` handle, the container stays locked until that editor exits.
- A container reached by two different paths (a mapped drive and its network path) gets two entries, so the lock does not cover that case.
