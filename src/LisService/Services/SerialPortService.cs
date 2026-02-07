using System;
using System.IO.Ports;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LisCommon.Mapping;
using LisCommon.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http;
using System.Text.Json;
using System.Collections.Generic;

namespace LisService.Services;

public class SerialPortService : BackgroundService
{
    private readonly ILogger<SerialPortService> _logger;
    private readonly ServiceOptions _options;
    private readonly HttpClient _http = new();
    private SerialPort? _port;

    public SerialPortService(ILogger<SerialPortService> logger, IOptions<ServiceOptions> opts)
    {
        _logger = logger;
        _options = opts.Value;
        EnsureDatabase();
    }

    private void EnsureDatabase()
    {
        using var conn = new SqliteConnection($"Data Source={_options.DatabasePath}");
        conn.Open();
        var cmd = conn.CreateCommand();
        cmd.CommandText = @"CREATE TABLE IF NOT EXISTS raw_messages (id INTEGER PRIMARY KEY AUTOINCREMENT, timestamp TEXT, raw TEXT);";
        cmd.ExecuteNonQuery();
        cmd.CommandText = @"CREATE TABLE IF NOT EXISTS parsed_results (id INTEGER PRIMARY KEY AUTOINCREMENT, sample_id TEXT, timestamp TEXT, json TEXT);";
        cmd.ExecuteNonQuery();
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting SerialPortService");
        _port = new SerialPort(_options.ComPort, _options.BaudRate, Parity.None, _options.DataBits, StopBits.One);
        _port.NewLine = "\r\n";
        _port.DataReceived += OnDataReceived;
        try
        {
            _port.Open();
            _logger.LogInformation("Opened serial port {port}", _options.ComPort);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open serial port");
        }

        return Task.CompletedTask;
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping SerialPortService");
        try
        {
            _port?.Close();
        }
        catch { }
        return base.StopAsync(cancellationToken);
    }

    private async void OnDataReceived(object? sender, SerialDataReceivedEventArgs e)
    {
        try
        {
            var sp = (SerialPort?)sender;
            if (sp == null) return;
            var raw = sp.ReadLine();
            _logger.LogInformation("Received: {raw}", raw);
            SaveRaw(raw);
            var parsed = ParseMessage(raw);
            if (parsed != null)
            {
                SaveParsed(parsed);
                await SendWithRetry(parsed);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling serial data");
        }
    }

    private void SaveRaw(string raw)
    {
        using var conn = new SqliteConnection($"Data Source={_options.DatabasePath}");
        conn.Open();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO raw_messages (timestamp, raw) VALUES ($ts, $raw)";
        cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("$raw", raw);
        cmd.ExecuteNonQuery();
    }

    private void SaveParsed(TestResult r)
    {
        using var conn = new SqliteConnection($"Data Source={_options.DatabasePath}");
        conn.Open();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO parsed_results (sample_id, timestamp, json) VALUES ($sid, $ts, $json)";
        cmd.Parameters.AddWithValue("$sid", r.SampleId);
        cmd.Parameters.AddWithValue("$ts", r.Timestamp.ToString("o"));
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(r.Parameters));
        cmd.ExecuteNonQuery();
    }

    private TestResult? ParseMessage(string raw)
    {
        // Example expected formats (varies by analyser):
        // ID:12345 GLU:NEG PRO:TRACE LEU:NEG BLD:NEG NIT:NEG KET:NEG PH:6.0 SG:1.015
        // Or comma separated: 12345,GLU:NEG,PRO:TRACE,...

        try
        {
            var r = new TestResult { RawMessage = raw, Timestamp = DateTime.UtcNow };
            // find sample id
            var idMatch = Regex.Match(raw, @"ID[:=]?\s*(\w+)", RegexOptions.IgnoreCase);
            if (!idMatch.Success)
            {
                // try numeric start
                var startMatch = Regex.Match(raw, @"^(\w+)[,\s]");
                if (startMatch.Success) r.SampleId = startMatch.Groups[1].Value;
            }
            else r.SampleId = idMatch.Groups[1].Value;

            var paramPattern = new Regex(@"(GLU|PRO|LEU|BLD|NIT|KET|PH|SG)[:=]?\s*([^\s,;]+)", RegexOptions.IgnoreCase);
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in paramPattern.Matches(raw))
            {
                var key = m.Groups[1].Value.ToUpperInvariant();
                var val = m.Groups[2].Value;
                var lisKey = AnalyserMapper.ToLis(key) ?? key;
                dict[lisKey] = val;
            }

            if (dict.Count == 0 && string.IsNullOrEmpty(r.SampleId))
            {
                _logger.LogWarning("Unable to parse message: {raw}", raw);
                return null;
            }

            r.Parameters = dict;
            return r;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ParseMessage failed");
            return null;
        }
    }

    private async Task SendWithRetry(TestResult result)
    {
        var payload = new {
            sampleId = result.SampleId,
            timestamp = result.Timestamp,
            parameters = result.Parameters
        };
        var content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json");
        int attempts = 0;
        while (attempts < 5)
        {
            try
            {
                var resp = await _http.PostAsync(_options.ApiEndpoint, content);
                if (resp.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Sent result for {id}", result.SampleId);
                    return;
                }
                _logger.LogWarning("API returned {code}", resp.StatusCode);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "API send failed, attempt {attempt}", attempts + 1);
            }
            attempts++;
            await Task.Delay(TimeSpan.FromSeconds(5 * attempts));
        }

        _logger.LogError("Failed to send result for {id} after retries", result.SampleId);
    }
}
