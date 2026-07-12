# Kartes - Emergency Incident Response & GIS Mapping Platform

A modern, full-stack enterprise incident management system combining a C# WPF desktop control room dashboard, a robust ASP.NET Core Web API, and a custom offline geocoding engine with dynamic path routing.

Developed for high-reliability environments where external internet dependencies (such as Google Maps API) might be unavailable or restricted.

---

## 🛠️ Tech Stack & Architecture

```mermaid
graph TD
    subgraph WPF Desktop Client
        UI[WPF Control Room UI] --> Geocoder[Offline Geocoder Engine]
        UI --> Map[GMap.NET Offline Tile Viewer]
    end
    
    subgraph Local Databases
        Geocoder --> SQLite[(SQLite Geocoding DB)]
    end
    
    subgraph Server Backend
        UI --> API[ASP.NET Core Web API]
        API --> EF[Entity Framework Core]
        EF --> PostgreSQL[(PostgreSQL DB)]
    end
```

### **Client (Desktop)**
*   **Framework:** .NET 10.0 WPF (C# / XAML)
*   **GIS Engine:** GMap.NET (integrated with a custom offline file-based tile provider)
*   **Local Storage:** SQLite (used for offline geocoding lookup of 5,000+ streets and postal codes)

### **Server (Backend)**
*   **Web Framework:** ASP.NET Core MVC (Web API)
*   **Database ORM:** Entity Framework Core (EF Core) with automated database migrations
*   **Primary Database:** PostgreSQL (centralized storage for users and incident logs)
*   **Access Control:** Role-Based Access Control (RBAC) with three permission levels: `Admin`, `Operator`, and `User`

---

## 🌟 Key Features

### 1. 🔍 Custom Offline Geocoding Engine
Designed to resolve Greek addresses offline without external web API lookups:
*   **Phonetic Spelling Alignment (Homophones):** Automatically normalizes spelling differences (e.g., matching a query with "Καλλιδοπούλου" to the database entry "Καλιδοπούλου").
*   **Fuzzy Substring Search:** Automatically catches partial matches.
*   **Spatial Bounding Box Proximity Validation:** Rejects search results located outside a 2km radius of the selected municipality sub-district center to prevent overlapping street name duplicates (e.g., separating "Venizelou" in *Ampelokipoi* vs *Menemeni*).
*   **House Number Interpolation Offset:** Dynamically offsets the coordinates for house numbers (approx. 4 meters per number) in a stable direction to avoid stacking pins on top of each other.

### 2. 🗺️ Dynamic Route Mapping
*   Draws route overlays between the incident coordinates and the nearest police/emergency station dynamically.
*   Uses a customized `LocalTileProvider` loading map tiles directly from local folders to support fully disconnected operations.
*   Displays formatted popups (WPF Rich Tooltips) on mouse hover over map markers.

### 3. 📊 Control Room Dashboard
*   **Interactive Charts:** Dynamic growth-animated statistics bar charts showing incident distribution by municipality.
*   **Light / Dark Theme Switcher:** Fully native theme resource dictionaries switching colors dynamically on the fly across all active windows.
*   **Real-time Incident Simulator:** A simulation trigger that generates random incident payloads, saves them to the backend, updates stats, and fires a custom slide-up toast notification window in the corner of the desktop.
*   **CSV Exporter:** Exports incident tables into UTF-8 BOM CSV files (ensuring Greek characters display correctly in Microsoft Excel).

---

## 🚀 Getting Started

### Prerequisites
*   [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
*   [PostgreSQL Database Server](https://www.postgresql.org/)

### 1. Setup the Database & Backend Web API
1.  Configure your PostgreSQL connection string in `Kartes/appsettings.json`:
    ```json
    "ConnectionStrings": {
      "DefaultConnection": "Host=localhost;Database=kartes_db;Username=postgres;Password=YOUR_PASSWORD"
    }
    ```
2.  Navigate to the Web API folder and run the application (migrations will be applied automatically on startup):
    ```bash
    cd Kartes/Kartes
    dotnet run
    ```
    The server will start listening at `http://localhost:5191`.

### 2. Run the WPF Desktop Client
1.  Navigate to the desktop folder:
    ```bash
    cd kartes.desktop/kartes.desktop
    ```
2.  Build and run the project:
    ```bash
    dotnet run
    ```
3.  Login with your credentials (e.g., `admin@admin.com` / `admin123` or your custom accounts) to access the dashboard.

---

## 📂 Project Structure
*   `Kartes/` - ASP.NET Core Web API backend project.
*   `kartes.desktop/` - WPF client desktop project.
*   `thessaloniki_geocoding.db` - SQLite database containing geographic data and coordinates for streets in Thessaloniki, Greece.
*   `Themes/` - Resource dictionaries for Light/Dark themes.

---

## 📜 License
This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.
