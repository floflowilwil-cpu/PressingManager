using Microsoft.EntityFrameworkCore;
using PressingManager.Core.Entities;

namespace PressingManager.Infrastructure.Data;

/// <summary>
/// Contexte unique de l'application. Les configurations sont chargees automatiquement depuis
/// le dossier Configurations : chaque membre ajoute ses DbSet ici et sa configuration dans son propre fichier.
/// </summary>
public class PressingDbContext : DbContext
{
    public PressingDbContext(DbContextOptions<PressingDbContext> options) : base(options)
    {
    }

    // Module authentification (Personne 5)
    public DbSet<User> Users => Set<User>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Module clients et commandes (Personne 2)
    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    // Module paiements, caisse et depenses (Personne 4)
    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<CashSession> CashSessions => Set<CashSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PressingDbContext).Assembly);
    }

    /// <summary>
    /// MySQL exige une precision pour les decimaux : 18 chiffres dont 2 decimales par defaut (montants en FCFA).
    /// Les configurations qui precisent autre chose (par exemple 18,3 pour les quantites de stock) restent prioritaires.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }
        // Module traitement, services, tarifs et stocks (Personne 3)
    public DbSet<Service> Services => Set<Service>();

    public DbSet<ServicePrice> ServicePrices => Set<ServicePrice>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
}
