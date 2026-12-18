# SkillPath AI — `Learning.API` (Módulo 03: Cursos y Contenido Educativo)

> **Responsable:** José Díaz  
> **Rama Git:** `Api-courses` (rama independiente del módulo Learning)  
> **Puerto:** `5003`  
> **Esquema PostgreSQL:** `learning` (historial propio `learning."__EFMigrationsHistory"`)  
> **Stack:** .NET 10 / C# 13 / ASP.NET Core Web API / Clean Architecture + DDD Táctico / EF Core 10 + PostgreSQL / FluentValidation / Swagger + Scalar / xUnit + Moq (**83 pruebas**)

---

## 1. Descripción del Servicio

`Learning.API` implementa el microservicio **Learning** de **SkillPath AI**, cubriendo exactamente el alcance asignado a **José** (`03_Jose.md.pdf`, `SkillPath_AI_Acuerdos_Tecnicos.docx` y las 5 Historias de Usuario del tablero Scrum):

1. **Explorar cursos por categoría (HU 1):** catálogo público paginado con categorías activas, búsqueda por texto, filtros (`Gratis`/`Premium`, categoría, nivel) y visualización de **título, descripción, nivel y requisitos del curso**.
2. **Inscripción en cursos disponibles (HU 2):** inscripción única `(user_id, course_id)` en cursos publicados validando acceso y consulta de cursos inscritos (`GET /api/enrollments/me`).
3. **Acceso a lecciones según suscripción (HU 3 / RB-01 / RB-11):** identificación de cursos `Gratis` y `Premium`, consulta vigente a `Billing.API` (`:5002`) y denegación controlada (`403`) conservando inscripción y progreso.
4. **Gestión y publicación de cursos (HU 4 / RB-02 / RB-03):** creación y edición por Profesor (solo cursos propios) y Administrador, distinción `Draft` / `Published` ocultando borradores a público y alumnos (`?includeDrafts=true` restringido a Profesor/Administrador) y publicación exclusiva por Administrador.
5. **Organización de contenido base y contratos inter-servicio (HU 5 / RB-12 / RB-07):** crear, editar y ordenar módulos, lecciones y recursos (`Text`, `Code`, `Link`) con orden único por padre, plantilla metodológica reutilizable obligatoria de 8 campos, contrato de acceso para `Assessment.API` (`:5004`) y `Tutors.API` (`:5005`), contrato documentado de contenido publicado para `Tutors.API` y acción interna idempotente de reindexación para `Support.API` (`:5006`).

---

## 2. Ejecución Rápida

### Opción A — Docker Compose (PostgreSQL 16 + `Learning.API` en `:5003`)

```bash
cp .env.example .env
docker compose up -d --build
```

Documentación y diagnóstico disponibles en:
- **Swagger UI:** `http://localhost:5003/swagger`
- **Scalar Reference:** `http://localhost:5003/scalar/v1`
- **Healthcheck:** `http://localhost:5003/health`

### Opción B — Ejecución local con .NET 10

```bash
dotnet restore Learning.sln
dotnet build Learning.sln --configuration Release
dotnet test Learning.sln --configuration Release --verbosity normal
dotnet run --project src/Learning.API/Learning.API.csproj
```

---

## 3. Matriz de Endpoints (18 endpoints)

| # | Método y Ruta | Seguridad / Roles | Descripción |
| :---: | :--- | :--- | :--- |
| 01 | `GET /api/categories` | Público | Lista categorías tecnológicas activas |
| 02 | `GET /api/courses` | Público (`includeDrafts=true`: `Profesor`, `Administrador`) | Catálogo público (`search`, `categoryId`, `categorySlug`, `accessTier`, `level`, `page`, `pageSize`) con requisitos; borradores ocultos a alumnos |
| 03 | `GET /api/courses/{id}` | Público / JWT opcional | Detalle del curso (título, descripción, nivel, requisitos y temario) según permisos |
| 04 | `POST /api/courses` | `Profesor`, `Administrador` | Crea curso en borrador (`Draft`) con categoría, nivel, requisitos y `accessTier` |
| 05 | `PUT /api/courses/{id}` | `Profesor` (propietario), `Administrador` | Edita curso (`RB-02`) |
| 06 | `POST /api/courses/{id}/publish` | `Administrador` | Aprueba y publica curso en catálogo (`RB-03` y `RB-12`) |
| 07 | `POST /api/courses/{id}/modules` | `Profesor` (propietario), `Administrador` | Añade módulo ordenado con plantilla metodológica |
| 08 | `POST /api/courses/{id}/enroll` | `Alumno` | Inscribe alumno (valida publicación, Premium y unicidad) |
| 09 | `GET /api/courses/{id}/access` | Autenticado | Contrato `{ courseId, enrolled, allowed, accessTier, reason }` para **Assessment** y **Tutors** |
| 10 | `GET /api/courses/{id}/tutor-context` | `X-Internal-Service-Key` (Tutors) o JWT autorizado | Contrato documentado de contenido **publicado** completo del curso para **Tutors.API** (Leonela) |
| 11 | `PUT /api/modules/{id}` | `Profesor` (propietario), `Administrador` | Edita y ordena módulo + plantilla metodológica (protege `RB-12` si el curso está publicado) |
| 12 | `POST /api/modules/{id}/lessons` | `Profesor` (propietario), `Administrador` | Añade lección ordenada |
| 13 | `GET /api/lessons/{id}` | Autenticado | Contenido autorizado de lección + recursos + plantilla (**Frontend**, **Assessment**, **Tutors**) |
| 14 | `PUT /api/lessons/{id}` | `Profesor` (propietario), `Administrador` | Edita y ordena lección |
| 15 | `POST /api/lessons/{id}/resources` | `Profesor` (propietario), `Administrador` | Añade recurso educativo ordenado (`Text`, `Code`, `Link`) |
| 16 | `PUT /api/resources/{id}` | `Profesor` (propietario), `Administrador` | Edita y ordena recurso educativo |
| 17 | `GET /api/enrollments/me` | `Alumno` | Lista cursos inscritos del alumno |
| 18 | `POST /api/internal/courses/{id}/reindex` | `X-Internal-Service-Key` (Support) o `Administrador` | Reparación autorizada e idempotente de índice de catálogo (**Support.API / RB-07**) |

---

## 4. Contratos de Integración con el Equipo

### Dependencias Salientes (Política Fail-Closed `503` en Producción)
- **Identity.API (`:5001` — Daniel):**
  - Validación JWT compartida (`iss: skillpath-identity`, `aud: skillpath-api`, `sub` UUID, `role`: `Alumno` | `Profesor` | `Administrador`; soporta **RS256** por clave pública PEM y **HS256** configurable).
  - `GET /api/users/{id}/status` propagando Bearer JWT (y cabecera opcional `X-Internal-Service-Key` mediante `ExternalServices:IdentityInternalApiKey`) para validar cuenta activa (`RB-09`).
- **Billing.API (`:5002` — Harold):**
  - `GET /api/subscriptions/access` propagando Bearer JWT → `{ userId, plan, hasPremium }` para validar acceso a cursos **Premium**.

### Contratos Expuestos a Servicios Consumidores
- **Assessment.API (`:5004` — Sebastián):** `GET /api/courses/{id}/access`, `GET /api/courses/{id}`, `GET /api/lessons/{id}`.
- **Tutors.API (`:5005` — Leonela):** `GET /api/courses/{id}/tutor-context` (con clave interna de alcance Tutors `X-Internal-Service-Key` o JWT autorizado — solo cursos `Published`), `GET /api/courses/{id}/access` y `GET /api/lessons/{id}`.
- **Support.API (`:5006` — Juan Gale):** `POST /api/internal/courses/{id}/reindex` (con clave interna de alcance Support `X-Internal-Service-Key` o JWT `Administrador`, requiere `approvalId`).

### UUIDs Deterministas de Datos Demostrativos

| Recurso Demo | UUID | Estado / Tipo |
| :--- | :--- | :--- |
| Categoría `Programación` | `a1000000-0000-0000-0000-000000000001` | Activa |
| Categoría `Inteligencia Artificial` | `a1000000-0000-0000-0000-000000000002` | Activa |
| Categoría `Bases de Datos` | `a1000000-0000-0000-0000-000000000003` | Activa |
| Curso `Fundamentos de programación` | `c1000000-0000-0000-0000-000000000001` | Publicado · **Gratis** |
| Curso `Lógica de programación y algoritmos` | `c1000000-0000-0000-0000-000000000002` | Publicado · **Gratis** (MVP Demo) |
| Curso `Ingeniería de prompts` | `c1000000-0000-0000-0000-000000000003` | Publicado · **Premium** |
| Curso `Arquitectura Limpia con .NET` | `c1000000-0000-0000-0000-000000000004` | **Draft** (oculto del catálogo) |
| Módulo 1 (`Lógica`) | `d1000000-0000-0000-0000-000000000002` | Completo (`RB-12`) |
| Módulo 2 (`Lógica`) | `d1000000-0000-0000-0000-000000000003` | Completo (`RB-12`) |
| Lección `Algoritmos` (Lógica Mod 1) | `e1000000-0000-0000-0000-000000000004` | Gratis |
| Lección `Instrucciones claras` (Prompts Mod 1) | `e1000000-0000-0000-0000-000000000007` | Premium |
| Usuario Demo `StudentFree` | `11111111-1111-1111-1111-111111111101` | `Alumno` · Plan Gratis |
| Usuario Demo `StudentPremium` | `11111111-1111-1111-1111-111111111102` | `Alumno` · Plan Premium |
| Usuario Demo `InactiveStudent` | `11111111-1111-1111-1111-111111111103` | `Alumno` · Inactivo |
| Usuario Demo `Teacher` (propietario demo) | `22222222-2222-2222-2222-222222222201` | `Profesor` |
| Usuario Demo `OtherTeacher` | `22222222-2222-2222-2222-222222222202` | `Profesor` |
| Usuario Demo `Admin` | `33333333-3333-3333-3333-333333333301` | `Administrador` |

---

## 5. Documentación Técnica Adicional

- [ARQUITECTURA_LIMPIA.md](ARQUITECTURA_LIMPIA.md) — Desglose completo de capas, paquetes NuGet, diagramas y principios SOLID.
- [docs/SUSTENTACION.md](docs/SUSTENTACION.md) — Guía de defensa técnica, decisiones de diseño y registro de uso de IA.
