namespace MapLargeFileBrowser.Models;

/// <summary>
/// JSON payload returned when searching below a folder.
/// Includes the base search path, the query text, summary counts,
/// total file size for matched files, and the flattened result list.
/// </summary>
public sealed class SearchResponseDto
{
    /// <summary>
    /// The folder path where the search began, expressed as a virtual path rooted at "/".
    /// </summary>
    public string BasePath { get; set; } = "/";

    /// <summary>
    /// The search text used to match file and folder names.
    /// </summary>
    public string Query { get; set; } = string.Empty;

    /// <summary>
    /// The number of matching folders in the result set.
    /// </summary>
    public int FolderCount { get; set; }

    /// <summary>
    /// The number of matching files in the result set.
    /// </summary>
    public int FileCount { get; set; }

    /// <summary>
    /// The total number of matched entries returned in the result set.
    /// </summary>
    public int TotalMatches { get; set; }

    /// <summary>
    /// The combined size in bytes of matched files only.
    /// Folder entries do not contribute to this total.
    /// </summary>
    public long TotalFileBytes { get; set; }

    /// <summary>
    /// Indicates whether the configured search result limit was reached.
    /// When true, additional matches may exist but were not returned.
    /// </summary>
    public bool MaxResultsHit { get; set; }

    /// <summary>
    /// The flattened list of matched folders and files.
    /// </summary>
    public List<FileSystemEntryDto> Results { get; set; } = new();
}