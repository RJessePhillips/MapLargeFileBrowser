namespace MapLargeFileBrowser.Models;

/// <summary>
/// Simple response returned after uploading a file.
/// Includes the saved file name, the relative path where it was stored,
/// and the uploaded file size.
/// </summary>
public sealed class UploadResponseDto
{
    /// <summary>
    /// The safe file name that was written to storage.
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// The virtual path where the file was saved, rooted at "/".
    /// </summary>
    public string SavedToPath { get; set; } = "/";

    /// <summary>
    /// The uploaded file size in bytes.
    /// </summary>
    public long SizeInBytes { get; set; }
}