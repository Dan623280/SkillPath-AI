# Entrega 08 · HU-30 · Reparación autorizada y auditoría

[Historia de usuario HU-30 (#30)](https://github.com/Dan623280/SkillPath-AI/issues/30)

## Operación disponible

`desvincular-curso-incidencia` retira de una incidencia de Support la referencia a un curso asociado por error. La reparación escribe únicamente `course_id` y el estado en la fila de **esa incidencia**. El curso y los permisos de las cuentas quedan fuera de la operación. El texto de Groq se utiliza para revisión administrativa. La operación y el UUID del curso se autorizan por separado y se verifican contra los datos de Support.

1. Abre una incidencia **En atención** con curso asociado y revisa una propuesta pendiente.
2. Selecciona **Aprobada**, marca **Autorizar desvincular el curso…** y pulsa **Autorizar propuesta**. La API guarda el UUID exacto seleccionado y el administrador que autorizó.
3. Si quieres dar contexto al solicitante, escríbelo en **Contexto para el solicitante (opcional)** y pulsa **Ejecutar reparación autorizada**. Este segundo acto registra quién aplica la operación.
4. Lee el resultado, el estado antes y después y la verificación en la misma bandeja.

Las aprobaciones históricas o registradas sin marcar la operación conservan su valor para el seguimiento manual. Para ejecutar automáticamente, la versión necesita una autorización explícita con operación y curso. El catálogo de esta entrega contiene una operación de Support. Las reparaciones en otros módulos requieren contratos propios.

## Verificación y estados

| Caso | Efecto persistido |
| --- | --- |
| Curso autorizado coincide y la lectura posterior confirma el cambio | Resultado `Verificada`, referencia de curso vacía e incidencia `Resuelta` con una resolución visible al autor, que incluye el contexto opcional del administrador. |
| La referencia cambió entre autorización y ejecución | Resultado `Revisión manual`. Se conserva el curso actual y se deriva la incidencia al mismo estado. |
| Se intenta la escritura, pero la lectura posterior no confirma el resultado | Se vuelve al punto de guardado anterior a la operación, se conserva el curso y se registra `Revisión manual`. |
| Falta autorización ejecutable o la incidencia está fuera de atención antes del primer intento | `409`. La ejecución todavía no existe. |
| Se repite una ejecución ya guardada | `200` con el mismo identificador de ejecución. |

PostgreSQL bloquea la fila de la incidencia durante la ejecución. El cambio, el registro de ejecución y los eventos de auditoría se confirman juntos. Si la transacción falla, se revierte y el cliente puede reintentar. Una restricción única existente limita el resultado a una ejecución por aprobación. El estado de derivación corresponde a fallos verificables del cambio. Si la base está inaccesible, no puede registrarse un resultado hasta recuperar la conexión.

`repair_approvals` registra qué curso y operación autorizó el administrador. `repair_executions` registra operación, ejecutor, fecha de inicio y fin, valores antes y después y resultado de verificación. `audit_events` enlaza la ejecución con la aprobación y deja un evento de estado separado para el autor. Los detalles internos se consultan en administración.

## API

En [Swagger local](http://localhost:5006/swagger/index.html), autoriza como administrador y llama primero a `POST /api/complaints/{id}/proposals/{proposalId}/decision` con:

```json
{
  "decision": "Aprobada",
  "operation": "desvincular-curso-incidencia",
  "targetCourseId": "78ab9717-deea-48c3-917a-8d617e25e0c1"
}
```

Luego llama a `POST /api/complaints/{id}/proposals/{proposalId}/execution`. Puedes enviar un cuerpo vacío o incluir el contexto público en JSON.

```json
{
  "resolutionContext": "Se confirmó con el solicitante cuál era el curso asociado por error."
}
```

El contexto admite 1.000 caracteres después de recortar espacios de los extremos. Se añade al historial del solicitante únicamente cuando la reparación se verifica. La verificación técnica conserva su texto propio. Un reintento recupera el resultado existente y conserva la resolución original.

| Código | Significado |
| --- | --- |
| `201` | Se guardó una nueva ejecución, verificada o derivada. Consulta `execution.status`. |
| `200` | Se recuperó la ejecución existente en un reintento. |
| `400` | El contexto supera el límite permitido o el cuerpo JSON es inválido. |
| `401` / `403` | Se requiere autenticación y rol de administrador, respectivamente. |
| `404` | Incidencia o propuesta inexistente, o la propuesta pertenece a otra incidencia. |
| `409` | La propuesta o su autorización no son ejecutables en el estado actual. |

La aprobación devuelve `400` si el código de operación es desconocido o si falta el UUID, y `409` cuando el UUID indicado no es el del curso asociado. `GET /api/complaints/{id}/proposals` incluye la ejecución registrada junto con la propuesta y su decisión.

## Archivos de la entrega

| Archivo | Responsabilidad |
| --- | --- |
| `Support.Domain/Complaints/RepairOperations.cs` | Nombra la operación permitida y los resultados. Comprueba que la aprobación autoriza el código y el curso y forma la instantánea antes/después. |
| `Support.Domain/Complaints/ComplaintWorkflow.cs` | Añade alcance a la aprobación e identidad del ejecutor y operación al resultado. |
| `Support.Application/Complaints/ReviewRepairProposals.cs` | Valida la autorización acotada y registra el alcance en el evento de aprobación. |
| `Support.Application/Complaints/ExecuteRepair.cs` | Define el resultado de la ejecución y la auditoría que se comparte entre repositorios. |
| `Support.Application/Complaints/IComplaintRepository.cs` | Expone el contrato de ejecución. |
| `Support.Infrastructure/Complaints/PostgresComplaintRepository.cs` | Bloqueo, verificación, punto de guardado, cambio y auditoría transaccional. La consulta administrativa devuelve la ejecución persistida. |
| `Support.Infrastructure/Complaints/InMemoryComplaintStore.cs` | Aplica las mismas reglas de autorización y ejecución única al almacenamiento local de desarrollo. |
| `Support.Infrastructure/Complaints/ComplaintsDbContext.cs` | Mapea el código de operación, el curso autorizado y el ejecutor. |
| `AddRepairExecutionAuthorization.cs`, su diseñador y `ComplaintsDbContextModelSnapshot.cs` | Agregan y documentan los campos de autorización y ejecución en EF Core. Los datos históricos se conservan. |
| `Support.API/Contracts/RepairDecisionRequest.cs` y `Controllers/RepairProposalsController.cs` | Reciben y documentan la autorización de la operación concreta. |
| `Support.API/Controllers/RepairExecutionsController.cs` y `Program.cs` | Exponen el endpoint de ejecución bajo la política administrativa y registran su caso de uso. |
| `complaints-api.ts`, `repair-proposal-panel.ts` y `repair-proposal-panel.html` | Autorización explícita, ejecución y presentación del resultado en Angular. |
| `complaint-review.ts`, `complaint-review.html`, `support-page.ts` y `support-page.html` | Propagan el estado y el curso actualizado a la bandeja. |
| `RepairExecutionTests.cs` y `PostgresWorkflowTests.cs` | Prueban reglas, concurrencia, aislamiento del curso, evidencia, auditoría privada y derivación al fallar la verificación. |

## Comprobaciones

La migración `20261218011247_AddRepairExecutionAuthorization` se aplicó en PostgreSQL local. Compilaron .NET y Angular. Pasaron **67 pruebas xUnit**, incluida la integración con PostgreSQL, que simula una referencia cambiada y una escritura que no produce el resultado esperado. La concurrencia devolvió un solo registro de ejecución. Swagger publicó el endpoint administrativo.

En Edge se generó una propuesta con Groq, se autorizó un curso concreto y se ejecutó la reparación con `201`. La repetición devolvió `200` con el mismo identificador. Verifiqué `401` sin sesión, `403` con un alumno y `409` antes de autorizar o con un curso distinto. La bandeja y el historial del autor confirmaron el cierre, y la auditoría de ejecución quedó disponible solo en administración. También verifiqué en Edge que el contexto llega al historial del solicitante, que 1.001 caracteres devuelven `400` antes de ejecutar y que un reintento sin cuerpo devuelve el resultado existente.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project src/Support.Infrastructure --startup-project src/Support.API --configuration Debug
dotnet test ComplaintsAPI.sln -c Release
Push-Location frontend
npm.cmd run build
Pop-Location
```

La prueba de integración requiere `SUPPORT_TEST_POSTGRES` con permiso para crear una base temporal. El diff del ZIP parte de `5500b5b`, el último commit de HU-29.
