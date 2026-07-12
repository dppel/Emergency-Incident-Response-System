using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Kartes.desktop
{
    public partial class StreetSelectionWindow : Window
    {
        public StreetCandidate? SelectedCandidate { get; private set; }

        public StreetSelectionWindow(List<StreetCandidate> candidates)
        {
            InitializeComponent();
            lstCandidates.ItemsSource = candidates;
            if (candidates.Count > 0)
            {
                lstCandidates.SelectedIndex = 0;
            }
        }

        private void Select_Click(object sender, RoutedEventArgs e)
        {
            ConfirmSelection();
        }

        private void LstCandidates_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            ConfirmSelection();
        }

        private void ConfirmSelection()
        {
            if (lstCandidates.SelectedItem is StreetCandidate candidate)
            {
                SelectedCandidate = candidate;
                this.DialogResult = true;
                this.Close();
            }
            else
            {
                MessageBox.Show("Παρακαλώ επιλέξτε μια οδό από τη λίστα.", "Προσοχή", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}
