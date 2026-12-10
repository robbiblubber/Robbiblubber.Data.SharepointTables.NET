namespace Robbiblubber.Data.SharepointTables;



/// <summary>This class is the base class of parsed data definition statements (<c>CREATE TABLE</c>, <c>ALTER TABLE</c>,
///          <c>DROP TABLE</c>).</summary>
internal abstract class _SqlDdl: _SqlStatement
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="position">Position of the statement.</param>
	protected _SqlDdl(int position)
	{
		Position = position;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position of the statement.</summary>
	internal int Position
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _ColumnDefinition                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents the definition of a column.</summary>
	internal sealed class _ColumnDefinition
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="name">Internal name.</param>
		/// <param name="position">Position of the name.</param>
		public _ColumnDefinition(string name, int position)
		{
			Name = name;
			Position = position;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the internal name.</summary>
		internal string Name
		{
			get;
		}


		/// <summary>Gets the position of the name.</summary>
		internal int Position
		{
			get;
		}


		/// <summary>Gets or sets the column type.</summary>
		internal SharepointColumnType Type
		{
			get; set;
		} = SharepointColumnType.TEXT;


		/// <summary>Gets or sets the position of the type.</summary>
		internal int TypePosition
		{
			get; set;
		}


		/// <summary>Gets or sets if a date column has no time.</summary>
		internal bool DateOnly
		{
			get; set;
		}


		/// <summary>Gets or sets the maximum length of a text column, NULL for the default.</summary>
		internal int? MaxLength
		{
			get; set;
		}


		/// <summary>Gets the choices of a choice column.</summary>
		internal List<string> Choices
		{
			get;
		} = [];


		/// <summary>Gets or sets the list a lookup column refers to.</summary>
		internal string? LookupList
		{
			get; set;
		}


		/// <summary>Gets or sets the column a lookup column shows, NULL for <c>Title</c>.</summary>
		internal string? LookupColumn
		{
			get; set;
		}


		/// <summary>Gets or sets if the column is required: TRUE for <c>NOT NULL</c>, FALSE for <c>NULL</c>, NULL if not given.</summary>
		internal bool? Required
		{
			get; set;
		}


		/// <summary>Gets or sets if the values are unique (<c>UNIQUE</c>), NULL if not given.</summary>
		internal bool? Unique
		{
			get; set;
		}


		/// <summary>Gets or sets if the column is indexed (<c>INDEXED</c>), NULL if not given.</summary>
		internal bool? Indexed
		{
			get; set;
		}


		/// <summary>Gets or sets the default value (<c>DEFAULT</c>).</summary>
		internal _SqlExpression? Default
		{
			get; set;
		}


		/// <summary>Gets or sets the display name (<c>DISPLAY 'text'</c>), NULL for the internal name.</summary>
		internal string? DisplayName
		{
			get; set;
		}


		/// <summary>Gets or sets the description (<c>DESCRIPTION 'text'</c>).</summary>
		internal string? Description
		{
			get; set;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _CreateTable                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents <c>CREATE TABLE</c>.</summary>
	internal sealed class _CreateTable: _SqlDdl
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="position">Position of the statement.</param>
		public _CreateTable(int position): base(position)
		{}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets if an existing list is kept (<c>IF NOT EXISTS</c>).</summary>
		internal bool IfNotExists
		{
			get; set;
		}


		/// <summary>Gets the columns.</summary>
		internal List<_ColumnDefinition> Columns
		{
			get;
		} = [];


		/// <summary>Gets or sets the description of the list.</summary>
		internal string? Description
		{
			get; set;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _AlterTable                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents <c>ALTER TABLE</c>.</summary>
	internal sealed class _AlterTable: _SqlDdl
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="position">Position of the statement.</param>
		/// <param name="action">Action.</param>
		public _AlterTable(int position, _Action action): base(position)
		{
			Action = action;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the action.</summary>
		internal _Action Action
		{
			get;
		}


		/// <summary>Gets or sets the column that is added, or the changes of <see cref="_Action.ALTER_COLUMN"/> (only the given
		///          properties are changed).</summary>
		internal _ColumnDefinition? Definition
		{
			get; set;
		}


		/// <summary>Gets or sets the column that is dropped or changed.</summary>
		internal _SqlExpression._Column? Column
		{
			get; set;
		}


		/// <summary>Gets or sets if the default value is removed (<c>DROP DEFAULT</c>).</summary>
		internal bool DropDefault
		{
			get; set;
		}


		/// <summary>Gets or sets if a missing column is ignored (<c>DROP COLUMN IF EXISTS</c>).</summary>
		internal bool IfExists
		{
			get; set;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _DropTable                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents <c>DROP TABLE</c>.</summary>
	internal sealed class _DropTable: _SqlDdl
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="position">Position of the statement.</param>
		public _DropTable(int position): base(position)
		{}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// internal properties                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets if a missing list is ignored (<c>IF EXISTS</c>).</summary>
		internal bool IfExists
		{
			get; set;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [enum] _Action                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This enumeration defines the actions of <c>ALTER TABLE</c>.</summary>
	internal enum _Action: int
	{
		/// <summary><c>ADD [COLUMN]</c>.</summary>
		ADD_COLUMN = 0,

		/// <summary><c>DROP [COLUMN]</c>.</summary>
		DROP_COLUMN = 1,

		/// <summary><c>ALTER [COLUMN] … SET/DROP …</c>.</summary>
		ALTER_COLUMN = 2
	}
}
