# pngcli setup

Building needs the .NET 10 SDK.

```powershell
dotnet test tests
```

The tests make their own PNGs in a temp folder, with their own encoder.

To make `pngcli.exe`, one file that runs without .NET installed (Native AOT):

```powershell
$env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
dotnet publish src -c Release -r win-x64 -p:PublishAot=true -p:DebugType=none -o publish
```

This needs Visual Studio's "Desktop development with C++" workload. The first line is there because the build runs `vswhere.exe` from the PATH and fails without it.

## Releasing

Run the **Release** workflow on GitHub. `test` makes a draft, and `release` publishes. Projects that use pngcli download the newest release from `https://github.com/vchelaru/pngcli/releases/latest/download/pngcli-win-x64.zip`.
