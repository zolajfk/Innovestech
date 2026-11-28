# Builds the Next.js site and assembles a self-contained folder for IIS.
# Usage (on your PC, once the live CMS is running):  .\scripts\publish-web.ps1 -Out C:\Publish\innovestech-web
# Set UMBRACO_URL / UMBRACO_API_KEY / NEXT_PUBLIC_MEDIA_URL / SITE_URL / NEXT_PUBLIC_GA_ID /
# NEXT_PUBLIC_RECAPTCHA_SITE_KEY in the same window first: pages are prerendered from Umbraco and the
# NEXT_PUBLIC_ values are built into the site. See docs\deployment-guide.md step 5.1.
param([Parameter(Mandatory)][string]$Out)

$ErrorActionPreference = 'Stop'
$web = Join-Path $PSScriptRoot '..\src\innovestech-web'

# .env.local (your local keys) must not be built into the live site.
if (Test-Path "$web\.env.local") {
    Write-Warning "src\innovestech-web\.env.local exists. Its values would override the settings in this window. Rename it (e.g. to .env.local.off) and run again."
    exit 1
}

Push-Location $web
try {
    npm ci
    npm run build
} finally { Pop-Location }

New-Item -ItemType Directory -Force $Out | Out-Null
Copy-Item "$web\.next\standalone\*" $Out -Recurse -Force
New-Item -ItemType Directory -Force "$Out\.next\static" | Out-Null
Copy-Item "$web\.next\static\*" "$Out\.next\static" -Recurse -Force
if (Test-Path "$web\public") { Copy-Item "$web\public" $Out -Recurse -Force }
# web.config is created once by hand on the server (template in docs\deployment-guide.md) and is never overwritten here.
New-Item -ItemType Directory -Force "$Out\logs" | Out-Null
Write-Host "Published to $Out. Stop the IIS site, copy the files over (keep web.config and logs), start it again."
