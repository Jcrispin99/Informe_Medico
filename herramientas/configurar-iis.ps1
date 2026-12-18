#Requires -RunAsAdministrator
<#
Deja InfMen en http://servidor/informes-medicos, dentro del sitio del puerto 80, al lado de Sanito.
Se ejecuta una vez, como administrador, después de publicar-iis.ps1 y de crear la base. Se puede repetir.

Crea el grupo InfMen_Pool y la aplicación, y le da permiso de leer su carpeta y de leer y escribir en la base.
No toca otras aplicaciones ni reinicia IIS.

  .\herramientas\configurar-iis.ps1
#>
[CmdletBinding()]
param(
    [string]$Destino = 'C:\Aplicaciones\InfMen',
    [string]$Sitio # Solo si hay más de un sitio en el puerto 80.
)
$ErrorActionPreference = 'Stop'

$aplicacion = '/informes-medicos' # La misma que en publicar-iis.ps1.
$grupo = 'InfMen_Pool'
$cuenta = "IIS APPPOOL\$grupo"
$config = Join-Path $Destino 'appsettings.Production.json'

function Write-Paso($texto) { Write-Host "`n== $texto" -ForegroundColor Cyan }

# La cuenta del grupo tarda unos segundos en existir después de crearlo.
function Invoke-ConReintentos([scriptblock]$orden) {
    for ($intento = 1; ; $intento++) {
        try { return & $orden }
        catch { if ($intento -ge 10) { throw }; Start-Sleep -Seconds 1 }
    }
}

function Invoke-Sql($texto) {
    $sql = New-Object Data.SqlClient.SqlConnection (Get-Content -Raw $config | ConvertFrom-Json).ConnectionStrings.InfMen
    try {
        $sql.Open()
        $orden = $sql.CreateCommand()
        $orden.CommandText = $texto
        $orden.ExecuteScalar()
    }
    finally { $sql.Dispose() }
}

function Grant-Lectura($ruta, $permiso) {
    $ErrorActionPreference = 'Continue'
    icacls $ruta /grant "${cuenta}:$permiso" 2>&1 | Out-Null
    if ($LASTEXITCODE) { throw "No se pudo dar permiso a $cuenta sobre $ruta." }
}

if (-not (Test-Path (Join-Path $Destino 'web.config')) -or -not (Test-Path $config)) { throw "No hay una publicación en $Destino. Ejecuta antes publicar-iis.ps1." }
try { $usuarios = Invoke-Sql 'SELECT COUNT(*) FROM Usuarios' }
catch { throw "La base no está lista: $($_.Exception.Message) Aplica antes las migraciones, como dice README.md." }
if (-not $usuarios) { throw 'La base no tiene administrador. Repite preparar-bd con sus datos, como dice README.md.' }

Write-Paso "IIS: $aplicacion en $grupo"
Add-Type -Path "$env:windir\System32\inetsrv\Microsoft.Web.Administration.dll"
$iis = New-Object Microsoft.Web.Administration.ServerManager
$sitios = @($iis.Sites | Where-Object {
        if ($Sitio) { $_.Name -eq $Sitio }
        else { @($_.Bindings | Where-Object { $_.Protocol -eq 'http' -and $_.EndPoint -and $_.EndPoint.Port -eq 80 }).Count }
    })
if ($sitios.Count -ne 1) { throw "Se esperaba un sitio y hay $($sitios.Count): $($sitios.Name -join ', '). Indica cuál con -Sitio." }

$pool = $iis.ApplicationPools[$grupo]
if (-not $pool) { $pool = $iis.ApplicationPools.Add($grupo) }
$pool.ManagedRuntimeVersion = ''
# Siempre encendido: cada hora InfMen revisa si falta abrir el mes que terminó.
$pool.StartMode = [Microsoft.Web.Administration.StartMode]::AlwaysRunning
$pool.ProcessModel.IdleTimeout = [TimeSpan]::Zero
$pool.Recycling.PeriodicRestart.Time = [TimeSpan]::Zero

$app = $sitios[0].Applications[$aplicacion]
if (-not $app) { $app = $sitios[0].Applications.Add($aplicacion, $Destino) }
$app.ApplicationPoolName = $grupo
$app.VirtualDirectories['/'].PhysicalPath = $Destino
$app.SetAttributeValue('preloadEnabled', $true)
$iis.CommitChanges()
Write-Host "Agregada al sitio $($sitios[0].Name)."

Write-Paso 'Permisos'
Invoke-ConReintentos { Grant-Lectura $Destino '(OI)(CI)RX' }
Invoke-ConReintentos { Grant-Lectura $config 'R' } # No hereda los de la carpeta.
Invoke-ConReintentos {
    Invoke-Sql @"
IF SUSER_ID(N'$cuenta') IS NULL CREATE LOGIN [$cuenta] FROM WINDOWS;
IF DATABASE_PRINCIPAL_ID(N'$cuenta') IS NULL CREATE USER [$cuenta] FOR LOGIN [$cuenta];
ALTER ROLE db_datareader ADD MEMBER [$cuenta];
ALTER ROLE db_datawriter ADD MEMBER [$cuenta];
"@
} | Out-Null
Write-Host "$cuenta lee $Destino, y lee y escribe en la base. No puede cambiar las tablas."

Write-Paso 'Comprobar'
Invoke-ConReintentos {
    $pool = (New-Object Microsoft.Web.Administration.ServerManager).ApplicationPools[$grupo]
    if ($pool.State -eq 'Started') { $pool.Recycle() } else { $pool.Start() }
} | Out-Null
$url = "http://$([Net.Dns]::GetHostEntry($env:COMPUTERNAME).HostName.ToLowerInvariant())$aplicacion"
$fallos = 0
foreach ($prueba in @(
        @('entrega las pantallas', 'GET', '/', '200'),
        @('los datos piden sesión', 'GET', '/api/catalogo', '401'),
        @('IIS deja pasar PUT', 'PUT', '/api/sesion/clave', '401'))) {
    $codigo = curl.exe -s -o NUL -m 120 -w '%{http_code}' -X $prueba[1] -H 'Content-Length: 0' "$url$($prueba[2])"
    if ($codigo -eq $prueba[3]) { Write-Host "  bien   $($prueba[0])" }
    else { Write-Host "  FALLA  $($prueba[0]): se esperaba $($prueba[3]) y salió $codigo" -ForegroundColor Red; $fallos++ }
}
if ($fallos) { throw 'La aplicación quedó creada, pero no responde bien. Mira el Visor de eventos, registro Aplicación.' }
Write-Host "`nListo: $url" -ForegroundColor Green
