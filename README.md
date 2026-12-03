# Fit To List

A free, open-source Windows app for getting photos ready to post online: crop, rotate,
straighten and resize, then move to the next photo with one click. Batch-resize a whole
folder while you work on something else. Your originals are never changed.

A modern rewrite of the 2000s shareware app of the same name
([legacy source](https://github.com/rickapps/image-size-crop-rotate)).

## Features (planned)

- Open a folder (or drag a photo onto the window) and step through its photos
- Crop rectangle that keeps its size from photo to photo; double-click to crop, save and advance
- Rotate 90°, mirror, flip, and fine-rotate to level crooked scans
- Resize to fit within a maximum size, whichever way the photo is oriented, with no stretching
- Batch-resize a whole folder
- JPEG, PNG, HEIC (iPhone), WebP and more; phone photos are rotated correctly using their EXIF data

## Building

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) on Windows 10 or 11.

```
dotnet build FitToList.slnx
dotnet test FitToList.slnx
dotnet run --project src/FitToList.Desktop
```

Or open `FitToList.slnx` in Visual Studio 2022 (17.13+) or Visual Studio 2026.

## License

MIT, see [LICENSE](LICENSE).
