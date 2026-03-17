using MapLargeFileBrowser.Models;

namespace MapLargeFileBrowser.Services;

/// <summary>
/// Main abstraction for the file browser use cases.
/// Keeping an interface makes the code easier to discuss, test, and replace later.
/// </summary>
public interface IFileBrowserService
{
    BrowseResponseDto Browse(string relativePath);
    SearchResponseDto Search(string baseRelativePath, string query);
    Task<UploadResponseDto> UploadAsync(string relativePath, IFormFile file, CancellationToken cancellationToken);
    (Stream Stream, string FileName, string ContentType) OpenDownload(string relativeFilePath);
}
