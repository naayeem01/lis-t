using Microsoft.Data.Sqlite;
using System;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace LisAdmin;

public partial class MainWindow : Window
{
    private string _dbPath = "lis_data.db";
    private string _serviceConfigPath = GetServiceConfigPath();

    public MainWindow()
    {
        InitializeComponent();
        LoadComPorts();
        LoadMessages();
        LoadConfigToUi();
    }

    private static string GetServiceConfigPath()
    {
        // Look for the service appsettings.json in the expected project folder relative to repo root.
        var p = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "src", "LisService", "appsettings.json");
        return Path.GetFullPath(p);
    }

    private void LoadConfigToUi()
    {
        try
        {
            if (!File.Exists(_serviceConfigPath)) return;
            using var fs = File.OpenRead(_serviceConfigPath);
            using var doc = JsonDocument.Parse(fs);
            if (doc.RootElement.TryGetProperty("ServiceOptions", out var so))
            {
                if (so.TryGetProperty("ComPort", out var cp))
                {
                    var port = cp.GetString();
                    if (!string.IsNullOrEmpty(port) && ComCombo.Items.Contains(port) == false)
                    {
                        // ensure it's in the list
                        var items = SerialPort.GetPortNames().OrderBy(n => n).ToList();
                        items.Insert(0, port);
                        ComCombo.ItemsSource = items;
                        ComCombo.SelectedIndex = 0;
                    }
                    else
                    {
                        if (ComCombo.Items.Count > 0) ComCombo.SelectedIndex = 0;
                    }
                }
            }
        }
        catch { }
    }

    private void LoadComPorts()
    {
        ComCombo.ItemsSource = SerialPort.GetPortNames().OrderBy(n => n);
        if (ComCombo.Items.Count > 0) ComCombo.SelectedIndex = 0;
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        LoadComPorts();
        LoadMessages();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var port = ComCombo.SelectedItem?.ToString() ?? "COM3";
        try
        {
            JsonDocument? doc = null;
            JsonElement root;
            using (var stream = File.Open(_serviceConfigPath, FileMode.OpenOrCreate, FileAccess.ReadWrite))
            {
                using var sr = new StreamReader(stream, leaveOpen: true);
                var text = sr.ReadToEnd();
                stream.Seek(0, SeekOrigin.Begin);
                stream.SetLength(0);
                if (string.IsNullOrWhiteSpace(text))
                {
                    var obj = new
                    {
                        ServiceOptions = new { ComPort = port }
                    };
                    var bytes = JsonSerializer.SerializeToUtf8Bytes(obj, new JsonSerializerOptions { WriteIndented = true });
                    stream.Write(bytes, 0, bytes.Length);
                }
                else
                {
                    doc = JsonDocument.Parse(text);
                    var rootElem = doc.RootElement.Clone();
                    using var docOut = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
                    docOut.WriteStartObject();
                    foreach (var prop in rootElem.EnumerateObject())
                    {
                        if (prop.NameEquals("ServiceOptions"))
                        {
                            docOut.WritePropertyName("ServiceOptions");
                            docOut.WriteStartObject();
                            foreach (var p in prop.Value.EnumerateObject())
                            {
                                if (p.NameEquals("ComPort"))
                                {
                                    docOut.WriteString("ComPort", port);
                                }
                                else
                                {
                                    p.WriteTo(docOut);
                                }
                            }
                            docOut.WriteEndObject();
                        }
                        else
                        {
                            prop.WriteTo(docOut);
                        }
                    }
                    docOut.WriteEndObject();
                    docOut.Flush();
                }
            }

            MessageBox.Show($"Saved COM port: {port}\nRestart the service to apply changes.");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save config: {ex.Message}");
        }
    }

    private void LoadMessages()
    {
        MessagesList.Items.Clear();
        if (!System.IO.File.Exists(_dbPath)) return;
        using var conn = new SqliteConnection($"Data Source={_dbPath}");
        conn.Open();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT timestamp, raw FROM raw_messages ORDER BY id DESC LIMIT 100";
        using var rdr = cmd.ExecuteReader();
        while (rdr.Read())
        {
            var ts = rdr.GetString(0);
            var raw = rdr.GetString(1);
            MessagesList.Items.Add($"{ts} - {raw}");
        }
    }
}
