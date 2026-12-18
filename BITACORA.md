# Bitácora

Qué se hizo y por qué. Lo más nuevo, arriba.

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
