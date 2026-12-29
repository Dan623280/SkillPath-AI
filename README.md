# Assessment.API — SkillPath AI

Microservicio de **Evaluaciones y progreso** (puerto `5004`, esquema PostgreSQL `assessment`).

**Desarrollado por:** Sebastián (`smendozaviloria9-creator`)  
**Rama:** `feature/api-assessment` → PR a `develop`

## Estructura (Clean Architecture)

| Proyecto | Contenido |
|---|---|
| `src/Assessment.Domain` | Entidades, enums, interfaces de repositorios |
| `src/Assessment.Application` | DTOs, servicios/casos de uso, `ILearningServiceClient` |
| `src/Assessment.Infrastructure` | `AssessmentDbContext`, migraciones, repositorios, `LearningHttpClient` y `MockLearningClient` |
| `src/Assessment.Api` | Controllers, `Program.cs` (JWT RS256, Swagger Bearer, ProblemDetails), `Dockerfile` |
| `tests/Assessment.Application.Tests` | xUnit + Moq (casos de uso, contrato Learning HTTP y contrato JWT RS256 de Identity) |

## Ejecutar en local

```bash
# 1. Clave pública RS256 de Identity (nunca versionar claves): keys/identity-public.pem
#    o bien variable de entorno Jwt__PublicKeyPem
# 2. Cadena de conexión
export ConnectionStrings__AssessmentDb="Host=localhost;Port=5432;Database=skillpath;Username=postgres;Password=..."
# 3. Por defecto usa Learning.API real (http://localhost:5003 en Development, http://learning-api:5003 en Docker/Production)
dotnet run --project src/Assessment.Api        # http://localhost:5004/swagger
```

Configuración relevante (`appsettings*.json` / variables de entorno):

| Clave | Descripción |
|---|---|
| `Jwt:PublicKeyPem` / `Jwt:PublicKeyPath` | Clave pública RSA de Identity (`iss=skillpath-identity`, `aud=skillpath-api`, `kid` SHA-256) |
| `Services:Learning:UseMock` | `false` por defecto (usa `LearningHttpClient`). `true` solo se permite en `Development` aislado; en ambientes integrados se bloquea al iniciar |
| `Services:Learning:BaseUrl` | URL de `Learning.API` (`http://learning-api:5003` en Docker/integración, `http://localhost:5003` en local) |
| `Database:MigrateOnStartup` | Aplica migraciones al arrancar |

## Migraciones

```bash
dotnet ef migrations add <Nombre> -p src/Assessment.Infrastructure -s src/Assessment.Api -o Persistence/Migrations
dotnet ef database update -p src/Assessment.Infrastructure -s src/Assessment.Api
```
El historial `__EFMigrationsHistory` vive dentro del esquema `assessment`; no hay FKs hacia otros esquemas.

## Docker

```bash
docker build -f src/Assessment.Api/Dockerfile -t skillpath/assessment-api .
docker run -p 5004:5004 -e ConnectionStrings__AssessmentDb="..." -e Jwt__PublicKeyPem="$(cat identity-public.pem)" skillpath/assessment-api
```

## Reglas de negocio destacadas

- `userId` y `role` salen **solo** del JWT (`sub`, `role`). Recursos ajenos devuelven `404`.
- Alumno: nunca ve `isCorrect`. Pregunta correcta = conjunto exacto de opciones correctas.
- `topicsToReinforce` = temas de preguntas falladas, ordenados por número de fallos.
- `MaxAttempts` se valida al iniciar; un intento en curso se retoma (no consume otro).
- `POST /api/progress/lessons/{id}/complete` es idempotente (`201` nuevo, `200` existente; índice único `(user_id, lesson_id)`).
- El progreso no depende de Billing: leer `/api/progress/*` nunca consulta el plan.
- `progressPercent` = (lecciones completadas + evaluaciones aprobadas) / (lecciones exigidas por reglas de módulo + evaluaciones publicadas + lo ya completado).
- Si Learning no responde → `503`; si `allowed:false` → `403`.

## Endpoints adicionales (no listados en el contrato mínimo)

- `PUT /api/submissions/{id}/evaluate` — Profesor/Administrador evalúa una entrega con los criterios del reto.
- `GET /api/challenges/{id}/submissions` — entregas de un reto (staff).
- `POST /api/feedback` admite `attemptId`, `submissionId` o `understandingCheckId` + `understandingCheckResponseId`.

## Autor

- **Sebastián** ([@smendozaviloria9-creator](https://github.com/smendozaviloria9-creator)) — Desarrollo e implementación del microservicio `Assessment.API`.