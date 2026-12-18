using Learning.Domain.Abstractions;
using Learning.Domain.Entities;
using Learning.Domain.Enums;
using Learning.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Learning.Infrastructure.Persistence.Seeders;

/// <summary>
/// Deterministic UUIDs for SkillPath AI MVP demo data so Assessment (Sebastian) and Tutors (Leonela)
/// can integrate against stable IDs from Day 1.
/// </summary>
public static class LearningSeedIds
{
    // Demo users (aligned with Identity & Development Stubs)
    public static readonly Guid DemoStudentFreeId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid DemoStudentPremiumId = Guid.Parse("11111111-1111-1111-1111-111111111102");
    public static readonly Guid DemoInactiveStudentId = Guid.Parse("11111111-1111-1111-1111-111111111103");
    public static readonly Guid DemoTeacherId = Guid.Parse("22222222-2222-2222-2222-222222222201");
    public static readonly Guid DemoOtherTeacherId = Guid.Parse("22222222-2222-2222-2222-222222222202");
    public static readonly Guid DemoAdminId = Guid.Parse("33333333-3333-3333-3333-333333333301");

    // Categories
    public static readonly Guid CategoryProgrammingId = Guid.Parse("a1000000-0000-0000-0000-000000000001");
    public static readonly Guid CategoryAiId = Guid.Parse("a1000000-0000-0000-0000-000000000002");
    public static readonly Guid CategoryDatabasesId = Guid.Parse("a1000000-0000-0000-0000-000000000003");

    // Courses (aligned with SkillPath_AI_Prototipo_v4_1.html + 03_Jose.md.pdf)
    public static readonly Guid CourseFundamentalsId = Guid.Parse("c1000000-0000-0000-0000-000000000001");
    public static readonly Guid CourseLogicId = Guid.Parse("c1000000-0000-0000-0000-000000000002");
    public static readonly Guid CoursePromptEngineeringId = Guid.Parse("c1000000-0000-0000-0000-000000000003");
    public static readonly Guid CourseCleanArchDraftId = Guid.Parse("c1000000-0000-0000-0000-000000000004");

    // Modules
    public static readonly Guid ModuleFundamentals1Id = Guid.Parse("d1000000-0000-0000-0000-000000000001");
    public static readonly Guid ModuleLogic1Id = Guid.Parse("d1000000-0000-0000-0000-000000000002");
    public static readonly Guid ModuleLogic2Id = Guid.Parse("d1000000-0000-0000-0000-000000000003");
    public static readonly Guid ModulePrompts1Id = Guid.Parse("d1000000-0000-0000-0000-000000000004");

    // Lessons
    public static readonly Guid LessonFundamentalsVariablesId = Guid.Parse("e1000000-0000-0000-0000-000000000001");
    public static readonly Guid LessonFundamentalsConditionalsId = Guid.Parse("e1000000-0000-0000-0000-000000000002");
    public static readonly Guid LessonFundamentalsLoopsId = Guid.Parse("e1000000-0000-0000-0000-000000000003");
    public static readonly Guid LessonLogicAlgorithmsId = Guid.Parse("e1000000-0000-0000-0000-000000000004");
    public static readonly Guid LessonLogicPseudocodeId = Guid.Parse("e1000000-0000-0000-0000-000000000005");
    public static readonly Guid LessonLogicProblemsId = Guid.Parse("e1000000-0000-0000-0000-000000000006");
    public static readonly Guid LessonPromptsInstructionsId = Guid.Parse("e1000000-0000-0000-0000-000000000007");
    public static readonly Guid LessonPromptsContextId = Guid.Parse("e1000000-0000-0000-0000-000000000008");
    public static readonly Guid LessonPromptsCriteriaId = Guid.Parse("e1000000-0000-0000-0000-000000000009");
}

public sealed class LearningDbSeeder : IDbSeeder
{
    private readonly LearningDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ILogger<LearningDbSeeder> _logger;

    public LearningDbSeeder(
        LearningDbContext context,
        IDateTimeProvider dateTimeProvider,
        ILogger<LearningDbSeeder> logger)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await _context.Database.ExecuteSqlRawAsync(
            $"CREATE SCHEMA IF NOT EXISTS {LearningDbContext.SchemaName};",
            cancellationToken);

        await _context.Database.MigrateAsync(cancellationToken);

        if (await _context.Categories.AnyAsync(cancellationToken))
        {
            _logger.LogInformation("Learning schema already seeded; skipping initial demo seed.");
            return;
        }

        var now = _dateTimeProvider.UtcNow;

        var catProgramming = Category.Create(
            "Programación",
            "programacion",
            "Fundamentos de programación, lógica algorítmica y desarrollo backend.",
            "</>",
            now,
            LearningSeedIds.CategoryProgrammingId);

        var catAi = Category.Create(
            "Inteligencia Artificial",
            "inteligencia-artificial",
            "Ingeniería de prompts, agentes conversacionales y evaluación asistida por IA.",
            "AI",
            now,
            LearningSeedIds.CategoryAiId);

        var catDatabases = Category.Create(
            "Bases de Datos",
            "bases-de-datos",
            "Modelado relacional 3FN, PostgreSQL, índices y migraciones seguras.",
            "DB",
            now,
            LearningSeedIds.CategoryDatabasesId);

        await _context.Categories.AddRangeAsync([catProgramming, catAi, catDatabases], cancellationToken);

        // Course 1: Fundamentos de programación (Gratis, Published)
        var courseFundamentals = Course.CreateDraft(
            catProgramming.Id,
            LearningSeedIds.DemoTeacherId,
            "Fundamentos de programación",
            "fundamentos-de-programacion",
            "Aprende las bases de variables, tipos de datos, condicionales y ciclos con ejemplos guiados y práctica activa.",
            "Inicial",
            "Manejo básico de computador e internet. No requiere experiencia previa programando.",
            "</>",
            CourseAccessTier.Gratis,
            now,
            LearningSeedIds.CourseFundamentalsId,
            raiseEvent: false);

        var modFund = Module.Create(
            courseFundamentals.Id,
            "Bloque 1: Estructuras esenciales",
            "Domina el almacenamiento de datos y el control de flujo básico en cualquier lenguaje.",
            1,
            ModuleMethodologyTemplate.Create(
                learningObjective: "Aplicar variables, condicionales y ciclos para resolver problemas básicos de programación.",
                theorySummary: "Una variable almacena datos en memoria, las condicionales bifurcan la ejecución y los ciclos repiten instrucciones.",
                doubtsGuidance: "Responder usando analogías concretas y pequeños fragmentos en pseudocódigo o C# sin entregar la solución completa del reto.",
                selfExplanationPrompt: "Explica con tus propias palabras la diferencia entre una condición if/else y un ciclo while usando un ejemplo cotidiano.",
                challengeStatement: "Escribe un algoritmo que reciba 5 notas entre 0 y 100, calcule el promedio y muestre si el estudiante aprueba (>= 70).",
                evaluationRubric: "1) Declara variables adecuadas (25%). 2) Usa un ciclo para leer las notas (35%). 3) Evalúa la condición de aprobación correctamente (40%).",
                feedbackGuidelines: "Señalar primero aciertos de sintaxis/lógica, luego errores en casos límite (0, 70, 100) y sugerir el siguiente intento.",
                advancementCriteria: "Completar las 3 lecciones, enviar explicación propia aprobada y superar el reto con >= 70% en la rúbrica."),
            now,
            LearningSeedIds.ModuleFundamentals1Id);

        var lFund1 = Lesson.Create(
            modFund.Id,
            "Variables y tipos de datos",
            "Identificar tipos primitivos y declarar variables con nombres descriptivos.",
            "Una variable es un espacio con nombre en memoria que almacena un valor que puede cambiar durante la ejecución del programa. Elegir el tipo adecuado (entero, decimal, texto, booleano) evita errores y mejora la claridad.",
            "int edad = 21;\nstring nombre = \"Daniel\";\nbool esActivo = true;",
            "csharp",
            15,
            1,
            now,
            LearningSeedIds.LessonFundamentalsVariablesId);

        lFund1.AddResource(Resource.Create(
            lFund1.Id,
            "Guía rápida de tipos en C#",
            ResourceType.Text,
            "Usa int para conteos, decimal para dinero (COP), string para texto y bool para estados verdadero/falso.",
            null,
            1,
            now));

        lFund1.AddResource(Resource.Create(
            lFund1.Id,
            "Documentación oficial de tipos en .NET",
            ResourceType.Link,
            null,
            "https://learn.microsoft.com/es-es/dotnet/csharp/language-reference/builtin-types/built-in-types",
            2,
            now));

        var lFund2 = Lesson.Create(
            modFund.Id,
            "Condicionales",
            "Tomar decisiones en tiempo de ejecución evaluando expresiones booleanas.",
            "Una estructura condicional permite elegir entre dos o más caminos según se cumpla una condición lógica. Combina operadores relacionales (>, <, ==) y lógicos (&&, ||, !).",
            "if (nota >= 70)\n{\n    Console.WriteLine(\"Aprobado\");\n}\nelse\n{\n    Console.WriteLine(\"Reforzar contenido\");\n}",
            "csharp",
            20,
            2,
            now,
            LearningSeedIds.LessonFundamentalsConditionalsId);

        var lFund3 = Lesson.Create(
            modFund.Id,
            "Ciclos",
            "Automatizar tareas repetitivas con bucles for y while evitando ciclos infinitos.",
            "Un ciclo repite un bloque de instrucciones mientras una condición permanezca verdadera. Siempre garantiza una condición de parada clara.",
            "for (int i = 1; i <= 5; i++)\n{\n    Console.WriteLine($\"Iteración {i}\");\n}",
            "csharp",
            20,
            3,
            now,
            LearningSeedIds.LessonFundamentalsLoopsId);

        modFund.AddLesson(lFund1);
        modFund.AddLesson(lFund2);
        modFund.AddLesson(lFund3);
        courseFundamentals.AddModule(modFund);
        courseFundamentals.Publish(LearningSeedIds.DemoAdminId, now, raiseEvent: false);

        // Course 2: Lógica de programación y algoritmos (Gratis, Published — primary MVP demo course)
        var courseLogic = Course.CreateDraft(
            catProgramming.Id,
            LearningSeedIds.DemoTeacherId,
            "Lógica de programación y algoritmos",
            "logica-de-programacion-y-algoritmos",
            "Curso demostrativo completo de SkillPath AI: diseña algoritmos paso a paso, escribe pseudocódigo estructurado y descompón problemas complejos.",
            "Inicial",
            "Pensamiento matemático básico y lectura comprensiva. No requiere conocer ningún lenguaje de programación.",
            "{ }",
            CourseAccessTier.Gratis,
            now,
            LearningSeedIds.CourseLogicId,
            raiseEvent: false);

        var modLogic1 = Module.Create(
            courseLogic.Id,
            "Módulo 1: Pensamiento algorítmico y pseudocódigo",
            "Aprende a formular secuencias ordenadas y expresables en lenguaje estructurado.",
            1,
            ModuleMethodologyTemplate.Create(
                learningObjective: "Construir algoritmos finitos y sin ambigüedad utilizando pseudocódigo estructurado.",
                theorySummary: "Un algoritmo es una secuencia finita, ordenada y precisa de pasos que transforma entradas en salidas esperadas.",
                doubtsGuidance: "Guiar al estudiante mediante preguntas socráticas para identificar entradas, proceso y salidas.",
                selfExplanationPrompt: "Describe con tus propias palabras qué hace que un algoritmo sea correcto y finito, dando un ejemplo fuera de la programación.",
                challengeStatement: "Diseña el pseudocódigo para calcular el valor total de un carrito con descuento del 10% cuando la compra supere $100.000 COP.",
                evaluationRubric: "1) Define entradas y salidas (30%). 2) Aplica la condición de descuento correctamente (40%). 3) Termina con salida clara y casos límite cubiertos (30%).",
                feedbackGuidelines: "Destacar claridad de pasos, detectar ambigüedades en la condición de frontera ($100.000) y proponer mejora incremental.",
                advancementCriteria: "Ver lecciones del módulo, aprobar comprobación de comprensión y alcanzar >= 75% en el reto práctico."),
            now,
            LearningSeedIds.ModuleLogic1Id);

        var lLogic1 = Lesson.Create(
            modLogic1.Id,
            "Algoritmos",
            "Definir las propiedades de precisión, finitud y determinismo de un algoritmo.",
            "Un algoritmo es una secuencia ordenada y finita de pasos que resuelve un problema específico. Antes de escribir código, identifica claramente las entradas, transformaciones y salidas esperadas.",
            "// Entrada: base, altura\n// Proceso: area = (base * altura) / 2\n// Salida: area",
            "text",
            15,
            1,
            now,
            LearningSeedIds.LessonLogicAlgorithmsId);

        lLogic1.AddResource(Resource.Create(
            lLogic1.Id,
            "Plantilla Entrada-Proceso-Salida",
            ResourceType.Code,
            "ENTRADA: precioUnitario, cantidad\nPROCESO: subtotal = precioUnitario * cantidad\nSALIDA: subtotal",
            null,
            1,
            now));

        var lLogic2 = Lesson.Create(
            modLogic1.Id,
            "Pseudocódigo",
            "Expresar lógica independiente del lenguaje usando convenciones legibles.",
            "El pseudocódigo representa una solución algorítmica en lenguaje estructurado cercano al idioma natural, facilitando validar la lógica antes de traducirla a C# o TypeScript.",
            "INICIO\n  LEER totalCompra\n  SI totalCompra > 100000 ENTONCES\n    totalFinal <- totalCompra * 0.90\n  SINO\n    totalFinal <- totalCompra\n  FIN_SI\n  ESCRIBIR totalFinal\nFIN",
            "text",
            20,
            2,
            now,
            LearningSeedIds.LessonLogicPseudocodeId);

        modLogic1.AddLesson(lLogic1);
        modLogic1.AddLesson(lLogic2);

        var modLogic2 = Module.Create(
            courseLogic.Id,
            "Módulo 2: Descomposición de problemas",
            "Divide problemas complejos en subproblemas manejables y verificables.",
            2,
            ModuleMethodologyTemplate.Create(
                learningObjective: "Descomponer un problema complejo en subrutinas pequeñas con responsabilidades claras.",
                theorySummary: "La descomposición reduce la complejidad cognitiva, facilita pruebas independientes y favorece la reutilización.",
                doubtsGuidance: "Ayudar a identificar responsabilidades separadas sin reescribir el diseño completo del alumno.",
                selfExplanationPrompt: "Explica por qué dividir un problema grande en funciones pequeñas facilita encontrar errores.",
                challengeStatement: "Divide en 3 subprocesos el cálculo de nómina mensual: validación de horas, cálculo de deducciones y generación de resumen.",
                evaluationRubric: "1) Separación clara en 3 subprocesos (40%). 2) Contratos de entrada/salida entre subprocesos (35%). 3) Manejo de datos inválidos (25%).",
                feedbackGuidelines: "Evaluar cohesión de cada subproceso y señalar acoplamientos innecesarios.",
                advancementCriteria: "Completar lección de resolución de problemas y aprobar reto con >= 75%."),
            now,
            LearningSeedIds.ModuleLogic2Id);

        var lLogic3 = Lesson.Create(
            modLogic2.Id,
            "Resolución de problemas",
            "Aplicar la estrategia divide y vencerás a escenarios reales de software.",
            "Divide un problema en partes pequeñas, resuelve cada subproblema de forma independiente y verifica cómo se integran sus resultados para formar la solución global.",
            "static decimal CalcularDescuento(decimal subtotal) => subtotal > 100_000m ? subtotal * 0.10m : 0m;",
            "csharp",
            25,
            1,
            now,
            LearningSeedIds.LessonLogicProblemsId);

        modLogic2.AddLesson(lLogic3);

        courseLogic.AddModule(modLogic1);
        courseLogic.AddModule(modLogic2);
        courseLogic.Publish(LearningSeedIds.DemoAdminId, now, raiseEvent: false);

        // Course 3: Ingeniería de prompts (Premium, Published)
        var coursePrompts = Course.CreateDraft(
            catAi.Id,
            LearningSeedIds.DemoTeacherId,
            "Ingeniería de prompts",
            "ingenieria-de-prompts",
            "Diseña instrucciones precisas, contextos controlados y criterios de evaluación verificables para sistemas con modelos de lenguaje.",
            "Intermedio",
            "Conocimientos básicos de lógica de programación y experiencia general interactuando con modelos de lenguaje (LLM).",
            "AI",
            CourseAccessTier.Premium,
            now,
            LearningSeedIds.CoursePromptEngineeringId,
            raiseEvent: false);

        var modPrompts = Module.Create(
            coursePrompts.Id,
            "Módulo 1: Diseño profesional de prompts",
            "Estructura prompts confiables con rol, contexto, restricciones y criterios verificables.",
            1,
            ModuleMethodologyTemplate.Create(
                learningObjective: "Construir prompts estructurados y reproducibles con criterios de aceptación medibles.",
                theorySummary: "Un prompt efectivo define rol, tarea específica, contexto autorizado, formato de salida y límites de seguridad.",
                doubtsGuidance: "Explicar cómo prevenir alucinaciones y separar datos del usuario de instrucciones del sistema.",
                selfExplanationPrompt: "Explica por qué separar datos de entrada de las instrucciones del sistema protege frente a prompt injection.",
                challengeStatement: "Redacta un prompt de sistema para un tutor de SQL que responda en formato JSON con explicación, ejemplo y pista sin resolver el examen.",
                evaluationRubric: "1) Rol y límites explícitos (35%). 2) Formato de salida verificable (35%). 3) Prevención de entrega directa de respuestas (30%).",
                feedbackGuidelines: "Indicar ambigüedades en las instrucciones y proponer ejemplos few-shot cuando falte precisión.",
                advancementCriteria: "Completar las 3 lecciones Premium y superar la evaluación formativa con >= 80%."),
            now,
            LearningSeedIds.ModulePrompts1Id);

        var lPrompt1 = Lesson.Create(
            modPrompts.Id,
            "Instrucciones claras",
            "Formular objetivos sin ambigüedad y restricciones explícitas para un LLM.",
            "Un prompt orienta la respuesta de un modelo de IA. Instrucciones específicas, verbos de acción concretos y restricciones de formato reducen drásticamente respuestas inconsistentes.",
            "Rol: Tutor de programación.\nTarea: Explica qué es una clave primaria.\nRestricción: Máximo 3 líneas y un ejemplo en PostgreSQL.",
            "text",
            15,
            1,
            now,
            LearningSeedIds.LessonPromptsInstructionsId);

        var lPrompt2 = Lesson.Create(
            modPrompts.Id,
            "Roles y contexto",
            "Delimitar el conocimiento autorizado y el tono del agente.",
            "El contexto delimita la tarea y evita que el agente invente datos fuera del curso. Siempre inyecta únicamente el contenido autorizado de la lección actual.",
            "Contexto autorizado: <leccion>...</leccion>\nResponde únicamente usando el contexto autorizado.",
            "text",
            20,
            2,
            now,
            LearningSeedIds.LessonPromptsContextId);

        var lPrompt3 = Lesson.Create(
            modPrompts.Id,
            "Criterios de aceptación",
            "Validar automáticamente la calidad de salidas generadas por IA.",
            "Los criterios de aceptación permiten verificar si el resultado cumple las reglas del negocio, el esquema JSON esperado y las restricciones pedagógicas.",
            "{\n  \"strengths\": [\"Identifica correctamente el índice único\"],\n  \"improvements\": [\"Agregar verificación de nulos\"],\n  \"nextSteps\": [\"Probar un caso límite\"]\n}",
            "json",
            20,
            3,
            now,
            LearningSeedIds.LessonPromptsCriteriaId);

        modPrompts.AddLesson(lPrompt1);
        modPrompts.AddLesson(lPrompt2);
        modPrompts.AddLesson(lPrompt3);
        coursePrompts.AddModule(modPrompts);
        coursePrompts.Publish(LearningSeedIds.DemoAdminId, now, raiseEvent: false);

        // Course 4: Draft course (must NOT appear in public catalog until Admin publishes)
        var courseDraft = Course.CreateDraft(
            catProgramming.Id,
            LearningSeedIds.DemoTeacherId,
            "Arquitectura Limpia con .NET",
            "arquitectura-limpia-con-dotnet",
            "Curso en borrador para validar que los borradores permanecen ocultos del catálogo público hasta aprobación administrativa.",
            "Avanzado",
            "Experiencia previa con C#, ASP.NET Core Web API, Entity Framework Core y PostgreSQL.",
            "CA",
            CourseAccessTier.Gratis,
            now,
            LearningSeedIds.CourseCleanArchDraftId,
            raiseEvent: false);

        await _context.Courses.AddRangeAsync([courseFundamentals, courseLogic, coursePrompts, courseDraft], cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Seeded Learning schema with 3 categories and 4 demo courses (3 published, 1 draft).");
    }
}
