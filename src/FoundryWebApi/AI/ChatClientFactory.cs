using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;

namespace FoundryWebApi.AI;

/// <summary>
/// The ONLY place in the app that knows which provider is used.
/// Foundry Local and Azure Foundry both speak the OpenAI-style API,
/// so the same code creates the client for both. Only the settings change.
/// </summary>
public static class ChatClientFactory
{
    public static IChatClient Create(AiSettings settings)
    {
        var current = settings.Current;

        if (!Uri.TryCreate(current.Endpoint, UriKind.Absolute, out var endpoint))
        {
            throw new InvalidOperationException(
                $"AI:{settings.Provider}:Endpoint is missing or not a valid URL: '{current.Endpoint}'.");
        }

        if (string.IsNullOrWhiteSpace(current.Model))
        {
            throw new InvalidOperationException($"AI:{settings.Provider}:Model is missing.");
        }

        // Foundry Local does not check the key, but the OpenAI SDK needs a non-empty value.
        var apiKey = string.IsNullOrWhiteSpace(current.ApiKey) ? "not-needed" : current.ApiKey;

        if (settings.Provider == "Foundry" && apiKey == "not-needed")
        {
            throw new InvalidOperationException(
                "AI:Foundry:ApiKey is missing. Run: dotnet user-secrets set \"AI:Foundry:ApiKey\" \"<your key>\"");
        }

        var openAiClient = new OpenAIClient(
            new ApiKeyCredential(apiKey),
            new OpenAIClientOptions { Endpoint = endpoint });

        return openAiClient
            .GetChatClient(current.Model)
            .AsIChatClient();
    }
}
