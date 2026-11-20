namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// The labels of the two buttons that send the payer back to the host, in the language the host asked for.
/// Authorize.Net takes the labels as text in the request and does not translate them, so the plugin supplies them.
/// The payment form itself is not translated by this plugin.
/// </summary>
internal static class AuthorizeNetHostedPageTexts
{
    /// <summary>The language used when the host names none, or one this table does not have.</summary>
    private const string FallbackLanguage = "en";

    /// <summary>The labels per ISO 639-1 language, in lower case.</summary>
    private static readonly Dictionary<string, AuthorizeNetHostedPageText> Texts = new(StringComparer.Ordinal)
    {
        ["en"] = new("Continue", "Cancel"),
        ["ru"] = new("Продолжить", "Отмена"),
        ["hy"] = new("Շարունակել", "Չեղարկել"),
        ["de"] = new("Weiter", "Abbrechen"),
        ["fr"] = new("Continuer", "Annuler"),
        ["es"] = new("Continuar", "Cancelar"),
        ["it"] = new("Continua", "Annulla"),
        ["pt"] = new("Continuar", "Cancelar"),
        ["nl"] = new("Doorgaan", "Annuleren"),
        ["pl"] = new("Kontynuuj", "Anuluj"),
    };

    /// <summary>
    /// Finds the labels for a language. A region (<c>ru-RU</c>) is ignored, case does not matter, and a language
    /// without labels gets English.
    /// </summary>
    /// <param name="language">The language the host named; may be <see langword="null"/> or empty.</param>
    /// <returns>The labels.</returns>
    public static AuthorizeNetHostedPageText For(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return Texts[FallbackLanguage];
        }

        var code = language.Trim();
        var separator = code.IndexOfAny(['-', '_']);
        var primary = (separator < 0 ? code : code[..separator]).ToLowerInvariant();
        return Texts.TryGetValue(primary, out var found) ? found : Texts[FallbackLanguage];
    }
}
