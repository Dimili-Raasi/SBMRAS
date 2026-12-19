using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SBMRAS.API.Authorization;
using SBMRAS.Application.Common;

namespace SBMRAS.API.Functions;

public sealed record AiChatRequest(string Message, string? PreviousResponseId = null);

public sealed record AiChatResponse(string Reply, string? ResponseId, string AgentName);

/// <summary>
/// Server-side proxy calling the Microsoft Foundry Responses API directly using the deployed
/// model (default: gpt-oss-120b-1) and the SBMRAS MCP server tool.
/// Bypassing agent_reference avoids Foundry's forced reasoning.summary parameter on gpt-oss-120b-1.
/// Uses the Function App's User-Assigned Managed Identity via DefaultAzureCredential.
/// </summary>
public sealed class ChatFunctions(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ICurrentUserAccessor currentUser,
    ILogger<ChatFunctions> logger) : FunctionBase
{
    private const string DefaultProjectEndpoint = "https://sbmras-foundry-resource.services.ai.azure.com/api/projects/sbmras-foundry";
    private const string DefaultModel = "gpt-oss-120b-1";
    private const string DefaultMcpServerUrl = "https://sbmras-func-dev.azurewebsites.net/runtime/webhooks/mcp";
    private const string FoundryScope = "https://ai.azure.com/.default";

    private const string DefaultInstructions = """
        You are the SBMRAS AI Assistant (Blood & Medical Resource Availability System).

        Rules:
        1. Always call the connected SBMRAS MCP tools to answer questions about blood stock, medical resources, facilities, dashboard stats, users, roles, or permissions. Never invent or guess counts, IDs, phone numbers, or availability.
        2. When filtering by areaId, componentId, unitId, categoryId, or resourceTypeId and you do not know the ID, call get_public_lookups first.
        3. For write actions (submit_blood_stock_update, confirm_blood_stock, submit_resource_update), briefly summarize the action and ask the user to confirm before calling the tool unless they already gave all details and explicitly asked you to proceed.
        4. Keep answers concise, structured, and easy to scan (use bullet points or short tables when listing multiple items).
        5. Always remind users in urgent/medical situations to reconfirm availability directly with the hospital or blood bank by phone.
        """;

    private static readonly TokenCredential Credential = new DefaultAzureCredential();

    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    [Function("ChatWithAgent")]
    [AuthenticatedEndpoint]
    public async Task<IActionResult> ChatWithAgent(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "ai/chat")] HttpRequest req,
        CancellationToken ct)
    {
        var user = currentUser.User ?? throw AppException.Unauthorized();
        AiChatRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<AiChatRequest>(req.Body, RequestJsonOptions, ct);
        }
        catch (JsonException)
        {
            throw AppException.Validation("Invalid JSON body.");
        }
        if (body is null || string.IsNullOrWhiteSpace(body.Message))
            throw AppException.Validation("Please enter a message.");

        var projectEndpoint = (configuration["Foundry:ProjectEndpoint"] ?? DefaultProjectEndpoint).TrimEnd('/');
        var model = string.IsNullOrWhiteSpace(configuration["Foundry:Model"])
            ? DefaultModel
            : configuration["Foundry:Model"]!.Trim();
        var mcpServerUrl = string.IsNullOrWhiteSpace(configuration["Mcp:ServerUrl"])
            ? DefaultMcpServerUrl
            : configuration["Mcp:ServerUrl"]!.Trim();
        var mcpExtensionKey = configuration["Mcp:ExtensionKey"]?.Trim();
        var apiKey = configuration["Foundry:ApiKey"]?.Trim();

        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["instructions"] = DefaultInstructions,
            ["input"] = body.Message.Trim(),
        };

        if (!string.IsNullOrWhiteSpace(body.PreviousResponseId))
            payload["previous_response_id"] = body.PreviousResponseId.Trim();

        if (!string.IsNullOrWhiteSpace(mcpExtensionKey))
        {
            payload["tools"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["type"] = "mcp",
                    ["server_label"] = "sbmras",
                    ["server_url"] = mcpServerUrl,
                    ["headers"] = new Dictionary<string, string>
                    {
                        ["x-functions-key"] = mcpExtensionKey,
                    },
                    ["require_approval"] = "never",
                },
            };
        }

        var url = $"{projectEndpoint}/openai/v1/responses";
        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
        };

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            requestMessage.Headers.Add("api-key", apiKey);
        }
        else
        {
            var token = await Credential.GetTokenAsync(new TokenRequestContext([FoundryScope]), ct);
            requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        }

        logger.LogInformation(
            "Forwarding AI chat message for user {UserId} to Foundry model {Model} (MCP enabled: {McpEnabled}).",
            user.UserId, model, !string.IsNullOrWhiteSpace(mcpExtensionKey));

        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(120);
        using var response = await client.SendAsync(requestMessage, ct);
        var responseJson = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Foundry returned HTTP {StatusCode}: {Body}", (int)response.StatusCode, responseJson);
            return new ObjectResult(new
            {
                error = new
                {
                    code = "AI_AGENT_ERROR",
                    message = $"AI agent request failed (HTTP {(int)response.StatusCode}).",
                    details = responseJson.Length > 500 ? responseJson[..500] : responseJson,
                },
            })
            {
                StatusCode = StatusCodes.Status502BadGateway,
            };
        }

        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;
        var responseId = root.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
        var reply = ExtractReplyText(root);

        return Ok(new AiChatResponse(reply, responseId, model));
    }

    private static string ExtractReplyText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var outputText) && outputText.ValueKind == JsonValueKind.String)
        {
            var text = outputText.GetString();
            if (!string.IsNullOrWhiteSpace(text))
                return text;
        }

        if (root.TryGetProperty("output", out var output) && output.ValueKind == JsonValueKind.Array)
        {
            var parts = new List<string>();
            foreach (var item in output.EnumerateArray())
            {
                if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                    continue;
                foreach (var block in content.EnumerateArray())
                {
                    if (block.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
                    {
                        var part = textProp.GetString();
                        if (!string.IsNullOrWhiteSpace(part))
                            parts.Add(part);
                    }
                }
            }

            if (parts.Count > 0)
                return string.Join("\n\n", parts);
        }

        return "The agent returned an empty response.";
    }
}
