using System.Globalization;
using System.Text;

namespace Evidentia.Modules.Analyses.Domain.Analyses;

// "Tal cual" up to what a model or a PDF extractor changes without changing the words: case,
// runs of whitespace and line breaks, typographic quotes and dashes, and compatibility forms
// (ligatures like "ﬁ", non-breaking spaces).
internal static class QuoteText
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string compatible = text.Normalize(NormalizationForm.FormKC);
        var normalized = new StringBuilder(compatible.Length);
        bool pendingSpace = false;

        foreach (char c in compatible)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = normalized.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                normalized.Append(' ');
                pendingSpace = false;
            }

            normalized.Append(Plain(c));
        }

        return normalized.ToString().ToLower(CultureInfo.InvariantCulture);
    }

    private static char Plain(char c) => c switch
    {
        '‘' or '’' or '‚' or '‛' or '′' => '\'',
        '“' or '”' or '„' or '‟' or '″' or '«' or '»' => '"',
        '‐' or '‑' or '‒' or '–' or '—' or '−' => '-',
        _ => c,
    };
}
