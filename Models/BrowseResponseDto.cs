namespace MapLargeFileBrowser.Models;

/// <summary>
/// JSON payload returned when browsing a single folder.
/// Includes the current folder path, its parent path, summary counts,
/// total file size for the current view, and separate folder/file collections.
/// </summary>
public sealed class BrowseResponseDto
{
    /// <summary>
    /// The current folder being browsed, expressed as a virtual path rooted at "/".
    /// </summary>
    public string CurrentPath { get; set; } = "/";

    /// <summary>
    /// The parent folder of the current path, also expressed as a virtual path.
    /// Root stays as "/" so the client never navigates above the configured home directory.
    /// </summary>
    public string ParentPath { get; set; } = "/";

    /// <summary>
    /// The number of immediate child folders in the current folder.
    /// </summary>
    public int FolderCount { get; set; }

    /// <summary>
    /// The number of immediate files in the current folder.
    /// </summary>
    public int FileCount { get; set; }

    /// <summary>
    /// The combined size in bytes of the files in the current folder.
    /// This does not include nested subfolders.
    /// </summary>
    public long TotalFileBytes { get; set; }

    /// <summary>
    /// The folders directly inside the current folder.
    /// </summary>
    public List<FileSystemEntryDto> Folders { get; set; } = new();

    /// <summary>
    /// The files directly inside the current folder.
    /// </summary>
    public List<FileSystemEntryDto> Files { get; set; } = new();
}