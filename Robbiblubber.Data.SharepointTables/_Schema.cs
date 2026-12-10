namespace Robbiblubber.Data.SharepointTables;

using System.Data;



/// <summary>This class creates the tables returned by <see cref="SharepointConnection.GetSchema()"/>.</summary>
internal static class _Schema
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the collection of collections.</summary>
	internal const string META_DATA_COLLECTIONS = "MetaDataCollections";

	/// <summary>Name of the collection of lists.</summary>
	internal const string LISTS = "Lists";

	/// <summary>Synonym for <see cref="LISTS"/>.</summary>
	internal const string TABLES = "Tables";

	/// <summary>Name of the collection of columns.</summary>
	internal const string COLUMNS = "Columns";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the table of collections.</summary>
	/// <returns>Returns the table.</returns>
	internal static DataTable CreateCollections()
	{
		DataTable rval = new(META_DATA_COLLECTIONS);
		rval.Columns.Add("CollectionName", typeof(string));
		rval.Columns.Add("NumberOfRestrictions", typeof(int));
		rval.Columns.Add("NumberOfIdentifierParts", typeof(int));

		rval.Rows.Add(META_DATA_COLLECTIONS, 0, 0);
		rval.Rows.Add(LISTS, 1, 1);
		rval.Rows.Add(TABLES, 1, 1);
		rval.Rows.Add(COLUMNS, 2, 2);
		return rval;
	}


	/// <summary>Creates the table of lists.</summary>
	/// <param name="site">Site name.</param>
	/// <param name="lists">Lists.</param>
	/// <returns>Returns the table.</returns>
	internal static DataTable CreateLists(string site, IEnumerable<SharepointList> lists)
	{
		DataTable rval = new(LISTS);
		rval.Columns.Add("TABLE_CATALOG", typeof(string));
		rval.Columns.Add("TABLE_SCHEMA", typeof(string));
		rval.Columns.Add("TABLE_NAME", typeof(string));
		rval.Columns.Add("TABLE_TYPE", typeof(string));
		rval.Columns.Add("LIST_ID", typeof(string));
		rval.Columns.Add("URL_NAME", typeof(string));
		rval.Columns.Add("TEMPLATE", typeof(string));
		rval.Columns.Add("DESCRIPTION", typeof(string));
		rval.Columns.Add("IS_HIDDEN", typeof(bool));
		rval.Columns.Add("IS_SYSTEM", typeof(bool));
		rval.Columns.Add("CREATED", typeof(DateTime));
		rval.Columns.Add("LAST_MODIFIED", typeof(DateTime));
		rval.Columns.Add("WEB_URL", typeof(string));

		foreach(SharepointList i in lists)
		{
			string type = (i.IsSystem ? "SYSTEM" : (i.IsDocumentLibrary ? "DOCUMENT_LIBRARY" : "LIST"));
			rval.Rows.Add(site, DBNull.Value, i.Name, type, i.Id, i.UrlName, i.Template, ((object?) i.Description ?? DBNull.Value), i.IsHidden, i.IsSystem,
						  ((object?) i.Created ?? DBNull.Value), ((object?) i.LastModified ?? DBNull.Value), ((object?) i.WebUrl ?? DBNull.Value));
		}
		return rval;
	}


	/// <summary>Creates the table of columns.</summary>
	/// <param name="site">Site name.</param>
	/// <param name="columns">Columns with their lists.</param>
	/// <returns>Returns the table.</returns>
	internal static DataTable CreateColumns(string site, IEnumerable<(SharepointList List, SharepointColumn Column)> columns)
	{
		DataTable rval = new(COLUMNS);
		rval.Columns.Add("TABLE_CATALOG", typeof(string));
		rval.Columns.Add("TABLE_SCHEMA", typeof(string));
		rval.Columns.Add("TABLE_NAME", typeof(string));
		rval.Columns.Add("COLUMN_NAME", typeof(string));
		rval.Columns.Add("DISPLAY_NAME", typeof(string));
		rval.Columns.Add("ORDINAL_POSITION", typeof(int));
		rval.Columns.Add("DATA_TYPE", typeof(string));
		rval.Columns.Add("CLR_TYPE", typeof(string));
		rval.Columns.Add("IS_NULLABLE", typeof(bool));
		rval.Columns.Add("IS_KEY", typeof(bool));
		rval.Columns.Add("IS_READ_ONLY", typeof(bool));
		rval.Columns.Add("IS_HIDDEN", typeof(bool));
		rval.Columns.Add("IS_SYSTEM", typeof(bool));
		rval.Columns.Add("IS_INDEXED", typeof(bool));
		rval.Columns.Add("IS_UNIQUE", typeof(bool));
		rval.Columns.Add("CHARACTER_MAXIMUM_LENGTH", typeof(int));
		rval.Columns.Add("COLUMN_DEFAULT", typeof(string));
		rval.Columns.Add("CHOICES", typeof(string));
		rval.Columns.Add("LOOKUP_LIST_ID", typeof(string));
		rval.Columns.Add("LOOKUP_COLUMN", typeof(string));
		rval.Columns.Add("DESCRIPTION", typeof(string));

		foreach((SharepointList l, SharepointColumn c) in columns)
		{
			rval.Rows.Add(site, DBNull.Value, l.Name, c.Name, c.DisplayName, (c.Ordinal + 1), c.DataTypeName, c.ClrType.FullName, (!c.IsRequired), c.IsKey,
						  c.IsReadOnly, c.IsHidden, c.IsSystem, c.IsIndexed, c.IsUnique, ((object?) c.MaxLength ?? DBNull.Value), ((object?) c.DefaultValue ?? DBNull.Value),
						  ((c.Choices.Count == 0) ? DBNull.Value : string.Join("; ", c.Choices)), ((object?) c.LookupListId ?? DBNull.Value),
						  ((object?) c.LookupColumnName ?? DBNull.Value), ((object?) c.Description ?? DBNull.Value));
		}
		return rval;
	}
}
