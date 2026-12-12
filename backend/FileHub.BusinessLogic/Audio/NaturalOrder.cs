namespace FileHub.BusinessLogic.Audio;

/// <summary>
/// Orders names the way a person numbers chapters: "Chapter 2" before "Chapter 10", ignoring case.
/// Runs of digits compare by value, everything else character by character.
/// </summary>
public sealed class NaturalOrder : IComparer<string>
{
    public static NaturalOrder Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        if (x is null || y is null)
        {
            return string.Compare(x, y, StringComparison.Ordinal);
        }

        var i = 0;
        var j = 0;

        while (i < x.Length && j < y.Length)
        {
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                var byNumber = CompareNumbers(ReadDigits(x, ref i), ReadDigits(y, ref j));
                if (byNumber != 0)
                {
                    return byNumber;
                }

                continue;
            }

            var byCharacter = char.ToLowerInvariant(x[i]).CompareTo(char.ToLowerInvariant(y[j]));
            if (byCharacter != 0)
            {
                return byCharacter;
            }

            i++;
            j++;
        }

        return (x.Length - i).CompareTo(y.Length - j);
    }

    private static string ReadDigits(string text, ref int index)
    {
        var start = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        return text[start..index];
    }

    // Compared as text once leading zeros are gone, so a run longer than any integer type still works.
    private static int CompareNumbers(string a, string b)
    {
        var trimmedA = a.TrimStart('0');
        var trimmedB = b.TrimStart('0');

        if (trimmedA.Length != trimmedB.Length)
        {
            return trimmedA.Length.CompareTo(trimmedB.Length);
        }

        var byValue = string.CompareOrdinal(trimmedA, trimmedB);
        return byValue != 0 ? byValue : a.Length.CompareTo(b.Length);
    }
}
