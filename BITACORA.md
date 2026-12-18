# Bitácora

Qué se hizo y por qué. Lo más nuevo, arriba.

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

- Historial de quién cambió qué (etapa 5).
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
- Responder Q2 (sedes) antes de crear los reportes mensuales.
