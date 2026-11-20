using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The labels of the buttons that send the payer back to the host, per language.</summary>
public sealed class AuthorizeNetHostedPageTextsTests
{
    /// <summary>A language the table has gets its own labels, whatever the case or the region.</summary>
    /// <param name="language">The language as the host names it.</param>
    /// <param name="returnText">The label of the return button.</param>
    /// <param name="cancelText">The label of the cancel button.</param>
    [Theory]
    [InlineData("en", "Continue", "Cancel")]
    [InlineData("ru", "Продолжить", "Отмена")]
    [InlineData("RU", "Продолжить", "Отмена")]
    [InlineData("hy", "Շարունակել", "Չեղարկել")]
    [InlineData("de-DE", "Weiter", "Abbrechen")]
    [InlineData(" fr_CA ", "Continuer", "Annuler")]
    public void For_KnownLanguage_GivesItsLabels(string language, string returnText, string cancelText)
    {
        var texts = AuthorizeNetHostedPageTexts.For(language);

        Assert.Equal(returnText, texts.Return);
        Assert.Equal(cancelText, texts.Cancel);
    }

    /// <summary>No language, an empty one or one the table lacks gives English.</summary>
    /// <param name="language">The language as the host names it.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("xx")]
    [InlineData("-")]
    public void For_NoLanguageOrAnUnknownOne_GivesEnglish(string? language)
    {
        var texts = AuthorizeNetHostedPageTexts.For(language);

        Assert.Equal("Continue", texts.Return);
        Assert.Equal("Cancel", texts.Cancel);
    }
}
