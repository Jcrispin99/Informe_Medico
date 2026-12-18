# InfMen

Reporte mensual de salud ocupacional por empresa. El plan completo está en [PLAN.md](PLAN.md) y lo hecho, en [BITACORA.md](BITACORA.md).

## Estructura

| Carpeta | Qué tiene |
|---|---|
| `src/InfMen.Dominio` | Reglas y datos del negocio. No sabe de web ni de base de datos |
| `src/InfMen.Api` | API REST, sesión y SQL Server |
| `tests/InfMen.Pruebas` | Pruebas. Usan SQLite en memoria, no necesitan nada instalado |
| `herramientas` | Prueba completa contra un SQL Server temporal (necesita Docker) |

## Probar sin configurar nada

Con Docker abierto, esto levanta una base temporal con datos de ejemplo, te muestra la clave de entrada y borra todo al cerrar con Ctrl+C:

```bash
herramientas/probar-con-sqlserver.sh --abierta
```

Deja un usuario de cada rol, octubre de 2026 con una entrega devuelta y el mes pasado abierto, listo para llenar.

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

## Cada día

```bash
dotnet run --project src/InfMen.Api      # API y documentación en http://localhost:5080/scalar
dotnet test                              # pruebas
herramientas/probar-con-sqlserver.sh     # prueba completa con SQL Server
dotnet tool restore                      # una vez, para las pruebas de mutación
dotnet stryker -m '**/Usuarios/*.cs'     # mutación de una parte; los reportes tardan unos 15 minutos
```

Si cambias las entidades, genera la migración:

```bash
dotnet ef migrations add NOMBRE -p src/InfMen.Api -o Datos/Migraciones
```

## API

| Pedido | Qué hace | Quién |
|---|---|---|
| `POST /api/sesion` | Entrar. Devuelve un token que dura 8 horas | Todos |
| `GET /api/sesion` | Quién soy | Con sesión |
| `PUT /api/sesion/clave` | Cambiar mi clave | Con sesión |
| `GET /api/catalogo` | Secciones e indicadores | Con sesión |
| `GET /api/empresas` y `/{id}` | Empresas, órdenes y médicos. El médico ve solo las que tiene asignadas hoy | Con sesión |
| `GET /api/empresas/{id}/logo` | La imagen del logo | Con sesión |
| `POST /api/empresas`, `PUT /{id}`, `PUT /{id}/logo` | Crear, corregir, desactivar y poner logo | Administrador |
| `POST`, `PUT` y `DELETE` en `/api/empresas/{id}/medicos` | Asignar médicos por fechas | Administrador |
| `POST` y `PUT` en `/api/empresas/{id}/ordenes` | Órdenes de servicio y su titular | Administrador |
| `GET`, `POST` y `PUT` en `/api/usuarios`, `PUT /{id}/clave` | Usuarios y claves | Administrador |
| `GET /api/entregas?mes=2026-11` y `/{id}` | Mis entregas del mes. Sin `mes`, todo lo que me falta enviar | Médico, solo las suyas |
| `PUT /api/entregas/{id}/valores` | Guardar solo lo que cambió. Sin `cantidad`, el campo queda vacío | Médico, solo las suyas |
| `POST /api/entregas/{id}/sin-actividad` | Poner 0 en lo vacío de una sección, o en todo si no se indica | Médico, solo las suyas |
| `POST /api/entregas/{id}/enviar` | Enviar. Si algo no cuadra, pide una explicación por aviso | Médico, solo las suyas |
| `GET /api/reportes?mes=2026-11` | Tablero: cómo va cada empresa. Sin `mes`, el último que terminó | Supervisor y administrador |
| `GET /api/reportes/{id}` | El reporte sumado, con lo de cada médico, los calculados y los avisos | El médico, solo de sus empresas |
| `GET /api/reportes/{id}/historial` | Quién hizo qué, cuándo y por qué | Supervisor y administrador |
| `POST /api/reportes/abrir` | Abrir un mes. Se puede repetir: solo agrega lo que falta | Supervisor |
| `POST /api/reportes/{id}/entregas/{entregaId}/devolver` o `/retirar` | Pedir una corrección o sacar a un médico ausente | Supervisor |
| `PUT /api/reportes/{id}/titular` | Cambiar el titular solo en ese mes | Supervisor |
| `POST /api/reportes/{id}/cerrar` o `/reabrir` | Cerrar, o reabrir con un motivo | Supervisor |

Los errores llegan como JSON con un `title` que se puede mostrar tal cual: 400 si falta o está mal un dato, 401 sin sesión, 403 sin permiso, 404 si no existe (o no es una empresa tuya) y 409 si está repetido o alguien lo cambió a la vez.

El token va en la cabecera `Authorization: Bearer ...`. Toda ruta nueva pide sesión, salvo que se marque con `AllowAnonymous`.
