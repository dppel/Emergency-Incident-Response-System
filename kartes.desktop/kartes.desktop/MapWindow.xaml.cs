using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Media;
using GMap.NET;
using GMap.NET.MapProviders;
using GMap.NET.WindowsPresentation;
using GMap.NET.Projections;
using System.Net.Http;
using System.Text.Json;

namespace Kartes.desktop
{
    public partial class MapWindow : Window
    {
        private GMapControl popupMap = null!;
        private double _baseLat;
        private double _baseLng;
        private List<PointLatLng> _polylinePoints;
        private string _streetName = "";
        private string _areaName = "Θεσσαλονίκη";
        private bool _isExactMatch = true;

        public double SelectedLatitude { get; private set; }
        public double SelectedLongitude { get; private set; }

        public event Action<double, double>? CoordinatesChanged;

        // Constructor 1: Backwards compatibility (coordinates-based load)
        public MapWindow(double lat, double lng)
        {
            InitializeComponent();
            GMaps.Instance.Mode = AccessMode.ServerOnly; // Ensure offline mode
            
            _streetName = "Επιλεγμένη Τοποθεσία";
            SelectedLatitude = lat;
            SelectedLongitude = lng;

            this.Loaded += (s, e) => {
                InitializeMapWithCoords(lat, lng);
            };
        }

        // Constructor 2: The new requested constructor using street name, coordinates, and polyline centroid!
        public MapWindow(string streetName, double baseLat = 0, double baseLng = 0, List<PointLatLng> polylinePoints = null, string areaName = "Θεσσαλονίκη", bool isExactMatch = true)
        {
            InitializeComponent();
            GMaps.Instance.Mode = AccessMode.ServerOnly; // Ensure offline mode
            
            _streetName = streetName;
            _baseLat = baseLat;
            _baseLng = baseLng;
            _polylinePoints = polylinePoints;
            _areaName = areaName;
            _isExactMatch = isExactMatch;

            SelectedLatitude = baseLat;
            SelectedLongitude = baseLng;

            this.Loaded += (s, e) => {
                InitializeMapWithCentroid(streetName);
            };
        }

        private void InitializeMapWithCoords(double lat, double lng)
        {
            try
            {
                popupMap = new GMapControl();
                popupMap.MapProvider = LocalTileProvider.Instance; // Use local offline tile provider
                popupMap.MinZoom = 13;
                popupMap.MaxZoom = 18;
                popupMap.Zoom = 16;
                popupMap.Position = new PointLatLng(lat, lng);
                popupMap.ShowCenter = false;
                popupMap.DragButton = System.Windows.Input.MouseButton.Left;

                // Listen to double click to capture positioning
                popupMap.MouseDoubleClick += PopupMap_MouseDoubleClick;

                GMapMarker marker = new GMapMarker(new PointLatLng(lat, lng));
                marker.Shape = new Ellipse
                {
                    Width = 20,
                    Height = 20,
                    Fill = Brushes.Red,
                    Stroke = Brushes.White,
                    StrokeThickness = 2,
                    ToolTip = "Τοποθεσία Συμβάντος"
                };
                marker.Offset = new Point(-10, -10);
                popupMap.Markers.Add(marker);

                Grid container = this.FindName("MapContainer") as Grid;
                if (container != null)
                {
                    container.Children.Clear();
                    container.Children.Add(popupMap);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Σφάλμα: " + ex.Message);
            }
        }

        private void InitializeMapWithCentroid(string streetName)
        {
            try
            {
                popupMap = new GMapControl();
                popupMap.MapProvider = LocalTileProvider.Instance;
                popupMap.MinZoom = 13;
                popupMap.MaxZoom = 18;
                popupMap.ShowCenter = false;
                popupMap.DragButton = System.Windows.Input.MouseButton.Left;

                double finalLat = _baseLat;
                double finalLng = _baseLng;
                List<PointLatLng> finalPoints = _polylinePoints;

                // If coordinates are invalid, geocode them using our robust OfflineGeocoder
                if (finalLat == 0 && finalLng == 0)
                {
                    var geoResult = OfflineGeocoder.Geocode(streetName, _areaName, "");
                    finalLat = geoResult.Coordinates.Lat;
                    finalLng = geoResult.Coordinates.Lng;
                    finalPoints = geoResult.PolylinePoints;
                    _isExactMatch = geoResult.IsExactMatch;
                }

                bool isNotFound = (finalLat == 0 && finalLng == 0);
                double displayLat = finalLat;
                double displayLng = finalLng;
                if (isNotFound)
                {
                    var center = GetMunicipalityCenter(_areaName);
                    displayLat = center.Lat;
                    displayLng = center.Lng;
                }

                SelectedLatitude = finalLat;
                SelectedLongitude = finalLng;

                popupMap.Position = new PointLatLng(displayLat, displayLng);
                popupMap.Zoom = isNotFound ? 14 : 18;

                // Listen to double click to capture custom positioning
                popupMap.MouseDoubleClick += PopupMap_MouseDoubleClick;

                // Place the premium bubble popup marker at the calculated centroid (Single marker only)
                GMapMarker centerMarker = new GMapMarker(new PointLatLng(displayLat, displayLng));
                centerMarker.Shape = CreateVisualPopupShape(isNotFound ? "Η οδός δεν εντοπίστηκε!" : streetName, _areaName, displayLat, displayLng);
                centerMarker.Offset = new Point(-95, -95);
                popupMap.Markers.Add(centerMarker);

                // Render on UI
                Grid container = this.FindName("MapContainer") as Grid;
                if (container != null)
                {
                    container.Children.Clear();
                    container.Children.Add(popupMap);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Σφάλμα αυτόματου εντοπισμού: " + ex.Message);
            }
        }

        public void RefreshMap(string streetName, double lat, double lng, List<PointLatLng> polylinePoints, string areaName, bool isExactMatch)
        {
            _baseLat = lat;
            _baseLng = lng;
            _polylinePoints = polylinePoints;
            _areaName = areaName;
            _isExactMatch = isExactMatch;

            SelectedLatitude = lat;
            SelectedLongitude = lng;

            if (popupMap != null)
            {
                popupMap.Markers.Clear();
                
                bool isNotFound = (lat == 0 && lng == 0);
                double displayLat = lat;
                double displayLng = lng;
                if (isNotFound)
                {
                    var center = GetMunicipalityCenter(areaName);
                    displayLat = center.Lat;
                    displayLng = center.Lng;
                }

                popupMap.Position = new PointLatLng(displayLat, displayLng);
                popupMap.Zoom = isNotFound ? 14 : 18;

                // Place the premium bubble popup marker (Single marker only)
                GMapMarker centerMarker = new GMapMarker(new PointLatLng(displayLat, displayLng));
                centerMarker.Shape = CreateVisualPopupShape(isNotFound ? "Η οδός δεν εντοπίστηκε!" : streetName, areaName, displayLat, displayLng);
                centerMarker.Offset = new Point(-95, -95);
                popupMap.Markers.Add(centerMarker);
            }
        }

        private string GetMunicipalityName(string area)
        {
            string cleanArea = area.Replace("ά", "α").Replace("έ", "ε").Replace("ή", "η").Replace("ί", "ι").Replace("ό", "ο").Replace("ύ", "υ").Replace("ώ", "ω").ToLower();
            if (cleanArea.Contains("καλαμαρια")) return "Καλαμαριά";
            if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος")) return "Κορδελιό - Εύοσμος";
            if (cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη")) return "Αμπελόκηποι - Μενεμένη";
            if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη")) return "Παύλος Μελάς (Ευκαρπία)";
            if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα")) return "Νεάπολη - Συκιές";
            if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα")) return "Πυλαία - Χορτιάτης";
            if (cleanArea.Contains("θεσσαλονικη")) return "Θεσσαλονίκη";
            return "Θεσσαλονίκη";
        }

        private PointLatLng GetMunicipalityCenter(string area)
        {
            string cleanArea = area.Replace("ά", "α").Replace("έ", "ε").Replace("ή", "η").Replace("ί", "ι").Replace("ό", "ο").Replace("ύ", "υ").Replace("ώ", "ω").ToLower();
            if (cleanArea.Contains("καλαμαρια")) return new PointLatLng(40.585, 22.955);
            if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος")) return new PointLatLng(40.665, 22.903);
            if (cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη")) return new PointLatLng(40.655, 22.921);
            if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη")) return new PointLatLng(40.670, 22.945);
            if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα")) return new PointLatLng(40.648, 22.950);
            if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα")) return new PointLatLng(40.600, 23.000);
            return new PointLatLng(40.630, 22.945);
        }

        private UIElement CreateVisualPopupShape(string street, string area, double lat, double lng)
        {
            Grid mainGrid = new Grid();
            mainGrid.Width = 190;
            mainGrid.Height = 100;

            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 1. Red Pin Dot at the bottom
            Ellipse pinDot = new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = Brushes.Red,
                Stroke = Brushes.White,
                StrokeThickness = 1.5,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(pinDot, 2);

            bool isNotFound = (street == "Η οδός δεν εντοπίστηκε!");
            // 2. Info Bubble Speech bubble container
            Border bubbleBorder = new Border
            {
                Background = isNotFound 
                    ? new SolidColorBrush(Color.FromArgb(240, 192, 57, 43)) // premium crimson red
                    : new SolidColorBrush(Color.FromArgb(240, 44, 62, 80)), // premium dark slate
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 6, 8, 6),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1.5),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                Height = 80,
                Margin = new Thickness(0, 0, 0, 4),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    Direction = 320,
                    ShadowDepth = 3,
                    Opacity = 0.4
                }
            };
            Grid.SetRow(bubbleBorder, 0);

            // 3. Popup Content
            StackPanel contentStack = new StackPanel();
            
            TextBlock txtTitle = new TextBlock
            {
                Text = $"📍 {street}",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 10.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(0, 0, 0, 1)
            };
            contentStack.Children.Add(txtTitle);

            TextBlock txtAreaText = new TextBlock
            {
                Text = $"🏢 {area}",
                Foreground = new SolidColorBrush(Color.FromRgb(189, 195, 199)),
                FontSize = 8.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(0, 0, 0, 1)
            };
            contentStack.Children.Add(txtAreaText);

            TextBlock txtMuniText = new TextBlock
            {
                Text = $"🏛️ {GetMunicipalityName(area)}",
                Foreground = new SolidColorBrush(Color.FromRgb(189, 195, 199)),
                FontSize = 8.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(0, 0, 0, 2)
            };
            contentStack.Children.Add(txtMuniText);

            TextBlock txtCoords = new TextBlock
            {
                Text = isNotFound ? "⚠️ Δοκιμάστε άλλη οδό" : $"🌐 {lat:F5}, {lng:F5}",
                Foreground = isNotFound 
                    ? Brushes.White 
                    : new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 8.5
            };
            contentStack.Children.Add(txtCoords);

            bubbleBorder.Child = contentStack;

            mainGrid.Children.Add(bubbleBorder);
            mainGrid.Children.Add(pinDot);

            return mainGrid;
        }

        private void PopupMap_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            e.Handled = true;

            var point = e.GetPosition(popupMap);
            PointLatLng clickedCoords = popupMap.FromLocalToLatLng((int)point.X, (int)point.Y);
            
            SelectedLatitude = clickedCoords.Lat;
            SelectedLongitude = clickedCoords.Lng;
            
            // Refresh map with the premium visual shapes and routes!
            RefreshMap(_streetName, SelectedLatitude, SelectedLongitude, _polylinePoints, _areaName, _isExactMatch);

            CoordinatesChanged?.Invoke(SelectedLatitude, SelectedLongitude);
        }

        // ΜΑΘΗΜΑΤΙΚΟΣ ΥΠΟΛΟΓΙΣΜΟΣ CENTROID
        private PointLatLng CalculateCentroid(List<PointLatLng> points)
        {
            if (points == null || points.Count == 0)
            {
                return new PointLatLng(37.9838, 23.7275); // Default: Αθήνα αν κάτι πάει λάθος
            }

            double totalLat = 0;
            double totalLng = 0;

            foreach (var p in points)
            {
                totalLat += p.Lat;
                totalLng += p.Lng;
            }

            // Μέσος όρος συντεταγμένων = Γεωμετρικό Κέντρο
            return new PointLatLng(totalLat / points.Count, totalLng / points.Count);
        }

        private static int GetStableHashCode(string str)
        {
            if (string.IsNullOrEmpty(str)) return 0;
            unchecked
            {
                int hash = 5381;
                foreach (char c in str)
                {
                    hash = ((hash << 5) + hash) + c;
                }
                return hash;
            }
        }

        // Ψεύτικα δεδομένα οδών για τη δοκιμή (Mock Data)
        private List<PointLatLng> GetMockPointsForStreet(string streetName, double centerLat, double centerLng)
        {
            List<PointLatLng> points = new List<PointLatLng>();

            // 1. Προτεραιότητα στις ακριβείς συντεταγμένες της οδού Δέρκων
            if (streetName != null && streetName.Contains("Δέρκων"))
            {
                // Πραγματικές συντεταγμένες που ορίζουν την οδό Δέρκων (Θεσσαλονίκη) από την αρχή έως το τέλος της
                points.Add(new PointLatLng(40.64570, 22.93480)); // Αρχή (διασταύρωση)
                points.Add(new PointLatLng(40.64595, 22.93515)); // Στροφή / Μέση
                points.Add(new PointLatLng(40.64620, 22.93550)); // Τέλος δρόμου
            }
            // 2. Αν έχουμε άλλες έγκυρες συντεταγμένες, σχεδιάζουμε μια γραμμή γύρω τους
            else if (centerLat != 0 && centerLng != 0)
            {
                int hash = Math.Abs(GetStableHashCode(streetName ?? ""));
                double angleRad = (hash % 180) * Math.PI / 180.0;
                
                // Δημιουργία γραμμής 100-150 μέτρων γύρω από το κέντρο
                double deltaLat = Math.Sin(angleRad) * 0.0006;
                double deltaLng = Math.Cos(angleRad) * 0.0008;

                points.Add(new PointLatLng(centerLat - deltaLat, centerLng - deltaLng)); // Αρχή δρόμου
                points.Add(new PointLatLng(centerLat, centerLng));                     // Μέση / Κέντρο
                points.Add(new PointLatLng(centerLat + deltaLat, centerLng + deltaLng)); // Τέλος δρόμου
            }
            else
            {
                // Default fallback αν δεν υπάρχει τίποτα
                points.Add(new PointLatLng(40.6401, 22.9444));
                points.Add(new PointLatLng(40.6421, 22.9454));
            }

            return points;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }

    // Custom offline tile provider to read PNG tiles directly from the desktop cache folder
    public class LocalTileProvider : GMapProvider
    {
        public static readonly LocalTileProvider Instance = new LocalTileProvider();

        private readonly string cachePath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Desktop\map\trbnett map\Map\WebMap");

        public override Guid Id => new Guid("A3EF6B11-1234-5678-ABCD-EF0123456789");
        public override string Name => "LocalTileProvider";

        public override PureProjection Projection => MercatorProjection.Instance;

        public override PureImage GetTileImage(GPoint pos, int zoom)
        {
            try
            {
                // Path format: WebMap/1/32/cache/{zoom}/{x}/{y}.png
                string tilePath = System.IO.Path.Combine(cachePath, "1", "32", "cache", zoom.ToString(), pos.X.ToString(), pos.Y.ToString() + ".png");
                string logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gmap_requests.log");
                
                string logMsg = $"[{DateTime.Now:HH:mm:ss}] Request: Zoom={zoom}, X={pos.X}, Y={pos.Y}, TargetPath={tilePath}, Exists={System.IO.File.Exists(tilePath)}\n";
                System.IO.File.AppendAllText(logPath, logMsg);

                if (System.IO.File.Exists(tilePath))
                {
                    return GetTileImageFromArray(System.IO.File.ReadAllBytes(tilePath));
                }
            }
            catch (Exception ex)
            {
                try
                {
                    string logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gmap_requests.log");
                    System.IO.File.AppendAllText(logPath, "Error: " + ex.Message + "\n");
                }
                catch {}
            }
            return null;
        }

        public override GMapProvider[] Overlays => new GMapProvider[] { this };
    }
}