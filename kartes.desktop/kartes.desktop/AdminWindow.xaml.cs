using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using GMap.NET;
using GMap.NET.MapProviders;
using GMap.NET.WindowsPresentation;

namespace Kartes.desktop
{
    public partial class AdminWindow : Window, System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
        }

        static AdminWindow()
        {
            try
            {
                System.Data.Common.DbProviderFactories.RegisterFactory("System.Data.SQLite", System.Data.SQLite.SQLiteFactory.Instance);
            }
            catch (Exception ex)
            {
                Console.WriteLine("DbProviderFactories registration error: " + ex.Message);
            }
        }

        private static readonly HttpClient _httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:5191/") };
        private ObservableCollection<IncidentViewModel> _incidents = new ObservableCollection<IncidentViewModel>();
        private ObservableCollection<UserViewModel> _users = new ObservableCollection<UserViewModel>();
        private GMapControl? MainMap;

        private static readonly List<PoliceStation> PoliceStations = new List<PoliceStation>
        {
            new PoliceStation("Α.Τ. Λευκού Πύργου", new PointLatLng(40.6277, 22.9548)),
            new PoliceStation("Α.Τ. Τούμπας - Τριανδρίας", new PointLatLng(40.6135, 22.9712)),
            new PoliceStation("Α.Τ. Χαριλάου", new PointLatLng(40.6025, 22.9735)),
            new PoliceStation("Α.Τ. Αμπελοκήπων - Μενεμένης", new PointLatLng(40.6558, 22.9122)),
            new PoliceStation("Α.Τ. Ευόσμου", new PointLatLng(40.6695, 22.9038)),
            new PoliceStation("Α.Τ. Καλαμαριάς", new PointLatLng(40.5822, 22.9515)),
            new PoliceStation("Α.Τ. Πυλαίας - Χορτιάτη", new PointLatLng(40.6052, 23.0035)),
            new PoliceStation("Α.Τ. Νεάπολης - Συκεών", new PointLatLng(40.6515, 22.9465))
        };

        private string _userRole = "Admin";
        private string _userEmail = "";

        private int _highPriorityCount;
        public int HighPriorityCount
        {
            get => _highPriorityCount;
            set { _highPriorityCount = value; OnPropertyChanged(nameof(HighPriorityCount)); }
        }

        private int _highPriorityPercent;
        public int HighPriorityPercent
        {
            get => _highPriorityPercent;
            set { _highPriorityPercent = value; OnPropertyChanged(nameof(HighPriorityPercent)); }
        }

        private int _mediumPriorityCount;
        public int MediumPriorityCount
        {
            get => _mediumPriorityCount;
            set { _mediumPriorityCount = value; OnPropertyChanged(nameof(MediumPriorityCount)); }
        }

        private int _mediumPriorityPercent;
        public int MediumPriorityPercent
        {
            get => _mediumPriorityPercent;
            set { _mediumPriorityPercent = value; OnPropertyChanged(nameof(MediumPriorityPercent)); }
        }

        private int _lowPriorityCount;
        public int LowPriorityCount
        {
            get => _lowPriorityCount;
            set { _lowPriorityCount = value; OnPropertyChanged(nameof(LowPriorityCount)); }
        }

        private int _lowPriorityPercent;
        public int LowPriorityPercent
        {
            get => _lowPriorityPercent;
            set { _lowPriorityPercent = value; OnPropertyChanged(nameof(LowPriorityPercent)); }
        }

        public AdminWindow() : this("Admin", "")
        {
        }

        public AdminWindow(string role, string email)
        {
            _userRole = role;
            _userEmail = email;

            try
            {
                // Set to ServerOnly to bypass SQLite cache and call custom provider directly
                GMap.NET.GMaps.Instance.Mode = GMap.NET.AccessMode.ServerOnly;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GMap Mode Error: " + ex.Message);
            }

            InitializeComponent();

            // Bind data sources
            var view = CollectionViewSource.GetDefaultView(_incidents);
            view.Filter = FilterIncidents;
            dgIncidents.ItemsSource = view;
            dgUsers.ItemsSource = _users;

            // Set initial Tab
            MainTabControl.SelectedIndex = 0;
            if (lblWelcome != null) lblWelcome.Text = $"Καλώς ήρθατε, {email} ({role})";

            ApplyRoleRestrictions();

            // Initialize dynamic map and load data
            CreateDynamicMap();
            LoadDashboardData();
        }

        private void ApplyRoleRestrictions()
        {
            // Admin sees everything. Operator & User hide Users tab and Users card.
            if (_userRole != "Admin")
            {
                if (btnUsers != null) btnUsers.Visibility = Visibility.Collapsed;
                if (cardUsers != null) cardUsers.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (btnUsers != null) btnUsers.Visibility = Visibility.Visible;
                if (cardUsers != null) cardUsers.Visibility = Visibility.Visible;
            }

            // User gets read-only permissions for incidents.
            if (_userRole == "User")
            {
                if (btnAddIncident != null) btnAddIncident.Visibility = Visibility.Collapsed;
                if (colIncidentActions != null) colIncidentActions.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (btnAddIncident != null) btnAddIncident.Visibility = Visibility.Visible;
                if (colIncidentActions != null) colIncidentActions.Visibility = Visibility.Visible;
            }
        }

        private void CreateDynamicMap()
        {
            if (MapContainer == null) return;
            try
            {
                MainMap = new GMapControl();
                MainMap.MapProvider = LocalTileProvider.Instance; // Use offline local tile provider
                MainMap.MinZoom = 13;
                MainMap.MaxZoom = 18;
                MainMap.Zoom = 15;
                MainMap.Position = new PointLatLng(40.615, 22.955); // Θεσσαλονίκη
                MainMap.ShowCenter = false;
                MainMap.DragButton = System.Windows.Input.MouseButton.Left;

                // Clear container and add map
                MapContainer.Children.Clear();
                MapContainer.Children.Add(MainMap);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Σφάλμα αρχικοποίησης χάρτη: " + ex.ToString());
            }
        }

        private async void LoadDashboardData()
        {
            try
            {
                var incidents = await _httpClient.GetFromJsonAsync<List<IncidentViewModel>>("api/incidents");
                _incidents.Clear();
                if (incidents != null)
                {
                    foreach (var inc in incidents)
                    {
                        _incidents.Add(inc);
                    }
                }

                var users = await _httpClient.GetFromJsonAsync<List<UserViewModel>>("api/users");
                _users.Clear();
                if (users != null)
                {
                    foreach (var u in users)
                    {
                        _users.Add(u);
                    }
                }

                UpdateCounts();
                UpdateMapMarkers();
                CalculateStatistics();
            }
            catch (Exception)
            {
                // Fallback / API is Offline
            }
        }

        private void UpdateMapMarkers()
        {
            if (MainMap == null) return;
            try
            {
                MainMap.Markers.Clear();
                double sumLat = 0;
                double sumLng = 0;
                int count = 0;

                foreach (var inc in _incidents)
                {
                    // Ignore empty or invalid default coordinates
                    if (inc.Latitude == 0 && inc.Longitude == 0) continue;

                    var marker = new GMapMarker(new PointLatLng(inc.Latitude, inc.Longitude));
                    
                    var tooltipPanel = new StackPanel { Margin = new Thickness(5) };
                    tooltipPanel.Children.Add(new TextBlock 
                    { 
                        Text = $"{inc.EventType} ({inc.Priority})", 
                        FontWeight = FontWeights.Bold, 
                        FontSize = 14, 
                        Foreground = inc.Priority switch
                        {
                            "Υψηλή" => Brushes.Red,
                            "Μεσαία" => Brushes.Orange,
                            "Χαμηλή" => Brushes.Green,
                            _ => Brushes.Gray
                        }
                    });
                    tooltipPanel.Children.Add(new TextBlock 
                    { 
                        Text = inc.Street, 
                        FontStyle = FontStyles.Italic, 
                        FontSize = 12, 
                        Margin = new Thickness(0, 2, 0, 5),
                        Foreground = Brushes.DarkGray 
                    });
                    if (!string.IsNullOrWhiteSpace(inc.Description))
                    {
                        tooltipPanel.Children.Add(new TextBlock 
                        { 
                            Text = inc.Description, 
                            TextWrapping = TextWrapping.Wrap, 
                            MaxWidth = 250, 
                            FontSize = 12 
                        });
                    }
                    tooltipPanel.Children.Add(new TextBlock 
                    { 
                        Text = $"Ημερομηνία: {inc.Date:dd/MM/yyyy HH:mm}", 
                        FontSize = 10, 
                        Margin = new Thickness(0, 5, 0, 0),
                        Foreground = Brushes.Gray 
                    });

                    marker.Shape = new Ellipse
                    {
                        Width = 16,
                        Height = 16,
                        Fill = inc.Priority switch
                        {
                            "Υψηλή" => Brushes.Red,
                            "Μεσαία" => Brushes.Orange,
                            "Χαμηλή" => Brushes.Green,
                            _ => Brushes.Gray
                        },
                        Stroke = Brushes.White,
                        StrokeThickness = 2,
                        ToolTip = new ToolTip { Content = tooltipPanel, Background = Brushes.White, BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1) }
                    };
                    MainMap.Markers.Add(marker);

                    sumLat += inc.Latitude;
                    sumLng += inc.Longitude;
                    count++;
                }

                // Dynamically center the map on the centroid of active incidents!
                if (count > 0)
                {
                    MainMap.Position = new PointLatLng(sumLat / count, sumLng / count);
                }
                else
                {
                    // Default to general Thessaloniki land center if no incidents exist
                    MainMap.Position = new PointLatLng(40.633, 22.958);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error updating map markers: " + ex.Message);
            }
        }

        private void UpdateCounts()
        {
            int activeCount = 0;
            foreach (var inc in _incidents)
            {
                if (inc.Status == "Ενεργό" || inc.Status == "Σε Εξέλιξη")
                {
                    activeCount++;
                }
            }
            if (txtActiveIncidentsCount != null) txtActiveIncidentsCount.Text = activeCount.ToString();
            if (txtActiveUsersCount != null) txtActiveUsersCount.Text = _users.Count.ToString();
        }

        // --- NAVIGATION ---
        private void ViewActiveUsers_Click(object sender, RoutedEventArgs e) => MainTabControl.SelectedIndex = 1;
        private void ViewActiveIncidents_Click(object sender, RoutedEventArgs e) => MainTabControl.SelectedIndex = 2;
        private void ViewMap_Click(object sender, RoutedEventArgs e) => MainTabControl.SelectedIndex = 3;
        private void ClearIncidentFilter_Click(object sender, RoutedEventArgs e) => MainTabControl.SelectedIndex = 0;

        private void ActiveIncidentsCard_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            MainTabControl.SelectedIndex = 2;
        }

        private void TotalUsersCard_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_userRole == "Admin")
            {
                MainTabControl.SelectedIndex = 1;
            }
        }

        private void FilterField_Changed(object sender, EventArgs e)
        {
            CollectionViewSource.GetDefaultView(_incidents).Refresh();
        }

        private bool FilterIncidents(object obj)
        {
            if (obj is IncidentViewModel inc)
            {
                // Street Search Filter (supporting Regex)
                if (txtSearchStreet != null && !string.IsNullOrWhiteSpace(txtSearchStreet.Text))
                {
                    string search = txtSearchStreet.Text.Trim();
                    try
                    {
                        if (!System.Text.RegularExpressions.Regex.IsMatch(inc.Street, search, System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                            return false;
                    }
                    catch (ArgumentException)
                    {
                        // Fallback to basic substring matching if the query is not a valid regex
                        if (inc.Street.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                            return false;
                    }
                }

                // Priority Filter
                if (cmbFilterPriority != null && cmbFilterPriority.SelectedItem is ComboBoxItem priorityItem)
                {
                    string priority = priorityItem.Content.ToString() ?? "Όλα";
                    if (priority != "Όλα" && !string.Equals(inc.Priority, priority, StringComparison.OrdinalIgnoreCase))
                        return false;
                }

                // Status Filter
                if (cmbFilterStatus != null && cmbFilterStatus.SelectedItem is ComboBoxItem statusItem)
                {
                    string status = statusItem.Content.ToString() ?? "Όλα";
                    if (status != "Όλα" && !string.Equals(inc.Status, status, StringComparison.OrdinalIgnoreCase))
                        return false;
                }

                return true;
            }
            return false;
        }

        // --- ACTIONS ---
        private void AddIncident_Click(object sender, RoutedEventArgs e)
        {
            if (_userRole == "User")
            {
                MessageBox.Show("Δεν έχετε δικαιώματα προσθήκης συμβάντων.", "Απαγόρευση Πρόσβασης", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var win = new IncidentWindow();
            if (win.ShowDialog() == true) LoadDashboardData();
        }

        private void EditIncident_Click(object sender, RoutedEventArgs e)
        {
            if (_userRole == "User")
            {
                MessageBox.Show("Δεν έχετε δικαιώματα επεξεργασίας συμβάντων.", "Απαγόρευση Πρόσβασης", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            IncidentViewModel? selected = null;
            if (sender is Button button && button.DataContext is IncidentViewModel model)
            {
                selected = model;
            }
            else
            {
                selected = dgIncidents.SelectedItem as IncidentViewModel;
            }

            if (selected != null)
            {
                var win = new IncidentWindow(selected);
                if (win.ShowDialog() == true) LoadDashboardData();
            }
        }
 
        private async void DeleteIncident_Click(object sender, RoutedEventArgs e)
        {
            if (_userRole == "User")
            {
                MessageBox.Show("Δεν έχετε δικαιώματα διαγραφής συμβάντων.", "Απαγόρευση Πρόσβασης", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            IncidentViewModel? selected = null;
            if (sender is Button button && button.DataContext is IncidentViewModel model)
            {
                selected = model;
            }
            else
            {
                selected = dgIncidents.SelectedItem as IncidentViewModel;
            }

            if (selected != null)
            {
                if (MessageBox.Show("Οριστική διαγραφή;", "Προσοχή", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    var res = await _httpClient.DeleteAsync($"api/incidents/{selected.Id}");
                    if (res.IsSuccessStatusCode) LoadDashboardData();
                }
            }
        }

        private void AddUser_Click(object sender, RoutedEventArgs e)
        {
            if (_userRole != "Admin")
            {
                MessageBox.Show("Δεν έχετε δικαιώματα διαχείρισης χρηστών.", "Απαγόρευση Πρόσβασης", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var win = new AddUserWindow();
            if (win.ShowDialog() == true) LoadDashboardData();
        }

        private void EditUser_Click(object sender, RoutedEventArgs e)
        {
            if (_userRole != "Admin")
            {
                MessageBox.Show("Δεν έχετε δικαιώματα διαχείρισης χρηστών.", "Απαγόρευση Πρόσβασης", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            UserViewModel? selected = null;
            if (sender is Button button && button.DataContext is UserViewModel model)
            {
                selected = model;
            }
            else
            {
                selected = dgUsers.SelectedItem as UserViewModel;
            }

            if (selected != null)
            {
                var win = new AddUserWindow(selected);
                if (win.ShowDialog() == true) LoadDashboardData();
            }
        }

        private async void DeleteUser_Click(object sender, RoutedEventArgs e)
        {
            if (_userRole != "Admin")
            {
                MessageBox.Show("Δεν έχετε δικαιώματα διαχείρισης χρηστών.", "Απαγόρευση Πρόσβασης", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            UserViewModel? selected = null;
            if (sender is Button button && button.DataContext is UserViewModel model)
            {
                selected = model;
            }
            else
            {
                selected = dgUsers.SelectedItem as UserViewModel;
            }

            if (selected != null)
            {
                if (selected.Email == _userEmail)
                {
                    MessageBox.Show("Δεν μπορείτε να διαγράψετε τον εαυτό σας!", "Προσοχή", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (MessageBox.Show($"Οριστική διαγραφή του χρήστη {selected.Email};", "Προσοχή", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    var res = await _httpClient.DeleteAsync($"api/users/delete?email={Uri.EscapeDataString(selected.Email)}");
                    if (res.IsSuccessStatusCode)
                    {
                        LoadDashboardData();
                    }
                    else
                    {
                        string error = await res.Content.ReadAsStringAsync();
                        MessageBox.Show($"Σφάλμα κατά τη διαγραφή: {error}", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            new MainWindow().Show();
            this.Close();
        }

        private void dgIncidents_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgIncidents.SelectedItem is IncidentViewModel selected)
            {
                DrawRouteToIncident(selected);

                // If selection changed because user clicked Edit (✏️) or Delete (🗑️) buttons, do not switch tab to Map
                DependencyObject? dep = System.Windows.Input.Mouse.DirectlyOver as DependencyObject;
                while (dep != null)
                {
                    if (dep is Button btn && (btn.ToolTip?.ToString() == "Επεξεργασία" || btn.ToolTip?.ToString() == "Διαγραφή"))
                    {
                        return; // Bypass tab switching
                    }
                    dep = VisualTreeHelper.GetParent(dep);
                }

                // Switch to Map tab (tab index 3)
                MainTabControl.SelectedIndex = 3;
            }
        }

        private void DrawRouteToIncident(IncidentViewModel incident)
        {
            if (MainMap == null) return;
            if (incident.Latitude == 0 && incident.Longitude == 0) return;

            // Clear old routes/stations, but keep incident markers
            UpdateMapMarkers();

            // Find nearest police station
            PoliceStation? nearestStation = null;
            double minDist = double.MaxValue;

            foreach (var ps in PoliceStations)
            {
                double dist = Math.Pow(ps.Position.Lat - incident.Latitude, 2) + Math.Pow(ps.Position.Lng - incident.Longitude, 2);
                if (dist < minDist)
                {
                    minDist = dist;
                    nearestStation = ps;
                }
            }

            if (nearestStation != null)
            {
                // Add the police station marker
                var psMarker = new GMapMarker(nearestStation.Position);
 
                var psTooltipPanel = new StackPanel { Margin = new Thickness(5) };
                psTooltipPanel.Children.Add(new TextBlock 
                { 
                    Text = "🚓 Αστυνομικό Τμήμα", 
                    FontWeight = FontWeights.Bold, 
                    FontSize = 14, 
                    Foreground = Brushes.Blue 
                });
                psTooltipPanel.Children.Add(new TextBlock 
                { 
                    Text = nearestStation.Name, 
                    FontSize = 12, 
                    Margin = new Thickness(0, 2, 0, 0)
                });
 
                psMarker.Shape = new Grid
                {
                    Children =
                    {
                        new Ellipse
                        {
                            Width = 20,
                            Height = 20,
                            Fill = Brushes.Blue,
                            Stroke = Brushes.White,
                            StrokeThickness = 2
                        },
                        new TextBlock
                        {
                            Text = "P",
                            Foreground = Brushes.White,
                            FontWeight = FontWeights.Bold,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            FontSize = 12
                        }
                    },
                    ToolTip = new ToolTip { Content = psTooltipPanel, Background = Brushes.White, BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1) }
                };
                MainMap.Markers.Add(psMarker);

                // Add the Route
                var routePoints = new List<PointLatLng> { nearestStation.Position, new PointLatLng(incident.Latitude, incident.Longitude) };
                var route = new GMapRoute(routePoints);
                route.Shape = new Path
                {
                    Stroke = Brushes.Blue,
                    StrokeThickness = 3,
                    StrokeDashArray = new DoubleCollection { 4, 4 } // Dashed line for offline route
                };
                MainMap.Markers.Add(route);

                // Center map on the midpoint
                double midLat = (nearestStation.Position.Lat + incident.Latitude) / 2;
                double midLng = (nearestStation.Position.Lng + incident.Longitude) / 2;
                MainMap.Position = new PointLatLng(midLat, midLng);
                MainMap.Zoom = 14;
            }
        }

        private string GetIncidentMunicipality(IncidentViewModel incident)
        {
            string dbPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "thessaloniki_geocoding.db");
            if (!System.IO.File.Exists(dbPath)) return "Άλλο";

            try
            {
                using (var conn = new System.Data.SQLite.SQLiteConnection($"Data Source={dbPath};Version=3;Read Only=True;"))
                {
                    conn.Open();
                    
                    string cleanStreet = OfflineGeocoder.CleanStreetQuery(incident.Street);
                    string? bestDistrict = null;
                    double minDist = double.MaxValue;

                    // 1. Fuzzy Name Matching
                    if (!string.IsNullOrWhiteSpace(cleanStreet))
                    {
                        using (var cmd = conn.CreateCommand())
                        {
                            cmd.CommandText = "SELECT District, Latitude, Longitude FROM Streets WHERE NormalizedName = @name OR NormalizedName LIKE '%' || @name || '%' OR @name LIKE '%' || NormalizedName || '%'";
                            cmd.Parameters.AddWithValue("@name", cleanStreet);

                            using (var reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    string district = reader.GetString(0);
                                    double lat = reader.GetDouble(1);
                                    double lon = reader.GetDouble(2);

                                    if (incident.Latitude != 0 || incident.Longitude != 0)
                                    {
                                        double dist = Math.Pow(lat - incident.Latitude, 2) + Math.Pow(lon - incident.Longitude, 2);
                                        if (dist < minDist)
                                        {
                                            minDist = dist;
                                            bestDistrict = district;
                                        }
                                    }
                                    else
                                    {
                                        bestDistrict = district;
                                        break;
                                    }
                                }
                            }
                        }
                    }

                    // 2. Bounding Box Proximity Fallback (within ~2km / 0.018 degrees)
                    if (bestDistrict == null && (incident.Latitude != 0 || incident.Longitude != 0))
                    {
                        using (var cmd = conn.CreateCommand())
                        {
                            cmd.CommandText = "SELECT District, Latitude, Longitude FROM Streets WHERE Latitude BETWEEN @latMin AND @latMax AND Longitude BETWEEN @lngMin AND @lngMax";
                            double delta = 0.018; // approx 2km
                            cmd.Parameters.AddWithValue("@latMin", incident.Latitude - delta);
                            cmd.Parameters.AddWithValue("@latMax", incident.Latitude + delta);
                            cmd.Parameters.AddWithValue("@lngMin", incident.Longitude - delta);
                            cmd.Parameters.AddWithValue("@lngMax", incident.Longitude + delta);

                            using (var reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    string district = reader.GetString(0);
                                    double lat = reader.GetDouble(1);
                                    double lon = reader.GetDouble(2);

                                    double dist = Math.Pow(lat - incident.Latitude, 2) + Math.Pow(lon - incident.Longitude, 2);
                                    if (dist < minDist)
                                    {
                                        minDist = dist;
                                        bestDistrict = district;
                                    }
                                }
                            }
                        }
                    }

                    if (bestDistrict != null)
                    {
                        return OfflineGeocoder.GetMunicipalityName(bestDistrict);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error resolving municipality for incident: " + ex.Message);
            }

            return "Άλλο";
        }

        private void CalculateStatistics()
        {
            if (_incidents == null || _incidents.Count == 0)
            {
                HighPriorityCount = 0; HighPriorityPercent = 0;
                MediumPriorityCount = 0; MediumPriorityPercent = 0;
                LowPriorityCount = 0; LowPriorityPercent = 0;
                icMunicipalChart.ItemsSource = null;
                return;
            }

            int total = _incidents.Count;
            int high = 0;
            int medium = 0;
            int low = 0;

            var municipalityCounts = new Dictionary<string, int>();

            foreach (var inc in _incidents)
            {
                switch (inc.Priority)
                {
                    case "Υψηλή": high++; break;
                    case "Μεσαία": medium++; break;
                    case "Χαμηλή": default: low++; break;
                }

                string mun = GetIncidentMunicipality(inc);
                if (municipalityCounts.ContainsKey(mun))
                {
                    municipalityCounts[mun]++;
                }
                else
                {
                    municipalityCounts[mun] = 1;
                }
            }

            HighPriorityCount = high;
            HighPriorityPercent = total > 0 ? (int)Math.Round((double)high / total * 100) : 0;

            MediumPriorityCount = medium;
            MediumPriorityPercent = total > 0 ? (int)Math.Round((double)medium / total * 100) : 0;

            LowPriorityCount = low;
            LowPriorityPercent = total > 0 ? (int)Math.Round((double)low / total * 100) : 0;

            var top5 = municipalityCounts
                .OrderByDescending(x => x.Value)
                .Take(5)
                .ToList();

            int maxCount = top5.Count > 0 ? top5.Max(x => x.Value) : 1;
            double maxVal = maxCount > 0 ? maxCount : 1.0;

            var chartItems = top5.Select(x => new ChartItem
            {
                Key = x.Key.Replace("Δήμος ", ""),
                Count = x.Value,
                BarHeight = (x.Value / maxVal) * 160
            }).ToList();

            icMunicipalChart.ItemsSource = chartItems;
 
            // Smooth growth animation for vertical bars in the chart
            Dispatcher.BeginInvoke(new Action(() =>
            {
                for (int i = 0; i < icMunicipalChart.Items.Count; i++)
                {
                    var container = icMunicipalChart.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement;
                    if (container != null)
                    {
                        var border = FindVisualChild<Border>(container);
                        if (border != null && icMunicipalChart.Items[i] is ChartItem item)
                        {
                            var anim = new System.Windows.Media.Animation.DoubleAnimation(0, item.BarHeight, TimeSpan.FromMilliseconds(500));
                            border.BeginAnimation(HeightProperty, anim);
                        }
                    }
                }
            }), System.Windows.Threading.DispatcherPriority.Background);

            // Update Alert/Notification Banner based on active incident priorities
            int activeHigh = 0;
            int activeMedium = 0;
            foreach (var inc in _incidents)
            {
                if (inc.Status == "Ενεργό" || inc.Status == "Σε Εξέλιξη")
                {
                    if (inc.Priority == "Υψηλή") activeHigh++;
                    else if (inc.Priority == "Μεσαία") activeMedium++;
                }
            }

            if (brdAlertBanner != null && txtAlertIcon != null && txtAlertMessage != null)
            {
                if (activeHigh > 0)
                {
                    brdAlertBanner.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FADBD8")); // Soft Red
                    brdAlertBanner.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E74C3C"));
                    brdAlertBanner.BorderThickness = new Thickness(1);
                    txtAlertIcon.Text = "🚨 Alert Mode:";
                    txtAlertIcon.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#C0392B"));
                    txtAlertMessage.Text = $"ΠΡΟΣΟΧΗ: Υπάρχουν {activeHigh} ενεργά συμβάντα ΥΨΗΛΗΣ προτεραιότητας σε εκκρεμότητα! Απαιτείται άμεση επέμβαση.";
                    txtAlertMessage.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#C0392B"));
                    brdAlertBanner.Visibility = Visibility.Visible;
                }
                else if (activeMedium > 0)
                {
                    brdAlertBanner.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FCF3CF")); // Soft Yellow/Orange
                    brdAlertBanner.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F39C12"));
                    brdAlertBanner.BorderThickness = new Thickness(1);
                    txtAlertIcon.Text = "🔔 Ειδοποίηση:";
                    txtAlertIcon.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D35400"));
                    txtAlertMessage.Text = $"Υπάρχουν {activeMedium} ενεργά συμβάντα Μεσαίας προτεραιότητας σε εκκρεμότητα. Παρακαλώ προγραμματίστε έλεγχο.";
                    txtAlertMessage.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D35400"));
                    brdAlertBanner.Visibility = Visibility.Visible;
                }
                else
                {
                    brdAlertBanner.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D4EFDF")); // Soft Green
                    brdAlertBanner.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2ECC71"));
                    brdAlertBanner.BorderThickness = new Thickness(1);
                    txtAlertIcon.Text = "✅ Safe:";
                    txtAlertIcon.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#196F3D"));
                    txtAlertMessage.Text = "Όλα τα συμβάντα είναι υπό έλεγχο. Δεν υπάρχουν εκκρεμότητες υψηλής ή μεσαίας προτεραιότητας.";
                    txtAlertMessage.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#196F3D"));
                    brdAlertBanner.Visibility = Visibility.Visible;
                }
            }
        }

        private bool _isDarkTheme = false;
        private void ThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            _isDarkTheme = !_isDarkTheme;
            if (btnThemeToggle != null) btnThemeToggle.Content = _isDarkTheme ? "☀️" : "🌙";

            var themeSource = _isDarkTheme 
                ? "Themes/DarkTheme.xaml" 
                : "Themes/LightTheme.xaml";

            try
            {
                var dict = new ResourceDictionary { Source = new Uri(themeSource, UriKind.Relative) };
                var mergedDicts = Application.Current.Resources.MergedDictionaries;
                mergedDicts.Clear();
                mergedDicts.Add(dict);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Σφάλμα κατά την αλλαγή θέματος: {ex.Message}", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportCSV_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "CSV αρχεία (*.csv)|*.csv",
                    FileName = $"συμβάντα_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                };

                if (sfd.ShowDialog() == true)
                {
                    var sb = new System.Text.StringBuilder();
                    sb.AppendLine("ID,Ημερομηνία,Οδός,Τύπος,Προτεραιότητα,Κατάσταση,Περιγραφή,Γεωγραφικό Πλάτος,Γεωγραφικό Μήκος");

                    foreach (var inc in _incidents)
                    {
                        string desc = inc.Description.Replace("\"", "\"\"");
                        sb.AppendLine($"{inc.Id},{inc.Date:dd/MM/yyyy HH:mm},\"{inc.Street}\",\"{inc.EventType}\",\"{inc.Priority}\",\"{inc.Status}\",\"{desc}\",{inc.Latitude},{inc.Longitude}");
                    }

                    byte[] bom = new byte[] { 0xEF, 0xBB, 0xBF };
                    byte[] content = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
                    
                    using (var fs = System.IO.File.Create(sfd.FileName))
                    {
                        fs.Write(bom, 0, bom.Length);
                        fs.Write(content, 0, content.Length);
                    }

                    MessageBox.Show("Η εξαγωγή ολοκληρώθηκε επιτυχώς!", "Εξαγωγή", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Σφάλμα κατά την εξαγωγή: {ex.Message}", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static readonly Random _random = new Random();
        private async void SimulateIncident_Click(object sender, RoutedEventArgs e)
        {
            if (_userRole == "User")
            {
                MessageBox.Show("Δεν έχετε δικαιώματα προσομοίωσης συμβάντων.", "Απαγόρευση Πρόσβασης", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var mockData = new[]
            {
                new { Street = "Τσιμισκή 45", Area = "Θεσσαλονίκη", Zip = "54623", Type = "Ληστεία", Priority = "Υψηλή", Desc = "Προσομοιωμένο συμβάν ληστείας σε κατάστημα λιανικής." },
                new { Street = "Εγνατία 120", Area = "Θεσσαλονίκη", Zip = "54622", Type = "Τροχαίο", Priority = "Μεσαία", Desc = "Προσομοιωμένο τροχαίο ατύχημα με υλικές ζημιές." },
                new { Street = "Βασιλίσσης Όλγας 80", Area = "Θεσσαλονίκη", Zip = "54643", Type = "Φωτιά", Priority = "Υψηλή", Desc = "Προσομοιωμένη πυρκαγιά σε εξωτερικό χώρο." },
                new { Street = "Μητροπόλεως 30", Area = "Θεσσαλονίκη", Zip = "54624", Type = "Διάρρηξη", Priority = "Μεσαία", Desc = "Προσομοιωμένη διάρρηξη σε γραφείο." },
                new { Street = "Ελευθερίου Βενιζέλου 50", Area = "Αμπελόκηποι", Zip = "56123", Type = "Κλοπή", Priority = "Χαμηλή", Desc = "Προσομοιωμένη κλοπή ποδηλάτου." }
            };

            var selected = mockData[_random.Next(mockData.Length)];

            double lat = 40.63, lng = 22.94;
            var geoResult = OfflineGeocoder.Geocode(selected.Street, selected.Area, selected.Zip);
            if (geoResult != null && geoResult.Coordinates.Lat != 0 && geoResult.Coordinates.Lng != 0)
            {
                lat = geoResult.Coordinates.Lat;
                lng = geoResult.Coordinates.Lng;
            }

            var data = new
            {
                Id = 0,
                Date = DateTime.Now.ToUniversalTime(),
                Street = $"{selected.Street}, {selected.Area}, {selected.Zip}",
                Latitude = lat,
                Longitude = lng,
                EventType = selected.Type,
                Description = selected.Desc,
                Priority = selected.Priority,
                Status = "Ενεργό",
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/incidents", data);
                if (response.IsSuccessStatusCode)
                {
                    LoadDashboardData();
                    var toast = new ToastNotificationWindow(selected.Type, selected.Street, selected.Priority);
                    toast.Show();
                }
                else
                {
                    string err = await response.Content.ReadAsStringAsync();
                    MessageBox.Show($"Σφάλμα κατά την προσομοίωση: {err}", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Σφάλμα κατά την επικοινωνία με τον διακομιστή: {ex.Message}", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static T? FindVisualChild<T>(DependencyObject obj) where T : DependencyObject
        {
            if (obj != null)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
                {
                    var child = VisualTreeHelper.GetChild(obj, i);
                    if (child is T t) return t;
                    var childOfChild = FindVisualChild<T>(child);
                    if (childOfChild != null) return childOfChild;
                }
            }
            return null;
        }
    }

    public class PoliceStation
    {
        public string Name { get; }
        public PointLatLng Position { get; }
        public PoliceStation(string name, PointLatLng position)
        {
            Name = name;
            Position = position;
        }
    }

    public class ChartItem
    {
        public string Key { get; set; } = string.Empty;
        public int Count { get; set; }
        public double BarHeight { get; set; }
    }

    // --- VIEW MODELS ---
    public class IncidentViewModel
    {
        public int Id { get; set; }
        public string Street { get; set; } = string.Empty;
        public string EventType { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
    }

    public class UserViewModel
    {
        public string PersistentId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
    }

    // --- CONVERTER ---
    public class PriorityToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            string p = value as string ?? "";
            return p switch
            {
                "Υψηλή" => Brushes.Red,
                "Μεσαία" => Brushes.Orange,
                "Χαμηλή" => Brushes.Green,
                _ => Brushes.Gray
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => throw new NotImplementedException();
    }
}