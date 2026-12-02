[CmdletBinding()]
param(
    [switch]$IncludeSeq,
    [switch]$SkipPull
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$composeFile = Join-Path $repoRoot 'ops/local/docker-compose.yml'
$envFile = Join-Path $repoRoot 'ops/local/.env'
$apiProject = Join-Path $repoRoot 'src/Backend/Api/LS.Api/LS.Api.csproj'

function New-LocalSecret {
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $bytes = New-Object byte[] 24
        $rng.GetBytes($bytes)
        return [BitConverter]::ToString($bytes).Replace("-", "")
    } finally {
        $rng.Dispose()
    }
}

function New-LocalBase64Secret {
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $bytes = New-Object byte[] 32
        $rng.GetBytes($bytes)
        return [Convert]::ToBase64String($bytes)
    } finally {
        $rng.Dispose()
    }
}

function Read-EnvironmentFile([string]$path) {
    $values = @{}
    foreach ($line in Get-Content -LiteralPath $path) {
        if ($line -match '^\s*([^#][^=]*)=(.*)$') {
            $values[$matches[1].Trim()] = $matches[2].Trim()
        }
    }

    return $values
}

if (-not (Test-Path -LiteralPath $envFile)) {
    $rabbitPassword = New-LocalSecret
    $redisPassword = New-LocalSecret

    @(
        'RABBITMQ_USER=lsdev'
        "RABBITMQ_PASSWORD=$rabbitPassword"
        "REDIS_PASSWORD=$redisPassword"
        'REDIS_HOST_PORT=6381'
        'POSTGRES_USER=lsdev'
        "POSTGRES_PASSWORD=$(New-LocalSecret)"
        'AZURITE_ACCOUNT_NAME=lsdevstorage'
        "AZURITE_ACCOUNT_KEY=$(New-LocalBase64Secret)"
        "SEQ_PASSWORD=$(New-LocalSecret)"
    ) | Set-Content -LiteralPath $envFile -Encoding ascii
}

# Give LlanSacco its own registered block of local ports (shared registry with StarterTemplate clones).
# It writes the *_HOST_PORT keys to ops/local/.env, or keeps the current ports when they are free.
& (Join-Path $PSScriptRoot 'allocate-local-ports.ps1')

$environment = Read-EnvironmentFile $envFile
if (-not $environment.ContainsKey('REDIS_HOST_PORT')) {
    Add-Content -LiteralPath $envFile -Value 'REDIS_HOST_PORT=6381'
    $environment = Read-EnvironmentFile $envFile
}

if (-not $environment.ContainsKey('AZURITE_ACCOUNT_NAME')) {
    Add-Content -LiteralPath $envFile -Value 'AZURITE_ACCOUNT_NAME=btdevstorage'
}
if (-not $environment.ContainsKey('POSTGRES_USER')) {
    Add-Content -LiteralPath $envFile -Value 'POSTGRES_USER=lsdev'
}
if (-not $environment.ContainsKey('POSTGRES_PASSWORD')) {
    Add-Content -LiteralPath $envFile -Value "POSTGRES_PASSWORD=$(New-LocalSecret)"
}
if (-not $environment.ContainsKey('AZURITE_ACCOUNT_KEY')) {
    Add-Content -LiteralPath $envFile -Value "AZURITE_ACCOUNT_KEY=$(New-LocalBase64Secret)"
}
if (-not $environment.ContainsKey('SEQ_PASSWORD')) {
    # Compose interpolates every service, so Seq's first-run admin password must exist even without the observability profile.
    Add-Content -LiteralPath $envFile -Value "SEQ_PASSWORD=$(New-LocalSecret)"
}
if (-not $environment.ContainsKey('GRAFANA_ADMIN_PASSWORD')) {
    # Grafana (observability profile) signs in as "admin" with this password.
    Add-Content -LiteralPath $envFile -Value "GRAFANA_ADMIN_PASSWORD=$(New-LocalSecret)"
}
$environment = Read-EnvironmentFile $envFile

# Host ports: .env values written by allocate-local-ports.ps1, else the Compose defaults.
$portDefaults = @{
    RABBITMQ_HOST_PORT = 5673; RABBITMQ_MANAGEMENT_HOST_PORT = 15673; MAILPIT_SMTP_HOST_PORT = 1026; MAILPIT_UI_HOST_PORT = 8036
    SEQ_HOST_PORT = 5343; AZURITE_BLOB_HOST_PORT = 10010; AZURITE_QUEUE_HOST_PORT = 10011; AZURITE_TABLE_HOST_PORT = 10012
    POSTGRES_HOST_PORT = 5436; PROMETHEUS_HOST_PORT = 9190; GRAFANA_HOST_PORT = 3010
}
foreach ($key in $portDefaults.Keys) {
    if ([string]::IsNullOrWhiteSpace($environment[$key])) { $environment[$key] = "$($portDefaults[$key])" }
}

$requiredKeys = @(
    'RABBITMQ_USER',
    'RABBITMQ_PASSWORD',
    'REDIS_PASSWORD',
    'REDIS_HOST_PORT',
    'AZURITE_ACCOUNT_NAME',
    'AZURITE_ACCOUNT_KEY',
    'POSTGRES_USER',
    'POSTGRES_PASSWORD',
    'SEQ_PASSWORD'
)
foreach ($key in $requiredKeys) {
    if ([string]::IsNullOrWhiteSpace($environment[$key])) {
        throw "Local platform setting '$key' is missing from $envFile."
    }
}

$volumeNames = @(
    'llansacco_rabbitmq-data',
    'llansacco_redis-data',
    'llansacco_seq-data',
    'llansacco_azurite-data',
    'llansacco_postgres-data'
)
foreach ($volumeName in $volumeNames) {
    & docker volume inspect $volumeName *> $null
    if ($LASTEXITCODE -ne 0) {
        & docker volume create $volumeName *> $null
        if ($LASTEXITCODE -ne 0) {
            throw "Could not create Docker volume '$volumeName'."
        }
    }
}

dotnet user-secrets set 'Messaging:Enabled' 'true' --project $apiProject
dotnet user-secrets set 'Messaging:Transport' 'RabbitMq' --project $apiProject
dotnet user-secrets set 'Messaging:RabbitMq:Host' 'localhost' --project $apiProject
dotnet user-secrets set 'Messaging:RabbitMq:Port' $environment.RABBITMQ_HOST_PORT --project $apiProject
dotnet user-secrets set 'Messaging:RabbitMq:VirtualHost' '/' --project $apiProject
dotnet user-secrets set 'Messaging:RabbitMq:Username' $environment.RABBITMQ_USER --project $apiProject
dotnet user-secrets set 'Messaging:RabbitMq:Password' $environment.RABBITMQ_PASSWORD --project $apiProject
dotnet user-secrets set 'CacheSettings:Provider' 'Redis' --project $apiProject
dotnet user-secrets set 'CacheSettings:Redis:ConnectionString' "localhost:$($environment.REDIS_HOST_PORT),password=$($environment.REDIS_PASSWORD),abortConnect=false" --project $apiProject
dotnet user-secrets set 'EmailSettings:Provider' 'LocalMailpit' --project $apiProject
dotnet user-secrets set 'EmailSettings:LocalMailpit:Host' 'localhost' --project $apiProject
dotnet user-secrets set 'EmailSettings:LocalMailpit:Port' $environment.MAILPIT_SMTP_HOST_PORT --project $apiProject
dotnet user-secrets remove 'EmailSettings:Host' --project $apiProject *> $null
dotnet user-secrets remove 'EmailSettings:Port' --project $apiProject *> $null
dotnet user-secrets remove 'EmailSettings:Username' --project $apiProject *> $null
dotnet user-secrets remove 'EmailSettings:Password' --project $apiProject *> $null
dotnet user-secrets remove 'EmailSettings:EnableSsl' --project $apiProject *> $null
dotnet user-secrets remove 'EmailSettings:UseAuthentication' --project $apiProject *> $null
dotnet user-secrets remove 'SmtpSettings:Password' --project $apiProject *> $null
dotnet user-secrets set 'ProfileImageStorage:Provider' 'Azurite' --project $apiProject
$storageConnection = "DefaultEndpointsProtocol=http;AccountName=$($environment.AZURITE_ACCOUNT_NAME);AccountKey=$($environment.AZURITE_ACCOUNT_KEY);BlobEndpoint=http://127.0.0.1:$($environment.AZURITE_BLOB_HOST_PORT)/$($environment.AZURITE_ACCOUNT_NAME);QueueEndpoint=http://127.0.0.1:$($environment.AZURITE_QUEUE_HOST_PORT)/$($environment.AZURITE_ACCOUNT_NAME);TableEndpoint=http://127.0.0.1:$($environment.AZURITE_TABLE_HOST_PORT)/$($environment.AZURITE_ACCOUNT_NAME);"
dotnet user-secrets set 'ProfileImageStorage:Azurite:ConnectionString' $storageConnection --project $apiProject
dotnet user-secrets set 'ProfileImageStorage:Azurite:ContainerName' 'profile-images' --project $apiProject

$profiles = @()
$pgConnection = "Host=localhost;Port=$($environment.POSTGRES_HOST_PORT);Database=llansacco;Username=$($environment.POSTGRES_USER);Password=$($environment.POSTGRES_PASSWORD)"
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' $pgConnection --project $apiProject
if ($IncludeSeq) {
    $profiles += @('--profile', 'observability')
}

$composeArguments = @('compose', '--env-file', $envFile, '-f', $composeFile)
$composeArguments += $profiles
if (-not $SkipPull) {
    & docker @composeArguments pull
    if ($LASTEXITCODE -ne 0) {
        throw "Docker Compose pull failed with exit code $LASTEXITCODE."
    }
}

& (Join-Path $PSScriptRoot 'check-local-endpoints.ps1') -ComposeFiles $composeFile

& docker @composeArguments up -d --wait
if ($LASTEXITCODE -ne 0) {
    throw "Docker Compose startup failed with exit code $LASTEXITCODE."
}

# Azure provisions the private profile-images container in Bicep (ops/azure/modules/storage.bicep).
# Mirror that locally so the API's storage readiness check passes before the first upload.
function New-AzuriteContainer([string]$account, [string]$key, [string]$container) {
    $date = [DateTime]::UtcNow.ToString('R')
    $canonicalHeaders = "x-ms-date:$date`nx-ms-version:2021-08-06"
    $canonicalResource = "/$account/$account/$container`nrestype:container"
    # Empty body: Content-Length is signed as an empty string for this service version.
    $stringToSign = "PUT`n`n`n`n`n`n`n`n`n`n`n`n$canonicalHeaders`n$canonicalResource"
    $hmac = [System.Security.Cryptography.HMACSHA256]::new([Convert]::FromBase64String($key))
    try {
        $signature = [Convert]::ToBase64String($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($stringToSign)))
    } finally {
        $hmac.Dispose()
    }

    $response = Invoke-WebRequest -Method Put -UseBasicParsing -SkipHttpErrorCheck `
        -Uri "http://127.0.0.1:$($environment.AZURITE_BLOB_HOST_PORT)/$account/${container}?restype=container" `
        -Headers @{ 'x-ms-date' = $date; 'x-ms-version' = '2021-08-06'; 'Authorization' = "SharedKey ${account}:$signature" } `
        -Body ([byte[]]@())
    # 201 = created, 409 = already exists.
    if ($response.StatusCode -notin 201, 409) {
        throw "Could not create Azurite container '$container' (HTTP $($response.StatusCode))."
    }
}

New-AzuriteContainer $environment.AZURITE_ACCOUNT_NAME $environment.AZURITE_ACCOUNT_KEY 'profile-images'

Write-Host ''
Write-Host 'Local platform is ready:'
Write-Host "  RabbitMQ:  amqp://localhost:$($environment.RABBITMQ_HOST_PORT)"
Write-Host "  Management: http://localhost:$($environment.RABBITMQ_MANAGEMENT_HOST_PORT)"
Write-Host "  Redis:      localhost:$($environment.REDIS_HOST_PORT)"
Write-Host "  Mailpit:    http://localhost:$($environment.MAILPIT_UI_HOST_PORT)"
if ($IncludeSeq) { Write-Host "  Seq:        http://localhost:$($environment.SEQ_HOST_PORT)" }
if ($IncludeSeq) { Write-Host "  Grafana:    http://localhost:$($environment.GRAFANA_HOST_PORT) (admin / GRAFANA_ADMIN_PASSWORD in ops/local/.env)" }
if ($IncludeSeq) { Write-Host "  Prometheus: http://localhost:$($environment.PROMETHEUS_HOST_PORT)" }
Write-Host "  Azurite:    http://localhost:$($environment.AZURITE_BLOB_HOST_PORT)"
Write-Host "  PostgreSQL: localhost:$($environment.POSTGRES_HOST_PORT) (database llansacco)"
