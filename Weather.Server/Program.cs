using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Weather.Common;
using DotNetEnv;
using Microsoft.Extensions.Caching.Memory;

namespace Weather.Server
{
    class Program
    {
        private const int TcpPort = 8888;
        private const int UdpPort = 8889;
        private static string _apiKey = string.Empty;

        // [ĐÃ SỬA] Khởi tạo luôn để tránh lỗi Null Reference
        private static readonly HttpClient _httpClient = new();
        private static readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());

        static async Task Main()
        {
            Env.Load();
            _apiKey = Environment.GetEnvironmentVariable("OPENWEATHER_API_KEY")
                     ?? throw new Exception("Không tìm thấy API Key trong file .env!");

            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("=== WEATHER SERVER (FIXED) ===");

            _ = Task.Run(StartUdpServer);

            TcpListener server = new(IPAddress.Any, TcpPort);
            server.Start();
            Console.WriteLine($"[TCP] Weather Server running on port {TcpPort}...");
            Console.WriteLine($"[UDP] Chat Server listening on port {UdpPort}...");

            while (true)
            {
                TcpClient client = await server.AcceptTcpClientAsync();
                _ = Task.Run(() => HandleTcpClientAsync(client));
            }
        }

        static async Task StartUdpServer()
        {
            using UdpClient udpServer = new(UdpPort);
            while (true)
            {
                try
                {
                    var result = await udpServer.ReceiveAsync();
                    string message = Encoding.UTF8.GetString(result.Buffer);

                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine($"[UDP CHAT] From {result.RemoteEndPoint}: {message}");
                    Console.ResetColor();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[UDP Error] {ex.Message}");
                }
            }
        }

        static async Task HandleTcpClientAsync(TcpClient client)
        {
            try
            {
                using (client)
                using (NetworkStream stream = client.GetStream())
                {
                    byte[] buffer = new byte[8192];
                    int bytesRead = await stream.ReadAsync(buffer);

                    if (bytesRead > 0)
                    {
                        string request = Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
                        // Console.WriteLine($"[TCP] Request: {request}");

                        WeatherData responseData;

                        if (request.StartsWith("forecast ", StringComparison.OrdinalIgnoreCase))
                        {
                            // [ĐÃ SỬA] Substring simplified (IDE0057)
                            string city = request[9..].Trim();
                            responseData = await GetForecastAsync(city);
                        }
                        else
                        {
                            responseData = await GetWeatherAsync(request);
                        }

                        string jsonResponse = JsonSerializer.Serialize(responseData);
                        byte[] responseBytes = Encoding.UTF8.GetBytes(jsonResponse);
                        await stream.WriteAsync(responseBytes);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TCP Error] {ex.Message}");
            }
        }

        static async Task<WeatherData> GetWeatherAsync(string city)
        {
            string cacheKey = $"weather_{city.ToLower().Trim()}";

            // [ĐÃ SỬA] _cache không còn nullable nữa nên không cần check null
            if (_cache.TryGetValue(cacheKey, out WeatherData? cachedData) && cachedData != null)
            {
                cachedData.Message = "Data from Cache";
                return cachedData;
            }

            try
            {
                string url = $"https://api.openweathermap.org/data/2.5/weather?q={city}&appid={_apiKey}&units=metric";
                var response = await _httpClient.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                    return new WeatherData { IsSuccess = false, Message = $"City '{city}' not found." };

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var data = new WeatherData
                {
                    City = root.GetProperty("name").GetString(),
                    Country = root.GetProperty("sys").GetProperty("country").GetString(),
                    Description = root.GetProperty("weather")[0].GetProperty("description").GetString() ?? "",
                    Temperature = root.GetProperty("main").GetProperty("temp").GetDouble(),
                    FeelsLike = root.GetProperty("main").GetProperty("feels_like").GetDouble(),
                    Humidity = root.GetProperty("main").GetProperty("humidity").GetInt32(),
                    Pressure = root.GetProperty("main").GetProperty("pressure").GetInt32(),
                    WindSpeed = root.GetProperty("wind").GetProperty("speed").GetDouble(),
                    Visibility = root.GetProperty("visibility").GetInt32(),
                    IsSuccess = true
                };

                data.ClothingAdvice = GenerateClothingAdvice(data.Temperature, data.Description);

                _cache.Set(cacheKey, data, TimeSpan.FromMinutes(5));
                return data;
            }
            catch
            {
                return new WeatherData { IsSuccess = false, Message = "Internal Server Error" };
            }
        }

        static async Task<WeatherData> GetForecastAsync(string city)
        {
            string cacheKey = $"forecast_{city.ToLower().Trim()}";
            if (_cache.TryGetValue(cacheKey, out WeatherData? cachedData) && cachedData != null)
            {
                cachedData.Message = "Forecast from Cache";
                return cachedData;
            }

            try
            {
                string url = $"https://api.openweathermap.org/data/2.5/forecast?q={city}&appid={_apiKey}&units=metric&cnt=5";
                var response = await _httpClient.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                    return new WeatherData { IsSuccess = false, Message = $"City '{city}' not found." };

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                // [ĐÃ SỬA] Collection initialization simplified
                var data = new WeatherData
                {
                    City = root.GetProperty("city").GetProperty("name").GetString(),
                    Country = root.GetProperty("city").GetProperty("country").GetString(),
                    IsSuccess = true,
                    Forecasts = [] // Cú pháp mới của C# 12
                };

                foreach (var item in root.GetProperty("list").EnumerateArray())
                {
                    data.Forecasts.Add(new ForecastItem
                    {
                        Time = item.GetProperty("dt_txt").GetString() ?? "",
                        Temperature = item.GetProperty("main").GetProperty("temp").GetDouble(),
                        Description = item.GetProperty("weather")[0].GetProperty("description").GetString() ?? ""
                    });
                }

                if (data.Forecasts.Count > 0)
                {
                    var first = data.Forecasts[0];
                    data.Temperature = first.Temperature;
                    data.Description = first.Description;
                    data.ClothingAdvice = GenerateClothingAdvice(data.Temperature, data.Description);
                }

                _cache.Set(cacheKey, data, TimeSpan.FromMinutes(10));
                return data;
            }
            catch
            {
                return new WeatherData { IsSuccess = false, Message = "Forecast Error" };
            }
        }

        static string GenerateClothingAdvice(double temp, string condition)
        {
            StringBuilder advice = new();
            condition = condition.ToLower();

            if (temp < 10) advice.Append("Trời rét buốt! Cần áo phao dày. ");
            else if (temp < 18) advice.Append("Trời lạnh. Hãy mặc áo khoác. ");
            else if (temp < 25) advice.Append("Mát mẻ. Sơ mi/áo thun là ổn. ");
            else if (temp < 32) advice.Append("Hơi nóng. Mặc đồ thoáng. ");
            else advice.Append("Nắng nóng! Hạn chế ra đường. ");

            if (condition.Contains("rain")) advice.Append("Có mưa, nhớ mang ô!");
            return advice.ToString();
        }
    }
}