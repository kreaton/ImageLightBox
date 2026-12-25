# ImageLightBox

[![Release](https://img.shields.io/github/v/release/kreaton/ImageLightBox)](https://github.com/kreaton/ImageLightBox/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Windows](https://img.shields.io/badge/platform-Windows-lightgrey)
![.NET 10](https://img.shields.io/badge/.NET-10-lightgrey)
![WPF](https://img.shields.io/badge/UI-WPF-lightgrey)
[![GitHub stars](https://img.shields.io/github/stars/kreaton/ImageLightBox?style=flat&logo=github&color=yellow)](https://github.com/kreaton/ImageLightBox/stargazers)

⭐ If ImageLightBox earns a place on your machine, [star it on GitHub](https://github.com/kreaton/ImageLightBox) — it's free, made by one developer, and stars are how other people find it. I'd also be grateful if you <a href="https://www.buymeacoffee.com/phejndorf"><img src="https://img.shields.io/badge/buy%20me%20a%20coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=black" alt="buy me a coffee ☕" align="top"></a> to show your appreciation.

⬇️ **[Download the installer](https://github.com/kreaton/ImageLightBox/releases/latest/download/ImageLightBox-win-Setup.exe)** · [How to install](#install)

![ImageLightBox: clean up a pile of photos, one key at a time](images/banner.png)

**Clean up a pile of photos fast.**

Page through thumbnails of every file under a folder (or only the folder itself), and delete, move or copy as you go, one file at a time or a whole selection at once.

▶️ **[Watch the video on YouTube](https://youtu.be/5C_7f7iljIc)**

## Install

**[Download the installer](https://github.com/kreaton/ImageLightBox/releases/latest/download/ImageLightBox-win-Setup.exe)** and run it. If your PC doesn't have the .NET 10 Desktop Runtime yet, the installer adds it.

The installer isn't code-signed and not many people have downloaded it yet, so expect warnings along the way.

The [illustrated install guide](https://kreaton.github.io/WindowsApps/#install) shows each step, and also covers [other blockers](https://kreaton.github.io/WindowsApps/#blocked) such as Smart App Control, antivirus and work PCs.

**You only need to install it once: the app updates itself.** It checks for a newer version each time it starts, downloads it in the background and installs it when you close the app.

## Using it

Enter a source folder and press Enter, or click **Open**, which does the same and also rescans the folder that's open. The ↑ button after **Browse** (or Alt+Up) opens the folder one level up. Files show up while the scan runs, sorted like Explorer, one folder at a time with subfolders after it. Untick **Subfolders** at the bottom to show only the folder's own files.

JPEG, HEIC, PNG, GIF, BMP, TIFF and WebP files show as pictures. Videos such as `.mp4` and `.mov` show a frame from the video, with a ▷ badge, in every format Windows itself can play (HEVC needs Microsoft's HEVC Video Extensions). Anything else gets an icon with its type and file name, and can be deleted, moved or copied just the same.

Left-click selects a file and shows its EXIF on the left, or for a movie its duration, size and camera details. Right-click a file for everything you can do with it: delete, move, copy, copy link, copy image, rename, full screen, map, and the fixes below. Each has a key too. After a delete or move the next file moves into its place and is selected, ready for the next decision.

To delete, move or copy several files at once, select them first: Ctrl+click adds or removes a file, Shift+click selects everything from the last file clicked, Space adds or removes the selected file, and Ctrl+A selects all files. Selected files get a ✓ badge, the selection stays while you page, and the bottom bar shows how many are selected. Delete, M and C (and the right-click menu, which shows the count) then act on all of them: move and copy ask for a folder, and a name that is taken becomes "name (1).jpg" as always. Deleting several files always asks first. After a copy the files stay selected, so you can copy them somewhere else too. Dragging one of them out drags them all. Esc clears the selection.

| Key | Action |
| --- | --- |
| Page Up, Page Down, mouse wheel | Previous, next page |
| Home, End | First, last page |
| Arrow keys | Move the selection, across pages too |
| Ctrl+click, Shift+click | Select several files, or a range |
| Space | Add the selected file to the selection, or take it out |
| Ctrl+A | Select all files |
| Delete | Delete |
| M | Move to a folder, under the same or a new name |
| C | Copy to a folder, under the same or a new name |
| Ctrl+C | Copy link: the file's full path |
| Ctrl+Shift+C | Copy image: the picture itself, to paste into Paint, Photoshop or Word, or as a copy of the file in File Explorer |
| F2 | Rename |
| Enter or double-click | Full screen, or play a video |
| L | Show the location on a map |
| K | Keep this file, delete its duplicates |
| X | Fix the extension |
| T | Set the file date to the date taken |
| O | Open with the default program |
| E | Show in File Explorer |
| G | Download from the cloud |
| Ctrl+D | Favorite folders |
| Alt+Up | Up one level |
| Esc | Clear the selection, deselect, or leave full screen |
| F1 | About ImageLightBox |

Each thumbnail shows the file's date, yyyy-mm-dd hh:mm, above its name.

In full screen, the arrow keys step through files, and the letter keys, Delete, F2 and the Ctrl shortcuts work the same. The caption shows the file name and date.

**R** turns the picture a quarter clockwise, for one that is on its side. It only changes what you see: the file is not touched, and the picture is back as it was when you return to it.

Full screen changes files with a transition, chosen in the **Full screen** menu at the bottom, or with **V** in full screen:

- **Cut**: straight to the next file.
- **Fade out and in**: through black.
- **Slide**: the next file pushes the last one aside, from the right going on and from the left going back.
- **Slide projector**: the changer pulls the slide out, the lamp shines through the empty gate, and the next slide lands with a jolt, with the sound of the changer. **Projector click sound** in the same menu turns the sound off.

Paging fast skips the transitions, so holding an arrow key down still runs through files quickly.

## Dragging out and copying images

Drag a thumbnail, or the picture in full screen, out of the window and drop it on a folder, the desktop or an email to copy the file there, just as if you had dragged it from File Explorer. With several files selected, dragging one of them drags them all. The original stays where it is. Dropping it back on ImageLightBox does nothing.

Hold **Shift** as you start dragging to move the file instead of copying it. It leaves the list once it has been moved, and the next file takes its place. File Explorer does the move, so it is File Explorer that asks if the name is already taken there, and Ctrl+Z in File Explorer undoes it. **Confirm move** doesn't ask about a drag.

**Copy image** (Ctrl+Shift+C, or in the right-click menu) puts the picture itself on the clipboard, at full size and the right way up, HEIC included. Paste it into Paint, Photoshop, Word or a chat. Programs that read PNG from the clipboard keep its transparency; the rest get see-through parts on white instead of black. The file goes on the clipboard too, so pasting in File Explorer copies the file. Copy image is for pictures only: a video or other file can still be dragged out, or copied with **C**.

## Grouping and sorting

**Group** at the top picks how the files are laid out:

- **None**: one long run.
- **Folder**: each folder starts with a tile showing its path under the source folder and how many files it has. Click the tile to open that folder as the source. Folders come in the order of the scan.
- **Year and month**: each month starts with a tile. A file goes in the month it was taken when the checks have read that, and otherwise the month of its modified date, so files still in the cloud are never opened to find out. The months settle once the checks are done.

**Sort** next to it picks the order of the files, within each group when grouping:

- **Name**: the order of the scan, like Explorer.
- **Date, oldest first** (the default) and **Date, newest first**: by the file date shown under each thumbnail. By year and month, the months go the same way; by name they go newest first.

The header tile takes the place of one thumbnail, and the arrow keys step past it. Both choices are remembered.

## Favorite folders

Click the star after the source path to add the open folder to your favorites. It turns into a filled yellow star whenever a favorite is open; click it again to remove the folder.

Click **Favorites** (or press Ctrl+D) to see your favorite folders, sorted by name. Double-click a folder, or select it and press Enter, to open it. A folder that's gone, or whose drive isn't connected right now, is dimmed and can't be opened. It stays in the list so it works again once the drive is back. The ✕ button on each row (or Del) removes a folder from the list; the folder itself isn't touched.

## Files in iCloud, OneDrive and other clouds

Cloud providers such as iCloud, OneDrive, Dropbox and Google Drive can keep a file "online only": it's listed in the folder, but its content is still in the cloud, and any program that opens it downloads it. ImageLightBox never opens such a file by itself, so opening a folder of thousands of cloud photos downloads nothing.

- A file in the cloud has a ☁ badge. Its thumbnail is the one Windows already has cached, if any; otherwise the tile says **In the cloud**. The side pane shows its name, size and date, but no EXIF.
- **G** (or **Download from the cloud** in the right-click menu) downloads the selected file. It then shows, and is checked, like any other.
- Full screen downloads the file you're looking at, one at a time as you step through.
- Duplicates, extensions and dates aren't checked for files in the cloud; the bottom bar says how many were left out.
- Opening with the default program, copying and playing a video download the file too, as those need its content.

## Duplicates, wrong extensions and dates

After a scan, every file is checked in the background, and round tags appear at the top right of its thumbnail. Hover over a tag for the details, which are also listed first in the side pane.

- **D**: another file has exactly the same content, whatever it's called. Only files of the same size are read and compared. **K** keeps the selected file and sends its duplicates to the Recycle Bin, after asking.
- **E**: the extension doesn't match what the file really is, such as a PNG named `.jpg`. **X** renames it to the right extension, and **Update all extensions** in the bottom bar does it for every tagged file. Raw photos such as `.dng` are TIFF inside, and aren't flagged.
- **T**: the file's modified date is more than a minute from the date taken in its EXIF. **T** sets the file's created and modified dates to the date taken, and **Update all dates** in the bottom bar does it for every tagged file. The EXIF time is taken to be in this PC's time zone unless the camera recorded one.

## The map

Show on map, in the right-click menu or on L, is available for a file with a GPS position: most phone photos, and iPhone movies. It opens OpenStreetMap in a small window, which keeps following the selection until you close it, without reloading. Closing it only hides it, so it opens again at once.

Map tiles come from openstreetmap.org, so which part of the map you're looking at goes there, but only while the map window is open. The update check contacts GitHub when the app starts, and when you choose **Check for updates**. Nothing else leaves the PC. The window needs the WebView2 runtime that comes with Windows 11, and without it the map opens in your browser. The map page itself is drawn by [Leaflet](https://leafletjs.com) 1.9.4, in `ImageLightBox.Wpf\Map`.

If the page hasn't loaded after 15 seconds, the window offers to open the place in your browser instead. Each loading stage is timed in `%LOCALAPPDATA%\ImageLightBox\map.log`, which never holds a location.

## Videos

Enter, double-click, and the menu item that says Play for a video all open it in its default player. Its thumbnail comes from Windows: the one File Explorer shows, or else a frame Windows decodes from about a second in, which is how videos inside the iCloud folder get one, since iCloud doesn't let Explorer make thumbnails there.

## Good to know

- **Thumbnail size**, at the bottom. Standard always fits four images, following the window size. The fixed sizes fit as many as the window has room for.
- **Delete goes to the Recycle Bin**, also with confirmation turned off. Deleting several selected files always asks first, whatever **Confirm delete** says. Folders without a Recycle Bin, such as most network shares, delete for good.
- **Move and copy suggest the file's own name.** Pick a folder and press Enter to keep it, or type a new one. A name typed without an extension keeps the file's own, and a new name in the file's own folder renames it. With several files selected, you pick only a folder and each file keeps its name; files already in that folder stay put.
- **Nothing gets overwritten.** With **Subfolders** on, the scan is recursive, so names often clash when moving into one folder: the later one becomes `name (1).jpg`. The same goes for a name you type that is already taken.
- **Holding a key down doesn't repeat** delete, move or copy, so a stuck key can't run through a folder.
- **HEIC needs nothing from the Microsoft Store.** Magick.NET decodes it, at the price of about 25 MB of native code. A HEIC decodes in full even for a thumbnail, so these are slower than JPEGs, which WIC scales while decoding.
- **Paging is instant once decoded.** Up to 1 GB of images stays in memory, and the pages around the current one load ahead of time.
- **Hidden and system files and folders are skipped**, and so are symlinks and junctions, which can loop.
- Settings live in `%LOCALAPPDATA%\ImageLightBox\settings.json`.

## Credits

Made by Per Hejndorf, with Claude (Anthropic). The same credits are on the About card, behind the info button at the top right.

- [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) by Drew Noakes (Apache-2.0), for EXIF and movie metadata
- [Magick.NET](https://github.com/dlemstra/Magick.NET) by Dirk Lemstra (Apache-2.0), for HEIC
- [Leaflet](https://leafletjs.com) by Volodymyr Agafonkin (BSD-2-Clause), for the map page
- Map data © [OpenStreetMap](https://www.openstreetmap.org/copyright) contributors
- WebView2 by Microsoft, for the map window
- Segoe Fluent Icons by Microsoft
- [Velopack](https://velopack.io), for installs and updates

© 2026 Per Hejndorf

---

## For developers

| Project | Description |
| --- | --- |
| `ImageLightBox.Core` | Scanning, file actions, grid maths, grouping, EXIF, favorites and cloud placeholders, with no UI |
| `ImageLightBox.Wpf` | The app, built with WPF's Fluent theme in dark and styled like [Audiofile Player](https://github.com/kreaton/AudiofilePlayer) |
| `ImageLightBox.Tests` | xUnit tests of the core |

### Build and run

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project ImageLightBox.Wpf
```

```bash
dotnet test ImageLightBox.Tests
```

### Releases

Every push to `main` runs the tests, builds the app on GitHub Actions and publishes a new release, one patch version higher than the last (`.github/workflows/release.yml`). To push without releasing, add `[skip ci]` to the commit message. You can also start a release by hand from the repository's Actions tab, or run `ImageLightBox.Wpf\BuildRelease.ps1` locally. Add `-LocalOnly` to build without uploading.

The repository must stay public, because the update check reads its releases without logging in.

## Changelog

See [CHANGELOG.md](https://github.com/kreaton/ImageLightBox/blob/changelog/CHANGELOG.md) for what changed in each release. It is rebuilt from the commit history after every release (`.github/workflows/changelog.yml`).

## License & Authorship

This project is distributed under the terms of the [MIT License](LICENSE).

**AI authorship note:** Most of the source code in this repository was generated with AI coding agents (Claude Code), under my direction and review. Purely AI-generated material may not be eligible for copyright protection in some jurisdictions. To the extent any part of this project is protected by copyright, it is licensed under the MIT License, and the license's warranty and liability disclaimers apply to the project as a whole.

<!-- notices:start -->
### Independent development

ImageLightBox is an independent, personal project developed by Per Hejndorf. It is not affiliated with, endorsed by or sponsored by Microsoft or any other rights holder (including OpenStreetMap Foundation). Product names and logos are trademarks of their respective owners and are used only to identify the services and tools the project works with.

### Third-party notices and asset provenance

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists every third-party library, font and online service the project uses, with version, licence, source and whether it was modified. It also records where the icons, images, audio and video came from and how they are licensed.
<!-- notices:end -->
