using SYGMA.Desktop.Data;
using System.Windows;
using System.Windows.Input;

namespace SYGMA.Desktop.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        Title=DeploymentMode.Title;
        if(DeploymentMode.IsProduction || DeploymentMode.IsHomologation) EmailTextBox.Clear();

        PasswordInput.Focus();
    }

    private void LoginButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        ExecuteLogin();
    }

    private void PasswordInput_KeyDown(
        object sender,
        KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ExecuteLogin();
        }
    }

    private void ExecuteLogin()
    {
        ErrorTextBlock.Visibility =
            Visibility.Collapsed;

        string email =
            EmailTextBox.Text.Trim();

        string password =
            PasswordInput.Password;

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            ShowError("Informe o e-mail e a senha.");

            return;
        }

        try
        {
            var user =
                DatabaseService.Authenticate(
                    email,
                    password);

            if (user is null)
            {
                ShowError("Credenciais inválidas, conta inativa ou temporariamente bloqueada.");

                PasswordInput.Clear();
                PasswordInput.Focus();

                return;
            }

            if (SecurityService.MustChange())
            {
                if (new PasswordChangeWindow(this,true).ShowDialog()!=true) { SecurityService.End("Troca obrigatória cancelada"); PasswordInput.Clear(); return; }
            }
            PasswordInput.Clear();
            MainWindow mainWindow = new(user);

            Application.Current.MainWindow=mainWindow;
            mainWindow.Show();

            Close();
        }
        catch (Exception exception)
        {
            ShowError(
                $"Não foi possível acessar o sistema: {exception.Message}");
        }
    }

    private void ShowError(string message)
    {
        ErrorTextBlock.Text = message;

        ErrorTextBlock.Visibility =
            Visibility.Visible;
    }
}