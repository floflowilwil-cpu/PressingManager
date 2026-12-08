using System.Text.Json;

namespace PressingManager.Infrastructure.Data;

/// <summary>
/// Fichier de connexion propre à ce PC : <c>%LocalAppData%\PressingManager\appsettings.user.json</c>.
/// Il est lu après appsettings.local.json et remplace donc la chaîne qui s'y trouve ; il survit aux mises à jour.
/// Écrit depuis Paramètres &gt; « Connexion à la base partagée » ou depuis la fenêtre affichée au démarrage.
/// </summary>
public static class UserConnectionFile
{
    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PressingManager",
        "appsettings.user.json");

    /// <summary>Chaîne de connexion enregistrée, ou null s'il n'y a pas de fichier.</summary>
    public static string? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(FilePath));
            return document.RootElement.TryGetProperty("ConnectionStrings", out var strings)
                   && strings.TryGetProperty("Pressing", out var value)
                ? value.GetString()
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public static void Save(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var json = JsonSerializer.Serialize(
            new { ConnectionStrings = new { Pressing = connectionString } },
            new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(FilePath, json);
    }
}
