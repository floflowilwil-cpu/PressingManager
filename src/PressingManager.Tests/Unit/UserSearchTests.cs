using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;

namespace PressingManager.Tests.Unit;

public class UserSearchTests
{
    private static readonly IReadOnlyList<UserDto> Users = new[]
    {
        new UserDto(1, "Marie Claire", "marie", UserRole.FrontDesk, true, null),
        new UserDto(2, "Jean Dupont", "jdupont", UserRole.Cashier, true, null),
        new UserDto(3, "Éloïse Nana", "eloise", UserRole.Administrator, false, null)
    };

    private static string Label(UserRole role) => role switch
    {
        UserRole.Administrator => "Administrateur",
        UserRole.FrontDesk => "Agent d'accueil",
        UserRole.Cashier => "Caissier",
        _ => role.ToString()
    };

    private static List<int> Ids(string? query) =>
        UserSearch.Filter(Users, query, Label).Select(u => u.Id).ToList();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyQuery_ReturnsEveryone(string? query) =>
        Assert.Equal(new[] { 1, 2, 3 }, Ids(query));

    [Fact]
    public void Matches_FullName_Username_AndRole()
    {
        Assert.Equal(new[] { 1 }, Ids("claire"));
        Assert.Equal(new[] { 2 }, Ids("jdupont"));
        Assert.Equal(new[] { 2 }, Ids("caissier"));
    }

    [Fact]
    public void IgnoresCaseAndAccents()
    {
        Assert.Equal(new[] { 3 }, Ids("ELOISE"));
        Assert.Equal(new[] { 3 }, Ids("éloïse"));
        Assert.Equal(new[] { 1 }, Ids("agent d'accueil"));
    }

    [Fact]
    public void AllTermsMustMatch()
    {
        Assert.Equal(new[] { 1 }, Ids("marie accueil"));
        Assert.Empty(Ids("marie caissier"));
    }

    [Fact]
    public void NoMatch_ReturnsNothing() => Assert.Empty(Ids("zzz"));
}
