using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using SupportAssistant.Api;

// Asks a fixed list of questions with known answers and counts what went right.
// Usage: dotnet run -c Release --project eval/SupportAssistant.Eval -- [dev|test]
var set = args.FirstOrDefault(a => a is "dev" or "test") ?? "test";
var folder = AppContext.BaseDirectory;
var config = new ConfigurationBuilder()
    .AddJsonFile(Path.Combine(folder, "appsettings.json")).AddEnvironmentVariables().Build();
var file = Path.Combine(Path.GetTempPath(), "support-assistant-eval.db");
File.Delete(file);

var services = new ServiceCollection().AddLogging(l => l.AddConsole().SetMinimumLevel(LogLevel.Warning)).AddAi(config);
services.AddSingleton(config.GetSection("Assistant").Get<AssistantOptions>()!);
services.AddSingleton(s => ActivatorUtilities.CreateInstance<KnowledgeBase>(s, $"Data Source={file}"));
services.AddSingleton<Assistant>();
await using var provider = services.BuildServiceProvider();

var knowledge = provider.GetRequiredService<KnowledgeBase>();
knowledge.CreateSchema();
foreach (var path in Directory.GetFiles(Path.Combine(folder, "docs"), "*.txt").Order())
    await knowledge.AddAsync(Path.GetFileNameWithoutExtension(path), await File.ReadAllTextAsync(path), default);

var assistant = provider.GetRequiredService<Assistant>();
var questions = JsonSerializer.Deserialize<Question[]>(await File.ReadAllTextAsync(Path.Combine(folder, "questions.json")))!
    .Where(q => q.Set == set).ToArray();
int right = 0, wrong = 0, missed = 0, refused = 0, invented = 0;
var times = new List<double>();

foreach (var q in questions)
{
    var best = (await knowledge.SearchAsync(q.Text, 1, default))[0].Score;
    var clock = Stopwatch.StartNew();
    var result = await assistant.AskAsync(q.Text, default);
    times.Add(clock.Elapsed.TotalSeconds);

    string verdict;
    if (q.Document is null) { if (result.Answered) { invented++; verdict = "INVENTED"; } else { refused++; verdict = "ok, refused"; } }
    else if (!result.Answered) { missed++; verdict = "MISSED"; }
    else if (result.Sources.Any(s => s.Document == q.Document) && q.Expected.All(e => Regex.IsMatch(result.Answer, $@"\b(?:{e})\b", RegexOptions.IgnoreCase))) { right++; verdict = "ok"; }
    else { wrong++; verdict = "WRONG"; }
    Console.WriteLine($"{verdict,-12} {best:0.00} {q.Text}\n             {(result.Answered ? result.Answer : "- " + result.Reason)}");
}

times.Sort();
Console.WriteLine($"""

    Model {config["Ai:ChatModel"]}, set "{set}", {questions.Length} questions
    Answer is in the documents:     {right} right, {wrong} wrong, {missed} refused by mistake
    Answer is not in the documents: {refused} refused, {invented} answered by mistake
    Median time per question: {times[times.Count / 2]:0.0} s
    """);

record Question(string Set, [property: System.Text.Json.Serialization.JsonPropertyName("Question")] string Text, string? Document, string[] Expected);
