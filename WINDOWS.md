# Running LIS Middleware on Windows

This document explains how to build, run, test and install the LIS Windows Service and the WPF admin UI on Windows.

## Prerequisites
- Windows 10/11 or Server with administrative rights for service installation.
- .NET runtime: Microsoft.NETCore.App 10.x (install runtime or SDK). Download from https://dotnet.microsoft.com/
- (Optional) Visual Studio 2022/2023 with .NET Desktop and .NET Core workloads for editing or debugging.
- If you need virtual serial ports for testing: install `com0com` or another virtual COM pair tool.

## Repository layout
- `src/LisService` — Worker service reading serial port, storing in SQLite, sending results to a REST API.
- `src/LisAdmin` — WPF admin UI to view messages and edit `appsettings.json`.
- `src/LisCommon` — Shared models and mapping.

## Configuration
- Edit `src/LisService/appsettings.json` and set values in `ServiceOptions`:

- `ComPort` — serial port (e.g., `COM3`).
- `BaudRate`, `DataBits`, `Parity`, `StopBits` — serial settings (defaults: 9600,8,None,One).
- `DatabasePath` — SQLite file path (default: `lis_data.db`).
- `ApiEndpoint` — REST API URL where parsed results are POSTed.

## Build
1. Open an elevated Developer PowerShell or Command Prompt.
2. From repository root:

```powershell
dotnet build -c Release
```

## Publish (recommended for production)
1. Publish a framework-dependent Windows x64 executable (preferred):

```powershell
dotnet publish src/LisService -c Release -r win-x64 --self-contained false -o C:\deploy\LisService
```

2. Publish the WPF admin (for Windows):

```powershell
dotnet publish src/LisAdmin -c Release -r win-x64 --self-contained false -o C:\deploy\LisAdmin
```

## Run for debugging (console)
- To run the service in a console (recommended during development):

```powershell
dotnet run --project src/LisService
```

- Logs will print to the console. If the app cannot open the COM port it will log an error.

## Run the WPF admin
- Double-click the published exe in `C:\deploy\LisAdmin` or run:

```powershell
dotnet run --project src/LisAdmin
```

## Persisting configuration
- The WPF admin edits `src/LisService/appsettings.json` (or the published `appsettings.json` next to the service exe). After editing, restart the service or re-run the exe for changes to take effect.

## Installing as a Windows Service
### Option A — Using `sc.exe` (framework-dependent exe)
1. Ensure you published the service to `C:\deploy\LisService`.
2. Create the service (run as Administrator):

```powershell
sc create LisService binPath= "C:\deploy\LisService\LisService.exe" DisplayName= "LIS Middleware Service" start= auto
sc description LisService "Reads URIT US-1000 via RS-232 and sends results to LIS REST API"
```

3. Start the service:

```powershell
sc start LisService
```

### Option B — Using PowerShell `New-Service`

```powershell
New-Service -Name LisService -BinaryPathName "C:\deploy\LisService\LisService.exe" -DisplayName "LIS Middleware Service" -Description "Reads URIT US-1000 via RS-232 and sends results to LIS REST API" -StartupType Automatic
Start-Service LisService
```

Note: The service account must have access to the serial port (COMx). If using `LocalSystem` this is usually allowed; if using a custom account grant appropriate permissions.

## Running as a service vs. running in console
- While running as a Windows Service, console output is not visible — use Event Viewer or add file logging (Serilog) for diagnostics.

## Testing without hardware
1. Create a virtual COM pair (com0com). Example: pair `COM3` <-> `COM4`.
2. Configure `ComPort` in `appsettings.json` to `COM3` and run the service.
3. Open a terminal on the other port (`COM4`) (use RealTerm, PuTTY or a small Python script) and send a test line:

Example test line (single CRLF-terminated line):

```
ID:12345 GLU:NEG PRO:TRACE LEU:NEG BLD:NEG NIT:NEG KET:NEG PH:6.0 SG:1.015
```

## Local REST API receiver for testing
- Run a tiny receiver (Python) to confirm POST payloads arrive:

```powershell
python - <<'PY'
from flask import Flask, request
app = Flask(__name__)
@app.route('/api/results', methods=['POST'])
def recv():
	print('Received:', request.json)
	return '', 204
app.run(host='127.0.0.1', port=5000)
PY
```

Set `ApiEndpoint` to `http://127.0.0.1:5000/api/results` in `appsettings.json`.

## Troubleshooting
- If the service fails to start, check Windows Event Viewer under `Windows Logs -> Application` for errors from the host.
- If the COM port cannot open: verify the port name, that no other process holds the port, and that the service account has access.
- If results are not reaching API: ensure network/firewall allows outbound calls from host to `ApiEndpoint`.
- Inspect SQLite `lis_data.db` (in service working folder) using `DB Browser for SQLite` or `sqlite3` to confirm raw messages are stored.

## Improving logging
- By default the worker logs to console. For production install, add Serilog (file logging) and configure sinks so you can review logs when running as a service.

## Security
- Use HTTPS for `ApiEndpoint` in production and validate TLS certificates.
- Restrict service account permissions to only what's needed, and protect the machine-level SQLite file with NTFS permissions.

## Next steps (recommended)
- Add Serilog file logging so service logs are available when running under Service Control Manager.
- Add an installer script (PowerShell) to publish, copy files, create the service and set permissions.

## References
- Service publish: `dotnet publish --help`
- Windows service creation: `sc create` and `New-Service` docs

For quick reference, open the config file here: [src/LisService/appsettings.json](src/LisService/appsettings.json)

