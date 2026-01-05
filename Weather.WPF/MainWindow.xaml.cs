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

        private async void Button_Click(object sender, RoutedEventArgs e)
        {
            string city = txtCity.Text.Trim();
            if (string.IsNullOrEmpty(city)) return;

            lblCity.Text = "SCANNING...";
            lblAdvice.Text = "Establishing TCP Connection...";
            lvForecast.ItemsSource = null;
            Log($"[TCP] Connecting to {ServerIp}:{TcpPort}...");

            try
            {
                using TcpClient client = new();
                await client.ConnectAsync(ServerIp, TcpPort);
                using NetworkStream stream = client.GetStream();

                byte[] data = Encoding.UTF8.GetBytes($"forecast {city}");
                await stream.WriteAsync(data);
                Log($"[TCP] Sent request: 'forecast {city}'");

                byte[] buffer = new byte[65536];
                int bytesRead = await stream.ReadAsync(buffer);
                string jsonResponse = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                Log($"[TCP] Received {bytesRead} bytes.");

                var weather = JsonSerializer.Deserialize<WeatherData>(jsonResponse);

                if (weather != null && weather.IsSuccess)
                {
                    UpdateUI(weather);
                    Log($"[SUCCESS] Data updated for {weather.City}.");
                }
                else
                {
                    string error = weather?.Message ?? "Unknown Error";
                    lblCity.Text = "ERROR";
                    lblAdvice.Text = error;
                    Log($"[ERROR] Server responded: {error}");
                }
            }
            catch (Exception ex)
            {
                lblCity.Text = "FAILED";
                lblAdvice.Text = "Check connection.";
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
                Log($"[UDP] Sent to port {UdpPort}: \"{msg}\"");
                txtChat.Clear();
            }
            catch (Exception ex) { Log($"[UDP ERROR] {ex.Message}"); }
        }

        private void UpdateUI(WeatherData w)
        {
            lblCity.Text = w.City?.ToUpper();
            lblDate.Text = DateTime.Now.ToString("HH:mm - dddd, dd MMM yyyy");
            lblTemp.Text = $"{w.Temperature:F0}°C";
            lblDesc.Text = Capitalize(w.Description);
            lblFeelsLike.Text = $"Feels like {w.FeelsLike:F1}°C";
            lblHumidity.Text = $"{w.Humidity}%";
            lblWind.Text = $"{w.WindSpeed} m/s";
            lblAdvice.Text = w.ClothingAdvice ?? "No advice.";
            if (w.Forecasts != null) lvForecast.ItemsSource = w.Forecasts;
        }

        private void Log(string message)
        {
            txtLog.Text += $"[{DateTime.Now:HH:mm:ss}] {message}\n";
            scrollLog.ScrollToBottom();
        }

        private string Capitalize(string? s) => string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0]) + s[1..];
        private void TxtCity_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Button_Click(sender, e); }
        private void TxtChat_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) BtnChat_Click(sender, e); }
    }
}