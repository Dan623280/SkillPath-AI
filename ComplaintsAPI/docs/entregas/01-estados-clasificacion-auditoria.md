# Entrega 01 · Estados, clasificación manual e historial

Rama `feature/api-complaints`. Base revisada `70cb6d9`.

## Alcance completado

- Una queja nueva inicia en `Recibida`. El registro guarda la incidencia y su evento de recepción en la misma operación.
- El administrador puede asignar módulo y prioridad. La primera clasificación cambia el estado a `Clasificada`; una corrección posterior conserva ese estado y agrega una nueva clasificación y un evento de auditoría.
- La bandeja permite combinar estado, tipo y prioridad. El filtro de prioridad toma la clasificación más reciente.
- El autor consulta los eventos públicos de su incidencia. El administrador recibe el historial con detalles y UUID del actor; el navegador muestra los detalles administrativos. Consultar una incidencia ajena devuelve `404`.
- Angular conecta filtros, clasificación e historial a los endpoints. El proyecto de pruebas xUnit cubre el caso de uso y el repositorio en memoria.

## Contrato y permisos

| Método y ruta | Rol | Resultado |
|---|---|---|
| `POST /api/complaints` | Alumno o profesor | `201` con incidencia en `Recibida` y evento de auditoría persistido. |
| `GET /api/complaints?status=Clasificada&kind=Queja&priority=Alta` | Administrador | Bandeja filtrada. Conserva `offset` y `limit`; un filtro inválido devuelve `400`. |
| `POST /api/complaints/{id}/classifications` | Administrador | `201` con clasificación, `400` para valores inválidos, `404` si no existe y `409` si el estado cambió o no permite clasificar. |
| `GET /api/complaints/{id}/history` | Autor o administrador | `200` con sus eventos permitidos o `404` cuando la incidencia no es visible para esa cuenta. |

Ejemplo del cuerpo de clasificación manual:

```json
{
  "module": "Learning",
  "priority": "Alta"
}
```

Módulos válidos en esta entrega: `Identity`, `Billing`, `Learning`, `Assessment`, `Tutors`, `Support` y `Otro`. Prioridades: `Baja`, `Media` y `Alta`. La clasificación manual guarda la confianza en `null` y toma el administrador del JWT.

## Flujo y consistencia

```text
Registro → Recibida + evento Recibida
Recibida → Clasificada + clasificación + evento Clasificada
Clasificada → Clasificada + nueva clasificación + evento Clasificación actualizada
```

El repositorio de PostgreSQL usa una transacción para cambiar el estado, escribir la clasificación y agregar el evento. Compara el estado esperado al actualizar. Si otro proceso ya cambió ese estado, se devuelve conflicto en lugar de guardar una clasificación de una lectura anterior. Las clasificaciones manuales sucesivas son válidas y quedan en el historial administrativo.

Las incidencias anteriores ya tienen fecha de creación. Si no tienen evento de recepción, el historial lo representa usando esa fecha. Las tablas `complaints`, `classifications` y `audit_events` ya existían, por lo que esta entrega no requiere una migración nueva.

## Código cambiado

| Archivo o carpeta | Qué se modificó |
|---|---|
| `src/ComplaintsAPI/Domain/Complaints/ComplaintStatuses.cs` y `Complaint.cs` | Estados de recepción y clasificación y reglas de entrada al caso de uso. |
| `src/ComplaintsAPI/Application/Complaints/` | Alta con evento, clasificación, consulta autorizada del historial y filtro de bandeja. |
| `src/ComplaintsAPI/Infrastructure/Complaints/PostgresComplaintRepository.cs` | Consultas filtradas y persistencia transaccional de estados y auditoría. |
| `src/ComplaintsAPI/Infrastructure/Complaints/InMemoryComplaintStore.cs` | Implementación equivalente para desarrollo sin base y pruebas. |
| `src/ComplaintsAPI/Controllers/ComplaintsController.cs` y `Contracts/ClassifyComplaintRequest.cs` | Rutas, validación de filtros y autorización por rol. |
| `src/ComplaintsAPI/Program.cs` y `ComplaintsAPI.csproj` | Inyección de los casos de uso y configuración del explorador Swagger. |
| `frontend/src/app/support/` y `frontend/src/styles.css` | Cliente HTTP, filtros, formulario de clasificación, historial y presentación. |
| `tests/ComplaintsAPI.Tests/` y `ComplaintsAPI.sln` | Proyecto de pruebas de registro, privacidad, reclasificación, filtros y conflicto de estado. |

Fragmento del control de estado en PostgreSQL:

```csharp
var updated = await dbContext.Complaints
    .Where(item => item.Id == classification.ComplaintId && item.Status == expectedStatus)
    .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, ComplaintStatuses.Classified),
        cancellationToken);

if (updated == 0) return null;
```

El diff adjunto a la entrega contiene el código completo de los cambios y las pruebas.

## Cómo comprobarlo

Desde la carpeta `ComplaintsAPI`:

```powershell
docker compose up -d --wait
dotnet test ComplaintsAPI.sln --configuration Release
dotnet run --project .\src\ComplaintsAPI
```

En otra terminal, desde `ComplaintsAPI\frontend`:

```powershell
npm start
```

1. Entra como alumno y crea una queja.
2. Entra como administrador, abre la queja y guarda la clasificación **Learning**, **Alta**. Verifica que el estado cambie a **Clasificada**.
3. Filtra por **Clasificada**, **Queja** y **Alta**. Cambia la clasificación a **Baja** y verifica que el filtro **Alta** deje de encontrar esa incidencia.
4. Consulta el historial como administrador, como autor y como otro alumno. El administrador ve las decisiones manuales, el autor ve la recepción y la clasificación inicial y el otro alumno recibe `404`.
5. Con la API en desarrollo, abre `http://localhost:5087/swagger/index.html` para inspeccionar el contrato y probar peticiones con **Authorize**.

Verificación realizada contra PostgreSQL: un registro de prueba cambió a `Clasificada`, guardó dos clasificaciones y tres eventos. Se comprobaron filtros combinados y por prioridad vigente, aislamiento por autor, `403` para un alumno que intenta clasificar y `400` para prioridad inválida. Los datos temporales se retiraron al terminar.

## Pendiente del módulo

Esta entrega implementa la clasificación **manual**. El clasificador de IA, el diagnóstico, las propuestas, la aprobación, la ejecución, la verificación, el historial de reparaciones y sus estados requieren sus propios casos de uso. Quedan pendientes el contrato de Cursos para la corrección del catálogo, la integración de Identity, la separación en proyectos de las capas y el despliegue completo. Telegram queda fuera de esta entrega.

También pasaron las cuatro pruebas xUnit. Angular compiló correctamente. En Edge se comprobó el registro, la clasificación, el filtro administrativo y el historial del autor. Swagger UI respondió correctamente y muestra la configuración Bearer en las rutas protegidas.
