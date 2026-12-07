using System.Net;

namespace Renta360.Mobile.Services;

public class ApiException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    public IReadOnlyList<string> Errors { get; }

    public ApiException(string message, HttpStatusCode? statusCode = null, IReadOnlyList<string>? errors = null) : base(message)
    {
        StatusCode = statusCode;
        Errors = errors ?? new[] { message };
    }
}
