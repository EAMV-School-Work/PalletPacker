namespace PalletPacker.Tests;

internal sealed class TemporaryDataDirectory : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(),
        "PalletPacker.Tests",
        Guid.NewGuid().ToString("N"));

    public TemporaryDataDirectory()
    {
        Directory.CreateDirectory(Path);
    }

    public Task WriteAsync(string fileName, string contents)
    {
        return File.WriteAllTextAsync(System.IO.Path.Combine(Path, fileName), contents);
    }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
