# Publishes the Umbraco 17 CMS for IIS.
# Usage:  .\scripts\publish-cms.ps1 -Out C:\Publish\innovestech-cms
param([Parameter(Mandatory)][string]$Out)

$ErrorActionPreference = 'Stop'
dotnet publish (Join-Path $PSScriptRoot '..\src\Innovestech.Cms\Innovestech.Cms.csproj') -c Release -o $Out
Write-Host "Published to $Out. Make sure appsettings.Production.json exists on the server (see docs\deployment-guide.md)."
