using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PressingManager.App.Localization;
using PressingManager.App.Services;
using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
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
    private bool _emailLoaded;
    private readonly IIntegrationSettingsStore _integrations;
    private readonly IEmailNotificationService _email;

    public SettingsView(
        ICurrentUserContext session,
        IUserService users,
        IAuthService auth,
        IBackupService backup,
        IIntegrationSettingsStore integrations,
        IEmailNotificationService email)
    {
        InitializeComponent();

        _session = session;
        _users = users;
        _auth = auth;
        _backup = backup;
        _integrations = integrations;
        _email = email;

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

        var canConfigureEmail = _session.HasPermission(Permission.ManageUsers);
        EmailCard.Visibility = canConfigureEmail ? Visibility.Visible : Visibility.Collapsed;
        if (canConfigureEmail && !_emailLoaded)
        {
            LoadEmailSettings();
        }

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

    // ---------- E-mail / SMTP ----------

    private void LoadEmailSettings()
    {
        var mail = _integrations.Load().Email;
        ChkEmailEnabled.IsChecked = mail.Enabled;
        TxtSmtpHost.Text = mail.SmtpHost;
        TxtSmtpPort.Text = mail.SmtpPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ChkSmtpSsl.IsChecked = mail.UseSsl;
        TxtSmtpUser.Text = mail.Username;
        TxtSmtpFromName.Text = mail.FromName;
        SmtpPasswordBox.Clear();
        TxtSmtpPasswordHint.Visibility = string.IsNullOrEmpty(mail.Password) ? Visibility.Collapsed : Visibility.Visible;
        _emailLoaded = true;
    }

    /// <summary>Enregistre les paramètres SMTP ; renvoie false (et affiche l'erreur) s'ils sont invalides.</summary>
    private bool TrySaveEmailSettings()
    {
        if (!int.TryParse(TxtSmtpPort.Text.Trim(), out var port) || port is < 1 or > 65535)
        {
            ShowEmailResult(Loc.Instance["Settings_EmailInvalidPort"], isError: true);
            return false;
        }

        var host = TxtSmtpHost.Text.Trim();
        var user = TxtSmtpUser.Text.Trim();
        var enabled = ChkEmailEnabled.IsChecked == true;

        if (enabled && (host.Length == 0 || user.Length == 0))
        {
            ShowEmailResult(Loc.Instance["Settings_EmailNeedFields"], isError: true);
            return false;
        }

        try
        {
            var settings = _integrations.Load();
            var mail = settings.Email;
            mail.Enabled = enabled;
            mail.SmtpHost = host;
            mail.SmtpPort = port;
            mail.UseSsl = ChkSmtpSsl.IsChecked == true;
            mail.Username = user;
            mail.FromAddress = user;
            mail.FromName = string.IsNullOrWhiteSpace(TxtSmtpFromName.Text) ? "Pressing Manager" : TxtSmtpFromName.Text.Trim();

            // Mot de passe laissé vide = on garde celui déjà enregistré.
            if (SmtpPasswordBox.Password.Length > 0)
            {
                mail.Password = SmtpPasswordBox.Password.Replace(" ", string.Empty);
            }

            _integrations.Save(settings);
            SmtpPasswordBox.Clear();
            TxtSmtpPasswordHint.Visibility = string.IsNullOrEmpty(mail.Password) ? Visibility.Collapsed : Visibility.Visible;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowEmailResult(ex.Message, isError: true);
            return false;
        }
    }

    private void BtnEmailSave_Click(object sender, RoutedEventArgs e)
    {
        if (TrySaveEmailSettings())
        {
            ShowEmailResult(Loc.Instance["Settings_EmailSaved"], isError: false);
        }
    }

    private async void BtnEmailTest_Click(object sender, RoutedEventArgs e)
    {
        if (!TrySaveEmailSettings())
        {
            return;
        }

        var recipient = TxtSmtpTestTo.Text.Trim();
        if (recipient.Length == 0)
        {
            recipient = TxtSmtpUser.Text.Trim();
        }

        try
        {
            var result = await _email.SendTestEmailAsync(recipient, Loc.Instance.IsEnglish);
            if (result.SentViaSmtp)
            {
                ShowEmailResult(Loc.Instance.Format("Settings_EmailTestOk", recipient), isError: false);
            }
            else if (result.SavedLocally && result.LocalFilePath is { } path)
            {
                ShowEmailResult(Loc.Instance.Format("Settings_EmailTestLocal", path), isError: true);
            }
            else
            {
                ShowEmailResult(Loc.Instance.Format("Settings_EmailTestFail", result.ErrorMessage ?? "?"), isError: true);
            }
        }
        catch (Exception ex)
        {
            ShowEmailResult(Loc.Instance.Format("Settings_EmailTestFail", ex.Message), isError: true);
        }
    }

    private void ShowEmailResult(string text, bool isError)
    {
        TxtEmailResult.Text = text;
        TxtEmailResult.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xC5, 0x30, 0x30) : Color.FromRgb(0x2F, 0x85, 0x5A));
        TxtEmailResult.Visibility = Visibility.Visible;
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
