# ============================================
# WinForms Layout Inspector — Docker Image
# ============================================
# Multi-stage build for scanning WinForms assemblies
# Note: Layout checking requires Windows runtime (WinForms).
# This image is optimized for: building, testing, and CLI operations.
# ============================================

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build-base
WORKDIR /src

# Restore all solutions
COPY ["WinFormsLayoutInspector.slnx", "."] 2>/dev/null || true
COPY src/WinFormsLayoutInspector/WinFormsLayoutInspector.csproj src/WinFormsLayoutInspector/
COPY src/WinFormsLayoutInspector.Analyzers/WinFormsLayoutInspector.Analyzers.csproj src/WinFormsLayoutInspector.Analyzers/
COPY cli/WinFormsLayoutInspector.Cli/WinFormsLayoutInspector.Cli.csproj cli/WinFormsLayoutInspector.Cli/
COPY tests/WinFormsLayoutInspector.Tests/WinFormsLayoutInspector.Tests.csproj tests/WinFormsLayoutInspector.Tests/

RUN dotnet restore

# Copy everything and build
COPY . .

RUN dotnet build cli/WinFormsLayoutInspector.Cli/WinFormsLayoutInspector.Cli.csproj -c Debug --no-restore && \
    dotnet publish cli/WinFormsLayoutInspector.Cli/WinFormsLayoutInspector.Cli.csproj -c Debug -o /app/publish --no-build

# ============================================
# Runtime stage
# ============================================
FROM mcr.microsoft.com/dotnet/runtime:8.0 AS runtime
WORKDIR /app
COPY --from=build-base /app/publish .

ENTRYPOINT ["winformslint"]
