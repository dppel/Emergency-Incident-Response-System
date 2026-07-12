using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Media;

// ΔΙΟΡΘΩΣΗ: Προσθέσαμε το 'K' για να ταυτίζεται με τα υπόλοιπα αρχεία
namespace Kartes.desktop
{
    public partial class MainWindow : Window
    {
        public string UserRole { get; private set; } = string.Empty;
        public string UserEmail { get; private set; } = string.Empty;

        private static readonly HttpClient _httpClient = new HttpClient
        {
            BaseAddress = new Uri("http://localhost:5191/")
        };

        public MainWindow()
        {
            InitializeComponent();
        }

        private async void btnLogin_Click(object sender, RoutedEventArgs e)
        {
            lblStatus.Text = "Γίνεται έλεγχος...";
            lblStatus.Foreground = Brushes.Gray;
            btnLogin.IsEnabled = false;

            var email = txtEmail.Text;
            var password = txtPassword.Password;

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                lblStatus.Text = "Παρακαλώ συμπληρώστε όλα τα πεδία.";
                lblStatus.Foreground = Brushes.Red;
                btnLogin.IsEnabled = true;
                return;
            }

            var loginData = new { Email = email, Password = password };

            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/auth/login", loginData);

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<LoginResponse>();

                    if (result != null)
                    {
                        AdminWindow adminWin = new AdminWindow(result.Role, result.Email);
                        adminWin.Show();
                        this.Close();
                    }
                }
                else
                {
                    lblStatus.Text = "Λάθος email ή κωδικός πρόσβασης.";
                    lblStatus.Foreground = Brushes.Red;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Αδυναμία επικοινωνίας με τον Server:\n{ex.Message}", "Σφάλμα Δικτύου", MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatus.Text = "Ο Server δεν αποκρίνεται.";
            }
            finally
            {
                btnLogin.IsEnabled = true;
            }
        }
    }

    public class LoginResponse
    {
        public string Message { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }
}