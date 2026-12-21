#nullable enable
using Velopack.Sources;
using Xunit;

public class GithubMetadataDownloaderTests
{
    [Fact]
    public async Task RoutesOnlyGlowDeskReleaseMetadataThroughVercel()
    {
        var inner = new RecordingDownloader();
        var downloader = new GithubMetadataDownloader(inner);

        await downloader.DownloadString("https://api.github.com/repos/zubulika/GlowDesk/releases?per_page=10&page=1");
        Assert.Equal(GithubMetadataDownloader.ProxyUrl, inner.LastUrl);

        const string otherRepository = "https://api.github.com/repos/other/project/releases";
        await downloader.DownloadString(otherRepository);
        Assert.Equal(otherRepository, inner.LastUrl);

        const string assetUrl = "https://github.com/zubulika/GlowDesk/releases/download/v0.1.1/GlowDesk-0.1.1-delta.nupkg";
        await downloader.DownloadFile(assetUrl, "unused", _ => { });
        Assert.Equal(assetUrl, inner.LastUrl);
    }

    sealed class RecordingDownloader : IFileDownloader
    {
        public string? LastUrl { get; private set; }

        public Task DownloadFile(string url, string targetFile, Action<int> progress, IDictionary<string, string>? headers = null, double timeout = 30, CancellationToken cancelToken = default)
        {
            LastUrl = url;
            return Task.CompletedTask;
        }

        public Task<byte[]> DownloadBytes(string url, IDictionary<string, string>? headers = null, double timeout = 30)
        {
            LastUrl = url;
            return Task.FromResult(Array.Empty<byte>());
        }

        public Task<string> DownloadString(string url, IDictionary<string, string>? headers = null, double timeout = 30)
        {
            LastUrl = url;
            return Task.FromResult("[]");
        }
    }
}