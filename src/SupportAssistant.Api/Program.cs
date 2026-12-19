using SupportAssistant.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddAi(builder.Configuration);
builder.Services.AddSingleton(builder.Configuration.GetSection("Assistant").Get<AssistantOptions>() ?? new());
builder.Services.AddSingleton(s => ActivatorUtilities.CreateInstance<KnowledgeBase>(s, $"Data Source={builder.Configuration["Database"]}"));
builder.Services.AddSingleton<Assistant>();

var app = builder.Build();
app.UseExceptionHandler();
app.Services.GetRequiredService<KnowledgeBase>().CreateSchema();

app.MapPost("/documents", async (AddDocumentRequest request, KnowledgeBase knowledge, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 200) return Invalid("title", "Give a title of at most 200 characters.");
    if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 200_000) return Invalid("text", "Give a text of at most 200,000 characters.");
    var title = request.Title.Trim();
    return Results.Ok(new AddDocumentResponse(title, await knowledge.AddAsync(title, request.Text, ct)));
});

app.MapPost("/ask", async (AskRequest request, Assistant assistant, CancellationToken ct) =>
    string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 1_000
        ? Invalid("question", "Ask a question of at most 1,000 characters.")
        : Results.Ok(await assistant.AskAsync(request.Question.Trim(), ct)));

app.Run();

static IResult Invalid(string field, string message) =>
    Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

public partial class Program;
