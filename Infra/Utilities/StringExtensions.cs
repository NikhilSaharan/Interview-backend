using System.Globalization;
using System.Text.RegularExpressions;

namespace InterviewBackend.Infra.Utilities;

/// <summary>
/// Provides string sanitization, normalization, and transformation extension utilities.
/// </summary>
public static partial class StringExtensions
{
    [GeneratedRegex(@"\s+")]
    private static partial Regex MultipleSpacesRegex();

    /// <summary>
    /// Trims leading and trailing whitespaces and collapses internal consecutive whitespace runs to a single space.
    /// </summary>
    /// <param name="input">The raw input string.</param>
    /// <returns>The normalized string, or an empty string if null.</returns>
    public static string ExtNormalizeSpaces(this string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            string empty = string.Empty;
            return empty;
        }

        string normalized = MultipleSpacesRegex().Replace(input.Trim(), " ");
        return normalized;
    }

    /// <summary>
    /// Converts words in the string to Title Case (capitalizes first letter of each word).
    /// </summary>
    /// <param name="input">The input string.</param>
    /// <returns>Title-cased formatted string.</returns>
    public static string ExtCapitalizeWords(this string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            string empty = string.Empty;
            return empty;
        }

        TextInfo text_info = CultureInfo.InvariantCulture.TextInfo;
        string capitalized = text_info.ToTitleCase(input);
        return capitalized;
    }
}
