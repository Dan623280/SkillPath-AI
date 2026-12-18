# Entrega 06 · HU-29 · Paso 1: generar una propuesta con IA

[HU-29 (#29)](https://github.com/Dan623280/SkillPath-AI/issues/29)

## Qué se entrega

Un administrador llama a `POST /api/complaints/{id}/proposals`. Si la incidencia está `En atención` y todavía puede recibir una propuesta, la API envía a Groq el título, la funcionalidad afectada y la descripción. Groq devuelve diagnóstico, propuesta, alcance, riesgo y evidencia. La API valida el resultado y guarda una propuesta `Pendiente` con una versión incremental. La incidencia conserva su estado.

La evidencia debe ser una cita literal continua de uno de los tres campos enviados. El diagnóstico se solicita como hipótesis. El evento de generación contiene el identificador de la propuesta, el usuario administrador y la fecha UTC. Este evento queda disponible únicamente en el historial de administración.

## Archivos en el orden del flujo

| Archivo | Qué hace | Equivalente en Spring Boot |
| --- | --- | --- |
| `src/Support.API/Controllers/RepairProposalsController.cs` | Recibe el `POST`, restringe el rol a `Administrador`, obtiene el usuario autenticado de `sub` y transforma cada resultado en un código HTTP. Los atributos describen la operación en Swagger. | `@RestController`, `@PostMapping`, autorización por rol y `ResponseEntity`. |
| `src/Support.API/Program.cs` | Registra el caso de uso por petición. Configura dos clientes HTTP tipados de Groq con la misma dirección, clave local y espera de diez segundos. Si la clave falta, el caso de uso recibe un proveedor ausente. | Clase `@Configuration` con beans y configuración de un cliente HTTP. |
| `src/Support.Application/Complaints/GenerateRepairProposal.cs` | Lee la incidencia, comprueba estado y duplicados, consulta al proveedor con `await`, valida los cinco campos y pide el guardado. También crea el evento de auditoría. | Un servicio de aplicación que coordina repositorio y cliente. `Task<T>` representa un resultado asíncrono y `await` permite esperar sin bloquear el hilo durante E/S. |
| `src/Support.Application/Complaints/IRepairProposer.cs` | Define el contrato del proveedor y los datos que entran y salen. Los `record` expresan los datos a través de su constructor. | Una interfaz Java con dos `record` para la entrada y la respuesta. |
| `src/Support.Infrastructure/Complaints/GroqRepairProposer.cs` | Envía las instrucciones como mensaje de sistema y los campos de la queja como un documento JSON separado. Solicita un esquema estricto con cinco claves requeridas y rechaza JSON incompleto, sobrante, duplicado o truncado. Normaliza los fallos del proveedor a un resultado vacío. | Un adaptador con un cliente HTTP y deserialización con Jackson. |
| `src/Support.Domain/Complaints/ComplaintWorkflow.cs` | Añade `Proposal` y `Scope` al `record RepairProposal` y define el estado inicial `Pendiente`. Los campos pueden ser nulos para filas históricas. El caso de uso los exige en las nuevas propuestas. `Action` conserva una etiqueta corta de compatibilidad. | Un modelo con constructor y campos de sólo lectura. La expresión `with` crea una copia con valores puntuales sustituidos. |
| `src/Support.Application/Complaints/IComplaintRepository.cs` | Añade el contrato para detectar una propuesta pendiente y guardar la propuesta con su auditoría. | La interfaz de un repositorio. |
| `src/Support.Infrastructure/Complaints/PostgresComplaintRepository.cs` | Bloquea la fila de la incidencia con `FOR UPDATE`, comprueba otra vez el estado y los duplicados, calcula la versión y guarda propuesta y evento en una transacción. La consulta a Groq ocurre antes del bloqueo. | Repositorio JPA con un bloqueo pesimista y una transacción corta. |
| `src/Support.Infrastructure/Complaints/InMemoryComplaintStore.cs` | Aplica las mismas reglas bajo un `lock` en el repositorio en memoria. | Un repositorio de pruebas con una sección sincronizada. |
| `src/Support.Infrastructure/Complaints/ComplaintsDbContext.cs` | Mapea `proposal` y `scope` a columnas `text`. Añade un índice único parcial que impide dos filas `Pendiente` para la misma incidencia. | Mapeo de entidades y configuración de índices, con el predicado del índice definido para PostgreSQL. |
| `src/Support.Infrastructure/Complaints/Migrations/20261217013225_AddRepairProposalContent.cs` | Agrega las dos columnas y el índice. Incluye la operación inversa para revertir esos cambios. | Una migración de Flyway o Liquibase. |
| `src/Support.Infrastructure/Complaints/Migrations/20261217013225_AddRepairProposalContent.Designer.cs` | Guarda el modelo de EF Core asociado a esta migración. | Metadatos del modelo para esa versión del esquema, generados por EF Core. |
| `src/Support.Infrastructure/Complaints/Migrations/ComplaintsDbContextModelSnapshot.cs` | Representa el modelo actual que EF Core compara al generar la siguiente migración. | Una referencia de esquema para calcular futuras diferencias. |
| `tests/ComplaintsAPI.Tests/RepairProposalTests.cs` | Usa un proveedor falso para comprobar éxito, estados, evidencia, ausencia de configuración, concurrencia y visibilidad del historial. | Pruebas JUnit del servicio con un colaborador falso. |
| `tests/ComplaintsAPI.Tests/GroqRepairProposerTests.cs` | Simula la respuesta HTTP de Groq y comprueba la separación de mensajes y el JSON estricto. | Pruebas del adaptador HTTP con un transporte simulado. |
| `tests/ComplaintsAPI.Tests/PostgresWorkflowTests.cs` | Verifica con PostgreSQL que una generación simultánea pierde y recibe conflicto, que la versión continúa desde el histórico y que un fallo de auditoría revierte el guardado. | Prueba de integración de repositorio y transacciones con PostgreSQL. |
| `docs/entregas/06-hu29-paso1-generacion-propuesta.md` | Resume la entrega y permite seguir el código y repetir las validaciones. | Documentación técnica de la entrega. |

## Contrato HTTP

`POST /api/complaints/{id}/proposals` recibe un UUID en la ruta. La petición lleva el token del administrador y un cuerpo vacío.

| Código | Resultado |
| --- | --- |
| `201` | Propuesta guardada en `Pendiente`. Devuelve `diagnosis`, `proposal`, `scope`, `risk`, `evidence`, `status`, `version` y sus identificadores y fecha. |
| `401` | Sesión requerida. |
| `403` | El usuario autenticado carece del rol `Administrador`. |
| `404` | La incidencia no existe. |
| `409` | La incidencia está en otro estado, ya existe una propuesta pendiente o cambió el estado durante la generación. |
| `503` | El proveedor falta, falla o devuelve una propuesta inválida. |

En el [Swagger local](http://localhost:5006/swagger/index.html), autoriza con el token de administrador y abre **RepairProposals → POST → Try it out**. Ejecuta con el ID de una incidencia `En atención` y sin propuesta pendiente para esperar `201`. Repite con el ID de una incidencia `Resuelta` para esperar `409`.

El modelo `openai/gpt-oss-20b` admite `json_schema` con `strict: true`. [Documentación de Groq](https://console.groq.com/docs/structured-outputs)

## Verificación local

La migración `20261217013225_AddRepairProposalContent` fue aplicada a PostgreSQL local. La compilación de la solución quedó sin advertencias ni errores. Pasaron **50 pruebas xUnit**, incluidas las de PostgreSQL con una base temporal.

Verifiqué las peticiones desde Swagger con Groq real y PostgreSQL local. La incidencia `En atención` devolvió `201` con la propuesta `Pendiente`, versión 1. La incidencia `Resuelta` y el segundo intento sobre la propuesta pendiente devolvieron `409`. Una cuenta de alumno recibió `403` y un ID inexistente recibió `404`. El historial del alumno ocultó el evento de generación y la incidencia conservó su estado.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project src/Support.Infrastructure --startup-project src/Support.API --configuration Release
dotnet test ComplaintsAPI.sln -c Release
```

La prueba de integración de PostgreSQL lee `SUPPORT_TEST_POSTGRES` de la sesión de PowerShell. Usa la cadena de un PostgreSQL de desarrollo con permiso para crear bases temporales.

El ZIP incluye el diff contra el commit de HU-27 y los archivos completos de esta entrega.
