using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PressingManager.App.Localization;
using PressingManager.App.Services;
using PressingManager.Core.Common;
using PressingManager.Core.Enums;
using PressingManager.Core.Interfaces;

namespace PressingManager.App.Views;

/// <summary>
/// Onglet Paramètres : compte de l'utilisateur connecté, langue, thème clair/sombre,
/// changement de mot de passe et déconnexion.
/// </summary>
public partial class SettingsView : UserControl
{
    private readonly ICurrentUserContext _session;
    private readonly IUserService _users;
    private readonly IAuthService _auth;
    private readonly IBackupService _backup;

    public SettingsView(
        ICurrentUserContext session,
        IUserService users,
        IAuthService auth,
        IBackupService backup)
    {
        InitializeComponent();

        _session = session;
        _users = users;
        _auth = auth;
        _backup = backup;

        Loc.Instance.LanguageChanged += (_, _) => Refresh();
        ThemeService.Instance.ThemeChanged += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>À appeler à chaque ouverture de l'onglet.</summary>
    public Task RefreshAsync()
    {
        Refresh();
        return Task.CompletedTask;
    }

    private void Refresh()
    {
        var user = _session.CurrentUser;
        TxtFullName.Text = user?.FullName ?? "—";
        TxtUsername.Text = user?.Username ?? "—";
        TxtRole.Text = user is null ? "—" : Loc.Instance.Role(user.Role);

        ChipFrench.IsChecked = !Loc.Instance.IsEnglish;
        ChipEnglish.IsChecked = Loc.Instance.IsEnglish;

        // Sauvegarde : réservée aux administrateurs.
        BackupCard.Visibility = _session.HasPermission(Permission.ManageUsers) ? Visibility.Visible : Visibility.Collapsed;
        BtnRestore.Visibility = _backup.SupportsRestore ? Visibility.Visible : Visibility.Collapsed;
        TxtBackupHint.Text = Loc.Instance[_backup.SupportsRestore ? "Settings_BackupHintLocal" : "Settings_BackupHintServer"];

        var isLocalDb = _backup.SupportsRestore;
        TxtDatabase.Text = Loc.Instance[isLocalDb ? "Settings_DbLocal" : "Settings_DbShared"];
        TxtDatabase.Foreground = new SolidColorBrush(isLocalDb ? Color.FromRgb(0xD9, 0x77, 0x06) : Color.FromRgb(0x2F, 0x85, 0x5A));

        ChipThemeLight.IsChecked = !ThemeService.Instance.IsDark;
        ChipThemeDark.IsChecked = ThemeService.Instance.IsDark;
    }

    private async void BtnBackup_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Loc.Instance["Settings_BackupPick"] };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var path = await _backup.CreateBackupAsync(dialog.FolderName);
            ShowBackupResult(Loc.Instance.Format("Settings_BackupDone", path), isError: false);
        }
        catch (Exception ex) when (ex is BusinessRuleException or IOException or UnauthorizedAccessException
                                       or System.Data.Common.DbException or InvalidOperationException)
        {
            ShowBackupResult(ex.Message, isError: true);
        }
    }

    private void BtnRestore_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.Instance["Settings_RestorePick"],
            Filter = "SQLite (*.db)|*.db"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var confirm = MessageBox.Show(
            Window.GetWindow(this),
            Loc.Instance["Settings_RestoreConfirm"],
            Loc.Instance["Settings_RestoreBtn"],
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _backup.ScheduleRestore(dialog.FileName);
            ShowBackupResult(Loc.Instance["Settings_RestoreScheduled"], isError: false);
        }
        catch (Exception ex) when (ex is BusinessRuleException or IOException or UnauthorizedAccessException)
        {
            ShowBackupResult(ex.Message, isError: true);
        }
    }

    private void ShowBackupResult(string text, bool isError)
    {
        TxtBackupResult.Text = text;
        TxtBackupResult.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xC5, 0x30, 0x30) : Color.FromRgb(0x2F, 0x85, 0x5A));
        TxtBackupResult.Visibility = Visibility.Visible;
    }

    private void ChipFrench_Click(object sender, RoutedEventArgs e) => Loc.Instance.SetLanguage(AppLanguage.Fr);

    private void ChipEnglish_Click(object sender, RoutedEventArgs e) => Loc.Instance.SetLanguage(AppLanguage.En);

    private void ChipThemeLight_Click(object sender, RoutedEventArgs e) => ThemeService.Instance.SetTheme(AppTheme.Light);

    private void ChipThemeDark_Click(object sender, RoutedEventArgs e) => ThemeService.Instance.SetTheme(AppTheme.Dark);

    private async void BtnChangePassword_Click(object sender, RoutedEventArgs e)
    {
        var current = CurrentPasswordBox.Password;
        var next = NewPasswordBox.Password;
        var confirm = ConfirmPasswordBox.Password;

        if (current.Length == 0 || next.Length == 0 || confirm.Length == 0)
        {
            ShowPasswordMessage(Loc.Instance["Settings_PasswordFill"], true);
            return;
        }

        if (next != confirm)
        {
            ShowPasswordMessage(Loc.Instance["Settings_PasswordMismatch"], true);
            return;
        }

        try
        {
            await _users.ChangeOwnPasswordAsync(current, next);

            CurrentPasswordBox.Clear();
            NewPasswordBox.Clear();
            ConfirmPasswordBox.Clear();
            ShowPasswordMessage(Loc.Instance["Settings_PasswordChanged"], false);
        }
        catch (Exception ex) when (ex is BusinessRuleException or PermissionDeniedException)
        {
            ShowPasswordMessage(ex.Message, true);
        }
        catch (Exception ex)
        {
            ShowPasswordMessage(Loc.Instance.Format("Common_Unexpected", ex.Message), true);
        }
    }

    private void ShowPasswordMessage(string text, bool isError)
    {
        TxtPasswordMessage.Text = text;
        TxtPasswordMessage.Foreground = new SolidColorBrush(isError ? Color.FromRgb(192, 57, 43) : Color.FromRgb(30, 132, 73));
    }

    /// <summary>Se déconnecte puis relance l'application sur l'écran de connexion.</summary>
    private async void BtnLogout_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            Loc.Instance["Settings_LogoutConfirm"],
            "Pressing Manager",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await _auth.LogoutAsync();
        }
        catch (Exception)
        {
            // La déconnexion ne doit jamais bloquer : on relance quand même.
        }

        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            var info = new ProcessStartInfo(exe) { UseShellExecute = true };

            // Lancé avec « dotnet PressingManager.App.dll » : il faut redonner la DLL à dotnet.
            if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                info.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
            }

            Process.Start(info);
        }

        Application.Current.Shutdown();
    }
}
