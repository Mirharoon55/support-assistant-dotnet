using System.Text.RegularExpressions;

namespace SupportAssistant.Api;

/// <summary>Plain code that checks what the model claims. The model can be wrong; a text comparison cannot be talked into anything.</summary>
public static partial class AnswerCheck
{
    /// <summary>Keeps only the quotes that really appear in a retrieved passage.</summary>
    public static IReadOnlyList<Source> FindSources(IEnumerable<string> quotes, IReadOnlyList<ScoredPassage> passages)
    {
        var sources = new List<Source>();
        foreach (var quote in quotes)
        {
            var wanted = Normalize(quote);
            if (wanted.Length < 10) continue;   // "yes" or "30 days" proves nothing
            var hit = passages.FirstOrDefault(p => Normalize(p.Passage.Text).Contains(wanted, StringComparison.OrdinalIgnoreCase));
            if (hit is not null) sources.Add(new(hit.Passage.Document, quote.Trim()));
        }
        return [.. sources.Distinct()];
    }

    /// <summary>Returns the first number in the answer that is neither in the passages nor in the question, or null.</summary>
    public static string? UnknownNumber(string answer, string question, IReadOnlyList<ScoredPassage> passages)
    {
        var known = passages.SelectMany(p => Numbers(p.Passage.Text)).Concat(Numbers(question)).ToHashSet();
        return Numbers(answer).FirstOrDefault(n => !known.Contains(n));
    }

    private static IEnumerable<string> Numbers(string text) => NumberPattern().Matches(text).Select(m => m.Value.Replace(",", ""));

    private static string Normalize(string text) =>
        Whitespace().Replace(text.Replace('’', '\'').Replace('“', '"').Replace('”', '"'), " ").Trim(' ', '"', '.');

    [GeneratedRegex(@"\d+(?:[.,]\d+)*")] private static partial Regex NumberPattern();
    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
}
