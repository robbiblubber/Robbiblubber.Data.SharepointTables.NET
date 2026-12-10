# SharePoint Tables Driver – Manual Test Checklist

This sample tests steps G1 to G3 of `Robbiblubber.Data.SharepointTables`: sign-in, site, lists and columns (G1), `SELECT`
statements with the data reader (G2) and data changes with `INSERT`, `UPDATE` and `DELETE` (G3). Sections 0–15 were accepted with
G2; new are sections 16–20.

The window has the connection fields at the top, the connection string below them (secrets shown as `***`), the lists on the left
and two tabs on the right: "Columns" shows the columns of the selected list, "SQL" executes statements. The log is at the bottom;
every log line about a request says how many HTTP requests it took. With "Log requests" checked, every request is logged as
`GET /v1.0/… → 200`. The fields (without secrets) are stored in `%LOCALAPPDATA%\robbiblubber.org\SharepointTables\sample.connection`,
the last statement in `sample.sql` next to it.

Sections marked **(G1)** were part of the first delivery; repeat them briefly, the rest is new.

## 0. Preparation in Microsoft Entra ID (once)

- [x] Create an app registration (Entra admin center › App registrations › New registration, "Accounts in this organizational
      directory only"). Note the "Application (client) ID".
- [x] Authentication › Add a platform › "Mobile and desktop applications": add the redirect URI `http://localhost` (and, only for
      the broker in section 7, `ms-appx-web://microsoft.aad.brokerplugin/<client ID>`). Set "Allow public client flows" to "Yes"
      (needed for the device code).
- [x] API permissions › Microsoft Graph › Delegated: `Sites.ReadWrite.All` or `Sites.Selected` with access to the test site;
      "Grant admin consent". For section 8 also Application permissions and a client secret.
- [x] The test site has a list `Tasks` with these columns: `Title` (default), `Notes` (multiple lines), `Amount` (number), `Price`
      (currency), `Due` (date), `Done` (yes/no), `Status` (choice: Open, Closed), `Tags` (choice, multiple selections), `Customer`
      (lookup to another list), `Assigned to` (person), `Link` (hyperlink), optionally `Total` (calculated, `=[Amount]*2`). Add at
      least five items with different values; leave some fields empty.

## 1. Start (G1, changed)

- [x] Start the sample: "Authentication" shows `INTERACTIVE`, "Token cache" is checked, **"Use broker" is not checked** (new
      default). Only "Connect" and "Sign out" are enabled.
- [x] Enter site and client ID: the connection string shows `Site=…;Client Id=…`. Check "Use broker": `Use Broker=true` is added;
      uncheck it again: it disappears.

## 2. Interactive sign-in (G1)

- [x] Click "Connect": the system browser opens the Microsoft sign-in page; after signing in, the browser shows "Authentication
      complete" and the log shows `Connected to "<site title>" … 1 request(s)` and `n lists in … ms, 1 request(s).`
- [x] No line `Token cache not persistent: …` appears. Disconnect and connect again: no sign-in.

## 3. Lists and columns (G1, changed)

- [x] The lists, "Show hidden/system lists" and "Refresh" work as before.
- [x] Select `Tasks`: the "Columns" tab shows the columns. New: the column `IS_SYSTEM` is checked for the SharePoint columns
      (`ContentType`, `Attachments`, `Created`, `Modified`, `Author`, `Editor`, `LinkTitle`, `_…` and so on) and unchecked for your
      own columns, `Title` and `ID`.
- [x] `DATA_TYPE` of the multiple choice column `Tags` is `multi_choice`; `LinkTitle`, `Edit`, `DocIcon` and similar are `computed`;
      `ContentType` is `text`; `Attachments` is `boolean`. Report any column that is still `unknown` (except your hyperlink
      columns, see section 11).

## 10. Select all items

- [x] Double-click `Tasks` in the list view: the "SQL" tab opens with `SELECT * FROM "Tasks"` and shows all items. The label says
      `n row(s) from "Tasks"`, the log `n row(s) from "Tasks" in … ms (first row after … ms), 1 request(s).` and the line
      `Columns: ID (counter), Title (text), …`.
- [x] The columns are `ID` and your own columns; SharePoint columns (`Created`, `Author`, `ContentType` …) are not included.
- [x] Check "Log requests" and execute again (F5 or Ctrl+Enter in the statement): the log shows one request
      `GET /v1.0/sites/…/lists/…/items?$expand=fields($select=Title,Notes,…)&$top=500 → 200`.
- [x] `SELECT ID, Created, Modified, Author, Editor FROM Tasks`: system columns can be selected by name. `Author`/`Editor` show the
      user IDs (numbers).

## 11. Values

Check in the grid of `SELECT * FROM Tasks`:

- [x] `Amount`: numbers (decimal places as entered); `Price`: numbers; `Done`: check boxes; `Due`: dates **in UTC**, so a date
      without time shows the previous day at 23:00 (winter) or 22:00 (summer). Tell me if you would rather have local time.
- [x] `Status`: the choice text; `Tags`: the selected values joined with `; ` (for example `A; C`); empty fields are empty.
- [x] `Customer`: the ID of the referenced item (a number); `AssignedTo` (or the internal name of your person column): a number
      (the user ID in the site).
- [x] `Link`: the URL. If the hyperlink column has the type `unknown` on the "Columns" tab, the log line `Columns: …` of the
      result shows it as `(hyperlink)`.
- [x] `Total` (if present): the calculated number.
- [x] Report every column whose values look wrong or are empty although the item has a value (with the column name and what the
      browser shows).

## 12. Conditions, sorting and paging

Execute each statement and compare the result with the list in the browser. With "Log requests" checked, look at the `$filter` in
the request.

- [x] `SELECT ID, Title FROM Tasks WHERE ID = 2`: one row; the request is `GET …/items/2?$expand=…` (no list request).
- [x] `SELECT ID, Title FROM Tasks WHERE ID = 9999`: no row, no error.
- [x] `SELECT * FROM Tasks WHERE Status = 'Open'`: only open items; the request contains `$filter=fields/Status eq 'Open'` and
      `[Prefer: HonorNonIndexedQueriesWarningMayFailRandomly]`.
- [x] `SELECT * FROM Tasks WHERE status = 'open'`: the same rows (column names and text are case-insensitive).
- [x] `SELECT * FROM Tasks WHERE Amount > 10 AND Done = true`: `$filter=fields/Amount gt 10`; `Done` is checked on the client.
- [x] `SELECT * FROM Tasks WHERE Title LIKE 'A%'`: titles starting with A or a; `$filter=startswith(fields/Title, 'A')`.
- [x] `SELECT * FROM Tasks WHERE Title LIKE '%a%'`: titles containing a; no `$filter`.
- [x] `SELECT * FROM Tasks WHERE Amount IS NULL OR Status IN ('Closed')`, `… WHERE Due BETWEEN '2026-01-01' AND '2026-06-30'`,
      `… WHERE NOT Done`, `… WHERE Tags LIKE '%B%'`: compare with the browser.
- [x] `SELECT Title, Amount FROM Tasks ORDER BY Amount DESC`: largest first, empty amounts last.
- [x] `SELECT Title FROM Tasks ORDER BY 1 LIMIT 2 OFFSET 1`, `SELECT TOP 3 * FROM Tasks`: the expected rows. With `TOP 3` and no
      condition the request has `$top=3`.
- [x] `SELECT t.Title AS Name, [Due] FROM Tasks t`: the columns `Name` and `Due`.
- [x] Display names work too: `SELECT "Assigned to" FROM Tasks` (or the display name of your person column) shows the column with
      its internal name.
- [x] If an `INFO The condition could not be sent to SharePoint …` line appears, the statement still returns the right rows.
      Please send me the line.

## 13. Large lists and paging

- [x] If a list with more than 500 items exists: `SELECT * FROM <list>` shows all items; with "Log requests" there is one request
      per 500 items, the following ones with `$skiptoken`.
- [x] Click "Cancel" while a large list is loading: the log shows `Cancelled.`

## 14. Column schema

- [x] Check "Show column schema", execute `SELECT ID, *, Title AS T FROM Tasks`: the grid shows one row per result column with
      `BaseTableName` `Tasks`, `BaseColumnName` the internal names, `IsKey` only for `ID`, `IsReadOnly` for `ID` and calculated or
      computed columns, `AllowDBNull` unchecked for `ID` and `Title`, `IsAliased` for `T`, `DataType` the .NET type and
      `DisplayName`. No items are loaded (`0 request(s)` when the columns are cached). Uncheck it again.

## 15. Errors

- [x] `SELECT * FROM Nothing`: `ERROR SharepointException: List not found: Nothing`, `Position: 14`, the cursor is placed before
      `Nothing`.
- [x] `SELECT Nothing FROM Tasks`: `Unknown column: Nothing`, `Position: 7`.
- [x] `SELECT * FROM Tasks WHERE`: `Value or column expected, found end of statement.`
- [x] `SELECT COUNT(*) FROM Tasks`: `Functions are not supported: COUNT`; `SELECT * FROM Tasks JOIN x`: `Joins are not supported.`
- [x] `SELECT * FROM Tasks WHERE Title = @x`: `The parameter @x has no value.`
- [x] `UPDATE Tasks SET Title = 'x'`: `ERROR NotSupportedException: UPDATE is not implemented yet.`
- [x] Select only part of the text (for example the second of two statements) and press F5: only the selection is executed.

## 16. Insert

Use a test list (or `Tasks`) whose items you may change. After each statement, check the result in the browser (refresh the page).
The log shows `n item(s) changed in "Tasks" in … ms, k request(s)`, for inserts also `new ID(s): …`.

- [ ] `INSERT INTO Tasks (Title, Amount, Price, Due, Done, Status) VALUES ('G3 one', 12.5, 3.75, '2026-12-24', true, 'Open')`:
      `1 item(s) changed`, one new ID; the browser shows the item with these values (the date as 24 December).
- [ ] `INSERT INTO Tasks (Title, Tags) VALUES ('G3 tags', 'A; C')`: the item has both choices.
- [ ] `INSERT INTO Tasks (Title, Customer, AssignedTo) VALUES ('G3 lookup', <ID of a customer item>, <your user ID>)`: lookup and
      person are set (your user ID is the number in `Author` of an item you created, see section 10). Use the internal name of your
      person column.
- [ ] `INSERT INTO Tasks (Title, Link) VALUES ('G3 link', 'https://example.com')`: `ERROR SharepointException: The column Link
      (unknown) cannot be written through Microsoft Graph.` with `Position: 26`; nothing is created (Graph ignores hyperlink
      values). With "Show column schema", `Link` is `IsReadOnly`.
- [ ] `INSERT INTO Tasks (Title) VALUES ('G3 a'), ('G3 b'), ('G3 c')`: `3 item(s) changed`, three IDs; with "Log requests" one
      request `POST /v1.0/$batch → 200`.

## 17. Update

- [ ] `UPDATE Tasks SET Amount = 99, Notes = 'changed' WHERE ID = <ID from 16>`: `1 item(s) changed`; with "Log requests" a
      `GET …/items/<ID>?…` and a `PATCH …/items/<ID>/fields → 200`.
- [ ] `UPDATE Tasks SET Notes = NULL WHERE ID = <ID>`: the notes are empty in the browser.
- [ ] `UPDATE Tasks SET Done = false WHERE Title LIKE 'G3%'`: the number of `G3` items; one `$batch` request for up to 20 items.
- [ ] `UPDATE Tasks SET Title = 'x' WHERE ID = <ID> AND Title = 'wrong'`: `0 item(s) changed`, nothing changes (this is how rqoon
      will detect changes by others).
- [ ] Optional (needs the debugger): set a breakpoint in `_ChangeExecutor.ExecuteAsync` after the items are loaded, change the
      item in the browser, continue: the `PATCH` returns 412, `0 item(s) changed` and `INFO 1 of 1 items were changed or deleted by
      someone else …`.

## 18. Delete

- [ ] `DELETE FROM Tasks WHERE ID = 999999`: `0 item(s) changed`, no error.
- [ ] `DELETE FROM Tasks WHERE Title LIKE 'G3%'`: all `G3` items are gone (in the recycle bin of the site).

## 19. Errors

- [ ] `UPDATE Tasks SET ID = 1`, `UPDATE Tasks SET Modified = '2026-01-01'`: `The column … is read-only.` with the position of the
      column; nothing changes.
- [ ] `UPDATE Tasks SET Amount = 'abc'`: `Invalid value for column Amount (number): abc`.
- [ ] `INSERT INTO Tasks VALUES ('x')`: `The column list is missing.`; `INSERT INTO Tasks (Title) VALUES ('a', 'b')`:
      `1 values expected, found 2.`
- [ ] `INSERT INTO Tasks (Title) VALUES ('x')` on a list where you have no write permission (if there is one): an error with
      `HTTP 403`.
- [ ] `INSERT INTO Tasks (Title, Amount) VALUES ('G3 x', 'abc')`: nothing is created.

## 20. Choice values

- [ ] `UPDATE Tasks SET Status = 'Unknown' WHERE ID = <ID>`: SharePoint either accepts the value (if "fill-in choices" is allowed)
      or returns an error; tell me which.

## 21. Definitions (G6)

Needs the permission to manage lists (`Sites.Manage.All`, or `Sites.Selected` with the role `manage`); without it Graph answers
`HTTP 403` and nothing is changed. Use a test site.

- [ ] `CREATE TABLE G6Projects (Title TEXT(100) NOT NULL DISPLAY 'Name', Code VARCHAR(20) UNIQUE, Notes NOTE, Budget CURRENCY
      DEFAULT 1000, Start DATE, Done BOOLEAN DEFAULT FALSE, Phase CHOICE('Plan', 'Build') DEFAULT 'Plan', Tags MULTI_CHOICE('A',
      'B'), Customer LOOKUP(Tasks), Owner PERSON, Home HYPERLINK) DESCRIPTION 'G6 test'`: the list appears in SharePoint with
      these columns; Title is shown as "Name", required, at most 100 characters; Code requires unique values; the defaults are
      set; Tags are check boxes. Tell me what SharePoint does differently.
- [ ] The list appears in the list view and `SELECT * FROM G6Projects` works; `INSERT INTO G6Projects (Title, Code)
      VALUES ('P1', 'A1')` twice: the second fails because of the unique code.
- [ ] `CREATE TABLE G6Projects (A TEXT)`: error "exists already"; with `IF NOT EXISTS`: no error, a message.
- [ ] `ALTER TABLE G6Projects ADD COLUMN Priority NUMBER NOT NULL DEFAULT 3 DISPLAY 'Priority (1-5)'`: the column appears.
- [ ] `ALTER TABLE G6Projects ALTER COLUMN Phase SET CHOICES ('Plan', 'Build', 'Run'), SET DISPLAY 'Stage'`, then `ALTER TABLE
      G6Projects ALTER COLUMN Priority DROP NOT NULL, DROP DEFAULT`: SharePoint shows the changes.
- [ ] `ALTER TABLE G6Projects DROP COLUMN Notes`: the column is gone; `DROP COLUMN Title` and `DROP COLUMN ID`: error, nothing
      changed; `DROP COLUMN IF EXISTS Nope`: a message.
- [ ] `DROP TABLE G6Projects`: the list is deleted (it goes to the recycle bin of the site); `DROP TABLE IF EXISTS G6Projects`:
      a message.
- [ ] Without the permission (production app): the error of Graph (`HTTP 403`, accessDenied) is shown, nothing is created.

## 4.–9. Further G1 sections

Only if not done yet: all columns in batches, token cache and sign-out, device code and broker, app-only, connection errors as
described in the G1 checklist. Please report the findings of sections 5 to 9 together with G2.
