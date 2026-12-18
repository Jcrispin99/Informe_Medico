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

## Probar a mano con Scalar

Scalar es el equivalente a Swagger. Está en http://localhost:5080/scalar y solo existe en desarrollo.

1. Abre **Sesión › Entrar con correo y clave**, pon tus datos y envía.
2. Copia el valor de `token`.
3. Pégalo en **Authentication › Bearer Token**. Dura 8 horas.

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
dotnet tool restore && dotnet stryker    # pruebas de mutación, un par de minutos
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

Los errores llegan como JSON con un `title` que se puede mostrar tal cual: 400 si falta o está mal un dato, 401 sin sesión, 403 sin permiso, 404 si no existe (o no es una empresa tuya) y 409 si está repetido o alguien lo cambió a la vez.

El token va en la cabecera `Authorization: Bearer ...`. Toda ruta nueva pide sesión, salvo que se marque con `AllowAnonymous`.
