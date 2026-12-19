namespace SupportAssistant.Api;

public static class Chunker
{
    /// <summary>
    /// Splits a document into passages at paragraph borders, so a rule and its exception stay together.
    /// A paragraph longer than <paramref name="maxLength"/> is cut at the end of a sentence.
    /// </summary>
    public static IReadOnlyList<string> Split(string text, int maxLength = 700)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 50);
        var passages = new List<string>();
        var current = "";
        var paragraphs = text.ReplaceLineEndings("\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var piece in paragraphs.SelectMany(p => SplitLong(p, maxLength)))
        {
            if (current.Length > 0 && current.Length + piece.Length + 2 > maxLength)
            {
                passages.Add(current);
                current = "";
            }
            current = current.Length == 0 ? piece : $"{current}\n\n{piece}";
        }
        if (current.Length > 0) passages.Add(current);
        return passages;
    }

    private static IEnumerable<string> SplitLong(string paragraph, int maxLength)
    {
        var rest = paragraph;
        while (rest.Length > maxLength)
        {
            var cut = rest.LastIndexOf(". ", maxLength - 1, StringComparison.Ordinal) + 1;
            if (cut <= 0) cut = rest.LastIndexOf(' ', maxLength - 1);
            if (cut <= 0) cut = maxLength;
            yield return rest[..cut].Trim();
            rest = rest[cut..].TrimStart();
        }
        if (rest.Length > 0) yield return rest;
    }
}
