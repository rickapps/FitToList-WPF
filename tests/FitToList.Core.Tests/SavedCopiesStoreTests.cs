using FitToList.Core.History;
using FitToList.Core.Imaging;

namespace FitToList.Core.Tests;

public sealed class SavedCopiesStoreTests : IDisposable
{
    private static readonly PhotoEdits Edits = new(true, false, 90, 1.5, new RelativeRect(0.1, 0.2, 0.3, 0.4));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"fittolist-{Guid.NewGuid():N}");
    private readonly string _original;
    private readonly string _copy;
    private readonly SavedCopiesStore _store;

    public SavedCopiesStoreTests()
    {
        Directory.CreateDirectory(_folder);
        _original = Write("a.jpg", "original");
        _copy = Write("copy.jpg", "copy");
        _store = NewStore();
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void NeverSaved_IsNotFound()
    {
        Assert.Null(_store.Find(_original));
        Assert.Null(_store.FindReplaceableCopy(_original));
    }

    [Fact]
    public void Entry_SurvivesARestart()
    {
        Add(_original, _copy);
        Assert.True(_store.Save());

        var found = NewStore().Find(_original.ToUpperInvariant());

        // Paths differ only in case on Windows; elsewhere the file itself wouldn't be found.
        found = OperatingSystem.IsWindows() ? found : NewStore().Find(_original);
        Assert.NotNull(found);
        Assert.Equal((_copy, Edits), (found.CopyPath, found.Edits));
        Assert.True(found.HasCopy);
        Assert.Equal(_copy, NewStore().FindReplaceableCopy(_original));
    }

    [Fact]
    public void BatchEntry_HasNoEdits()
    {
        _store.Add(_original, FileStamp.Of(_original), _copy, edits: null);
        _store.Save();

        Assert.Null(NewStore().Find(_original)!.Edits);
    }

    [Fact]
    public void CopyDeleted_KeepsTheEdits()
    {
        Add(_original, _copy);
        File.Delete(_copy);

        var found = _store.Find(_original)!;

        Assert.False(found.HasCopy);
        Assert.Equal(Edits, found.Edits);
        Assert.Null(_store.FindReplaceableCopy(_original));
    }

    [Fact]
    public void OriginalChanged_IsForgotten()
    {
        Add(_original, _copy);
        File.WriteAllText(_original, "a different picture");

        Assert.Null(_store.Find(_original));
        Assert.Null(_store.FindReplaceableCopy(_original));
    }

    [Fact]
    public void CopyEditedElsewhere_IsDoneButNotReplaceable()
    {
        Add(_original, _copy);
        File.SetLastWriteTimeUtc(_copy, DateTime.UtcNow.AddMinutes(5));

        Assert.True(_store.Find(_original)!.HasCopy);
        Assert.Null(_store.FindReplaceableCopy(_original));
    }

    [Fact]
    public void CopyUsedAsAnOriginal_IsNotReplaceable()
    {
        Add(_original, _copy);
        Add(_copy, Write("copy of copy.jpg", "smaller"));

        Assert.Null(_store.FindReplaceableCopy(_original));
    }

    [Fact]
    public void CopyReplacedByAnotherPhotos_IsNoLongerThisPhotos()
    {
        var other = Write("b.jpg", "other");
        Add(_original, _copy);
        Add(other, _copy);

        Assert.False(_store.Find(_original)!.HasCopy);
        Assert.Equal(Edits, _store.Find(_original)!.Edits);
        Assert.Equal(_copy, _store.FindReplaceableCopy(other));
    }

    [Fact]
    public void TwoWindows_KeepEachOthersEntries()
    {
        var other = Write("b.jpg", "other");
        var second = NewStore();
        Assert.Null(second.Find(other)); // has read the file before the first one saves

        Add(_original, _copy);
        _store.Save();
        second.Add(other, FileStamp.Of(other), Write("copy b.jpg", "copy"), Edits);
        second.Save();

        var reopened = NewStore();
        Assert.NotNull(reopened.Find(_original));
        Assert.NotNull(reopened.Find(other));
    }

    [Theory]
    [InlineData("{ \"Version\": 1, \"Copies\": [ {")]
    [InlineData("{ \"Version\": 1, \"Copies\": [ { \"OriginalPath\": null } ] }")]
    [InlineData("{ \"Version\": 99, \"Copies\": [] }")]
    [InlineData("null")]
    [InlineData("")]
    public void UnusableFile_IsSetAsideAndANewOneStarted(string content)
    {
        Write("saved-copies.json", content);

        Assert.Null(_store.Find(_original));
        Add(_original, _copy);
        Assert.True(_store.Save());

        Assert.Equal(content, File.ReadAllText(Path.Combine(_folder, "saved-copies-damaged.json")));
        Assert.NotNull(NewStore().Find(_original));
    }

    [Fact]
    public void FileThatCannotBeWritten_IsTriedAgain()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "saved-copies.json")); // a folder is in the way
        Add(_original, _copy);

        Assert.False(_store.Save());
        Assert.NotNull(_store.Find(_original));
        Assert.Empty(Directory.EnumerateFiles(_folder, "*.tmp"));

        Directory.Delete(Path.Combine(_folder, "saved-copies.json"));
        Assert.True(_store.Save());
        Assert.NotNull(NewStore().Find(_original));
    }

    private SavedCopiesStore NewStore() => new(Path.Combine(_folder, "saved-copies.json"));

    private void Add(string original, string copy) => _store.Add(original, FileStamp.Of(original), copy, Edits);

    private string Write(string name, string content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, content);
        return path;
    }
}
