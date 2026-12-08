using System.Data.Common;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PressingManager.Core.Common;
using PressingManager.Core.Enums;
using PressingManager.Core.Interfaces;
using PressingManager.Infrastructure.Data;

namespace PressingManager.Infrastructure.Services;

public sealed class BackupService : IBackupService
{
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
    }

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
            return await ExportServerDatabaseAsync(db, connection, folderPath, stamp, cancellationToken);
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task<string> ExportServerDatabaseAsync(
        PressingDbContext db, DbConnection connection, string folder, string stamp, CancellationToken ct)
    {
        var target = Path.Combine(folder, $"pressing-export-{stamp}.zip");

        var tables = db.Model.GetEntityTypes()
            .Select(e => e.GetTableName())
            .Where(name => !string.IsNullOrEmpty(name))
            .Distinct()
            .ToList();

        await using var file = File.Create(target);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);

        foreach (var name in tables)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM {Quote(name!)}";

            var entry = zip.CreateEntry($"{name}.jsonl", CompressionLevel.Optimal);
            await using var stream = entry.Open();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));

            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                // Une ligne = un objet JSON {colonne: valeur}.
                var row = new Dictionary<string, object?>(reader.FieldCount);
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    var value = reader.GetValue(i);
                    row[reader.GetName(i)] = value switch
                    {
                        DBNull => null,
                        byte[] bytes => Convert.ToBase64String(bytes),
                        _ => value
                    };
                }

                await writer.WriteLineAsync(JsonSerializer.Serialize(row));
            }
        }

        return target;

        static string Quote(string identifier) => "`" + identifier.Replace("`", "``") + "`";
    }
}
