using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace PressingManager.Infrastructure.Data;

/// <summary>Paramètres de la base MySQL (XAMPP) partagée sur le réseau local.</summary>
public sealed record SharedDatabaseSettings(
    string Host,
    int Port,
    string Database,
    string Username,
    string Password,
    bool UseSsl)
{
    /// <summary>Valeurs proposées par défaut (sans hôte ni mot de passe) : MySQL sur le port 3306, compte « pressing ».</summary>
    public static SharedDatabaseSettings Default { get; } = new(string.Empty, 3306, "pressingmanager", "pressing", string.Empty, false);
}

/// <summary>Serveur et base utilisés par l'application (affichés dans Paramètres).</summary>
public sealed record DatabaseInfo(string Host, int Port, string Database);

/// <summary>Résultat d'un test de connexion : succès (avec la version du serveur) ou message d'erreur.</summary>
public sealed record DatabaseTestResult(bool Success, string Detail);

/// <summary>
/// Construit, relit et teste la chaîne de connexion de la base partagée (MySQL / MariaDB de XAMPP sur un PC du réseau local).
/// </summary>
public static class SharedDatabaseConnection
{
    public static string BuildConnectionString(SharedDatabaseSettings settings, int? timeoutSeconds = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var builder = new MySqlConnectionStringBuilder
        {
            Server = settings.Host.Trim(),
            Port = (uint)settings.Port,
            Database = settings.Database.Trim(),
            UserID = settings.Username.Trim(),
            Password = settings.Password,
            // Sur un réseau local, le serveur n'a en général pas de certificat : SSL désactivé par défaut.
            SslMode = settings.UseSsl ? MySqlSslMode.Required : MySqlSslMode.None,
            AllowUserVariables = true
        };

        if (timeoutSeconds is { } timeout)
        {
            builder.ConnectionTimeout = (uint)timeout;
        }

        return builder.ConnectionString;
    }

    /// <summary>Relit une chaîne MySQL ; renvoie null si elle est vide ou invalide (par exemple une ancienne chaîne PostgreSQL).</summary>
    public static SharedDatabaseSettings? TryParse(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return null;
        }

        try
        {
            var builder = new MySqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(builder.Server))
            {
                return null;
            }

            var useSsl = builder.SslMode is MySqlSslMode.Required or MySqlSslMode.VerifyCA or MySqlSslMode.VerifyFull;
            return new SharedDatabaseSettings(
                builder.Server,
                (int)builder.Port,
                builder.Database,
                builder.UserID,
                builder.Password,
                useSsl);
        }
        catch (ArgumentException)
        {
            // Chaîne qui n'est pas une chaîne MySQL (mots-clés inconnus).
            return null;
        }
    }

    /// <summary>
    /// Version du serveur (MariaDB de XAMPP, MySQL...) pour le fournisseur EF Core. En cas d'échec de détection,
    /// on suppose la plus ancienne MariaDB livrée avec XAMPP : le SQL généré reste compatible avec les versions récentes.
    /// </summary>
    public static ServerVersion DetectServerVersion(string connectionString)
    {
        try
        {
            return ServerVersion.AutoDetect(connectionString);
        }
        catch (Exception)
        {
            return new MariaDbServerVersion(new Version(10, 4, 0));
        }
    }

    /// <summary>
    /// Vérifie que le serveur répond avec ces paramètres (5 secondes maximum). Si la base n'existe pas encore,
    /// elle est créée quand le compte en a le droit (le compte root de XAMPP, par exemple).
    /// </summary>
    public static async Task<DatabaseTestResult> TestAsync(SharedDatabaseSettings settings, CancellationToken cancellationToken = default)
    {
        try
        {
            // 1) Le serveur répond et le compte est accepté (sans choisir de base).
            await using (var server = new MySqlConnection(
                BuildConnectionString(settings with { Database = string.Empty }, timeoutSeconds: 5)))
            {
                await server.OpenAsync(cancellationToken);

                try
                {
                    // 2) Crée la base si elle n'existe pas encore.
                    await using var create = server.CreateCommand();
                    create.CommandText =
                        $"CREATE DATABASE IF NOT EXISTS {QuoteIdentifier(settings.Database.Trim())} " +
                        "CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci";
                    await create.ExecuteNonQueryAsync(cancellationToken);
                }
                catch (MySqlException)
                {
                    // Droits insuffisants : la base existe peut-être déjà, l'étape suivante le vérifie.
                }
            }

            // 3) Ouvre la base choisie.
            await using var connection = new MySqlConnection(BuildConnectionString(settings, timeoutSeconds: 5));
            await connection.OpenAsync(cancellationToken);
            return new DatabaseTestResult(true, connection.ServerVersion);
        }
        catch (Exception ex) when (ex is MySqlException or SocketException or TimeoutException or InvalidOperationException or ArgumentException)
        {
            return new DatabaseTestResult(false, ex.InnerException?.Message ?? ex.Message);
        }
    }

    private static string QuoteIdentifier(string name) => "`" + name.Replace("`", "``") + "`";
}
