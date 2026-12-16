namespace Aeon.App.Services;

public sealed record BackupFilePickResult(bool Ok, string? Uri, string? DisplayName, string? Error);

public interface IBackupFileService
{
    Task<BackupFilePickResult> PickCreateDestinationAsync(string suggestedName);
    Task<BackupFilePickResult> PickOpenDocumentAsync();
    Task WriteTextAsync(string uri, string content);
    Task<string> ReadTextAsync(string uri);
    bool CanWriteToUri(string? uri);
    void ReleasePersistedPermission(string? uri);
}
