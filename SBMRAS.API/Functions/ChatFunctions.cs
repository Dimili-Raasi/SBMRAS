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
/// Thin server-side proxy calling the Microsoft Foundry Agent Responses API.
/// Uses the Function App's User-Assigned Managed Identity (via DefaultAzureCredential)
/// so no Foundry secret key is ever exposed to the browser.
/// </summary>
public sealed class ChatFunctions(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ICurrentUserAccessor currentUser,
    ILogger<ChatFunctions> logger) : FunctionBase
{
    private const string DefaultProjectEndpoint = "https://sbmras-foundry-resource.services.ai.azure.com/api/projects/sbmras-foundry";
    private const string DefaultAgentName = "sbmras-agent";
    private const string FoundryScope = "https://ai.azure.com/.default";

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
        var agentName = string.IsNullOrWhiteSpace(configuration["Foundry:AgentName"])
            ? DefaultAgentName
            : configuration["Foundry:AgentName"]!.Trim();
        var agentVersion = configuration["Foundry:AgentVersion"]?.Trim();
        var apiKey = configuration["Foundry:ApiKey"]?.Trim();

        var agentReference = new Dictionary<string, object?>
        {
            ["type"] = "agent_reference",
            ["name"] = agentName,
        };
        if (!string.IsNullOrWhiteSpace(agentVersion))
            agentReference["version"] = agentVersion;

        var payload = new Dictionary<string, object?>
        {
            ["agent_reference"] = agentReference,
            ["input"] = body.Message.Trim(),
        };
        if (!string.IsNullOrWhiteSpace(body.PreviousResponseId))
            payload["previous_response_id"] = body.PreviousResponseId.Trim();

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

        logger.LogInformation("Forwarding AI chat message for user {UserId} to Foundry agent {AgentName}.", user.UserId, agentName);

        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(120);
        using var response = await client.SendAsync(requestMessage, ct);
        var responseJson = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Foundry agent returned HTTP {StatusCode}: {Body}", (int)response.StatusCode, responseJson);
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

        return Ok(new AiChatResponse(reply, responseId, agentName));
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
