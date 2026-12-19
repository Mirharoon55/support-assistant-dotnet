namespace SupportAssistant.Api;

public record AddDocumentRequest(string? Title, string? Text);
public record AddDocumentResponse(string Title, int Passages);
public record AskRequest(string? Question);

/// <summary>The exact sentence the answer is based on, and the document it comes from.</summary>
public record Source(string Document, string Quote);

/// <param name="Answered">False means: the documents do not hold the answer. Send the customer to a person.</param>
/// <param name="Reason">Why there is no answer. Meant for logs and support staff, not for the customer.</param>
public record AskResponse(bool Answered, string Answer, IReadOnlyList<Source> Sources, string? Reason = null);

public record Passage(string Document, int Number, string Text);
public record ScoredPassage(Passage Passage, double Score);
