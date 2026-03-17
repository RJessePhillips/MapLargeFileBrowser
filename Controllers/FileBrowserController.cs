using MapLargeFileBrowser.Services;
using Microsoft.AspNetCore.Mvc;

namespace MapLargeFileBrowser.Controllers;

/// <summary>
/// Thin API controller.
/// It mostly validates inputs and hands the real work to the service layer.
/// Route includes v1 so the API can be versioned later.
/// </summary>
[ApiController]
[Route("api/v1/files")]
public sealed class FileBrowserController : ControllerBase
{
    private readonly IFileBrowserService _fileBrowserService;

    public FileBrowserController(IFileBrowserService fileBrowserService)
    {
        _fileBrowserService = fileBrowserService;
    }

    /// <summary>
    /// Browse the contents of a folder under the configured root path.
    /// </summary>
    [HttpGet("browse")]
    public IActionResult Browse([FromQuery] string? path = "/")
    {
        try
        {
            var response = _fileBrowserService.Browse(path ?? "/");
            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            // The caller passed something invalid, such as a malformed path.
            return BadRequest(new { error = ex.Message });
        }
        catch (DirectoryNotFoundException ex)
        {
            // The requested folder does not exist.
            return NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            // The path exists but the process is not allowed to read it.
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Search for files and folders under a given folder.
    /// </summary>
    [HttpGet("search")]
    public IActionResult Search([FromQuery] string? path = "/", [FromQuery] string? query = null)
    {
        try
        {
            var response = _fileBrowserService.Search(path ?? "/", query ?? string.Empty);
            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            // Usually a bad query or invalid path.
            return BadRequest(new { error = ex.Message });
        }
        catch (DirectoryNotFoundException ex)
        {
            // The base folder for the search could not be found.
            return NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Upload a file into the current folder under the configured root path.
    /// </summary>
    [HttpPost("upload")]
    [RequestSizeLimit(100_000_000)]
    public async Task<IActionResult> Upload([FromQuery] string? path = "/", [FromForm] IFormFile? file = null, CancellationToken cancellationToken = default)
    {
        try
        {
            if (file is null)
            {
                return BadRequest(new { error = "A file is required." });
            }

            var response = await _fileBrowserService.UploadAsync(path ?? "/", file, cancellationToken);
            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (DirectoryNotFoundException ex)
        {
            // Upload target folder does not exist.
            return NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Download a file under the configured root path.
    /// </summary>
    [HttpGet("download")]
    public IActionResult Download([FromQuery] string path)
    {
        try
        {
            var download = _fileBrowserService.OpenDownload(path);
            return File(download.Stream, download.ContentType, download.FileName);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (FileNotFoundException ex)
        {
            // The requested file does not exist.
            return NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }
}