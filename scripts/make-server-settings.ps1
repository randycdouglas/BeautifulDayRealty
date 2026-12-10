<#
  Merges the search-connection keys into a downloaded copy of the BDR server's appsettings.Local.json (L10-A).

  Run it yourself:   .\scripts\make-server-settings.ps1 -ServerFile C:\path\to\appsettings.Local.json
  Optional:          -SettingsFile <path to bdr-search-settings.json>   (default: the search repo's .local\server\bdr-search-settings.json)

  It keeps every other key in the server file, writes the merged result back, reads it back to check, and
  prints key names only. Values (the token) are never printed. Upload the merged file to the server afterward.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ServerFile,
    [string]$SettingsFile = (Join-Path (Split-Path $PSScriptRoot -Parent | Split-Path -Parent) 'RealEstateMLS\.local\server\bdr-search-settings.json')
)
$ErrorActionPreference = 'Stop'

if (-not (Test-Path $ServerFile)) { throw "Server file not found: $ServerFile" }
if (-not (Test-Path $SettingsFile)) { throw "Settings file not found: $SettingsFile" }

function ConvertTo-Table($obj) {
    $t = [ordered]@{}
    foreach ($p in $obj.PSObject.Properties) {
        $t[$p.Name] = if ($p.Value -is [pscustomobject]) { ConvertTo-Table $p.Value } else { $p.Value }
    }
    $t
}
function Merge-Table($into, $from) {
    foreach ($k in $from.Keys) {
        if ($from[$k] -is [System.Collections.IDictionary] -and $into.Contains($k) -and $into[$k] -is [System.Collections.IDictionary]) { Merge-Table $into[$k] $from[$k] }
        else { $into[$k] = $from[$k] }
    }
}

$server = ConvertTo-Table (Get-Content $ServerFile -Raw | ConvertFrom-Json)
$add = ConvertTo-Table (Get-Content $SettingsFile -Raw | ConvertFrom-Json)
Merge-Table $server $add
($server | ConvertTo-Json -Depth 10) | Set-Content -Path $ServerFile -Encoding utf8

$check = Get-Content $ServerFile -Raw | ConvertFrom-Json
$search = $check.Search
foreach ($name in 'ApiBaseUrl', 'SettingsToken') {
    if ($null -eq $search -or [string]::IsNullOrWhiteSpace([string]$search.$name)) { throw "Search:$name is missing after the merge." }
}
if (([string]$search.SettingsToken).Length -lt 32) { throw 'Search:SettingsToken is shorter than 32 characters.' }
$leads = $check.Leads
if ($null -ne $leads) {
    if (([string]$leads.IntakeToken).Length -lt 32) { throw "Leads:IntakeToken is shorter than 32 characters." }
}
Write-Host 'Merged. Keys now in the file:'
function Show-Keys($o, $prefix) { foreach ($p in $o.PSObject.Properties) { if ($p.Value -is [pscustomobject]) { Show-Keys $p.Value "$prefix$($p.Name):" } else { Write-Host "  $prefix$($p.Name)" } } }
Show-Keys $check ''
Write-Host 'Upload this file to the server next. Values were not printed.'
