namespace Robbiblubber.Data.SharepointTables;

using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;



/// <summary>This class executes <c>INSERT</c>, <c>UPDATE</c> and <c>DELETE</c> statements.</summary>
/// <remarks><para><c>UPDATE</c> and <c>DELETE</c> first load the matching items like a <c>SELECT</c> (the condition is evaluated on
///          the client) and then change each item with its ETag (<c>If-Match</c>): an item that was changed or deleted in
///          between is not changed and not counted. Several items are sent in batches of 20.</para>
///          <para>SharePoint has no transactions: when a request fails, the items changed before stay changed; the exception
///          says how many.</para></remarks>
internal static class _ChangeExecutor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement.</summary>
	/// <param name="connection">Open connection.</param>
	/// <param name="change">Statement.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the list, the number of changed items and the IDs of inserted items.</returns>
	/// <exception cref="SharepointException">Thrown when the statement is invalid or a request fails.</exception>
	internal static async Task<(SharepointList List, int Count, IReadOnlyList<int> Inserted)> ExecuteAsync(SharepointConnection connection, _SqlChange change, IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
	{
		_SqlSelect select = new() { Table = change.Table, TablePosition = change.TablePosition, Alias = change.Alias, Where = change.Where };
		select.Items.Add((new _SqlExpression._Column(null, "ID", change.Position), null));

		_SqlQuery query = await _SqlQuery.CreateAsync(connection, select, parameters, cancellationToken).ConfigureAwait(false);
		(_GraphClient client, SharepointSite site) = connection._RequireOpen();
		string items = ("sites/" + site.Id + "/lists/" + query.List.Id + "/items");

		List<_GraphRequest> requests = [];
		List<int> inserted = [];

		if(change.Kind == _SqlChange._Kind.INSERT)
		{
			SharepointColumn[] columns = _ResolveColumns(query, change);
			foreach(List<_SqlExpression> row in change.Rows)
			{
				JsonObject fields = [];
				for(int i = 0; i < columns.Length; i++)
				{
					_SqlEvaluator.TryGetConstant(row[i], parameters, out object? v);
					_GraphValue.Add(fields, columns[i], v, row[i].Position);
				}
				requests.Add(new _GraphRequest(HttpMethod.Post, items, new JsonObject() { ["fields"] = fields }));
			}
		}
		else
		{
			JsonObject? fields = null;
			if(change.Kind == _SqlChange._Kind.UPDATE)
			{
				SharepointColumn[] columns = _ResolveColumns(query, change);
				fields = [];
				for(int i = 0; i < columns.Length; i++)
				{
					_SqlEvaluator.TryGetConstant(change.Rows[0][i], parameters, out object? v);
					_GraphValue.Add(fields, columns[i], v, change.Rows[0][i].Position);
				}
			}

			await foreach((int Id, string? ETag) i in query.GetItemsAsync(cancellationToken).ConfigureAwait(false))
			{
				string url = (items + "/" + i.Id.ToString(CultureInfo.InvariantCulture));
				_GraphRequest r = ((fields is null) ? new _GraphRequest(HttpMethod.Delete, url) : new _GraphRequest(HttpMethod.Patch, url + "/fields", fields.DeepClone()));
				r.Headers["If-Match"] = (i.ETag ?? "*");
				requests.Add(r);
			}
		}

		if(requests.Count == 0) { return (query.List, 0, inserted); }

		IReadOnlyList<_GraphResponse> responses = ((requests.Count == 1) ? [await client.SendAsync(requests[0], cancellationToken).ConfigureAwait(false)]
																	   : await client.BatchAsync(requests, cancellationToken).ConfigureAwait(false));

		int count = 0;
		SharepointException? error = null;
		foreach(_GraphResponse r in responses)
		{
			if(r.IsSuccess)
			{
				count++;
				if((change.Kind == _SqlChange._Kind.INSERT) && (r.Body is JsonElement b) && (_Json.GetString(b, "id") is string id) &&
				   int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) { inserted.Add(n); }
				continue;
			}
			if((change.Kind != _SqlChange._Kind.INSERT) && ((r.Status == (int) HttpStatusCode.NotFound) || (r.Status == (int) HttpStatusCode.PreconditionFailed))) { continue; }
			error ??= r._CreateException();
		}

		if(error is not null)
		{
			if(count == 0) { throw error; }
			throw new SharepointException($"{error.Message} {count} of {requests.Count} items were changed before the error; SharePoint lists have no transactions.",
										  error.StatusCode, error.Code, error.RequestId);
		}

		if(count < requests.Count) { connection._OnInfoMessage($"{requests.Count - count} of {requests.Count} items were changed or deleted by someone else in the meantime and were left unchanged."); }
		return (query.List, count, inserted);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves the columns of a statement; a column must not appear twice.</summary>
	/// <param name="query">Query of the list.</param>
	/// <param name="change">Statement.</param>
	/// <returns>Returns the columns.</returns>
	/// <exception cref="SharepointException">Thrown when a column is unknown, read-only or appears twice.</exception>
	private static SharepointColumn[] _ResolveColumns(_SqlQuery query, _SqlChange change)
	{
		SharepointColumn[] rval = new SharepointColumn[change.Columns.Count];
		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		for(int i = 0; i < rval.Length; i++)
		{
			rval[i] = query.Resolve(change.Columns[i]);
			if(rval[i].IsReadOnly) { throw new SharepointException($"The column {rval[i].Name} is read-only.", null, "readOnlyColumn", null) { Position = change.Columns[i].Position }; }
			if(!_GraphValue.IsWritable(rval[i]))
			{
				throw new SharepointException($"The column {rval[i].Name} ({rval[i].DataTypeName}) cannot be written through Microsoft Graph.", null, "notWritable", null) { Position = change.Columns[i].Position };
			}
			if(!names.Add(rval[i].Name)) { throw new SharepointException($"The column {rval[i].Name} appears twice.", null, "syntaxError", null) { Position = change.Columns[i].Position }; }
		}
		return rval;
	}
}
