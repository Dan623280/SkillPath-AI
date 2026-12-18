using System.Text.Json.Nodes;
using Learning.Application.DTOs;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Learning.API.OpenApi;

public sealed class OpenApiDocumentOrderFilter : IDocumentFilter
{
    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        swaggerDoc.Tags = new HashSet<OpenApiTag>
        {
            CreateOrderedTag(
                "Categories",
                "1. Active technology categories for catalog filtering",
                ["01_GetCategories"]),
            CreateOrderedTag(
                "Courses",
                "2. Course catalog, details, draft editor, admin publication, modules, enrollment, and inter-service contracts (Assessment & Tutors)",
                [
                    "02_GetCourses",
                    "03_GetCourseById",
                    "04_CreateCourse",
                    "05_UpdateCourse",
                    "06_PublishCourse",
                    "07_AddModule",
                    "08_EnrollInCourse",
                    "09_CheckCourseAccess",
                    "10_GetTutorCourseContext"
                ]),
            CreateOrderedTag(
                "Modules",
                "3. Module editing, ordering, methodology template, and lesson authoring",
                ["11_UpdateModule", "12_AddLesson"]),
            CreateOrderedTag(
                "Lessons",
                "4. Authorized lesson content (Frontend, Assessment, Tutors), lesson editing/ordering, and resource authoring",
                ["13_GetAuthorizedLesson", "14_UpdateLesson", "15_AddResource"]),
            CreateOrderedTag(
                "Resources",
                "5. Educational resource editing and ordering (Text, Code, Link)",
                ["16_UpdateResource"]),
            CreateOrderedTag(
                "Enrollments",
                "6. Authenticated student enrolled courses",
                ["17_GetMyEnrollments"]),
            CreateOrderedTag(
                "InternalSupport",
                "7. Authorized idempotent catalog repair action for Support.API (RB-07)",
                ["18_ReindexCourseCatalog"])
        };
    }

    private static OpenApiTag CreateOrderedTag(string name, string description, string[] operationIds)
    {
        var orderArray = new JsonArray();
        foreach (var id in operationIds)
        {
            orderArray.Add(id);
        }

        return new OpenApiTag
        {
            Name = name,
            Description = description,
            Extensions = new Dictionary<string, IOpenApiExtension>
            {
                ["x-scalar-order"] = new JsonNodeExtension(orderArray)
            }
        };
    }
}

public sealed class OpenApiRequestExamplesFilter : ISchemaFilter
{
    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema concreteSchema)
            return;

        if (context.Type == typeof(CreateCourseRequestDto) || context.Type == typeof(UpdateCourseRequestDto))
        {
            concreteSchema.Examples =
            [
                new JsonObject
                {
                    ["categoryId"] = "a1000000-0000-0000-0000-000000000001",
                    ["title"] = "C# y Arquitectura Limpia desde Cero",
                    ["slug"] = "csharp-arquitectura-limpia",
                    ["description"] = "Aprende a diseñar APIs REST en .NET 10 aplicando Clean Architecture y PostgreSQL.",
                    ["level"] = "Intermedio",
                    ["requirements"] = "Conocimientos básicos de programación orientada a objetos y SQL.",
                    ["icon"] = "C#",
                    ["accessTier"] = "Gratis"
                }
            ];
        }
        else if (context.Type == typeof(CreateModuleRequestDto) || context.Type == typeof(UpdateModuleRequestDto))
        {
            concreteSchema.Examples =
            [
                new JsonObject
                {
                    ["title"] = "Módulo 1: Fundamentos del dominio",
                    ["description"] = "Entidades ricas, objetos de valor y reglas invariantes sin acoplamiento.",
                    ["orderIndex"] = 1,
                    ["methodology"] = new JsonObject
                    {
                        ["learningObjective"] = "Modelar entidades y reglas de negocio en C# puro.",
                        ["theorySummary"] = "El dominio concentra invariantes sin dependencias de infraestructura.",
                        ["doubtsGuidance"] = "Explicar con ejemplos de validación en constructores y métodos de fábrica.",
                        ["selfExplanationPrompt"] = "Explica con tus palabras por qué Domain no debe referenciar EF Core.",
                        ["challengeStatement"] = "Crea un Value Object EmailAddress con normalización y validación.",
                        ["evaluationRubric"] = "Inmutabilidad (30%), igualdad estructural (35%), validación (35%).",
                        ["feedbackGuidelines"] = "Resaltar encapsulación y sugerir pruebas unitarias de casos borde.",
                        ["advancementCriteria"] = "Completar lecciones y aprobar el reto con >= 75%."
                    }
                }
            ];
        }
        else if (context.Type == typeof(CreateLessonRequestDto) || context.Type == typeof(UpdateLessonRequestDto))
        {
            concreteSchema.Examples =
            [
                new JsonObject
                {
                    ["title"] = "Invariantes y Value Objects",
                    ["learningObjective"] = "Construir objetos de valor inmutables que impidan estados inválidos.",
                    ["theoryContent"] = "Un Value Object representa un concepto del dominio definido por sus atributos y no por un ID.",
                    ["codeExample"] = "var slug = Slug.Create(\"Lógica de Programación\");",
                    ["codeLanguage"] = "csharp",
                    ["estimatedMinutes"] = 20,
                    ["orderIndex"] = 1
                }
            ];
        }
        else if (context.Type == typeof(CreateResourceRequestDto) || context.Type == typeof(UpdateResourceRequestDto))
        {
            concreteSchema.Examples =
            [
                new JsonObject
                {
                    ["title"] = "Documentación oficial de .NET 10",
                    ["type"] = "Link",
                    ["url"] = "https://learn.microsoft.com/dotnet/",
                    ["orderIndex"] = 1
                }
            ];
        }
        else if (context.Type == typeof(CatalogReindexRequestDto))
        {
            concreteSchema.Examples =
            [
                new JsonObject
                {
                    ["approvalId"] = "APR-2026-0001",
                    ["ticketId"] = "SUP-2026-001",
                    ["reason"] = "Reconstruir índice de catálogo tras aprobación del administrador (RB-07)."
                }
            ];
        }
    }
}
