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
using PressingManager.Infrastructure.Data;
using PressingManager.Infrastructure.Services;

namespace PressingManager.App.Views;

/// <summary>Une ligne de la liste des derniers e-mails archivés (.eml).</summary>
public sealed record EmlFileRow(string FullPath, string Name, string ModifiedText);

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
    private bool _momoLoaded;
    private bool _dbLoaded;
    private string _storedDbPassword = string.Empty;
    private readonly IIntegrationSettingsStore _integrations;
    private readonly IEmailNotificationService _email;
    private readonly DatabaseInfo _databaseInfo;

    public SettingsView(
        ICurrentUserContext session,
        IUserService users,
        IAuthService auth,
        IBackupService backup,
        IIntegrationSettingsStore integrations,
        IEmailNotificationService email,
        DatabaseInfo databaseInfo)
    {
        InitializeComponent();

        _session = session;
        _users = users;
        _auth = auth;
        _backup = backup;
        _integrations = integrations;
        _email = email;
        _databaseInfo = databaseInfo;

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

        // Sauvegarde, e-mail, Mobile Money et archive .eml : réservés aux administrateurs.
        // ArrangeCards répartit les cartes dans les deux colonnes pour qu'elles finissent à la même hauteur.
        var isAdmin = _session.HasPermission(Permission.ManageUsers);
        ArrangeCards(isAdmin);
        TxtBackupHint.Text = Loc.Instance["Settings_BackupHintServer"];

        // Base MySQL partagée (XAMPP sur le réseau local) : on affiche le serveur réellement utilisé.
        TxtDatabase.Text = Loc.Instance["Settings_DbShared"];
        TxtDatabase.Foreground = new SolidColorBrush(Color.FromRgb(0x2F, 0x85, 0x5A));
        TxtDatabaseServer.Text = Loc.Instance.Format(
            "Settings_DbServer", _databaseInfo.Host, _databaseInfo.Port, _databaseInfo.Database);

        if (isAdmin)
        {
            if (!_emailLoaded)
            {
                LoadEmailSettings();
            }

            if (!_momoLoaded)
            {
                LoadMobileMoneySettings();
            }

            if (!_dbLoaded)
            {
                LoadDatabaseSettings();
            }

            RefreshEmlFolder();
        }

        ChipThemeLight.IsChecked = !ThemeService.Instance.IsDark;
        ChipThemeDark.IsChecked = ThemeService.Instance.IsDark;
    }

    // ---------- Répartition des cartes (aucun vide en bas d'une colonne) ----------

    /// <summary>
    /// Place les cartes dans les deux colonnes selon le rôle. La dernière carte de chaque colonne
    /// remplit l'espace restant (DockPanel), donc les deux colonnes se terminent à la même hauteur.
    /// </summary>
    private void ArrangeCards(bool isAdmin)
    {
        Border[] left;
        Border[] right;

        if (isAdmin)
        {
            left = [AccountCard, PasswordCard, LanguageCard, ThemeCard, DatabaseCard, DbConfigCard, SessionCard];
            right = [EmailCard, MomoCard, BackupCard, EmlCard];
        }
        else
        {
            left = [AccountCard, LanguageCard, ThemeCard];
            right = [PasswordCard, SessionCard, DatabaseCard];
        }

        LeftColumn.Children.Clear();
        RightColumn.Children.Clear();

        PlaceCards(LeftColumn, left);
        PlaceCards(RightColumn, right);

        // Cartes réservées aux administrateurs : masquées (et absentes des colonnes) pour les autres rôles.
        foreach (var card in new[] { BackupCard, EmailCard, MomoCard, EmlCard, DbConfigCard })
        {
            if (!left.Contains(card) && !right.Contains(card))
            {
                card.Visibility = Visibility.Collapsed;
            }
        }
    }

    private static void PlaceCards(DockPanel column, Border[] cards)
    {
        for (var i = 0; i < cards.Length; i++)
        {
            var card = cards[i];
            card.Visibility = Visibility.Visible;
            card.Margin = new Thickness(0, i == 0 ? 0 : 16, 0, 0);
            DockPanel.SetDock(card, Dock.Top);
            column.Children.Add(card);
        }
    }

    // ---------- Mobile Money (MTN / Orange via Campay) ----------

    private void LoadMobileMoneySettings()
    {
        var momo = _integrations.Load().MobileMoney;
        var isCampay = string.Equals(momo.Provider, "Campay", StringComparison.OrdinalIgnoreCase);

        ChipMomoCampay.IsChecked = isCampay;
        ChipMomoSimulation.IsChecked = !isCampay;
        TxtMomoBaseUrl.Text = momo.BaseUrl;
        TxtMomoApiToken.Text = momo.ApiToken;
        TxtMomoUsername.Text = momo.Username;
        MomoPasswordBox.Clear();
        TxtMomoPasswordHint.Visibility = string.IsNullOrEmpty(momo.Password) ? Visibility.Collapsed : Visibility.Visible;
        _momoLoaded = true;
    }

    private void BtnMomoSave_Click(object sender, RoutedEventArgs e)
    {
        var useCampay = ChipMomoCampay.IsChecked == true;

        var baseUrl = TxtMomoBaseUrl.Text.Trim();
        if (baseUrl.Length == 0)
        {
            baseUrl = "https://demo.campay.net/api";
        }

        var validUrl = Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
                       && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
        if (!validUrl)
        {
            ShowMomoResult(Loc.Instance["Settings_MomoInvalidUrl"], isError: true);
            return;
        }

        try
        {
            var settings = _integrations.Load();
            var momo = settings.MobileMoney;

            var token = TxtMomoApiToken.Text.Trim();
            var username = TxtMomoUsername.Text.Trim();

            // Mot de passe laissé vide = on garde celui déjà enregistré.
            var password = MomoPasswordBox.Password.Length > 0 ? MomoPasswordBox.Password : momo.Password;

            if (useCampay && token.Length == 0 && (username.Length == 0 || password.Length == 0))
            {
                ShowMomoResult(Loc.Instance["Settings_MomoNeedCreds"], isError: true);
                return;
            }

            momo.Provider = useCampay ? "Campay" : "Simulation";
            momo.BaseUrl = baseUrl;
            momo.ApiToken = token;
            momo.Username = username;
            momo.Password = password;

            _integrations.Save(settings);

            TxtMomoBaseUrl.Text = baseUrl;
            MomoPasswordBox.Clear();
            TxtMomoPasswordHint.Visibility = string.IsNullOrEmpty(password) ? Visibility.Collapsed : Visibility.Visible;
            ShowMomoResult(Loc.Instance["Settings_Momo_Saved"], isError: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMomoResult(ex.Message, isError: true);
        }
    }

    private void ShowMomoResult(string text, bool isError)
    {
        TxtMomoResult.Text = text;
        TxtMomoResult.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xC5, 0x30, 0x30) : Color.FromRgb(0x2F, 0x85, 0x5A));
        TxtMomoResult.Visibility = Visibility.Visible;
    }

    // ---------- Connexion à la base partagée (MySQL / XAMPP sur le réseau local) ----------

    private void LoadDatabaseSettings()
    {
        var saved = SharedDatabaseConnection.TryParse(UserConnectionFile.Load()) ?? SharedDatabaseSettings.Default;

        TxtDbHost.Text = saved.Host;
        TxtDbPort.Text = saved.Port.ToString();
        TxtDbName.Text = saved.Database;
        TxtDbUser.Text = saved.Username;
        ChkDbSsl.IsChecked = saved.UseSsl;
        DbPasswordBox.Clear();
        _storedDbPassword = saved.Password;
        TxtDbPasswordHint.Visibility = saved.Password.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _dbLoaded = true;
    }

    /// <summary>Lit le formulaire ; en cas d'erreur, affiche le message et renvoie null.</summary>
    private SharedDatabaseSettings? ReadDatabaseForm()
    {
        var host = TxtDbHost.Text.Trim();
        if (host.Length == 0)
        {
            ShowDbResult(Loc.Instance["Settings_DbConn_NeedHost"], isError: true);
            return null;
        }

        if (!int.TryParse(TxtDbPort.Text.Trim(), out var port) || port is < 1 or > 65535)
        {
            ShowDbResult(Loc.Instance["Settings_DbConn_InvalidPort"], isError: true);
            return null;
        }

        var database = TxtDbName.Text.Trim();
        var user = TxtDbUser.Text.Trim();
        if (database.Length == 0 || user.Length == 0)
        {
            ShowDbResult(Loc.Instance["Settings_DbConn_NeedFields"], isError: true);
            return null;
        }

        // Mot de passe laissé vide = on garde celui déjà enregistré.
        var password = DbPasswordBox.Password.Length > 0 ? DbPasswordBox.Password : _storedDbPassword;
        return new SharedDatabaseSettings(host, port, database, user, password, ChkDbSsl.IsChecked == true);
    }

    private async void BtnDbTest_Click(object sender, RoutedEventArgs e)
    {
        if (ReadDatabaseForm() is not { } settings)
        {
            return;
        }

        BtnDbTest.IsEnabled = false;
        ShowDbResult(Loc.Instance["Settings_DbConn_Testing"], isError: false);

        try
        {
            var result = await SharedDatabaseConnection.TestAsync(settings);
            ShowDbResult(
                result.Success
                    ? Loc.Instance.Format("Settings_DbConn_TestOk", result.Detail)
                    : Loc.Instance.Format("Settings_DbConn_TestFail", result.Detail),
                isError: !result.Success);
        }
        finally
        {
            BtnDbTest.IsEnabled = true;
        }
    }

    private void BtnDbSave_Click(object sender, RoutedEventArgs e)
    {
        if (ReadDatabaseForm() is not { } settings)
        {
            return;
        }

        try
        {
            UserConnectionFile.Save(SharedDatabaseConnection.BuildConnectionString(settings));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowDbResult(ex.Message, isError: true);
            return;
        }

        _storedDbPassword = settings.Password;
        DbPasswordBox.Clear();
        TxtDbPasswordHint.Visibility = settings.Password.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowDbResult(Loc.Instance["Settings_DbConn_Saved"], isError: false);
        BtnDbRestart.Visibility = Visibility.Visible;
    }

    private void BtnDbRestart_Click(object sender, RoutedEventArgs e)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
        {
            ShowDbResult(Loc.Instance["Settings_DbConn_RestartManual"], isError: true);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
            Application.Current.Shutdown();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            ShowDbResult(ex.Message, isError: true);
        }
    }

    private void ShowDbResult(string text, bool isError)
    {
        TxtDbResult.Text = text;
        TxtDbResult.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xC5, 0x30, 0x30) : Color.FromRgb(0x2F, 0x85, 0x5A));
        TxtDbResult.Visibility = Visibility.Visible;
    }

    // ---------- Archive des e-mails (.eml) ----------

    private const int EmlRowsShown = 6;

    /// <summary>Relit le dossier d'archive : chemin, nombre de fichiers, taille et derniers e-mails.</summary>
    private void RefreshEmlFolder()
    {
        var folder = SmtpEmailNotificationService.DefaultOutboxPath;
        TxtEmlPath.Text = folder;
        TxtEmlMessage.Visibility = Visibility.Collapsed;

        try
        {
            var files = Directory.Exists(folder)
                ? new DirectoryInfo(folder)
                    .EnumerateFiles("*.eml", SearchOption.TopDirectoryOnly)
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList()
                : new List<FileInfo>();

            var culture = Loc.Instance.Culture;
            ListEml.ItemsSource = files
                .Take(EmlRowsShown)
                .Select(f => new EmlFileRow(f.FullName, f.Name, f.LastWriteTime.ToString("dd/MM/yyyy HH:mm", culture)))
                .ToList();

            TxtEmlCount.Text = Loc.Instance.Format("Settings_Eml_Count", files.Count, FormatSize(files.Sum(f => f.Length)));
            TxtEmlEmpty.Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ListEml.ItemsSource = null;
            TxtEmlCount.Text = string.Empty;
            TxtEmlEmpty.Visibility = Visibility.Collapsed;
            ShowEmlMessage(ex.Message, isError: true);
        }
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} o",
        < 1024 * 1024 => $"{bytes / 1024d:0.#} Ko",
        _ => $"{bytes / (1024d * 1024d):0.#} Mo"
    };

    private void BtnEmlRefresh_Click(object sender, RoutedEventArgs e) => RefreshEmlFolder();

    private void BtnEmlOpen_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = SmtpEmailNotificationService.DefaultOutboxPath;
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            ShowEmlMessage(Loc.Instance.Format("Settings_Eml_OpenFail", ex.Message), isError: true);
        }
    }

    private void BtnEmlCopyPath_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(SmtpEmailNotificationService.DefaultOutboxPath);
            ShowEmlMessage(Loc.Instance["Settings_Eml_Copied"], isError: false);
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            // Le presse-papiers peut être verrouillé un instant par une autre application.
            ShowEmlMessage(ex.Message, isError: true);
        }
    }

    /// <summary>Double-clic sur un e-mail archivé : l'ouvre avec l'application associée aux fichiers .eml.</summary>
    private void ListEml_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ListEml.SelectedItem is not EmlFileRow row)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(row.FullPath) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            ShowEmlMessage(Loc.Instance.Format("Settings_Eml_OpenFail", ex.Message), isError: true);
        }
    }

    private void ShowEmlMessage(string text, bool isError)
    {
        TxtEmlMessage.Text = text;
        TxtEmlMessage.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xC5, 0x30, 0x30) : Color.FromRgb(0x2F, 0x85, 0x5A));
        TxtEmlMessage.Visibility = Visibility.Visible;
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

        RefreshEmlFolder();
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
