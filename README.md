# LIS Middleware Example

This repository contains a small example of a Windows Service and a WPF admin UI for connecting to a URIT US-1000 urine analyser over RS-232, parsing results, storing raw messages in SQLite, mapping analyser codes to LIS codes, and sending results to a REST API with retry.

Projects:
- `src/LisService` - Worker service that reads the serial port and sends results.
- `src/LisAdmin` - Simple WPF admin UI to view recent raw messages and configure COM port (manual restart needed).
- `src/LisCommon` - Shared models and mapping.

Notes:
- The service reads lines from the configured COM port and attempts to parse parameters such as GLU, PRO, LEU, BLD, NIT, KET, PH, SG.
- Raw messages are stored in `lis_data.db` SQLite file in the working directory.
- Edit `ServiceOptions` in `src/LisService/Services/ServiceOptions.cs` or provide configuration via `appsettings.json` for COM port and API endpoint.
- The WPF app reads the same SQLite file to show recent messages.

Build and run (Windows):

1. Build solution:
   dotnet build

2. Run the worker (for debugging):
   dotnet run --project src/LisService

3. Run the admin UI:
   dotnet run --project src/LisAdmin

This is a minimal example and intended as a starting point. For production: add proper configuration persistence, Windows Service installer/registration, secure TLS for API, structured logging (Serilog), better parsing for the specific analyser format, and tests.
# lis-t