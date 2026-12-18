# Entrega 07 · HU-29 completa · Propuesta y aprobación

[Historia de usuario HU-29 (#29)](https://github.com/Dan623280/SkillPath-AI/issues/29)

## Flujo administrativo

1. En **Bandeja administrativa**, abre una incidencia **En atención** y pulsa **Ver propuestas**.
2. Pulsa **Generar propuesta con IA** para guardar una versión **Pendiente**. Revisa diagnóstico, propuesta, alcance, riesgo y evidencia.
3. Selecciona una decisión y pulsa **Autorizar propuesta** o **Registrar decisión**.
4. La bandeja muestra la decisión, su fecha, el responsable y el motivo cuando corresponde. Puedes volver a consultar las versiones después de recargar.

| Decisión | Motivo | Efecto |
| --- | --- | --- |
| Aprobada | Opcional | Registra autorización para esa versión. |
| Rechazada | Obligatorio | Conserva esa versión y permite generar otra mientras la incidencia siga en atención. |
| Revisión humana | Obligatorio | Conserva la derivación de esa versión. Mientras la incidencia siga en atención, el administrador puede pulsar **Solicitar otra versión con IA**. |

La aprobación se limita al registro de autorización. La ejecución corresponde a HU-30. La incidencia conserva su estado durante generación y decisión. Si el administrador la resuelve con una propuesta pendiente, esa propuesta queda **Cerrada sin decisión** y se registra un evento privado. La propuesta conserva su versión y contenido. El alumno sigue consultando sus eventos públicos desde su historial.

## API

Las tres operaciones requieren el rol **Administrador** mediante una política que acepta el JWT principal y, en desarrollo con cuentas locales habilitadas, el JWT local. Están documentadas en [Swagger local](http://localhost:5006/swagger/index.html).

| Método y ruta | Resultado correcto |
| --- | --- |
| `POST /api/complaints/{id}/proposals` | `201` con la propuesta generada. La evidencia debe citar al menos 10 caracteres literales tras quitar espacios de los extremos. |
| `GET /api/complaints/{id}/proposals` | `200` con las versiones más recientes primero, cada una con su decisión si existe. |
| `POST /api/complaints/{id}/proposals/{proposalId}/decision` | `200` con la versión actualizada y la decisión registrada. |

Para rechazar una propuesta:

```json
{
  "decision": "Rechazada",
  "reason": "Se requiere información sobre la lección afectada."
}
```

Los valores aceptados son `Aprobada`, `Rechazada` y `Revisión humana`. Un motivo de más de 2.000 caracteres, una decisión desconocida o la falta de un motivo obligatorio devuelven `400`. Una propuesta ajena a la incidencia indicada o inexistente devuelve `404`. Una decisión repetida o una incidencia fuera de `En atención` devuelve `409`. Sin autenticación se devuelve `401` y una cuenta autenticada sin el rol requerido recibe `403`.

## Código nuevo o ampliado después de la generación

Los archivos de la generación, el mapeo de EF y la migración inicial están explicados en la [Entrega 06](06-hu29-paso1-generacion-propuesta.md). Esta tabla describe los cambios del cierre de la HU.

| Archivo | Papel en el flujo |
| --- | --- |
| `src/Support.Domain/Complaints/ComplaintWorkflow.cs` | Declara los tres resultados y los estados que bloquean una nueva generación. |
| `src/Support.Application/Complaints/ReviewRepairProposals.cs` | Valida la decisión, prepara los registros de aprobación y auditoría y consulta las versiones. Equivale a un servicio de aplicación de Spring. |
| `src/Support.Application/Complaints/IComplaintRepository.cs` | Define el contrato para listar y decidir. Equivale a la interfaz de un repositorio. |
| `src/Support.Application/Complaints/GenerateRepairProposal.cs` | Consulta si una versión pendiente, aprobada o derivada impide volver a generar. |
| `src/Support.Infrastructure/Complaints/PostgresComplaintRepository.cs` | Carga las decisiones con un `LEFT JOIN`. Usa el mismo bloqueo de fila durante generación y decisión. Actualiza la propuesta, crea la decisión y registra auditoría en una sola transacción, como un repositorio Spring con `@Transactional`. |
| `src/Support.Infrastructure/Complaints/InMemoryComplaintStore.cs` | Reproduce las reglas y conserva las decisiones bajo el mismo bloqueo en memoria. |
| `src/Support.API/Controllers/RepairProposalsController.cs` | Publica generación, consulta y decisión. Restringe por rol y obtiene el UUID del administrador de su identidad autenticada. |
| `src/Support.API/Contracts/RepairDecisionRequest.cs` | Define el cuerpo JSON. `[Required]` cumple un papel parecido a Bean Validation en Spring. |
| `src/Support.API/Program.cs` | Registra el caso de uso y la política administrativa con los esquemas JWT correspondientes. |
| `frontend/src/app/support/complaints-api.ts` | Declara los tipos de propuesta y decisión y llama a los endpoints con el token. |
| `frontend/src/app/support/complaint-review.ts` y `complaint-review.html` | Integran el panel en el detalle administrativo y refrescan el historial al guardar. |
| `frontend/src/app/support/repair-proposal-panel.ts` y `repair-proposal-panel.html` | Cargan las versiones, muestran datos y decisiones y validan el formulario antes de enviarlo. |
| `tests/ComplaintsAPI.Tests/RepairProposalTests.cs` | Actualiza las pruebas de generación para el nuevo contrato del repositorio. |
| `tests/ComplaintsAPI.Tests/RepairProposalDecisionTests.cs` | Verifica las tres decisiones con un proveedor falso, el motivo, la autoría, la privacidad y cuándo se puede generar otra versión. |
| `tests/ComplaintsAPI.Tests/PostgresWorkflowTests.cs` | Comprueba la concurrencia, el versionado, el cierre de una propuesta pendiente, la migración de datos históricos, la reversión si falla la auditoría y la ausencia de ejecuciones. |
| `ClosePendingProposalsOfResolvedComplaints.cs` y su diseñador | Actualizan las propuestas pendientes de incidencias que ya estaban resueltas. El saneamiento conserva su contenido y no registra decisiones administrativas. |

## Datos y comprobaciones

Se reutilizan `support.repair_proposals`, `support.repair_approvals` y `support.audit_events`. El identificador del administrador, el motivo y la fecha UTC quedan en `repair_approvals`. La relación uno a uno con la propuesta limita cada versión a una decisión. La migración `AddRepairProposalContent` del paso 1 agrega las columnas de contenido. `ClosePendingProposalsOfResolvedComplaints` corrige el estado de las propuestas históricas pendientes asociadas a una incidencia resuelta.

Compilaron .NET y Angular. Pasaron **60 pruebas xUnit**, incluida la integración real con PostgreSQL. En Edge se generaron propuestas con Groq y se probaron desde Angular las tres decisiones. Se verificaron el motivo, el responsable, la fecha, el conflicto `409` al repetir y el `403` para el alumno. También se confirmó que el alumno no tiene acceso al panel ni a los eventos privados. El nuevo flujo permite pedir otra versión después de una derivación y cierra esa nueva versión sin decisión cuando se resuelve la incidencia.

```powershell
dotnet test ComplaintsAPI.sln -c Release
Push-Location frontend
npm.cmd run build
Pop-Location
```

La prueba con PostgreSQL utiliza `SUPPORT_TEST_POSTGRES` con una conexión de desarrollo cuyo usuario puede crear una base temporal. El ZIP incluye el diff completo de HU-29 respecto al commit de HU-27 y el código fuente de cada archivo modificado.
