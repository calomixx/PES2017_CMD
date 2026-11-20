#!/usr/bin/env bash
# ============================================================================
#  Lanzador para Linux / macOS / WSL.
#  Necesita el SDK de .NET 8 (https://dotnet.microsoft.com/download).
# ============================================================================
set -e

cd "$(dirname "$0")"

exec dotnet run --project PES2017.csproj -c Release
