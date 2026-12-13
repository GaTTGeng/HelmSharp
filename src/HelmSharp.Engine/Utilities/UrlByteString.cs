using System.Buffers;
using System.Globalization;
using System.Text;

namespace HelmSharp.Engine;

/// <summary>
/// A decoded URL field that contains at least one invalid UTF-8 byte.
/// The byte representation stays local to the field, never in a global cache
/// or a reserved Unicode character that could collide with a valid input.
/// </summary>
internal sealed class UrlByteString(byte[] bytes)
{
    internal ReadOnlySpan<byte> Bytes => bytes;

    // Render() returns text, so retain unreadable bytes as %HH in unquoted
    // output. Sprig quote instead emits a lowercase \xHH for each bad byte.
    public override string ToString() => Format(quoted: false);
    internal string Quote() => Format(quoted: true);

    private string Format(bool quoted)
    {
        var output = new StringBuilder();
        if (quoted) output.Append('"');
        var remaining = Bytes;
        while (!remaining.IsEmpty)
        {
            if (Rune.DecodeFromUtf8(remaining, out var rune, out var consumed) != OperationStatus.Done)
            {
                output.Append(quoted ? "\\x" : "%").Append(remaining[0].ToString(quoted ? "x2" : "X2"));
                remaining = remaining[1..];
                continue;
            }
            remaining = remaining[consumed..];
            if (!quoted || (rune.Value is >= 32 and < 127 and not '"' and not '\\'))
            {
                if (rune.IsAscii) output.Append((char)rune.Value);
                else output.Append(rune.ToString());
                continue;
            }
            output.Append(rune.Value switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\a' => "\\a",
                '\b' => "\\b",
                '\t' => "\\t",
                '\n' => "\\n",
                '\v' => "\\v",
                '\f' => "\\f",
                '\r' => "\\r",
                < 32 or 127 => $"\\x{rune.Value:x2}",
                _ when !IsPrintable(rune) => rune.IsBmp ? $"\\u{rune.Value:x4}" : $"\\U{rune.Value:x8}",
                _ => rune.ToString()
            });
        }
        if (quoted) output.Append('"');
        return output.ToString();
    }

    // Go's %q leaves letters, marks, numbers, punctuation, symbols and ASCII space visible.
    private static bool IsPrintable(Rune rune) => Rune.GetUnicodeCategory(rune) is not (
        UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.OtherNotAssigned or
        UnicodeCategory.PrivateUse or UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or
        UnicodeCategory.ParagraphSeparator);
}
