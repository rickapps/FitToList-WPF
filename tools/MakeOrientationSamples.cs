#:package Magick.NET-Q8-AnyCPU

// Makes JPEG test files for EXIF orientation tags 1 to 8 from one upright photo.
// Each file stores its pixels transformed and carries the tag that undoes it, the way cameras do,
// so every file should look identical and upright in any viewer that honours EXIF (and in Fit To List).
//
// Usage (from the repo root):
//   dotnet run tools/MakeOrientationSamples.cs -- <upright source image> <output folder>
// Example:
//   dotnet run tools/MakeOrientationSamples.cs -- SampleImages/IMG_20240113_0007.jpg SampleImages/Orientation

using ImageMagick;
using ImageMagick.Drawing;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run tools/MakeOrientationSamples.cs -- <source image> <output folder>");
    return 1;
}

var (source, outputFolder) = (args[0], args[1]);
Directory.CreateDirectory(outputFolder);

using var upright = new MagickImage(source);
upright.AutoOrient();
upright.Resize(new MagickGeometry(800, 800)); // keep the files small; aspect ratio is kept
upright.Strip(); // drop the source's own EXIF so only the tag written below is present

// (tag, name, transform that turns the upright picture into the stored pixels)
var cases = new (Orientation Tag, string Name, Action<MagickImage> Store)[]
{
    (Orientation.TopLeft, "normal", _ => { }),
    (Orientation.TopRight, "mirrored", i => i.Flop()),
    (Orientation.BottomRight, "rotated 180", i => i.Rotate(180)),
    (Orientation.BottomLeft, "flipped", i => i.Flip()),
    (Orientation.LeftTop, "transposed", i => i.Transpose()),
    (Orientation.RightTop, "rotated 90 CW", i => i.Rotate(270)),
    (Orientation.RightBottom, "transversed", i => i.Transverse()),
    (Orientation.LeftBottom, "rotated 90 CCW", i => i.Rotate(90)),
};

foreach (var (tag, name, store) in cases)
{
    using var image = (MagickImage)upright.Clone();
    Label(image, $"Orientation {(int)tag} ({name}): this text should read normally");
    store(image);
    // ImageMagick only writes the tag into an EXIF profile, and Strip() removed the source's one.
    var exif = new ExifProfile();
    exif.SetValue(ExifTag.Orientation, (ushort)tag);
    image.SetProfile(exif);
    image.Orientation = tag;
    image.Quality = 90;

    var path = Path.Combine(outputFolder, $"orientation-{(int)tag}.jpg");
    image.Write(path);

    using var check = new MagickImage(path);
    Console.WriteLine($"{Path.GetFileName(path)}: stored {check.Width}x{check.Height}, tag {check.Orientation}");
}

return 0;

// A banner across the top, plus a red square in the top-left corner, so a wrong orientation is obvious.
static void Label(MagickImage image, string text)
{
    new Drawables()
        .FillColor(new MagickColor(0, 0, 0, 160))
        .Rectangle(0, 0, image.Width, 44)
        .FillColor(MagickColors.Red)
        .Rectangle(0, 44, 60, 104)
        .Font("Arial")
        .FontPointSize(22)
        .FillColor(MagickColors.White)
        .Text(70, 30, text)
        .Draw(image);
}
