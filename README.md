# Subtitle Editor for Jellyfin

Spotted a typo or a badly timed subtitle while watching? Fix it right there in the Jellyfin web player.

Subtitle Editor adds an edit button next to the subtitle button. Pause on the wrong line, correct it, press Save,
and the player shows the fix straight away. Your original subtitle file is always kept as a backup.

![Screenshot](docs/Screenshot_20261025_203955.png?raw=true)

## What it can do

- Fix the text of any subtitle line.
- Change when a line appears and disappears.
- Add a line that is missing.
- Start a brand new subtitle track for a video that has none.
- Edit subtitles that are built into the video, by saving an editable copy next to it. The video itself is never
  touched.
- Let other people suggest fixes for you to approve.
- Undo everything with one click: **Revert to original**.

It works with `.srt`, `.vtt`, `.ass` and `.ssa` subtitles. Picture-based subtitles (PGS, VobSub) can't be edited.

## What you need

- Jellyfin 12.3 or newer.
- The [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) plugin. Subtitle
  Editor needs it to show its button in the player.

## Install

1. In Jellyfin, open **Dashboard → Plugins → Repositories** and add a new repository:
   - Name: `Subtitle Editor`
   - URL: `https://raw.githubusercontent.com/grandevr/Jellyfin-Subtitle-Edit/main/manifest.json`
2. Open the **Catalog**, find **Subtitle Editor** and install it. Install File Transformation too if you don't have
   it yet.
3. Restart Jellyfin.

Updates will then show up like they do for any other plugin.

## How to use it

1. Play something in the Jellyfin web player and turn subtitles on.
2. Click the edit button next to the subtitle button. The video pauses and the editor opens.
3. Fix the line, then press **Apply**. Use **Previous** and **Next** to move between lines.
4. Press **Save** when you're done, then **Reload subtitles** to see the result.

A few handy extras:

- **+ Add line** adds a new line. The pencil next to a line's times lets you change its timing.
- **Changes this session** lists everything you changed, with Undo for each one.
- Shortcuts: Ctrl+Enter applies, Ctrl+S saves, Esc closes the editor.

If the subtitle is built into the video, the button says **Make this subtitle editable**. Click it once and you can
edit it like any other subtitle.

## Who can edit

By default only administrators can edit. In the plugin settings you can:

- let all users, or only the ones you pick, edit and save directly, or
- let everyone else **suggest** fixes. Their changes wait for an administrator to approve or reject them, and
  nothing is changed until then.

## Settings

Find them under **Dashboard → Plugins → Subtitle Editor**. There you choose who can edit, review suggested fixes,
decide how many backups to keep and whether old ones are removed automatically, restore or download any backup, and
delete editable copies you no longer need.

## Your files are safe

- Before a subtitle is edited for the first time, the original is saved as a backup, and you can always go back to
  it. Backups are kept until you delete them, unless you turn on automatic removal in the settings, and any backup
  can be restored from the settings page.
- Only the lines you change are changed. Everything else in the file stays exactly as it was.
- If someone else changed the file in the meantime, Save stops and tells you instead of overwriting their work.
- Uninstalling the plugin leaves your subtitles and backups where they are.

## Licence

GPL-3.0, see [LICENSE](LICENSE).
