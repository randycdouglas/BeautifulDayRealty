<#
  Release check (S10 section 8.1): builds, tests, writes the schema script, publishes to a LOCAL folder and checks the package.

  Changes nothing outside .local\. Uploads nothing. It never calls scripts\publish-prod.ps1, which is the only script that deploys.

  Run from anywhere:  pwsh -NoProfile -ExecutionPolicy Bypass -File scripts\release-check.ps1
    -SkipA11y   leave out the browser test project (tests\BeautifulDay.A11y)
    -SkipTests  leave out every test (build, schema and package checks only; for a quick look, not for a release)
#>
[CmdletBinding()]
param(
    [switch]$SkipA11y,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$web = Join-Path $root 'src/BeautifulDay.Web'
$local = Join-Path $root '.local'
$schema = Join-Path $local 'schema.sql'
$publish = Join-Path $local 'publish'
$problems = New-Object System.Collections.Generic.List[string]
function Fail([string]$message) { $script:problems.Add($message); Write-Host "  FAIL: $message" -ForegroundColor Red }
function Step([string]$title) { Write-Host ''; Write-Host "== $title" -ForegroundColor Cyan }
function Run([string]$label, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$label failed (exit $LASTEXITCODE)." }
}

Push-Location $root
try {
    # 1. Build and test.
    Step '1. Build (Release, zero warnings) and test'
    $log = Join-Path $local 'release-build.log'
    New-Item -ItemType Directory -Force $local | Out-Null
    dotnet build -c Release 2>&1 | Tee-Object -FilePath $log | Out-Null
    if ($LASTEXITCODE -ne 0) { Get-Content $log -Tail 30; throw 'dotnet build failed.' }
    $warnings = (Select-String -Path $log -Pattern '^\s*(\d+) Warning\(s\)' | Select-Object -Last 1).Matches.Groups[1].Value
    if ($warnings -ne '0') { Fail "dotnet build reported $warnings warning(s); see $log" } else { Write-Host '  build: 0 warnings, 0 errors' }

    if ($SkipTests) {
        Write-Host '  tests skipped (-SkipTests)'
    }
    else {
        Run 'dotnet test (BeautifulDay.Tests)' { dotnet test tests/BeautifulDay.Tests -c Release --no-build }
        if ($SkipA11y) { Write-Host '  browser tests skipped (-SkipA11y)' }
        else { Run 'dotnet test (BeautifulDay.A11y)' { dotnet test tests/BeautifulDay.A11y -c Release --no-build } }
    }

    # 2. Schema script.
    Step '2. Schema script (.local\schema.sql)'
    & (Join-Path $PSScriptRoot 'make-schema.ps1')

    $sql = Get-Content $schema -Raw
    Write-Host ("  size: {0:N0} bytes" -f (Get-Item $schema).Length)
    $migrations = [regex]::Matches($sql, "INSERT INTO \[__EFMigrationsHistory\] \(\[MigrationId\], \[ProductVersion\]\)\s+VALUES \(N'([^']+)'") | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
    Write-Host '  migrations in the script (all are applied only when the database lacks them):'
    $migrations | ForEach-Object { Write-Host "    $_" }
    foreach ($pattern in 'DROP TABLE', 'DROP COLUMN', 'ALTER COLUMN') {
        if ($sql -match $pattern) { Fail "the schema script contains $pattern; read it before importing anything" }
    }

    # 3. Local publish (folder, not Web Deploy).
    Step '3. Publish to .local\publish'
    if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
    Run 'dotnet publish' { dotnet publish "$web" -c Release -o "$publish" }

    # 4. Verify the folder.
    Step '4. Package checks'
    foreach ($file in 'BeautifulDay.Web.dll', 'web.config', 'appsettings.json', 'appsettings.Production.json') {
        if (-not (Test-Path (Join-Path $publish $file))) { Fail "$file is missing from the publish folder" }
    }
    $webConfig = Join-Path $publish 'web.config'
    if (Test-Path $webConfig) {
        $text = Get-Content $webConfig -Raw
        if ($text -notmatch 'hostingModel="inprocess"') { Fail 'web.config does not use hostingModel="inprocess"' }
    }
    if (Test-Path (Join-Path $publish 'appsettings.Local.json')) { Fail 'appsettings.Local.json is in the publish folder' }
    if (Test-Path (Join-Path $publish 'App_Data')) { Fail 'an App_Data folder is in the publish folder (it would wipe the server''s keys and media)' }
    $photos = Get-Content (Join-Path $web 'Data/Seed/photos.json') -Raw | ConvertFrom-Json
    foreach ($photo in $photos.photos) {
        if (-not (Test-Path (Join-Path $publish "Data/Seed/photos/$($photo.file)"))) { Fail "seed photograph $($photo.file) is missing" }
    }
    $fonts = Join-Path $publish 'wwwroot/fonts'
    $woff = @(Get-ChildItem $fonts -Filter *.woff2 -ErrorAction SilentlyContinue)
    $licenses = @(Get-ChildItem $fonts -Filter OFL-*.txt -ErrorAction SilentlyContinue)
    if ($woff.Count -ne 3) { Fail "wwwroot/fonts has $($woff.Count) WOFF2 files, expected 3" }
    if ($licenses.Count -ne 2) { Fail "wwwroot/fonts has $($licenses.Count) license texts, expected 2" }
    $endpoints = Join-Path $publish 'BeautifulDay.Web.staticwebassets.endpoints.json'
    if (Test-Path $endpoints) {
        $manifest = Get-Content $endpoints -Raw
        # The test host serves the build manifest (no-cache); the publish manifest is what the host serves: hashed files must be immutable.
        foreach ($pattern in '"Route":"css/site\.[a-z0-9]+\.css","AssetFile":"css/site\.css".{0,300}?max-age=31536000, immutable', '"Route":"fonts/dm-sans\.[a-z0-9]+\.woff2".{0,300}?max-age=31536000, immutable') {
            if ($manifest -notmatch $pattern) { Fail "the publish manifest does not mark a hashed asset immutable: $pattern" }
        }
    }
    else { Fail 'BeautifulDay.Web.staticwebassets.endpoints.json is missing from the publish folder' }

    $prodPath = Join-Path $publish 'appsettings.Production.json'
    if (Test-Path $prodPath) {
        try {
            $prod = Get-Content $prodPath -Raw | ConvertFrom-Json
            if ($prod.Site.LaunchApproved -ne $false) { Fail 'appsettings.Production.json: Site.LaunchApproved is not false (launching is a separate, approved commit)' }
            if ($prod.Search.DefaultBaseUrl -ne '') { Fail 'appsettings.Production.json: Search.DefaultBaseUrl is not blank' }
            if ($null -ne $prod.ConnectionStrings) { Fail 'appsettings.Production.json has a ConnectionStrings section' }
            if ((Get-Content $prodPath -Raw) -match '"[^"]*Password[^"]*"\s*:') { Fail 'appsettings.Production.json has a key named Password' }
        }
        catch { Fail "appsettings.Production.json does not parse: $($_.Exception.Message)" }
    }
    if ($problems.Count -eq 0) { Write-Host '  package checks passed' }

    # 5. Summary.
    Step '5. Summary'
    $commit = (git rev-parse --short HEAD 2>$null)
    $dirty = (git status --porcelain 2>$null | Where-Object { $_ -notmatch '^\?\? \.local/' })
    Write-Host "  commit: $commit$(if ($dirty) { '  (WORKING TREE HAS UNCOMMITTED CHANGES)' })"
    Write-Host "  schema script: $schema"
    Write-Host "  publish folder: $publish"
    Write-Host ''
    Write-Host '  Reminders (docs\REMAINING_SLICES_RELEASE_PLAN.md section 3 and 4):'
    Write-Host '   - Back up the database and the media folder in the monsterasp panel first. Only the owner can.'
    Write-Host '   - Import .local\schema.sql in the panel (idempotent); before or after publishing, the forms switch on within 30 seconds.'
    Write-Host '   - Check Site settings: "Search service address" must be blank until the search site is live.'
    Write-Host '   - Cloudflare: Email Address Obfuscation off, Rocket Loader off, no automatic Web Analytics.'
    Write-Host '   - Deploy only with scripts\publish-prod.ps1, then run the smoke test (runbook section 3).'
    Write-Host '   - Site:LaunchApproved is false: the site stays closed to search engines until the launch commit (runbook section 5).'
}
finally {
    Pop-Location
}

if ($problems.Count -gt 0) {
    Write-Host ''
    Write-Host "RELEASE CHECK FAILED: $($problems.Count) problem(s)." -ForegroundColor Red
    $problems | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
Write-Host ''
Write-Host 'RELEASE CHECK PASSED. Nothing was uploaded.' -ForegroundColor Green
