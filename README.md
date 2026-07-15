# Qibix MDB Device Reset Tool

A simple Windows desktop utility to reset Qibix MDB USB COM port devices.

## Features

- **Simple GUI**: Dropdown for device selection, reset button, and status display
- **Device Reset**: Disables device, waits 5 seconds, then re-enables it
- **Self-Healing**: Optional background watchdog that monitors device status every 60 seconds
- **Remote Trigger**: Watches for `C:\Qibix\reset.flag` file to trigger reset remotely
- **Configuration File**: JSON-based configuration for VID/PID patterns (no code changes needed)
- **File Logging**: Comprehensive logging to file for production troubleshooting

## Requirements

- Windows 10 or Windows 11
- Administrator privileges (required for device management)
- .NET 8.0 Runtime (included in self-contained build)

## Building

Build directly from the project file (recommended for single-project):

```bash
dotnet publish QibixResetTool.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Or build from the solution file:

```bash
dotnet publish QibixResetTool.sln -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The executable will be in `bin\Release\net8.0-windows\win-x64\publish\QibixResetTool.exe`

## Configuration

### VID/PID Configuration

The application uses a `config.json` file to configure VID/PID patterns for device detection. The file is automatically created on first run with default values.

**Location**: `config.json` in the same directory as the executable

**Format**:
```json
{
  "VidPidPatterns": [
    "VID_16D0&PID_0BD7"
  ]
}
```

You can add multiple patterns:
- Full match: `"VID_16D0&PID_0BD7"` - matches specific VID and PID
- VID only: `"VID_16D0"` - matches any device with this Vendor ID

If the configuration file is missing or invalid, the application will use default values (VID_16D0&PID_0BD7 for Qibixx MDB-USB).

### Logging

The application logs all operations to a log file for troubleshooting:

**Location**: `logs\QibixResetTool_YYYY-MM-DD.log` in the application directory

Logs include:
- Application startup/shutdown
- Device detection and enumeration
- Reset operations (manual, remote trigger, self-healing)
- Errors and warnings
- Configuration loading

If the `logs` directory cannot be created, logs will be written to the system temp directory.

## Usage

1. Run the application as Administrator
2. Select your Qibix device from the dropdown
3. Click "Reset Device" to perform a reset
4. Optionally enable self-healing for automatic monitoring

### Remote Trigger

To trigger a reset remotely, create the file:
```
C:\Qibix\reset.flag
```

The application will detect the file, perform the reset, and delete the file automatically.

## Architecture

- **Framework**: .NET 8.0 Windows Forms
- **Platform**: x64
- **Device Management**: Windows Management Instrumentation (WMI)
- **Output**: Single self-contained EXE
