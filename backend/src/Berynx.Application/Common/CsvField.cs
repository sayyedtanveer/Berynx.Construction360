using System.Globalization;

namespace Berynx.Application.Common;

public static class CsvField
{
    public static string QuoteText(string value)
    {
        // Quote escaping alone leaves text executable in spreadsheet clients.
        var prefix = NeedsTextPrefix(value) ? "'" : "";
        return "\"" + prefix + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static bool NeedsTextPrefix(string value)
    {
        foreach (var character in value)
        {
            if (character is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠' or '\t' or '\r' or '\n')
                return true;
            if (!char.IsWhiteSpace(character) &&
                char.GetUnicodeCategory(character) is not (UnicodeCategory.Control or UnicodeCategory.Format))
                return false;
        }
        return false;
    }
}
