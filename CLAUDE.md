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
  all pick a numbered name), and `MagickImageProcessor` refuses to write over its own source.
- The preview `TransformGroup` in `ImageEditorView.xaml` and `MainViewModel.BuildOperations` must apply
  edits in the same order (flips, then rotation) so the saved photo matches the preview.
- The crop is drawn on the picture as shown (after flips and rotation), so `BuildOperations` adds it last,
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
only the max size in px/in/cm at 96 dpi, Restore defaults;
sizes are held in pixels so switching units doesn't drift; OK is disabled while a value is invalid).

Save dialog (`Views/SaveWindow`, `SaveViewModel`, 2026-12-10), shown by Save (Ctrl+S, double-click) as in Cropper:
titled "Save Cropped Picture" when there is a crop; what the picture is for (`PicturePurpose`: Email 75, Web 85,
both reduced to the max size; Best 95, full size), name (a free one is suggested), save location (the last chosen
folder is offered by path), "Go to next picture", and "Use these settings for the rest of this folder without
asking again" (until another folder is opened; "Save options…", Ctrl+Shift+S, always shows the dialog). The
choices are remembered in `AppSettings`. "Saved as ..." shows over the picture for 4 seconds. An unedited JPEG
that already fits is re-saved only if that makes it 10% smaller (never for Best), otherwise copied exactly.

Batch dialog (`Views/BatchWindow`, `BatchViewModel`, 2026-12-10), "Resize all…" on the toolbar: one window with three
stages (setup, progress with Stop, results with a list of failures and plain reasons). Always reduces to the max
size, so it offers only Email and Web (`AppSettings.BatchPurpose`). Matching names: keep both (default, not
remembered), replace or skip; never asked in the originals' folder, where copies are always numbered. The output
folder is tried out on Start, before any work, and there is no silent fallback to another folder. The batch ends
early if the folder stops working or the disk is full (`BatchEnd`). "Save in" is shared with the save dialog
(`OutputFolderPicker`, `OutputFolderViewModel`). Files are written under a temporary name, then renamed.

Ran the app against `SampleImages` (2026-12-05): opening by command line, the file list, previews of
every sample format (including all eight EXIF orientations and 400 dpi scans), the corrupt-file
message and next/prev all work. Later the same day, driven through UI Automation, rotate left/right, mirror,
flip, Reset, Save & Next and batch also worked; each saved copy matched its preview (including EXIF-rotated
photos). Magick.NET can't write HEIC, so HEIC/HEIF copies are saved as .jpg (`PhotoFolder.OutputFileName`).

Known rough edges found in that run (not fixed yet):
- Saving an animated GIF with edits keeps only the first frame (no edits = copied unchanged, still animated).
- Copied-unchanged JPEGs keep their EXIF orientation tag (correct, but some sites ignore the tag).

## Next steps (in order)

1. Fine-rotate dialog (slider, live preview, grid overlay; optional auto-crop of white corners).
2. File list: thumbnails and processed/unprocessed status icons; show estimated download size per photo.
3. Zoom / 100% view; HEIC preview fallback via Magick.NET; option to convert output to JPEG.
4. Theme (light/dark), app icon, toolbar icons, help (Markdown on GitHub).
5. Packaging: Velopack, SignPath, release workflow, winget, Store MSIX.
