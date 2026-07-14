using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input.Platform;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace content_manager_RXCORP
{
    public partial class MainWindow : Window
    {
        private readonly HttpClient _httpClient = new HttpClient();

        public MainWindow()
        {
            InitializeComponent();
            
            // Set up event handlers
            RefreshBtn.Click += async (s, e) => await LoadServersAsync();
            
            // Load server list on startup
            this.Opened += async (s, e) => await LoadServersAsync();
        }

        // Fetch server list from the Node.js Backend API
        private async Task LoadServersAsync()
        {
            try
            {
                RefreshBtn.IsEnabled = false;
                RefreshBtn.Content = "Chargement...";

                var response = await _httpClient.GetStringAsync("http://localhost:3000/api/client/servers");
                var servers = JsonSerializer.Deserialize<List<GameServer>>(response, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                ServersListBox.ItemsSource = servers;
            }
            catch (Exception ex)
            {
                // Fallback / Show empty state if backend is offline
                Debug.WriteLine($"Failed to fetch servers: {ex.Message}");
                ServersListBox.ItemsSource = new List<GameServer>
                {
                    new GameServer { name = "Impossible de se connecter au Backend (Hors ligne)", ip = "N/A", track = "N/A", players = 0, max_players = 0 }
                };
            }
            finally
            {
                RefreshBtn.IsEnabled = true;
                RefreshBtn.Content = "Actualiser 🔄";
            }
        }

        // Action when joining a server
        private async void JoinServer_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string serverName)
            {
                // 1. Copy the server name to the system clipboard
                var topLevel = TopLevel.GetTopLevel(this);
                if (topLevel?.Clipboard != null)
                {
                    await topLevel.Clipboard.SetTextAsync(serverName);
                }

                // 2. Show the alert banner
                NotificationBanner.IsVisible = true;

                // 3. Launch Assetto Corsa EVO via Steam
                try
                {
                    Process.Start(new ProcessStartInfo("steam://run/1548780") { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Failed to start Steam game: {ex.Message}");
                }

                // 4. Automatically hide the banner after 8 seconds
                await Task.Delay(8000);
                NotificationBanner.IsVisible = false;
            }
        }
    }

    // Model matching the backend DB structure
    public class GameServer
    {
        public int id { get; set; }
        public string ip { get; set; } = string.Empty;
        public int port { get; set; }
        public string name { get; set; } = string.Empty;
        public string track { get; set; } = string.Empty;
        public int players { get; set; }
        public int max_players { get; set; }
        public string status { get; set; } = "En ligne";
    }
}