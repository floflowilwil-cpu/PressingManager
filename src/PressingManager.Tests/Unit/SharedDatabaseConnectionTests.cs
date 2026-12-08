using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using PressingManager.Infrastructure;
using PressingManager.Infrastructure.Data;

namespace PressingManager.Tests.Unit;

public class SharedDatabaseConnectionTests
{
    [Fact]
    public void BuildThenParse_KeepsEveryValue_EvenWithSpecialCharactersInThePassword()
    {
        var settings = new SharedDatabaseSettings("192.168.1.10", 3306, "pressingmanager", "pressing", "p;w=1'x", false);

        var parsed = SharedDatabaseConnection.TryParse(SharedDatabaseConnection.BuildConnectionString(settings));

        Assert.Equal(settings, parsed);
    }

    [Fact]
    public void Ssl_FlagSurvivesTheRoundTrip()
    {
        var withSsl = new SharedDatabaseSettings("srv", 3307, "db", "user", "pw", true);
        var withoutSsl = withSsl with { UseSsl = false };

        Assert.True(SharedDatabaseConnection.TryParse(SharedDatabaseConnection.BuildConnectionString(withSsl))!.UseSsl);
        Assert.False(SharedDatabaseConnection.TryParse(SharedDatabaseConnection.BuildConnectionString(withoutSsl))!.UseSsl);
    }

    [Fact]
    public void Build_TrimsTheTextFields()
    {
        var settings = new SharedDatabaseSettings("  192.168.1.10 ", 3306, " pressingmanager ", " pressing ", "pw", false);

        var parsed = SharedDatabaseConnection.TryParse(SharedDatabaseConnection.BuildConnectionString(settings));

        Assert.Equal("192.168.1.10", parsed!.Host);
        Assert.Equal("pressingmanager", parsed.Database);
        Assert.Equal("pressing", parsed.Username);
    }

    [Fact]
    public void Xampp_DefaultConnectionString_IsUnderstood()
    {
        // Les valeurs par défaut de XAMPP : root sans mot de passe sur le port 3306.
        var parsed = SharedDatabaseConnection.TryParse("Server=localhost;Port=3306;Database=pressingmanager;User ID=root;Password=");

        Assert.Equal(new SharedDatabaseSettings("localhost", 3306, "pressingmanager", "root", string.Empty, false), parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Foo=bar")]
    [InlineData("Database=pressingmanager;User ID=root")]
    public void TryParse_ReturnsNull_ForEmptyInvalidOrServerlessStrings(string? connectionString) =>
        Assert.Null(SharedDatabaseConnection.TryParse(connectionString));

    [Fact]
    public void Timeout_IsOnlyAddedWhenAsked()
    {
        var settings = SharedDatabaseSettings.Default with { Host = "srv" };

        var withTimeout = new MySqlConnectionStringBuilder(SharedDatabaseConnection.BuildConnectionString(settings, timeoutSeconds: 5));
        var withoutTimeout = new MySqlConnectionStringBuilder(SharedDatabaseConnection.BuildConnectionString(settings));

        Assert.Equal(5u, withTimeout.ConnectionTimeout);
        Assert.NotEqual(5u, withoutTimeout.ConnectionTimeout);
    }

    [Fact]
    public async Task TestAsync_ReportsAFailure_WhenNothingListensOnThePort()
    {
        // Le port 1 est fermé : la connexion est refusée tout de suite, sans réseau ni serveur.
        var settings = new SharedDatabaseSettings("127.0.0.1", 1, "pressingmanager", "pressing", "x", false);

        var result = await SharedDatabaseConnection.TestAsync(settings);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Detail));
    }

    [Fact]
    public void AddPressingInfrastructure_RefusesANonMySqlConnectionString()
    {
        // Une chaîne illisible (ou l'ancienne chaîne PostgreSQL) est refusée.
        Assert.Throws<ArgumentException>(() =>
            new ServiceCollection().AddPressingInfrastructure("Foo=bar"));
    }

    [Fact]
    public void AddPressingInfrastructure_RegistersTheServerInfo_ForAMySqlConnectionString()
    {
        var services = new ServiceCollection();
        services.AddPressingInfrastructure("Server=192.168.1.10;Port=3306;Database=pressingmanager;User ID=pressing;Password=pw");

        using var provider = services.BuildServiceProvider();
        var info = provider.GetRequiredService<DatabaseInfo>();

        Assert.Equal(new DatabaseInfo("192.168.1.10", 3306, "pressingmanager"), info);
    }
}
