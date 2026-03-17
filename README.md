# MapLarge File Browser - .NET 8

This is a small end-to-end proof-of-concept for the coding exercise - requirements only
Additional features will be added if time allows
It includes:

- ASP.NET Core .NET 8 JSON API
- Vanilla JavaScript single page app
- Deep-linkable hash routes
- Browse folders/files
- Search folders/files by name
- Upload files
- Download files
- Folder/file counts and total visible file sizes

## Run

```bash
dotnet restore
dotnet run
```

Then open the launched URL.

## Configurable home directory

Edit `appsettings.json`:

```json
"FileBrowser": {
  "RootPath": "SampleRoot",
  "SearchMaxResults": 500
}
```

`RootPath` may be absolute or relative to the project folder.

## Deep-link examples

- `#/browse?path=/`
- `#/browse?path=/Documents`
- `#/search?path=/Logs&query=error`

## Notes for the code review

- The API keeps all filesystem logic in a service class instead of mixing it into the controller.
- Paths are normalized and locked to the configured root directory to prevent `../` traversal.
- The client renders everything with vanilla JavaScript and keeps view state in the URL.
