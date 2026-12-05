namespace PressingManager.Core.Interfaces;

/// <summary>
/// Sauvegarde des données (réservée aux administrateurs, permission ManageUsers).
/// Base locale SQLite : copie complète restaurable. Base PostgreSQL (Supabase...) : export JSON de toutes
/// les tables dans un zip (archive / audit) ; la restauration d'une base serveur se fait côté serveur.
/// </summary>
public interface IBackupService
{
    /// <summary>True si la base est un fichier local SQLite (restauration possible depuis l'application).</summary>
    bool SupportsRestore { get; }

    /// <summary>Crée la sauvegarde dans le dossier donné et renvoie le chemin complet du fichier créé.</summary>
    Task<string> CreateBackupAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Programme la restauration d'un fichier de sauvegarde SQLite : elle est appliquée au prochain
    /// démarrage de l'application (avant l'ouverture de la base).
    /// </summary>
    void ScheduleRestore(string backupFilePath);
}
