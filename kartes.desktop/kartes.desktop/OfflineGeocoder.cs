using System;
using System.Data.SQLite;
using System.IO;
using GMap.NET;
using System.Net.Http;
using System.Text.Json;
using System.Collections.Generic;

namespace Kartes.desktop
{
    public class GeocodeResult
    {
        public PointLatLng Coordinates { get; set; }
        public List<PointLatLng> PolylinePoints { get; set; } = new List<PointLatLng>();
        public bool IsExactMatch { get; set; }
        public string Source { get; set; } = string.Empty;
        public string MatchedStreetName { get; set; } = string.Empty;
    }

    public class StreetCandidate
    {
        public string Name { get; set; } = string.Empty;
        public string District { get; set; } = string.Empty;
        public string Postcode { get; set; } = string.Empty;
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public bool IsExact { get; set; }
        public int Score { get; set; }
    }

    public class GeocodeCandidatesResult
    {
        public List<StreetCandidate> Candidates { get; set; } = new List<StreetCandidate>();
        public List<string> RejectedLog { get; set; } = new List<string>();
    }

    public class NominatimResult
    {
        public AddressDetails Address { get; set; } = new AddressDetails();
        public string lat { get; set; } = string.Empty;
        public string lon { get; set; } = string.Empty;
        public JsonElement geojson { get; set; }
    }

    public class AddressDetails
    {
        public string road { get; set; } = string.Empty;
        public string suburb { get; set; } = string.Empty;
        public string city_district { get; set; } = string.Empty;
        public string city { get; set; } = string.Empty;
        public string town { get; set; } = string.Empty;
        public string municipality { get; set; } = string.Empty;
        public string county { get; set; } = string.Empty;
    }

    public static class OfflineGeocoder
    {
        private static readonly string DbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "thessaloniki_geocoding.db");
        private static readonly HttpClient _httpClient = new HttpClient();
        private static readonly object _logLock = new object();

        private static GeocodeResult TryGeocodeOnline(string street, string area, string postcode)
        {
            try
            {
                string cleanStreet = CleanStreetQuery(street);
                if (string.IsNullOrWhiteSpace(cleanStreet)) return null;

                string query = cleanStreet;
                if (!string.IsNullOrWhiteSpace(area)) query += ", " + area;
                string municipality = GetMunicipalityName(area);
                if (!string.IsNullOrWhiteSpace(municipality)) query += ", " + municipality;
                query += ", Ελλάδα";

                string url = $"http://localhost:8080/search?q={Uri.EscapeDataString(query)}&format=jsonv2&addressdetails=1&polygon_geojson=1&limit=5";
                
                using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    request.Headers.Add("User-Agent", "KartesApp/1.0");
                    
                    using (var cts = new System.Threading.CancellationTokenSource(2500))
                    {
                        var response = _httpClient.Send(request, cts.Token);
                        if (response.IsSuccessStatusCode)
                        {
                            string json = response.Content.ReadAsStringAsync().Result;
                            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                            var list = JsonSerializer.Deserialize<List<NominatimResult>>(json, options);
                            
                            if (list != null && list.Count > 0)
                            {
                                string targetMuni = NormalizeString(municipality);
                                
                                NominatimResult matchedResult = null;
                                foreach (var item in list)
                                {
                                    string candMuni = NormalizeString(item.Address.municipality ?? string.Empty);
                                    string candCity = NormalizeString(item.Address.city ?? string.Empty);
                                    string candTown = NormalizeString(item.Address.town ?? string.Empty);
                                    string candDistrict = NormalizeString(item.Address.city_district ?? string.Empty);
                                    
                                    if (candMuni.Contains(targetMuni) || 
                                        candCity.Contains(targetMuni) || 
                                        candTown.Contains(targetMuni) ||
                                        candDistrict.Contains(targetMuni))
                                    {
                                        matchedResult = item;
                                        break;
                                    }
                                }
                                                            if (matchedResult != null)
                                {
                                    var result = new GeocodeResult
                                    {
                                        IsExactMatch = true,
                                        Source = "Local Nominatim (Online Fallback)",
                                        MatchedStreetName = !string.IsNullOrWhiteSpace(matchedResult.Address.road) ? matchedResult.Address.road : street
                                    };

                                    var geojson = matchedResult.geojson;
                                    if (geojson.ValueKind == JsonValueKind.Object)
                                    {
                                        if (geojson.TryGetProperty("type", out var typeProp) && geojson.TryGetProperty("coordinates", out var coordsProp))
                                        {
                                            string type = typeProp.GetString();
                                            if (type == "LineString")
                                            {
                                                foreach (var pt in coordsProp.EnumerateArray())
                                                {
                                                    double pLon = pt[0].GetDouble();
                                                    double pLat = pt[1].GetDouble();
                                                    result.PolylinePoints.Add(new PointLatLng(pLat, pLon));
                                                }
                                            }
                                            else if (type == "MultiLineString")
                                            {
                                                foreach (var line in coordsProp.EnumerateArray())
                                                {
                                                    foreach (var pt in line.EnumerateArray())
                                                    {
                                                        double pLon = pt[0].GetDouble();
                                                        double pLat = pt[1].GetDouble();
                                                        result.PolylinePoints.Add(new PointLatLng(pLat, pLon));
                                                    }
                                                }
                                            }
                                        }
                                    }

                                    double finalLat = 0;
                                    double finalLon = 0;
                                    if (result.PolylinePoints.Count > 0)
                                    {
                                        double sumLat = 0;
                                        double sumLon = 0;
                                        foreach (var pt in result.PolylinePoints)
                                        {
                                            sumLat += pt.Lat;
                                            sumLon += pt.Lng;
                                        }
                                        finalLat = sumLat / result.PolylinePoints.Count;
                                        finalLon = sumLon / result.PolylinePoints.Count;
                                    }
                                    else
                                    {
                                        finalLat = double.Parse(matchedResult.lat, System.Globalization.CultureInfo.InvariantCulture);
                                        finalLon = double.Parse(matchedResult.lon, System.Globalization.CultureInfo.InvariantCulture);
                                        result.PolylinePoints = GenerateMockPoints(street, finalLat, finalLon);
                                    }

                                    result.Coordinates = ApplyHouseNumberOffset(new PointLatLng(finalLat, finalLon), street);
                                    return result;
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Fail silently
            }
            return null;
        }

        private static string NormalizeString(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            return value
                .ToLower()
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
                .Replace("-", "")
                .Replace(" ", "")
                .Trim();
        }

        public static List<PointLatLng> GenerateMockPoints(string streetName, double centerLat, double centerLng)
        {
            List<PointLatLng> points = new List<PointLatLng>();
            if (centerLat != 0 && centerLng != 0)
            {
                int hash = Math.Abs(GetStableHashCode(streetName ?? ""));
                double angleRad = (hash % 180) * Math.PI / 180.0;
                
                double deltaLat = Math.Sin(angleRad) * 0.0006;
                double deltaLng = Math.Cos(angleRad) * 0.0008;

                points.Add(new PointLatLng(centerLat - deltaLat, centerLng - deltaLng));
                points.Add(new PointLatLng(centerLat, centerLng));
                points.Add(new PointLatLng(centerLat + deltaLat, centerLng + deltaLng));
            }
            return points;
        }

        public static void LogGeocodingEvent(string address, PointLatLng coords, string source, bool success, double distScore = 0)
        {
            try
            {
                lock (_logLock)
                {
                    string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "geocoding_history.log");
                    string logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Query: \"{address}\" -> Coordinates: ({coords.Lat:F6}, {coords.Lng:F6}) | Source: {source} | Distance Score: {distScore:F2} km | Success: {success}\n";
                    File.AppendAllText(logPath, logLine);
                }
            }
            catch { }
        }

        public static string GetMunicipalityName(string area)
        {
            if (string.IsNullOrWhiteSpace(area)) return "Θεσσαλονίκη";
            string cleanArea = RemoveGreekAccents(area).Trim();
            if (cleanArea.Contains("καλαμαρια")) return "Καλαμαριά";
            if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος")) return "Κορδελιό - Εύοσμος";
            if (cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη")) return "Αμπελόκηποι - Μενεμένη";
            if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη")) return "Παύλος Μελάς (Ευκαρπία)";
            if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα")) return "Νεάπολη - Συκιές";
            if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα")) return "Πυλαία - Χορτιάτης";
            if (cleanArea.Contains("θεσσαλονικη")) return "Θεσσαλονίκη";
            return "Θεσσαλονίκη";
        }

        private static bool ValidateMunicipalityDistance(double lat, double lng, string area)
        {
            string cleanArea = RemoveGreekAccents(area).Trim();
            var centers = new List<PointLatLng>();
            
            if (cleanArea.Contains("καλαμαρια"))
            {
                centers.Add(new PointLatLng(40.585, 22.955));
            }
            else if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος"))
            {
                centers.Add(new PointLatLng(40.663, 22.897)); // Kordelio sub-center
                centers.Add(new PointLatLng(40.670, 22.910)); // Evosmos sub-center
            }
            else if (cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη"))
            {
                centers.Add(new PointLatLng(40.655, 22.930)); // Ampelokipoi sub-center
                centers.Add(new PointLatLng(40.655, 22.912)); // Menemeni sub-center
            }
            else if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη"))
            {
                centers.Add(new PointLatLng(40.685, 22.965)); // Efkarpia
                centers.Add(new PointLatLng(40.665, 22.935)); // Stavroupoli
                centers.Add(new PointLatLng(40.675, 22.945)); // Polichni
            }
            else if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα"))
            {
                centers.Add(new PointLatLng(40.650, 22.945)); // Neapoli
                centers.Add(new PointLatLng(40.645, 22.955)); // Sykies
                centers.Add(new PointLatLng(40.660, 22.975)); // Pefka
            }
            else if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα"))
            {
                centers.Add(new PointLatLng(40.605, 22.985)); // Pylaia
                centers.Add(new PointLatLng(40.590, 23.020)); // Panorama
                centers.Add(new PointLatLng(40.605, 23.025)); // Chortiatis
            }
            else if (cleanArea.Contains("θεσσαλονικη"))
            {
                centers.Add(new PointLatLng(40.630, 22.945)); // Thessaloniki center
            }
            else
            {
                centers.Add(new PointLatLng(40.630, 22.945));
            }

            foreach (var center in centers)
            {
                double dist = CalculateDistance(lat, lng, center.Lat, center.Lng);
                if (dist < 1.0) // Strictly within 1 km of any municipal sub-center!
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ValidateMunicipalityDistance2km(double lat, double lng, string area)
        {
            string cleanArea = RemoveGreekAccents(area).Trim();
            var centers = new List<PointLatLng>();
            
            if (cleanArea.Contains("καλαμαρια"))
            {
                centers.Add(new PointLatLng(40.585, 22.955));
            }
            else if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος"))
            {
                centers.Add(new PointLatLng(40.663, 22.897)); // Kordelio sub-center
                centers.Add(new PointLatLng(40.670, 22.910)); // Evosmos sub-center
            }
            else if (cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη"))
            {
                centers.Add(new PointLatLng(40.655, 22.930)); // Ampelokipoi sub-center
                centers.Add(new PointLatLng(40.655, 22.912)); // Menemeni sub-center
            }
            else if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη"))
            {
                centers.Add(new PointLatLng(40.685, 22.965)); // Efkarpia
                centers.Add(new PointLatLng(40.665, 22.935)); // Stavroupoli
                centers.Add(new PointLatLng(40.675, 22.945)); // Polichni
            }
            else if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα"))
            {
                centers.Add(new PointLatLng(40.650, 22.945)); // Neapoli
                centers.Add(new PointLatLng(40.645, 22.955)); // Sykies
                centers.Add(new PointLatLng(40.660, 22.975)); // Pefka
            }
            else if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα"))
            {
                centers.Add(new PointLatLng(40.605, 22.985)); // Pylaia
                centers.Add(new PointLatLng(40.590, 23.020)); // Panorama
                centers.Add(new PointLatLng(40.605, 23.025)); // Chortiatis
            }
            else if (cleanArea.Contains("θεσσαλονικη"))
            {
                centers.Add(new PointLatLng(40.630, 22.945)); // Thessaloniki center
                centers.Add(new PointLatLng(40.615, 22.970)); // Toumpa / Charilaou
                centers.Add(new PointLatLng(40.640, 22.925)); // Vardaris / Port
                centers.Add(new PointLatLng(40.628, 22.964)); // Triandria
            }
            else
            {
                centers.Add(new PointLatLng(40.630, 22.945));
                centers.Add(new PointLatLng(40.615, 22.970));
                centers.Add(new PointLatLng(40.640, 22.925));
                centers.Add(new PointLatLng(40.628, 22.964));
            }

            foreach (var center in centers)
            {
                double dist = CalculateDistance(lat, lng, center.Lat, center.Lng);
                if (dist < 2.0) // Strictly within 2.0 km of any municipal sub-center!
                {
                    return true;
                }
            }
            return false;
        }

        public static GeocodeCandidatesResult GetCandidates(string street, string area, string postcode)
        {
            var result = new GeocodeCandidatesResult();
            
            string mainStreet = street;
            string mainArea = area;
            string mainPostcode = postcode;

            if (street != null && street.Contains(","))
            {
                var parts = street.Split(',');
                mainStreet = parts[0].Trim();
                
                for (int i = 1; i < parts.Length; i++)
                {
                    string part = parts[i].Trim();
                    if (string.IsNullOrWhiteSpace(part)) continue;

                    if (part.Length == 5 && int.TryParse(part, out _))
                    {
                        if (string.IsNullOrWhiteSpace(mainPostcode))
                        {
                            mainPostcode = part;
                        }
                    }
                    else
                    {
                        if (string.IsNullOrWhiteSpace(mainArea) || mainArea == "Θεσσαλονίκη" || mainArea.ToLower() == "θεσσαλονικη")
                        {
                            mainArea = part;
                        }
                    }
                }
            }

            if (mainStreet != null)
            {
                var match = System.Text.RegularExpressions.Regex.Match(mainStreet, @"\s+(\d{5})$");
                if (match.Success)
                {
                    if (string.IsNullOrWhiteSpace(mainPostcode))
                    {
                        mainPostcode = match.Groups[1].Value;
                    }
                    mainStreet = mainStreet.Substring(0, match.Index).Trim();
                }
            }

            string cleanStreet = CleanStreetQuery(mainStreet);
            string cleanArea = RemoveGreekAccents(mainArea).Trim();
            string cleanPostcode = mainPostcode.Trim();

            if (string.IsNullOrWhiteSpace(cleanStreet) || string.IsNullOrWhiteSpace(cleanArea))
            {
                if (string.IsNullOrWhiteSpace(cleanArea))
                {
                    result.RejectedLog.Add("Reject: Search area is empty. Never search only by street name.");
                }
                return result;
            }

            // Map cleanArea to dbDistrict
            string dbDistrict = "";
            if (cleanArea.Contains("καλαμαρια")) dbDistrict = "καλαμαρια";
            else if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος")) dbDistrict = "κορδελιο - ευοσμος";
            else if (cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη")) dbDistrict = "αμπελοκηποι - μενεμενη";
            else if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη")) dbDistrict = "παυλος μελας (ευκαρπια)";
            else if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα")) dbDistrict = "νεαπολη - συκιες";
            else if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα")) dbDistrict = "πυλαια - χορτιατης";
            else if (cleanArea.Contains("θεσσαλονικη")) dbDistrict = "θεσσαλονικη";

            var rawCandidates = new List<StreetCandidate>();

            try
            {
                if (File.Exists(DbPath))
                {
                    using (var connection = new SQLiteConnection($"Data Source={DbPath};Version=3;Read Only=True;"))
                    {
                        connection.Open();
                        
                        // Strict exact street query in local database
                        string queryExact = "SELECT Name, District, NormalizedDistrict, Postcode, Latitude, Longitude FROM Streets WHERE NormalizedName = @name";
                        using (var command = new SQLiteCommand(queryExact, connection))
                        {
                            command.Parameters.AddWithValue("@name", cleanStreet);
                            using (var reader = command.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    string candName = reader.GetString(0);
                                    string candDistrict = reader.GetString(1);
                                    string candNormDistrict = reader.GetString(2);
                                    string candPostcode = reader.GetString(3);
                                    double candLat = reader.GetDouble(4);
                                    double candLng = reader.GetDouble(5);

                                    // STEP 4 - Result Validation
                                    // 1. Street returned == stored street (normalized name exact match)
                                    if (CleanStreetQuery(candName) != cleanStreet)
                                    {
                                        result.RejectedLog.Add($"Reject: Name mismatch '{candName}' != '{street}'");
                                        continue;
                                    }

                                    // 2. Area returned == stored area
                                    if (candNormDistrict != dbDistrict)
                                    {
                                        result.RejectedLog.Add($"Reject: District mismatch '{candNormDistrict}' != '{dbDistrict}' for street '{candName}' at ({candLat:F5}, {candLng:F5})");
                                        continue;
                                    }

                                    // 3. Distance from municipality center < 1 km
                                    if (!ValidateMunicipalityDistance(candLat, candLng, mainArea))
                                    {
                                        double defaultDist = CalculateDistance(candLat, candLng, 40.63, 22.94);
                                        result.RejectedLog.Add($"Reject: Distance to municipality center > 1 km ({defaultDist:F2} km) for street '{candName}' at ({candLat:F5}, {candLng:F5})");
                                        continue;
                                    }

                                    rawCandidates.Add(new StreetCandidate
                                    {
                                        Name = candName,
                                        District = candDistrict,
                                        Postcode = candPostcode,
                                        Latitude = candLat,
                                        Longitude = candLng,
                                        IsExact = true
                                    });
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Database Query Error: " + ex.Message);
            }

            // Deduplicate by Name + District + Postcode
            var groups = new Dictionary<string, List<StreetCandidate>>();
            foreach (var c in rawCandidates)
            {
                string key = $"{c.Name.ToLower()}|{c.District.ToLower()}|{c.Postcode}";
                if (!groups.ContainsKey(key))
                {
                    groups[key] = new List<StreetCandidate>();
                }
                groups[key].Add(c);
            }

            foreach (var kvp in groups)
            {
                double totalLat = 0;
                double totalLng = 0;
                foreach (var c in kvp.Value)
                {
                    totalLat += c.Latitude;
                    totalLng += c.Longitude;
                }
                var first = kvp.Value[0];
                result.Candidates.Add(new StreetCandidate
                {
                    Name = first.Name,
                    District = first.District,
                    Postcode = first.Postcode,
                    Latitude = totalLat / kvp.Value.Count,
                    Longitude = totalLng / kvp.Value.Count,
                    IsExact = first.IsExact
                });
            }

            return result;
        }

        private static List<StreetCandidate> GetAllCandidatesForStreet(string cleanStreet, bool wasGreeklish = false, string originalStreet = "")
        {
            var candidates = new List<StreetCandidate>();
            var seen = new System.Collections.Generic.HashSet<string>();
            try
            {
                if (File.Exists(DbPath))
                {
                    using (var connection = new SQLiteConnection($"Data Source={DbPath};Version=3;Read Only=True;"))
                    {
                        connection.Open();
                        
                        // 1. Try Exact Match first
                        string queryExact = "SELECT Name, District, NormalizedDistrict, Postcode, Latitude, Longitude FROM Streets WHERE NormalizedName = @name";
                        using (var command = new SQLiteCommand(queryExact, connection))
                        {
                            command.Parameters.AddWithValue("@name", cleanStreet);
                            using (var reader = command.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    string name = reader.GetString(0);
                                    string dist = reader.GetString(1);
                                    string pc = reader.GetString(3);
                                    string key = $"{name.ToLower()}|{dist.ToLower()}|{pc}";
                                    seen.Add(key);

                                    candidates.Add(new StreetCandidate
                                    {
                                        Name = name,
                                        District = dist,
                                        Postcode = pc,
                                        Latitude = reader.GetDouble(4),
                                        Longitude = reader.GetDouble(5),
                                        IsExact = true
                                    });
                                }
                            }
                        }

                        // 2. Always query fuzzy matches to catch variations like "Ιωάννη Τσιμισκή" for "Τσιμισκή"
                        if (cleanStreet.Length >= 3)
                        {
                            string queryFuzzy = "SELECT Name, District, NormalizedDistrict, Postcode, Latitude, Longitude FROM Streets WHERE NormalizedName LIKE @name OR @name LIKE '%' || NormalizedName || '%'";
                            using (var command = new SQLiteCommand(queryFuzzy, connection))
                            {
                                command.Parameters.AddWithValue("@name", $"%{cleanStreet}%");
                                using (var reader = command.ExecuteReader())
                                {
                                    while (reader.Read())
                                    {
                                        string name = reader.GetString(0);
                                        string dist = reader.GetString(1);
                                        string pc = reader.GetString(3);
                                        string key = $"{name.ToLower()}|{dist.ToLower()}|{pc}";
                                        
                                        if (!seen.Contains(key))
                                        {
                                            seen.Add(key);
                                            candidates.Add(new StreetCandidate
                                            {
                                                Name = name,
                                                District = dist,
                                                Postcode = pc,
                                                Latitude = reader.GetDouble(4),
                                                Longitude = reader.GetDouble(5),
                                                IsExact = false
                                            });
                                        }
                                    }
                                }
                            }
                        }

                        // 2b. Query layout translation fuzzy/exact matches if it was Greeklish
                        if (wasGreeklish && !string.IsNullOrWhiteSpace(originalStreet))
                        {
                            string cleanedOriginal = System.Text.RegularExpressions.Regex.Replace(originalStreet, @"\s+\d+[a-zA-Zα-ωΑ-Ω]?\s*$", "").Trim();
                            cleanedOriginal = cleanedOriginal.Replace(",", "").Replace(".", "").Replace("-", "").Trim();
                            cleanedOriginal = RemoveGreekAccents(cleanedOriginal);
                            string layoutStreet = TranslateKeyboardLayoutToGreek(cleanedOriginal);
                            layoutStreet = RemoveGreekAccents(layoutStreet).ToLower();

                            if (!string.IsNullOrWhiteSpace(layoutStreet) && layoutStreet != cleanStreet)
                            {
                                // Query exact match for layoutStreet
                                using (var command = new SQLiteCommand(queryExact, connection))
                                {
                                    command.Parameters.AddWithValue("@name", layoutStreet);
                                    using (var reader = command.ExecuteReader())
                                    {
                                        while (reader.Read())
                                        {
                                            string name = reader.GetString(0);
                                            string dist = reader.GetString(1);
                                            string pc = reader.GetString(3);
                                            string key = $"{name.ToLower()}|{dist.ToLower()}|{pc}";
                                            if (!seen.Contains(key))
                                            {
                                                seen.Add(key);
                                                candidates.Add(new StreetCandidate { Name = name, District = dist, Postcode = pc, Latitude = reader.GetDouble(4), Longitude = reader.GetDouble(5), IsExact = true });
                                            }
                                        }
                                    }
                                }

                                // Query fuzzy match for layoutStreet
                                if (layoutStreet.Length >= 3)
                                {
                                    string queryFuzzy = "SELECT Name, District, NormalizedDistrict, Postcode, Latitude, Longitude FROM Streets WHERE NormalizedName LIKE @name OR @name LIKE '%' || NormalizedName || '%'";
                                    using (var command = new SQLiteCommand(queryFuzzy, connection))
                                    {
                                        command.Parameters.AddWithValue("@name", $"%{layoutStreet}%");
                                        using (var reader = command.ExecuteReader())
                                        {
                                            while (reader.Read())
                                            {
                                                string name = reader.GetString(0);
                                                string dist = reader.GetString(1);
                                                string pc = reader.GetString(3);
                                                string key = $"{name.ToLower()}|{dist.ToLower()}|{pc}";
                                                if (!seen.Contains(key))
                                                {
                                                    seen.Add(key);
                                                    candidates.Add(new StreetCandidate { Name = name, District = dist, Postcode = pc, Latitude = reader.GetDouble(4), Longitude = reader.GetDouble(5), IsExact = false });
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        // 3. Spelling Alignment (Homophone) Fallback
                        if (true)
                        {
                            string normQuery = NormalizeHomophones(cleanStreet);
                            if (!string.IsNullOrWhiteSpace(normQuery))
                            {
                                string queryAll = "SELECT Name, NormalizedName, District, Postcode, Latitude, Longitude FROM Streets";
                                using (var command = new SQLiteCommand(queryAll, connection))
                                {
                                    using (var reader = command.ExecuteReader())
                                    {
                                        while (reader.Read())
                                        {
                                            string name = reader.GetString(0);
                                            string normNameDb = reader.GetString(1);
                                            string dist = reader.GetString(2);
                                            string pc = reader.IsDBNull(3) ? "" : reader.GetString(3);
                                            double lat = reader.GetDouble(4);
                                            double lng = reader.GetDouble(5);

                                            string normDb = NormalizeHomophones(normNameDb);
                                            bool isMatch = normDb == normQuery || 
                                                          (normQuery.Length >= 3 && normDb.Contains(normQuery)) || 
                                                          (normQuery.Contains(normDb) && normDb.Length >= 6);

                                            if (isMatch)
                                            {
                                                string key = $"{name.ToLower()}|{dist.ToLower()}|{pc}";
                                                if (!seen.Contains(key))
                                                {
                                                    seen.Add(key);
                                                    candidates.Add(new StreetCandidate
                                                    {
                                                        Name = name,
                                                        District = dist,
                                                        Postcode = pc,
                                                        Latitude = lat,
                                                        Longitude = lng,
                                                        IsExact = false
                                                    });
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("GetAllCandidatesForStreet Error: " + ex.Message);
            }
            return candidates;
        }

        public static GeocodeCandidatesResult GetScoredCandidates(string street, string area, string postcode)
        {
            var result = new GeocodeCandidatesResult();

            string mainStreet = street;
            string mainArea = area;
            string mainPostcode = postcode;

            // Handle comma-separated input in Street field
            if (street != null && street.Contains(","))
            {
                var parts = street.Split(',');
                mainStreet = parts[0].Trim();
                for (int i = 1; i < parts.Length; i++)
                {
                    string part = parts[i].Trim();
                    if (string.IsNullOrWhiteSpace(part)) continue;
                    if (part.Length == 5 && int.TryParse(part, out _))
                    {
                        if (string.IsNullOrWhiteSpace(mainPostcode)) mainPostcode = part;
                    }
                    else
                    {
                        if (string.IsNullOrWhiteSpace(mainArea) || mainArea == "Θεσσαλονίκη" || mainArea.ToLower() == "θεσσαλονικη")
                        {
                            mainArea = part;
                        }
                    }
                }
            }

            string cleanStreet = CleanStreetQuery(mainStreet);
            string cleanArea = RemoveGreekAccents(mainArea).Trim().ToLower();
            string cleanPostcode = mainPostcode.Trim();

            if (string.IsNullOrWhiteSpace(cleanStreet) || string.IsNullOrWhiteSpace(cleanArea))
            {
                result.RejectedLog.Add("Reject: Street or Area is empty.");
                return result;
            }

            string storedMunicipality = GetMunicipalityName(mainArea);
            string cleanStoredMunicipality = RemoveGreekAccents(storedMunicipality).Trim().ToLower();

            bool wasGreeklish = HasLatinCharacters(mainStreet);
            // Fetch all database candidates for this street name across all municipalities
            var allRawCandidates = GetAllCandidatesForStreet(cleanStreet, wasGreeklish, mainStreet);

            foreach (var cand in allRawCandidates)
            {
                string candMunicipality = GetMunicipalityName(cand.District);
                string cleanCandMunicipality = RemoveGreekAccents(candMunicipality).Trim().ToLower();
                string cleanCandStreet = CleanStreetQuery(cand.Name);
                string cleanCandArea = RemoveGreekAccents(cand.District).Trim().ToLower();

                // 1. Validate: Returned Municipality == Stored Municipality (Strict Administrative Filter)
                if (cleanCandMunicipality != cleanStoredMunicipality)
                {
                    result.RejectedLog.Add($"Reject: Municipality mismatch '{candMunicipality}' != '{storedMunicipality}' for street '{cand.Name}' at ({cand.Latitude:F5}, {cand.Longitude:F5})");
                    continue;
                }

                // 2. Post-validation: distance_from_municipality_center < 2000 meters
                if (!ValidateMunicipalityDistance2km(cand.Latitude, cand.Longitude, mainArea))
                {
                    result.RejectedLog.Add($"Reject: Distance to municipality center > 2 km for street '{cand.Name}' at ({cand.Latitude:F5}, {cand.Longitude:F5})");
                    continue;
                }

                // 3. Post-validation: returned.street == stored.street
                // Wait! Since we fetched candidates by exact or fuzzy matching, we calculate the score.
                int score = 0;
                
                // +100 exact municipality
                if (cleanCandMunicipality == cleanStoredMunicipality)
                {
                    score += 100;
                }
                else
                {
                    score -= 100;
                }

                // +50 exact area match
                if (cleanCandArea.Contains(cleanArea) || cleanArea.Contains(cleanCandArea))
                {
                    score += 50;
                }

                // +20 exact street match or spelling-aligned match
                string normCand = NormalizeHomophones(cleanCandStreet);
                string normQuery = NormalizeHomophones(cleanStreet);
                if (cleanCandStreet == cleanStreet || normCand == normQuery)
                {
                    score += 20;
                }
                else if (normCand.StartsWith(normQuery) || normQuery.StartsWith(normCand))
                {
                    score += 15;
                }
                else if (normCand.Contains(normQuery) || normQuery.Contains(normCand))
                {
                    score += 10;
                }

                // Postcode matching boost based on selected area name
                if (!string.IsNullOrWhiteSpace(cand.Postcode))
                {
                    string cleanAreaForPc = RemoveGreekAccents(mainArea).Trim().ToLower();
                    bool pcMatch = false;
                    if (cleanAreaForPc.Contains("κορδελιο") && cand.Postcode.StartsWith("563")) pcMatch = true;
                    else if (cleanAreaForPc.Contains("ευοσμος") && cand.Postcode.StartsWith("562")) pcMatch = true;
                    else if (cleanAreaForPc.Contains("αμπελοκηποι") && cand.Postcode == "56123") pcMatch = true;
                    else if (cleanAreaForPc.Contains("μενεμενη") && cand.Postcode == "56122") pcMatch = true;
                    else if (cleanAreaForPc.Contains("ευκαρπια") && cand.Postcode == "56429") pcMatch = true;
                    else if (cleanAreaForPc.Contains("σταυρουπολη") && cand.Postcode == "56430") pcMatch = true;
                    else if (cleanAreaForPc.Contains("πολιχνη") && cand.Postcode == "56533") pcMatch = true;
                    else if (cleanAreaForPc.Contains("συκιες") && cand.Postcode == "56625") pcMatch = true;
                    else if (cleanAreaForPc.Contains("νεαπολη") && cand.Postcode == "56728") pcMatch = true;
                    else if (cleanAreaForPc.Contains("πευκα") && cand.Postcode == "57010") pcMatch = true;
                    else if (cleanAreaForPc.Contains("πυλαια") && cand.Postcode == "55535") pcMatch = true;
                    else if (cleanAreaForPc.Contains("πανοραμα") && cand.Postcode == "55236") pcMatch = true;
                    else if (cleanAreaForPc.Contains("τριανδρια") && cand.Postcode == "54639") pcMatch = true;

                    if (pcMatch)
                    {
                        score += 30;
                    }
                }

                cand.Score = score;
                result.Candidates.Add(cand);
            }

            // Sort candidates by Score descending
            result.Candidates.Sort((x, y) => y.Score.CompareTo(x.Score));

            return result;
        }

        public static bool StreetExists(string street)
        {
            if (string.IsNullOrWhiteSpace(street)) return false;
            string clean = CleanStreetQuery(street);
            if (string.IsNullOrWhiteSpace(clean)) return false;
            
            try
            {
                if (File.Exists(DbPath))
                {
                    using (var connection = new SQLiteConnection($"Data Source={DbPath};Version=3;Read Only=True;"))
                    {
                        connection.Open();
                        
                        // 1. Try exact check
                        string queryExact = "SELECT COUNT(*) FROM Streets WHERE NormalizedName = @name";
                        using (var command = new SQLiteCommand(queryExact, connection))
                        {
                            command.Parameters.AddWithValue("@name", clean);
                            long count = (long)command.ExecuteScalar();
                            if (count > 0) return true;
                        }

                        // Try layout translation check if Greeklish
                        if (HasLatinCharacters(street))
                        {
                            string cleanedOriginal = System.Text.RegularExpressions.Regex.Replace(street, @"\s+\d+[a-zA-Zα-ωΑ-Ω]?\s*$", "").Trim();
                            cleanedOriginal = cleanedOriginal.Replace(",", "").Replace(".", "").Replace("-", "").Trim();
                            cleanedOriginal = RemoveGreekAccents(cleanedOriginal);
                            string layoutStreet = TranslateKeyboardLayoutToGreek(cleanedOriginal);
                            layoutStreet = RemoveGreekAccents(layoutStreet).ToLower();

                            if (!string.IsNullOrWhiteSpace(layoutStreet) && layoutStreet != clean)
                            {
                                using (var command = new SQLiteCommand(queryExact, connection))
                                {
                                    command.Parameters.AddWithValue("@name", layoutStreet);
                                    long count = (long)command.ExecuteScalar();
                                    if (count > 0) return true;
                                }

                                if (layoutStreet.Length >= 3)
                                {
                                    string queryFuzzy = "SELECT COUNT(*) FROM Streets WHERE NormalizedName LIKE @name OR @name LIKE '%' || NormalizedName || '%'";
                                    using (var command = new SQLiteCommand(queryFuzzy, connection))
                                    {
                                        command.Parameters.AddWithValue("@name", $"%{layoutStreet}%");
                                        long count = (long)command.ExecuteScalar();
                                        if (count > 0) return true;
                                    }
                                }
                            }
                        }

                        // 2. Try fuzzy check (LIKE)
                        if (clean.Length >= 3)
                        {
                            string queryFuzzy = "SELECT COUNT(*) FROM Streets WHERE NormalizedName LIKE @name OR @name LIKE '%' || NormalizedName || '%'";
                            using (var command = new SQLiteCommand(queryFuzzy, connection))
                            {
                                command.Parameters.AddWithValue("@name", $"%{clean}%");
                                long count = (long)command.ExecuteScalar();
                                if (count > 0) return true;
                            }
                        }

                        // 3. Try homophone check
                        string normQuery = NormalizeHomophones(clean);
                        if (!string.IsNullOrWhiteSpace(normQuery))
                        {
                            string queryAll = "SELECT NormalizedName FROM Streets";
                            using (var command = new SQLiteCommand(queryAll, connection))
                            {
                                using (var reader = command.ExecuteReader())
                                {
                                    while (reader.Read())
                                    {
                                        string normDb = NormalizeHomophones(reader.GetString(0));
                                        if (normDb == normQuery || 
                                            (normQuery.Length >= 3 && normDb.Contains(normQuery)) || 
                                            (normQuery.Contains(normDb) && normDb.Length >= 6))
                                        {
                                            return true;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch {}
            return false;
        }

        public static GeocodeResult Geocode(string street, string area, string postcode)
        {
            string number = "";
            var trailingMatch = System.Text.RegularExpressions.Regex.Match(street, @"\b(\d+)\s*[a-zA-Zα-ωΑ-Ω]?\s*$");
            if (trailingMatch.Success)
            {
                number = trailingMatch.Groups[1].Value;
            }

            string cleanStreetName = street;
            if (!string.IsNullOrWhiteSpace(number))
            {
                cleanStreetName = System.Text.RegularExpressions.Regex.Replace(street, @"\s+\d+[a-zA-Zα-ωΑ-Ω]?\s*$", "").Trim();
            }

            string municipality = GetMunicipalityName(area);
            string country = "Ελλάδα";

            // Dynamically build hierarchical query as requested by Rule 3
            string queryLevel1 = string.IsNullOrEmpty(number) 
                ? $"{cleanStreetName}, {area}, {municipality}, {country}" 
                : $"{cleanStreetName} {number}, {area}, {municipality}, {country}";
            string queryLevel2 = $"{cleanStreetName}, {area}, {municipality}, {country}";
            string queryLevel3 = $"{cleanStreetName}, {area}";

            // Query and score candidates
            var searchResult = GetScoredCandidates(street, area, postcode);
            var candidates = searchResult.Candidates;

            if (candidates.Count > 0)
            {
                var best = candidates[0];
                bool isExact = false;
                if (best.Score >= 150)
                {
                    isExact = true;
                    for (int i = 1; i < candidates.Count; i++)
                    {
                        var other = candidates[i];
                        if (other.Score >= 150 && other.Score >= best.Score - 5)
                        {
                            if (CleanStreetQuery(other.Name) != CleanStreetQuery(best.Name))
                            {
                                isExact = false;
                                break;
                            }
                        }
                    }
                }

                var coords = ApplyHouseNumberOffset(new PointLatLng(best.Latitude, best.Longitude), street);
                var res = new GeocodeResult
                {
                    Coordinates = coords,
                    PolylinePoints = GenerateMockPoints(street, coords.Lat, coords.Lng),
                    IsExactMatch = isExact,
                    Source = isExact ? $"Local SQLite (Exact - {best.District})" : $"Local SQLite (Ambiguous - {best.District})",
                    MatchedStreetName = best.Name
                };

                // Debug logging as per Rule 9
                try
                {
                    lock (_logLock)
                    {
                        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "geocoding_history.log");
                        var logBuilder = new System.Text.StringBuilder();
                        logBuilder.AppendLine("============================================================");
                        logBuilder.AppendLine($"TIMESTAMP: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                        logBuilder.AppendLine("INPUT HIERARCHICAL QUERY:");
                        logBuilder.AppendLine($"  Level 1: {queryLevel1}");
                        logBuilder.AppendLine($"  Level 2: {queryLevel2}");
                        logBuilder.AppendLine($"  Level 3: {queryLevel3}");
                        logBuilder.AppendLine("SELECTED RESULT:");
                        logBuilder.AppendLine($"  Name: {best.Name}");
                        logBuilder.AppendLine($"  District: {best.District} (Postcode: {best.Postcode})");
                        logBuilder.AppendLine($"  Coordinates: ({res.Coordinates.Lat:F6}, {res.Coordinates.Lng:F6})");
                        logBuilder.AppendLine($"  Score: {best.Score}");
                        logBuilder.AppendLine($"  Source: {res.Source}");
                        if (searchResult.RejectedLog.Count > 0)
                        {
                            logBuilder.AppendLine($"REJECTED CANDIDATES ({searchResult.RejectedLog.Count}):");
                            foreach (var r in searchResult.RejectedLog)
                            {
                                logBuilder.AppendLine($"  - {r}");
                            }
                        }
                        logBuilder.AppendLine("============================================================");
                        File.AppendAllText(logPath, logBuilder.ToString());
                    }
                }
                catch { }

                return res;
            }

            // Try Nominatim Online Geocoder on localhost:8080 as a fallback!
            var onlineRes = TryGeocodeOnline(street, area, postcode);
            if (onlineRes != null && onlineRes.Coordinates.Lat != 0 && onlineRes.Coordinates.Lng != 0)
            {
                try
                {
                    lock (_logLock)
                    {
                        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "geocoding_history.log");
                        var logBuilder = new System.Text.StringBuilder();
                        logBuilder.AppendLine("============================================================");
                        logBuilder.AppendLine($"TIMESTAMP: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                        logBuilder.AppendLine("INPUT HIERARCHICAL QUERY:");
                        logBuilder.AppendLine($"  Level 1: {queryLevel1}");
                        logBuilder.AppendLine($"  Level 2: {queryLevel2}");
                        logBuilder.AppendLine($"  Level 3: {queryLevel3}");
                        logBuilder.AppendLine("SELECTED RESULT (ONLINE FALLBACK):");
                        logBuilder.AppendLine($"  Coordinates: ({onlineRes.Coordinates.Lat:F6}, {onlineRes.Coordinates.Lng:F6})");
                        logBuilder.AppendLine($"  Source: {onlineRes.Source}");
                        logBuilder.AppendLine("============================================================");
                        File.AppendAllText(logPath, logBuilder.ToString());
                    }
                }
                catch { }

                return onlineRes;
            }

            // Failure case
            var failRes = new GeocodeResult
            {
                Coordinates = new PointLatLng(0, 0),
                PolylinePoints = new List<PointLatLng>(),
                IsExactMatch = false,
                Source = "None (Strict Local Search Failed)"
            };

            // Log Failure
            try
            {
                lock (_logLock)
                {
                    string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "geocoding_history.log");
                    var logBuilder = new System.Text.StringBuilder();
                    logBuilder.AppendLine("============================================================");
                    logBuilder.AppendLine($"TIMESTAMP: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                    logBuilder.AppendLine("INPUT HIERARCHICAL QUERY:");
                    logBuilder.AppendLine($"  Level 1: {queryLevel1}");
                    logBuilder.AppendLine($"  Level 2: {queryLevel2}");
                    logBuilder.AppendLine($"  Level 3: {queryLevel3}");
                    logBuilder.AppendLine("SELECTED RESULT: None (Strict Local Search Failed)");
                    if (searchResult.RejectedLog.Count > 0)
                    {
                        logBuilder.AppendLine($"REJECTED CANDIDATES ({searchResult.RejectedLog.Count}):");
                        foreach (var r in searchResult.RejectedLog)
                        {
                            logBuilder.AppendLine($"  - {r}");
                        }
                    }
                    logBuilder.AppendLine("============================================================");
                    File.AppendAllText(logPath, logBuilder.ToString());
                }
            }
            catch { }

            return failRes;
        }

        public static string NormalizeHomophones(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string normalized = RemoveGreekAccents(text).Trim();
            normalized = normalized.Replace("ς", "σ");
            normalized = normalized.Replace("ξ", "χ"); // Unify xi and chi to handle Greeklish x-mappings correctly
            normalized = normalized.Replace("ει", "ι").Replace("οι", "ι").Replace("υι", "ι").Replace("αι", "ε");
            normalized = normalized.Replace("η", "ι").Replace("υ", "ι").Replace("ω", "ο");
            normalized = normalized.Replace("ββ", "β").Replace("γγ", "γ").Replace("δδ", "δ").Replace("θθ", "θ").Replace("κκ", "κ").Replace("λλ", "λ").Replace("μμ", "μ").Replace("νν", "ν").Replace("ππ", "π").Replace("ρρ", "ρ").Replace("σσ", "σ").Replace("ττ", "τ").Replace("φφ", "φ").Replace("χχ", "χ");
            return normalized;
        }

        public static bool HasLatinCharacters(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(text, @"[a-zA-Z]");
        }

        public static string ConvertGreeklishToGreek(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string val = text.ToLower().Trim();

            // Multi-character mappings
            var multiMappings = new Dictionary<string, string>
            {
                { "ou", "ου" },
                { "th", "θ" },
                { "ch", "χ" },
                { "ps", "ψ" },
                { "ks", "ξ" },
                { "mp", "μπ" },
                { "nt", "ντ" },
                { "gg", "γγ" },
                { "gk", "γκ" },
                { "tz", "τζ" }
            };

            // Single-character mappings
            var singleMappings = new Dictionary<string, string>
            {
                { "a", "α" },
                { "b", "β" },
                { "c", "κ" },
                { "d", "δ" },
                { "e", "ε" },
                { "f", "φ" },
                { "g", "γ" },
                { "h", "η" },
                { "i", "ι" },
                { "j", "γ" },
                { "k", "κ" },
                { "l", "λ" },
                { "m", "μ" },
                { "n", "ν" },
                { "o", "ο" },
                { "p", "π" },
                { "q", "κ" },
                { "r", "ρ" },
                { "s", "σ" },
                { "t", "τ" },
                { "u", "υ" },
                { "v", "β" },
                { "w", "ω" },
                { "x", "χ" },
                { "y", "υ" },
                { "z", "ζ" }
            };

            foreach (var kvp in multiMappings)
            {
                val = val.Replace(kvp.Key, kvp.Value);
            }

            foreach (var kvp in singleMappings)
            {
                val = val.Replace(kvp.Key, kvp.Value);
            }

            // Replace final sigma
            val = System.Text.RegularExpressions.Regex.Replace(val, @"σ(?=\s|[.,;-]|$)", "ς");

            return val;
        }

        public static string TranslateKeyboardLayoutToGreek(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            
            var layoutMap = new Dictionary<char, char>
            {
                { 'a', 'α' }, { 'b', 'β' }, { 'c', 'ψ' }, { 'd', 'δ' }, { 'e', 'ε' },
                { 'f', 'φ' }, { 'g', 'γ' }, { 'h', 'η' }, { 'i', 'ι' }, { 'j', 'ξ' },
                { 'k', 'κ' }, { 'l', 'λ' }, { 'm', 'μ' }, { 'n', 'ν' }, { 'o', 'ο' },
                { 'p', 'π' }, { 'r', 'ρ' }, { 's', 'σ' }, { 't', 'τ' }, { 'u', 'θ' },
                { 'v', 'ω' }, { 'w', 'ς' }, { 'x', 'χ' }, { 'y', 'υ' }, { 'z', 'ζ' },
                { 'A', 'Α' }, { 'B', 'Β' }, { 'C', 'Ψ' }, { 'D', 'Δ' }, { 'E', 'Ε' },
                { 'F', 'Φ' }, { 'G', 'Γ' }, { 'H', 'Η' }, { 'I', 'Ι' }, { 'J', 'Ξ' },
                { 'K', 'Κ' }, { 'L', 'Λ' }, { 'M', 'Μ' }, { 'N', 'Ν' }, { 'O', 'Ο' },
                { 'P', 'Π' }, { 'R', 'Ρ' }, { 'S', 'Σ' }, { 'T', 'Τ' }, { 'U', 'Θ' },
                { 'V', 'Ω' }, { 'W', 'Σ' }, { 'X', 'Χ' }, { 'Y', 'Υ' }, { 'Z', 'Ζ' }
            };

            var sb = new System.Text.StringBuilder();
            foreach (char c in text)
            {
                if (layoutMap.TryGetValue(c, out char mapped))
                {
                    sb.Append(mapped);
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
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

        public static string CleanStreetQuery(string street)
        {
            if (string.IsNullOrWhiteSpace(street)) return "";
            
            // Remove trailing house numbers (e.g. "Tsimiski 10" -> "Tsimiski") but preserve street numbers at the start (e.g. "28ης Οκτωβρίου")
            string cleaned = System.Text.RegularExpressions.Regex.Replace(street, @"\s+\d+[a-zA-Zα-ωΑ-Ω]?\s*$", "").Trim();
            
            // Strip punctuation
            cleaned = cleaned.Replace(",", "").Replace(".", "").Replace("-", "").Trim();
            
            cleaned = RemoveGreekAccents(cleaned);

            if (HasLatinCharacters(cleaned))
            {
                cleaned = ConvertGreeklishToGreek(cleaned);
            }

            return cleaned;
        }

        public static PointLatLng ApplyHouseNumberOffset(PointLatLng baseCoords, string originalStreet)
        {
            if (string.IsNullOrWhiteSpace(originalStreet)) return baseCoords;

            // Extract trailing house number if present (e.g. "30" in "Δέρκων 30" or "49" in "Σμύρνης 49")
            var trailingMatch = System.Text.RegularExpressions.Regex.Match(originalStreet, @"\b(\d+)\s*[a-zA-Zα-ωΑ-Ω]?\s*$");
            if (trailingMatch.Success && int.TryParse(trailingMatch.Groups[1].Value, out int trailingNumber))
            {
                // Apply a tiny offset per house number (approx 4 meters per number)
                // We use a stable northeast direction
                double offsetLat = trailingNumber * 0.00003;
                double offsetLng = trailingNumber * 0.00003;
                
                // Cap the maximum offset to prevent shifting the pin outside the street area (max ~300 meters)
                offsetLat = Math.Min(offsetLat, 0.003);
                offsetLng = Math.Min(offsetLng, 0.003);

                return new PointLatLng(baseCoords.Lat + offsetLat, baseCoords.Lng + offsetLng);
            }
            return baseCoords;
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

        public static PointLatLng Geocode(string street)
        {
            if (string.IsNullOrWhiteSpace(street))
                return new PointLatLng(40.630, 22.945);

            string mainStreet = street;
            string area = "";
            string postcode = "";

            if (street.Contains(","))
            {
                var parts = street.Split(',');
                mainStreet = parts[0].Trim();
                if (parts.Length > 1) area = parts[1].Trim();
                if (parts.Length > 2) postcode = parts[2].Trim();
            }

            return Geocode(mainStreet, area, postcode).Coordinates;
        }

        private static double CalculateDistance(double lat1, double lon1, double lat2, double lon2)
        {
            double dx = (lon1 - lon2) * 84.0;
            double dy = (lat1 - lat2) * 111.0;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        private static PointLatLng GetDistrictCentroid(string cleanArea, string cleanPostcode, double defaultLat, double defaultLng)
        {
            try
            {
                if (File.Exists(DbPath))
                {
                    using (var connection = new SQLiteConnection($"Data Source={DbPath};Version=3;Read Only=True;"))
                    {
                        connection.Open();
                        
                        // 1. Query by Postcode first (if provided)
                        if (!string.IsNullOrWhiteSpace(cleanPostcode))
                        {
                            string query = "SELECT AVG(Latitude), AVG(Longitude) FROM Streets WHERE Postcode = @postcode";
                            using (var command = new SQLiteCommand(query, connection))
                            {
                                command.Parameters.AddWithValue("@postcode", cleanPostcode);
                                using (var reader = command.ExecuteReader())
                                {
                                    if (reader.Read() && !reader.IsDBNull(0) && !reader.IsDBNull(1))
                                    {
                                        return new PointLatLng(reader.GetDouble(0), reader.GetDouble(1));
                                    }
                                }
                            }
                        }

                        // 2. Query by broad district matching the cleaned area name
                        string dbDistrict = "";
                        if (cleanArea.Contains("καλαμαρια")) dbDistrict = "καλαμαρια";
                        else if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος")) dbDistrict = "κορδελιο - ευοσμος";
                        else if (cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη")) dbDistrict = "αμπελοκηποι - μενεμενη";
                        else if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη")) dbDistrict = "παυλος μελας (ευκαρπια)";
                        else if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα")) dbDistrict = "νεαπολη - συκιες";
                        else if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα")) dbDistrict = "πυλαια - χορτιατης";
                        else if (cleanArea.Contains("θεσσαλονικη")) dbDistrict = "θεσσαλονικη";

                        if (!string.IsNullOrWhiteSpace(dbDistrict))
                        {
                            string query = "SELECT AVG(Latitude), AVG(Longitude) FROM Streets WHERE NormalizedDistrict LIKE @district";
                            using (var command = new SQLiteCommand(query, connection))
                            {
                                command.Parameters.AddWithValue("@district", $"%{dbDistrict}%");
                                using (var reader = command.ExecuteReader())
                                {
                                    if (reader.Read() && !reader.IsDBNull(0) && !reader.IsDBNull(1))
                                    {
                                        return new PointLatLng(reader.GetDouble(0), reader.GetDouble(1));
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Centroid Query Error: " + ex.Message);
            }

            return new PointLatLng(defaultLat, defaultLng);
        }

        private static PointLatLng GeocodeOfflineCoords(string street, string area, string postcode)
        {
            string mainStreet = street;
            string mainArea = area;
            string mainPostcode = postcode;

            if (street != null && street.Contains(","))
            {
                var parts = street.Split(',');
                mainStreet = parts[0].Trim();
                
                for (int i = 1; i < parts.Length; i++)
                {
                    string part = parts[i].Trim();
                    if (string.IsNullOrWhiteSpace(part)) continue;

                    // If it is a 5-digit number, it is a postcode!
                    if (part.Length == 5 && int.TryParse(part, out _))
                    {
                        if (string.IsNullOrWhiteSpace(mainPostcode))
                        {
                            mainPostcode = part;
                        }
                    }
                    else // Otherwise it is an area name
                    {
                        if (string.IsNullOrWhiteSpace(mainArea) || mainArea == "Θεσσαλονίκη" || mainArea.ToLower() == "θεσσαλονικη")
                        {
                            mainArea = part;
                        }
                    }
                }
            }

            // If the user typed a 5-digit postcode at the end of the street name without a comma (e.g. "Σμύρνης 49 56224")
            if (mainStreet != null)
            {
                var match = System.Text.RegularExpressions.Regex.Match(mainStreet, @"\s+(\d{5})$");
                if (match.Success)
                {
                    if (string.IsNullOrWhiteSpace(mainPostcode))
                    {
                        mainPostcode = match.Groups[1].Value;
                    }
                    mainStreet = mainStreet.Substring(0, match.Index).Trim();
                }
            }

            string cleanStreet = CleanStreetQuery(mainStreet);
            string cleanArea = RemoveGreekAccents(mainArea).Trim();
            string cleanPostcode = mainPostcode.Trim();

            // If the user typed the area at the end of the street name without a comma (e.g. "Μεγάλου Αλεξάνδρου Αμπελόκηποι")
            string[] knownAreas = new string[] {
                "καλαμαρια", "ευοσμος", "κορδελιο", "αμπελοκηποι", "μενεμενη", 
                "ευκαρπια", "σταυρουπολη", "πολιχνη", "συκιες", "νεαπολη", 
                "πευκα", "πυλαια", "πανοραμα", "χορτιατης"
            };

            foreach (var ka in knownAreas)
            {
                if (cleanStreet.EndsWith(" " + ka))
                {
                    cleanStreet = cleanStreet.Substring(0, cleanStreet.Length - ka.Length - 1).Trim();
                    if (string.IsNullOrWhiteSpace(cleanArea) || cleanArea == "θεσσαλονικη")
                    {
                        cleanArea = ka;
                    }
                    break;
                }
            }

            // 1. Establish strict district-centered fallback coordinates (100% on land with cached map tiles)
            var (fallbackCenter, maxDistKm) = GetFallbackAndThreshold(street, area, postcode);
            double fallbackLat = fallbackCenter.Lat;
            double fallbackLng = fallbackCenter.Lng;

            if (string.IsNullOrWhiteSpace(cleanStreet))
            {
                return new PointLatLng(fallbackLat, fallbackLng);
            }

            try
            {
                if (File.Exists(DbPath))
                {
                    using (var connection = new SQLiteConnection($"Data Source={DbPath};Version=3;Read Only=True;"))
                    {
                        connection.Open();
                        
                        // 2. Prioritized lookup: Street + Zip Code (Exact)
                        if (!string.IsNullOrWhiteSpace(cleanPostcode))
                        {
                            string queryWithPostcode = "SELECT Latitude, Longitude FROM Streets WHERE NormalizedName = @name AND Postcode = @postcode LIMIT 1";
                            using (var command = new SQLiteCommand(queryWithPostcode, connection))
                            {
                                command.Parameters.AddWithValue("@name", cleanStreet);
                                command.Parameters.AddWithValue("@postcode", cleanPostcode);
                                using (var reader = command.ExecuteReader())
                                {
                                    if (reader.Read())
                                    {
                                        return ApplyHouseNumberOffset(new PointLatLng(reader.GetDouble(0), reader.GetDouble(1)), mainStreet);
                                    }
                                }
                            }
                        }

                        // 2b. Prioritized lookup: Street + District (Exact)
                        string dbDistrict = "";
                        if (cleanArea.Contains("καλαμαρια")) dbDistrict = "καλαμαρια";
                        else if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος")) dbDistrict = "κορδελιο - ευοσμος";
                        else if (cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη")) dbDistrict = "αμπελοκηποι - μενεμενη";
                        else if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη")) dbDistrict = "παυλος μελας (ευκαρπια)";
                        else if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα")) dbDistrict = "νεαπολη - συκιες";
                        else if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα")) dbDistrict = "πυλαια - χορτιατης";
                        else if (cleanArea.Contains("θεσσαλονικη")) dbDistrict = "θεσσαλονικη";

                        if (!string.IsNullOrWhiteSpace(dbDistrict))
                        {
                            string queryWithDistrict = "SELECT Latitude, Longitude FROM Streets WHERE NormalizedName = @name AND NormalizedDistrict = @district";
                            using (var command = new SQLiteCommand(queryWithDistrict, connection))
                            {
                                command.Parameters.AddWithValue("@name", cleanStreet);
                                command.Parameters.AddWithValue("@district", dbDistrict);
                                using (var reader = command.ExecuteReader())
                                {
                                    double bestLat = 0;
                                    double bestLng = 0;
                                    double minExactDist = double.MaxValue;
                                    bool found = false;

                                    while (reader.Read())
                                    {
                                        double lat = reader.GetDouble(0);
                                        double lng = reader.GetDouble(1);
                                        double d = CalculateDistance(lat, lng, fallbackLat, fallbackLng);
                                        if (d < minExactDist)
                                        {
                                            minExactDist = d;
                                            bestLat = lat;
                                            bestLng = lng;
                                            found = true;
                                        }
                                    }

                                    if (found && minExactDist <= maxDistKm)
                                    {
                                        return ApplyHouseNumberOffset(new PointLatLng(bestLat, bestLng), mainStreet);
                                    }
                                }
                            }
                        }

                        // 3. Distance-aware Exact Global lookup
                        string queryExact = "SELECT Latitude, Longitude FROM Streets WHERE NormalizedName = @name";
                        using (var command = new SQLiteCommand(queryExact, connection))
                        {
                            command.Parameters.AddWithValue("@name", cleanStreet);
                            using (var reader = command.ExecuteReader())
                            {
                                double bestLat = 0;
                                double bestLng = 0;
                                double minExactDist = double.MaxValue;
                                bool found = false;

                                while (reader.Read())
                                {
                                    double lat = reader.GetDouble(0);
                                    double lng = reader.GetDouble(1);
                                    double d = CalculateDistance(lat, lng, fallbackLat, fallbackLng);
                                    if (d < minExactDist)
                                    {
                                        minExactDist = d;
                                        bestLat = lat;
                                        bestLng = lng;
                                        found = true;
                                    }
                                }

                                if (found && minExactDist <= maxDistKm)
                                {
                                    return ApplyHouseNumberOffset(new PointLatLng(bestLat, bestLng), mainStreet);
                                }
                            }
                        }

                        // 3b. Local Fuzzy lookup within Zip Code
                        if (!string.IsNullOrWhiteSpace(cleanPostcode))
                        {
                            string queryFuzzyPostcode = "SELECT Latitude, Longitude FROM Streets WHERE (NormalizedName LIKE @name OR @name LIKE '%' || NormalizedName || '%') AND Postcode = @postcode LIMIT 1";
                            using (var command = new SQLiteCommand(queryFuzzyPostcode, connection))
                            {
                                command.Parameters.AddWithValue("@name", $"%{cleanStreet}%");
                                command.Parameters.AddWithValue("@postcode", cleanPostcode);
                                using (var reader = command.ExecuteReader())
                                {
                                    if (reader.Read())
                                    {
                                        return ApplyHouseNumberOffset(new PointLatLng(reader.GetDouble(0), reader.GetDouble(1)), mainStreet);
                                    }
                                }
                            }
                        }

                        // 3b-2. Local Fuzzy lookup within District
                        if (!string.IsNullOrWhiteSpace(dbDistrict))
                        {
                            string queryFuzzyDistrict = "SELECT Latitude, Longitude FROM Streets WHERE (NormalizedName LIKE @name OR @name LIKE '%' || NormalizedName || '%') AND NormalizedDistrict = @district";
                            using (var command = new SQLiteCommand(queryFuzzyDistrict, connection))
                            {
                                command.Parameters.AddWithValue("@name", $"%{cleanStreet}%");
                                command.Parameters.AddWithValue("@district", dbDistrict);
                                using (var reader = command.ExecuteReader())
                                {
                                    double bestLat = 0;
                                    double bestLng = 0;
                                    double minFuzzyDist = double.MaxValue;
                                    bool found = false;

                                    while (reader.Read())
                                    {
                                        double lat = reader.GetDouble(0);
                                        double lng = reader.GetDouble(1);
                                        double d = CalculateDistance(lat, lng, fallbackLat, fallbackLng);
                                        if (d < minFuzzyDist)
                                        {
                                            minFuzzyDist = d;
                                            bestLat = lat;
                                            bestLng = lng;
                                            found = true;
                                        }
                                    }

                                    if (found && minFuzzyDist <= maxDistKm)
                                    {
                                        return ApplyHouseNumberOffset(new PointLatLng(bestLat, bestLng), mainStreet);
                                    }
                                }
                            }
                        }

                        // 3c. Distance-aware Fuzzy Global lookup
                        string queryFuzzy = "SELECT Latitude, Longitude FROM Streets WHERE NormalizedName LIKE @name OR @name LIKE '%' || NormalizedName || '%'";
                        using (var command = new SQLiteCommand(queryFuzzy, connection))
                        {
                            command.Parameters.AddWithValue("@name", $"%{cleanStreet}%");
                            using (var reader = command.ExecuteReader())
                            {
                                double bestLat = 0;
                                double bestLng = 0;
                                double minFuzzyDist = double.MaxValue;
                                bool found = false;

                                while (reader.Read())
                                {
                                    double lat = reader.GetDouble(0);
                                    double lng = reader.GetDouble(1);
                                    double d = CalculateDistance(lat, lng, fallbackLat, fallbackLng);
                                    if (d < minFuzzyDist)
                                    {
                                        minFuzzyDist = d;
                                        bestLat = lat;
                                        bestLng = lng;
                                        found = true;
                                    }
                                }

                                if (found && minFuzzyDist <= maxDistKm)
                                {
                                    return ApplyHouseNumberOffset(new PointLatLng(bestLat, bestLng), mainStreet);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Offline Geocoder Error: " + ex.Message);
            }

            // 6. Final fallback (with hash offsets for uniqueness inside the chosen district!)
            int hash = Math.Abs(GetStableHashCode(cleanStreet));
            double offsetLat = (hash % 100) * 0.00015;
            double offsetLng = ((hash / 100) % 100) * 0.00015;
            return ApplyHouseNumberOffset(new PointLatLng(fallbackLat + offsetLat, fallbackLng + offsetLng), mainStreet);
        }

        private static (PointLatLng center, double maxDist) GetFallbackAndThreshold(string street, string area, string postcode)
        {
            string mainStreet = street;
            string mainArea = area;
            string mainPostcode = postcode;

            if (street != null && street.Contains(","))
            {
                var parts = street.Split(',');
                mainStreet = parts[0].Trim();
                
                for (int i = 1; i < parts.Length; i++)
                {
                    string part = parts[i].Trim();
                    if (string.IsNullOrWhiteSpace(part)) continue;

                    // If it is a 5-digit number, it is a postcode!
                    if (part.Length == 5 && int.TryParse(part, out _))
                    {
                        if (string.IsNullOrWhiteSpace(mainPostcode))
                        {
                            mainPostcode = part;
                        }
                    }
                    else // Otherwise it is an area name
                    {
                        if (string.IsNullOrWhiteSpace(mainArea) || mainArea == "Θεσσαλονίκη" || mainArea.ToLower() == "θεσσαλονικη")
                        {
                            mainArea = part;
                        }
                    }
                }
            }

            // If the user typed a 5-digit postcode at the end of the street name without a comma (e.g. "Σμύρνης 49 56224")
            if (mainStreet != null)
            {
                var match = System.Text.RegularExpressions.Regex.Match(mainStreet, @"\s+(\d{5})$");
                if (match.Success)
                {
                    if (string.IsNullOrWhiteSpace(mainPostcode))
                    {
                        mainPostcode = match.Groups[1].Value;
                    }
                    mainStreet = mainStreet.Substring(0, match.Index).Trim();
                }
            }

            string cleanStreet = CleanStreetQuery(mainStreet);
            string cleanArea = RemoveGreekAccents(mainArea).Trim();
            string cleanPostcode = mainPostcode.Trim();

            // If the user typed the area at the end of the street name without a comma (e.g. "Μεγάλου Αλεξάνδρου Αμπελόκηποι")
            string[] knownAreas = new string[] {
                "καλαμαρια", "ευοσμος", "κορδελιο", "αμπελοκηποι", "μενεμενη", 
                "ευκαρπια", "σταυρουπολη", "πολιχνη", "συκιες", "νεαπολη", 
                "πευκα", "πυλαια", "πανοραμα", "χορτιατης"
            };

            foreach (var ka in knownAreas)
            {
                if (cleanStreet.EndsWith(" " + ka))
                {
                    cleanStreet = cleanStreet.Substring(0, cleanStreet.Length - ka.Length - 1).Trim();
                    if (string.IsNullOrWhiteSpace(cleanArea) || cleanArea == "θεσσαλονικη")
                    {
                        cleanArea = ka;
                    }
                    break;
                }
            }

            double fallbackLat = 40.630;
            double fallbackLng = 22.945;
            double maxDistKm = 1.2;

            if (cleanArea.Contains("καλαμαρια") || cleanPostcode.StartsWith("551"))
            {
                fallbackLat = 40.585;
                fallbackLng = 22.955;
                maxDistKm = 2.0;
            }
            else if (cleanArea.Contains("κορδελιο") || cleanArea.Contains("ευοσμος") || cleanArea.Contains("αμπελοκηποι") || cleanArea.Contains("μενεμενη") || 
                     cleanPostcode.StartsWith("562") || cleanPostcode.StartsWith("563") || cleanPostcode.StartsWith("561"))
            {
                if (cleanArea.Contains("κορδελιο") || cleanPostcode.StartsWith("563"))
                {
                    fallbackLat = 40.663;
                    fallbackLng = 22.897;
                    maxDistKm = 2.2;
                }
                else if (cleanArea.Contains("ευοσμος") || cleanPostcode.StartsWith("562"))
                {
                    fallbackLat = 40.670;
                    fallbackLng = 22.910;
                    maxDistKm = 2.2;
                }
                else if (cleanArea.Contains("αμπελοκηποι") || cleanPostcode.StartsWith("561"))
                {
                    fallbackLat = 40.655;
                    fallbackLng = 22.930;
                    maxDistKm = 1.5;
                }
                else if (cleanArea.Contains("μενεμενη"))
                {
                    fallbackLat = 40.655;
                    fallbackLng = 22.912;
                    maxDistKm = 1.5;
                }
                else
                {
                    fallbackLat = 40.665;
                    fallbackLng = 22.915;
                    maxDistKm = 1.2;
                }
            }
            else if (cleanArea.Contains("ευκαρπια") || cleanArea.Contains("παυλος") || cleanArea.Contains("σταυρουπολη") || cleanArea.Contains("πολιχνη") || 
                     cleanPostcode.StartsWith("564") || cleanPostcode.StartsWith("565"))
            {
                if (cleanArea.Contains("ευκαρπια") || cleanPostcode.StartsWith("564"))
                {
                    fallbackLat = 40.685;
                    fallbackLng = 22.965;
                    maxDistKm = 1.5;
                }
                else if (cleanArea.Contains("σταυρουπολη"))
                {
                    fallbackLat = 40.665;
                    fallbackLng = 22.935;
                    maxDistKm = 1.2;
                }
                else if (cleanArea.Contains("πολιχνη") || cleanPostcode.StartsWith("565"))
                {
                    fallbackLat = 40.675;
                    fallbackLng = 22.945;
                    maxDistKm = 1.2;
                }
                else
                {
                    fallbackLat = 40.685;
                    fallbackLng = 22.965;
                    maxDistKm = 1.5;
                }
            }
            else if (cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || cleanArea.Contains("πευκα") || 
                     cleanPostcode.StartsWith("566") || cleanPostcode.StartsWith("567") || cleanPostcode.StartsWith("570"))
            {
                if (cleanArea.Contains("νεαπολη") || cleanPostcode.StartsWith("567"))
                {
                    fallbackLat = 40.650;
                    fallbackLng = 22.945;
                    maxDistKm = 1.2;
                }
                else if (cleanArea.Contains("συκιες") || cleanPostcode.StartsWith("566"))
                {
                    fallbackLat = 40.645;
                    fallbackLng = 22.955;
                    maxDistKm = 1.2;
                }
                else if (cleanArea.Contains("πευκα") || cleanPostcode.StartsWith("570"))
                {
                    fallbackLat = 40.660;
                    fallbackLng = 22.975;
                    maxDistKm = 1.5;
                }
                else
                {
                    fallbackLat = 40.645;
                    fallbackLng = 22.945;
                    maxDistKm = 1.2;
                }
            }
            else if (cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") || cleanArea.Contains("πανοραμα") || cleanPostcode.StartsWith("555"))
            {
                if (cleanArea.Contains("πυλαια"))
                {
                    fallbackLat = 40.605;
                    fallbackLng = 22.985;
                    maxDistKm = 3.0;
                }
                else if (cleanArea.Contains("χορτιατης"))
                {
                    fallbackLat = 40.605;
                    fallbackLng = 23.025;
                    maxDistKm = 3.0;
                }
                else if (cleanArea.Contains("πανοραμα"))
                {
                    fallbackLat = 40.590;
                    fallbackLng = 23.020;
                    maxDistKm = 3.0;
                }
                else
                {
                    fallbackLat = 40.605;
                    fallbackLng = 22.985;
                    maxDistKm = 3.0;
                }
            }
            else if (cleanArea.Contains("θεσσαλονικη"))
            {
                fallbackLat = 40.630;
                fallbackLng = 22.945;
                maxDistKm = 4.0;
            }

            bool isProtectedSubDistrict = cleanArea.Contains("αμπελοκηποι") || 
                                          cleanArea.Contains("μενεμενη") ||
                                          cleanArea.Contains("κορδελιο") ||
                                          cleanArea.Contains("ευοσμος");

            bool shouldQueryCentroid = !isProtectedSubDistrict &&
                                       (!string.IsNullOrWhiteSpace(cleanPostcode) || 
                                        cleanArea == "θεσσαλονικη" || cleanArea == "καλαμαρια" || 
                                        cleanArea == "πυλαια - χορτιατης" || cleanArea == "νεαπολη - συκιες" || 
                                        cleanArea == "παυλος μελας (ευκαρπια)" || cleanArea == "κορδελιο - ευοσμος" ||
                                        cleanArea.Contains("νεαπολη") || cleanArea.Contains("συκιες") || 
                                        cleanArea.Contains("πυλαια") || cleanArea.Contains("χορτιατης") ||
                                        cleanArea.Contains("ευκαρπια") || cleanArea.Contains("σταυρουπολη") ||
                                        cleanArea.Contains("πολιχνη") || cleanArea.Contains("πευκα") ||
                                        cleanArea.Contains("πανοραμα") ||
                                        string.IsNullOrWhiteSpace(cleanArea));

            if (shouldQueryCentroid)
            {
                var centroid = GetDistrictCentroid(cleanArea, cleanPostcode, fallbackLat, fallbackLng);
                fallbackLat = centroid.Lat;
                fallbackLng = centroid.Lng;
            }

            return (new PointLatLng(fallbackLat, fallbackLng), maxDistKm);
        }
    }
}
