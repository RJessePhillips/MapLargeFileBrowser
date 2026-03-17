using System.Globalization;
using MapLargeFileBrowser.Models;
using MapLargeFileBrowser.Options;
using Microsoft.Extensions.Options;

namespace MapLargeFileBrowser.Services;

/// <summary>
/// Handles file system operations for browsing, searching, uploading, and downloading
/// within the configured root folder.
/// </summary>
public sealed class FileBrowserService : IFileBrowserService
{
    private readonly FileBrowserOptions _options;
    private readonly string _rootPath;

    public FileBrowserService(IOptions<FileBrowserOptions> options, IWebHostEnvironment environment)
    {
        _options = options.Value;

        // Support either an absolute root path or a path relative to the app root.
        _rootPath = Path.IsPathRooted(_options.RootPath)
            ? Path.GetFullPath(_options.RootPath)
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, _options.RootPath));

        // Ensure the configured root folder exists.
        Directory.CreateDirectory(_rootPath);
    }

    public BrowseResponseDto Browse(string relativePath)
    {
        var absolutePath = ResolveDirectoryPath(relativePath);
        var directoryInfo = new DirectoryInfo(absolutePath);

        if (!directoryInfo.Exists)
        {
            throw new DirectoryNotFoundException($"Directory not found: {relativePath}");
        }

        // Load folders and files in the current directory only.
        var folders = directoryInfo
            .EnumerateDirectories("*", SafeEnumerationOptions())
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .Select(ToDirectoryDto)
            .ToList();

        var files = directoryInfo
            .EnumerateFiles("*", SafeEnumerationOptions())
            .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Select(ToFileDto)
            .ToList();

        return new BrowseResponseDto
        {
            CurrentPath = ToRelativePath(absolutePath),
            ParentPath = GetParentRelativePath(absolutePath),
            FolderCount = folders.Count,
            FileCount = files.Count,
            TotalFileBytes = files.Sum(f => f.SizeInBytes),
            Folders = folders,
            Files = files
        };
    }

    public SearchResponseDto Search(string baseRelativePath, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException("Search query is required.", nameof(query));
        }

        var absoluteBasePath = ResolveDirectoryPath(baseRelativePath);
        var results = new List<FileSystemEntryDto>();
        var comparison = CultureInfo.InvariantCulture.CompareInfo;
        var hitLimit = false;

        // Search matching directories first.
        foreach (var directory in Directory.EnumerateDirectories(absoluteBasePath, "*", SearchEnumerationOptions()))
        {
            if (NameContains(directory, query, comparison))
            {
                results.Add(ToDirectoryDto(new DirectoryInfo(directory)));

                if (results.Count >= _options.SearchMaxResults)
                {
                    hitLimit = true;
                    break;
                }
            }
        }

        // Continue with files only if the result limit has not been reached yet.
        if (!hitLimit)
        {
            foreach (var file in Directory.EnumerateFiles(absoluteBasePath, "*", SearchEnumerationOptions()))
            {
                if (NameContains(file, query, comparison))
                {
                    results.Add(ToFileDto(new FileInfo(file)));

                    if (results.Count >= _options.SearchMaxResults)
                    {
                        hitLimit = true;
                        break;
                    }
                }
            }
        }

        // Sort directories first, then by name.
        var orderedResults = results
            .OrderByDescending(r => r.IsDirectory)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new SearchResponseDto
        {
            BasePath = ToRelativePath(absoluteBasePath),
            Query = query,
            FolderCount = orderedResults.Count(r => r.IsDirectory),
            FileCount = orderedResults.Count(r => !r.IsDirectory),
            TotalMatches = orderedResults.Count,
            TotalFileBytes = orderedResults.Where(r => !r.IsDirectory).Sum(r => r.SizeInBytes),
            MaxResultsHit = hitLimit,
            Results = orderedResults
        };
    }

    public async Task<UploadResponseDto> UploadAsync(string relativePath, IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new ArgumentException("A non-empty file is required.", nameof(file));
        }

        var targetDirectory = ResolveDirectoryPath(relativePath);

        // Ensure the target folder exists before writing the file.
        Directory.CreateDirectory(targetDirectory);

        // Strip any path segments from the uploaded file name.
        var safeFileName = Path.GetFileName(file.FileName);
        var targetFilePath = Path.Combine(targetDirectory, safeFileName);

        await using var targetStream = new FileStream(
            targetFilePath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        await file.CopyToAsync(targetStream, cancellationToken);

        return new UploadResponseDto
        {
            FileName = safeFileName,
            SavedToPath = CombineRelativePath(relativePath, safeFileName),
            SizeInBytes = file.Length
        };
    }

    public (Stream Stream, string FileName, string ContentType) OpenDownload(string relativeFilePath)
    {
        var absolutePath = ResolveFilePath(relativeFilePath);

        if (!File.Exists(absolutePath))
        {
            throw new FileNotFoundException("File not found.", relativeFilePath);
        }

        var stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return (stream, Path.GetFileName(absolutePath), "application/octet-stream");
    }

    private FileSystemEntryDto ToDirectoryDto(DirectoryInfo directoryInfo)
    {
        return new FileSystemEntryDto
        {
            Name = directoryInfo.Name,
            RelativePath = ToRelativePath(directoryInfo.FullName),
            ParentRelativePath = ToRelativePath(directoryInfo.Parent?.FullName ?? _rootPath),
            IsDirectory = true,
            SizeInBytes = 0,
            LastModifiedUtc = directoryInfo.LastWriteTimeUtc
        };
    }

    private FileSystemEntryDto ToFileDto(FileInfo fileInfo)
    {
        return new FileSystemEntryDto
        {
            Name = fileInfo.Name,
            RelativePath = ToRelativePath(fileInfo.FullName),
            ParentRelativePath = ToRelativePath(fileInfo.DirectoryName ?? _rootPath),
            IsDirectory = false,
            SizeInBytes = fileInfo.Length,
            LastModifiedUtc = fileInfo.LastWriteTimeUtc
        };
    }

    private string ResolveDirectoryPath(string? relativePath)
    {
        return ResolveAbsolutePath(relativePath);
    }

    private string ResolveFilePath(string? relativePath)
    {
        return ResolveAbsolutePath(relativePath);
    }

    private string ResolveAbsolutePath(string? relativePath)
    {
        var normalizedRelativePath = NormalizeRelativePath(relativePath);

        // Combine the requested path under the configured root.
        var combinedPath = Path.Combine(
            _rootPath,
            normalizedRelativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

        // Resolve the final absolute path before validating it.
        var fullPath = Path.GetFullPath(combinedPath);

        // Prevent access outside the configured root folder.
        if (!IsUnderRoot(fullPath))
        {
            throw new UnauthorizedAccessException("The requested path is outside the configured home directory.");
        }

        return fullPath;
    }

    private static string NormalizeRelativePath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath == "/")
        {
            return "/";
        }

        var trimmed = relativePath.Replace('\\', '/').Trim();

        if (!trimmed.StartsWith('/'))
        {
            trimmed = "/" + trimmed;
        }

        return trimmed;
    }

    private bool IsUnderRoot(string fullPath)
    {
        if (string.Equals(fullPath, _rootPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Add a trailing separator to avoid false matches such as C:\Root2 vs C:\Root.
        var rootWithSeparator = _rootPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootPath
            : _rootPath + Path.DirectorySeparatorChar;

        return fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase);
    }

    private string ToRelativePath(string absolutePath)
    {
        var relative = Path.GetRelativePath(_rootPath, absolutePath);

        if (relative == ".")
        {
            return "/";
        }

        return "/" + relative.Replace('\\', '/');
    }

    private string GetParentRelativePath(string absolutePath)
    {
        if (string.Equals(absolutePath, _rootPath, StringComparison.OrdinalIgnoreCase))
        {
            return "/";
        }

        var parentPath = Directory.GetParent(absolutePath)?.FullName ?? _rootPath;

        // Keep the visible parent path within the configured root.
        if (!IsUnderRoot(parentPath))
        {
            parentPath = _rootPath;
        }

        return ToRelativePath(parentPath);
    }

    private static string CombineRelativePath(string folderPath, string name)
    {
        var normalizedFolder = string.IsNullOrWhiteSpace(folderPath) ? "/" : folderPath.Replace('\\', '/');
        normalizedFolder = normalizedFolder == "/" ? string.Empty : normalizedFolder.TrimEnd('/');

        return $"{normalizedFolder}/{name}";
    }

    private static bool NameContains(string fullPath, string query, CompareInfo compareInfo)
    {
        var name = Path.GetFileName(fullPath);
        return compareInfo.IndexOf(name, query, CompareOptions.IgnoreCase) >= 0;
    }

    private static EnumerationOptions SafeEnumerationOptions() => new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false
    };

    private static EnumerationOptions SearchEnumerationOptions() => new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = true,
        ReturnSpecialDirectories = false
    };
}