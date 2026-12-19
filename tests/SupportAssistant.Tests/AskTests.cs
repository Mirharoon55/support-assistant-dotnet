using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SupportAssistant.Api;

namespace SupportAssistant.Tests;

public sealed class AskTests : IDisposable
{
    private const string Returns = "You can return unused items within 30 days. Return postage is paid by the customer.";
    private readonly Api _api = new();
    private readonly HttpClient _http;

    public AskTests() => _http = _api.CreateClient();
    public void Dispose() => _api.Dispose();

    private async Task<AskResponse> Ask(string question, object reply)
    {
        _api.Chat.Reply = reply as string ?? JsonSerializer.Serialize(reply);
        (await _http.PostAsJsonAsync("/documents", new { title = "Returns", text = Returns })).EnsureSuccessStatusCode();
        var response = await _http.PostAsJsonAsync("/ask", new { question });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AskResponse>())!;
    }

    [Fact]
    public async Task Answers_with_the_quote_and_the_document()
    {
        var result = await Ask("How long can I return an item?",
            new { answerable = true, answer = "You have 30 days.", quotes = new[] { "You can return unused items within 30 days." } });

        Assert.True(result.Answered);
        Assert.Equal("You have 30 days.", result.Answer);
        Assert.Equal([new Source("Returns", "You can return unused items within 30 days.")], result.Sources);
    }

    [Fact]
    public async Task Does_not_call_the_model_when_no_document_is_close()
    {
        var result = await Ask("Who won the football match?", new { answerable = true, answer = "Nobody.", quotes = Array.Empty<string>() });

        Assert.False(result.Answered);
        Assert.Equal(0, _api.Chat.Calls);
    }

    [Theory]
    [InlineData("""{"answerable":false,"answer":"","quotes":[]}""")]
    [InlineData("""{"answerable":true,"answer":"You have a long time.","quotes":[]}""")]
    [InlineData("""{"answerable":true,"answer":"Returns are free.","quotes":["Return postage is always free for you."]}""")]
    [InlineData("""{"answerable":true,"answer":"You have 60 days.","quotes":["You can return unused items within 30 days."]}""")]
    [InlineData("this is not JSON")]
    public async Task Refuses_when_the_reply_cannot_be_proven(string reply)
    {
        var result = await Ask("How long can I return an item?", reply);

        Assert.False(result.Answered);
        Assert.Equal(Assistant.NoAnswer, result.Answer);
        Assert.NotNull(result.Reason);
        Assert.Equal(1, _api.Chat.Calls);
    }

    [Fact]
    public async Task Refuses_when_the_model_does_not_respond()
    {
        _api.Chat.Failure = new TaskCanceledException("timeout");
        var result = await Ask("How long can I return an item?", "");

        Assert.False(result.Answered);
        Assert.Equal("the model did not respond", result.Reason);
    }

    [Fact]
    public async Task Adding_a_document_again_replaces_the_old_text()
    {
        await _http.PostAsJsonAsync("/documents", new { title = "Returns", text = "You can return items within 90 days." });
        var result = await Ask("How long can I return an item?",
            new { answerable = true, answer = "You have 90 days.", quotes = new[] { "You can return items within 90 days." } });

        Assert.False(result.Answered);
    }

    [Theory]
    [InlineData("/ask", """{"question":" "}""")]
    [InlineData("/documents", """{"title":"","text":"x"}""")]
    [InlineData("/documents", """{"title":"x"}""")]
    public async Task Rejects_empty_input(string path, string json)
    {
        var response = await _http.PostAsync(path, new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

public class ChunkerTests
{
    [Fact]
    public void Keeps_short_paragraphs_together_and_loses_nothing()
    {
        var text = string.Join("\r\n\r\n", Enumerable.Range(1, 40).Select(i => $"Rule {i} says something useful about orders."));
        var passages = Chunker.Split(text, 200);

        Assert.All(passages, p => Assert.InRange(p.Length, 1, 200));
        Assert.Equal(text.ReplaceLineEndings("\n"), string.Join("\n\n", passages));
    }

    [Fact]
    public void Cuts_a_long_paragraph_at_the_end_of_a_sentence()
    {
        var passages = Chunker.Split(string.Concat(Enumerable.Repeat("This is one full sentence. ", 20)), 100);
        Assert.All(passages, p => Assert.EndsWith("sentence.", p));
    }

    [Fact]
    public void Cuts_a_text_without_any_space() => Assert.Equal(3, Chunker.Split(new string('a', 250), 100).Count);
}
