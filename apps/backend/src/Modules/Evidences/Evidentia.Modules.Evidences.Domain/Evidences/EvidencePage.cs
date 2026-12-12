namespace Evidentia.Modules.Evidences.Domain.Evidences;

// The text of one page, as the document engine extracted it. It is what a citation points to:
// evidence, page number and an exact quote of this text.
public sealed class EvidencePage
{
    private EvidencePage()
    {
    }

    // Starts at 1, unique within the evidence.
    public int Number { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public static EvidencePage Create(int number, string text)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentNullException.ThrowIfNull(text);

        // PostgreSQL text can't store NUL characters, and some PDF extractors emit them.
        return new EvidencePage
        {
            Number = number,
            Text = text.Replace("\0", string.Empty, StringComparison.Ordinal),
        };
    }
}
