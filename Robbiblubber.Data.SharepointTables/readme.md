# robbiblubber.org SharePoint Tables Library

The robbiblubber.org SharePoint Tables Library provides an ADO.NET provider for
SharePoint lists through Microsoft Graph. It allows .NET applications to read and
change list items using SQL statements and the familiar connection, command,
parameter and data reader interfaces.

The library also provides access to list and column metadata, SQL statements for
creating and changing lists, and Microsoft Entra ID authentication through the
Microsoft Authentication Library (MSAL).

The library targets .NET 10. Its namespace and assembly name are
`Robbiblubber.Data.SharepointTables`.

The repository can be found at
https://github.com/robbiblubber/Robbiblubber.Data.SharepointTables.NET.
For general information see https://robbiblubber.org/.

The robbiblubber.org SharePoint Tables Library is provided under the MIT license
and may be used without restrictions under the conditions of this license
agreement.


## Connecting to a site

An application needs a Microsoft Entra ID app registration with the Microsoft
Graph permissions required for its operations. Configure the authentication flow,
redirect URI and tenant consent as appropriate for that registration.

The following example uses interactive sign-in to connect to a SharePoint site:

```csharp
using Robbiblubber.Data.SharepointTables;

SharepointConnectionStringBuilder settings = new()
{
    Site = "https://contoso.sharepoint.com/sites/projects",
    Tenant = "contoso.onmicrosoft.com",
    ClientId = "YOUR-APPLICATION-CLIENT-ID",
    Authentication = SharepointAuthentication.INTERACTIVE
};

using SharepointConnection connection = new(settings.ConnectionString);
await connection.OpenAsync(CancellationToken.None);
```

`Site` accepts a site URL or a Microsoft Graph site ID. `Tenant` accepts a tenant
domain or ID; when omitted, it is derived from the site hostname.

Connection string keywords are case-insensitive and ignore spaces and underscores.
For example, `Client Id`, `ClientId` and `client_id` address the same setting.


## Reading list items

The following examples use the open `connection` from above. The list and column
names are examples and must match the target site.

```csharp
using SharepointCommand command = new(
    "SELECT ID, Title FROM [Project Tasks] WHERE Title LIKE @title ORDER BY Title",
    connection);

command.Parameters.AddWithValue("title", "Release%");

using SharepointDataReader reader =
    await command.ExecuteReaderAsync(CancellationToken.None);

while(await reader.ReadAsync(CancellationToken.None))
{
    Console.WriteLine($"{reader["ID"]}: {reader["Title"]}");
}
```

Lists can be addressed by display name, URL name or ID. Columns can be addressed
by internal name or display name. Names containing spaces can be quoted with
square brackets, double quotes or backticks.

Parameters use `@name`, `:name` or `$name`. Parameter names are case-insensitive;
the prefix can be omitted when adding a parameter to the collection.

`SELECT *` returns `ID` and the non-system columns. System columns can be selected
explicitly by name.


## Changing list items

`INSERT`, `UPDATE` and `DELETE` return the number of affected items through
`ExecuteNonQuery()` or `ExecuteNonQueryAsync()`. Values can be literals or
parameters.

```csharp
using SharepointCommand insert = new(
    "INSERT INTO [Project Tasks] (Title) VALUES (@title)", connection);

insert.Parameters.AddWithValue("title", "Prepare release notes");
int inserted = await insert.ExecuteNonQueryAsync(CancellationToken.None);

foreach(int id in insert.InsertedIds)
{
    Console.WriteLine($"Created item {id}.");
}
```

`InsertedIds` contains the IDs returned by the most recent insert operation.
Multiple rows can be inserted with multiple parenthesized value lists.

```csharp
using SharepointCommand update = new(
    "UPDATE [Project Tasks] SET Title = @title WHERE ID = @id", connection);

update.Parameters.AddWithValue("title", "Publish release notes");
update.Parameters.AddWithValue("id", 42);
await update.ExecuteNonQueryAsync(CancellationToken.None);

using SharepointCommand delete = new(
    "DELETE FROM [Project Tasks] WHERE ID = @id", connection);

delete.Parameters.AddWithValue("id", 43);
await delete.ExecuteNonQueryAsync(CancellationToken.None);
```

Updates and deletes use ETags to detect items changed after they were read.
Transactions are not supported. If an operation fails after changing some items,
those changes remain applied.


## Supported SQL

The provider implements a SQL subset for individual SharePoint lists:

| Statement | Supported features |
| --- | --- |
| `SELECT` | Column selection, `*`, list aliases, `TOP`, `WHERE`, `ORDER BY`, `LIMIT` and `OFFSET` |
| `INSERT` | Explicit column lists and one or more `VALUES` rows |
| `UPDATE` | Column assignments with an optional `WHERE` condition |
| `DELETE` | Item deletion with an optional `WHERE` condition |
| `CREATE TABLE` | List creation with column definitions and optional `IF NOT EXISTS` |
| `ALTER TABLE` | Adding, dropping and changing columns |
| `DROP TABLE` | List deletion with optional `IF EXISTS` |

Conditions support comparisons (`=`, `<>`, `!=`, `<`, `>`, `<=`, `>=`),
`AND`, `OR`, `NOT`, parentheses, `IS [NOT] NULL`, `[NOT] LIKE`, `[NOT] IN` and
`[NOT] BETWEEN`. Text comparisons are case-insensitive. `TOP` and `LIMIT` cannot
be combined in one statement.

This is not a full SQL database engine. Joins, `DISTINCT` and `GROUP BY` are not
supported.

### List and column definitions

Table definitions map to SharePoint lists and their columns. For example:

```sql
CREATE TABLE [Release Notes] (
    Title TEXT(255) NOT NULL,
    Published BOOLEAN,
    ReleaseDate DATE_TIME
)

ALTER TABLE [Release Notes] ADD COLUMN Category CHOICE('Feature', 'Fix', 'Other')

ALTER TABLE [Release Notes] DROP COLUMN Category

DROP TABLE [Release Notes]
```

Column types include `TEXT`, `NOTE`, `NUMBER`, `CURRENCY`, `DATE_TIME`, `DATE`,
`BOOLEAN`, `CHOICE`, `MULTI_CHOICE`, `LOOKUP`, `MULTI_LOOKUP`, `PERSON` and
`MULTI_PERSON`. Common SQL aliases such as `VARCHAR`, `INTEGER` and `BIT` are
also recognized.

Column definitions support options such as nullability, default values,
uniqueness, indexing, display names and descriptions. Definition statements
require permission to manage lists and return `-1` from `ExecuteNonQuery()`.


## Authentication

`SharepointConnectionStringBuilder.Authentication` selects the authentication
method:

| Value | Configuration |
| --- | --- |
| `INTERACTIVE` | User sign-in through a browser, or Windows Web Account Manager when `UseBroker` is enabled |
| `DEVICE_CODE` | User sign-in using a device code; suitable for console and remote applications |
| `CLIENT_SECRET` | Application authentication using `Tenant`, `ClientId` and `ClientSecret` |
| `CERTIFICATE` | Application authentication using `Tenant`, `ClientId` and a PFX file or certificate thumbprint |

Interactive sign-in uses the system browser by default, with `http://localhost`
as the default redirect URI. For Windows Web Account Manager, set `UseBroker` to
`true` and configure the redirect URI
`ms-appx-web://microsoft.aad.brokerplugin/<client ID>` in the app registration.

For certificate authentication, use `CertificateFile` and, if needed,
`CertificatePassword`, or use `CertificateThumbprint` to select a certificate
from the current-user certificate store.

`Scopes` accepts space-separated scopes. When omitted, the provider requests
Microsoft Graph's `.default` scope, using the permissions configured for the app
registration.

Connections with the same authentication configuration share a token provider.
Persistent token caching is enabled by default and can be disabled with
`TokenCache = false`. `TokenCacheDirectory` selects a cache directory, and
`SharepointTokenProvider.CacheError` reports failures to initialize persistent
caching. `SignOutAsync()` signs out through the connection's token provider.

Set `connection.Interactive = false` to prevent sign-in prompts. Device-code
instructions are written to standard error by default; applications can provide
their own `SharepointTokenProvider.DeviceCodeHandler`. A custom implementation
of `ISharepointTokenProvider` can be assigned to `connection.TokenProvider`
before opening the connection.


## Metadata and ADO.NET integration

`SharepointConnection` provides `GetListsAsync()`, `GetListAsync()` and
`GetColumnsAsync()` for exploring a site. `ClearCache()` clears cached list and
column metadata.

The standard `GetSchema()` API exposes metadata collections including `Tables`,
`Columns` and `Lists`. `SharepointDataReader.GetColumnSchema()` exposes result
column metadata, including the base list and internal column names, and marks
`ID` as the key column.

Applications using `DbProviderFactories` can register the provider explicitly:

```csharp
using System.Data.Common;
using Robbiblubber.Data.SharepointTables;

DbProviderFactories.RegisterFactory(
    "Robbiblubber.Data.SharepointTables",
    SharepointProviderFactory.Instance);
```


## Execution and limitations

Items are read page by page. `PageSize` defaults to 500 and accepts values from
1 to 5000. The complete condition is evaluated locally; compatible parts are
also sent to Microsoft Graph to reduce the items transferred. An equality
condition on `ID` can load the item directly. Sorting, offsets and limits are
applied locally, and `ORDER BY` loads all matching items before returning the
first row. Take this into account when querying large lists.

Numbers are returned as `double`, currency values as `decimal`, and dates as UTC
`DateTime` values. Lookup and person columns return item or user IDs. Multiple
values are returned as text separated by `; `; writes accept collections or
semicolon-separated text for supported multi-value columns. Read-only columns,
hyperlink columns, picture columns and columns with unknown types cannot be
written through this provider.

Only text commands are supported. Asynchronous operations accept cancellation
tokens, and `SharepointCommand.Cancel()` cancels an active command. Request
timeout and retry behavior can be configured through `Timeout` and `RetryCount`.
`GraphEndpoint` and `AuthorityHost` allow configuration for other Microsoft
cloud environments.

The connection's `InfoMessage` event reports informational messages, including
conditions evaluated locally. `SharepointException` exposes the HTTP status,
Graph error code and request ID when available, and a statement position for
SQL parsing errors.
