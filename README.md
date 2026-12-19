# InfMen

Reporte mensual de salud ocupacional por orden de servicio, con la suma de cada empresa. El plan completo está en [PLAN.md](PLAN.md) y lo hecho, en [BITACORA.md](BITACORA.md).

## Verlo funcionando

Con datos inventados, sin SQL Server ni Docker. Al cerrar con Ctrl+C se borra todo:

```bash
npm --prefix src/InfMen.Web ci            # una vez
npm --prefix src/InfMen.Web run build     # cada vez que cambien las pantallas
dotnet run --project herramientas/InfMen.Demo
```

Abre http://localhost:5080. La clave de todos es `clave-de-prueba-123`.

| Entra como | Correo | Qué puedes probar |
|---|---|---|
| Médica | `ana@infmen.test` | Completar un mes a medias y enviarlo |
| Supervisora | `carla@infmen.test` | Cargar empresas con su logo, médicos y órdenes de servicio, crear la cuenta de un médico, ver cómo va cada una, devolver una entrega y cerrar un reporte |
| Administrador | `admin@infmen.test` | Todo lo que hace la supervisora. Además, llenar por un médico, crear cualquier usuario, cambiar claves y quitar accesos |

## Estructura

| Carpeta | Qué tiene |
|---|---|
| `src/InfMen.Dominio` | Reglas y datos del negocio. No sabe de web ni de base de datos |
| `src/InfMen.Api` | API REST, sesión y SQL Server. También entrega las pantallas |
| `src/InfMen.Web` | Las pantallas, en React |
| `tests/InfMen.Pruebas` | Pruebas. Usan SQLite en memoria, no necesitan nada instalado |
| `herramientas` | La demostración con datos inventados, los scripts para publicar en IIS y, opcional, la prueba completa contra un SQL Server temporal |

Necesitas el SDK de .NET 10, Node 22.12 o más nuevo y un SQL Server. El sistema no usa Docker.

## Primera vez, con tu SQL Server

Estos datos se guardan fuera del proyecto, en los secretos de usuario de .NET. Cambia lo que está en mayúsculas.

```bash
dotnet user-secrets set "ConnectionStrings:InfMen" "Server=localhost,1433;Database=InfMen;User Id=sa;Password=TU_CLAVE_SQL;TrustServerCertificate=True" --project src/InfMen.Api
dotnet user-secrets set "Sesion:Clave" "$(openssl rand -hex 32)" --project src/InfMen.Api
dotnet user-secrets set "AdminInicial:Nombre" "TU NOMBRE" --project src/InfMen.Api
dotnet user-secrets set "AdminInicial:Correo" "TU_CORREO" --project src/InfMen.Api
dotnet user-secrets set "AdminInicial:Clave" "UNA_CLAVE_DE_12_O_MAS" --project src/InfMen.Api
```

Crea la base, carga los 71 indicadores y el primer administrador. Se puede repetir sin problema:

```bash
dotnet run --project src/InfMen.Api -- preparar-bd
```

## Probar a mano con Scalar

Scalar es el equivalente a Swagger. Está en http://localhost:5080/scalar y solo existe en desarrollo.

1. Abre **Sesión › Entrar con correo y clave**, pon tus datos y envía.
2. Copia el valor de `token`.
3. Pégalo en **Authentication › Bearer Token**. Dura 8 horas.

Para recorrer un mes completo, entra con cada persona:

| Quién | Qué hace | Dónde |
|---|---|---|
| Supervisor | Abre el mes | `POST /api/reportes/abrir` |
| Médico | Busca su entrega y copia el `id` | `GET /api/entregas` |
| Médico | Guarda valores, pone 0 en lo que no tuvo y envía | `PUT .../valores`, `POST .../sin-actividad`, `POST .../enviar` |
| Supervisor | Mira la suma; devuelve o cierra | `GET /api/reportes/{id}`, `POST .../devolver`, `POST .../cerrar` |

Los ejemplos ya vienen llenos. El RUC se valida con su dígito final, así que uno inventado no pasa; usa `20123456786`.

## Cada día

```bash
dotnet run --project src/InfMen.Api      # API y documentación en http://localhost:5080/scalar
npm --prefix src/InfMen.Web run dev      # pantallas en http://localhost:5190; usa la API de arriba, en otra terminal
dotnet test                              # pruebas de la API
npm --prefix src/InfMen.Web test         # pruebas de las pantallas
herramientas/probar-con-sqlserver.sh     # opcional, con Docker: prueba completa con SQL Server
dotnet tool restore                      # una vez, para las pruebas de mutación
dotnet stryker -m '**/Usuarios/*.cs'     # mutación de una parte; los reportes tardan unos 15 minutos
npm --prefix src/InfMen.Web run mutacion # mutación de las reglas de las pantallas
```

Si cambias las entidades, genera la migración:

```bash
dotnet ef migrations add NOMBRE -p src/InfMen.Api -o Datos/Migraciones
```

## Opcional: probar con datos de ejemplo

Es lo único del proyecto que usa Docker, y solo en la computadora de quien programa. Levanta una base temporal con datos de ejemplo, te muestra la clave de entrada y borra todo al cerrar con Ctrl+C:

```bash
herramientas/probar-con-sqlserver.sh --abierta
```

Deja un usuario de cada rol, octubre de 2026 con una entrega devuelta y el mes pasado abierto, listo para llenar.

## Instalar en el servidor Windows

InfMen queda en `http://SERVIDOR/informes-medicos`, dentro del sitio que IIS ya tiene en el puerto 80. SQL Server guarda los datos y no se usa Docker. Dos scripts publican y configuran IIS; **las migraciones se aplican a mano**. Así se instaló el 18 de diciembre de 2026.

Todo se ejecuta en el servidor, en PowerShell y desde la carpeta del proyecto.

**1. Preparar el servidor, una sola vez**

1. Ten a mano un SQL Server, el SDK de .NET 10 y Node.
2. Activa IIS sin «Publicación WebDAV»: bloquea los pedidos `PUT` y `DELETE`, que la API usa para guardar.
3. Después de IIS, instala el **Hosting Bundle** de [.NET 10](https://dotnet.microsoft.com/download/dotnet/10.0), 10.0.16 o superior. Reinicia IIS, así que corta un momento los otros sitios.

**2. Publicar**, sin administrador:

```powershell
.\herramientas\publicar-iis.ps1
```

Compila la API y las pantallas, y las copia a `C:\Aplicaciones\InfMen`. La primera vez crea ahí `appsettings.Production.json` con la conexión a la base `InfMen` de este servidor y una clave de sesión al azar. Publicar otra vez no lo pisa.

Quien lea `Sesion:Clave` puede entrar como cualquiera. Por eso ese archivo solo lo leen los administradores, quien publicó y el sitio.

**3. Crear la base**, a mano y con una cuenta que pueda crear bases en SQL Server. Pide los datos del primer administrador y no los guarda en ningún archivo. Pega el bloque entero:

```powershell
& {
  cd C:\Aplicaciones\InfMen
  $env:AdminInicial__Nombre = Read-Host 'Nombre del administrador'
  $env:AdminInicial__Correo = Read-Host 'Correo'
  $env:AdminInicial__Clave = Read-Host 'Clave, 12 caracteres o más'
  & "$env:LOCALAPPDATA\InfMen\Publicacion\InfMen.Api.exe" preparar-bd
  Remove-Item Env:AdminInicial__*
}
```

Termina con «Base de datos lista.». Si algo falla, se puede repetir.

**4. Configurar IIS**, una sola vez y **como administrador**:

```powershell
powershell -ExecutionPolicy Bypass -File .\herramientas\configurar-iis.ps1
```

Crea el grupo `InfMen_Pool` y la aplicación, y deja que el sitio lea y escriba datos, sin poder cambiar las tablas. No toca las otras aplicaciones ni reinicia IIS.

**5. Comprobar.** Abre `http://SERVIDOR/informes-medicos`, entra con el administrador y verás el tablero vacío. Scalar no aparece en el servidor, a propósito.

**6. Cargar los datos.** En este orden, porque cada paso usa el anterior:

1. Como administrador, en **Usuarios**, crea a quien supervisa.
2. Entra como supervisor, o sigue como administrador: puede hacer lo mismo. En **Empresas**, agrega cada empresa.
3. En su ficha, registra sus órdenes de servicio. Todavía no hace falta un titular.
4. Más abajo, crea y asigna a sus médicos. Cada uno atiende todas las órdenes, también las que agregues después, o solo las que marques.
5. Vuelve a cada orden y elige a su titular, entre quienes la atienden.
6. El sistema abre solo el mes que terminó y el actual. Revisa cada hora; para no esperar, en **Mes** pasa al mes que quieras y pulsa **Abrir**. Cada médico ya ve lo que le toca llenar.

Una empresa sin orden sale en **Mes** como «Sin orden», y una orden sin titular, como «Sin titular». Mientras tanto, sus médicos no ven nada. Cuando la orden tiene titular, su fecha de contratación decide desde qué mes hay reporte.

Cada orden vigente tiene su propio reporte, y cada médico llena uno por cada orden que atiende. Por eso, **para renovar una orden ponle fecha de fin y agrega la nueva**. Si la anterior queda sin fecha de fin, las dos siguen abiertas y la empresa cuenta dos veces a los mismos trabajadores.

**Para actualizar**, repite el paso 2. Mientras copia, quien entra lee «InfMen se está actualizando». Si a la base le falta una migración, el script dice cuál y no copia nada. Entonces respalda la base, aplica la migración y publica lo que ya se compiló:

```powershell
cd C:\Aplicaciones\InfMen
& "$env:LOCALAPPDATA\InfMen\Publicacion\InfMen.Api.exe" preparar-bd
cd C:\Dev\Informe_Medico
.\herramientas\publicar-iis.ps1 -SinCompilar
```

La migración `ReportePorOrden` enlaza cada reporte que ya existe con su orden, sin tocar lo que llenaron los médicos. Publica enseguida: con la base ya migrada, la versión anterior no puede abrir reportes nuevos. Para volver a ella hace falta el respaldo.

La migración `OrdenesPorMedico` agrega una tabla, vacía, y permite que una orden no tenga titular todavía. Los médicos que ya estaban asignados siguen atendiendo todas las órdenes, y cada orden conserva a su titular.

| Si ves | Haz esto |
|---|---|
| 404 en `/informes-medicos` | Falta el paso 4 |
| 500.30 | La API no arranca. El motivo está en el Visor de eventos, registro Aplicación |
| 500.19 o 500.31 | Falta el Hosting Bundle de .NET 10 |
| Página en blanco | Se compiló para otra carpeta. Publica con el script, no con `dotnet publish` a secas |
| Quedó «InfMen se está actualizando» | Repite `publicar-iis.ps1 -SinCompilar` |

**Sin HTTPS, las claves y los datos viajan a la vista por la red.** El puerto 80 no cifra. Se corrige con un certificado en ese sitio de IIS, que sirve para todas sus aplicaciones.

Para cambiar `/informes-medicos`, edita el nombre en los dos scripts y vuelve a publicar: queda escrito en las pantallas.

## API

| Pedido | Qué hace | Quién |
|---|---|---|
| `POST /api/sesion` | Entrar. Devuelve un token que dura 8 horas | Todos |
| `GET /api/sesion` | Quién soy | Con sesión |
| `PUT /api/sesion/clave` | Cambiar mi clave | Con sesión |
| `GET /api/catalogo` | Secciones e indicadores | Con sesión |
| `GET /api/empresas` y `/{id}` | Empresas, órdenes y médicos. El médico ve solo las que tiene asignadas hoy | Con sesión |
| `GET /api/empresas/{id}/logo` | La imagen del logo | Con sesión |
| `POST /api/empresas`, `PUT /{id}`, `PUT /{id}/logo` | Crear, corregir, desactivar y poner logo | Supervisor y administrador |
| `GET` y `POST /api/medicos` | Médicos con acceso, para asignarlos, y crear la cuenta de uno | Supervisor y administrador |
| `POST`, `PUT` y `DELETE` en `/api/empresas/{id}/medicos` | Asignar médicos por fechas y por órdenes. Sin `ordenes`, las atiende todas | Supervisor y administrador |
| `POST` y `PUT` en `/api/empresas/{id}/ordenes` | Órdenes de servicio y su titular, que puede quedar para después | Supervisor y administrador |
| `GET`, `POST` y `PUT` en `/api/usuarios`, `PUT /{id}/clave` | Usuarios y claves | Administrador |
| `GET /api/entregas?mes=2026-11` | Mis entregas del mes. Sin `mes`, todo lo que me falta enviar | Médico, solo las suyas |
| `GET /api/entregas/{id}` | Una entrega, con el mes anterior | Médico, solo las suyas. Administrador, todas |
| `PUT /api/entregas/{id}/valores` | Guardar solo lo que cambió. Sin `cantidad`, el campo queda vacío | Médico, solo las suyas. Administrador, todas |
| `POST /api/entregas/{id}/sin-actividad` | Poner 0 en lo vacío de una sección, o en todo si no se indica | Médico, solo las suyas. Administrador, todas |
| `POST /api/entregas/{id}/enviar` | Enviar. No puede quedar nada vacío | Médico, solo las suyas. Administrador, todas |
| `GET /api/reportes?mes=2026-11` | Tablero: cómo va cada orden. Sin `mes`, el último que terminó | Supervisor y administrador |
| `GET /api/reportes/examenes?hasta=2026-11` | Exámenes hechos en los seis meses hasta ese, en todas las empresas | Supervisor y administrador |
| `GET /api/reportes/{id}` | El reporte de una orden, con lo de cada médico y los calculados | El médico, solo de sus empresas |
| `GET /api/reportes/empresa/{id}?mes=2026-11` | La suma de las órdenes de una empresa, con lo de cada una | Supervisor y administrador |
| `GET /api/reportes/{id}/historial` | Quién hizo qué, cuándo y por qué | Supervisor y administrador |
| `POST /api/reportes/abrir` | Abrir un mes. Se puede repetir: solo agrega lo que falta | Supervisor y administrador |
| `POST /api/reportes/{id}/entregas/{entregaId}/devolver` o `/retirar` | Pedir una corrección o sacar a un médico ausente | Supervisor y administrador |
| `PUT /api/reportes/{id}/titular` | Cambiar el titular solo en ese mes | Supervisor y administrador |
| `POST /api/reportes/{id}/cerrar` o `/reabrir` | Cerrar, o reabrir con un motivo | Supervisor y administrador |

Los errores llegan como JSON con un `title` que se puede mostrar tal cual: 400 si falta o está mal un dato, 401 sin sesión, 403 sin permiso, 404 si no existe (o no es una empresa tuya) y 409 si está repetido o alguien lo cambió a la vez.

El token va en la cabecera `Authorization: Bearer ...`. Toda ruta nueva pide sesión, salvo que se marque con `AllowAnonymous`.
