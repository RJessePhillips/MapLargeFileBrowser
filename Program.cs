using MapLargeFileBrowser.Options;
using MapLargeFileBrowser.Services;

var builder = WebApplication.CreateBuilder(args);

// Register API controllers.
builder.Services.AddControllers();

// Bind FileBrowser settings from configuration.
builder.Services.Configure<FileBrowserOptions>(
    builder.Configuration.GetSection(FileBrowserOptions.SectionName));

// Register the file browser service.
builder.Services.AddSingleton<IFileBrowserService, FileBrowserService>();

var app = builder.Build();

// Serve index.html and static assets from wwwroot.
app.UseDefaultFiles();
app.UseStaticFiles();

// Map attribute-routed controllers.
app.MapControllers();

app.Run();