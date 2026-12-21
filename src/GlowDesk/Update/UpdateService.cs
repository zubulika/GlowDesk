using Velopack;
using Velopack.Sources;

sealed class UpdateService
{
    public const string RepositoryUrl = "https://github.com/zubulika/GlowDesk";
    readonly UpdateManager manager = new(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false, downloader: new GithubMetadataDownloader()));
    UpdateInfo? downloaded;

    public bool RestartPending => downloaded != null || manager.UpdatePendingRestart != null;

    public async Task<string?> CheckAndDownloadAsync()
    {
        var update = await manager.CheckForUpdatesAsync();
        if (update == null)
            return null;
        await manager.DownloadUpdatesAsync(update);
        downloaded = update;
        return update.TargetFullRelease.Version.ToString();
    }

    public void RestartToUpdate()
    {
        var asset = downloaded ?? manager.UpdatePendingRestart;
        if (asset != null)
            manager.ApplyUpdatesAndRestart(asset);
    }
}
