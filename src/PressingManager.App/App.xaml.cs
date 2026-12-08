
using System;
using System.IO;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using PressingManager.App.Localization;
using PressingManager.App.Services;
using PressingManager.App.ViewModels;
using PressingManager.App.Views;
using PressingManager.Core.Interfaces;
using PressingManager.Infrastructure;
using PressingManager.Infrastructure.Data;
using PressingManager.Infrastructure.Data.Seed;

namespace PressingManager.App;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Charger la langue mémorisée avant l'affichage de la première fenêtre.
        Loc.Instance.LoadSaved();
        ThemeService.Instance.LoadSaved();

        // La fenêtre de connexion à la base peut s'afficher avant la fenêtre principale :
        // l'application ne doit pas se fermer quand elle se ferme.
        var normalShutdownMode = ShutdownMode;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        try
        {
            var configuration = BuildConfiguration();

            // Base MySQL (XAMPP) partagée sur le PC serveur du réseau local : vérifiée avant de démarrer.
            var connectionString = EnsureDatabaseConnection(configuration);
            if (connectionString is null)
            {
                Shutdown();
                return;
            }

            var services = new ServiceCollection();

            services.AddPressingInfrastructure(connectionString);

            // Service de langue partagé dans toute l'application.
            services.AddSingleton<LanguageService>();

            services.AddTransient<LoginViewModel>();
            services.AddTransient<PaymentManagementViewModel>();
            services.AddTransient<PaymentManagementView>();
            services.AddTransient<ReportsViewModel>();
            services.AddTransient<ReportsView>();
            services.AddTransient<UserManagementViewModel>();
            services.AddTransient<UserManagementView>();
            services.AddTransient<AuditLogView>();
            services.AddTransient<OrderProcessingViewModel>();
            services.AddTransient<OrderProcessingView>();
            services.AddTransient<ServiceCatalogViewModel>();
            services.AddTransient<ServiceCatalogView>();
            services.AddTransient<StockViewModel>();
            services.AddTransient<StockView>();
            services.AddTransient<CustomerManagementView>();
            services.AddTransient<SettingsView>();
            services.AddTransient<ForgotPasswordWindow>();
            services.AddTransient<MainWindow>();
            services.AddTransient<DashboardWindow>();

            _serviceProvider = services.BuildServiceProvider();

            using (var db = _serviceProvider
                .GetRequiredService<IDbContextFactory<PressingDbContext>>()
                .CreateDbContext())
            {
                InitializeSchema(db);

                // Création des comptes de départ.
                bool seedUsers =
                    !bool.TryParse(configuration["SeedDemoUsers"], out var flag)
                    || flag;

                if (seedUsers)
                {
                    UserSeed.Seed(
                        db,
                        _serviceProvider.GetRequiredService<IPasswordHasher>());
                }

#if DEBUG
                // Données de démonstration pour les traitements et les stocks.
                ProcessingSeed.Seed(db);
#endif
            }

            var mainWindow =
                _serviceProvider.GetRequiredService<MainWindow>();

            mainWindow.Show();
            MainWindow = mainWindow;
            ShutdownMode = normalShutdownMode;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Impossible de démarrer Pressing Manager :\n{ex.Message}",
                "Erreur de démarrage",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// Configuration : appsettings.json &lt; appsettings.local.json
    /// &lt; fichier de connexion de ce PC (Paramètres &gt; Connexion à la base) &lt; variables d'environnement.
    /// </summary>
    private static IConfigurationRoot BuildConfiguration()
    {
        var userSettingsDirectory = Path.GetDirectoryName(UserConnectionFile.FilePath)!;
        Directory.CreateDirectory(userSettingsDirectory);

        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.local.json", optional: true)
            .AddJsonFile(
                new PhysicalFileProvider(userSettingsDirectory),
                Path.GetFileName(UserConnectionFile.FilePath),
                optional: true,
                reloadOnChange: false)
            .AddEnvironmentVariables()
            .Build();
    }

    /// <summary>
    /// Renvoie une chaîne de connexion MySQL qui répond. Si rien n'est configuré, ou si le serveur est
    /// injoignable, la fenêtre de connexion s'affiche pour corriger l'adresse. Renvoie null si l'utilisateur quitte.
    /// </summary>
    private static string? EnsureDatabaseConnection(IConfiguration configuration)
    {
        var configured = configuration.GetConnectionString("Pressing");
        string? problem = null;

        while (true)
        {
            var settings = IsUsable(configured) ? SharedDatabaseConnection.TryParse(configured) : null;

            if (settings is not null)
            {
                // Task.Run : pas de blocage du thread d'interface pendant le test.
                var test = Task.Run(() => SharedDatabaseConnection.TestAsync(settings)).GetAwaiter().GetResult();
                if (test.Success)
                {
                    return SharedDatabaseConnection.BuildConnectionString(settings);
                }

                problem = Loc.Instance.Format("Settings_DbConn_TestFail", test.Detail);
            }

            var window = new DatabaseConnectionWindow(settings ?? Prefill(configured), problem);
            if (window.ShowDialog() != true || window.Result is not { } chosen)
            {
                return null;
            }

            configured = SharedDatabaseConnection.BuildConnectionString(chosen);
            UserConnectionFile.Save(configured);
            problem = null;
        }
    }

    /// <summary>Une chaîne est utilisable si elle existe et si le mot de passe d'exemple a été remplacé.</summary>
    private static bool IsUsable(string? connectionString) =>
        !string.IsNullOrWhiteSpace(connectionString)
        && !connectionString.Contains("CHANGE_ME", StringComparison.Ordinal);

    private static SharedDatabaseSettings Prefill(string? connectionString)
    {
        var parsed = SharedDatabaseConnection.TryParse(connectionString) ?? SharedDatabaseSettings.Default;
        return parsed.Password == "CHANGE_ME" ? parsed with { Password = string.Empty } : parsed;
    }

    /// <summary>
    /// Crée la base et les tables au premier lancement. Si le projet contient des migrations EF Core (générées pour MySQL),
    /// elles sont appliquées ; sinon les tables sont créées directement à partir du modèle (EnsureCreated).
    /// </summary>
    private static void InitializeSchema(PressingDbContext db)
    {
        if (db.Database.GetMigrations().Any())
        {
            db.Database.Migrate();
        }
        else
        {
            db.Database.EnsureCreated();
        }
    }
}
