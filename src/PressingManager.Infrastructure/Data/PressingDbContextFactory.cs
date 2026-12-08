using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PressingManager.Infrastructure.Data;

/// <summary>
/// Utilise uniquement par les outils EF (dotnet ef migrations add / database update).
/// La chaine de connexion vient de la variable d'environnement ConnectionStrings__Pressing ;
/// a defaut, on vise le MySQL local de XAMPP (utilisateur root sans mot de passe).
/// </summary>
public class PressingDbContextFactory
    : IDesignTimeDbContextFactory<PressingDbContext>
{
    public PressingDbContext CreateDbContext(string[] args)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Pressing")
            ?? "Server=localhost;Port=3306;Database=pressingmanager;User ID=root;Password=";

        // Version fixe (MariaDB 10.4 = XAMPP) : les outils EF n'ont pas besoin de se connecter pour generer une migration.
        var optionsBuilder = new DbContextOptionsBuilder<PressingDbContext>();
        optionsBuilder.UseMySql(connectionString, new MariaDbServerVersion(new Version(10, 4, 0)));

        return new PressingDbContext(optionsBuilder.Options);
    }
}
