# Entrega 05 · HU-27 · Seguimiento y gestión de solicitudes

[HU-27 (#28)](https://github.com/Dan623280/SkillPath-AI/issues/28)

## Comportamiento

| Estado actual | Cambio permitido desde la bandeja administrativa |
| --- | --- |
| `Recibida`, `Clasificada` o `Revisión manual` | Pasar a `En atención` |
| `En atención` | Pasar a `Resuelta` con una explicación |
| `Resuelta` | Estado final |

La explicación describe qué hizo el administrador. Se guardan hasta 2.000 caracteres después de recortar los espacios al principio y al final. El autor puede consultar el texto y la fecha desde **Mis solicitudes → título de la solicitud → Ver historial**. En la bandeja de administración también se muestra el identificador del responsable.

La clasificación manual sigue disponible durante la recepción, la clasificación y la revisión. Los filtros administrativos incluyen los dos estados nuevos. Si otro administrador cambia el estado antes de guardar, la API responde con `409`.

## Código por capa

| Capa | Archivos y cambios |
| --- | --- |
| Dominio | `ComplaintStatuses.cs` define los estados y las transiciones permitidas. |
| Aplicación | `ChangeComplaintStatus.cs` valida la solicitud y arma el evento. `IComplaintRepository.cs` agrega el método para guardar estado y auditoría. `ReadComplaintHistory.cs` expone los eventos y la explicación según el rol. |
| Infraestructura | `PostgresComplaintRepository.cs` y `InMemoryComplaintStore.cs` comparten el mecanismo de escritura entre clasificación y atención. PostgreSQL verifica el estado esperado y guarda la actualización y el evento en una transacción. |
| API | `ChangeComplaintStatusRequest.cs`, `ComplaintsController.cs` y `Program.cs` exponen el endpoint y lo documentan en Swagger. `ComplaintsAPI.http.example` incluye peticiones con aserciones. |
| Angular | `complaints-api.ts` llama al endpoint. `complaint-review.ts` y `complaint-review.html` presentan los controles y el historial. `support-page.ts` y `support-page.html` actualizan y filtran la bandeja. |
| Pruebas | `ComplaintStatusTests.cs` cubre transiciones, validación y visibilidad. `PostgresWorkflowTests.cs` verifica persistencia y reversión cuando falla la auditoría. |

### Regla del dominio

```csharp
public static bool CanTransitionTo(string current, string next) =>
    (current, next) is (Received or Classified or ManualReview, InProgress) or (InProgress, Resolved);
```

### Persistencia

La resolución se registra en `support.audit_events` con `event_type = 'Resuelta'`. El campo `details` contiene la explicación, `actor_user_id` identifica al administrador y `created_at` guarda la fecha en UTC. El nuevo estado se guarda en `support.complaints.status`. Las columnas ya existían, por lo que esta entrega se puede ejecutar con el esquema actual.

```sql
SELECT complaint_id, actor_user_id, details, created_at
FROM support.audit_events
WHERE event_type = 'Resuelta'
ORDER BY created_at DESC;
```

## Contrato HTTP

`PATCH /api/complaints/{id}/status` requiere un token con el rol `Administrador`. Está disponible en [Swagger local](http://localhost:5006/swagger/index.html).

```json
{ "status": "En atención" }
```

```json
{
  "status": "Resuelta",
  "resolution": "Se corrigió el enlace y se verificó que el video vuelve a reproducirse."
}
```

| Respuesta | Significado |
| --- | --- |
| `200` | La solicitud actualizada se devuelve con el nuevo estado. |
| `400` | Estado de destino inválido o explicación inválida. |
| `401` | Falta una sesión válida. |
| `403` | La cuenta carece del rol Administrador. |
| `404` | La solicitud no existe. |
| `409` | La transición no es válida desde el estado actual o el estado cambió durante la operación. |

`GET /api/complaints/{id}/history` devuelve los eventos de atención y resolución. El autor consulta únicamente sus propias incidencias. En su respuesta, el evento de resolución incluye `details` y `createdAt`. Administración puede consultar `actorUserId`. La bandeja acepta `status=En atención` y `status=Resuelta`, codificados en la URL.

## Verificación

- La solución .NET y el frontend Angular compilaron correctamente.
- Pasaron las **27 pruebas xUnit**, incluida la prueba con una base temporal de PostgreSQL. Se comprobó que un fallo al guardar el evento revierte el cambio de estado.
- En Edge, el administrador inició la atención y resolvió una solicitud desde Angular. El alumno vio la explicación en su historial. La API devolvió `403` ante un cambio solicitado por el alumno, `400` para una resolución en blanco o de 2.001 caracteres y `409` al saltar la atención o intentar reabrir la solicitud. El filtro `Resuelta` recuperó la solicitud cerrada.
- Para repetir las peticiones con aserciones, copia `src/Support.API/ComplaintsAPI.http.example` a un archivo local `.http` y selecciona el entorno de pruebas. Define `studentToken`, `adminToken` y `complaintId` en el entorno privado. Usa el ID de una solicitud nueva de ese alumno y ejecuta las peticiones de HU-27 en el orden del archivo.

```powershell
dotnet test ComplaintsAPI.sln -c Debug
Push-Location frontend
npm.cmd run build
Pop-Location
```

La prueba que crea una base temporal usa `SUPPORT_TEST_POSTGRES` en la sesión de PowerShell. Configúrala con la cadena de un PostgreSQL de desarrollo cuyo usuario pueda crear bases de datos.
