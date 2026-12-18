# Guía de Sustentación Técnica & Registro de Uso de IA — `Learning.API`

> **Autor:** José Díaz  
> **Módulo:** 03 — `Learning.API` (Cursos y contenido educativo) · SkillPath AI  
> **Puerto:** `5003` · **Esquema PostgreSQL:** `learning` · **Rama:** `feature/api-courses` → PR a `develop`

---

## 1. Decisiones Arquitectónicas Clave para Sustentación

### 1.1. ¿Por qué Clean Architecture + 0 dependencias en `Learning.Domain`?
Las reglas pedagógicas y de negocio (`RB-01`, `RB-02`, `RB-03`, `RB-07`, `RB-09`, `RB-11`, `RB-12`) viven en entidades y Value Objects en C# puro (`Course`, `ModuleMethodologyTemplate`, `Slug`, `ResourceUrl`). Esto garantiza que un cambio en PostgreSQL, EF Core o los endpoints de otros microservicios nunca rompa las invariantes del dominio, y permite ejecutar **83 pruebas automatizadas en ~1.2 segundos**.

### 1.2. ¿Cómo se garantiza el aislamiento en una base de datos compartida?
Según los acuerdos técnicos del equipo (6 APIs, 1 PostgreSQL por ambiente, 6 esquemas):
- `LearningDbContext` fija `HasDefaultSchema("learning")` y `MigrationsHistoryTable("__EFMigrationsHistory", "learning")`.
- Ninguna tabla tiene claves foráneas hacia esquemas ajenos (`identity.users`, `billing.subscriptions`); las referencias externas se almacenan como `uuid` (`teacher_id`, `user_id`, `published_by_admin_id`) y se validan por HTTP contra `Identity.API` y `Billing.API`.

### 1.3. ¿Por qué exactamente 18 endpoints?
La superficie HTTP está estrictamente acotada al alcance asignado a José:
- **11 endpoints explícitos** de `03_Jose.md.pdf` y `SkillPath_AI_Acuerdos_Tecnicos.docx` (catálogo, detalle, crear/editar/publicar curso, añadir módulo/lección, inscribirse, acceso a lección, contrato `/access` y reparación interna `/internal/courses/{id}/reindex`).
- **7 endpoints derivados** de los criterios de aceptación de las 5 Historias de Usuario (`GET /api/categories`, `GET /api/enrollments/me`, edición/orden de módulos, lecciones y recursos, creación de recursos y contrato publicado `/tutor-context` para `Tutors.API`).
- Los borradores se consultan desde el mismo `GET /api/courses?includeDrafts=true` únicamente para `Profesor` (solo sus propios cursos) y `Administrador`, bloqueando con `401`/`403` a público y alumnos.

### 1.4. ¿Cómo se protege la seguridad entre servicios internos (mínimo privilegio — RNF-09)?
- `Support.API` y `Tutors.API` tienen credenciales independientes (`InternalSupportApiKey` vs `InternalTutorsApiKey`) verificadas en tiempo constante (`CryptographicOperations.FixedTimeEquals`).
- Una clave de `Tutors.API` es rechazada en `POST /api/internal/courses/{id}/reindex` y una clave de `Support.API` es rechazada en `GET /api/courses/{id}/tutor-context`.
- Si `Identity.API` o `Billing.API` fallan o hacen timeout en Producción, `Learning.API` responde `503 Service Unavailable` (**fail-closed**): nunca concede acceso Premium ni permite operaciones protegidas sin verificación.

### 1.5. ¿Cómo se asegura `RB-12` incluso después de publicar un curso?
`Course.EnsureModuleMethodologyValidForStatus` se invoca no solo en `Publish`, sino también al **añadir o editar módulos** de un curso ya `Published`, impidiendo que un módulo publicado pierda alguno de los 8 campos pedagógicos obligatorios.

---

## 2. Registro Documentado del Uso de IA durante el Desarrollo

En cumplimiento de la Definición de Terminado de Riwi (`03_Jose.md.pdf`), se registra el uso de herramientas de asistencia de IA como apoyo durante el desarrollo:

| Área | Uso de IA aplicado | Validación y control humano |
| :--- | :--- | :--- |
| **Auditoría contra requisitos (`im/`)** | Contraste sistemático entre `03_Jose.md.pdf`, acuerdos técnicos, metodología, planificación y las 5 Historias de Usuario del tablero Scrum. | Revisión manual de cada criterio de aceptación (`Requirements`, edición/orden de recursos, contrato `Tutors.API`, recorte estricto a 18 endpoints). |
| **Diseño Clean Architecture** | Alineación de capas, convenciones DDD táctico, `GlobalExceptionHandler` RFC 7807, CI/CD y documentación. | Verificación de 0 dependencias en `Learning.Domain`, revisión de consultas EF Core y seguridad de mínimo privilegio. |
| **Implementación y Migraciones** | Generación de entidades, validadores FluentValidation, controladores, migración EF Core `InitialLearningSchema` y suite de 83 pruebas. | Compilación verificada en modo `Debug` y `Release` (`0 errores / 0 advertencias`) y ejecución exitosa de las **83/83** pruebas automatizadas (`dotnet test`). |
