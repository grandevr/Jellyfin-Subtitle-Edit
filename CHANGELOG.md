# Changelog

Jellyfin shows versions with four numbers; the plugin's folder is named after it (`SubtitleQuickEdit_1.2.2.0`). The
Release workflow copies the section of the version it releases (rename "Unreleased" to the version when bumping it) into `manifest.json`, so Jellyfin shows it as the
version's changelog.

## Unreleased

- New: the editor panel follows the Jellyfin theme. Its colours come from the display theme the user picked
  (including the light themes), and its buttons and text boxes are Jellyfin's own, so the server's Custom CSS
  (Dashboard > Branding) changes their colours, corners and fonts like it does everywhere else in Jellyfin.
- New: a Backups list in the plugin settings. It shows every backup grouped by subtitle file (original, earlier
  versions, restore points, replaced and deleted files), and each one can be restored, downloaded or deleted. A restore
  keeps the file as it was as a new backup first, so it can be undone the same way.
- New: "Remove old backups automatically" in the plugin settings, off by default. When on, a daily scheduled task
  ("Remove old subtitle backups") removes earlier versions and restore points older than the days you set (180 by
  default); originals and copies of replaced or deleted files only when "Also remove originals" is ticked too.

## 1.4.0.0

- New: start a new subtitle track from scratch. For users who may save directly, the edit button is always in the
  player, also with subtitles off, and shows as soon as the player's controls do. With no editable subtitle on, the
  panel offers a new track (with a language for its name); the first Save writes `{video}[.{language}].srt` next to the
  video and restarts playback on it. Admins see these files with the editable copies in the settings page.
- Fix: the edit button no longer stays hidden in a browser tab that was open while the server restarted. When the
  check of what the user may do fails, the editor now asks again a few seconds later instead of never.

## 1.3.0.0

- New: change the times of an existing line: the pencil next to a line's times opens the Add line form for that line. Works
  for SRT, WebVTT and ASS/SSA; only the two times change, everything else on the line stays. Users who submit changes
  for review can suggest new times too.
- Fix: with "Original + last N saves", many saves of one subtitle within the same millisecond, or after the server
  clock went back, could prune the newest backup instead of an older one.

## 1.2.2.0

- The panel says plainly that the player draws ASS subtitles itself, so a change shows after Save and Reload subtitles.

## 1.2.1.0

- Subtitle files up to 32 MB can be edited (was 8 MB). ASS tracks with a lot of typesetting are often over 8 MB.
- Parts of the panel that should be hidden stay hidden.

## 1.2.0.0

- Make an embedded text subtitle track editable: the plugin writes it as a file next to the video, in its own format
  for ASS/SSA and as SubRip for other text codecs, and playback restarts on it. The video is never changed.
- Admins can replace an existing file after a side-by-side comparison; the replaced file goes to the backups.
- The settings page lists the editable copies, with Delete.

## 1.1.0.0

- Edit WebVTT (`.vtt`) and ASS/SSA (`.ass`, `.ssa`) files as well as `.srt`.
- "Show style tags" toggle for ASS and VTT, off by default.
- Works with the player's own ASS renderer.
- Renamed to "Subtitle Editor".

## 1.0 (built as 0.2.0.0)

- Edit and add `.srt` lines from the web player, with a changes list, Save and Reload subtitles.
- Backups of the original, Revert to original, Undo of saved changes.
- User submissions for admin review, and "Allow user edits" for chosen users.
