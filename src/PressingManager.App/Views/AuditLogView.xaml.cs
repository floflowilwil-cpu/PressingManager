using System.Windows;
using System.Windows.Controls;
using PressingManager.App.Localization;
using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;
using PressingManager.Core.Interfaces;

namespace PressingManager.App.Views;

/// <summary>
/// Journal d'activité : qui a fait quoi et quand (connexions, paiements, statuts, caisse, utilisateurs...).
/// Réservé aux utilisateurs ayant le droit ViewAuditLog (les 500 dernières actions).
/// </summary>
public partial class AuditLogView : UserControl
{
    private const int MaxRows = 500;

    private readonly IAuditService _audit;
    private readonly ICurrentUserContext _session;
    private List<AuditRow> _all = new();

    public sealed record AuditRow(string DateText, string UserText, string Action, string EntityText, string Details);

    public AuditLogView(IAuditService audit, ICurrentUserContext session)
    {
        InitializeComponent();
        _audit = audit;
        _session = session;
    }

    /// <summary>À appeler à chaque ouverture de l'onglet.</summary>
    public async Task RefreshAsync()
    {
        if (!_session.HasPermission(Permission.ViewAuditLog))
        {
            return;
        }

        try
        {
            var logs = await _audit.GetRecentAsync(MaxRows);
            _all = logs.Select(ToRow).ToList();
            ApplyFilter();
        }
        catch (Exception ex) when (ex is BusinessRuleException or InvalidOperationException or System.Data.Common.DbException)
        {
            TxtCount.Text = ex.Message;
        }
    }

    private static AuditRow ToRow(AuditLogDto log) => new(
        log.CreatedAt.ToLocalTime().ToString(Loc.Instance.IsEnglish ? "MM/dd/yyyy HH:mm" : "dd/MM/yyyy HH:mm"),
        log.UserName ?? "—",
        log.Action,
        string.IsNullOrEmpty(log.EntityName) ? "—" : $"{log.EntityName} {log.EntityId}".Trim(),
        log.Details ?? string.Empty);

    private void ApplyFilter()
    {
        var search = SearchBox.Text.Trim();
        var rows = search.Length == 0
            ? _all
            : _all.Where(r =>
                    r.UserText.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || r.Action.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || r.EntityText.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || r.Details.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || r.DateText.Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList();

        LogGrid.ItemsSource = rows;
        TxtCount.Text = Loc.Instance.Format("Audit_Count", rows.Count, _all.Count);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAsync();
}
