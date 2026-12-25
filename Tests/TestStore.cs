internal sealed class TestStore : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("inventor-acceptance-");
    public string Path => directory.FullName;
    public void Dispose() => directory.Delete(recursive:true);
}
