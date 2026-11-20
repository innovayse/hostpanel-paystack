using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Cuts free text from the host to a length Paystack is sent, without leaving half a character behind.
/// </summary>
internal static class PaystackTexts
{
    /// <summary>
    /// Cuts a text to at most a number of UTF-16 characters, on the boundary of a text element, so a surrogate pair or
    /// a letter with its combining marks is kept whole or dropped whole and never split.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="maxLength">The most UTF-16 characters the result may hold.</param>
    /// <returns>The text itself when it fits, otherwise its longest whole-element prefix that fits.</returns>
    public static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        var end = 0;
        var elements = StringInfo.GetTextElementEnumerator(value);
        while (elements.MoveNext())
        {
            var next = elements.ElementIndex + ((string)elements.Current).Length;
            if (next > maxLength)
            {
                break;
            }

            end = next;
        }

        return value[..end];
    }
}
