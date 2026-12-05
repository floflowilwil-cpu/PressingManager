using System.Data.Common;
using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PressingManager.Core.Common;
using PressingManager.Core.Enums;
using PressingManager.Core.Interfaces;
using PressingManager.Infrastructure.Data;

namespace PressingManager.Infrastructure.Services;

public sealed class BackupService : IBackupService
{
    /// <summary>Fichier déposé à côté de la base locale ; l'application le remet en place au démarrage.</summary>
    public static string PendingRestorePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PressingManager",
        "restore-pending.db");

    private readonly IDbContextFactory<PressingDbContext> _dbFactory;
    private readonly ICurrentUserContext _session;
    private readonly TimeProvider _time;

    public BackupService(
        IDbContextFactory<PressingDbContext> dbFactory,
        ICurrentUserContext session,
        TimeProvider time)
    {
        _dbFactory = dbFactory ?? throw new ArgumentNullException(nameof(dbFactory));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _time = time ?? throw new ArgumentNullException(nameof(time));

        using var db = _dbFactory.CreateDbContext();
        SupportsRestore = db.Database.IsSqlite();
    }

    public bool SupportsRestore { get; }

    public async Task<string> CreateBackupAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        _session.Require(Permission.ManageUsers);
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);

        Directory.CreateDirectory(folderPath);
        var stamp = _time.GetLocalNow().ToString("yyyyMMdd-HHmmss");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        try
        {
            return SupportsRestore
                ? await BackupSqliteAsync(connection, folderPath, stamp, cancellationToken)
                : await ExportServerDatabaseAsync(db, connection, folderPath, stamp, cancellationToken);
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    public void ScheduleRestore(string backupFilePath)
    {
        _session.Require(Permission.ManageUsers);

        if (!SupportsRestore)
        {
            throw new BusinessRuleException(
                "La restauration depuis l'application n'est possible qu'avec la base locale (SQLite).");
        }

        if (!File.Exists(backupFilePath))
        {
            throw new BusinessRuleException("Le fichier de sauvegarde est introuvable.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(PendingRestorePath)!);
        File.Copy(backupFilePath, PendingRestorePath, overwrite: true);
    }

    private static async Task<string> BackupSqliteAsync(
        DbConnection connection, string folder, string stamp, CancellationToken ct)
    {
        var target = Path.Combine(folder, $"pressing-sauvegarde-{stamp}.db");

        await using var command = connection.CreateCommand();
        command.CommandText = $"VACUUM INTO '{target.Replace("'", "''")}'";
        await command.ExecuteNonQueryAsync(ct);

        return target;
    }

    private static async Task<string> ExportServerDatabaseAsync(
        PressingDbContext db, DbConnection connection, string folder, string stamp, CancellationToken ct)
    {
        var target = Path.Combine(folder, $"pressing-export-{stamp}.zip");

        var tables = db.Model.GetEntityTypes()
            .Select(e => (Name: e.GetTableName(), Schema: e.GetSchema()))
            .Where(t => !string.IsNullOrEmpty(t.Name))
            .Distinct()
            .ToList();

        await using var file = File.Create(target);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);

        foreach (var (name, schema) in tables)
        {
            var qualified = string.IsNullOrEmpty(schema)
                ? Quote(name!)
                : $"{Quote(schema)}.{Quote(name!)}";

            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT row_to_json(t)::text FROM {qualified} t";

            var entry = zip.CreateEntry($"{name}.jsonl", CompressionLevel.Optimal);
            await using var stream = entry.Open();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));

            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                await writer.WriteLineAsync(reader.GetString(0));
            }
        }

        return target;

        static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
    }
}
