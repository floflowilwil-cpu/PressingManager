namespace PressingManager.Core.Interfaces;

/// <summary>
/// Sauvegarde des données (réservée aux administrateurs, permission ManageUsers).
/// Exporte toutes les tables de la base MySQL dans un zip (archive / audit, une table par fichier JSON).
/// Pour une copie complète restaurable de la base, utiliser phpMyAdmin (Exporter) ou mysqldump :
/// voir docs/BASE-PARTAGEE-RESEAU-LOCAL.md.
/// </summary>
public interface IBackupService
{
    /// <summary>Crée l'export dans le dossier donné et renvoie le chemin complet du fichier créé.</summary>
    Task<string> CreateBackupAsync(string folderPath, CancellationToken cancellationToken = default);
}
