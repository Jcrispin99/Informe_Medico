# Bitácora

Qué se hizo y por qué. Lo más nuevo, arriba.

## 2026-12-19 · Primero todas las empresas, y en cada una se eligen las órdenes

Lo pidió el dueño del proyecto: al entrar a ver reportes lo normal es ver todas las empresas, y dentro de una poder elegir si se ve con todas sus órdenes, con una o con varias. Aprobó antes el diseño.

| Qué | Por qué |
|---|---|
| El supervisor empieza en «Todas las empresas», con las cifras del mes juntas y las del mes anterior al lado | Es lo primero que quiere ver. «Por orden» sigue a un toque |
| Una empresa abre su propia pantalla, también si todavía no tiene reportes ese mes | Ahí dice qué le falta y lleva a su ficha |
| Las órdenes se eligen con botones: todas, una o varias. También tocando el anillo | Ninguna elegida es lo mismo que todas |
| La suma la hace el servidor, con las órdenes elegidas | Quién se cuenta al cierre del mes depende de qué órdenes se juntan. Esa regla ya vive ahí, y sumar en la pantalla la repetiría |
| Lo elegido va en la dirección: `#/empresa/ID/MES/60,61` | Se conserva al recargar, al cambiar de mes y al pasar el enlace. No agrega pasos al botón de volver |
| Las cifras viven en `Cifras.cs`, y «Todas las empresas» suma a cada una con sus reglas y después las junta | El mismo número sale igual en las dos pantallas |
| En «Exámenes por mes», la parte de las órdenes que no se eligieron queda hueca | Se ve cuánto pesa lo elegido sin perder el total |
| La tabla de indicadores va por secciones | Son 71 filas, y de una empresa se mira una parte cada vez |

**A tener en cuenta**

- Si una orden terminó a mitad de mes y otra siguió, sus trabajadores no se suman al total. Si se elige sola, sí se cuentan. Por eso la suma de las órdenes vistas una por una puede dar más que la empresa entera, y la pantalla lo avisa.
- `GET /api/reportes/empresa/{id}` cambió de forma: las cifras, los meses, los resultados y las crónicas vienen calculados. Una empresa sin reportes responde con la lista vacía, no con un 404.

**Cómo se comprobó**

- 205 pruebas de la API en SQLite y las mismas en PostgreSQL 16. 272 de las pantallas.
- `herramientas/probar-con-postgres.sh` completo: 35 comprobaciones, dos nuevas para elegir órdenes.
- Mutaciones en la API: sobreviven 3 de 116. Una era un orden que sobraba, y se quitó. Las otras dos están en líneas que no cambiaron.
- Mutaciones en las pantallas: la primera vuelta encontró huecos. Ninguna prueba notaba una barra con la altura equivocada ni un aviso vacío. Con 25 pruebas más, de 791 sobreviven unas 45, casi todas nombres de clase, que son apariencia.
- CRAP: ninguna función nueva pasa de 10. El dibujo del anillo se separó de su luz por eso, y se comparó con el anterior en 384 combinaciones: sale igual.
- En un navegador, a 390 y 1440 px, con datos inventados: elegir una, varias y todas, el anillo, las barras, una empresa sin órdenes y el paso a «Por orden». Nada se corta ni se desborda.

## 2026-12-19 · En el VPS, con PostgreSQL

Lo pidió el dueño del proyecto: tenerlo solo en su VPS, con el PostgreSQL que ya estaba ahí, y subirlo desde GitHub.

| Qué | Por qué |
|---|---|
| PostgreSQL en lugar de SQL Server, con una sola migración inicial | Ya está en el VPS. SQL Server habría pedido otro motor y más memoria de la que sobra |
| La base se crea en español | Si no, la Ñ y las tildes salen fuera de orden. No se puede cambiar después |
| Se compila en la computadora de quien publica, no en el servidor | El VPS tiene un solo procesador y lo comparten otros sitios |
| `preparar-vps.sh`, una vez, y `publicar-vps.sh`, con cada versión | Publicar respalda la base, la actualiza y vuelve a la versión anterior si la nueva no responde |
| InfMen corre con una cuenta propia, sin clave, y un tope de 600 MB | Si falla o crece, no afecta a los otros sitios |
| nginx limita los intentos de entrar a unos 10 por minuto por visita, y a 60 entre todas | Está en internet. La pantalla dice «Demasiados intentos» |
| La dirección principal lleva guion, y la de guion bajo lleva a ella | El guion bajo no es válido en un nombre de sitio y algunos navegadores lo rechazan |
| Salen los scripts de Windows y la tabla `Explicaciones` | Ya no se usan. Los scripts siguen en el historial de git |

**A tener en cuenta**

- La base del VPS empezó vacía, con un solo administrador. Los datos del servidor Windows no se pasaron.
- El respaldo se hace al publicar, en el mismo servidor. Falta uno diario y fuera de él.
- Cloudflare dice quién es cada visita. Quien llegue al servidor sin pasar por Cloudflare puede fingirlo; a esa persona la frena solo el tope de 60 entre todas.

**Cómo se comprobó**

- 194 pruebas de la API en SQLite y las mismas en PostgreSQL 16. Con un puerto equivocado fallan, así que de verdad lo usan. 231 de las pantallas.
- Mutaciones en lo que cambió de la API: ninguna de 97 sobrevive. En `api.ts` sobrevive una, de una línea anterior.
- `herramientas/probar-con-postgres.sh` completo: 33 comprobaciones, ahora con el orden alfabético en español.
- En el VPS: entrar con clave buena y mala, los 71 indicadores, que los `PUT` pasan, el corte por demasiados intentos y HTTPS en las dos direcciones. En un navegador, la entrada carga sin errores.
- También en el VPS: publicar dos veces, una versión rota a propósito, que dejó puesta la anterior, y un respaldo restaurado en una base aparte. Los otros 15 sitios responden igual que antes.
- La copia local pasó de SQL Server a PostgreSQL. Las 12 tablas se compararon fila por fila y son iguales.

## 2026-12-19 · Pie de página con derechos y autoría

Lo pidió el dueño del proyecto: «Todos los derechos reservados» y quién lo desarrolló.

| Qué | Por qué |
|---|---|
| El pie sale en la entrada y en todas las pantallas, desde un solo lugar, `Pie.tsx` | Para cambiarlo una sola vez |
| El año es el de la fecha en curso | No hay que tocarlo cada enero |
| El enlace a ikoodev.com se abre en otra pestaña | Un médico no pierde lo que está llenando |

**Cómo se comprobó**

- 230 pruebas de las pantallas. Las dos nuevas fallaron antes del cambio.
- Mutaciones en `Pie.tsx` y `App.tsx`: ninguna sobrevive en el pie. Quedan 5 de 81 en líneas de `App.tsx` que no cambiaron.
- En un navegador, a 390 y 1440 px: queda abajo en las pantallas cortas, al final en las largas, y no tapa nada.

## 2026-12-19 · Las órdenes van primero, y cada médico puede atender solo algunas

Lo pidió el dueño del proyecto al cargar su primera empresa: la ficha no dejaba crear una orden sin tener antes un médico. Quiere registrar las órdenes, después vincular a los médicos, y poder limitar a cada uno a ciertas órdenes.

| Qué | Por qué |
|---|---|
| Una orden se registra sin titular, y se elige después | Las órdenes se conocen antes que los médicos |
| Cada médico atiende todas las órdenes de la empresa, o solo las que se marquen | En una empresa con varias órdenes no siempre las atienden los mismos |
| Sin órdenes marcadas, las atiende todas, también las que se agreguen después | Es lo habitual, y los médicos que ya estaban asignados siguen igual |
| Una orden sin titular no abre su mes, y **Mes** la muestra como «Sin titular» | Nadie podría enviar los indicadores que llena el titular, y el reporte no se cerraría |
| El titular tiene que atender su orden hasta que termine | Si no, la orden se quedaría sin titular a medio mes |
| Un médico limitado a una orden no ve los reportes de las demás | Solo le toca lo suyo |
| En la ficha, las órdenes están antes que los médicos | Es el orden en que se cargan |

**A tener en cuenta**

- Cambiar las órdenes de un médico vale para los meses que se abran después. En los ya abiertos conserva su entrega; si no le toca, supervisión lo retira desde el reporte.
- A un médico limitado no le llegan solas las órdenes nuevas: hay que marcárselas.
- La migración `OrdenesPorMedico` agrega una tabla y permite órdenes sin titular. Para volver a la versión anterior, todas las órdenes tienen que tener titular.

**Cómo se comprobó**

- 193 pruebas de la API y 228 de las pantallas. Las de las reglas nuevas fallaron antes del cambio; las que pidieron las mutaciones se comprobaron con ellas.
- Mutaciones en lo que cambió. En la API sobrevivieron 2 de 71 y pidieron ampliar dos pruebas: un médico con dos órdenes de tres, y el motivo de una orden sin titular. En las pantallas sobrevivían 87 de 559, y la más seria era el caso pedido: ninguna prueba elegía al titular de una orden que ya existía sin él. Con cuatro pruebas más, en las partes reforzadas quedan 40 de 351: colores, clases de estilo, foco inicial, el anillo y el tipo de campo de las fechas.
- Actualización ensayada sobre una copia de una base en uso, dos veces seguidas: conserva lo que había.
- `herramientas/probar-con-sqlserver.sh` completo, ahora con una orden sin titular y un médico limitado a una sola. Sus 31 comprobaciones pasan.
- Recorrido en un navegador, del principio al final: dos órdenes sin médicos, un médico limitado a una, su titular, y noviembre abierto solo para esa. Los formularios y el tablero caben a 390, 1000, 1440 y 1920 px.
- No se probó en el servidor Windows.

## 2026-12-18 · Un reporte por orden de servicio

Lo pidió el dueño del proyecto: se evalúa por orden de servicio, no por empresa, y supervisión mira las dos cosas. Confirmó tres puntos: los médicos se asignan a la empresa, cada orden llena los 71 indicadores, y dos órdenes a la vez cubren a trabajadores distintos.

| Qué | Por qué |
|---|---|
| Cada orden vigente tiene su reporte del mes, con su titular y una entrega por médico de la empresa | Es lo que se evalúa |
| Una empresa puede tener varias órdenes a la vez | Antes se rechazaban si coincidían en fechas |
| La empresa es la suma de sus órdenes. Se calcula al mirarla y no se guarda ni se cierra | Así nunca contradice a los reportes |
| Los porcentajes de la empresa salen de las sumas | Promediar los de cada orden daría otro número |
| Lo que se cuenta al cierre del mes, como el total de trabajadores, no suma a una orden que terminó antes | Al renovarse, contaría dos veces a los mismos |
| **Mes** se ve «Por orden» o «Por empresa», y la suma tiene una columna por orden | Supervisión decide por orden y mira por empresa |
| El mes anterior es el de la misma orden. Si es nueva, el de la única que había terminado cuando empezó | Al renovar, el médico sigue viendo con qué comparar |
| La migración `ReportePorOrden` enlaza cada reporte que ya existe con su orden | No se pierde ni se vuelve a llenar nada |

**A tener en cuenta**

- Para renovar una orden hay que ponerle fecha de fin a la anterior. Si no, siguen las dos y la empresa cuenta dos veces a sus trabajadores.
- Si una orden se renueva a mitad de mes, ese mes hay dos reportes. Antes, el mes conservaba la orden anterior.
- Un médico de una empresa con dos órdenes llena dos veces los indicadores, una por orden.
- Con la base ya migrada, la versión anterior no puede abrir reportes nuevos. Para volver a ella hace falta el respaldo.

**Cómo se comprobó**

- 185 pruebas de la API y 214 de las pantallas. Las nuevas de la API fallaron antes del cambio. Las de las pantallas no se vieron fallar una por una: se comprobaron con mutaciones.
- Mutaciones en lo que cambió. En la API, dos sobrevivieron y las dos enseñaron algo: un orden que sobraba, y un caso real, la orden nueva que empieza el mismo día en que termina la anterior. En las pantallas sobrevivían 45 de 418 y pedían seis pruebas más. Con ellas, donde hay reglas quedan 9 de 236: colores, clases de estilo y textos vacíos.
- Actualización con datos: en un SQL Server temporal se llenó la versión anterior y se migró. Mismos reportes, entregas, sumas e historial, y cada reporte con su orden, también donde el número se había corregido.
- `herramientas/probar-con-sqlserver.sh` completo, ahora con una segunda orden, la suma de la empresa y seis pedidos a la vez.
- Recorrido en un navegador con datos inventados, a 390, 1000, 1440 y 1920 px. Una médica no puede abrir la suma de una empresa.
- No se probó en el servidor Windows.

## 2026-12-18 · Los números son libres

Lo pidió el dueño del proyecto: que un número cuadre o no con otro es cosa distinta de poder escribirlo y enviarlo. Se quitaron las nueve comparaciones, como «Hay más casos que trabajadores en la empresa».

| Qué | Por qué |
|---|---|
| No se compara nada, ni al médico ni a quien supervisa | Pedían una explicación en cada número y no dejaban enviar sin ella |
| Siguen los límites de cada campo: entero de 0 a 1 000 000, nada vacío, y el detalle en 2.7.1, 5.10 y 10.8 | No comparan un número con otro |
| El mes anterior sigue al lado de cada campo | Es una ayuda a la vista, no exige nada |
| La tabla `Explicaciones` se queda, sin uso | Quitarla pedía una migración a mano solo por eso. Estaba vacía |

**A tener en cuenta:** un porcentaje calculado puede pasar de 100 %, si hay más casos que trabajadores.

**Cómo se comprobó**

- 171 pruebas de la API y 194 de las pantallas. Son menos porque se fueron las de las reglas quitadas. Las dos nuevas fallaron antes del cambio.
- Con SQL Server real, una base temporal y Edge: con más obesidad que trabajadores, la versión anterior no deja enviar. La nueva usa la misma base sin migrar, conserva lo que el médico llevaba, lo envía, y el reporte se cierra con «Trabajadores con obesidad 600 %».

## 2026-12-18 · El mes se llena mientras corre

Lo pidió el dueño del proyecto: en diciembre, el médico tiene todo el mes para llenar diciembre. Antes solo veía noviembre.

| Qué | Por qué |
|---|---|
| El sistema abre el mes que terminó y también el actual | Con una orden desde el 1 de diciembre, el médico no veía nada hasta enero |
| El tablero llega hasta el mes actual. Sigue empezando en el que terminó | Es el que toca revisar y cerrar |
| Lo que el médico envía antes de fin de mes sigue en su lista | Desaparecía hasta el mes siguiente |
| El plazo no cambia: día 5 del mes siguiente, solo como aviso | No se pidió |

**A tener en cuenta**

- El reporte guarda su orden y su titular al abrirse, ahora desde el día 1. Si la orden cambia a mitad de mes, ese mes conserva la anterior. Para cambiar al titular de un mes ya abierto, supervisión lo hace en el reporte, con un motivo.
- Un médico puede enviar antes de que termine el mes. Si después hay algo que agregar, se le devuelve.
- Si la orden se carga tarde, el mes se abre en la siguiente revisión, en una hora como máximo. Un mes más antiguo se abre a mano desde **Mes**.

**Cómo se comprobó**

- 236 pruebas de la API y 198 de las pantallas. Las nuevas de cada regla fallaron antes del cambio.
- Dos pruebas de la sesión pasaban mirando la pantalla de error, porque respondían por otro mes. Ahora la fecha de esas pruebas es fija.
- Con SQL Server real, una base temporal y Edge: sin orden no hay nada que llenar; al cargarla, diciembre se abre al arrancar, el médico lo ve con plazo al 5 de enero y lo envía, y el administrador llega a diciembre con la flecha.

## 2026-12-18 · Asignar a un médico sin poner fechas

Lo pidió el dueño del proyecto, por ahora: para asignar basta elegir al médico.

| Qué | Por qué |
|---|---|
| «Atiende desde» es opcional, igual que «Hasta». Sin fechas, el médico atiende siempre | Obligaban a pensar en fechas para algo que todavía no las necesita |
| Se guarda sin fecha, no con una inventada | Una fecha falsa se vería en la pantalla y en los reportes |
| Si se ponen fechas, valen las mismas reglas de antes | El titular debe llegar al fin de su orden, y nadie se asigna dos veces en los mismos días |
| La orden sigue pidiendo su fecha de contratación | Decide desde qué mes hay reporte |
| `publicar-iis.ps1` compila en una copia del código | Compilar en el proyecto chocaba con el editor, que tenía abiertos esos archivos |

**A tener en cuenta:** un médico sin fechas entra en todos los meses que no estén cerrados, también los anteriores a su asignación, cuando se vuelven a abrir.

**Cómo se comprobó**

- 235 pruebas de la API y 197 de las pantallas. Las nuevas fallaron antes del cambio.
- Con SQL Server real y una base temporal de la versión anterior: la migración `AsignacionSinFechas` conserva las asignaciones que había, aparece el aviso del titular con fechas de un solo día y, al vaciarlas, la orden se guarda y el mes abre.

## 2026-12-18 · Publicar en IIS, dentro del sitio del puerto 80

Lo pidió el dueño del proyecto: una dirección sin puerto, `/informes-medicos`, como otro sistema del mismo servidor.

| Qué | Por qué |
|---|---|
| `publicar-iis.ps1` compila, copia y reinicia, sin administrador | Es lo que se repite con cada versión |
| `configurar-iis.ps1` crea el grupo y la aplicación, como administrador | Se hace una sola vez |
| Las migraciones se aplican a mano. Si falta una, el script dice cuál y no copia nada | Se decidió así. Una versión nueva sobre tablas viejas fallaría delante de los usuarios |
| Las pantallas buscan la API en la carpeta donde se publicaron | Antes la buscaban en la raíz del servidor, que es de otro sitio |
| La carpeta se dice al publicar; si no, es la raíz | La demostración y el desarrollo siguen igual |
| Los datos del primer administrador se piden y no se guardan | Antes quedaban en un archivo que había que acordarse de limpiar |

**Cómo se comprobó**

- 231 pruebas de la API y 189 de las pantallas. La nueva de las pantallas falló antes del cambio. La API no necesitó cambios: cuatro pruebas la ponen dentro de una carpeta.
- En el servidor Windows, con SQL Server real y una base temporal: publicar, detenerse por migraciones pendientes, aplicarlas, actualizar y recorrer desde crear una empresa hasta ver el reporte sumado. Edge dibuja la pantalla de entrada.
- El script de IIS se probó primero contra un IIS simulado y después en el real: las pantallas cargan, los datos piden sesión, `PUT` pasa y el sitio lee la base.

**Pendiente**

- HTTPS, copias de seguridad de la base y pasar a .NET 10.0.16; el servidor tiene 10.0.15.

## 2026-12-18 · El administrador llena por un médico

El dueño del proyecto lo confirmó. Cambia lo que decía la entrada de abajo: ya no hay nada que el administrador no pueda hacer.

| Qué | Por qué |
|---|---|
| Desde el mes o el reporte, «Llenar» abre la entrega de un médico que falta enviar | Es donde se ve que falta |
| Todo valor que pone el administrador se anota, también en el primer borrador | Lo del médico en su primer borrador no se anota; lo de otra persona debe verse siempre |
| Lo ya enviado se devuelve con un motivo antes de corregirlo | La misma regla para todos, y queda escrito por qué |
| El reporte dice «Enviada el…» y «En la entrega de Ana Ruiz se explica…» | Antes decía que lo hizo ella, y pudo ser el administrador. El historial dice quién fue |
| Supervisión no llena | No se pidió |

**Cómo se comprobó**

- 227 pruebas de la API y 188 de las pantallas. Las nuevas de cada regla fallaron antes del cambio.
- Mutaciones: en la API, las 13 se detectan. En las pantallas, 204 y quedan 6 sin efecto visible.
- En un navegador, con la API real: el administrador termina y envía la entrega de una médica, la devuelve, corrige un valor y el historial lo cuenta a su nombre. Supervisión no ve el botón.
- 4 vistas a 390, 1000, 1440 y 1920 px, sin fallas.

**Pendiente**

- El médico no ve el historial, así que no se entera de que otra persona llenó por él.

## 2026-12-18 · Administrador con todos los accesos, y supervisión crea médicos

Lo pidió el dueño del proyecto. Cambia dos cosas de las entradas de abajo: el administrador ya no solo mira los reportes, y supervisión ya no tiene que pedir las cuentas de los médicos.

| Qué | Por qué |
|---|---|
| El administrador puede todo lo que puede el supervisor: abrir el mes, devolver, retirar, cambiar el titular, cerrar y reabrir | Todos los accesos en una cuenta. El historial guarda que fue él |
| El administrador no llena en nombre de un médico | Cada entrega es de quien atendió. Queda por confirmar con el dueño |
| Tres permisos casi iguales son ahora uno, `Supervisar` | Tenían los mismos roles; uno solo no puede contradecirse |
| `POST /api/medicos` crea la cuenta de un médico y no acepta un rol | Así supervisión no puede crear un administrador, ni por error |
| El médico se crea en la ficha de la empresa y queda elegido para asignarlo | Es donde se nota que falta |
| Corregir cuentas, cambiar claves y quitar accesos sigue siendo del administrador | Se acordó que supervisión solo crea |
| El médico lee «Te la devolvieron», sin decir quién | Puede haber sido supervisión o administración |

**Cómo se comprobó**

- 224 pruebas de la API y 179 de las pantallas. Las primeras ocho fallaron antes del cambio.
- Al revisar, el formulario de asignar heredaba el «Guardado.» del de crear. Se probó, se vio fallar y se corrigió.
- Mutaciones: en la API, las 17 de permisos y cuentas se detectan. En las pantallas, 455: la primera medida dejó 77 sin detectar y mostró huecos, como el motivo cuando no se puede abrir el mes. Quedan 52, que son colores, textos de ayuda y el dibujo del anillo.
- En un navegador, con la API real: supervisión crea a una médica, la asigna y ella entra; las cuentas le responden 403. El administrador registra la orden, abre el mes, devuelve, cierra y reabre.
- 9 vistas a 390, 1000, 1440 y 1920 px, sin fallas.

## 2026-12-18 · Supervisión también carga empresas

El dueño del proyecto lo pidió. Cambia lo que decía la entrada de abajo: ya no es solo del administrador.

| Qué | Por qué |
|---|---|
| Supervisor y administrador crean y corrigen empresas, ponen el logo, asignan médicos y registran órdenes | Quien supervisa puede dejar lista una empresa y abrirle el mes sin esperar a nadie |
| Las cuentas de usuario siguen siendo solo del administrador | Quien crea cuentas podría crearse una de administrador |
| `GET /api/medicos` da solo el nombre de los médicos con acceso | Para asignar no hace falta ver correos ni las demás cuentas |
| Sin médicos creados, supervisión lee a quién pedirlos | El enlace para crearlos no le serviría |

**Cómo se comprobó**

- 220 pruebas de la API y 172 de las pantallas. Las nuevas del permiso fallaron antes del cambio.
- Mutaciones: en la API, las 12 del permiso y de la lista se detectan todas. En las tres pantallas que cambiaron, 188 y quedan 11 que son textos, tipos de campo o casos sin efecto visible. Medirlas mostró que la prueba de «tu sesión terminó» pasaba aunque no se volviera a la entrada; ya lo comprueba.
- En un navegador, con la API real y como supervisora: crear una empresa, asignar dos médicos, quitar uno, registrar la orden y subir el logo. Escribir la dirección de Usuarios no la abre, y la API responde 403.
- 10 vistas a 390, 1000, 1440 y 1920 px, sin fallas.

## 2026-12-18 · Pantallas de administración

Empresas, logo, médicos asignados, órdenes de servicio y usuarios (P7 y la mitad de P8). Con ellas ya no hace falta Scalar para cargar los datos. El proyecto quedó conectado a GitHub.

| Qué | Por qué |
|---|---|
| Solo entra el administrador | Es lo que dice el plan y lo que exige la API. Supervisión no ve el menú |
| La ficha tiene cuatro partes y abre en la primera que falta | Una empresa sin médico o sin orden no recibe su mes: el anillo lo muestra antes de que haga falta |
| Desactivar, quitar a un médico y quitar el acceso piden confirmar y dicen qué pasa después | Afectan a otras personas |
| El logo se sube al elegirlo | Un paso menos. Si no sirve, dice por qué |
| La clave inicial se ve al escribirla | Quien la crea tiene que dársela a otra persona |
| Las reglas no se repiten en la pantalla | Las decide la API y su mensaje se muestra tal cual. Así no pueden contradecirse |

**Cómo se comprobó**

- 162 pruebas de las pantallas, 36 de ellas nuevas. Las 28 primeras fallaron antes de escribir el código. Mutaciones de las reglas que cambiaron: 180, y quedan 6 sin detectar que no cambian lo que se ve.
- En un navegador, con la API real: crear un médico y una empresa, asignarlo, registrar la orden y el logo; supervisión abre el mes; el médico nuevo entra y ve su empresa. También renovar una orden, desactivar una empresa, cambiar una clave y quitar el acceso, que bloquea la entrada.
- 19 vistas a 390, 1000, 1440 y 1920 px, sin textos cortados, botones menores de 44 px ni bajo contraste.

**Pendiente**

- Una pantalla para el catálogo, cuando el médico lo valide. La API solo lo lee.
- Probar la instalación en el servidor Windows.

## 2026-12-18 · Pantallas en React, estilo Lámpara

El dueño del proyecto eligió el estilo E. Con él quedan hechas las pantallas P1 a P5: ingreso, mis empresas, llenado, tablero y reporte sumado.

| Qué | Por qué |
|---|---|
| React, TypeScript y Vite, sin más librerías en la página | Son cinco pantallas. Menos que actualizar y que vigilar |
| La API entrega las pantallas desde `wwwroot` | Un solo sitio en IIS, una sola carpeta que copiar y ningún permiso entre dominios |
| `dotnet publish` arma también las pantallas | No hay un segundo paso que olvidar. El servidor no necesita Node |
| El guardado manda un pedido a la vez, 1,5 s después de escribir o al salir del campo | Dos a la vez chocarían entre sí. Cada cambio de una entrega devuelta queda en el historial, así que no se guarda letra por letra |
| Un número mal escrito se queda a la vista y no se guarda | Quitar lo que no es dígito convertía «1.5» en 15 |
| La sesión se guarda solo en la pestaña | En una computadora compartida, cerrarla termina la sesión |
| Las letras se sirven desde el propio sitio | No depende de internet ni le avisa a nadie quién entra |
| Una demostración con datos inventados, sin SQL Server | Para ver las pantallas con un comando |
| La API dice qué indicadores revisar, cuántos exámenes hubo por mes y si falta la orden | El diseño lo muestra y la API no lo daba |

**Errores encontrados y corregidos**

- Los avisos y el historial hablaban en códigos, como «Revisa 1.3.2», que la pantalla no muestra. Ahora dicen el nombre del indicador.
- Recién instalado, el inicio decía «No queda nada por revisar». Ahora dice que todavía no hay empresas.
- En el anillo, las letras de los tramos a medio llenar casi no se leían: ahora cambian de color justo donde hay luz.

**Cómo se comprobó**

- 217 pruebas de la API y 126 de las pantallas. Cubren el 99 % de las líneas de las pantallas.
- Mutaciones de las reglas de las pantallas: 440 en la primera medida, 41 sin detectar. Tras agregar pruebas quedan 9 de 395, que no cambian lo que se ve. En la API, las 91 de los avisos, del gráfico y de la entrega de las pantallas se detectan todas.
- En un navegador, con datos inventados: un médico llena, explica y envía; el supervisor devuelve; el médico corrige; el supervisor cierra.
- 35 vistas a 390, 1000, 1440 y 1920 px, medidas sin textos cortados, botones menores de 44 px ni bajo contraste. No se hicieron capturas: el aspecto lo juzga quien lo mire.
- Publicación para Windows desde una copia limpia. La misma versión, en modo producción en una Mac, entrega las pantallas. No se ha probado en un Windows real.

**Pendiente**

- Que un médico recorra el llenado y diga si es más cómodo que su Excel.
- Tres componentes (`Campo`, `Hoja` y `Revision`) tienen entre 11 y 13 ramas, sobre la meta de 10. Están cubiertos por pruebas.

## 2026-12-18 · Etapa 1, cuatro estilos nuevos

Las propuestas A, B y C no gustaron: eran texto sobre bloques planos. Se rehicieron partiendo de una imagen fuerte por estilo.

| Qué se hizo | Por qué |
|---|---|
| Estilos D Paisaje, E Lámpara, F Mosaico y G Ejecutivo, en la página «Estilos nuevos» del lienzo | Elegir por aspecto antes de programar |
| Dos pantallas por estilo: inicio del supervisor y llenado del médico | Son las que más se usan y bastan para comparar |
| Las propuestas anteriores siguen en el lienzo | Se pueden comparar o mezclar |

**Cómo se comprobó:** 112 estados de las ocho pantallas, medidos en un navegador local a 1000, 1440 y 1920 px, sin textos cortados, encimados ni de bajo contraste. A 390 px funcionan, con un campo de detalle que corta el texto largo en tres estilos. No se hicieron capturas, así que nadie ha juzgado el aspecto todavía.

**Errores encontrados y corregidos**

- Las barras de exámenes salían casi todas del mismo alto porque la etiqueta del mes las aplastaba. Ahora el alto es proporcional al valor.
- El paisaje crecía en pantallas anchas y tapaba textos; ahora conserva su altura.

**Pendiente:** elegir estilo y, con él, empezar React.

## 2026-12-18 · Etapa 1, tres propuestas de diseño

| Qué | Por qué |
|---|---|
| Tres propuestas en el mismo [lienzo](https://claude.ai/artifact/CbHbjFUjDGUAEnv2ybz3rw): A, paso a paso; B, planilla; C, formulario | El dueño del proyecto pidió otro diseño. Cambian la forma de trabajar, no solo los colores |
| Cada una con dos pantallas: llenar el mes y revisar las empresas | Son las que más se usan y bastan para elegir |
| El primer diseño sigue en su propia pestaña | Sirve para comparar |

**Cómo se comprobó**

- Un programa armó las seis pantallas en 70 situaciones y revisó textos vacíos, botones sin acción, campos sin nombre, tablas y contraste. No se miraron en un navegador.

**Pendiente**

- Elegir la propuesta y dibujar el resto de las pantallas con ella.
- Si se elige la planilla: la API solo da el mes anterior y esa pantalla muestra cinco.

## 2026-12-18 · Etapa 1, pantallas, y servidor Windows

| Qué | Por qué |
|---|---|
| [Lienzo](https://claude.ai/artifact/CbHbjFUjDGUAEnv2ybz3rw) con seis pantallas: ingreso, mis empresas, llenado, tablero, revisión y ficha de empresa | Cambiar un dibujo cuesta menos que cambiar el programa. React empieza cuando se apruebe |
| Amarillo solo para lo que no cuadra o fue devuelto | Si todo tiene color, nada llama la atención |
| El Excel y la vista anual quedan en pausa | Lo pidió el dueño del proyecto |
| La guía de instalación es para Windows con IIS y sin Docker | Así será el servidor. Docker queda solo como ayuda opcional para probar |
| Las claves del servidor van en `appsettings.Production.json` | Lo leen igual el sitio y el comando `preparar-bd`. Git lo ignora |

**Errores encontrados y corregidos**

- La fecha de Perú se calculaba buscando «America/Lima» en el servidor. Donde esa base de zonas no existe, la API fallaba. Ahora usa UTC-5, porque Perú no tiene horario de verano.

**Cómo se comprobó**

- 205 pruebas, con y sin base de zonas horarias. Sin ella, la prueba de la fecha fallaba antes del cambio.
- La publicación para Windows genera `InfMen.Api.exe` y `web.config`. El mismo código, en modo producción y en una Mac, lee la configuración, pide sesión en todas las rutas y no muestra Scalar.
- Las pantallas se revisaron leyendo su código y ejecutando su lógica, no mirándolas en un navegador.

**Pendiente**

- Seguir la guía en el servidor Windows real.
- Dibujar usuarios e indicadores (P8).

## 2026-12-18 · Etapas 4 y 5, backend del reporte mensual

| Qué | Por qué |
|---|---|
| Un solo reporte por empresa y mes | Confirmado por el dueño del proyecto. La base tampoco deja crear dos |
| El estado «en revisión», los totales y los porcentajes se calculan al mirar | Guardados aparte, algún día dirían algo distinto de lo que llenaron los médicos |
| Un campo vacío no se guarda como fila | Así 0 y vacío no se pueden confundir |
| El reporte copia la orden y el titular del mes | Un cambio posterior en la empresa no altera reportes viejos |
| Abrir el mes se puede repetir y solo agrega lo que falta | Sirve igual si el servidor estuvo apagado, si entró un médico tarde o si dos lo abren a la vez |
| El sistema revisa cada hora si falta abrir el mes que terminó | Esperar al día 1 a una hora fija falla si ese día el servidor está apagado |
| Cada entrega tiene su propia `Version` | Dos médicos de la misma empresa guardan a la vez sin chocar; dos ventanas de la misma entrega, no |
| Los valores se anotan en el historial desde la primera devolución | Antes de enviar es un borrador: anotar cada tecla taparía lo importante |
| Al cambiar de titular, los datos de la empresa pasan al nuevo y debe revisarlos | Nadie responde por números que no miró, y no se vuelven a escribir |
| `GET /api/entregas` sin mes muestra todo lo que falta enviar | Si devuelven una entrega de hace dos meses, el médico se entera |

**Errores encontrados y corregidos**

- Un guardado con el mismo indicador dos veces se aceptaba y valía uno de los dos. Ahora se rechaza.
- La `Version` se subía a mano en diez sitios y ninguna prueba avisaba si faltaba uno. Ahora la sube el mismo método que anota la acción, y hay pruebas de choque para cada caso.

**Cómo se comprobó**

- 205 pruebas. Incluyen los criterios 1, 2, 4, 5, 7, 8, 9, 10 y 11 de la sección 12 del plan.
- 25 comprobaciones contra un SQL Server real, con seis personas abriendo, guardando y cerrando a la vez.
- Mutaciones del código de reportes: 543 en la primera medida, 93 sin detectar. Tras agregar pruebas se repitieron esas líneas y quedan 18, que no cambian el resultado.

**Pendiente**

- Vista anual y Excel (etapa 6). Hace falta el Excel que usan hoy.
- El médico debe validar el catálogo (preguntas Q8 a Q18 del plan).

## 2026-12-18 · Etapa 3, backend de empresas y usuarios

| Qué | Por qué |
|---|---|
| Todo cambio a órdenes y médicos pasa por `Empresa` | Las reglas cruzan varias partes; así se revisan en un solo lugar |
| `Version` en la empresa | Si dos personas guardan a la vez, la segunda se rechaza en vez de pisar a la primera |
| El RUC se valida con su dígito final | Detecta un número mal escrito, no solo uno incompleto |
| El tipo del logo se reconoce por su contenido, solo PNG o JPG | El nombre del archivo lo elige quien lo sube. SVG puede traer código |
| El logo va en tabla aparte | Para no cargar imágenes al listar empresas |
| El médico ve solo las empresas asignadas **hoy**, con fecha de Perú | Es el menor acceso que necesita. Lo ajeno responde 404, para no revelar que existe |
| El rol de un usuario no cambia | Las asignaciones dependen de que sea médico |
| Scalar en vez de Swagger | Hace lo mismo y ya lo usan los otros proyectos. Con la sesión integrada, ejemplos que funcionan y sin enviar nada a internet |

**Errores encontrados y corregidos**

- La base de ejemplo usaba el mismo RUC que el ejemplo de Scalar: el primer intento a mano habría dado «repetido».
- Scalar mostraba botones para publicar la API en su nube. Se ocultaron, y una prueba lo vigila.

**Pendiente**

- Si un administrador repone una clave, las sesiones ya abiertas siguen hasta 8 horas. Para cortar el acceso de inmediato hay que desactivar la cuenta.

## 2026-12-18 · Etapa 2, backend base

| Qué | Por qué |
|---|---|
| Tres proyectos: Dominio, Api y Pruebas | Las reglas se prueban sin web ni base de datos. Más capas no aportaban nada todavía |
| .NET 10, EF Core y SQL Server | Es lo que ya usan los otros proyectos. La línea 11 de los paquetes no sirve en .NET 10 |
| `Microsoft.Bcl.Cryptography` fijado en 10.0.16 | La librería de tokens arrastra la 10.0.2, con una vulnerabilidad grave (CVE-2026-128145) |
| Catálogo generado desde la sección 4 de PLAN.md | Copiar 71 filas a mano se presta a errores |
| La carga inicial solo agrega lo que falta | Se puede repetir sin pisar las correcciones del médico |
| `preparar-bd` es un comando aparte | Que la API cambie las tablas al arrancar es peligroso en producción |
| El token solo lleva quién es; el rol se lee de la base en cada pedido | Desactivar a alguien o cambiarle el rol vale de inmediato |
| Toda ruta pide sesión por defecto | Olvidar proteger una ruta nueva no la deja abierta |
| Mismo mensaje si falla el correo o la clave | No revela qué correos existen |

**Errores encontrados y corregidos**

- Sin clave de firma, la API mostraba un error técnico en vez de decir qué configurar. La validación leía una propiedad calculada que fallaba antes; ahora es un método.
- La primera medición de mutaciones no era fiable: las pruebas corren en paralelo y la cobertura se atribuía mal. Ahora cada mutante corre contra todas las pruebas.

**Pendiente**

- Límite de intentos al entrar (etapa 7).
- El médico debe validar el catálogo (preguntas Q8 a Q18 del plan).
