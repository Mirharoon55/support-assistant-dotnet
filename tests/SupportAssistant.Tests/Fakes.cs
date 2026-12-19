using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace SupportAssistant.Tests;

/// <summary>Returns the reply a test sets, and counts the calls.</summary>
public class FakeChat : IChatClient
{
    public string Reply { get; set; } = "{}";
    public Exception? Failure { get; set; }
    public int Calls { get; private set; }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (Failure is not null) throw Failure;
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Reply)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}

/// <summary>Counts topic words, so texts about the same topic are close. Enough to test the search without a model.</summary>
public class FakeEmbeddings : IEmbeddingGenerator<string, Embedding<float>>
{
    private static readonly string[] Topics = ["return", "deliver", "warranty", "invoice"];

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(values.Select(v =>
            new Embedding<float>(Topics.Select(t => (float)(v.ToLowerInvariant().Split(t).Length - 1)).Append(0.1f).ToArray()))));

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}

public sealed class Api : WebApplicationFactory<Program>
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"support-{Guid.NewGuid():N}.db");
    public FakeChat Chat { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Database", $"{_file};Pooling=False");
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<IChatClient>(Chat);
            s.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(new FakeEmbeddings());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        File.Delete(_file);
    }
}
