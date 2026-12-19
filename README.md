# InfMen

Reporte mensual de salud ocupacional por orden de servicio, con la suma de cada empresa. El plan completo está en [PLAN.md](PLAN.md) y lo hecho, en [BITACORA.md](BITACORA.md).

## Verlo funcionando

Con datos inventados, sin PostgreSQL ni Docker. Al cerrar con Ctrl+C se borra todo:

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
| `src/InfMen.Api` | API REST, sesión y PostgreSQL. También entrega las pantallas |
| `src/InfMen.Web` | Las pantallas, en React |
| `tests/InfMen.Pruebas` | Pruebas. Usan SQLite en memoria, no necesitan nada instalado |
| `herramientas` | La demostración con datos inventados, los scripts para instalar y publicar en el VPS y, opcional, la prueba completa contra un PostgreSQL temporal |

Necesitas el SDK de .NET 10, Node 22.12 o más nuevo y un PostgreSQL 16. El sistema no usa Docker.

## Primera vez, con tu PostgreSQL

Crea la base en español, para que los nombres con Ñ y tildes salgan en su sitio. El idioma no se puede cambiar después:

```sql
create role infmen login password 'TU_CLAVE_DE_BASE';
create database infmen owner infmen encoding 'UTF8' locale_provider icu icu_locale 'es' template template0;
```

Estos datos se guardan fuera del proyecto, en los secretos de usuario de .NET. Cambia lo que está en mayúsculas.

```bash
dotnet user-secrets set "ConnectionStrings:InfMen" "Host=localhost;Database=infmen;Username=infmen;Password=TU_CLAVE_DE_BASE" --project src/InfMen.Api
dotnet user-secrets set "Sesion:Clave" "$(openssl rand -hex 32)" --project src/InfMen.Api
dotnet user-secrets set "AdminInicial:Nombre" "TU NOMBRE" --project src/InfMen.Api
dotnet user-secrets set "AdminInicial:Correo" "TU_CORREO" --project src/InfMen.Api
dotnet user-secrets set "AdminInicial:Clave" "UNA_CLAVE_DE_12_O_MAS" --project src/InfMen.Api
```

Crea las tablas, carga los 71 indicadores y el primer administrador. Se puede repetir sin problema:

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
herramientas/probar-con-postgres.sh      # opcional, con Docker: prueba completa con PostgreSQL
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
herramientas/probar-con-postgres.sh --abierta
```

Deja un usuario de cada rol, octubre de 2026 con una entrega devuelta y el mes pasado abierto, listo para llenar.

## Instalar en un VPS

Para un servidor Linux con [CloudPanel](https://www.cloudpanel.io) y PostgreSQL 16, con el dominio detrás de Cloudflare. No usa Docker, y el servidor no necesita .NET ni Node: se compila en tu computadora, desde lo que está en GitHub.

Todo se ejecuta en tu computadora, desde la carpeta del proyecto, y entra al servidor por SSH.

**1. Preparar el servidor, una sola vez**

```bash
herramientas/preparar-vps.sh root@SERVIDOR DOMINIO CORREO_DEL_ADMINISTRADOR [OTRO_DOMINIO]
```

| Qué crea | Dónde |
|---|---|
| La cuenta `infmen`, sin clave ni entrada, y la base `infmen`, a la que solo entra esa cuenta | PostgreSQL del servidor |
| La configuración, con una clave de sesión al azar. Solo la lee `root` | `/etc/infmen` |
| El servicio `infmen`, con un tope de 600 MB de memoria | systemd |
| El sitio | CloudPanel |
| El límite de intentos para entrar, unos 10 por minuto por visita, y `OTRO_DOMINIO`, que lleva a `DOMINIO` | `/etc/nginx/sites-enabled/infmen.conf` |

Se puede repetir: no cambia la base, las claves ni el sitio que ya existan. No toca los otros sitios.

Quien lea `Sesion__Clave` puede entrar como cualquiera. No copies `/etc/infmen` a otro lado.

**2. Publicar**, la primera vez y con cada versión. Sube lo que está en GitHub, en la rama `main`:

```bash
herramientas/publicar-vps.sh root@SERVIDOR
```

Respalda la base en `/opt/infmen/respaldos`, la actualiza y pone la versión nueva; el sitio se corta unos segundos. Si la nueva no responde, vuelve a la anterior. Guarda las tres últimas versiones y los diez últimos respaldos.

**3. Entrar.** La primera clave del administrador está en el servidor:

```bash
ssh root@SERVIDOR cat /etc/infmen/admin-inicial.env
```

Cámbiala apenas entres y borra ese archivo. Scalar no aparece en el servidor, a propósito.

**4. Cargar los datos.** En este orden, porque cada paso usa el anterior:

1. Como administrador, en **Usuarios**, crea a quien supervisa.
2. Entra como supervisor, o sigue como administrador: puede hacer lo mismo. En **Empresas**, agrega cada empresa.
3. En su ficha, registra sus órdenes de servicio. Todavía no hace falta un titular.
4. Más abajo, crea y asigna a sus médicos. Cada uno atiende todas las órdenes, también las que agregues después, o solo las que marques.
5. Vuelve a cada orden y elige a su titular, entre quienes la atienden.
6. El sistema abre solo el mes que terminó y el actual. Revisa cada hora; para no esperar, en **Mes** pasa al mes que quieras y pulsa **Abrir**. Cada médico ya ve lo que le toca llenar.

Una empresa sin orden sale en **Mes** como «Sin orden», y una orden sin titular, como «Sin titular». Mientras tanto, sus médicos no ven nada. Cuando la orden tiene titular, su fecha de contratación decide desde qué mes hay reporte.

Cada orden vigente tiene su propio reporte, y cada médico llena uno por cada orden que atiende. Por eso, **para renovar una orden ponle fecha de fin y agrega la nueva**. Si la anterior queda sin fecha de fin, las dos siguen abiertas y la empresa cuenta dos veces a los mismos trabajadores.

| Si ves | Haz esto |
|---|---|
| 502 | InfMen está apagado. `systemctl status infmen` dice si arrancó y `journalctl -u infmen -n 50`, por qué no |
| 525 | Cloudflare no encuentra el sitio en el servidor. Repite el paso 1 |
| «Demasiados intentos» | Son más de diez en un minuto desde la misma conexión. Espera un minuto |

Para volver a un respaldo, que reemplaza lo que hay ahora:

```bash
systemctl stop infmen
runuser -u postgres -- pg_restore --clean --if-exists -d infmen < /opt/infmen/respaldos/ARCHIVO.dump
systemctl start infmen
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
| `GET /api/reportes?mes=2026-11` | Tablero: cómo va cada orden y cuántos exámenes lleva, y las cifras del mes y del anterior en todas las empresas. Sin `mes`, el último que terminó | Supervisor y administrador |
| `GET /api/reportes/examenes?hasta=2026-11` | Exámenes hechos en los seis meses hasta ese, en todas las empresas | Supervisor y administrador |
| `GET /api/reportes/{id}` | El reporte de una orden, con lo de cada médico y los calculados | El médico, solo de sus empresas |
| `GET /api/reportes/empresa/{id}?mes=2026-11&ordenes=5&ordenes=7` | Una empresa en un mes: la suma de esas órdenes, por su id. Sin `ordenes`, la de todas | Supervisor y administrador |
| `GET /api/reportes/{id}/historial` | Quién hizo qué, cuándo y por qué | Supervisor y administrador |
| `POST /api/reportes/abrir` | Abrir un mes. Se puede repetir: solo agrega lo que falta | Supervisor y administrador |
| `POST /api/reportes/{id}/entregas/{entregaId}/devolver` o `/retirar` | Pedir una corrección o sacar a un médico ausente | Supervisor y administrador |
| `PUT /api/reportes/{id}/titular` | Cambiar el titular solo en ese mes | Supervisor y administrador |
| `POST /api/reportes/{id}/cerrar` o `/reabrir` | Cerrar, o reabrir con un motivo | Supervisor y administrador |

Los errores llegan como JSON con un `title` que se puede mostrar tal cual: 400 si falta o está mal un dato, 401 sin sesión, 403 sin permiso, 404 si no existe (o no es una empresa tuya) y 409 si está repetido o alguien lo cambió a la vez.

El token va en la cabecera `Authorization: Bearer ...`. Toda ruta nueva pide sesión, salvo que se marque con `AllowAnonymous`.
