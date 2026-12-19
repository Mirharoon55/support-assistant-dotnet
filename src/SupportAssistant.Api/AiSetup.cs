using System.ClientModel;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;
using OpenAI;

namespace SupportAssistant.Api;

public static class AiSetup
{
    /// <summary>
    /// "ollama" runs on your own machine: free, and no text leaves it.
    /// "openai" works with OpenAI and with every service that offers the same API. The key comes from the Ai__ApiKey variable.
    /// </summary>
    public static IServiceCollection AddAi(this IServiceCollection services, IConfiguration config)
    {
        var ai = config.GetSection("Ai");
        string Get(string name) => ai[name] ?? throw new InvalidOperationException($"Setting Ai:{name} is missing.");
        var endpoint = new Uri(Get("Endpoint"));

        switch (Get("Provider").ToLowerInvariant())
        {
            case "ollama":
                // Without Think = false, qwen3 spends its output on hidden reasoning and the JSON is cut off.
                services.AddSingleton(_ => ((IChatClient)new OllamaApiClient(Http(), Get("ChatModel"))).AsBuilder()
                    .ConfigureOptions(o => o.AddOllamaOption(OllamaOption.Think, false)).Build());
                services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(_ => new OllamaApiClient(Http(), Get("EmbeddingModel")));
                break;
            case "openai":
                var client = new OpenAIClient(new ApiKeyCredential(Get("ApiKey")), new OpenAIClientOptions { Endpoint = endpoint });
                services.AddSingleton(client.GetChatClient(Get("ChatModel")).AsIChatClient());
                services.AddSingleton(client.GetEmbeddingClient(Get("EmbeddingModel")).AsIEmbeddingGenerator());
                break;
            default:
                throw new InvalidOperationException("Ai:Provider must be 'ollama' or 'openai'.");
        }
        services.AddSingleton(new EmbeddingPrefixes(ai["QueryPrefix"] ?? "", ai["DocumentPrefix"] ?? ""));
        return services;

        HttpClient Http() => new() { BaseAddress = endpoint, Timeout = TimeSpan.FromMinutes(2) };
    }
}
