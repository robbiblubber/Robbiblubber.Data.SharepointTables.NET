namespace Robbiblubber.Data.SharepointTables;

using System.Data.Common;
using System.Net;



/// <summary>This class represents an error returned by Microsoft Graph or the sign-in.</summary>
public class SharepointException: DbException
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="message">Message.</param>
	public SharepointException(string message): base(message)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="message">Message.</param>
	/// <param name="innerException">Inner exception.</param>
	public SharepointException(string message, Exception? innerException): base(message, innerException)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="message">Message.</param>
	/// <param name="statusCode">HTTP status code.</param>
	/// <param name="code">Error code of Graph.</param>
	/// <param name="requestId">Request ID.</param>
	public SharepointException(string message, HttpStatusCode? statusCode, string? code, string? requestId): base(message)
	{
		StatusCode = statusCode;
		Code = code;
		RequestId = requestId;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the HTTP status code, if the error came from a request.</summary>
	public HttpStatusCode? StatusCode
	{
		get;
	}


	/// <summary>Gets the error code of Graph (for example <c>itemNotFound</c>), if any.</summary>
	public string? Code
	{
		get;
	}


	/// <summary>Gets the request ID of Graph (for support requests), if any.</summary>
	public string? RequestId
	{
		get;
	}


	/// <summary>Gets the position of a syntax error in the statement, if any.</summary>
	public int? Position
	{
		get; init;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbException                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsTransient
	{
		get { return ((StatusCode == HttpStatusCode.TooManyRequests) || (StatusCode == HttpStatusCode.ServiceUnavailable) || (StatusCode == HttpStatusCode.GatewayTimeout)); }
	}
}
