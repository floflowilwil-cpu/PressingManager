using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using PressingManager.Core.Interfaces;
using PressingManager.Infrastructure.Data;
using PressingManager.Infrastructure.Repositories;
using PressingManager.Infrastructure.Services;

namespace PressingManager.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Enregistre la base MySQL (XAMPP) partagee entre tous les postes (hebergee sur un PC du reseau local),
    /// ainsi que les services de l'infrastructure. SQLite n'est pas utilise par l'application.
    /// Un IDbContextFactory est utilise (un contexte court par operation), ce qui convient a WPF.
    /// </summary>
    public static IServiceCollection AddPressingInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        if (SharedDatabaseConnection.TryParse(connectionString) is not { } database)
        {
            throw new ArgumentException(
                "La chaîne de connexion doit être une chaîne MySQL valide (Server=...;Database=...;User ID=...;Password=...).",
                nameof(connectionString));
        }

        // La version du serveur (MariaDB de XAMPP, MySQL...) est détectée à la première utilisation de la base.
        var serverVersion = new Lazy<ServerVersion>(() => SharedDatabaseConnection.DetectServerVersion(connectionString));

        services.AddDbContextFactory<PressingDbContext>(options =>
            options.UseMySql(connectionString, serverVersion.Value)
                   .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning)));

        // Serveur utilise, affiche dans Parametres.
        services.AddSingleton(new DatabaseInfo(database.Host, database.Port, database.Database));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher>(_ => new Pbkdf2PasswordHasher());
        services.AddSingleton<ICurrentUserContext, CurrentUserContext>();

        // Module authentification (Personne 5)
        services.AddSingleton<IAuditService, AuditService>();
        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IUserService, UserService>();
        services.AddSingleton<IReportService, ReportService>();
        services.AddSingleton<IReportExportService, ReportExportService>();
        services.AddSingleton<IDashboardService, DashboardService>();
        services.AddSingleton<IBackupService, BackupService>();

        // Module clients et commandes (Personne 2)
        services.AddSingleton<ICustomerService, CustomerService>();
        services.AddSingleton<IOrderService, OrderService>();

        // Module paiements, caisse et depenses (Personne 4)
        services.AddSingleton<IOrderBillingInfoProvider, EfOrderBillingInfoProvider>();
        services.AddSingleton<IPaymentService, PaymentService>();
        services.AddSingleton<IExpenseService, ExpenseService>();
        services.AddSingleton<ICashService, CashService>();

        // Module traitement, services, tarifs et stocks (Personne 3)
        services.AddProcessingAndInventoryServices();

        // Integrations e-mail & passerelle Mobile Money
        services.AddSingleton<IIntegrationSettingsStore, JsonIntegrationSettingsStore>();
        services.AddSingleton<IEmailNotificationService, SmtpEmailNotificationService>();
        services.AddSingleton<IMobileMoneyGateway, CampayMobileMoneyGateway>();

        return services;
    }
}
