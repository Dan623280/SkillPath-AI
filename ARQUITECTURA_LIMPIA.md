# SkillPath AI — `Learning.API`: Arquitectura Limpia (Clean Architecture) & Guía Exhaustiva de Componentes y Paquetes NuGet

> **Autor:** José Díaz  
> **Módulo:** 03 — `Learning.API` (Cursos y contenido educativo) · Rama `feature/api-courses` → PR a `develop`  
> **Puerto:** `5003` · **Esquema PostgreSQL:** `learning` (`learning."__EFMigrationsHistory"`)  
> **Plataforma:** .NET 10 / C# 13 / ASP.NET Core Web API / PostgreSQL 16 Alpine  
> **Patrón Arquitectónico:** Clean Architecture (Robert C. Martin / Onion Architecture) + Domain-Driven Design (DDD) Táctico + Principios SOLID

---

## 1. Introducción y Filosofía Arquitectónica

**`Learning.API`** es el microservicio de **Cursos y Contenido Educativo** de **SkillPath AI**, diseñado para operar de forma independiente dentro de la arquitectura de 6 APIs compartiendo una base de datos PostgreSQL con aislamiento estricto por esquema (`learning`). Implementa **Arquitectura Limpia (Clean Architecture)** estricta, desacoplando completamente las invariantes pedagógicas y de negocio (`RB-01`, `RB-02`, `RB-03`, `RB-07`, `RB-09`, `RB-11`, `RB-12`) de los detalles técnicos (PostgreSQL, Entity Framework Core, HTTP, OpenAPI y clientes hacia `Identity.API` y `Billing.API`).

### La Regla de Dependencia (The Dependency Rule)

Todas las dependencias en el código fuente apuntan **estrictamente hacia adentro**. Las capas internas no conocen nada sobre las capas externas:

```
                  ┌──────────────────────────────────────────────┐
                  │                Learning.API                  │
                  │  (Controllers, JWT, Scoped Auth, OpenAPI)    │
                  │       ┌──────────────────────────────┐       │
                  │       │   Learning.Infrastructure    │       │
                  │       │ (EF Core schema `learning`,  │       │
                  │       │  Repos, UoW, Identity/Billing│       │
                  │       │  HTTP Clients fail-closed)   │       │
                  │       │       ┌──────────────┐       │       │
                  │       │       │  Learning.   │       │       │
                  │       │       │ Application  │       │       │
                  │       │       │ (Use Cases,  │       │       │
                  │       │       │  DTOs, Val.) │       │       │
                  │       │       │       ┌──────────────┐       │
                  │       │       │       │  Learning.   │       │
                  │       │       │       │    Domain    │       │
                  │       │       │       │  (Entidades, │       │
                  │       │       │       │  Invariantes)│       │
                  │       │       │       └──────────────┘       │
                  │       │       └──────────────┘       │       │
                  │       └──────────────────────────────┘       │
                  └──────────────────────────────────────────────┘
                               Dirección de Dependencia:
                       Capas Externas ───► Capas Internas
```

### Inversión de Dependencias (DIP)

- **`Learning.Domain`** define las abstracciones puras de persistencia y dominio (`IRepository<T>`, `ICategoryRepository`, `ICourseRepository`, `IModuleRepository`, `ILessonRepository`, `IEnrollmentRepository`, `IUnitOfWork`, `IDateTimeProvider`, `IDomainEventDispatcher`).
- **`Learning.Application`** define puertos de entrada (`ICategoryService`, `ICourseService`, `ICurriculumService`, `IEnrollmentService`) y puertos salientes hacia microservicios externos (`IIdentityServiceClient`, `IBillingServiceClient`).
- **`Learning.Infrastructure`** implementa todos los adaptadores tecnológicos y la persistencia en el esquema `learning`.
- **`Learning.API`** actúa exclusivamente como capa de presentación HTTP REST y raíz de composición (*Composition Root* en `Program.cs`).

---

## 2. Diagramas Arquitectónicos

### 2.1. Estructura de Capas y Dependencias entre Proyectos

```mermaid
graph TD
    classDef domain fill:#dbeafe,stroke:#1d4ed8,stroke-width:2px,color:#1e3a8a;
    classDef app fill:#fef3c7,stroke:#b45309,stroke-width:2px,color:#78350f;
    classDef infra fill:#dcfce7,stroke:#15803d,stroke-width:2px,color:#14532d;
    classDef api fill:#f3e8ff,stroke:#7e22ce,stroke-width:2px,color:#581c87;
    classDef tests fill:#ffe4e6,stroke:#be123c,stroke-width:2px,color:#881337;

    API["Learning.API<br/>Presentación HTTP REST · Puerto 5003"]:::api
    INFRA["Learning.Infrastructure<br/>EF Core (schema learning) y Clientes HTTP"]:::infra
    APP["Learning.Application<br/>Casos de Uso, DTOs, FluentValidation"]:::app
    DOM["Learning.Domain<br/>Núcleo Puro · 0 paquetes NuGet"]:::domain
    TESTS["Learning.Tests<br/>Suite 83 Tests Automatizados"]:::tests

    API -->|Depende de| APP
    API -->|Depende de| INFRA
    INFRA -->|Depende de| DOM
    INFRA -->|Depende de| APP
    APP -->|Depende de| DOM
    TESTS -.->|Prueba| DOM
    TESTS -.->|Prueba| APP
    TESTS -.->|Prueba| INFRA
    TESTS -.->|Prueba| API
```

> [!NOTE]
> `Learning.Domain` tiene **0 dependencias externas** (`0 ProjectReferences` y `0 PackageReferences`). Es C# puro reutilizable y testeable en milisegundos sin infraestructura.

---

### 2.2. Ciclo de Vida de una Petición (Request Lifecycle — Acceso a Lección Premium `RB-01` & `RB-09`)

```mermaid
sequenceDiagram
    autonumber
    actor Cliente as Frontend Angular / Assessment / Tutors
    participant API as Learning.API (LessonsController + JWT)
    participant App as Learning.Application (CurriculumService)
    participant IdAPI as Identity.API (:5001)
    participant BillAPI as Billing.API (:5002)
    participant Infra as Learning.Infrastructure (EF Core Repos)
    participant DB as PostgreSQL 16 (schema learning)
    participant Ex as GlobalExceptionHandler (RFC 7807)

    Cliente->>API: GET /api/lessons/{id} (Authorization: Bearer JWT)
    API->>API: Valida firma RS256/HS256, iss, aud, exp y role
    API->>App: GetAuthorizedLessonAsync(lessonId, actor)
    App->>IdAPI: GET /api/users/{userId}/status (propaga Bearer)
    alt Cuenta inactiva o Identity caído
        IdAPI-->>App: isActive=false o fallo de red
        App-->>Ex: ForbiddenAccessException (403) / ExternalServiceUnavailableException (503)
        Ex-->>Cliente: 403 / 503 application/problem+json (traceId)
    else Cuenta activa
        App->>Infra: ILessonRepository.GetByIdWithFullContextAsync(lessonId)
        Infra->>DB: SELECT lesson + module + course + resources (schema learning)
        DB-->>Infra: Grafo completo de lección
        App->>Infra: IEnrollmentRepository.HasActiveEnrollmentAsync(userId, courseId)
        Infra->>DB: SELECT EXISTS enrollment active
        DB-->>Infra: true
        alt Curso es Premium
            App->>BillAPI: GET /api/subscriptions/access (propaga Bearer)
            BillAPI-->>App: { userId, plan, hasPremium }
            alt hasPremium == false
                App-->>Ex: ForbiddenAccessException (403 RB-01; conserva inscripción)
                Ex-->>Cliente: 403 Forbidden (RFC 7807)
            end
        end
        App-->>API: LessonContentResponseDto (teoría, código, recursos y plantilla RB-12)
        API-->>Cliente: 200 OK (JSON camelCase)
    end
```

---

## 3. Inventario y Mapeo de Paquetes NuGet por Proyecto y Capa

### 3.1. Tabla General de Paquetes NuGet

| Capa / Proyecto | Paquete NuGet | Versión | Archivo(s) donde se ubica / consume | Propósito en la Arquitectura |
| :--- | :--- | :--- | :--- | :--- |
| **Learning.Domain** | *(Ninguno — 0 paquetes)* | — | `Learning.Domain.csproj` | Núcleo de negocio en C# puro sin acoplamiento a frameworks ni ORMs. |
| **Learning.Application** | `FluentValidation` | `11.11.0` | `Validators/CourseAndCategoryValidators.cs`<br/>`Validators/CurriculumValidators.cs` | Validación declarativa de contratos de entrada (DTOs, longitudes, URLs, orden). |
| **Learning.Application** | `FluentValidation.DependencyInjectionExtensions` | `11.11.0` | `DependencyInjection.cs` | Registro automático de validadores en el contenedor IoC. |
| **Learning.Application** | `Microsoft.Extensions.DependencyInjection.Abstractions` | `10.0.12` | `DependencyInjection.cs` | Abstracción `IServiceCollection` sin acoplarse al runtime web. |
| **Learning.Infrastructure** | `Npgsql.EntityFrameworkCore.PostgreSQL` | `10.0.3` | `DependencyInjection.cs`<br/>`Persistence/LearningDbContext.cs`<br/>`Persistence/LearningDbContextFactory.cs` | Proveedor EF Core 10 nativo para PostgreSQL (esquema `learning`, `timestamptz`, `uuid`). |
| **Learning.Infrastructure** | `Microsoft.EntityFrameworkCore` | `10.0.12` | `Persistence/*` | Motor ORM, `DbContext`, Fluent API y rastreo de cambios. |
| **Learning.Infrastructure** | `Microsoft.EntityFrameworkCore.Relational` | `10.0.12` | `Persistence/Configurations/*`<br/>`Persistence/Migrations/*` | Mapeo relacional explícito (`ToTable`, `HasDefaultSchema`, `HasColumnName`, transacciones). |
| **Learning.Infrastructure** | `Microsoft.EntityFrameworkCore.Tools` | `10.0.12` | `Learning.Infrastructure.csproj` | Soporte CLI para migraciones Code-First (`dotnet ef migrations`). |
| **Learning.Infrastructure** | `Microsoft.Extensions.Http` | `10.0.12` | `DependencyInjection.cs`<br/>`Services/ExternalHttpClients.cs` | `IHttpClientFactory` tipado con timeouts configurables para `Identity.API` y `Billing.API`. |
| **Learning.Infrastructure** | `Microsoft.Extensions.Configuration.Abstractions` | `10.0.12` | `DependencyInjection.cs` | Lectura de `ConnectionStrings` y secciones de configuración. |
| **Learning.Infrastructure** | `Microsoft.Extensions.DependencyInjection.Abstractions` | `10.0.12` | `DependencyInjection.cs` | Registro de repositorios, `UnitOfWork`, seeder y clientes externos. |
| **Learning.Infrastructure** | `Microsoft.Extensions.Options.ConfigurationExtensions` | `10.0.12` | `DependencyInjection.cs`<br/>`Configuration/ExternalServicesSettings.cs` | Patrón Options fuertemente tipado (`IOptions<ExternalServicesSettings>`). |
| **Learning.API** | `Microsoft.AspNetCore.Authentication.JwtBearer` | `10.0.12` | `Security/JwtConfiguration.cs`<br/>`Program.cs` | Validación local de JWT emitido por `Identity.API` (RS256 PEM / HS256). |
| **Learning.API** | `Microsoft.AspNetCore.OpenApi` | `10.0.12` | `Program.cs` | Soporte OpenAPI v3 nativo de ASP.NET Core 10. |
| **Learning.API** | `Microsoft.Bcl.Cryptography` | `10.0.16` | `Security/JwtConfiguration.cs` | Soporte criptográfico RSA/PEM en validación de claves públicas. |
| **Learning.API** | `Swashbuckle.AspNetCore` | `10.2.3` | `Program.cs`<br/>`OpenApi/OpenApiConfiguration.cs` | Interfaz Swagger UI (`/swagger`) con ejemplos JSON y orden cronológico de operaciones. |
| **Learning.API** | `Scalar.AspNetCore` | `2.17.13` | `Program.cs` | Referencia interactiva moderna en `/scalar/v1`. |
| **Learning.API** | `Microsoft.EntityFrameworkCore.Design` | `10.0.12` | `Learning.API.csproj` | Descubrimiento del host de arranque para `dotnet ef`. |
| **Learning.Tests** | `xunit` | `2.9.3` | Todas las suites en `tests/Learning.Tests/` | Framework de ejecución de pruebas unitarias (`[Fact]`, `[Theory]`). |
| **Learning.Tests** | `xunit.runner.visualstudio` | `3.1.4` | `Learning.Tests.csproj` | Adaptador de pruebas para CLI, Rider y Visual Studio. |
| **Learning.Tests** | `Moq` | `4.21.0` | `Application/*Tests.cs` | Simulación de repositorios, `IUnitOfWork`, reloj y clientes HTTP externos. |
| **Learning.Tests** | `Microsoft.NET.Test.Sdk` | `17.14.1` | `Learning.Tests.csproj` | Plataforma base de pruebas .NET. |
| **Learning.Tests** | `coverlet.collector` | `6.0.4` | `Learning.Tests.csproj` | Recolección de cobertura de código en CI/CD (`XPlat Code Coverage`). |

### 3.2. Justificación Arquitectónica de Ubicación

- **¿Por qué `Learning.Domain` tiene 0 paquetes NuGet?** Protege el modelo pedagógico y sus invariantes (`Course`, `ModuleMethodologyTemplate`, `Slug`, `ResourceUrl`) frente a cambios de ORM, motor SQL o framework HTTP.
- **¿Por qué `FluentValidation` está en `Application` y no en `Domain`?** `Application` valida forma y sintaxis de los DTOs de entrada; `Domain` garantiza invariantes de negocio (propiedad `RB-02`, publicación `RB-03`, metodología completa `RB-12`, integridad de cursos publicados).
- **¿Por qué `Npgsql` y `HttpClient` viven exclusivamente en `Infrastructure`?** Son detalles de I/O. Si mañana se cambia el protocolo hacia `Billing.API` (por ejemplo gRPC o caché distribuida), `Domain` y `Application` no requieren modificaciones.
- **¿Por qué `JwtBearer`, `Swashbuckle` y `Scalar` están en `Learning.API`?** Son mecanismos estrictos del transporte HTTP y documentación de contratos externos.

---

## 4. Desglose Exhaustivo de Carpetas y Archivos

### 4.1. Raíz del Repositorio e Infraestructura DevOps

| Carpeta / Archivo | Tipo | Responsabilidad y Justificación Arquitectónica |
| :--- | :--- | :--- |
| **`Learning.sln`** | Archivo | Solución clásica de .NET 10 que agrupa los 5 proyectos (`Domain`, `Application`, `Infrastructure`, `API`, `Tests`) en carpetas lógicas `src/` y `tests/`. |
| **`Dockerfile`** | Archivo | Compilación multi-etapa (`sdk:10.0` → `aspnet:10.0`), expone puerto `5003` y ejecuta como usuario sin privilegios (`USER app`). |
| **`docker-compose.yml`** | Archivo | Orquestación local con PostgreSQL 16 Alpine (`pg_isready` healthcheck) y `learning-api` en puerto `5003` con healthcheck HTTP sobre `/health`. |
| **`.github/workflows/ci-cd.yml`** | Archivo | Pipeline GitHub Actions: restaura, compila en `Release`, ejecuta la suite de 83 pruebas con cobertura `XPlat Code Coverage` y construye/publica imagen Docker en GHCR. |
| **`.env.example`** | Archivo | Plantilla de variables de entorno (PostgreSQL, JWT RS256/HS256, URLs de Identity/Billing y llaves internas separadas para Support y Tutors). |
| **`.gitignore` / `.dockerignore`** | Archivos | Exclusión de artefactos de compilación, secretos (`.env`, `*.pem`, `*.key`) y archivos locales de IDEs. |
| **`README.md`** | Archivo | Guía de arranque rápido, matriz completa de endpoints (`01`–`18`), contratos inter-servicio y UUIDs deterministas. |
| **`ARQUITECTURA_LIMPIA.md`** | Archivo | Este documento técnico exhaustivo de arquitectura. |
| **`docs/SUSTENTACION.md`** | Archivo | Guía de sustentación técnica, trazabilidad de las 5 Historias de Usuario y registro documentado del uso de IA. |

### 4.2. Capa 1: `src/Learning.Domain` (0 paquetes NuGet)

| Carpeta / Archivo | Responsabilidad |
| :--- | :--- |
| **`Common/Entity.cs`** | Clase base de entidades con igualdad por identidad (`Guid Id`). |
| **`Common/AggregateRoot.cs`** | Raíz de agregado con colección interna de `IDomainEvent`. |
| **`Common/ValueObject.cs`** | Clase base abstracta para objetos de valor inmutables con igualdad estructural. |
| **`Common/IDomainEvent.cs`** | Contrato marcador para eventos de dominio (`OccurredOnUtc`). |
| **`Common/UtcDateTime.cs`** | Normalizador estricto a `DateTimeKind.Utc` para compatibilidad con PostgreSQL `timestamptz`. |
| **`Entities/Category.cs`** | Aggregate Root de categorías tecnológicas (`Create`, `Update`, `Deactivate`). |
| **`Entities/Course.cs`** | Aggregate Root principal: `Requirements`, propiedad `RB-02` (`EnsureCanBeManagedBy`), ciclo de vida (`CreateDraft`, `UpdateDetails`, `Publish`), validación `RB-03` (`ValidatePublicationReadiness`), salvaguarda `RB-12` (`EnsureModuleMethodologyValidForStatus`) y reparación idempotente `RB-07` (`RebuildCatalogIndex`). |
| **`Entities/Module.cs`** | Entidad de módulo ordenado (`MaxOrderIndex = 10000`) con `ModuleMethodologyTemplate` y `Update`. |
| **`Entities/Lesson.cs`** | Entidad de lección ordenada con objetivo, teoría, ejemplo de código, lenguaje, duración y recursos (`Update`). |
| **`Entities/Resource.cs`** | Entidad de recurso educativo (`Text`, `Code`, `Link`) con `Create`, `Update` y `UpdatedAt`. |
| **`Entities/Enrollment.cs`** | Aggregate Root de inscripción única `(user_id, course_id)` con `Create`, `Revoke` y `StudentEnrolledEvent`. |
| **`ValueObjects/Slug.cs`** | Normalización URL-safe removiendo tildes y puntuación. |
| **`ValueObjects/ResourceUrl.cs`** | Validación estricta de esquemas `http://` y `https://` (bloquea `javascript:`, `data:`, `ftp:`). |
| **`ValueObjects/ModuleMethodologyTemplate.cs`** | Plantilla pedagógica reutilizable de 8 campos obligatorios (`RB-12`). |
| **`Enums/`** | `CourseAccessTier` (`Gratis`, `Premium`), `CourseStatus` (`Draft`, `Published`), `ResourceType` (`Text`, `Code`, `Link`), `EnrollmentStatus`, `RoleNames` (`Alumno`, `Profesor`, `Administrador`). |
| **`Errors/`** | `DomainError.cs` y `DomainErrors.cs` con catálogo desacoplado de códigos HTTP. |
| **`Events/DomainEvents.cs`** | `CourseCreatedEvent`, `CoursePublishedEvent`, `CourseCatalogReindexedEvent`, `StudentEnrolledEvent`. |
| **`Exceptions/`** | `DomainException.cs` y `DomainRuleExceptions.cs` (`BusinessRuleException`, `InvalidDomainValueException`, `CourseOwnershipException`, `DuplicateEnrollmentException`, `DuplicateOrderException`, `IncompleteCourseForPublicationException`). |
| **`Abstractions/`** | `CoreAbstractions.cs` (`IRepository<T>`, `IUnitOfWork` con `ExecuteInTransactionAsync`, `IDateTimeProvider`, `IDomainEventDispatcher`) y `RepositoryInterfaces.cs`. |

### 4.3. Capa 2: `src/Learning.Application`

| Carpeta / Archivo | Responsabilidad |
| :--- | :--- |
| **`DependencyInjection.cs`** | Registra validadores de `FluentValidation` y los 4 servicios de casos de uso. |
| **`DTOs/`** | `AuthContextDtos.cs`, `CategoryDtos.cs`, `CourseDtos.cs` (incluye `Requirements` y `TutorCourseContextDto`), `CurriculumDtos.cs` (incluye `UpdateResourceRequestDto`), `EnrollmentDtos.cs`. |
| **`Interfaces/`** | `ILearningServiceInterfaces.cs` (puertos de entrada) y `IExternalServiceClients.cs` (puertos salientes `IIdentityServiceClient`, `IBillingServiceClient`). |
| **`Services/CategoryService.cs`** | Consulta pública de categorías tecnológicas activas. |
| **`Services/CourseService.cs`** | Catálogo público (con soporte `includeDrafts=true` restringido a Profesor/Administrador), ciclo `Draft → Published`, contrato `GetTutorCourseContextAsync` para `Tutors.API` y reindexación `RB-07`. |
| **`Services/CurriculumService.cs`** | Creación, edición y ordenamiento de módulos, lecciones y recursos con orden único por padre, salvaguarda `RB-12` en cursos publicados y entrega autorizada de lecciones (`RB-01`). |
| **`Services/EnrollmentService.cs`** | Inscripción única, consulta de cursos inscritos (`GET /api/enrollments/me`) y contrato inter-servicio `GET /api/courses/{id}/access`. |
| **`Services/ApplicationServiceHelpers.cs`** | Validación uniforme con `FluentValidation`, verificación de cuenta activa (`RB-09`) y mapeos puros Entidad → DTO. |
| **`Validators/`** | `CourseAndCategoryValidators.cs` y `CurriculumValidators.cs` (reglas formales de todos los requests). |
| **`Exceptions/ApplicationExceptions.cs`** | `NotFoundException` (404), `ConflictException` (409), `ForbiddenAccessException` (403), `UnauthorizedException` (401), `ValidationException` (400), `ExternalServiceUnavailableException` (503). |

### 4.4. Capa 3: `src/Learning.Infrastructure`

| Carpeta / Archivo | Responsabilidad |
| :--- | :--- |
| **`DependencyInjection.cs`** | Configura `Npgsql` sobre esquema `learning` con tabla `learning."__EFMigrationsHistory"`, repositorios, `UnitOfWork`, seeder y clientes HTTP (con stubs estrictamente restringidos a `Development`). |
| **`Configuration/ExternalServicesSettings.cs`** | Options Pattern para `IdentityBaseUrl`, `BillingBaseUrl`, `TimeoutSeconds`, `IdentityInternalApiKey`, `InternalSupportApiKey` e `InternalTutorsApiKey`. |
| **`Persistence/LearningDbContext.cs`** | `DbContext` aislado en `modelBuilder.HasDefaultSchema("learning")` con auto-registro de configuraciones. |
| **`Persistence/LearningDbContextFactory.cs`** | Fábrica `IDesignTimeDbContextFactory<LearningDbContext>` para CLI `dotnet ef`. |
| **`Persistence/Configurations/`** | Mapeo Fluent API explícito en `snake_case` para las 6 tablas (`CategoryConfiguration`, `CourseConfiguration`, `ModuleConfiguration`, `LessonConfiguration`, `ResourceConfiguration`, `EnrollmentConfiguration`). Sin FKs hacia esquemas ajenos. |
| **`Persistence/Migrations/`** | Migración inicial `InitialLearningSchema` y snapshot del modelo del esquema `learning`. |
| **`Persistence/Repositories/`** | `GenericRepository.cs`, `LearningRepositories.cs` y `UnitOfWork.cs` (transacciones atómicas con estrategia de ejecución, traducción de `23505` a `409 Conflict` y despacho de eventos tras commit). |
| **`Persistence/Seeders/`** | `IDbSeeder.cs` y `LearningDbSeeder.cs` (crea esquema si no existe, aplica migraciones y siembra de forma idempotente 3 categorías y 4 cursos con UUIDs deterministas). |
| **`Services/`** | `ExternalHttpClients.cs` (`IdentityHttpClient` y `BillingHttpClient` con política fail-closed `503`), `DevelopmentStubClients.cs` y `InfrastructureCoreServices.cs`. |

### 4.5. Capa 4: `src/Learning.API`

| Carpeta / Archivo | Responsabilidad |
| :--- | :--- |
| **`Program.cs`** | Composition Root: DI, ProblemDetails, camelCase JSON, CORS, JWT, Swagger UI + Scalar, auto-migración/seeding, `/` y `/health`. |
| **`Controllers/`** | 7 controladores delgados con **18 endpoints** exactos: `CategoriesController`, `CoursesController`, `ModulesController`, `LessonsController`, `ResourcesController`, `EnrollmentsController`, `InternalSupportController`. |
| **`Security/JwtConfiguration.cs`** | Validación de tokens emitidos por `Identity.API` (RS256 PEM o HS256, `iss: skillpath-identity`, `aud: skillpath-api`, claims `sub` y `role`) con respuestas ProblemDetails en `401` y `403`. |
| **`Security/ClaimsPrincipalExtensions.cs`** | Extracción segura de `CurrentUserActor` desde claims validados (nunca desde el cuerpo JSON). |
| **`Security/InternalServiceAuthorization.cs`** | `InternalSupportAuthorizeAttribute` y `TutorsContractAuthorizeAttribute` con comparación en tiempo constante (`FixedTimeEquals`) y **aislamiento por alcance** (la llave de Tutors no sirve para Support ni viceversa). |
| **`Middleware/GlobalExceptionHandler.cs`** | Traductor centralizado `IExceptionHandler` a RFC 7807 `application/problem+json` con `traceId` sin exponer trazas ni secretos en `500`. |
| **`OpenApi/OpenApiConfiguration.cs`** | Ordenamiento formal de los 18 endpoints (`01` a `18`) y ejemplos JSON de solicitud para Swagger y Scalar. |
| **`Learning.API.http`** | Colección REST ejecutable para probar los flujos principales y contratos inter-servicio. |

### 4.6. Capa de Verificación: `tests/Learning.Tests` (**83 pruebas automatizadas**)

| Carpeta / Archivo | Cobertura |
| :--- | :--- |
| **`Domain/ValueObjectTests.cs`** | Normalización e igualdad estructural de `Slug`, validación segura de `ResourceUrl`, completitud de `ModuleMethodologyTemplate`. |
| **`Domain/CourseAndEnrollmentDomainTests.cs`** | `Requirements`, propiedad `RB-02`, publicación `RB-03`, `RB-12` en cursos publicados, reindexación idempotente `RB-07`, `Resource.Update`, `Enrollment` y `Category`. |
| **`Application/CategoryServiceTests.cs`** | Consulta pública de categorías activas. |
| **`Application/CourseServiceTests.cs`** | Creación de borradores con `Requirements`, protección de `TeacherId`, `RB-02`, `includeDrafts` restringido a Profesor/Admin, publicación `RB-03`, contrato `GetTutorCourseContextAsync` (servicio interno, bloqueo a borradores, control Premium), `RB-07` y `RB-09`. |
| **`Application/CurriculumAndAccessServiceTests.cs`** | Acceso autorizado a lecciones (`RB-01`, fail-closed `503`), salvaguarda `RB-12` en `UpdateModuleAsync`/`AddModuleAsync`, edición/orden de recursos y validación de propiedad `RB-02`. |
| **`Application/EnrollmentServiceTests.cs`** | Inscripción única, bloqueo de borradores, validación Premium (`RB-01`), conservación de inscripción tras cancelación (`RB-11`) y contrato `/access`. |
| **`Application/ValidatorTests.cs`** | Validación de `Requirements`, URLs inseguras en `Text`/`Code`/`Link`, enums estrictos y `CatalogReindexRequestDto`. |
| **`Infrastructure/ExternalHttpClientsAndModelTests.cs`** | Propagación Bearer + llave interna opcional en `IdentityHttpClient`, `BillingHttpClient` fail-closed `503` y verificación del modelo EF Core (esquema `learning`, `snake_case`, `requirements`, `resources.updated_at`, índices únicos). |
| **`API/GlobalExceptionHandlerAndSecurityTests.cs`** | Mapeo RFC 7807 de todos los códigos HTTP (`400/401/403/404/409/503/500`), atributos `[Authorize]`, conteo exacto de 7 controladores y 18 endpoints, propagación de actor en `InternalSupportController`, mínimo privilegio entre claves `Support` vs `Tutors` y `ClaimsPrincipalExtensions`. |

---

## 5. Matriz de Principios SOLID Aplicados

| Principio SOLID | Evidencia en `Learning.API` | Archivos Clave |
| :--- | :--- | :--- |
| **S — Single Responsibility** | Controladores solo traducen HTTP; validadores evalúan forma del DTO; entidades protegen sus invariantes; repositorios encapsulan EF Core; clientes HTTP encapsulan comunicación inter-servicio. | `CoursesController.cs`, `CourseAndCategoryValidators.cs`, `Course.cs`, `ExternalHttpClients.cs` |
| **O — Open/Closed** | Nuevas excepciones de dominio extienden `DomainException` y se mapean sin tocar controladores; nuevos consumidores o stubs implementan `IIdentityServiceClient` / `IBillingServiceClient`. | `DomainException.cs`, `GlobalExceptionHandler.cs`, `IExternalServiceClients.cs` |
| **L — Liskov Substitution** | Todos los repositorios específicos (`CourseRepository`, `ModuleRepository`, etc.) sustituyen a `GenericRepository<T>` sin alterar contratos; `DevelopmentStubClients` sustituye a `ExternalHttpClients` en entorno `Development`. | `GenericRepository.cs`, `LearningRepositories.cs`, `DevelopmentStubClients.cs` |
| **I — Interface Segregation** | Contratos granulares separados por responsabilidad: `ICategoryService`, `ICourseService`, `ICurriculumService`, `IEnrollmentService`, `IIdentityServiceClient`, `IBillingServiceClient`. | `ILearningServiceInterfaces.cs`, `IExternalServiceClients.cs` |
| **D — Dependency Inversion** | `Domain` y `Application` no referencian EF Core ni HTTP; dependen exclusivamente de interfaces inyectadas desde `Learning.Infrastructure` en `Program.cs`. | `RepositoryInterfaces.cs`, `CoreAbstractions.cs`, `DependencyInjection.cs` |

---

## 6. Matriz de Reglas de Negocio e Historias de Usuario

| Referencia | Regla / Criterio | Implementación Principal |
| :--- | :--- | :--- |
| **HU 1** | Explorar cursos publicados, categorías, búsqueda/filtros y mostrar título, descripción, nivel y **requisitos** | `GET /api/categories`, `GET /api/courses`, `GET /api/courses/{id}` (`Course.Requirements`) |
| **HU 2** | Inscribirse en cursos publicados disponibles, sin duplicados y consultar mis inscripciones | `POST /api/courses/{id}/enroll`, `GET /api/enrollments/me`, `ux_enrollments_user_id_course_id` |
| **HU 3 / RB-01 / RB-11** | Diferenciar Gratis/Premium, consultar `Billing.API`, denegar sin permiso conservando inscripción | `BillingHttpClient`, `GET /api/courses/{id}/access`, `GET /api/lessons/{id}` |
| **HU 4 / RB-02 / RB-03** | Crear, editar y publicar cursos según rol y propiedad; distinguir borrador/publicado y ocultar borradores a alumnos | `CoursesController`, `GET /api/courses?includeDrafts=true`, `Course.EnsureCanBeManagedBy`, `Course.Publish` |
| **HU 5 / RB-12** | Crear, editar y **ordenar** módulos, lecciones y **recursos**, conservar plantilla metodológica completa y exponer contenido publicado a `Tutors.API` | `ModulesController`, `LessonsController`, `ResourcesController`, `CurriculumService` (orden único por padre + `RB-12`), `GET /api/courses/{id}/tutor-context` |
| **RB-07** | Reparación autorizada e idempotente de índice de catálogo para `Support.API` | `POST /api/internal/courses/{id}/reindex` + `InternalSupportAuthorizeAttribute` |
| **RB-09** | Validación de cuenta activa vía `Identity.API` (fail-closed `503`); nunca confiar en roles del cuerpo HTTP | `IdentityHttpClient`, `ClaimsPrincipalExtensions` |
