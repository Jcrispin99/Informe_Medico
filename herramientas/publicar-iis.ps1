<#
Publica InfMen en IIS: compila, copia a C:\Aplicaciones\InfMen y reinicia la aplicación. No necesita administrador.

No aplica migraciones. Si falta alguna, dice cuál y no toca lo que está funcionando.

  .\herramientas\publicar-iis.ps1                compila y publica lo que está en disco, con o sin commit
  .\herramientas\publicar-iis.ps1 -SinCompilar   publica lo último que se compiló; para después de aplicar migraciones

La primera vez, después van la base y configurar-iis.ps1. Ver README.md.
#>
[CmdletBinding()]
param(
    [switch]$SinCompilar,
    [string]$Destino = 'C:\Aplicaciones\InfMen'
)
$ErrorActionPreference = 'Stop'

$carpetaWeb = '/informes-medicos/' # La misma que en configurar-iis.ps1.
$proyecto = Split-Path $PSScriptRoot
$trabajo = Join-Path $env:LOCALAPPDATA 'InfMen'
$fuente = Join-Path $trabajo 'Fuente'
$compilado = Join-Path $trabajo 'Publicacion'
$migraciones = Join-Path $trabajo 'migraciones.txt' # Solo existe si la compilación terminó bien.
$config = Join-Path $Destino 'appsettings.Production.json'
$yaInstalado = Test-Path (Join-Path $Destino 'web.config')

function Write-Paso($texto) { Write-Host "`n== $texto" -ForegroundColor Cyan }

# PowerShell 5.1 corta el script si un programa escribe un aviso por stderr. Aquí vale el código de salida.
function Invoke-Programa([scriptblock]$orden) {
    $ErrorActionPreference = 'Continue'
    & $orden
}

function New-Configuracion {
    New-Item -ItemType File $config | Out-Null
    # Se protege antes de escribir: quien lea Sesion:Clave puede entrar como cualquiera.
    $yo = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    Invoke-Programa { icacls $config /inheritance:r /grant:r '*S-1-5-32-544:F' '*S-1-5-18:F' "*${yo}:F" | Out-Null }
    if ($LASTEXITCODE) { Remove-Item $config; throw "No se pudo proteger $config." }
    $azar = New-Object byte[] 32
    $generador = [Security.Cryptography.RandomNumberGenerator]::Create()
    $generador.GetBytes($azar)
    $generador.Dispose()
    $datos = [ordered]@{
        ConnectionStrings = @{ InfMen = 'Server=localhost;Database=InfMen;Integrated Security=True;TrustServerCertificate=True' }
        Sesion            = @{ Clave = -join ($azar | ForEach-Object { $_.ToString('x2') }) }
    }
    [IO.File]::WriteAllText($config, ($datos | ConvertTo-Json))
}

# Compara lo compilado con lo que la base tiene anotado. Solo lee. Si la base no existe, faltan todas.
function Get-MigracionPendiente {
    $conexion = New-Object Data.SqlClient.SqlConnectionStringBuilder (Get-Content -Raw $config | ConvertFrom-Json).ConnectionStrings.InfMen
    $historial = "[$($conexion['Initial Catalog'])].[dbo].[__EFMigrationsHistory]"
    $conexion['Initial Catalog'] = 'master'
    $sql = New-Object Data.SqlClient.SqlConnection $conexion.ConnectionString
    $aplicadas = @()
    try {
        $sql.Open()
        $orden = $sql.CreateCommand()
        $orden.CommandText = "IF OBJECT_ID(N'$historial') IS NOT NULL EXEC(N'SELECT MigrationId FROM $historial')"
        $filas = $orden.ExecuteReader()
        while ($filas.Read()) { $aplicadas += $filas.GetString(0) }
    }
    finally { $sql.Dispose() }
    Get-Content $migraciones | Where-Object { $aplicadas -notcontains $_ }
}

# IIS suelta los archivos unos segundos después de ver app_offline.htm.
function Wait-Libre($archivo) {
    $limite = (Get-Date).AddSeconds(40)
    while ($true) {
        try { [IO.File]::Open($archivo, 'Open', 'ReadWrite', 'None').Dispose(); return }
        catch [IO.IOException] {
            if ((Get-Date) -gt $limite) { throw "$archivo sigue en uso." }
            Start-Sleep -Milliseconds 300
        }
    }
}

if ($SinCompilar) {
    if (-not (Test-Path $migraciones)) { throw 'No hay nada compilado. Ejecuta el script sin -SinCompilar.' }
}
else {
    Write-Paso 'Compilar la API y las pantallas'
    Remove-Item $migraciones, $compilado -Recurse -Force -ErrorAction SilentlyContinue
    # En una copia: compilar en el proyecto choca con el editor y con las pantallas en desarrollo, que usan esos archivos.
    Invoke-Programa { robocopy "$proyecto\src" "$fuente\src" /MIR /R:5 /W:1 /NP /NFL /NDL /NJH /NJS /XD node_modules bin obj dist }
    if ($LASTEXITCODE -ge 8) { throw "No se pudo copiar el código (robocopy $LASTEXITCODE). No se publicó nada." }
    Copy-Item "$proyecto\Directory.Build.props" $fuente
    # Un solo proceso y ninguno queda abierto al terminar: este servidor lo comparten varios sistemas.
    Invoke-Programa { dotnet publish "$fuente\src\InfMen.Api" -c Release -r win-x64 --self-contained false -o $compilado "-p:CarpetaWeb=$carpetaWeb" --nologo -v quiet -m:1 --disable-build-servers }
    if ($LASTEXITCODE) { throw 'No compiló. No se copió nada.' }
    Get-ChildItem "$fuente\src\InfMen.Api\Datos\Migraciones" -Filter *.cs |
        Where-Object Name -match '^\d{14}_\w+\.cs$' | ForEach-Object BaseName | Set-Content $migraciones
}

New-Item -ItemType Directory -Force $Destino | Out-Null
if (-not (Test-Path $config)) { New-Configuracion }

Write-Paso 'Revisar las migraciones'
$pendientes = @(Get-MigracionPendiente)
if ($pendientes) {
    Write-Host "Faltan en la base:`n  $($pendientes -join "`n  ")" -ForegroundColor Yellow
    Write-Host "Se aplican a mano, con un respaldo antes si ya hay datos:`n  cd $Destino`n  & `"$compilado\InfMen.Api.exe`" preparar-bd"
    if ($yaInstalado) { throw 'No se copió nada. Aplica las migraciones y repite con -SinCompilar.' }
}
else { Write-Host 'La base está al día.' }

Write-Paso "Copiar a $Destino"
$aviso = Join-Path $Destino 'app_offline.htm'
if ($yaInstalado) {
    # Mientras este archivo exista, IIS detiene InfMen y muestra esta página.
    [IO.File]::WriteAllText($aviso, '<!doctype html><html lang="es"><meta charset="utf-8"><title>InfMen</title><body style="font-family:sans-serif;padding:3rem"><h1>InfMen se está actualizando</h1><p>Vuelve a intentar en un minuto.</p></body></html>')
    Wait-Libre (Join-Path $Destino 'InfMen.Api.dll')
}
# No borra lo anterior: las pestañas abiertas todavía piden los archivos de la versión que cargaron.
Invoke-Programa { robocopy $compilado $Destino /E /R:5 /W:2 /NP /NFL /NDL /NJH /NJS /XF appsettings.Production.json appsettings.Development.json }
if ($LASTEXITCODE -ge 8) { throw "No se pudo copiar todo (robocopy $LASTEXITCODE). InfMen sigue detenido: repite con -SinCompilar." }
if (Test-Path $aviso) { Remove-Item $aviso }

Write-Paso 'Comprobar'
$url = "http://$([Net.Dns]::GetHostEntry($env:COMPUTERNAME).HostName.ToLowerInvariant())$carpetaWeb"
$codigo = curl.exe -s -o NUL -m 120 -w '%{http_code}' $url
switch ($codigo) {
    '200' { Write-Host "Listo: $url" -ForegroundColor Green }
    '404' { Write-Host 'Copiado. IIS todavía no tiene la aplicación: con la base lista, ejecuta configurar-iis.ps1 como administrador.' -ForegroundColor Yellow }
    default { throw "Se copió, pero $url respondió $codigo. Mira el Visor de eventos, registro Aplicación." }
}
$global:LASTEXITCODE = 0 # robocopy devuelve 1 cuando copió bien.
