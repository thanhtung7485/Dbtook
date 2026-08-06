# Ocelot.json Editor

WPF C# .NET 8 application to open, search, edit, delete, and save routes in an Ocelot gateway configuration file.

## Run

```powershell
dotnet restore --ignore-failed-sources
dotnet run
```

## Usage

1. Click **Mở file...** and choose `ocelot.json` (or any JSON file with a top-level `Routes` array).
2. Use **Tìm kiếm** to filter routes by upstream/downstream path, host, port, scheme, or HTTP methods.
3. Edit cells in the grid (methods are comma-separated, e.g. `GET, POST`).
4. **Thêm route** / **Xóa route** to change the in-memory list.
5. **Lưu** or **Lưu thành...** writes changes back to disk. Other JSON properties outside the edited route fields are preserved when possible.

`DownstreamHostAndPorts` is edited via the first host/port pair in each route.
