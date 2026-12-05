
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using PressingManager.App.Localization;
using PressingManager.App.ViewModels;
using PressingManager.App.Views;

namespace PressingManager.App
{
    public partial class MainWindow : Window
    {
        private readonly LoginViewModel _viewModel;
        private readonly DashboardWindow _dashboardWindow;

        public MainWindow(
            LoginViewModel viewModel,
            DashboardWindow dashboardWindow,
            IServiceProvider services)
        {
            InitializeComponent();

            txtForgotPassword.MouseLeftButtonUp += (_, _) =>
            {
                var dialog = services.GetRequiredService<ForgotPasswordWindow>();
                dialog.Owner = this;
                dialog.ShowDialog();
            };

            _viewModel = viewModel;
            _dashboardWindow = dashboardWindow;

            DataContext = _viewModel;

            _viewModel.LoginSucceeded += OnLoginSucceeded;

            Loaded += async (_, _) =>
            {
                PlayEntrance();
                UpdateLanguageButtons();
                await _viewModel.InitializeAsync();
            };
        }

        /// <summary>Le formulaire apparaît en fondu en remontant légèrement.</summary>
        private void PlayEntrance()
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            LoginContent.Opacity = 0;

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500)) { EasingFunction = ease };
            fade.Completed += (_, _) =>
            {
                // On rend la main aux valeurs normales : le formulaire reste toujours visible.
                LoginContent.BeginAnimation(OpacityProperty, null);
                LoginContent.Opacity = 1;
            };
            LoginContent.BeginAnimation(OpacityProperty, fade);

            LoginSlide.BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(28, 0, TimeSpan.FromMilliseconds(500)) { EasingFunction = ease });
        }

        private void OnLoginSucceeded(object? sender, EventArgs e)
        {
            Application.Current.MainWindow = _dashboardWindow;
            _dashboardWindow.Show();
            Close();
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.Username = txtUsername.Text.Trim();

            _viewModel.Password =
                txtPasswordVisible.Visibility == Visibility.Visible
                    ? txtPasswordVisible.Text
                    : txtPassword.Password;

            _viewModel.ConfirmPassword =
                txtConfirmPasswordVisible.Visibility == Visibility.Visible
                    ? txtConfirmPasswordVisible.Text
                    : txtConfirmPassword.Password;

            await _viewModel.SubmitCommand.ExecuteAsync(null);
        }

        private void TxtPassword_PasswordChanged(
            object sender,
            RoutedEventArgs e)
        {
            _viewModel.Password = txtPassword.Password;
        }

        private void TxtPasswordVisible_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            txtPassword.Password = txtPasswordVisible.Text;
            _viewModel.Password = txtPasswordVisible.Text;
        }

        private void BtnTogglePassword_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (txtPasswordVisible.Visibility == Visibility.Collapsed)
            {
                txtPasswordVisible.Text = txtPassword.Password;

                txtPassword.Visibility = Visibility.Collapsed;
                txtPasswordVisible.Visibility = Visibility.Visible;

                btnTogglePassword.Tag = "shown";
                btnTogglePassword.ToolTip = Loc.Instance["Login_HidePassword"];

                txtPasswordVisible.Focus();
                txtPasswordVisible.CaretIndex =
                    txtPasswordVisible.Text.Length;
            }
            else
            {
                txtPassword.Password = txtPasswordVisible.Text;

                txtPasswordVisible.Visibility = Visibility.Collapsed;
                txtPassword.Visibility = Visibility.Visible;

                btnTogglePassword.Tag = "hidden";
                btnTogglePassword.ToolTip = Loc.Instance["Login_ShowPassword"];

                txtPassword.Focus();
            }
        }

        private void TxtConfirmPassword_PasswordChanged(
            object sender,
            RoutedEventArgs e)
        {
            _viewModel.ConfirmPassword = txtConfirmPassword.Password;
        }

        private void TxtConfirmPasswordVisible_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            txtConfirmPassword.Password = txtConfirmPasswordVisible.Text;
            _viewModel.ConfirmPassword = txtConfirmPasswordVisible.Text;
        }

        private void BtnToggleConfirmPassword_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (txtConfirmPasswordVisible.Visibility == Visibility.Collapsed)
            {
                txtConfirmPasswordVisible.Text = txtConfirmPassword.Password;

                txtConfirmPassword.Visibility = Visibility.Collapsed;
                txtConfirmPasswordVisible.Visibility = Visibility.Visible;

                btnToggleConfirmPassword.Tag = "shown";
                btnToggleConfirmPassword.ToolTip =
                    Loc.Instance["Login_HidePassword"];

                txtConfirmPasswordVisible.Focus();
                txtConfirmPasswordVisible.CaretIndex =
                    txtConfirmPasswordVisible.Text.Length;
            }
            else
            {
                txtConfirmPassword.Password = txtConfirmPasswordVisible.Text;

                txtConfirmPasswordVisible.Visibility = Visibility.Collapsed;
                txtConfirmPassword.Visibility = Visibility.Visible;

                btnToggleConfirmPassword.Tag = "hidden";
                btnToggleConfirmPassword.ToolTip =
                    Loc.Instance["Login_ShowPassword"];

                txtConfirmPassword.Focus();
            }
        }

        private void BtnFrench_Click(object sender, RoutedEventArgs e)
        {
            Loc.Instance.SetLanguage(AppLanguage.Fr);
            UpdateLanguageButtons();
        }

        private void BtnEnglish_Click(object sender, RoutedEventArgs e)
        {
            Loc.Instance.SetLanguage(AppLanguage.En);
            UpdateLanguageButtons();
        }

        private void UpdateLanguageButtons()
        {
            var selectedBackground =
                new SolidColorBrush(Color.FromRgb(8, 100, 217));

            var idleForeground =
                new SolidColorBrush(Color.FromRgb(23, 74, 145));

            var english = Loc.Instance.IsEnglish;

            btnFrench.Background =
                english ? Brushes.Transparent : selectedBackground;

            btnFrench.Foreground =
                english ? idleForeground : Brushes.White;

            btnEnglish.Background =
                english ? selectedBackground : Brushes.Transparent;

            btnEnglish.Foreground =
                english ? Brushes.White : idleForeground;
        }
    }
}
