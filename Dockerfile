# WinForms layout checking instantiates real controls, so this image must be a
# Windows container. Build and run with Docker Desktop switched to Windows
# containers mode. GitHub-hosted runners only build Linux images — the image is
# built manually, not in CI (see .github/workflows/ci.yml).
#
#   docker build -t layoutguard .
#   docker run --rm -v C:\path\to\app:C:\app layoutguard check C:\app\MyApp.dll
#
# The ltsc2022 server-core SDK image includes the Windows Desktop runtime
# (WinForms/WPF), which runtime-only Windows images do not.

FROM mcr.microsoft.com/dotnet/sdk:8.0-windowsservercore-ltsc2022
WORKDIR C:\src
COPY . .
RUN dotnet publish cli\LayoutGuard.Cli\LayoutGuard.Cli.csproj -c Release -o C:\layoutguard --nologo
ENTRYPOINT ["dotnet", "C:\\layoutguard\\LayoutGuard.Cli.dll"]
