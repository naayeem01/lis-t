namespace LisService.Services
{
    public class ServiceOptions
    {
        public string ComPort { get; set; } = "COM3";
        public int BaudRate { get; set; } = 9600;
        public int DataBits { get; set; } = 8;
        public string Parity { get; set; } = "None";
        public string StopBits { get; set; } = "One";
        public string DatabasePath { get; set; } = "lis_data.db";
        public string ApiEndpoint { get; set; } = "http://localhost:5000/api/results";
    }
}
