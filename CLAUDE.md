# Fit To List (modern rewrite)

Free, open-source (MIT) Windows desktop app for preparing photos for online listings:
crop, rotate/straighten, flip, resize-to-fit, save a copy, next photo. Plus unattended batch resize.

It's a rewrite of the 2000s MFC shareware app "Fit To List" (project name Cropper):
https://github.com/rickapps/image-size-crop-rotate. A local clone is at `E:\Projects\Cropper`:
read it there rather than fetching from GitHub. Its `hlp/` folder (Overview.htm, HowTo.htm)
describes the original features and behaviours; use it as the feature reference, and the MFC
sources (CropperDoc/CropperView, RotateDlg, BulkProcess etc.) for exact behaviour.
The clone is owned by another Windows account, so git commands there need
`git -c safe.directory=E:/Projects/cropper ...`. Treat it as read-only.

A working build of the original (registered copy, v2.0, built 2008-04-13) is at
`E:\OLD-Precision\Projects\Cropper\Release\Cropper.exe`, with `Cropper.pdb`, FreeImage DLLs and the
help files `Cropper.chm` / `FitToList.chm`. Run it to see exact behaviour (e.g. fine rotate) and to compare
output with ours on the same photo. Treat that folder as read-only too, and send its output to a scratch folder.

`hlp/` also holds screenshots of the original running (added 2026-12-08), useful for layout and wording:
- `Screenshot 2026-12-08 170237.png`: main window at start (tree of Photos To Size / Find Originals /
  Find Processed, welcome page with the three steps).
- `...170417.png`: main window with a photo (toolbar, size + file size + 56K download time, originals and
  processed folders, file list with a marker on the current photo).
- `...170532.png`: Processing Details (the settings): save location + Browse, and "Image Resizing" with
  the max size in words and a Change button. No JPEG quality and no reduce on/off here.
- `...170556.png`: Size for Web (from Change): max width, max height, units.
- `...170630.png`: Process All Images (batch): what it does, number of images, max size + Set Size,
  Save In + Browse, "Ask before overwriting processed images". Batch always resizes.
- `...170830.png`: Save Cropped Area: "Picture is for Web or eMail" (resize this one), name, Save In,
  "Go to next picture". So reducing was chosen per save, not in settings.

## Decisions already made (don't revisit without reason)

- **Stack:** C# / .NET 10 / WPF, MVVM via CommunityToolkit.Mvvm, DI via Microsoft.Extensions.DependencyInjection.
- **Imaging:** Magick.NET (Q8) for load/edit/save (HEIC, WebP, AVIF, EXIF auto-orient). WPF/WIC only for on-screen preview.
- **Free and open source:** none of the old registration/nag code (CRegisterDlg, CReminderDlg etc.) is carried over.
- **Distribution (not set up yet):** self-contained x64 + ARM64 builds; Velopack Setup.exe on GitHub
  Releases (direct link `releases/latest/download/...`), code signing via SignPath Foundation (free for OSS),
  winget manifest, and Microsoft Store as MSIX (Store signs it).
- **Settings:** JSON at `%LocalAppData%\FitToList\settings.json` (not the registry).

## Layout

- `src/FitToList.Core`: no WPF dependency; all image/file/batch logic; runs and tests on any OS.
- `src/FitToList.Desktop`: WPF app (assembly name `FitToList`). Named Desktop, not App, to avoid a `FitToList.App.App` class/namespace clash.
- `tests/FitToList.Core.Tests`: xUnit.
- Package versions are centralised in `Directory.Packages.props`.

## Conventions

- Keep logic in Core and keep view models free of UI calls (use `IDialogService`).
- Originals are never modified; output goes to the folder from `OutputFolderResolver`. Copies are named by
  `OutputFileNames`: nothing in the originals' folder is ever replaced (dialog, save without asking and batch
  all pick a numbered name), except a photo's own earlier copy (`SavedCopiesStore.FindReplaceableCopy`: written by
  us, unchanged since, never itself used as an original). `MagickImageProcessor` refuses to write over its own source.
- The preview `TransformGroup` in `ImageEditorView.xaml` and `PhotoEdits.ToOperations` (Core) must apply
  edits in the same order (flips, then rotation) so the saved photo matches the preview.
- The crop is drawn on the picture as shown (after flips and rotation), so `ToOperations` adds it last,
  as a `RelativeCropOperation` (fractions 0–1; the processor converts to pixels of the real image).
  It is kept between photos (stored as fractions, so it covers the same area on same-sized photos).
- Resize limits are orientation-agnostic (`ResizeCalculator.FitWithin`): 800×600 allows 600×800.

## Test images

`SampleImages/` is local test data only: it's in `.gitignore`, never commit it. It holds HEIC, JPEG,
TIFF, animated and still GIF, a corrupt `badimage.jpg`, an `EmptyFolder` (for drag/drop) and
`Orientation/orientation-1..8.jpg` (one per EXIF orientation tag; each should display upright).
Recreate those with `dotnet run tools/MakeOrientationSamples.cs -- <upright photo> SampleImages/Orientation`.

## Status

Builds cleanly (0 warnings) and all Core tests pass; NuGet packages are up to date (2026-12-03).

Smart App Control was turned off on 2026-12-09: it had started blocking unsigned build output
(command-line builds, and then runs from Visual Studio too), with "An Application Control policy has
blocked this file" (logged in Event Viewer, Microsoft-Windows-CodeIntegrity/Operational, event 3077).
Command-line `dotnet build`, `dotnet run` and `dotnet test` should now work normally (close the app first: a
running copy locks the build output). Keep the repo on
a local drive (`E:\Projects\FitToList-WPF`); loading DLLs from network shares was also blocked.

Done: Core (settings, output folder rules, photo listing, resize math, Magick processor, batch),
main window shell (open folder / drag-drop / command line / last folder reopened at startup, file list, preview with EXIF orientation,
next/prev, rotate 90°, mirror, flip), crop rectangle
(`Controls/CropOverlay`: drag to draw/resize/move, click outside or Esc clears, double-click = save,
crop size in pixels in the status bar), Settings dialog (`Views/SettingsWindow`, `SettingsViewModel`:
image quality, see `ImageQuality` below, and the max size in px/in/cm at 96 dpi; Restore defaults;
sizes are held in pixels so switching units doesn't drift; OK is disabled while a value is invalid).

Save dialog (`Views/SaveWindow`, `SaveViewModel`, 2026-12-10), shown by Save (Ctrl+S, double-click) as in Cropper:
titled "Save Cropped Picture" when there is a crop; a line of text on the image quality with a Change link to Settings
(a change made there is kept even if the save is cancelled), name (a free one is suggested), save location (the last chosen
folder is offered by path), "Go to next picture", and "Use these settings for the rest of this folder"
(no dialog until another folder is opened; "Save options…", Ctrl+Shift+S, always shows the dialog). The
choices are remembered in `AppSettings`. "Saved as ..." shows over the picture for 4 seconds. An unedited JPEG
that already fits is re-saved only if that makes it 10% smaller (never for fine details), otherwise copied exactly.

Batch dialog (`Views/BatchWindow`, `BatchViewModel`, 2026-12-10), "Resize all…" on the toolbar: one window with three
stages (setup, progress with Stop, results with a list of failures and plain reasons). Always reduces to the max
size at the `Websites` quality, whatever Settings says; the text at the top says so, as in Cropper, and Change shows
only the max size. Matching names: keep both (default, not
remembered), replace or skip; never asked in the originals' folder, where copies are always numbered. The output
folder is tried out on Start, before any work, and there is no silent fallback to another folder. The batch ends
early if the folder stops working or the disk is full (`BatchEnd`). "Save in" is shared with the save dialog
(`OutputFolderPicker`, `OutputFolderViewModel`). Files are written under a temporary name, then renamed.

Record of saved copies (`Core/History`, 2026-12-25): `saved-copies.json` next to `settings.json`, one entry per original
(its latest copy, the edits, and the size and date of both files). `SavedCopiesStore.Find` returns nothing if the
original has changed since; `SavedCopy.HasCopy` is false if the copy was deleted or moved (To do again, edits kept).
Reopening a photo saved by hand brings back its edits and crop, without changing the crop carried to other photos.
Saving it again suggests its earlier copy's name and replaces it, if saving to the same folder;
another name keeps both. Replacing is always confirmed first, even when the dialog is off for the folder (2026-12-27). Batch copies have null edits, and don't take over from a hand-made copy that still exists.
A damaged file is set aside as `saved-copies-damaged.json`; failing to write the record never stops a save.

Image quality (`Core/Settings/ImageQuality`, 2026-12-26) is a setting, no longer asked on every save or batch:
`Websites` ("Optimize for websites and email", JPEG 85, reduced to the max size, the default) or `FineDetails`
("Optimize to show fine details", JPEG 95, full size). It replaced `PicturePurpose` (Email, Web, Best) under a new name in
`settings.json`: an enum value that no longer exists makes the whole file unreadable, so never remove or rename one
that may have been saved. The Change link above the photo always opens Settings.

Main window redesign, first part (2026-12-25): Fluent theme (`ThemeMode="Light"` in App.xaml; window-level implicit
styles need `BasedOn="{StaticResource {x:Type Button}}"` or they lose it), the toolbar (`Controls/CommandButton`,
icons and styles in `Resources/Toolbar.xaml`; what doesn't fit goes in a "•••" menu) and the photo list with its icons
and counts (`PhotoItem.IsDone`, set in the background by `MainViewModel.RefreshDone`). Start over also clears the crop.
Straighten… and Help aren't on the toolbar until they exist.

Second part (2026-12-25): the line above the photo (`PhotoLineView`, `PhotoLineViewModel`; the wording is in Core,
`CopyDescription`), the bottom bar and the new crop frame (`CropOverlay`, with its size on it). The status bar is gone.
`IImageProcessor.EstimateAsync` makes the copy in memory with the same code as a save (`Render`), so the sizes agree;
it runs 300 ms after the last edit, one at a time. A saved photo shows its copy until its edits change. The line has a
fixed height: if it grew for a warning while the crop was dragged, the photo would move under the mouse. Badge: quick
up to 1 MB, slow from 3 MB, nothing between. eBay's minimum was still 500 px on the longest side on 2026-12-25 (it
suggests 800-1600).

Third part (2026-12-25): the first-start screen (`WelcomeView`, shown while no folder is open; `AppSettings.SourceFolder`
is null until one has been, so a first run no longer opens Pictures) and, in place of the photo, `MainViewModel.Message`
for an empty folder and for "All done". All done shows on opening a folder where every photo has a copy, after a batch,
and after the last save if "Go to next picture" is on. Photos that can't be opened don't count, but are mentioned; clicking a photo in the list shows it as usual.
After a save, "Go to next picture" goes to the next photo without a copy (Previous and Next still go through all of them);
if none are left further down but some were skipped, the message is "2 photos still to do" with "Go to the first one". An empty folder is
looked at again when the window comes to the front, for sellers who copy photos into the same folder each time. When
Straighten exists, mention it on the first-start screen.

Fourth and last part (2026-12-26): the tip bar (`AppSettings.ShowTip`, false after "Got it"; hidden when no photo is
showing) and window-size behaviour. The toolbar sits in `Controls/CommandBar`: when it is too narrow for every word,
buttons with `CanDropText="True"` (Mirror, Upside down, Start over, Settings) show only their icons, so their tooltips
must start with the word; after that the "•••" menu takes over (words are back in the menu). The window opens at
1200 × 760, since all the words need about 1110 px today, or maximised if the primary screen is up to 1366 effective px
wide. The photo list gives up width, down to 220 px, to leave 740 px for the photo; a width the user drags is kept.

Ran the app against `SampleImages` (2026-12-05): opening by command line, the file list, previews of
every sample format (including all eight EXIF orientations and 400 dpi scans), the corrupt-file
message and next/prev all work. Later the same day, driven through UI Automation, rotate left/right, mirror,
flip, Reset, Save & Next and batch also worked; each saved copy matched its preview (including EXIF-rotated
photos). Magick.NET can't write HEIC, so HEIC/HEIF copies are saved as .jpg (`PhotoFolder.OutputFileName`).

Known rough edges found in that run (not fixed yet):
- Saving an animated GIF with edits keeps only the first frame (no edits = copied unchanged, still animated).
- Copied-unchanged JPEGs keep their EXIF orientation tag (correct, but some sites ignore the tag).

## Main window redesign (agreed 2026-12-14)

Mockup (Claude design canvas, private to the owner): https://claude.ai/artifact/Tpx8M5yHSPTSctFhC3W3cm
Three screens: "Main window: editing a photo", "Main window: first start", and "The line above the photo:
every message". The mockup is the reference for layout and wording; these notes record the decisions behind it.

- **Look:** Windows 11 (Fluent). Use .NET 10 WPF's built-in Fluent theme (`ThemeMode`) rather than hand-made
  styles. Plain words for users who aren't technical: Open photos, Turn left/right, Straighten…, Mirror,
  Upside down, Start over, **Save copy** (accent split button; its arrow = today's "Save options…"), Resize all…;
  Settings and Help on the right. Previous/Next move to the bottom bar.
- **Photo list:** one short row per photo, status icon + file name only (no thumbnails, sizes, filters or key;
  users work top to bottom). Icons, each with a tooltip: To do = hollow grey circle; Showing now = accent circle
  with ▶ on a raised, bold row; Done = green circle with ✓. Header: folder name, "462 photos · 12 processed".
  "Drop photos or a folder here" box below the list.
- **Tip bar** above the photo ("Drag across the photo to keep just part of it…"), shown until "Got it" is
  clicked (remembered in settings).
- **Line above the photo:** "Original: 4032 × 3024 · 3.1 MB → Your copy: 800 × 600 · about 110 KB" in bold, always the
  top line, with the file name below the original (2026-12-27; the mockup has the name on top),
  plus a second line saying why, with a **Change** link (opens Settings). Every version is on the third mockup screen: made smaller, already fits (never enlarged), Best
  quality, unedited JPEG copied exactly, HEIC saved as JPEG, animated GIF loses frames (warning), very small crop
  (warning below 500 px on the longest side; check eBay's current minimum first), Done photo (View copy, Show in
  folder), "working out size…", and can't be opened. The file size is estimated by encoding in the background
  after each edit (debounced, cancellable; test the estimate against real saves). Badge: "Quick to upload", or
  "Large file: may be slow to upload" for big full-size copies.
- **Crop frame look:** outside dimmed, rule-of-thirds grid, corner and edge handles, "Crop 2117 × 1588 px" (was "Keeping …" in the mockup)
  label on the photo.
- **Bottom bar:** "Processed photos go to Pictures › FitToList Photos" + Change; Previous, "Photo 4 of 462", Next;
  Fit / Actual size.
- **First-start screen** only when no folder is open: the first run, or when the last folder can't be found
  (then say why: "Couldn't find Camera Roll. It may be on a drive that isn't plugged in."). An empty folder shows
  a message in the photo area instead ("There are no photos in …", the supported types, Open photos…), and so
  does a folder where every photo is done ("All done…", Open another folder…).
- **Window size:** design for 1280 × 720 effective pixels (a 1080p laptop at 150%). Raise the minimum from
  640 × 400 to about 960 × 600. When narrow, the toolbar drops words from the less-used buttons (tooltips
  instead) and then uses its overflow menu; the photo list can shrink to about 220 px. Open maximised on screens
  up to 1366 px wide.
- **Settings** stays on the toolbar (decided 2026-12-26): it holds the image quality and the maximum size.
- **Default maximum size** is 1600 × 1200 (decided 2026-12-26, was 800 × 600), the top of the range eBay suggests. The
  photos in `SampleImages` came out at 190-320 KB, well under the "Quick to upload" limit (1 MB). A TIFF stays a TIFF, so
  it can be over 5 MB; the option to convert to JPEG (step 4) would fix that.
- **Open question (come back to this):** when to clear entries from `saved-copies.json`; today nothing is ever removed.
  The owner's typical user is preparing items to sell online: they copy photos from the camera to the same folder
  each time, process and upload them, then delete the originals so the folder is ready for next time. They don't
  revisit originals. So most entries are dead soon after, and camera file names may come round again in the same
  folder (safe today: an entry is ignored if the file's size or date differs). Weigh clearing entries whose
  original has been deleted, but not when the whole folder or drive is merely missing.

## Next steps (in order)

1. ~~Record of saved copies~~: done 2026-12-25 (see Status). The Done icons, counts and View copy / Show in folder
   that use it come with step 2.
2. ~~Main window redesign~~: all four parts built (2026-12-25 and 26, see Status). Fit / Actual size comes with zoom
   (step 4), Help with step 5.
3. **Straighten in the main window** (replaces the planned fine-rotate dialog): a slider under the photo; the
   crop frame stays still while the photo turns under it, around the frame's centre; grid inside the frame; the
   frame shrinks to avoid blank corners (on by default). Needs the crop stored as a centre point on the original
   plus width, height and angle instead of fractions of the shown picture (`PhotoEdits`, `CropOverlay`,
   the processor; raise the version in `SavedCopiesStore` and convert older entries; update the crop convention above when done). Check the old Cropper.exe's rotate dialog first.
4. Zoom (Fit / Actual size); HEIC preview fallback via Magick.NET; option to convert output to JPEG.
5. Dark theme, app icon, help (Markdown on GitHub).
6. Packaging: Velopack, SignPath, release workflow, winget, Store MSIX.
