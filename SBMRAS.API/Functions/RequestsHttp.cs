using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SBMRAS.Application.Common;

namespace SBMRAS.API.Functions;

/// <summary>Request parsing + envelope helpers shared by the HTTP functions.</summary>
internal static class RequestsHttp
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static CurrentUser User(ICurrentUserAccessor accessor) => accessor.User ?? throw AppException.Unauthorized();

    public static IActionResult Ok<T>(T data, string message = "Success") => new OkObjectResult(ApiResponse<T>.Ok(data, message));

    public static string? Query(HttpRequest req, string name)
    {
        var value = req.Query[name].FirstOrDefault();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public static int? QueryInt(HttpRequest req, string name)
    {
        var value = Query(req, name);
        if (value is null) return null;
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw AppException.BadRequest($"Query parameter '{name}' must be a whole number.");
    }

    public static bool? QueryBool(HttpRequest req, string name)
    {
        var value = Query(req, name);
        if (value is null) return null;
        if (bool.TryParse(value, out var flag)) return flag;
        return value switch
        {
            "1" => true,
            "0" => false,
            _ => throw AppException.BadRequest($"Query parameter '{name}' must be true or false."),
        };
    }

    public static async Task<T?> ReadBodyAsync<T>(HttpRequest req, bool optional = false) where T : class
    {
        using var reader = new StreamReader(req.Body);
        var text = await reader.ReadToEndAsync(req.HttpContext.RequestAborted);
        try
        {
            var body = string.IsNullOrWhiteSpace(text) ? null : JsonSerializer.Deserialize<T>(text, JsonOptions);
            return body ?? (optional ? null : throw AppException.BadRequest("Request body is required."));
        }
        catch (JsonException)
        {
            throw AppException.BadRequest("Request body is not valid JSON.");
        }
    }
}
