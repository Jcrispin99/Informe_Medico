# InfMen: reporte mensual de salud ocupacional

**Versión:** 2 · **Fecha:** 2026-12-18 · **Estado:** backend de las etapas 2 a 5 listo, pantallas por aprobar, Excel en pausa

Cada punto lleva una de estas marcas:

- **[C] Confirmado** por el dueño del proyecto.
- **[S] Supuesto:** se trabaja así mientras nadie diga lo contrario.
- **[?] Pendiente:** hay que responderlo. Todos están reunidos en la sección 11.

---

## 1. Qué se construye

Un sistema donde los médicos ocupacionales registran, una vez al mes y por orden de servicio, las cantidades de 71 indicadores. El sistema las junta en un reporte por orden, el supervisor lo revisa y lo cierra, y queda disponible por mes. La empresa se ve como la suma de sus órdenes. La vista por año y el Excel vienen después.

**Entra en la primera versión**

- Varias empresas, con sus órdenes de servicio y médicos asignados.
- Llenado mensual por médico, consolidado por orden de servicio y suma por empresa.
- Revisión, devolución, cierre y reapertura.

**En pausa**

- Exportación a Excel. [C]
- Vista anual, que iba junto con el Excel. [S]

**No entra**

- Registro diario de atenciones. [C]
- Historias clínicas, nombres, DNI o resultados de trabajadores. [C]
- Envío automático de correos o avisos.

---

## 2. Decisiones

| # | Tema | Decisión | Marca |
|---|---|---|---|
| D1 | Reporte | Uno por **orden de servicio** y mes. No puede haber dos de la misma orden en el mismo mes. Reemplaza a «uno por empresa». | [C] |
| D2 | Valores | Números enteros, de 0 en adelante. | [C] numéricos, [S] enteros |
| D3 | Varios médicos | Cada médico llena **su propia entrega** y el sistema las suma. Reemplaza a la versión anterior, donde todos editaban el mismo reporte. | [S] |
| D4 | Datos de toda la orden | Los llena solo el **médico titular** de esa orden, para no contarlos dos veces. | [S] |
| D5 | Cierre | Lo hace el supervisor o superintendente, o el administrador. | [C] |
| D6 | Reapertura | El supervisor o el administrador, escribiendo el motivo. | [S] |
| D7 | Orden de servicio | Va aparte de la empresa, porque se renueva. Puede haber varias a la vez, cada una con trabajadores distintos y con los 71 indicadores. Se puede registrar antes de tener médicos y elegir a su titular después. | [C] |
| D8 | Tecnología | React y API REST. | [C] |
| D9 | Servidor y base de datos | ASP.NET Core en .NET 10, EF Core y PostgreSQL 16, que ya está en el VPS. Reemplaza a SQL Server. | [C] |
| D10 | Dónde se instala | Solo en un VPS Linux con CloudPanel, sin Docker. Con nginx y Cloudflare delante de la API. Reemplaza al servidor Windows con IIS. | [C] |
| D11 | Excel | En pausa hasta que el dueño del proyecto lo retome. | [C] |
| D12 | Administrador | Puede todo lo que puede el supervisor, y además maneja las cuentas y llena por un médico. Cada valor que pone queda en el historial a su nombre. | [C] |
| D13 | Médicos | Se asignan a la **empresa**. Cada uno atiende todas sus órdenes, también las que se agreguen después, o solo las que se marquen. Tiene una entrega en cada orden vigente que atiende en sus fechas. | [C] |
| D14 | Vista por empresa | Es la suma de sus órdenes. Se calcula al mirarla y no se guarda ni se cierra aparte. | [C] |

---

## 3. Cómo se junta la información

Cada indicador tiene dos propiedades. Con ellas el sistema sabe qué sumar y qué no.

**Quién lo llena**

- **M (cada médico):** cada uno pone lo que hizo y el sistema suma.
- **T (titular):** es un dato de toda la orden. Hay un solo valor y lo pone el médico titular de esa orden.

**Cómo se acumula en el año**

- **Suma:** se suman los meses.
- **Último:** vale el último mes cerrado, porque es una foto de la situación y no algo que ocurrió en el mes.

**Ejemplo.** Una orden cubre a 200 trabajadores y la atienden dos médicos. Ana es la titular.

| Indicador | Llena | Ana | Luis | Consolidado |
|---|---|---|---|---|
| 1.1.1 Preocupacional: aptos | M | 10 | 15 | **25** |
| 5.4 Capacitación: vida saludable | M | 1 | 0 | **1** |
| 0.2 Total de trabajadores | T | 200 | no lo ve | **200**, no 400 |

En el año, los aptos se suman mes a mes. El total de trabajadores es el del último mes cerrado.

De los 71 indicadores, 41 son M y 30 son T. En cada orden, un médico que no es titular llena solo 41. Si la empresa tiene un único médico, es el titular y llena los 71.

**De las órdenes a la empresa**

Cada orden cubre a otros trabajadores, así que todo se suma: con 200 en una y 80 en otra, la empresa muestra 280. Los porcentajes se calculan con esas sumas; no se promedian.

La excepción son los ocho indicadores marcados **Último**, que se cuentan al cierre del mes. Una orden que terminó antes de fin de mes no los suma. Si se renovó, serían los mismos trabajadores contados dos veces. Si ninguna orden llegó a fin de mes, vale lo que dejaron al terminar.

---

## 4. Catálogo de indicadores

Esta es la parte que más cuidado necesita: si dos médicos entienden distinto un indicador, la suma no sirve. **El médico ocupacional debe validar esta sección antes de programar.** Las definiciones son una propuesta.

### 0. Datos generales
*De dónde sale: Recursos Humanos de la empresa.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 0.1 | Trabajadores ingresantes | personas | T | Suma | Quienes empezaron a trabajar en el mes |
| 0.2 | Total de trabajadores | personas | T | Último | Trabajadores activos el último día del mes |

### 1. Exámenes médicos ocupacionales
*De dónde sale: certificados de aptitud de la clínica. Los cesados salen de Recursos Humanos.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 1.1.1 | Preocupacional: aptos | exámenes | M | Suma | Aptitud emitida en el mes, sin limitación para el puesto |
| 1.1.2 | Preocupacional: aptos con restricción | exámenes | M | Suma | Puede trabajar con ciertas precauciones |
| 1.1.3 | Preocupacional: no aptos | exámenes | M | Suma | No apto para ese puesto |
| 1.2.1 | Anual: aptos | exámenes | M | Suma | Igual que 1.1.1, en examen periódico |
| 1.2.2 | Anual: aptos con restricción | exámenes | M | Suma | Igual que 1.1.2, en examen periódico |
| 1.2.3 | Anual: no aptos | exámenes | M | Suma | Igual que 1.1.3, en examen periódico |
| 1.3.1 | Retiro: trabajadores cesados | personas | T | Suma | Quienes dejaron la empresa en el mes |
| 1.3.2 | Retiro: exámenes programados (EMOR) | exámenes | T | Suma | Exámenes de retiro citados para el mes |
| 1.3.3 | Retiro: exámenes ejecutados (EMR) [?] | exámenes | M | Suma | Exámenes de retiro realizados en el mes |
| 1.4.1 | Reincorporación laboral | exámenes | M | Suma | Evaluaciones para volver tras un descanso prolongado |

### 2. Vigilancia médico ocupacional
*De dónde sale: informes de la clínica y del laboratorio. Un mismo trabajador puede aparecer en varios indicadores.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 2.1.1 | Audiometrías preocupacionales anormales | exámenes | M | Suma | Resultado anormal en examen de ingreso |
| 2.1.2 | Audiometrías periódicas anormales | exámenes | M | Suma | Resultado anormal en examen periódico |
| 2.1.3 | Audiometrías periódicas con STS mayor a 10 dB [?] | exámenes | M | Suma | Cambio frente a la audiometría base, promedio en 2000, 3000 y 4000 Hz |
| 2.1.4 | Audiometrías con HIR | exámenes | M | Suma | Compatibles con hipoacusia inducida por ruido |
| 2.2.1 | Espirometrías preocupacionales anormales | exámenes | M | Suma | Resultado anormal en examen de ingreso |
| 2.2.2 | Espirometrías periódicas anormales | exámenes | M | Suma | Resultado anormal en examen periódico |
| 2.2.3 | Espirometrías con progresión | exámenes | M | Suma | Empeoraron frente a la anterior |
| 2.3.1 | Radiografías preocupacionales anormales | exámenes | M | Suma | Resultado anormal en examen de ingreso |
| 2.3.2 | Radiografías periódicas anormales con progresión [?] | exámenes | M | Suma | Anormales que además empeoraron |
| 2.4.1 | Musculoesqueléticas preocupacionales anormales | exámenes | M | Suma | Resultado anormal en examen de ingreso |
| 2.4.2 | Musculoesqueléticas periódicas anormales | exámenes | M | Suma | Resultado anormal en examen periódico |
| 2.4.3 | Musculoesqueléticas con progresión | exámenes | M | Suma | Empeoraron frente a la anterior |
| 2.4.4 | Patología osteomuscular relacionada al trabajo | casos | M | Suma | Casos identificados en el mes |
| 2.5.1 | Preocupacionales con IMC > 30 kg/m² [?] | exámenes | M | Suma | Obesidad en examen de ingreso |
| 2.5.2 | Periódicas con IMC > 30 kg/m² con progresión | exámenes | M | Suma | Obesidad que aumentó frente al examen anterior |
| 2.6.1 | Trabajadores sobreexpuestos a metales pesados | personas | M | Suma | Resultado de laboratorio del mes sobre el límite |
| 2.7.1 | Otros hallazgos anormales nuevos significativos | casos | M | Suma | Solo en exámenes periódicos. **Pide detalle** |

### 3. Enfermedad profesional
*De dónde sale: registro de enfermedades ocupacionales de la empresa.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 3.1 | Trabajadores con enfermedad profesional | personas | T | Último | Todos los casos vigentes al cierre del mes, antiguos y nuevos |
| 3.2 | Casos nuevos de neumoconiosis | casos | T | Suma | Diagnosticados en el mes |
| 3.3 | Casos nuevos de hipoacusia inducida por ruido | casos | T | Suma | Diagnosticados en el mes. Es distinto de 2.1.4, que cuenta audiometrías |
| 3.4 | Enfermedades relacionadas al trabajo [?] | casos | T | Suma | Casos nuevos del mes |

### 4. Enfermedades crónicas no transmisibles
*De dónde sale: programa de vigilancia. Se cuentan trabajadores con la condición al cierre del mes, no atenciones.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 4.1 | Sobrepeso | personas | T | Último | Con sobrepeso, sin incluir a los de 4.2 |
| 4.2 | Obesidad | personas | T | Último | Con obesidad |
| 4.3 | Dislipidemia | personas | T | Último | Con diagnóstico vigente |
| 4.4 | Diabetes | personas | T | Último | Con diagnóstico vigente |
| 4.5 | Hipertensión | personas | T | Último | Con diagnóstico vigente |
| 4.6 | RC elevado [?] | personas | T | Último | Se entiende riesgo cardiovascular elevado |

### 5. Capacitaciones [?]
*De dónde sale: listas de asistencia. Si dos médicos dictan juntos una sesión, la registra uno solo.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 5.1 | Conservación auditiva | sesiones | M | Suma | Sesiones dictadas en el mes |
| 5.2 | Protección respiratoria | sesiones | M | Suma | Igual |
| 5.3 | Prevención de enfermedades musculoesqueléticas | sesiones | M | Suma | Igual |
| 5.4 | Vida saludable | sesiones | M | Suma | Igual |
| 5.5 | Salud mental y riesgos psicosociales | sesiones | M | Suma | Igual |
| 5.6 | Protección contra radiación solar | sesiones | M | Suma | Igual |
| 5.7 | Fatiga y somnolencia | sesiones | M | Suma | Igual |
| 5.8 | Uso adecuado de EPP | sesiones | M | Suma | Igual |
| 5.9 | Primeros auxilios | sesiones | M | Suma | Igual |
| 5.10 | Otras capacitaciones | sesiones | M | Suma | **Pide detalle:** tema de cada una |

### 6. Descanso médico
*De dónde sale: certificados de descanso que recibe la empresa.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 6.1 | Días por accidente común | días | T | Suma | Solo los días que caen dentro del mes |
| 6.2 | Días por enfermedad común | días | T | Suma | Igual |
| 6.3 | Días por accidente de trabajo | días | T | Suma | Igual |
| 6.4 | Días por sospecha de enfermedad ocupacional | días | T | Suma | Igual |
| 6.5 | Días por enfermedad ocupacional | días | T | Suma | Igual |
| 6.6 | Número de descansos médicos | descansos | T | Suma | Descansos que **empiezan** en el mes |

### 7. Inmunización [?]
*De dónde sale: registro de vacunación.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 7.1 | Influenza | dosis | M | Suma | Dosis aplicadas en el mes |
| 7.2 | Tétanos * | dosis | M | Suma | Dosis aplicadas, no personas |
| 7.3 | Hepatitis * | dosis | M | Suma | Dosis aplicadas, no personas |

### 8. Accidentes
*De dónde sale: área de Seguridad y Salud en el Trabajo.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 8.1 | Accidentes de trabajo | accidentes | T | Suma | Ocurridos en el mes |
| 8.2 | Accidentes extralaborales | accidentes | T | Suma | Ocurridos en el mes, fuera del trabajo |

### 9. Auditorías
*De dónde sale: informes de auditoría del médico.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 9.1 | Auditorías a expedientes médicos | auditorías | M | Suma | Realizadas en el mes |
| 9.2 | Observaciones a clínicas acreditadas | observaciones | M | Suma | Detectadas en el mes |
| 9.3 | Informes de no conformidades | informes | M | Suma | Emitidos en el mes |

### 10. Monitoreo de higiene [?]
*De dónde sale: informes de monitoreo de higiene ocupacional.*

| Código | Indicador | Unidad | Llena | Año | Qué contar |
|---|---|---|---|---|---|
| 10.1 | Ruido (dosimetría) | mediciones | T | Suma | Mediciones realizadas en el mes |
| 10.2 | Vibración | mediciones | T | Suma | Igual |
| 10.3 | Iluminación | mediciones | T | Suma | Igual |
| 10.4 | Polvo inhalable o respirable | mediciones | T | Suma | Igual |
| 10.5 | Ergonómico | mediciones | T | Suma | Igual |
| 10.6 | Metales pesados | mediciones | T | Suma | Igual |
| 10.7 | Material particulado diésel | mediciones | T | Suma | Igual |
| 10.8 | Otros monitoreos | mediciones | T | Suma | **Pide detalle:** qué se midió |

### Lo que calcula el sistema

Nadie escribe estos datos:

| Cálculo | Fórmula |
|---|---|
| Total de exámenes preocupacionales | 1.1.1 + 1.1.2 + 1.1.3 |
| Total de exámenes anuales | 1.2.1 + 1.2.2 + 1.2.3 |
| Cumplimiento de exámenes de retiro | 1.3.3 ÷ 1.3.2 |
| Total de días de descanso | 6.1 + 6.2 + 6.3 + 6.4 + 6.5 |
| Porcentaje con cada enfermedad crónica | 4.x ÷ 0.2 |

Si el divisor es 0, se muestra «—».

---

## 5. Reglas para llenar bien

**Para el médico** (irán como ayuda en la pantalla)

1. **El mes es el de los hechos.** Un accidente del 30 de marzo va en marzo, aunque el informe llegue en abril.
2. **Un examen cuenta cuando se emite la aptitud.** Si quedó observado, se espera al mes en que se resuelve.
3. **Un descanso que cruza dos meses se reparte.** Del 28 de marzo al 3 de abril son 4 días en marzo y 3 en abril. El descanso se cuenta una vez, en marzo.
4. **0 y vacío son distintos.** 0 es «no hubo»; vacío es «todavía no lo lleno».
5. **Nunca nombres, DNI ni diagnósticos de una persona,** tampoco en los detalles.

**Lo que el sistema no permite**

- Números negativos, con decimales o letras.
- Enviar con campos vacíos.
- Enviar 2.7.1, 5.10 o 10.8 mayores a 0 sin detalle.
- Crear dos reportes de la misma empresa y mes, o uno de un mes futuro.
- Cambiar valores ya enviados o cerrados.
- Guardar un RUC mal escrito o que ya exista. Se revisan los 11 dígitos y el último, que se calcula con los otros diez.

**Lo que el sistema no compara**

Los números son libres: no se revisa si cuadran entre sí ni con el mes anterior, y no se pide ninguna explicación. Si algo parece raro, quien supervisa devuelve la entrega con una nota. Por eso un porcentaje calculado puede pasar de 100 %.

---

## 6. Flujo del mes

```text
Entrega de cada médico:   Borrador ──> Enviada ──> (Devuelta ──> Enviada)
Reporte de la orden:      Abierto ──> En revisión ──> Cerrado ──> (Reabierto: vuelve a En revisión)
```

1. Desde el primer día del mes, el sistema abre un reporte por cada orden vigente y con titular de las empresas activas. En cada uno pone una entrega por cada médico que atiende esa orden en sus días. Así se llena durante el mes y hasta el día 5 del siguiente. Revisa cada hora: una orden o un médico que se cargan tarde entran en la siguiente revisión. El supervisor también puede abrir el mes en el momento, o uno anterior.
2. Cada médico llena su entrega. Se guarda sola como borrador.
3. El médico la envía y ya no puede cambiarla.
4. Cuando todas están enviadas, el reporte pasa a **En revisión**.
5. El supervisor mira el consolidado. Puede devolver una entrega con una observación, o cerrar. No puede cerrar si falta alguna entrega.
6. Cerrado, el reporte no cambia. Si hay un error, el supervisor lo reabre con un motivo.

Cada orden se revisa y se cierra por su lado. Una empresa está cerrada cuando lo están todas sus órdenes del mes.

**Casos especiales**

- **Médico sin actividad en el mes:** usa «sin actividad» y envía en 0.
- **Médico que no puede llenar:** el administrador llena y envía por él desde el reporte. Si ya estaba enviada, primero se devuelve con un motivo.
- **Médico ausente:** el supervisor lo retira de ese reporte con un motivo y sus valores dejan de sumar. Si vuelve, se le devuelve la entrega y recupera lo que tenía. Si es el titular, primero se nombra a otro para ese mes.
- **Cambio de titular en la orden:** vale para los meses que se abran después. Los reportes ya abiertos conservan el suyo.
- **Cambio de titular en un mes:** lo hace el supervisor con un motivo. Los datos de toda la orden pasan al nuevo titular, que debe revisarlos y enviarlos.
- **Orden que se renueva a mitad de mes:** ese mes hay dos reportes, uno por orden. El médico llena en cada uno lo de sus días. La orden nueva muestra como mes anterior lo de la que terminó, si hay una sola.
- **Empresa sin orden en el mes:** no se le abre reporte. Aparece en el tablero con ese motivo.
- **Orden sin titular:** tampoco se le abre, porque nadie podría enviar los indicadores T. Aparece en el tablero con ese motivo hasta que se elija a su titular.
- **Cambio de las órdenes que atiende un médico:** vale para los meses que se abran después. En los ya abiertos conserva su entrega, y el supervisor puede retirarlo.

**Permisos.** El administrador puede todo lo que puede el supervisor, y además maneja las cuentas y llena por un médico. Donde este plan dice que algo lo hace el supervisor, también puede hacerlo el administrador. El historial guarda quién fue.

| Acción | Médico | Supervisor | Administrador |
|---|---|---|---|
| Llenar y enviar una entrega | Solo la suya | No | La de cualquier médico, y queda a su nombre en el historial |
| Ver el consolidado de una orden | Solo de las que atiende | Todas | Todas |
| Ver la suma de una empresa | No | Sí | Sí |
| Abrir el mes, devolver, retirar, cambiar titular, cerrar y reabrir | No | Sí | Sí |
| Ver el historial | No | Sí | Sí |
| Exportar a Excel | Solo de las que atiende | Todas | Todas |
| Empresas, logo, médicos asignados y órdenes | No | Sí | Sí |
| Crear la cuenta de un médico | No | Sí | Sí |
| Las demás cuentas, claves, accesos y catálogo | No | No | Sí |

---

## 7. Datos que se guardan

```text
Empresa ─┬─ Asignación ── Usuario (médico)
         └─ Orden de servicio (una o varias a la vez; indica el médico titular)
                └─ Reporte mensual (uno por mes)
                       └─ Entrega (una por médico)
                              └─ Valor (uno por indicador) ── Indicador (con su subgrupo) ── Sección
```

| Entidad | Datos | Regla |
|---|---|---|
| **Empresa** | Razón social, nombre comercial, RUC, logo, dirección, correo, teléfono, persona de contacto, activa | RUC único. No se borra, se desactiva |
| **Orden de servicio** | Empresa, número, fecha de contratación, fecha de fin, médico titular, opcional | El número no se repite en la empresa. Puede haber varias vigentes a la vez |
| **Usuario** | Nombre, correo, rol, número de colegiatura (médicos), activo | Correo único. El rol no cambia: si alguien cambia de función, se le crea otra cuenta |
| **Asignación** | Médico, empresa, órdenes que atiende, y desde y hasta, opcionales | Sin órdenes marcadas, las atiende todas. Sin fechas, atiende siempre. El titular debe atender su orden hasta que termine. Un mismo médico no se asigna dos veces en las mismas fechas |
| **Sección e indicador** | Código, subgrupo, nombre, unidad, quién llena, acumulado anual, pide detalle, qué contar, orden, vigencia | No se borra un indicador usado: se le pone fecha de fin |
| **Reporte mensual** | Orden, año, mes, estado, número de la orden y titular **de ese momento**, quién cerró y cuándo | Único por orden, año y mes |
| **Entrega** | Reporte, médico, estado, fecha de envío, observación | Única por reporte y médico |
| **Valor** | Entrega, indicador, cantidad, detalle | Único por entrega e indicador. Un campo vacío no se guarda: así no se confunde con 0 |
| **Historial** | Quién, cuándo, qué cambió, valor anterior y nuevo, motivo | Solo se agrega, nunca se edita. Los valores se anotan desde la primera devolución, no durante el primer borrador. Los que pone el administrador, siempre |

El consolidado de cada orden y la suma de cada empresa **se calculan** a partir de las entregas y no se guardan aparte. Así nunca quedan distintos de lo que pusieron los médicos.

---

## 8. Pantallas

| # | Pantalla | Para quién | Qué resuelve |
|---|---|---|---|
| P1 | Ingreso | Todos | Entrar con correo y contraseña |
| P2 | Mis empresas del mes | Médico | Qué le falta: sin empezar, borrador (45 de 71), enviada o devuelta |
| P3 | **Llenado mensual** | Médico | La pantalla principal |
| P4 | Tablero del mes | Supervisor y administrador | Al entrar, los números de todas las empresas. Aparte, **por orden**, qué falta y quién está atrasado |
| P5 | Consolidado de una orden | Supervisor y administrador | Columna por médico, total, y botones para devolver o cerrar |
| P6 | Vista anual (en pausa) | Todos | Indicadores por 12 meses, acumulado y exportación |
| P7 | Empresas | Supervisor y administrador | Lista y ficha: datos, logo, órdenes y médicos |
| P8 | Usuarios y catálogo | Administrador | Cuentas, roles e indicadores |
| P9 | Reporte de una empresa | Supervisor y administrador | Gráficos, cifras y tabla de todas sus órdenes o solo de las que se elijan. Solo se mira: se decide en el reporte de cada orden |

**Lo que debe lograr P3**

- Índice de secciones con el avance de cada una.
- Valor del mes anterior junto a cada campo.
- Botón «sin actividad» por sección, que pone en 0 solo lo que está vacío.
- Pasar de un campo a otro con Enter o Tab, sin usar el ratón.
- Guardado automático, con la hora del último guardado.
- La ayuda «qué contar» de la sección 4 junto a cada indicador.
- Antes de enviar, un resumen de lo que falta, que lleva directo al campo.

---

## 9. Información que hay que reunir

Sin esto el sistema arranca vacío o con datos equivocados.

| # | Qué | Quién lo da | Contenido | Listo cuando... |
|---|---|---|---|---|
| I1 | Excel actual | Dueño del proyecto | Un reporte mensual real, sin datos de trabajadores | Cada fila del Excel tiene su código del catálogo |
| I2 | Catálogo validado | Médico ocupacional | Sección 4 revisada | No queda ningún [?] en la sección 4 |
| I3 | Empresas | Administración | Razón social, RUC, dirección, correo, teléfono, contacto y logo | Todas tienen RUC de 11 dígitos, sin repetir |
| I4 | Órdenes de servicio | Administración | Empresa, número, fecha de contratación, fecha de fin y titular | Cada empresa activa tiene una vigente |
| I5 | Usuarios | Administración | Nombre, correo, rol y colegiatura | Cada médico tiene su propia cuenta |
| I6 | Asignaciones | Supervisor | Qué médico atiende qué empresa | Ninguna empresa sin médico |
| I7 | Meses anteriores (opcional) | Dueño del proyecto | Excel de meses pasados | Se decidió desde qué mes se cargan |

**Orden:** primero I2, porque define todo lo demás. I3 a I6 pueden avanzar a la vez. I1 e I7 esperan a que se retome el Excel.

---

## 10. Etapas

Cada etapa termina en algo que se puede usar y probar. En todas: primero la prueba y luego el código, cambios pequeños y registro de avances.

**Etapa 0. Validar.** Reunir I2 y responder la sección 11.
*Lista cuando:* el médico aprueba el catálogo.

**Etapa 1. Diseño.** Lienzo editable con P1 a P5, P7 y datos de ejemplo.
*Lista cuando:* un médico recorre P3 y dice que es más cómodo que su Excel.
*Avance (2026-12-18):* elegido el estilo E, Lámpara, entre los del [lienzo](https://claude.ai/artifact/CbHbjFUjDGUAEnv2ybz3rw), que es privado de la cuenta del dueño del proyecto. Ya está en React. Falta que un médico lo recorra.

**Etapa 2. Base.** Repositorio, API, React, base de datos, ingreso con roles y carga del catálogo.
*Lista cuando:* los tres roles entran y el catálogo muestra 71 indicadores: 41 M y 30 T.
*Avance (2026-12-18):* lista.

**Etapa 3. Empresas.** P7, órdenes, asignaciones y usuarios.
*Lista cuando:* I3 a I6 están cargados y cada médico ve solo sus empresas.
*Avance (2026-12-18):* lista, en la API y en las pantallas. Falta cargar los datos reales. El catálogo se corrige en el código hasta que el médico lo valide (Q8 a Q18): no tiene pantalla.

**Etapa 4. Llenado.** P2 y P3, con reglas y envío.
*Lista cuando:* un médico completa y envía un mes real.
*Avance (2026-12-18):* lista para usarse, recorrida con datos inventados. Falta el mes real.

**Etapa 5. Revisión y cierre.** P4 y P5, devolución, reapertura e historial.
*Lista cuando:* dos médicos envían, el supervisor devuelve una entrega, la recibe corregida y cierra.
*Avance (2026-12-18):* lista, en la API y en las pantallas.

**Etapa 6. Año y Excel (en pausa).** P6 y exportación con el formato de I1.
*Lista cuando:* el Excel del sistema coincide celda por celda con uno hecho a mano.

**Etapa 7. Puesta en marcha.** Instalación en el VPS con HTTPS, límite de intentos al entrar, copias de seguridad y **un mes en paralelo** con el Excel actual.
*Lista cuando:* los dos dan lo mismo y se deja de usar el Excel.

**Herramientas** [S]: ASP.NET Core (.NET 10), EF Core, PostgreSQL, React con TypeScript, ClosedXML para Excel y xUnit para pruebas.

---

## 11. Preguntas pendientes

Si no hay respuesta, se usa el supuesto.

**Para el dueño del proyecto**

| # | Pregunta | Supuesto | Qué cambia |
|---|---|---|---|
| Q1 | ¿Una empresa puede tener dos o más médicos en el mismo mes? | Sí | Si es no, P5 pierde las columnas por médico |
| Q3 | ¿El supervisor puede reabrir un mes cerrado? | Sí, con motivo | Flujo y permisos |
| Q4 | ¿Hay fecha límite para enviar? | Día 5 del mes siguiente, solo como aviso | P2 y P4 |
| Q5 | ¿La empresa cliente entrará al sistema? | No, recibe el Excel | Un rol más |
| Q6 | ¿«MCP» en el pedido inicial quería decir MVC? | Sí; se mantiene React con API | Herramientas |
| Q7 | ¿Se cargan meses anteriores? | No | I7 |

**Para el médico ocupacional**

| # | Pregunta | Supuesto |
|---|---|---|
| Q8 | ¿Los datos T los llena siempre el titular (descansos, accidentes, crónicas, monitoreos)? | Sí |
| Q9 | 1.3.2 y 1.3.3: ¿EMOR y EMR son el mismo examen de retiro? | Sí |
| Q10 | 2.1.3: ¿entra un STS de exactamente 10 dB? La norma de OSHA dice «10 dB o más»; la lista dice «mayor a 10» | Se respeta la lista |
| Q11 | 2.3.2: ¿falta separar «periódicas anormales» de «con progresión», como en espirometría? | Un solo indicador, como en la lista |
| Q12 | 2.5.1 y 2.5.2: ¿entra un IMC de exactamente 30? La OMS define obesidad desde 30 | Se respeta la lista |
| Q13 | 3.4: ¿son casos nuevos o acumulados? ¿Incluye los de 2.4.4? | Nuevos, incluidos los de 2.4.4 |
| Q14 | 4.6: ¿RC es riesgo cardiovascular? ¿Con qué escala se mide? | Sí, escala por definir |
| Q15 | Sección 5: ¿sesiones dictadas o personas capacitadas? | Sesiones |
| Q16 | Sección 7: ¿dosis o personas? ¿Qué indica el asterisco? | Dosis. El asterisco marcaría vacunas de varias dosis |
| Q17 | Sección 10: ¿mediciones, puntos o informes? | Mediciones |
| Q18 | 2.7.1: la lista pide detallar por correo. ¿Basta con escribirlo en el sistema? | Sí |

---

## 12. Cómo se sabrá que está bien

1. Dos médicos registran 10 y 15 en 1.1.1 y el consolidado muestra 25.
2. Una orden de 200 trabajadores con dos médicos muestra 200 en 0.2, no 400.
3. Con 0.2 en 200, 210 y 205 de enero a marzo, el acumulado muestra 205. Con 1.1.1 en 25, 30 y 20, muestra 75.
4. Con un campo vacío no se puede enviar; con 0, sí.
5. 5.10 en 2 sin detalle no se puede enviar.
6. Un médico no puede abrir una empresa que no tiene asignada, ni escribiendo la dirección a mano.
7. Un médico no titular no ve ni puede enviar indicadores T.
8. Nadie puede cambiar un valor de un reporte cerrado.
9. Al reabrir, el historial muestra quién, cuándo, por qué y qué valores cambiaron.
10. Si cambia el número de la orden o el titular, los reportes anteriores conservan los suyos.
11. Dos personas que crean el mismo mes a la vez no generan dos reportes de la misma orden.
12. Una empresa con dos órdenes, de 200 y 80 trabajadores, muestra 280 en 0.2, y cada orden conserva lo suyo.
13. Si una orden termina a mitad de mes y otra la renueva, los exámenes de las dos se suman y el total de trabajadores es solo el de la nueva.
14. Un médico que atiende una sola orden no ve los reportes de las demás, ni escribiendo la dirección a mano.
15. Una orden sin titular no abre su mes, y el tablero lo dice.

---

## 13. Riesgos

| Riesgo | Qué se hace |
|---|---|
| Los médicos interpretan distinto un indicador | Validar la sección 4 y mostrar «qué contar» en la pantalla |
| Dos médicos cuentan el mismo hecho | Indicadores T y columnas por médico en P5 |
| El llenado resulta pesado y vuelven al Excel | Probar P3 con un médico en la etapa 1, antes de programar |
| Se escriben datos de un trabajador en un detalle | Aviso junto al campo y revisión del supervisor. Los datos de salud son sensibles según la Ley 29733 |
| Un número muy bajo permite reconocer a alguien (una empresa pequeña con 1 caso) | Acceso solo por empresa asignada |

---

## 14. Fuentes

- Categorías de aptitud: [procedimiento de gestión de exámenes médicos ocupacionales, gob.pe](https://cdn.www.gob.pe/uploads/document/file/8114591/6800584-4-s05-07-06-procedimiento-gestion-emo-s_vfinal.pdf)
- STS en audiometría: [OSHA 29 CFR 1910.95](https://www.ecfr.gov/current/title-29/subtitle-B/chapter-XVII/part-1910/subpart-G/section-1910.95). Es norma de Estados Unidos; aquí sirve solo como referencia.
- Hepatitis B en adultos, tres dosis: [Esquema Nacional de Inmunizaciones, gob.pe](https://www.gob.pe/22037-esquema-regular-de-vacunacion-por-etapas-de-vida-en-el-peru)
- Datos personales: [reglamento de la Ley 29733, DS 016-2024-JUS](https://www.gob.pe/institucion/anpd/normas-legales/6554453-16-2024-jus)

**Falta verificar:** cuántos años exige la ley conservar estos reportes. Hay que confirmarlo antes de la etapa 7.
