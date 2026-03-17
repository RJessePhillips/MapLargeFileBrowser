namespace MapLargeFileBrowser.Options;

/// <summary>
/// Configuration settings for the file browser.
/// </summary>
public sealed class FileBrowserOptions
{
    /// <summary>
    /// Configuration section name used for binding in Program.cs.
    /// </summary>
    public const string SectionName = "FileBrowser";

    /// <summary>
    /// Root folder used for all browse, search, upload, and download operations.
    /// May be configured as either an absolute path or a path relative to the app root.
    /// </summary>
    public string RootPath { get; set; } = "SampleRoot";

    /// <summary>
    /// Maximum number of search results returned by the API.
    /// Helps keep recursive searches responsive for the sample app.
    /// </summary>
    public int SearchMaxResults { get; set; } = 500;
}