using Velopack.Sources;

public sealed class GithubMetadataDownloader : IFileDownloader
{
    public const string ProxyUrl = "https://glowdesk.lmlogics.com/api/github-releases";
    readonly IFileDownloader inner;

    public GithubMetadataDownloader(IFileDownloader? inner = null)
    {
        this.inner = inner ?? new HttpClientFileDownloader();
    }

    public Task DownloadFile(string url, string targetFile, Action<int> progress, IDictionary<string, string>? headers = null, double timeout = 30, CancellationToken cancelToken = default) =>
        inner.DownloadFile(MapUrl(url), targetFile, progress, headers, timeout, cancelToken);

    public Task<byte[]> DownloadBytes(string url, IDictionary<string, string>? headers = null, double timeout = 30) =>
        inner.DownloadBytes(MapUrl(url), headers, timeout);

    public Task<string> DownloadString(string url, IDictionary<string, string>? headers = null, double timeout = 30) =>
        inner.DownloadString(MapUrl(url), headers, timeout);

    static string MapUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps &&
            uri.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase) &&
            uri.AbsolutePath.Equals("/repos/zubulika/GlowDesk/releases", StringComparison.OrdinalIgnoreCase))
            return ProxyUrl;

        return url;
    }
}