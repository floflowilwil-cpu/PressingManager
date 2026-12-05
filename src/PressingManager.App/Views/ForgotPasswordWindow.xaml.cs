using System.Windows;
using System.Windows.Media;
using PressingManager.App.Localization;
using PressingManager.Core.Common;
using PressingManager.Core.Interfaces;

namespace PressingManager.App.Views;

/// <summary>
/// « Mot de passe oublié » depuis l'écran de connexion (application hors ligne, sans e-mail) :
/// identifiant + code de récupération à usage unique remis par un administrateur + nouveau mot de passe.
/// </summary>
public partial class ForgotPasswordWindow : Window
{
    private readonly IAuthService _auth;

    public ForgotPasswordWindow(IAuthService auth)
    {
        InitializeComponent();
        _auth = auth;
    }

    private async void SubmitButton_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text.Trim();
        var code = CodeBox.Text.Trim();
        var next = NewPasswordBox.Password;

        if (username.Length == 0 || code.Length == 0 || next.Length == 0)
        {
            ShowMessage(Loc.Instance["Forgot_Missing"], isError: true);
            return;
        }

        if (next != ConfirmPasswordBox.Password)
        {
            ShowMessage(Loc.Instance["Forgot_Mismatch"], isError: true);
            return;
        }

        BtnSubmit.IsEnabled = false;
        try
        {
            await _auth.ResetPasswordWithRecoveryCodeAsync(username, code, next);

            CodeBox.Clear();
            NewPasswordBox.Clear();
            ConfirmPasswordBox.Clear();
            ShowMessage(Loc.Instance["Forgot_Success"], isError: false);
            BtnSubmit.Content = Loc.Instance["Forgot_Cancel"];
            BtnSubmit.Click -= SubmitButton_Click;
            BtnSubmit.Click += CancelButton_Click;
            BtnSubmit.IsEnabled = true;
        }
        catch (BusinessRuleException ex)
        {
            ShowMessage(ex.Message, isError: true);
            BtnSubmit.IsEnabled = true;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ShowMessage(string text, bool isError)
    {
        TxtMessage.Text = text;
        TxtMessage.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xC5, 0x30, 0x30) : Color.FromRgb(0x2F, 0x85, 0x5A));
        TxtMessage.Visibility = Visibility.Visible;
    }
}
