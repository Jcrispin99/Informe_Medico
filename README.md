# InfMen

Reporte mensual de salud ocupacional por empresa. El plan completo está en [PLAN.md](PLAN.md) y lo hecho, en [BITACORA.md](BITACORA.md).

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
| Médica | `ana@infmen.test` | Llenar un mes a medias, explicar un número que no cuadra y enviarlo |
| Supervisora | `carla@infmen.test` | Cargar empresas con su logo, médicos y órdenes de servicio, crear la cuenta de un médico, ver cómo va cada una, devolver una entrega y cerrar un reporte |
| Administrador | `admin@infmen.test` | Todo lo que hace la supervisora. Además, llenar por un médico, crear cualquier usuario, cambiar claves y quitar accesos |

## Estructura

| Carpeta | Qué tiene |
|---|---|
| `src/InfMen.Dominio` | Reglas y datos del negocio. No sabe de web ni de base de datos |
| `src/InfMen.Api` | API REST, sesión y SQL Server. También entrega las pantallas |
| `src/InfMen.Web` | Las pantallas, en React |
| `tests/InfMen.Pruebas` | Pruebas. Usan SQLite en memoria, no necesitan nada instalado |
| `herramientas` | La demostración con datos inventados y, opcional, la prueba completa contra un SQL Server temporal |

Necesitas el SDK de .NET 10, Node 22.12 o más nuevo y un SQL Server. El servidor no necesita Node. El sistema no usa Docker.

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

No usa Docker: IIS recibe los pedidos y SQL Server guarda los datos. Sirve Windows Server 2016 o más nuevo, de 64 bits. Estos pasos todavía no se han probado en un Windows real.

**1. Preparar el servidor, una sola vez**

1. Ten a mano un SQL Server, en el mismo servidor o en otro.
2. Activa IIS sin «Publicación WebDAV»: bloquea los pedidos `PUT` y `DELETE`, que la API usa para guardar.
3. Después de IIS, instala el **Hosting Bundle** de [.NET 10](https://dotnet.microsoft.com/download/dotnet/10.0), 10.0.16 o superior, y reinicia.
4. En IIS crea el sitio `InfMen` sobre la carpeta `C:\InfMen`, con un certificado HTTPS. Sin HTTPS, las claves viajan a la vista.

**2. Publicar, desde tu computadora**

```bash
dotnet publish src/InfMen.Api -c Release -r win-x64 --self-contained false -o publish
```

Arma también las pantallas, así que tu computadora necesita Node e internet. Copia lo que quedó en `publish` a `C:\InfMen`.

**3. Configurar.** Crea `C:\InfMen\appsettings.Production.json`. Publicar otra vez no lo pisa y git lo ignora.

```json
{
  "ConnectionStrings": {
    "InfMen": "Server=localhost;Database=InfMen;Integrated Security=True;TrustServerCertificate=True"
  },
  "Sesion": { "Clave": "PEGA_AQUÍ_EL_RESULTADO_DE: openssl rand -hex 32" },
  "AdminInicial": { "Nombre": "TU NOMBRE", "Correo": "TU_CORREO", "Clave": "UNA_CLAVE_DE_12_O_MAS" }
}
```

- `Integrated Security` entra a SQL Server con la cuenta de Windows, sin escribir una clave. Si SQL Server está en otra máquina sin dominio, usa `User Id` y `Password`.
- Si tu SQL Server tiene nombre de instancia, va con doble barra: `localhost\\SQLEXPRESS`.
- Quien lea `Sesion:Clave` puede entrar como cualquiera. Deja leer el archivo solo a los administradores y a `IIS AppPool\InfMen`.

**4. Crear la base.** En PowerShell, con una cuenta que pueda crear bases en SQL Server. Hay que estar dentro de la carpeta para que lea la configuración:

```powershell
cd C:\InfMen
.\InfMen.Api.exe preparar-bd
```

Luego borra `AdminInicial` del archivo y deja que el sitio lea y escriba datos, sin poder cambiar las tablas:

```sql
CREATE LOGIN [IIS APPPOOL\InfMen] FROM WINDOWS;
USE InfMen;
CREATE USER [IIS APPPOOL\InfMen] FOR LOGIN [IIS APPPOOL\InfMen];
ALTER ROLE db_datareader ADD MEMBER [IIS APPPOOL\InfMen];
ALTER ROLE db_datawriter ADD MEMBER [IIS APPPOOL\InfMen];
```

**5. Comprobar.** Abre `https://TU_SITIO/`, entra con el administrador que configuraste y verás el tablero vacío. Scalar no aparece en el servidor, a propósito.

**6. Cargar los datos.** En este orden, porque cada paso usa el anterior:

1. Como administrador, en **Usuarios**, crea a quien supervisa.
2. Entra como supervisor, o sigue como administrador: puede hacer lo mismo. En **Empresas**, agrega cada empresa. En su ficha crea y asigna a sus médicos, y luego registra su orden de servicio, con uno de ellos como titular.
3. En **Mes**, abre el mes. Cada médico ya ve lo que le toca llenar.

**Para actualizar:** detén el sitio y su grupo de aplicaciones en IIS, copia la nueva publicación, repite `preparar-bd` y vuelve a iniciarlos.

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
| `POST`, `PUT` y `DELETE` en `/api/empresas/{id}/medicos` | Asignar médicos por fechas | Supervisor y administrador |
| `POST` y `PUT` en `/api/empresas/{id}/ordenes` | Órdenes de servicio y su titular | Supervisor y administrador |
| `GET`, `POST` y `PUT` en `/api/usuarios`, `PUT /{id}/clave` | Usuarios y claves | Administrador |
| `GET /api/entregas?mes=2026-11` | Mis entregas del mes. Sin `mes`, todo lo que me falta enviar | Médico, solo las suyas |
| `GET /api/entregas/{id}` | Una entrega, con el mes anterior y los avisos | Médico, solo las suyas. Administrador, todas |
| `PUT /api/entregas/{id}/valores` | Guardar solo lo que cambió. Sin `cantidad`, el campo queda vacío | Médico, solo las suyas. Administrador, todas |
| `POST /api/entregas/{id}/sin-actividad` | Poner 0 en lo vacío de una sección, o en todo si no se indica | Médico, solo las suyas. Administrador, todas |
| `POST /api/entregas/{id}/enviar` | Enviar. Si algo no cuadra, pide una explicación por aviso | Médico, solo las suyas. Administrador, todas |
| `GET /api/reportes?mes=2026-11` | Tablero: cómo va cada empresa. Sin `mes`, el último que terminó | Supervisor y administrador |
| `GET /api/reportes/examenes?hasta=2026-11` | Exámenes hechos en los seis meses hasta ese, en todas las empresas | Supervisor y administrador |
| `GET /api/reportes/{id}` | El reporte sumado, con lo de cada médico, los calculados y los avisos | El médico, solo de sus empresas |
| `GET /api/reportes/{id}/historial` | Quién hizo qué, cuándo y por qué | Supervisor y administrador |
| `POST /api/reportes/abrir` | Abrir un mes. Se puede repetir: solo agrega lo que falta | Supervisor y administrador |
| `POST /api/reportes/{id}/entregas/{entregaId}/devolver` o `/retirar` | Pedir una corrección o sacar a un médico ausente | Supervisor y administrador |
| `PUT /api/reportes/{id}/titular` | Cambiar el titular solo en ese mes | Supervisor y administrador |
| `POST /api/reportes/{id}/cerrar` o `/reabrir` | Cerrar, o reabrir con un motivo | Supervisor y administrador |

Los errores llegan como JSON con un `title` que se puede mostrar tal cual: 400 si falta o está mal un dato, 401 sin sesión, 403 sin permiso, 404 si no existe (o no es una empresa tuya) y 409 si está repetido o alguien lo cambió a la vez.

El token va en la cabecera `Authorization: Bearer ...`. Toda ruta nueva pide sesión, salvo que se marque con `AllowAnonymous`.
