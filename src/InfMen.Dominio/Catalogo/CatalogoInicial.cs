using static InfMen.Dominio.Catalogo.AcumuladoAnual;
using static InfMen.Dominio.Catalogo.QuienLlena;

namespace InfMen.Dominio.Catalogo;

/// <summary>Los 71 indicadores con los que arranca el sistema. Salen de la sección 4 de PLAN.md.</summary>
public static class CatalogoInicial
{
    public static IReadOnlyList<Seccion> Secciones() =>
    [
        new(0, "Datos generales", "Recursos Humanos de la empresa.",
        [
            new("0.1", null, "Trabajadores ingresantes", "personas", Titular, Suma, "Quienes empezaron a trabajar en el mes"),
            new("0.2", null, "Total de trabajadores", "personas", Titular, UltimoMes, "Trabajadores activos el último día del mes"),
        ]),
        new(1, "Exámenes médicos ocupacionales", "certificados de aptitud de la clínica. Los cesados salen de Recursos Humanos.",
        [
            new("1.1.1", "Preocupacional", "Preocupacional: aptos", "exámenes", CadaMedico, Suma, "Aptitud emitida en el mes, sin limitación para el puesto"),
            new("1.1.2", "Preocupacional", "Preocupacional: aptos con restricción", "exámenes", CadaMedico, Suma, "Puede trabajar con ciertas precauciones"),
            new("1.1.3", "Preocupacional", "Preocupacional: no aptos", "exámenes", CadaMedico, Suma, "No apto para ese puesto"),
            new("1.2.1", "Anual", "Anual: aptos", "exámenes", CadaMedico, Suma, "Aptitud emitida en el mes en examen periódico, sin limitación para el puesto"),
            new("1.2.2", "Anual", "Anual: aptos con restricción", "exámenes", CadaMedico, Suma, "Examen periódico: puede trabajar con ciertas precauciones"),
            new("1.2.3", "Anual", "Anual: no aptos", "exámenes", CadaMedico, Suma, "Examen periódico: no apto para ese puesto"),
            new("1.3.1", "Retiro", "Retiro: trabajadores cesados", "personas", Titular, Suma, "Quienes dejaron la empresa en el mes"),
            new("1.3.2", "Retiro", "Retiro: exámenes programados (EMOR)", "exámenes", Titular, Suma, "Exámenes de retiro citados para el mes"),
            new("1.3.3", "Retiro", "Retiro: exámenes ejecutados (EMR)", "exámenes", CadaMedico, Suma, "Exámenes de retiro realizados en el mes"),
            new("1.4.1", "Reincorporación laboral", "Reincorporación laboral", "exámenes", CadaMedico, Suma, "Evaluaciones para volver tras un descanso prolongado"),
        ]),
        new(2, "Vigilancia médico ocupacional", "informes de la clínica y del laboratorio. Un mismo trabajador puede aparecer en varios indicadores.",
        [
            new("2.1.1", "Audiometría", "Audiometrías preocupacionales anormales", "exámenes", CadaMedico, Suma, "Resultado anormal en examen de ingreso"),
            new("2.1.2", "Audiometría", "Audiometrías periódicas anormales", "exámenes", CadaMedico, Suma, "Resultado anormal en examen periódico"),
            new("2.1.3", "Audiometría", "Audiometrías periódicas con STS mayor a 10 dB", "exámenes", CadaMedico, Suma, "Cambio frente a la audiometría base, promedio en 2000, 3000 y 4000 Hz"),
            new("2.1.4", "Audiometría", "Audiometrías con HIR", "exámenes", CadaMedico, Suma, "Compatibles con hipoacusia inducida por ruido"),
            new("2.2.1", "Espirometría", "Espirometrías preocupacionales anormales", "exámenes", CadaMedico, Suma, "Resultado anormal en examen de ingreso"),
            new("2.2.2", "Espirometría", "Espirometrías periódicas anormales", "exámenes", CadaMedico, Suma, "Resultado anormal en examen periódico"),
            new("2.2.3", "Espirometría", "Espirometrías con progresión", "exámenes", CadaMedico, Suma, "Empeoraron frente a la anterior"),
            new("2.3.1", "Radiografía", "Radiografías preocupacionales anormales", "exámenes", CadaMedico, Suma, "Resultado anormal en examen de ingreso"),
            new("2.3.2", "Radiografía", "Radiografías periódicas anormales con progresión", "exámenes", CadaMedico, Suma, "Anormales que además empeoraron"),
            new("2.4.1", "Evaluación musculoesquelética", "Musculoesqueléticas preocupacionales anormales", "exámenes", CadaMedico, Suma, "Resultado anormal en examen de ingreso"),
            new("2.4.2", "Evaluación musculoesquelética", "Musculoesqueléticas periódicas anormales", "exámenes", CadaMedico, Suma, "Resultado anormal en examen periódico"),
            new("2.4.3", "Evaluación musculoesquelética", "Musculoesqueléticas con progresión", "exámenes", CadaMedico, Suma, "Empeoraron frente a la anterior"),
            new("2.4.4", "Evaluación musculoesquelética", "Patología osteomuscular relacionada al trabajo", "casos", CadaMedico, Suma, "Casos identificados en el mes"),
            new("2.5.1", "Índice de masa corporal", "Preocupacionales con IMC > 30 kg/m²", "exámenes", CadaMedico, Suma, "Obesidad en examen de ingreso"),
            new("2.5.2", "Índice de masa corporal", "Periódicas con IMC > 30 kg/m² con progresión", "exámenes", CadaMedico, Suma, "Obesidad que aumentó frente al examen anterior"),
            new("2.6.1", "Metales pesados", "Trabajadores sobreexpuestos a metales pesados", "personas", CadaMedico, Suma, "Resultado de laboratorio del mes sobre el límite"),
            new("2.7.1", "Otros hallazgos", "Otros hallazgos anormales nuevos significativos", "casos", CadaMedico, Suma, "Solo en exámenes periódicos. Detallar el hallazgo sin datos que identifiquen a la persona", pideDetalle: true),
        ]),
        new(3, "Enfermedad profesional", "registro de enfermedades ocupacionales de la empresa.",
        [
            new("3.1", null, "Trabajadores con enfermedad profesional", "personas", Titular, UltimoMes, "Todos los casos vigentes al cierre del mes, antiguos y nuevos"),
            new("3.2", null, "Casos nuevos de neumoconiosis", "casos", Titular, Suma, "Diagnosticados en el mes"),
            new("3.3", null, "Casos nuevos de hipoacusia inducida por ruido", "casos", Titular, Suma, "Diagnosticados en el mes. Es distinto de 2.1.4, que cuenta audiometrías"),
            new("3.4", null, "Enfermedades relacionadas al trabajo", "casos", Titular, Suma, "Casos nuevos del mes"),
        ]),
        new(4, "Enfermedades crónicas no transmisibles", "programa de vigilancia. Se cuentan trabajadores con la condición al cierre del mes, no atenciones.",
        [
            new("4.1", null, "Sobrepeso", "personas", Titular, UltimoMes, "Con sobrepeso, sin incluir a los de 4.2"),
            new("4.2", null, "Obesidad", "personas", Titular, UltimoMes, "Con obesidad"),
            new("4.3", null, "Dislipidemia", "personas", Titular, UltimoMes, "Con diagnóstico vigente"),
            new("4.4", null, "Diabetes", "personas", Titular, UltimoMes, "Con diagnóstico vigente"),
            new("4.5", null, "Hipertensión", "personas", Titular, UltimoMes, "Con diagnóstico vigente"),
            new("4.6", null, "RC elevado", "personas", Titular, UltimoMes, "Se entiende riesgo cardiovascular elevado"),
        ]),
        new(5, "Capacitaciones", "listas de asistencia. Si dos médicos dictan juntos una sesión, la registra uno solo.",
        [
            new("5.1", null, "Conservación auditiva", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.2", null, "Protección respiratoria", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.3", null, "Prevención de enfermedades musculoesqueléticas", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.4", null, "Vida saludable", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.5", null, "Salud mental y riesgos psicosociales", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.6", null, "Protección contra radiación solar", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.7", null, "Fatiga y somnolencia", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.8", null, "Uso adecuado de EPP", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.9", null, "Primeros auxilios", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes"),
            new("5.10", null, "Otras capacitaciones", "sesiones", CadaMedico, Suma, "Sesiones dictadas en el mes. Detallar el tema de cada una", pideDetalle: true),
        ]),
        new(6, "Descanso médico", "certificados de descanso que recibe la empresa.",
        [
            new("6.1", null, "Días por accidente común", "días", Titular, Suma, "Solo los días que caen dentro del mes"),
            new("6.2", null, "Días por enfermedad común", "días", Titular, Suma, "Solo los días que caen dentro del mes"),
            new("6.3", null, "Días por accidente de trabajo", "días", Titular, Suma, "Solo los días que caen dentro del mes"),
            new("6.4", null, "Días por sospecha de enfermedad ocupacional", "días", Titular, Suma, "Solo los días que caen dentro del mes"),
            new("6.5", null, "Días por enfermedad ocupacional", "días", Titular, Suma, "Solo los días que caen dentro del mes"),
            new("6.6", null, "Número de descansos médicos", "descansos", Titular, Suma, "Descansos que empiezan en el mes"),
        ]),
        new(7, "Inmunización", "registro de vacunación.",
        [
            new("7.1", null, "Influenza", "dosis", CadaMedico, Suma, "Dosis aplicadas en el mes"),
            new("7.2", null, "Tétanos", "dosis", CadaMedico, Suma, "Dosis aplicadas, no personas"),
            new("7.3", null, "Hepatitis", "dosis", CadaMedico, Suma, "Dosis aplicadas, no personas"),
        ]),
        new(8, "Accidentes", "área de Seguridad y Salud en el Trabajo.",
        [
            new("8.1", null, "Accidentes de trabajo", "accidentes", Titular, Suma, "Ocurridos en el mes"),
            new("8.2", null, "Accidentes extralaborales", "accidentes", Titular, Suma, "Ocurridos en el mes, fuera del trabajo"),
        ]),
        new(9, "Auditorías", "informes de auditoría del médico.",
        [
            new("9.1", null, "Auditorías a expedientes médicos", "auditorías", CadaMedico, Suma, "Realizadas en el mes"),
            new("9.2", null, "Observaciones a clínicas acreditadas", "observaciones", CadaMedico, Suma, "Detectadas en el mes"),
            new("9.3", null, "Informes de no conformidades", "informes", CadaMedico, Suma, "Emitidos en el mes"),
        ]),
        new(10, "Monitoreo de higiene", "informes de monitoreo de higiene ocupacional.",
        [
            new("10.1", null, "Ruido (dosimetría)", "mediciones", Titular, Suma, "Mediciones realizadas en el mes"),
            new("10.2", null, "Vibración", "mediciones", Titular, Suma, "Mediciones realizadas en el mes"),
            new("10.3", null, "Iluminación", "mediciones", Titular, Suma, "Mediciones realizadas en el mes"),
            new("10.4", null, "Polvo inhalable o respirable", "mediciones", Titular, Suma, "Mediciones realizadas en el mes"),
            new("10.5", null, "Ergonómico", "mediciones", Titular, Suma, "Mediciones realizadas en el mes"),
            new("10.6", null, "Metales pesados", "mediciones", Titular, Suma, "Mediciones realizadas en el mes"),
            new("10.7", null, "Material particulado diésel", "mediciones", Titular, Suma, "Mediciones realizadas en el mes"),
            new("10.8", null, "Otros monitoreos", "mediciones", Titular, Suma, "Mediciones realizadas en el mes. Detallar qué se midió", pideDetalle: true),
        ]),
    ];
}
