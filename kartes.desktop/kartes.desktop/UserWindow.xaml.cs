using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;

namespace Kartes.desktop
{
    public partial class UserWindow : Window
    {
        private static readonly HttpClient _httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:5191/") };

        public UserWindow()
        {
            InitializeComponent();
        }

        private async void SaveUser_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtEmail.Text) || string.IsNullOrWhiteSpace(txtPassword.Password))
            {
                MessageBox.Show("Παρακαλώ συμπληρώστε όλα τα πεδία.");
                return;
            }

            var userData = new
            {
                Email = txtEmail.Text,
                Password = txtPassword.Password,
                Role = (cmbRole.SelectedItem as ComboBoxItem)?.Content.ToString()
            };

            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/users/create", userData);

                if (response.IsSuccessStatusCode)
                {
                    MessageBox.Show("Ο χρήστης δημιουργήθηκε επιτυχώς!");
                    this.DialogResult = true;
                    this.Close();
                }
                else
                {
                    MessageBox.Show("Αποτυχία δημιουργίας χρήστη. Ίσως το email υπάρχει ήδη.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Σφάλμα: {ex.Message}");
            }
        }
    } // Εδώ κλείνει η κλάση UserWindow
}