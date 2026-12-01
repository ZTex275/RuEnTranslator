using System.Text;

namespace RuEnTranslator.Core.Services;

public static class TextSegmenter
{
    private static readonly char[] SentenceTerminators = { '.', '!', '?', '…', '。', '！', '？' };

    public static IReadOnlyList<string> SplitIntoLines(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    public static IReadOnlyList<string> SplitIntoSentences(string text, int maxChars = 350)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return result;
        }

        var builder = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            builder.Append(ch);

            var isBoundary = ch == '\n' ||
                             (SentenceTerminators.Contains(ch) &&
                              (i + 1 >= text.Length || char.IsWhiteSpace(text[i + 1])));

            if (!isBoundary)
            {
                continue;
            }

            var piece = builder.ToString().Trim();
            builder.Clear();
            if (piece.Length > 0)
            {
                AddPiece(result, piece, maxChars);
            }
        }

        var tail = builder.ToString().Trim();
        if (tail.Length > 0)
        {
            AddPiece(result, tail, maxChars);
        }

        return result;
    }

    private static void AddPiece(List<string> result, string piece, int maxChars)
    {
        if (piece.Length <= maxChars)
        {
            result.Add(piece);
            return;
        }

        var words = piece.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var current = new StringBuilder();
        foreach (var word in words)
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > maxChars)
            {
                result.Add(current.ToString());
                current.Clear();
            }

            if (current.Length > 0)
            {
                current.Append(' ');
            }

            if (word.Length > maxChars)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }

                for (var offset = 0; offset < word.Length; offset += maxChars)
                {
                    result.Add(word.Substring(offset, Math.Min(maxChars, word.Length - offset)));
                }

                continue;
            }

            current.Append(word);
        }

        if (current.Length > 0)
        {
            result.Add(current.ToString());
        }
    }
}
