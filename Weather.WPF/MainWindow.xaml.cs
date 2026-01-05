using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Weather.Common;

namespace Weather.WPF
{
    public partial class MainWindow : Window
    {
        private const string ServerIp = "127.0.0.1";
        private const int TcpPort = 8888;
        private const int UdpPort = 8889;
        private readonly UdpClient _udpClient = new();

        public MainWindow()
        {
            InitializeComponent();
            Log("System initialized.");
            Log($"Target Server: {ServerIp} | Ports: TCP {TcpPort}, UDP {UdpPort}");
        }

        // --- WINDOW CONTROL LOGIC (MỚI) ---
        private void BtnMin_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void BtnMax_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        // --- WEATHER LOGIC (GIỮ NGUYÊN) ---
        private async void Button_Click(object sender, RoutedEventArgs e)
        {
            string city = txtCity.Text.Trim();
            if (string.IsNullOrEmpty(city)) return;

            lblCity.Text = "Scanning...";
            lblAdvice.Text = "Connecting...";
            lvForecast.ItemsSource = null;
            Log($"[TCP] Connecting to {ServerIp}...");

            try
            {
                using TcpClient client = new();
                await client.ConnectAsync(ServerIp, TcpPort);
                using NetworkStream stream = client.GetStream();

                byte[] data = Encoding.UTF8.GetBytes($"forecast {city}");
                await stream.WriteAsync(data);
                Log($"[TCP] Sent request: {city}");

                byte[] buffer = new byte[65536];
                int bytesRead = await stream.ReadAsync(buffer);
                string jsonResponse = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                var weather = JsonSerializer.Deserialize<WeatherData>(jsonResponse);

                if (weather != null && weather.IsSuccess)
                {
                    UpdateUI(weather);
                    Log($"[SUCCESS] Data received for {weather.City}.");
                }
                else
                {
                    lblCity.Text = "Error";
                    lblAdvice.Text = weather?.Message ?? "Unknown";
                    Log($"[ERROR] {weather?.Message}");
                }
            }
            catch (Exception ex)
            {
                lblCity.Text = "Failed";
                Log($"[EXCEPTION] {ex.Message}");
            }
        }

        private async void BtnChat_Click(object sender, RoutedEventArgs e)
        {
            string msg = txtChat.Text.Trim();
            if (string.IsNullOrEmpty(msg)) return;
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(msg);
                await _udpClient.SendAsync(data, data.Length, ServerIp, UdpPort);
                Log($"[UDP] Sent: \"{msg}\"");
                txtChat.Clear();
            }
            catch (Exception ex) { Log($"[UDP ERROR] {ex.Message}"); }
        }

        private void UpdateUI(WeatherData w)
        {
            lblCity.Text = w.City?.ToUpper();
            lblDate.Text = DateTime.Now.ToString("dddd, dd MMM yyyy");
            lblTemp.Text = $"{w.Temperature:F0}°";
            lblDesc.Text = Capitalize(w.Description);
            lblAdvice.Text = w.ClothingAdvice ?? "No advice.";
            if (w.Forecasts != null) lvForecast.ItemsSource = w.Forecasts;
        }

        private void Log(string message)
        {
            txtLog.Text += $"[{DateTime.Now:HH:mm:ss}] {message}\n";
            scrollLog.ScrollToBottom();
        }

        private static string Capitalize(string? s) => string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0]) + s[1..];
        private void TxtCity_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Button_Click(sender, e); }
        private void TxtChat_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) BtnChat_Click(sender, e); }

        private void TabControl_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {

        }
    }
}