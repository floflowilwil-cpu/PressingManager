using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using PressingManager.App.Localization;
using PressingManager.App.ViewModels;

namespace PressingManager.App.Views;

/// <summary>Reserve a l'administrateur (permission ManageUsers, verifiee aussi dans UserService). Onglet « Utilisateurs » du menu principal.</summary>
public partial class UserManagementView : UserControl
{
    private readonly UserManagementViewModel _viewModel;

    public UserManagementView(UserManagementViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = viewModel;

        // Vide les PasswordBox quand le ViewModel remet les valeurs a zero.
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    /// <summary>Recharge la liste (appele a chaque ouverture de l'onglet ; sans effet sans le droit ManageUsers).</summary>
    public Task RefreshAsync()
    {
        _viewModel.RefreshPermissions();
        return _viewModel.CanManageUsers ? _viewModel.LoadCommand.ExecuteAsync(null) : Task.CompletedTask;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserManagementViewModel.NewPassword) && _viewModel.NewPassword.Length == 0)
        {
            NewPasswordBox.Clear();
        }
        else if (e.PropertyName == nameof(UserManagementViewModel.ResetPasswordValue) && _viewModel.ResetPasswordValue.Length == 0)
        {
            ResetPasswordBox.Clear();
        }
    }

    /// <summary>Demande une confirmation avant la suppression définitive d'un compte.</summary>
    private async void BtnDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedUser is { } user)
        {
            var answer = MessageBox.Show(
                Loc.Instance.Format("Users_DeleteConfirm", user.FullName, user.Username),
                Loc.Instance["Users_DeleteTitle"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                return;
            }
        }

        // Sans sélection, la commande affiche elle-même « Sélectionnez d'abord un utilisateur ».
        await _viewModel.DeleteSelectedCommand.ExecuteAsync(null);
    }

    private void NewPasswordBox_PasswordChanged(object sender, RoutedEventArgs e) =>
        _viewModel.NewPassword = NewPasswordBox.Password;

    private void ResetPasswordBox_PasswordChanged(object sender, RoutedEventArgs e) =>
        _viewModel.ResetPasswordValue = ResetPasswordBox.Password;
}
