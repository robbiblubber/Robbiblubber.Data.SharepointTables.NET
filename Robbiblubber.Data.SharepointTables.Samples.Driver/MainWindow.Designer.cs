namespace Robbiblubber.Data.SharepointTables.Samples.Driver;



partial class MainWindow
{
	/// <summary>Required designer variable.</summary>
	private System.ComponentModel.IContainer components = null;


	/// <summary>Clean up any resources being used.</summary>
	/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
	protected override void Dispose(bool disposing)
	{
		if(disposing && (components != null)) { components.Dispose(); }
		base.Dispose(disposing);
	}


	#region Windows Form Designer generated code

	/// <summary>Required method for Designer support - do not modify the contents of this method with the code editor.</summary>
	private void InitializeComponent()
	{
		_GroupConnection = new GroupBox();
		_LabelSite = new Label();
		_TextSite = new TextBox();
		_LabelTenant = new Label();
		_TextTenant = new TextBox();
		_LabelClientId = new Label();
		_TextClientId = new TextBox();
		_LabelAuthentication = new Label();
		_ComboAuthentication = new ComboBox();
		_LabelClientSecret = new Label();
		_TextClientSecret = new TextBox();
		_LabelCertificateFile = new Label();
		_TextCertificateFile = new TextBox();
		_ButtonCertificateFile = new Button();
		_LabelCertificatePassword = new Label();
		_TextCertificatePassword = new TextBox();
		_CheckUseBroker = new CheckBox();
		_CheckTokenCache = new CheckBox();
		_ButtonConnect = new Button();
		_ButtonDisconnect = new Button();
		_ButtonSignOut = new Button();
		_TextConnectionString = new TextBox();
		_Split = new SplitContainer();
		_ListLists = new ListView();
		_ColumnName = new ColumnHeader();
		_ColumnType = new ColumnHeader();
		_ColumnTemplate = new ColumnHeader();
		_ColumnUrlName = new ColumnHeader();
		_PanelLists = new Panel();
		_CheckHidden = new CheckBox();
		_ButtonRefresh = new Button();
		_GridColumns = new DataGridView();
		_PanelColumns = new Panel();
		_LabelColumns = new Label();
		_ButtonAllColumns = new Button();
		_ListLog = new ListBox();
		_CheckLogRequests = new CheckBox();
		_Tabs = new TabControl();
		_TabColumns = new TabPage();
		_TabSql = new TabPage();
		_GridResult = new DataGridView();
		_PanelSql = new Panel();
		_TextSql = new TextBox();
		_ButtonExecute = new Button();
		_ButtonCancel = new Button();
		_CheckSchema = new CheckBox();
		_LabelResult = new Label();
		_GroupConnection.SuspendLayout();
		_Tabs.SuspendLayout();
		_TabColumns.SuspendLayout();
		_TabSql.SuspendLayout();
		((System.ComponentModel.ISupportInitialize) _GridResult).BeginInit();
		_PanelSql.SuspendLayout();
		((System.ComponentModel.ISupportInitialize) _Split).BeginInit();
		_Split.Panel1.SuspendLayout();
		_Split.Panel2.SuspendLayout();
		_Split.SuspendLayout();
		_PanelLists.SuspendLayout();
		((System.ComponentModel.ISupportInitialize) _GridColumns).BeginInit();
		_PanelColumns.SuspendLayout();
		SuspendLayout();
		//
		// _GroupConnection
		//
		_GroupConnection.Controls.Add(_LabelSite);
		_GroupConnection.Controls.Add(_TextSite);
		_GroupConnection.Controls.Add(_LabelTenant);
		_GroupConnection.Controls.Add(_TextTenant);
		_GroupConnection.Controls.Add(_LabelClientId);
		_GroupConnection.Controls.Add(_TextClientId);
		_GroupConnection.Controls.Add(_LabelAuthentication);
		_GroupConnection.Controls.Add(_ComboAuthentication);
		_GroupConnection.Controls.Add(_LabelClientSecret);
		_GroupConnection.Controls.Add(_TextClientSecret);
		_GroupConnection.Controls.Add(_LabelCertificateFile);
		_GroupConnection.Controls.Add(_TextCertificateFile);
		_GroupConnection.Controls.Add(_ButtonCertificateFile);
		_GroupConnection.Controls.Add(_LabelCertificatePassword);
		_GroupConnection.Controls.Add(_TextCertificatePassword);
		_GroupConnection.Controls.Add(_CheckUseBroker);
		_GroupConnection.Controls.Add(_CheckTokenCache);
		_GroupConnection.Controls.Add(_ButtonConnect);
		_GroupConnection.Controls.Add(_ButtonDisconnect);
		_GroupConnection.Controls.Add(_ButtonSignOut);
		_GroupConnection.Controls.Add(_CheckLogRequests);
		_GroupConnection.Dock = DockStyle.Top;
		_GroupConnection.Location = new Point(0, 0);
		_GroupConnection.Name = "_GroupConnection";
		_GroupConnection.Size = new Size(1084, 178);
		_GroupConnection.TabIndex = 0;
		_GroupConnection.TabStop = false;
		_GroupConnection.Text = "Connection";
		//
		// _LabelSite
		//
		_LabelSite.AutoSize = true;
		_LabelSite.Location = new Point(12, 27);
		_LabelSite.Name = "_LabelSite";
		_LabelSite.Size = new Size(29, 15);
		_LabelSite.TabIndex = 0;
		_LabelSite.Text = "Site:";
		//
		// _TextSite
		//
		_TextSite.Location = new Point(120, 24);
		_TextSite.Name = "_TextSite";
		_TextSite.PlaceholderText = "https://contoso.sharepoint.com/sites/name";
		_TextSite.Size = new Size(400, 23);
		_TextSite.TabIndex = 1;
		_TextSite.TextChanged += _Settings_Changed;
		//
		// _LabelTenant
		//
		_LabelTenant.AutoSize = true;
		_LabelTenant.Location = new Point(12, 56);
		_LabelTenant.Name = "_LabelTenant";
		_LabelTenant.Size = new Size(45, 15);
		_LabelTenant.TabIndex = 2;
		_LabelTenant.Text = "Tenant:";
		//
		// _TextTenant
		//
		_TextTenant.Location = new Point(120, 53);
		_TextTenant.Name = "_TextTenant";
		_TextTenant.PlaceholderText = "(derived from the site)";
		_TextTenant.Size = new Size(400, 23);
		_TextTenant.TabIndex = 3;
		_TextTenant.TextChanged += _Settings_Changed;
		//
		// _LabelClientId
		//
		_LabelClientId.AutoSize = true;
		_LabelClientId.Location = new Point(12, 85);
		_LabelClientId.Name = "_LabelClientId";
		_LabelClientId.Size = new Size(55, 15);
		_LabelClientId.TabIndex = 4;
		_LabelClientId.Text = "Client ID:";
		//
		// _TextClientId
		//
		_TextClientId.Location = new Point(120, 82);
		_TextClientId.Name = "_TextClientId";
		_TextClientId.PlaceholderText = "Application (client) ID";
		_TextClientId.Size = new Size(400, 23);
		_TextClientId.TabIndex = 5;
		_TextClientId.TextChanged += _Settings_Changed;
		//
		// _LabelAuthentication
		//
		_LabelAuthentication.AutoSize = true;
		_LabelAuthentication.Location = new Point(12, 114);
		_LabelAuthentication.Name = "_LabelAuthentication";
		_LabelAuthentication.Size = new Size(89, 15);
		_LabelAuthentication.TabIndex = 6;
		_LabelAuthentication.Text = "Authentication:";
		//
		// _ComboAuthentication
		//
		_ComboAuthentication.DropDownStyle = ComboBoxStyle.DropDownList;
		_ComboAuthentication.Location = new Point(120, 111);
		_ComboAuthentication.Name = "_ComboAuthentication";
		_ComboAuthentication.Size = new Size(200, 23);
		_ComboAuthentication.TabIndex = 7;
		_ComboAuthentication.SelectedIndexChanged += _Settings_Changed;
		//
		// _LabelClientSecret
		//
		_LabelClientSecret.AutoSize = true;
		_LabelClientSecret.Location = new Point(550, 27);
		_LabelClientSecret.Name = "_LabelClientSecret";
		_LabelClientSecret.Size = new Size(76, 15);
		_LabelClientSecret.TabIndex = 8;
		_LabelClientSecret.Text = "Client secret:";
		//
		// _TextClientSecret
		//
		_TextClientSecret.Location = new Point(680, 24);
		_TextClientSecret.Name = "_TextClientSecret";
		_TextClientSecret.Size = new Size(380, 23);
		_TextClientSecret.TabIndex = 9;
		_TextClientSecret.UseSystemPasswordChar = true;
		_TextClientSecret.TextChanged += _Settings_Changed;
		//
		// _LabelCertificateFile
		//
		_LabelCertificateFile.AutoSize = true;
		_LabelCertificateFile.Location = new Point(550, 56);
		_LabelCertificateFile.Name = "_LabelCertificateFile";
		_LabelCertificateFile.Size = new Size(87, 15);
		_LabelCertificateFile.TabIndex = 10;
		_LabelCertificateFile.Text = "Certificate file:";
		//
		// _TextCertificateFile
		//
		_TextCertificateFile.Location = new Point(680, 53);
		_TextCertificateFile.Name = "_TextCertificateFile";
		_TextCertificateFile.Size = new Size(345, 23);
		_TextCertificateFile.TabIndex = 11;
		_TextCertificateFile.TextChanged += _Settings_Changed;
		//
		// _ButtonCertificateFile
		//
		_ButtonCertificateFile.Location = new Point(1030, 52);
		_ButtonCertificateFile.Name = "_ButtonCertificateFile";
		_ButtonCertificateFile.Size = new Size(30, 25);
		_ButtonCertificateFile.TabIndex = 12;
		_ButtonCertificateFile.Text = "…";
		_ButtonCertificateFile.UseVisualStyleBackColor = true;
		_ButtonCertificateFile.Click += _ButtonCertificateFile_Click;
		//
		// _LabelCertificatePassword
		//
		_LabelCertificatePassword.AutoSize = true;
		_LabelCertificatePassword.Location = new Point(550, 85);
		_LabelCertificatePassword.Name = "_LabelCertificatePassword";
		_LabelCertificatePassword.Size = new Size(120, 15);
		_LabelCertificatePassword.TabIndex = 13;
		_LabelCertificatePassword.Text = "Certificate password:";
		//
		// _TextCertificatePassword
		//
		_TextCertificatePassword.Location = new Point(680, 82);
		_TextCertificatePassword.Name = "_TextCertificatePassword";
		_TextCertificatePassword.Size = new Size(380, 23);
		_TextCertificatePassword.TabIndex = 14;
		_TextCertificatePassword.UseSystemPasswordChar = true;
		_TextCertificatePassword.TextChanged += _Settings_Changed;
		//
		// _CheckUseBroker
		//
		_CheckUseBroker.AutoSize = true;
		_CheckUseBroker.Location = new Point(340, 113);
		_CheckUseBroker.Name = "_CheckUseBroker";
		_CheckUseBroker.Size = new Size(83, 19);
		_CheckUseBroker.TabIndex = 15;
		_CheckUseBroker.Text = "Use broker";
		_CheckUseBroker.UseVisualStyleBackColor = true;
		_CheckUseBroker.CheckedChanged += _Settings_Changed;
		//
		// _CheckTokenCache
		//
		_CheckTokenCache.AutoSize = true;
		_CheckTokenCache.Checked = true;
		_CheckTokenCache.CheckState = CheckState.Checked;
		_CheckTokenCache.Location = new Point(430, 113);
		_CheckTokenCache.Name = "_CheckTokenCache";
		_CheckTokenCache.Size = new Size(92, 19);
		_CheckTokenCache.TabIndex = 16;
		_CheckTokenCache.Text = "Token cache";
		_CheckTokenCache.UseVisualStyleBackColor = true;
		_CheckTokenCache.CheckedChanged += _Settings_Changed;
		//
		// _ButtonConnect
		//
		_ButtonConnect.Location = new Point(120, 142);
		_ButtonConnect.Name = "_ButtonConnect";
		_ButtonConnect.Size = new Size(100, 27);
		_ButtonConnect.TabIndex = 17;
		_ButtonConnect.Text = "Connect";
		_ButtonConnect.UseVisualStyleBackColor = true;
		_ButtonConnect.Click += _ButtonConnect_Click;
		//
		// _ButtonDisconnect
		//
		_ButtonDisconnect.Location = new Point(226, 142);
		_ButtonDisconnect.Name = "_ButtonDisconnect";
		_ButtonDisconnect.Size = new Size(100, 27);
		_ButtonDisconnect.TabIndex = 18;
		_ButtonDisconnect.Text = "Disconnect";
		_ButtonDisconnect.UseVisualStyleBackColor = true;
		_ButtonDisconnect.Click += _ButtonDisconnect_Click;
		//
		// _ButtonSignOut
		//
		_ButtonSignOut.Location = new Point(332, 142);
		_ButtonSignOut.Name = "_ButtonSignOut";
		_ButtonSignOut.Size = new Size(100, 27);
		_ButtonSignOut.TabIndex = 19;
		_ButtonSignOut.Text = "Sign out";
		_ButtonSignOut.UseVisualStyleBackColor = true;
		_ButtonSignOut.Click += _ButtonSignOut_Click;
		//
		// _CheckLogRequests
		//
		_CheckLogRequests.AutoSize = true;
		_CheckLogRequests.Location = new Point(450, 146);
		_CheckLogRequests.Name = "_CheckLogRequests";
		_CheckLogRequests.Size = new Size(95, 19);
		_CheckLogRequests.TabIndex = 20;
		_CheckLogRequests.Text = "Log requests";
		_CheckLogRequests.UseVisualStyleBackColor = true;
		//
		// _TextConnectionString
		//
		_TextConnectionString.Dock = DockStyle.Top;
		_TextConnectionString.Location = new Point(0, 178);
		_TextConnectionString.Name = "_TextConnectionString";
		_TextConnectionString.ReadOnly = true;
		_TextConnectionString.Size = new Size(1084, 23);
		_TextConnectionString.TabIndex = 1;
		//
		// _Split
		//
		_Split.Dock = DockStyle.Fill;
		_Split.Location = new Point(0, 201);
		_Split.Name = "_Split";
		//
		// _Split.Panel1
		//
		_Split.Panel1.Controls.Add(_ListLists);
		_Split.Panel1.Controls.Add(_PanelLists);
		//
		// _Split.Panel2
		//
		_Split.Panel2.Controls.Add(_Tabs);
		_Split.Size = new Size(1084, 330);
		_Split.SplitterDistance = 420;
		_Split.TabIndex = 2;
		//
		// _ListLists
		//
		_ListLists.Columns.AddRange(new ColumnHeader[] { _ColumnName, _ColumnType, _ColumnTemplate, _ColumnUrlName });
		_ListLists.Dock = DockStyle.Fill;
		_ListLists.FullRowSelect = true;
		_ListLists.HideSelection = false;
		_ListLists.Location = new Point(0, 32);
		_ListLists.MultiSelect = false;
		_ListLists.Name = "_ListLists";
		_ListLists.Size = new Size(420, 298);
		_ListLists.TabIndex = 1;
		_ListLists.UseCompatibleStateImageBehavior = false;
		_ListLists.View = View.Details;
		_ListLists.SelectedIndexChanged += _ListLists_SelectedIndexChanged;
		_ListLists.DoubleClick += _ListLists_DoubleClick;
		//
		// _ColumnName
		//
		_ColumnName.Text = "Name";
		_ColumnName.Width = 150;
		//
		// _ColumnType
		//
		_ColumnType.Text = "Type";
		_ColumnType.Width = 90;
		//
		// _ColumnTemplate
		//
		_ColumnTemplate.Text = "Template";
		_ColumnTemplate.Width = 90;
		//
		// _ColumnUrlName
		//
		_ColumnUrlName.Text = "URL name";
		_ColumnUrlName.Width = 120;
		//
		// _PanelLists
		//
		_PanelLists.Controls.Add(_CheckHidden);
		_PanelLists.Controls.Add(_ButtonRefresh);
		_PanelLists.Dock = DockStyle.Top;
		_PanelLists.Location = new Point(0, 0);
		_PanelLists.Name = "_PanelLists";
		_PanelLists.Size = new Size(420, 32);
		_PanelLists.TabIndex = 0;
		//
		// _CheckHidden
		//
		_CheckHidden.AutoSize = true;
		_CheckHidden.Location = new Point(6, 7);
		_CheckHidden.Name = "_CheckHidden";
		_CheckHidden.Size = new Size(165, 19);
		_CheckHidden.TabIndex = 0;
		_CheckHidden.Text = "Show hidden/system lists";
		_CheckHidden.UseVisualStyleBackColor = true;
		_CheckHidden.CheckedChanged += _CheckHidden_CheckedChanged;
		//
		// _ButtonRefresh
		//
		_ButtonRefresh.Location = new Point(200, 3);
		_ButtonRefresh.Name = "_ButtonRefresh";
		_ButtonRefresh.Size = new Size(100, 26);
		_ButtonRefresh.TabIndex = 1;
		_ButtonRefresh.Text = "Refresh";
		_ButtonRefresh.UseVisualStyleBackColor = true;
		_ButtonRefresh.Click += _ButtonRefresh_Click;
		//
		// _Tabs
		//
		_Tabs.Controls.Add(_TabColumns);
		_Tabs.Controls.Add(_TabSql);
		_Tabs.Dock = DockStyle.Fill;
		_Tabs.Location = new Point(0, 0);
		_Tabs.Name = "_Tabs";
		_Tabs.SelectedIndex = 0;
		_Tabs.Size = new Size(660, 330);
		_Tabs.TabIndex = 0;
		//
		// _TabColumns
		//
		_TabColumns.Controls.Add(_GridColumns);
		_TabColumns.Controls.Add(_PanelColumns);
		_TabColumns.Location = new Point(4, 24);
		_TabColumns.Name = "_TabColumns";
		_TabColumns.Size = new Size(652, 302);
		_TabColumns.TabIndex = 0;
		_TabColumns.Text = "Columns";
		_TabColumns.UseVisualStyleBackColor = true;
		//
		// _TabSql
		//
		_TabSql.Controls.Add(_GridResult);
		_TabSql.Controls.Add(_PanelSql);
		_TabSql.Location = new Point(4, 24);
		_TabSql.Name = "_TabSql";
		_TabSql.Size = new Size(652, 302);
		_TabSql.TabIndex = 1;
		_TabSql.Text = "SQL";
		_TabSql.UseVisualStyleBackColor = true;
		//
		// _PanelSql
		//
		_PanelSql.Controls.Add(_TextSql);
		_PanelSql.Controls.Add(_ButtonExecute);
		_PanelSql.Controls.Add(_ButtonCancel);
		_PanelSql.Controls.Add(_CheckSchema);
		_PanelSql.Controls.Add(_LabelResult);
		_PanelSql.Dock = DockStyle.Top;
		_PanelSql.Location = new Point(0, 0);
		_PanelSql.Name = "_PanelSql";
		_PanelSql.Size = new Size(652, 130);
		_PanelSql.TabIndex = 0;
		//
		// _TextSql
		//
		_TextSql.AcceptsReturn = true;
		_TextSql.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		_TextSql.Font = new Font("Consolas", 9.75F);
		_TextSql.Location = new Point(6, 6);
		_TextSql.Multiline = true;
		_TextSql.Name = "_TextSql";
		_TextSql.PlaceholderText = "SELECT * FROM Tasks WHERE Status = 'Open' ORDER BY Due DESC  (F5 or Ctrl+Enter executes)";
		_TextSql.ScrollBars = ScrollBars.Vertical;
		_TextSql.Size = new Size(640, 84);
		_TextSql.TabIndex = 0;
		_TextSql.KeyDown += _TextSql_KeyDown;
		//
		// _ButtonExecute
		//
		_ButtonExecute.Location = new Point(6, 97);
		_ButtonExecute.Name = "_ButtonExecute";
		_ButtonExecute.Size = new Size(100, 27);
		_ButtonExecute.TabIndex = 1;
		_ButtonExecute.Text = "Execute";
		_ButtonExecute.UseVisualStyleBackColor = true;
		_ButtonExecute.Click += _ButtonExecute_Click;
		//
		// _ButtonCancel
		//
		_ButtonCancel.Location = new Point(112, 97);
		_ButtonCancel.Name = "_ButtonCancel";
		_ButtonCancel.Size = new Size(100, 27);
		_ButtonCancel.TabIndex = 2;
		_ButtonCancel.Text = "Cancel";
		_ButtonCancel.UseVisualStyleBackColor = true;
		_ButtonCancel.Click += _ButtonCancel_Click;
		//
		// _CheckSchema
		//
		_CheckSchema.AutoSize = true;
		_CheckSchema.Location = new Point(226, 101);
		_CheckSchema.Name = "_CheckSchema";
		_CheckSchema.Size = new Size(140, 19);
		_CheckSchema.TabIndex = 3;
		_CheckSchema.Text = "Show column schema";
		_CheckSchema.UseVisualStyleBackColor = true;
		//
		// _LabelResult
		//
		_LabelResult.AutoSize = true;
		_LabelResult.Location = new Point(380, 102);
		_LabelResult.Name = "_LabelResult";
		_LabelResult.Size = new Size(0, 15);
		_LabelResult.TabIndex = 4;
		//
		// _GridResult
		//
		_GridResult.AllowUserToAddRows = false;
		_GridResult.AllowUserToDeleteRows = false;
		_GridResult.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
		_GridResult.Dock = DockStyle.Fill;
		_GridResult.Location = new Point(0, 130);
		_GridResult.Name = "_GridResult";
		_GridResult.ReadOnly = true;
		_GridResult.RowHeadersVisible = false;
		_GridResult.Size = new Size(652, 172);
		_GridResult.TabIndex = 1;
		//
		// _GridColumns
		//
		_GridColumns.AllowUserToAddRows = false;
		_GridColumns.AllowUserToDeleteRows = false;
		_GridColumns.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
		_GridColumns.Dock = DockStyle.Fill;
		_GridColumns.Location = new Point(0, 32);
		_GridColumns.Name = "_GridColumns";
		_GridColumns.ReadOnly = true;
		_GridColumns.RowHeadersVisible = false;
		_GridColumns.Size = new Size(652, 270);
		_GridColumns.TabIndex = 1;
		//
		// _PanelColumns
		//
		_PanelColumns.Controls.Add(_LabelColumns);
		_PanelColumns.Controls.Add(_ButtonAllColumns);
		_PanelColumns.Dock = DockStyle.Top;
		_PanelColumns.Location = new Point(0, 0);
		_PanelColumns.Name = "_PanelColumns";
		_PanelColumns.Size = new Size(652, 32);
		_PanelColumns.TabIndex = 0;
		//
		// _LabelColumns
		//
		_LabelColumns.AutoSize = true;
		_LabelColumns.Location = new Point(6, 8);
		_LabelColumns.Name = "_LabelColumns";
		_LabelColumns.Size = new Size(55, 15);
		_LabelColumns.TabIndex = 0;
		_LabelColumns.Text = "Columns";
		//
		// _ButtonAllColumns
		//
		_ButtonAllColumns.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		_ButtonAllColumns.Location = new Point(492, 3);
		_ButtonAllColumns.Name = "_ButtonAllColumns";
		_ButtonAllColumns.Size = new Size(154, 26);
		_ButtonAllColumns.TabIndex = 1;
		_ButtonAllColumns.Text = "All columns (batch)";
		_ButtonAllColumns.UseVisualStyleBackColor = true;
		_ButtonAllColumns.Click += _ButtonAllColumns_Click;
		//
		// _ListLog
		//
		_ListLog.Dock = DockStyle.Bottom;
		_ListLog.HorizontalScrollbar = true;
		_ListLog.IntegralHeight = false;
		_ListLog.Location = new Point(0, 531);
		_ListLog.Name = "_ListLog";
		_ListLog.Size = new Size(1084, 150);
		_ListLog.TabIndex = 3;
		//
		// MainWindow
		//
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(1084, 681);
		Controls.Add(_Split);
		Controls.Add(_TextConnectionString);
		Controls.Add(_GroupConnection);
		Controls.Add(_ListLog);
		MinimumSize = new Size(900, 500);
		Name = "MainWindow";
		StartPosition = FormStartPosition.CenterScreen;
		Text = "SharePoint Tables Driver Sample";
		FormClosed += _MainWindow_FormClosed;
		_GroupConnection.ResumeLayout(false);
		_GroupConnection.PerformLayout();
		_Split.Panel1.ResumeLayout(false);
		_Split.Panel2.ResumeLayout(false);
		((System.ComponentModel.ISupportInitialize) _Split).EndInit();
		_Split.ResumeLayout(false);
		_PanelLists.ResumeLayout(false);
		_PanelLists.PerformLayout();
		((System.ComponentModel.ISupportInitialize) _GridColumns).EndInit();
		_PanelColumns.ResumeLayout(false);
		_PanelColumns.PerformLayout();
		_Tabs.ResumeLayout(false);
		_TabColumns.ResumeLayout(false);
		_TabSql.ResumeLayout(false);
		((System.ComponentModel.ISupportInitialize) _GridResult).EndInit();
		_PanelSql.ResumeLayout(false);
		_PanelSql.PerformLayout();
		ResumeLayout(false);
		PerformLayout();
	}

	#endregion

	private GroupBox _GroupConnection;
	private Label _LabelSite;
	private TextBox _TextSite;
	private Label _LabelTenant;
	private TextBox _TextTenant;
	private Label _LabelClientId;
	private TextBox _TextClientId;
	private Label _LabelAuthentication;
	private ComboBox _ComboAuthentication;
	private Label _LabelClientSecret;
	private TextBox _TextClientSecret;
	private Label _LabelCertificateFile;
	private TextBox _TextCertificateFile;
	private Button _ButtonCertificateFile;
	private Label _LabelCertificatePassword;
	private TextBox _TextCertificatePassword;
	private CheckBox _CheckUseBroker;
	private CheckBox _CheckTokenCache;
	private Button _ButtonConnect;
	private Button _ButtonDisconnect;
	private Button _ButtonSignOut;
	private TextBox _TextConnectionString;
	private SplitContainer _Split;
	private ListView _ListLists;
	private ColumnHeader _ColumnName;
	private ColumnHeader _ColumnType;
	private ColumnHeader _ColumnTemplate;
	private ColumnHeader _ColumnUrlName;
	private Panel _PanelLists;
	private CheckBox _CheckHidden;
	private Button _ButtonRefresh;
	private DataGridView _GridColumns;
	private Panel _PanelColumns;
	private Label _LabelColumns;
	private Button _ButtonAllColumns;
	private ListBox _ListLog;
	private CheckBox _CheckLogRequests;
	private TabControl _Tabs;
	private TabPage _TabColumns;
	private TabPage _TabSql;
	private DataGridView _GridResult;
	private Panel _PanelSql;
	private TextBox _TextSql;
	private Button _ButtonExecute;
	private Button _ButtonCancel;
	private CheckBox _CheckSchema;
	private Label _LabelResult;
}
