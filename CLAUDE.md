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
- Originals are never modified; output goes to the folder from `OutputFolderResolver`.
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

Smart App Control is on and can block unsigned build output with "An Application Control policy
has blocked this file". It blocks loading DLLs from network shares (so keep the repo on a local
drive, `E:\Projects\FitToList-WPF`), and on 2026-12-05 it also blocked a fresh command-line build of
the app (`FitToList.exe`, and `FitToList.dll` via `dotnet`) on that local drive, while `dotnet test`
still worked. A rebuild from Visual Studio produced files it let run. Blocks are logged in Event
Viewer under Microsoft-Windows-CodeIntegrity/Operational (event 3077). Later that day it also blocked a
command-line build of the test DLL. Workaround: rebuild in Visual Studio, then run `dotnet test --no-build`.

Done: Core (settings, output folder rules, photo listing, resize math, Magick processor, batch),
main window shell (open folder / drag-drop / command line, file list, preview with EXIF orientation,
next/prev, rotate 90°, mirror, flip, Save & Next, basic batch with confirmation), crop rectangle
(`Controls/CropOverlay`: drag to draw/resize/move, click outside or Esc clears, double-click = crop + save
+ next, crop size in pixels in the status bar).

Ran the app against `SampleImages` (2026-12-05): opening by command line, the file list, previews of
every sample format (including all eight EXIF orientations and 400 dpi scans), the corrupt-file
message and next/prev all work. Later the same day, driven through UI Automation, rotate left/right, mirror,
flip, Reset, Save & Next and batch also worked; each saved copy matched its preview (including EXIF-rotated
photos). Magick.NET can't write HEIC, so HEIC/HEIF copies are saved as .jpg (`PhotoFolder.OutputFileName`).

Known rough edges found in that run (not fixed yet):
- Saving an animated GIF with edits keeps only the first frame (no edits = copied unchanged, still animated).
- Save & Next is enabled on a photo that failed to load; it then shows ImageMagick's raw error and full path.
- "Saved ..." status is replaced at once when the next photo fails to load.
- Copied-unchanged JPEGs keep their EXIF orientation tag (correct, but some sites ignore the tag), and the
  "Saved ... (W × H)" message shows their stored size, which is swapped for orientations 5–8.

## Next steps (in order)

1. Settings dialog (output folder kind + Browse, max size, units via `UnitConverter`, JPEG quality).
2. Fine-rotate dialog (slider, live preview, grid overlay; optional auto-crop of white corners).
3. Batch dialog with progress bar and Cancel (`CancellationTokenSource`); list failures.
4. File list: thumbnails and processed/unprocessed status icons; show estimated download size per photo.
5. Zoom / 100% view; HEIC preview fallback via Magick.NET; option to convert output to JPEG.
6. Theme (light/dark), app icon, toolbar icons, help (Markdown on GitHub).
7. Packaging: Velopack, SignPath, release workflow, winget, Store MSIX.
