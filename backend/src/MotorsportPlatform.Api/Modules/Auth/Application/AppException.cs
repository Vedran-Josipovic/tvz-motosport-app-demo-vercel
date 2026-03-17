namespace MotorsportPlatform.Api.Modules.Auth.Application;

public class AppException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }
    public Dictionary<string, string>? Fields { get; }

    public AppException(string code, string message, int statusCode = 400, Dictionary<string, string>? fields = null)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
        Fields = fields;
    }
}
