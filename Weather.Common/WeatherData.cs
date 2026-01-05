namespace Weather.Common
{
    // Class con cho dự báo
    public class ForecastItem
    {
        public string Time { get; set; } = string.Empty;
        public double Temperature { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    public class WeatherData
    {
        public string? City { get; set; }
        public string? Country { get; set; }
        public string? Description { get; set; }

        public double Temperature { get; set; }
        public double FeelsLike { get; set; }

        public int Humidity { get; set; }

        // [ĐÃ SỬA] Thêm lại 2 trường này để Server không bị lỗi
        public int Pressure { get; set; }
        public int Visibility { get; set; }

        public double WindSpeed { get; set; }

        public bool IsSuccess { get; set; } = true;
        public string? Message { get; set; }
        public string? ClothingAdvice { get; set; }

        // Danh sách dự báo
        public List<ForecastItem>? Forecasts { get; set; }
    }
}