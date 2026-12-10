namespace Robbiblubber.Data.SharepointTables.Samples.Driver;

using System.Data;
using System.Diagnostics;
using System.Runtime.Versioning;
using Robbiblubber.Data.SharepointTables;



/// <summary>This class implements the main window of the sample.</summary>
[SupportedOSPlatform("windows")]
public partial class MainWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection.</summary>
	private SharepointConnection? _Connection;

	/// <summary>Request counter.</summary>
	private readonly _CountingHandler _Counter = new();

	/// <summary>Version of the column request; older results are discarded.</summary>
	private int _ColumnsVersion;

	/// <summary>Determines if a long operation is running.</summary>
	private bool _Busy;

	/// <summary>Running statement, if any.</summary>
	private SharepointCommand? _Command;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public MainWindow()
	{
		InitializeComponent();

		_ComboAuthentication.DataSource = Enum.GetValues<SharepointAuthentication>();
		_LoadSettings();

		IntPtr handle = Handle;
		SharepointTokenProvider.ParentWindow = () => handle;
		SharepointTokenProvider.DeviceCodeHandler = _ShowDeviceCodeAsync;
		_Counter.Logger = m => BeginInvoke(() => { if(_CheckLogRequests.Checked) { _Log("    " + m); } });

		_UpdateControls();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings file (the connection string without secrets).</summary>
	private static string _SettingsFile
	{
		get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "robbiblubber.org", "SharepointTables", "sample.connection"); }
	}


	/// <summary>Gets the file of the last statement.</summary>
	private static string _SqlFile
	{
		get { return Path.Combine(Path.GetDirectoryName(_SettingsFile)!, "sample.sql"); }
	}


	/// <summary>Gets the selected authentication.</summary>
	private SharepointAuthentication _Authentication
	{
		get { return ((_ComboAuthentication.SelectedItem is SharepointAuthentication a) ? a : SharepointAuthentication.INTERACTIVE); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a table in a grid; the grid columns are created anew in the order of the table.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="table">Table.</param>
	private static void _Bind(DataGridView grid, DataTable table)
	{
		grid.DataSource = null;
		grid.Columns.Clear();
		grid.DataSource = table;
		foreach(DataGridViewColumn i in grid.Columns) { i.DisplayIndex = i.Index; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the connection string from the fields.</summary>
	/// <param name="secrets">Determines if secrets are included.</param>
	/// <returns>Returns the connection string.</returns>
	private string _BuildConnectionString(bool secrets)
	{
		SharepointConnectionStringBuilder b = new()
		{
			Site = _TextSite.Text.Trim(),
			Tenant = _TextTenant.Text.Trim(),
			ClientId = _TextClientId.Text.Trim(),
			Authentication = _Authentication,
			UseBroker = _CheckUseBroker.Checked,
			TokenCache = _CheckTokenCache.Checked
		};
		if(_Authentication == SharepointAuthentication.CERTIFICATE) { b.CertificateFile = _TextCertificateFile.Text.Trim(); }

		if(_Authentication == SharepointAuthentication.CLIENT_SECRET) { b.ClientSecret = (secrets ? _TextClientSecret.Text : ((_TextClientSecret.TextLength > 0) ? "***" : "")); }
		if(_Authentication == SharepointAuthentication.CERTIFICATE) { b.CertificatePassword = (secrets ? _TextCertificatePassword.Text : ((_TextCertificatePassword.TextLength > 0) ? "***" : "")); }
		return b.ConnectionString;
	}


	/// <summary>Loads the fields from the settings file.</summary>
	private void _LoadSettings()
	{
		try
		{
			if(!File.Exists(_SettingsFile)) { return; }

			SharepointConnectionStringBuilder b = new(File.ReadAllText(_SettingsFile));
			_TextSite.Text = b.Site;
			_TextTenant.Text = b.Tenant;
			_TextClientId.Text = b.ClientId;
			_ComboAuthentication.SelectedItem = b.Authentication;
			_TextCertificateFile.Text = b.CertificateFile;
			_CheckUseBroker.Checked = b.UseBroker;
			_CheckTokenCache.Checked = b.TokenCache;
			if(File.Exists(_SqlFile)) { _TextSql.Text = File.ReadAllText(_SqlFile); }
		}
		catch(Exception ex) { _Log("Settings not loaded: " + ex.Message); }
	}


	/// <summary>Saves the fields (without secrets) to the settings file.</summary>
	private void _SaveSettings()
	{
		try
		{
			SharepointConnectionStringBuilder b = new(_BuildConnectionString(false)) { ClientSecret = "", CertificatePassword = "" };
			Directory.CreateDirectory(Path.GetDirectoryName(_SettingsFile)!);
			File.WriteAllText(_SettingsFile, b.ConnectionString);
		}
		catch(Exception ex) { _Log("Settings not saved: " + ex.Message); }
	}


	/// <summary>Writes a line to the log.</summary>
	/// <param name="text">Text.</param>
	private void _Log(string text)
	{
		_ListLog.Items.Add(DateTime.Now.ToString("HH:mm:ss.fff") + "  " + text);
		_ListLog.TopIndex = Math.Max(0, (_ListLog.Items.Count - 1));
	}


	/// <summary>Writes an exception to the log.</summary>
	/// <param name="ex">Exception.</param>
	private void _Log(Exception ex)
	{
		_Log("ERROR " + ex.GetType().Name + ": " + ex.Message);
		if(ex is SharepointException s)
		{
			if(s.StatusCode is not null) { _Log("      Status: " + ((int) s.StatusCode) + ", code: " + (s.Code ?? "-") + ", request ID: " + (s.RequestId ?? "-") + ", transient: " + s.IsTransient); }
			if(s.Position is int pos) { _Log("      Position: " + pos); }
			if(s.InnerException is not null) { _Log("      Inner: " + s.InnerException.GetType().Name + ": " + s.InnerException.Message); }
		}
	}


	/// <summary>Enables and disables the controls.</summary>
	private void _UpdateControls()
	{
		bool open = (_Connection?.State == ConnectionState.Open);
		SharepointAuthentication a = _Authentication;

		foreach(Control i in new Control[] { _TextSite, _TextTenant, _TextClientId, _ComboAuthentication, _CheckUseBroker, _CheckTokenCache }) { i.Enabled = (!open) && (!_Busy); }
		_TextClientSecret.Enabled = ((!open) && (!_Busy) && (a == SharepointAuthentication.CLIENT_SECRET));
		_TextCertificateFile.Enabled = _ButtonCertificateFile.Enabled = _TextCertificatePassword.Enabled = ((!open) && (!_Busy) && (a == SharepointAuthentication.CERTIFICATE));
		_CheckUseBroker.Enabled = ((!open) && (!_Busy) && (a == SharepointAuthentication.INTERACTIVE));

		_ButtonConnect.Enabled = ((!open) && (!_Busy));
		_ButtonDisconnect.Enabled = (open && (!_Busy));
		_ButtonSignOut.Enabled = ((!_Busy) && (!open));
		_ButtonRefresh.Enabled = _ButtonAllColumns.Enabled = _CheckHidden.Enabled = (open && (!_Busy));
		_ButtonExecute.Enabled = (open && (!_Busy) && (_Command is null));
		_ButtonCancel.Enabled = (_Command is not null);

		_TextConnectionString.Text = _BuildConnectionString(false);
	}


	/// <summary>Loads the lists into the list view.</summary>
	/// <returns>Returns a task that completes when the lists are shown.</returns>
	private async Task _LoadListsAsync()
	{
		if(_Connection is null) { return; }

		int before = _Counter.Count;
		Stopwatch w = Stopwatch.StartNew();
		IReadOnlyList<SharepointList> lists = await _Connection.GetListsAsync(_CheckHidden.Checked);

		_ListLists.BeginUpdate();
		_ListLists.Items.Clear();
		foreach(SharepointList i in lists)
		{
			string type = (i.IsSystem ? "System" : (i.IsHidden ? "Hidden" : (i.IsDocumentLibrary ? "Library" : "List")));
			_ListLists.Items.Add(new ListViewItem([i.Name, type, i.Template, i.UrlName]) { Tag = i });
		}
		_ListLists.EndUpdate();

		_Log($"{lists.Count} lists in {w.ElapsedMilliseconds} ms, {_Counter.Count - before} request(s).");
	}


	/// <summary>Executes the statement (the selected text, or all text).</summary>
	/// <returns>Returns a task that completes when the result is shown.</returns>
	private async Task _ExecuteAsync()
	{
		if((_Connection is null) || (_Command is not null)) { return; }

		int offset = ((_TextSql.SelectionLength > 0) ? _TextSql.SelectionStart : 0);
		string sql = ((_TextSql.SelectionLength > 0) ? _TextSql.SelectedText : _TextSql.Text);
		if(string.IsNullOrWhiteSpace(sql)) { return; }

		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(_SqlFile)!);
			File.WriteAllText(_SqlFile, _TextSql.Text);
		}
		catch(Exception) {}

		SharepointCommand cmd = new(sql, _Connection);
		_Command = cmd;
		_UpdateControls();
		try
		{
			bool schema = _CheckSchema.Checked;
			int before = _Counter.Count;
			Stopwatch w = Stopwatch.StartNew();
			await using SharepointDataReader r = await cmd.ExecuteReaderAsync(schema ? CommandBehavior.SchemaOnly : CommandBehavior.Default);
			long first = w.ElapsedMilliseconds;

			if((r.FieldCount == 0) && (r.RecordsAffected < 0))
			{
				_LabelResult.Text = $"\"{r.List.Name}\" changed";
				_Log($"Definition of \"{r.List.Name}\" changed in {w.ElapsedMilliseconds} ms, {_Counter.Count - before} request(s).");
				await _LoadListsAsync();
				return;
			}
			if((r.FieldCount == 0) && (r.RecordsAffected >= 0))
			{
				string ids = ((cmd.InsertedIds.Count == 0) ? string.Empty : (", new ID(s): " + string.Join(", ", cmd.InsertedIds)));
				_LabelResult.Text = $"{r.RecordsAffected} item(s) changed in \"{r.List.Name}\"";
				_Log($"{r.RecordsAffected} item(s) changed in \"{r.List.Name}\" in {w.ElapsedMilliseconds} ms, {_Counter.Count - before} request(s){ids}.");
				return;
			}

			DataTable t;
			if(schema) { t = r.GetSchemaTable(); }
			else
			{
				t = new DataTable();
				for(int i = 0; i < r.FieldCount; i++)
				{
					string name = r.GetName(i);
					for(int n = 2; t.Columns.Contains(name); n++) { name = r.GetName(i) + " #" + n; }
					t.Columns.Add(name, r.GetFieldType(i));
				}

				object[] values = new object[r.FieldCount];
				t.BeginLoadData();
				while(await r.ReadAsync())
				{
					r.GetValues(values);
					t.Rows.Add(values);
				}
				t.EndLoadData();
			}

			_Bind(_GridResult, t);
			string what = (schema ? $"Schema of {t.Rows.Count} column(s)" : $"{t.Rows.Count} row(s)");
			_LabelResult.Text = $"{what} from \"{r.List.Name}\"";
			_Log($"{what} from \"{r.List.Name}\" in {w.ElapsedMilliseconds} ms (first row after {first} ms), {_Counter.Count - before} request(s).");
			if(!schema) { _Log("    Columns: " + string.Join(", ", Enumerable.Range(0, r.FieldCount).Select(m => r.GetName(m) + " (" + r.GetDataTypeName(m) + ")"))); }
		}
		catch(OperationCanceledException) { _Log("Cancelled."); }
		catch(Exception ex)
		{
			_Log(ex);
			if((ex is SharepointException s) && (s.Position is int pos))
			{
				_TextSql.Focus();
				_TextSql.Select(Math.Min(_TextSql.TextLength, (offset + pos)), 0);
			}
		}
		finally
		{
			_Command = null;
			_UpdateControls();
		}
	}


	/// <summary>Shows the device code message.</summary>
	/// <param name="message">Message.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a completed task.</returns>
	private Task _ShowDeviceCodeAsync(string message, CancellationToken cancellationToken)
	{
		BeginInvoke(() =>
		{
			_Log("DEVICE CODE: " + message);
			MessageBox.Show(this, message, "Device code", MessageBoxButtons.OK, MessageBoxIcon.Information);
		});
		return Task.CompletedTask;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the connection fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Settings_Changed(object? sender, EventArgs e)
	{
		_UpdateControls();
	}


	/// <summary>Handles the Click event of the certificate file button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCertificateFile_Click(object? sender, EventArgs e)
	{
		using OpenFileDialog d = new() { Filter = "PFX files (*.pfx;*.p12)|*.pfx;*.p12|All files (*.*)|*.*" };
		if(d.ShowDialog(this) == DialogResult.OK) { _TextCertificateFile.Text = d.FileName; }
	}


	/// <summary>Handles the Click event of the connect button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonConnect_Click(object? sender, EventArgs e)
	{
		_Busy = true;
		_UpdateControls();
		SharepointConnection? c = null;
		try
		{
			string cs = _BuildConnectionString(true);
			new SharepointConnectionStringBuilder(cs).Validate();
			_SaveSettings();

			c = new SharepointConnection(cs) { MessageHandler = _Counter };
			c.StateChange += (_, a) => BeginInvoke(() => _Log("State: " + a.OriginalState + " → " + a.CurrentState));
			c.InfoMessage += (_, a) => BeginInvoke(() => _Log("INFO " + a.Message));

			_Log("Connecting to " + _TextSite.Text.Trim() + " …");
			int before = _Counter.Count;
			Stopwatch w = Stopwatch.StartNew();
			await c.OpenAsync();

			_Log($"Connected to \"{c.CurrentSite!.DisplayName}\" ({c.CurrentSite.Id}) in {w.ElapsedMilliseconds} ms, {_Counter.Count - before} request(s), {c.ServerVersion}.");
			if(SharepointTokenProvider.Get(cs).CacheError is string err) { _Log("Token cache not persistent: " + err); }

			_Connection = c;
			c = null;
			_Busy = false;
			_UpdateControls();
			await _LoadListsAsync();
		}
		catch(Exception ex) { _Log(ex); }
		finally
		{
			c?.Dispose();
			_Busy = false;
			_UpdateControls();
		}
	}


	/// <summary>Handles the Click event of the disconnect button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonDisconnect_Click(object? sender, EventArgs e)
	{
		_ColumnsVersion++;
		_Connection?.Dispose();
		_Connection = null;
		_ListLists.Items.Clear();
		_GridColumns.DataSource = null;
		_GridResult.DataSource = null;
		_LabelColumns.Text = "Columns";
		_LabelResult.Text = string.Empty;
		_UpdateControls();
	}


	/// <summary>Handles the Click event of the sign-out button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonSignOut_Click(object? sender, EventArgs e)
	{
		try
		{
			await new SharepointConnection(_BuildConnectionString(true)).SignOutAsync();
			_Log("Signed out.");
		}
		catch(Exception ex) { _Log(ex); }
	}


	/// <summary>Handles the Click event of the refresh button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonRefresh_Click(object? sender, EventArgs e)
	{
		try
		{
			_Connection?.ClearCache();
			await _LoadListsAsync();
		}
		catch(Exception ex) { _Log(ex); }
	}


	/// <summary>Handles the CheckedChanged event of the hidden lists check box.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _CheckHidden_CheckedChanged(object? sender, EventArgs e)
	{
		try { await _LoadListsAsync(); }
		catch(Exception ex) { _Log(ex); }
	}


	/// <summary>Handles the SelectedIndexChanged event of the list view.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ListLists_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if((_Connection is null) || (_ListLists.SelectedItems.Count == 0) || (_ListLists.SelectedItems[0].Tag is not SharepointList list)) { return; }

		int version = ++_ColumnsVersion;
		try
		{
			int before = _Counter.Count;
			Stopwatch w = Stopwatch.StartNew();
			DataTable t = await _Connection.GetSchemaAsync("Columns", [list.Id]);
			if(version != _ColumnsVersion) { return; }

			_Bind(_GridColumns, t);
			_LabelColumns.Text = $"Columns of \"{list.Name}\": {t.Rows.Count}";
			_Log($"{t.Rows.Count} columns of \"{list.Name}\" in {w.ElapsedMilliseconds} ms, {_Counter.Count - before} request(s).");
		}
		catch(Exception ex) { if(version == _ColumnsVersion) { _Log(ex); } }
	}


	/// <summary>Handles the Click event of the all columns button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonAllColumns_Click(object? sender, EventArgs e)
	{
		if(_Connection is null) { return; }

		int version = ++_ColumnsVersion;
		_Busy = true;
		_UpdateControls();
		try
		{
			_Connection.ClearCache();
			int before = _Counter.Count;
			Stopwatch w = Stopwatch.StartNew();
			DataTable t = await _Connection.GetSchemaAsync("Columns", []);
			if(version != _ColumnsVersion) { return; }

			int lists = t.Rows.Cast<DataRow>().Select(m => (string) m["TABLE_NAME"]).Distinct().Count();
			_Bind(_GridColumns, t);
			_LabelColumns.Text = $"All columns: {t.Rows.Count} of {lists} lists";
			_Log($"{t.Rows.Count} columns of {lists} lists in {w.ElapsedMilliseconds} ms, {_Counter.Count - before} request(s).");
		}
		catch(Exception ex) { _Log(ex); }
		finally
		{
			_Busy = false;
			_UpdateControls();
		}
	}


	/// <summary>Handles the DoubleClick event of the list view: selects all items of the list.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ListLists_DoubleClick(object? sender, EventArgs e)
	{
		if((_ListLists.SelectedItems.Count == 0) || (_ListLists.SelectedItems[0].Tag is not SharepointList list) || (_Command is not null)) { return; }

		_TextSql.Text = "SELECT * FROM \"" + list.Name.Replace("\"", "\"\"") + "\"";
		_Tabs.SelectedTab = _TabSql;
		await _ExecuteAsync();
	}


	/// <summary>Handles the Click event of the execute button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonExecute_Click(object? sender, EventArgs e)
	{
		await _ExecuteAsync();
	}


	/// <summary>Handles the Click event of the cancel button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCancel_Click(object? sender, EventArgs e)
	{
		_Command?.Cancel();
	}


	/// <summary>Handles the KeyDown event of the statement: F5 and Ctrl+Enter execute.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _TextSql_KeyDown(object? sender, KeyEventArgs e)
	{
		if((e.KeyCode == Keys.F5) || ((e.KeyCode == Keys.Enter) && e.Control))
		{
			e.SuppressKeyPress = true;
			await _ExecuteAsync();
		}
		else if((e.KeyCode == Keys.A) && e.Control)
		{
			e.SuppressKeyPress = true;
			_TextSql.SelectAll();
		}
	}


	/// <summary>Handles the FormClosed event of the window.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _MainWindow_FormClosed(object? sender, FormClosedEventArgs e)
	{
		_Connection?.Dispose();
	}
}
