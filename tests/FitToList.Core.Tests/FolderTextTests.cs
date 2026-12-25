using FitToList.Core.Files;

namespace FitToList.Core.Tests;

public sealed class FolderTextTests
{
    [Fact]
    public void ShowsTheLastTwoFolders()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;
        var folder = Path.Combine(root, "Users", "Pictures", "FitToList Photos");

        Assert.Equal("Pictures › FitToList Photos", FolderText.NameWithParent(folder));
        Assert.Equal("Pictures › FitToList Photos", FolderText.NameWithParent(folder + Path.DirectorySeparatorChar));
        Assert.Equal($"{root} › Users", FolderText.NameWithParent(Path.Combine(root, "Users")));
        Assert.Equal((root, root), (FolderText.Name(root), FolderText.NameWithParent(root)));
    }
}
