using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;

namespace Kartes.desktop
{
    public partial class AddUserWindow : Window
    {
        private bool _isEditMode = false;
        private static readonly HttpClient _httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:5191/") };

        // 1. Constructor για Προσθήκη (Απαραίτητος για το: new AddUserWindow())
        public AddUserWindow()
        {
            InitializeComponent();
            _isEditMode = false;
            lblTitle.Text = "Προσθήκη Χρήστη";
        }

        // 2. Constructor για Επεξεργασία (Απαραίτητος για το: new AddUserWindow(user))
        public AddUserWindow(UserViewModel user)
        {
            InitializeComponent();
            _isEditMode = true;

            // Γεμίζουμε τα πεδία με τα υπάρχοντα δεδομένα
            txtFullName.Text = user.FullName;
            txtEmail.Text = user.Email;
            txtEmail.IsEnabled = false; // Συνήθως δεν αλλάζουμε το email/username
            
            // Επιλογή του σωστού ρόλου στο ComboBox
            foreach (ComboBoxItem item in cmbRole.Items)
            {
                if (item.Content.ToString() == user.Role)
                {
                    cmbRole.SelectedItem = item;
                    break;
                }
            }

            lblTitle.Text = "Επεξεργασία Χρήστη";
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            var selectedRole = ((ComboBoxItem)cmbRole.SelectedItem)?.Content?.ToString() ?? "User";
            var data = new
            {
                Email = txtEmail.Text,
                Password = txtPassword.Password, // Αν είναι PasswordBox
                Role = selectedRole,
                FullName = txtFullName.Text
            };

            HttpResponseMessage response;
            if (_isEditMode)
                response = await _httpClient.PutAsJsonAsync("api/users/update", data);
            else
                response = await _httpClient.PostAsJsonAsync("api/users/create", data);

            if (response.IsSuccessStatusCode)
            {
                MessageBox.Show("Η ενέργεια ολοκληρώθηκε!");
                this.DialogResult = true;
            }
            else
            {
                MessageBox.Show("Σφάλμα κατά την αποθήκευση.");
            }
        }
    }
}