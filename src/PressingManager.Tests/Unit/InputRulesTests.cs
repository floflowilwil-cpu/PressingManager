using PressingManager.Core.Common;

namespace PressingManager.Tests.Unit;

public class InputRulesTests
{
    [Theory]
    [InlineData("Awa Diallo")]
    [InlineData("Jean-Pierre N'Guessan")]
    [InlineData("Éloïse Nana")]
    [InlineData("  Marie  ")]
    public void ValidatePersonName_AcceptsLettersSpacesHyphenApostrophe(string name) =>
        Assert.Null(InputRules.ValidatePersonName(name, "Le nom"));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Awa1")]
    [InlineData("1")]
    [InlineData("Jean@Dupont")]
    [InlineData("...")]
    public void ValidatePersonName_RefusesEmptyDigitsAndSymbols(string name) =>
        Assert.NotNull(InputRules.ValidatePersonName(name, "Le nom"));

    [Fact]
    public void ValidatePersonName_RefusesTooLong() =>
        Assert.NotNull(InputRules.ValidatePersonName(new string('a', 151), "Le nom"));

    [Theory]
    [InlineData("697425265")]
    [InlineData("+237 697 42 52 65")]
    [InlineData("(237) 697-425-265")]
    [InlineData("0601020304")]
    public void ValidatePhone_AcceptsDigitsWithSeparators(string phone) =>
        Assert.Null(InputRules.ValidatePhone(phone));

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("69742526a")]
    [InlineData("12345")]
    [InlineData("1234567890123456")]
    [InlineData("697+425265")]
    [InlineData("abc defg hij")]
    public void ValidatePhone_RefusesLettersTooShortOrTooLong(string phone) =>
        Assert.NotNull(InputRules.ValidatePhone(phone));

    [Theory]
    [InlineData("Détergent 5L", true)]
    [InlineData("Chemise", true)]
    [InlineData("123", false)]
    [InlineData("  ", false)]
    public void ValidateLabel_RequiresAtLeastOneLetter(string label, bool valid) =>
        Assert.Equal(valid, InputRules.ValidateLabel(label, "Le nom", 100) is null);

    [Fact]
    public void ValidateFullName_UsesPersonNameRule()
    {
        Assert.Null(UserRules.ValidateFullName("Marie Claire"));
        Assert.NotNull(UserRules.ValidateFullName("Marie 2"));
    }
}
