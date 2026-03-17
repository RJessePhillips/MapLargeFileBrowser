namespace MapLargeFileBrowser.Models;

/// <summary>
/// Shared DTO used to represent either a file or a folder in API responses.
/// This keeps the client rendering logic simple because browse and search results
/// can use the same shape for each row.
/// </summary>
public sealed class FileSystemEntryDto
{
    /// <summary>
    /// The name of the file or folder only, without any parent path information.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The virtual path of the entry relative to the configured home directory.
    /// Example: /Documents/Notes.txt
    /// </summary>
    public string RelativePath { get; set; } = "/";

    /// <summary>
    /// Indicates whether this entry represents a folder.
    /// False means the entry represents a file.
    /// </summary>
    public bool IsDirectory { get; set; }

    /// <summary>
    /// The size of the entry in bytes.
    /// Files use their actual size.
    /// Directories use 0 in this proof-of-concept.
    /// </summary>
    public long SizeInBytes { get; set; }

    /// <summary>
    /// The UTC timestamp for when the file or folder was last modified.
    /// </summary>
    public DateTime LastModifiedUtc { get; set; }

    /// <summary>
    /// The virtual parent path of the entry.
    /// This is especially useful in search results so the UI can show where a match lives.
    /// </summary>
    public string ParentRelativePath { get; set; } = "/";
}