# Qibix MDB Device Reset Tool

A simple Windows desktop utility to reset Qibix MDB USB COM port devices.

## Features

- **Simple GUI**: Dropdown for device selection, reset button, and status display
- **Device Reset**: Disables device, waits 5 seconds, then re-enables it
- **Self-Healing**: Optional background watchdog that monitors device status every 60 seconds
- **Remote Trigger**: Watches for `C:\Qibix\reset.flag` file to trigger reset remotely

## Requirements

- Windows 10 or Windows 11
- Administrator privileges (required for device management)
- .NET 6.0 Runtime (included in self-contained build)

## Building

Build directly from the project file (recommended for single-project):

```bash
dotnet publish QibixResetTool.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Or build from the solution file:

```bash
dotnet publish QibixResetTool.sln -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The executable will be in `bin\Release\net6.0-windows\win-x64\publish\QibixResetTool.exe`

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

- **Framework**: .NET 6.0 Windows Forms
- **Platform**: x64
- **Device Management**: Windows Management Instrumentation (WMI)
- **Output**: Single self-contained EXE
