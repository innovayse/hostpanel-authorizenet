namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>Shapes free text for the fields of Authorize.Net, which count characters.</summary>
internal static class AuthorizeNetText
{
    /// <summary>Cuts a text to a field length without splitting a UTF-16 surrogate pair.</summary>
    /// <param name="text">The text.</param>
    /// <param name="length">The longest length the field takes, in UTF-16 code units.</param>
    /// <returns>The text, at most that long; a pair that would be cut in the middle is dropped whole.</returns>
    public static string Cut(string text, int length)
    {
        if (text.Length <= length)
        {
            return text;
        }

        var end = char.IsHighSurrogate(text[length - 1]) ? length - 1 : length;
        return text[..end];
    }
}
