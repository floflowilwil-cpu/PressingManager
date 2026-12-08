using System.Windows;
using System.Windows.Media;
using PressingManager.App.Localization;
using PressingManager.Infrastructure.Data;

namespace PressingManager.App.Views;

/// <summary>
/// Fenêtre affichée au démarrage quand la base MySQL partagée n'est pas configurée ou n'est pas joignable :
/// on y saisit l'adresse du PC serveur du réseau local. « Enregistrer et continuer » teste la connexion avant d'accepter.
/// </summary>
public partial class DatabaseConnectionWindow : Window
{
    public DatabaseConnectionWindow(SharedDatabaseSettings initial, string? problem)
    {
        InitializeComponent();

        TxtHost.Text = initial.Host;
        TxtPort.Text = initial.Port.ToString();
        TxtDatabase.Text = initial.Database;
        TxtUser.Text = initial.Username;
        PasswordBox.Password = initial.Password;
        ChkSsl.IsChecked = initial.UseSsl;

        if (!string.IsNullOrWhiteSpace(problem))
        {
            ShowResult(problem, isError: true);
        }
    }

    /// <summary>Paramètres validés par un test de connexion réussi (null si la fenêtre est fermée sans enregistrer).</summary>
    public SharedDatabaseSettings? Result { get; private set; }

    private SharedDatabaseSettings? ReadForm()
    {
        var host = TxtHost.Text.Trim();
        if (host.Length == 0)
        {
            ShowResult(Loc.Instance["Settings_DbConn_NeedHost"], isError: true);
            return null;
        }

        if (!int.TryParse(TxtPort.Text.Trim(), out var port) || port is < 1 or > 65535)
        {
            ShowResult(Loc.Instance["Settings_DbConn_InvalidPort"], isError: true);
            return null;
        }

        var database = TxtDatabase.Text.Trim();
        var user = TxtUser.Text.Trim();
        if (database.Length == 0 || user.Length == 0)
        {
            ShowResult(Loc.Instance["Settings_DbConn_NeedFields"], isError: true);
            return null;
        }

        return new SharedDatabaseSettings(host, port, database, user, PasswordBox.Password, ChkSsl.IsChecked == true);
    }

    private async void BtnTest_Click(object sender, RoutedEventArgs e)
    {
        if (ReadForm() is not { } settings)
        {
            return;
        }

        await TestAsync(settings, closeOnSuccess: false);
    }

    private async void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        if (ReadForm() is not { } settings)
        {
            return;
        }

        await TestAsync(settings, closeOnSuccess: true);
    }

    private async Task TestAsync(SharedDatabaseSettings settings, bool closeOnSuccess)
    {
        SetBusy(true);
        ShowResult(Loc.Instance["Settings_DbConn_Testing"], isError: false);

        var result = await SharedDatabaseConnection.TestAsync(settings);

        if (!result.Success)
        {
            ShowResult(Loc.Instance.Format("Settings_DbConn_TestFail", result.Detail), isError: true);
            SetBusy(false);
            return;
        }

        ShowResult(Loc.Instance.Format("Settings_DbConn_TestOk", result.Detail), isError: false);

        if (closeOnSuccess)
        {
            Result = settings;
            DialogResult = true;
            return;
        }

        SetBusy(false);
    }

    private void BtnQuit_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void SetBusy(bool busy)
    {
        BtnTest.IsEnabled = !busy;
        BtnSave.IsEnabled = !busy;
    }

    private void ShowResult(string text, bool isError)
    {
        TxtResult.Text = text;
        TxtResult.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xC5, 0x30, 0x30) : Color.FromRgb(0x2F, 0x85, 0x5A));
        TxtResult.Visibility = Visibility.Visible;
    }
}
