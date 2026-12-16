using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SmartFarm.Dashboard.Services;

internal static class LocationNameMatcher
{
    private static readonly string[] AdminPrefixes =
    [
        "tỉnh ", "thành phố ", "tp. ", "tp ", "huyện ", "quận ", "thị xã ", "thị trấn ",
        "province of ", "city of ", "district of "
    ];

    private static readonly string[] AdminTerms =
    [
        "city", "province", "district", "county", "municipality", "state"
    ];

    internal static bool Matches(string requested, string? candidate)
    {
        if (string.IsNullOrWhiteSpace(requested) || string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        string normalizedRequested = Normalize(requested);
        string normalizedCandidate = Normalize(candidate);
        return normalizedRequested.Length > 0 &&
               string.Equals(normalizedRequested, normalizedCandidate, StringComparison.Ordinal);
    }

    private static string Normalize(string value)
    {
        string trimmed = value.Trim();
        foreach (string prefix in AdminPrefixes)
        {
            if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed[prefix.Length..].Trim();
                break;
            }
        }

        string decomposed = trimmed.Normalize(NormalizationForm.FormD);
        var ascii = new StringBuilder(decomposed.Length);
        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            ascii.Append(character == 'đ' ? 'd' : character == 'Đ' ? 'D' : character);
        }

        string[] words = new string(ascii.ToString()
                .ToLowerInvariant()
                .Select(character => char.IsLetterOrDigit(character) ? character : ' ')
                .ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return string.Concat(words.Where(word => !AdminTerms.Contains(word, StringComparer.Ordinal)));
    }
}
