namespace AutoLedger;

internal static class LedgerProblem
{
    public static IResult Create(int status, string code, string? detail = null, string? title = null) =>
        Results.Problem(statusCode: status, title: title, detail: detail,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    public static string CodeForStatus(int status) => status switch
    {
        400 => "invalid_request",
        401 => "authentication_required",
        403 => "forbidden",
        404 => "not_found",
        405 => "method_not_allowed",
        409 => "conflict",
        413 => "request_too_large",
        415 => "unsupported_media_type",
        429 => "rate_limited",
        >= 500 => "server_error",
        _ => "request_failed"
    };
}
