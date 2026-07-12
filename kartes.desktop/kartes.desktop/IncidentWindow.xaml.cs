using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;
using GMap.NET;

namespace Kartes.desktop
{
    public partial class IncidentWindow : Window
    {
        private bool _isEditMode = false;
        private int _incidentId;

        // Ορισμός του incident για να μην κοκκινίζει
        private IncidentViewModel _incident;

        private bool _isAddressModified = false;
        private bool _isInitialized = false;
        private System.Collections.Generic.List<PointLatLng> _cachedPolylinePoints = null;

        private MapWindow? _activeMapWindow;
        private System.Windows.Threading.DispatcherTimer? _debounceTimer;
        private bool _isLastGeocodeExact = true;

        private static readonly HttpClient _httpClient = new HttpClient
        {
            BaseAddress = new Uri("http://localhost:5191/")
        };

        // Constructor για Νέο Συμβάν
        public IncidentWindow()
        {
            InitializeComponent();
            _isEditMode = false;
            // Προεπιλεγμένες συντεταγμένες για νέο συμβάν (Θεσσαλονίκη)
            _incident = new IncidentViewModel { Latitude = 40.615, Longitude = 22.955 };

            InitializeDebounceTimer();
            RegisterAddressChangeHandlers();
            _isInitialized = true;
        }

        // Constructor για Επεξεργασία
        public IncidentWindow(IncidentViewModel incident)
        {
            InitializeComponent();
            _isEditMode = true;
            _incidentId = incident.Id;
            _incident = incident; // Αποθήκευση του αντικειμένου

            string street = incident.Street;
            string area = "Θεσσαλονίκη"; // Default
            string postcode = "";

            if (incident.Street.Contains(","))
            {
                var parts = incident.Street.Split(',');
                street = parts[0].Trim();
                if (parts.Length > 1) area = parts[1].Trim();
                if (parts.Length > 2) postcode = parts[2].Trim();
            }

            txtStreet.Text = street;
            txtZipCode.Text = postcode;
            txtDescription.Text = incident.Description;

            SelectItemByContent(cmbType, incident.EventType);
            SelectItemByContent(cmbPriority, incident.Priority);
            SelectItemByContent(cmbStatus, incident.Status);
            SelectItemByContent(cmbArea, area);

            lblTitle.Text = "Επεξεργασία Συμβάντος";

            InitializeDebounceTimer();
            RegisterAddressChangeHandlers();
            _isInitialized = true;
        }

        private void InitializeDebounceTimer()
        {
            _debounceTimer = new System.Windows.Threading.DispatcherTimer();
            _debounceTimer.Interval = TimeSpan.FromMilliseconds(400);
            _debounceTimer.Tick += DebounceTimer_Tick;
            this.Closed += (s, e) => {
                _debounceTimer?.Stop();
                if (_activeMapWindow != null)
                {
                    try { _activeMapWindow.Close(); } catch { }
                }
            };
        }

        private void RegisterAddressChangeHandlers()
        {
            txtStreet.TextChanged += AddressField_Changed;
            txtZipCode.TextChanged += AddressField_Changed;
            cmbArea.SelectionChanged += AddressField_Changed;
        }

        private void AddressField_Changed(object sender, EventArgs e)
        {
            if (_isInitialized)
            {
                _isAddressModified = true;
                _incident.Latitude = 0;
                _incident.Longitude = 0;
                _cachedPolylinePoints = null;
                _debounceTimer?.Stop();
                _debounceTimer?.Start();
            }
        }

        private async void DebounceTimer_Tick(object? sender, EventArgs e)
        {
            _debounceTimer?.Stop();
            await AutoRefreshMapAsync();
        }

        private async System.Threading.Tasks.Task AutoRefreshMapAsync()
        {
            string street = txtStreet.Text;
            string area = (cmbArea.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Θεσσαλονίκη";
            string postcode = txtZipCode.Text.Trim();

            if (string.IsNullOrWhiteSpace(street))
            {
                _incident.Latitude = 0;
                _incident.Longitude = 0;
                _cachedPolylinePoints = null;
                if (_activeMapWindow != null)
                {
                    _activeMapWindow.RefreshMap("", 0, 0, null, area, false);
                }
                return;
            }

            // Invalidate coordinates on edit as required
            _incident.Latitude = 0;
            _incident.Longitude = 0;
            _cachedPolylinePoints = null;

            var result = await System.Threading.Tasks.Task.Run(() => OfflineGeocoder.Geocode(street, area, postcode));

            if (result != null && result.Coordinates.Lat != 0 && result.Coordinates.Lng != 0 && result.IsExactMatch)
            {
                _incident.Latitude = result.Coordinates.Lat;
                _incident.Longitude = result.Coordinates.Lng;
                _cachedPolylinePoints = result.PolylinePoints;
                _isLastGeocodeExact = result.IsExactMatch;
                _isAddressModified = false;

                // Update the textbox with the matched official name to avoid showing misspelled/greeklish text
                if (!string.IsNullOrWhiteSpace(result.MatchedStreetName) && txtStreet.Text.Trim() != result.MatchedStreetName)
                {
                    string numberPart = "";
                    var numMatch = System.Text.RegularExpressions.Regex.Match(street, @"\b(\d+)\s*[a-zA-Zα-ωΑ-Ω]?\s*$");
                    if (numMatch.Success)
                    {
                        numberPart = " " + numMatch.Value.Trim();
                    }
                    txtStreet.Text = (result.MatchedStreetName + " " + numberPart).Trim();
                }

                if (_activeMapWindow != null)
                {
                    _activeMapWindow.RefreshMap(txtStreet.Text, _incident.Latitude, _incident.Longitude, _cachedPolylinePoints, area, _isLastGeocodeExact);
                }
            }
            else
            {
                _incident.Latitude = 0;
                _incident.Longitude = 0;
                _cachedPolylinePoints = null;
                _isLastGeocodeExact = false;

                if (_activeMapWindow != null)
                {
                    _activeMapWindow.RefreshMap(street, 0, 0, null, area, false);
                }
            }
        }

        private void SelectItemByContent(ComboBox comboBox, string value)
        {
            foreach (ComboBoxItem item in comboBox.Items)
            {
                if (item.Content.ToString() == value)
                {
                    comboBox.SelectedItem = item;
                    break;
                }
            }
        }

        private static string RemoveGreekAccents(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            return text
                .Replace("ά", "α")
                .Replace("έ", "ε")
                .Replace("ή", "η")
                .Replace("ί", "ι")
                .Replace("ϊ", "ι")
                .Replace("ΐ", "ι")
                .Replace("ό", "ο")
                .Replace("ύ", "υ")
                .Replace("ϋ", "υ")
                .Replace("ΰ", "υ")
                .Replace("ώ", "ω")
                .Replace("Ά", "α")
                .Replace("Έ", "ε")
                .Replace("Ή", "η")
                .Replace("Ί", "ι")
                .Replace("Ό", "ο")
                .Replace("Ύ", "υ")
                .Replace("Ώ", "ω")
                .ToLower();
        }

        private async void ShowOnMap_Click(object sender, RoutedEventArgs e)
        {
            string street = txtStreet.Text;
            string area = (cmbArea.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Θεσσαλονίκη";
            string postcode = txtZipCode.Text.Trim();

            // Step 1: Always reload latest values from database if in edit mode
            if (_isEditMode)
            {
                try
                {
                    var latestIncident = await _httpClient.GetFromJsonAsync<IncidentViewModel>($"api/incidents/{_incidentId}");
                    if (latestIncident != null)
                    {
                        string dbStreet = latestIncident.Street;
                        string dbArea = "Θεσσαλονίκη";
                        string dbPostcode = "";

                        if (latestIncident.Street.Contains(","))
                        {
                            var parts = latestIncident.Street.Split(',');
                            dbStreet = parts[0].Trim();
                            if (parts.Length > 1) dbArea = parts[1].Trim();
                            if (parts.Length > 2) dbPostcode = parts[2].Trim();
                        }

                        // Check if database fields changed compared to what we currently have in the UI.
                        bool addressChanged = (dbStreet != txtStreet.Text || dbArea != ((cmbArea.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Θεσσαλονίκη") || dbPostcode != txtZipCode.Text.Trim());

                        if (!_isAddressModified)
                        {
                            _isInitialized = false; // block text changed trigger during sync
                            txtStreet.Text = dbStreet;
                            txtZipCode.Text = dbPostcode;
                            SelectItemByContent(cmbArea, dbArea);
                            _isInitialized = true;

                            _incident.Latitude = latestIncident.Latitude;
                            _incident.Longitude = latestIncident.Longitude;
                            _cachedPolylinePoints = null;
                        }
                        
                        if (addressChanged || _isAddressModified)
                        {
                            // Invalidate previous coordinates as address fields changed
                            _incident.Latitude = 0;
                            _incident.Longitude = 0;
                            _cachedPolylinePoints = null;
                        }

                        street = txtStreet.Text;
                        area = (cmbArea.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Θεσσαλονίκη";
                        postcode = txtZipCode.Text.Trim();
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Reload from database failed: " + ex.Message);
                }
            }

            // Step 2: Validate
            if (string.IsNullOrWhiteSpace(street))
            {
                MessageBox.Show("Παρακαλώ εισάγετε μια οδό.", "Προσοχή", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(area))
            {
                MessageBox.Show("Παρακαλώ εισάγετε μια περιοχή.", "Προσοχή", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Step 3 & 4: Resolve coordinates using scored candidates
            var searchResult = OfflineGeocoder.GetScoredCandidates(street, area, postcode);
            var candidates = searchResult.Candidates;

            double finalLat = 0;
            double finalLng = 0;
            System.Collections.Generic.List<PointLatLng> finalPoints = null;
            bool isExact = false;
            string source = "";

            if (candidates.Count > 0)
            {
                StreetCandidate? chosen = null;
                if (candidates.Count > 1)
                {
                    // Show selection dialog for all candidates
                    var selectWin = new StreetSelectionWindow(candidates);
                    selectWin.Owner = this;
                    if (selectWin.ShowDialog() == true && selectWin.SelectedCandidate != null)
                    {
                        chosen = selectWin.SelectedCandidate;
                        finalLat = chosen.Latitude;
                        finalLng = chosen.Longitude;
                        isExact = chosen.IsExact;
                        source = $"Local SQLite (User Selected - {chosen.District})";
                    }
                    else
                    {
                        return; // user cancelled selection dialog
                    }
                }
                else
                {
                    // Single candidate
                    chosen = candidates[0];
                    finalLat = chosen.Latitude;
                    finalLng = chosen.Longitude;
                    isExact = chosen.IsExact;
                    source = $"Local SQLite (Exact - {chosen.District})";
                }

                // Update the textbox and the local street variable with the official Greek name + house number
                if (chosen != null)
                {
                    _isInitialized = false; // block TextChanged timer triggers
                    string numberPart = "";
                    var numMatch = System.Text.RegularExpressions.Regex.Match(street, @"\b(\d+)\s*[a-zA-Zα-ωΑ-Ω]?\s*$");
                    if (numMatch.Success)
                    {
                        numberPart = " " + numMatch.Value.Trim();
                    }
                    string officialStreet = (chosen.Name + " " + numberPart).Trim();
                    txtStreet.Text = officialStreet;
                    street = officialStreet;
                    _isInitialized = true;
                }
            }

            // Apply house number offset and get mock polyline points if resolved
            if (finalLat != 0 && finalLng != 0)
            {
                var resolvedPt = OfflineGeocoder.ApplyHouseNumberOffset(new PointLatLng(finalLat, finalLng), street);
                finalLat = resolvedPt.Lat;
                finalLng = resolvedPt.Lng;
                finalPoints = OfflineGeocoder.GenerateMockPoints(street, finalLat, finalLng);
            }

            // STEP 8 - FAILURE MODE
            // If exact result not found, abort and show strict error dialog
            if (finalLat == 0 && finalLng == 0)
            {
                bool existsGlobally = OfflineGeocoder.StreetExists(street);
                if (existsGlobally)
                {
                    MessageBox.Show("Η οδός βρέθηκε αλλά όχι στον καταχωρημένο δήμο.", 
                                    "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                else
                {
                    MessageBox.Show("Η οδός δεν βρέθηκε.", 
                                    "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                return;
            }

            _incident.Latitude = finalLat;
            _incident.Longitude = finalLng;
            _cachedPolylinePoints = finalPoints;
            _isLastGeocodeExact = isExact;
            _isAddressModified = false;

            // Step 5, 6, 7 & 8: Open Map window non-modally
            if (_activeMapWindow != null)
            {
                _activeMapWindow.RefreshMap(street, _incident.Latitude, _incident.Longitude, _cachedPolylinePoints, area, _isLastGeocodeExact);
                _activeMapWindow.Activate();
            }
            else
            {
                _activeMapWindow = new MapWindow(street, _incident.Latitude, _incident.Longitude, _cachedPolylinePoints, area, _isLastGeocodeExact);
                _activeMapWindow.Owner = this;
                _activeMapWindow.CoordinatesChanged += (lat, lng) =>
                {
                    _incident.Latitude = lat;
                    _incident.Longitude = lng;
                    _isAddressModified = false;
                };
                _activeMapWindow.Closed += (s, ev) =>
                {
                    _activeMapWindow = null;
                };
                _activeMapWindow.Show();
            }
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtStreet.Text))
            {
                MessageBox.Show("Το πεδίο 'Οδός' είναι υποχρεωτικό!", "Προσοχή", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string area = (cmbArea.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Θεσσαλονίκη";
            string postcode = txtZipCode.Text.Trim();

            // Geocode before saving ONLY if address changed and wasn't synced on map, or if coordinates are default/invalid
            bool isDefaultCoords = (_incident.Latitude == 40.615 && _incident.Longitude == 22.955) || 
                                   (_incident.Latitude == 0 && _incident.Longitude == 0);

            if (_isAddressModified || isDefaultCoords)
            {
                var result = OfflineGeocoder.Geocode(txtStreet.Text, area, postcode);
                _incident.Latitude = result.Coordinates.Lat;
                _incident.Longitude = result.Coordinates.Lng;
                _isAddressModified = false;

                if (result != null && result.Coordinates.Lat != 0 && result.Coordinates.Lng != 0 && result.IsExactMatch && !string.IsNullOrWhiteSpace(result.MatchedStreetName))
                {
                    string numberPart = "";
                    var numMatch = System.Text.RegularExpressions.Regex.Match(txtStreet.Text, @"\b(\d+)\s*[a-zA-Zα-ωΑ-Ω]?\s*$");
                    if (numMatch.Success)
                    {
                        numberPart = " " + numMatch.Value.Trim();
                    }
                    txtStreet.Text = (result.MatchedStreetName + " " + numberPart).Trim();
                }
            }

            try
            {
                var data = new
                {
                    Id = _isEditMode ? _incidentId : 0,
                    Date = DateTime.Now.ToUniversalTime(),
                    Street = string.IsNullOrWhiteSpace(postcode)
                        ? $"{txtStreet.Text.Trim()}, {area}"
                        : $"{txtStreet.Text.Trim()}, {area}, {postcode}",
                    Latitude = _incident.Latitude,
                    Longitude = _incident.Longitude,
                    EventType = (cmbType.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Άλλο",
                    Description = txtDescription.Text ?? "",
                    Priority = (cmbPriority.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Μεσαία",
                    Status = (cmbStatus.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Ενεργό",
                    CreatedAt = DateTime.UtcNow
                };

                HttpResponseMessage response;
                if (_isEditMode)
                    response = await _httpClient.PutAsJsonAsync($"api/incidents/{_incidentId}", data);
                else
                    response = await _httpClient.PostAsJsonAsync("api/incidents", data);

                if (response.IsSuccessStatusCode)
                {
                    MessageBox.Show("Το συμβάν αποθηκεύτηκε επιτυχώς!", "Επιτυχία", MessageBoxButton.OK, MessageBoxImage.Information);
                    this.DialogResult = true;
                    this.Close();
                }
                else
                {
                    string error = await response.Content.ReadAsStringAsync();
                    MessageBox.Show($"Αποτυχία API: {error}", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Σφάλμα συστήματος: {ex.Message}", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}