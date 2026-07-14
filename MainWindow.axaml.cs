using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input.Platform;
using System;
using System.IO;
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
            
            // Sidebar Navigation tabs
            TabServersBtn.Click += (s, e) => SwitchTab(true);
            TabDirectLaunchBtn.Click += (s, e) => SwitchTab(false);
            
            // Refresh Server list
            RefreshBtn.Click += async (s, e) => await LoadServersAsync();
            
            // Load server list on startup
            this.Opened += async (s, e) => await LoadServersAsync();
        }

        // Switch visible grid tabs
        private void SwitchTab(bool showServers)
        {
            ServersTabGrid.IsVisible = showServers;
            DirectLaunchTabGrid.IsVisible = !showServers;
            
            // Accent styling on buttons
            TabServersBtn.Background = Avalonia.Media.Brush.Parse(showServers ? "#2563EB" : "Transparent");
            TabDirectLaunchBtn.Background = Avalonia.Media.Brush.Parse(showServers ? "Transparent" : "#1E1611");
        }

        // Fetch server list from Node.js API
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
                var topLevel = TopLevel.GetTopLevel(this);
                if (topLevel?.Clipboard != null)
                {
                    await topLevel.Clipboard.SetTextAsync(serverName);
                }

                NotificationBanner.IsVisible = true;

                try
                {
                    Process.Start(new ProcessStartInfo("steam://run/1548780") { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Failed to start Steam game: {ex.Message}");
                }

                await Task.Delay(8000);
                NotificationBanner.IsVisible = false;
            }
        }

        // PREMIUM FEATURE: Direct-to-Race configuration injector and game starter
        private void LaunchDirect_Click(object? sender, RoutedEventArgs e)
        {
            string trackName = TrackInput.Text ?? "Nurburgring";
            string layoutName = LayoutInput.Text ?? "Touristenfahrten";
            string carPreset = CarInput.Text ?? "preset_f488ce_mech_1";

            try
            {
                // Write session configuration to binary GameModeType_PRACTICE.gamemodesave
                string savePath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Saved Games", "ACE", "GameModes", "GameModeType_PRACTICE.gamemodesave"
                );

                if (File.Exists(savePath))
                {
                    // Generate new binary payload with injected Track & Layout strings
                    byte[] newBytes = CreatePracticeSaveBytes(trackName, layoutName);
                    File.WriteAllBytes(savePath, newBytes);
                    Debug.WriteLine($"Successfully patched save config at {savePath}");
                }

                // Launch game with no-intro and direct bypass arguments
                string gamePath = @"C:\Program Files (x86)\Steam\steamapps\common\Assetto Corsa EVO\AssettoCorsaEVO.exe";
                if (File.Exists(gamePath))
                {
                    Process.Start(new ProcessStartInfo(gamePath, "-no_intro -direct") { UseShellExecute = true });
                }
                else
                {
                    // Fallback to Steam launching if custom path varies
                    Process.Start(new ProcessStartInfo("steam://run/1548780//-no_intro%20-direct") { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to direct launch: {ex.Message}");
            }
        }

        // Custom Protobuf writer for the practice session settings file
        private byte[] CreatePracticeSaveBytes(string trackName, string layoutName)
        {
            List<byte> bytes = new List<byte>();
            
            // Header bytes (Practice Game Mode marker)
            bytes.AddRange(new byte[] { 0x10, 0x0A, 0x1A, 0xA2, 0x01, 0x0A, 0x08 });
            bytes.AddRange(System.Text.Encoding.ASCII.GetBytes("Practice"));
            
            // Mid configuration section
            bytes.AddRange(new byte[] { 
                0x10, 0xD8, 0x04, 0x18, 0x01, 0x22, 0x10, 0x08, 0xDE, 0x0F, 
                0x10, 0x08, 0x18, 0x0F, 0x20, 0x0A, 0x28, 0x2D, 0x3D, 0x00, 
                0x00, 0x80, 0x3F 
            });
            
            // Build nested track & layout block
            List<byte> trackBlock = new List<byte>();
            
            // Country field (default DEU)
            trackBlock.Add(0x0A);
            trackBlock.Add(0x03);
            trackBlock.AddRange(System.Text.Encoding.ASCII.GetBytes("DEU"));
            
            // Injected Track Name
            trackBlock.Add(0x12);
            byte[] trackBytes = System.Text.Encoding.UTF8.GetBytes(trackName);
            trackBlock.Add((byte)trackBytes.Length);
            trackBlock.AddRange(trackBytes);
            
            // Injected Layout Name
            trackBlock.Add(0x1A);
            byte[] layoutBytes = System.Text.Encoding.UTF8.GetBytes(layoutName);
            trackBlock.Add((byte)layoutBytes.Length);
            trackBlock.AddRange(layoutBytes);
            
            // Separator tag
            trackBlock.AddRange(new byte[] { 0x28, 0x32 });
            
            // Description (e.g. "Layout Time Attack")
            trackBlock.Add(0x32);
            byte[] descBytes = System.Text.Encoding.UTF8.GetBytes(layoutName + " Time Attack");
            trackBlock.Add((byte)descBytes.Length);
            trackBlock.AddRange(descBytes);
            
            // Separator tag
            trackBlock.AddRange(new byte[] { 0x38, 0x01 });
            
            // Region field (default Europe)
            trackBlock.Add(0x42);
            trackBlock.Add(0x06);
            trackBlock.AddRange(System.Text.Encoding.ASCII.GetBytes("Europe"));
            
            // Append track block tag (0x2A) and block length
            bytes.Add(0x2A);
            bytes.Add((byte)trackBlock.Count);
            bytes.AddRange(trackBlock);
            
            // Tail configuration section
            bytes.AddRange(new byte[] { 
                0x48, 0xE4, 0x96, 0x01, 0x8D, 0x01, 0x79, 0x66, 0xA4, 0x41, 
                0x95, 0x01, 0xDB, 0x76, 0x86, 0x41, 0x9D, 0x01, 0x17, 0x56, 
                0xC2, 0x41, 0xA5, 0x01, 0x83, 0x6C, 0xE9, 0x40, 0xAD, 0x01, 
                0xFA, 0xE2, 0x2B, 0x42, 0xBA, 0x01, 0x09, 0x00, 0x01, 0x00, 
                0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x80, 0x02, 0x01 
            });
            
            return bytes.ToArray();
        }
    }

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