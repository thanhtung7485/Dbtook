# SQL Table Cleaner

WPF C# .NET 8 application for reviewing and clearing data from selected SQL Server tables.

## Run

```powershell
dotnet restore --ignore-failed-sources
dotnet run
```

If NuGet is available normally, `dotnet restore` is enough. This workspace used `--ignore-failed-sources` because external NuGet access was unavailable while packages already existed in the local cache.

## Configure

Edit `appsettings.json`:

```json
{
  "Connection": {
    "Server": "localhost",
    "Database": "YourDatabase",
    "User": "sa",
    "Password": "",
    "TrustServerCertificate": true,
    "Encrypt": true,
    "ConnectionTimeout": 15
  },
  "Safety": {
    "BlockedTables": [
      "dbo.Users",
      "dbo.Roles",
      "AuditLog"
    ]
  },
  "Logging": {
    "HistoryFilePath": "Logs/delete-history.csv"
  }
}
```

Leave `User` empty to use Windows Authentication. Fill `User` and `Password` to use SQL Authentication. Blocked table names can be written as `TableName` or `schema.TableName`.

## Behavior

- `Test Connection` validates the connection, saves the current connection fields into `appsettings.json`, then loads all non-system user tables.
- The table list supports search, select all, deselect all, row counts, blocked-table status, and per-table execution status.
- `DELETE` mode orders selected tables by foreign-key dependency where possible, deleting child tables before parent tables.
- `TRUNCATE` mode does not drop or disable constraints. SQL Server will reject tables referenced by foreign keys.
- Every clear attempt appends a CSV row to `Logs/delete-history.csv` with table, action, row count, user, timestamp, status, and error message.

## Safety Notes

- Run this only against a database you are allowed to clear.
- Prefer a least-privilege SQL account that can clear only approved tables.
- Keep production tables in `Safety.BlockedTables`.
- Passwords in `appsettings.json` are plain text. For production, use Windows Authentication, environment-specific secret storage, or an encrypted configuration provider.
- Take a verified backup before running destructive actions.
