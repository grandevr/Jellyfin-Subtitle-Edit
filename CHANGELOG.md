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
- Fix: a plain-English subtitle file (only ASCII letters, no byte-order mark) can now take a typographic apostrophe
  (’, which phone keyboards type), an accented letter and similar. Such a save used to be refused with "would be read
  in a different encoding"; now the file gets a UTF-8 byte-order mark so Jellyfin keeps reading it correctly.
- Fix: text typed into a line but not applied is no longer lost when the panel closes (Escape, the next episode)
  or another line is shown. It is staged like Apply would, and text that cannot be staged yet (an empty line, say)
  stays in the list of changes as "failed" with the reason, kept in the browser with the other unsaved changes.
  Clicking it shows the line with the text and the error, ready to fix.
- Fix: Save no longer goes ahead when one of the text boxes has an error. Before, the other changes were saved and
  the refused text was lost.
- Fix: in ASS files, typing \N in a line is a line break, as ASS itself reads it. Before, the save failed with a
  server error.
- Fix: in ASS files, new times are staged rounded to the 10 ms the file keeps, so "Undo" on a saved timing change
  works and the list shows the times that are written.
- Fix: the last line of a subtitle that ends a little after the video (common, as the runtime is rounded) can get a
  new start time; only moving its end past the video is refused.
- Fix: the list of changes shows the right line number for a new line after a later save added a line before it.
- Fix: when several people save the same subtitle at once and its file has to be copied over in place (its owner
  cannot be matched), the others now get the usual "the file changed" answer instead of "the file is empty". Reading
  a subtitle waits until a save of it has finished.
- Fix: a video whose runtime Jellyfin reports as 0 no longer refuses every new line as "after the end of the video".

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
