# HU28 · Clasificación automática y revisión manual

**Rama:** `feature/api-complaints`. Base de esta entrega: `69bc14a`. Los cambios se implementaron directamente sobre el código. La rama estaba limpia y el parche mencionado no estaba en la raíz al empezar.

## Comportamiento entregado

1. El alumno o profesor registra una queja con el endpoint existente. Support guarda la incidencia en `Recibida` y registra el evento de recepción.
2. Si Groq está configurado, Support le envía únicamente la descripción. El modelo `openai/gpt-oss-20b` sugiere módulo, prioridad, confianza y resumen. Su salida se valida con un esquema JSON estricto y nuevamente en la aplicación.
3. Si la sugerencia es válida, se guarda en `support.classifications` con `classified_by_user_id = NULL`. La confianza se guarda con cuatro decimales, conservando el lado del umbral de 0.70, y el resumen admite hasta 200 caracteres.
4. La IA clasifica automáticamente si la confianza alcanza 0.70 y el módulo es distinto de `Otro`. Si hay baja confianza, el módulo es `Otro` o Groq devuelve un error, expira o no proporciona una sugerencia válida, la queja queda en `Revisión manual`. Si no hay sugerencia, se registra el evento sin inventar una clasificación.
5. El administrador filtra la bandeja por `Revisión manual` y corrige desde el detalle. Al corregirla, pasa a `Clasificada` y aparece el evento público en el historial del autor.
6. Si el administrador clasifica mientras Groq está respondiendo, la propuesta automática no reemplaza su decisión. El repositorio aplica la sugerencia con la condición de que la queja siga en el estado esperado.

La integración solo se registra si existe `Groq:ApiKey`. Sin esa configuración, se conserva el flujo anterior de registro en `Recibida` y clasificación manual. El tiempo de espera de la llamada es de 10 segundos. La clave se guardó en User Secrets y queda fuera del código.

## Código por capa

| Archivos | Cambios |
|---|---|
| `Support.Domain/Complaints/ComplaintStatuses.cs` y `ComplaintWorkflow.cs` | Nuevo estado, decisión de dominio y campo `Summary` en la clasificación. |
| `Support.Application/Complaints/IComplaintClassifier.cs` | Contrato, resultado y valores válidos de módulo y prioridad. |
| `RegisterComplaint.cs`, `IComplaintRepository.cs` | Primero confirma la recepción y después aplica la sugerencia o remite a revisión. |
| `ClassifyComplaint.cs`, `ReadComplaintHistory.cs` | Corrección desde revisión manual, evento público y detalles reservados para administración. |
| `Support.Infrastructure/Complaints/GroqComplaintClassifier.cs` | Solicita y valida el JSON; devuelve ausencia de resultado ante fallos esperados. |
| `ComplaintsDbContext.cs`, ambos repositorios y `Complaints/Migrations/` | Columna `summary`, estado calculado y escritura conjunta de estado, clasificación y auditoría. |
| `Support.API/Program.cs` y `Controllers/ComplaintsController.cs` | Cliente HTTP condicional de 10 segundos, filtro y descripciones para Swagger. |
| `frontend/src/app/support/support-page.html` y `complaint-review.html` | Filtro de revisión manual y acceso al formulario de corrección. |
| `tests/ComplaintsAPI.Tests/AutomaticClassificationTests.cs` | Casos de umbral, módulo Otro, caída de IA y decisión manual concurrente. |

### Regla central de dominio

```csharp
public static string AfterClassification(Classification? classification)
{
    if (classification is null)
    {
        return ManualReview;
    }

    if (classification.ClassifiedByUserId is null
        && (classification.Confidence is null or < MinimumAutomaticConfidence
            || classification.Module == "Otro"))
    {
        return ManualReview;
    }

    return Classified;
}
```

La migración `AddClassificationSummary` agrega únicamente una columna opcional `varchar(200)` en `support.classifications`. Se aplicó al PostgreSQL de desarrollo y se comprobó su tamaño. Las migraciones anteriores se conservan.

## Pruebas realizadas

- **11 pruebas xUnit aprobadas**, incluida la integración con PostgreSQL. El clasificador falso comprobó confianza alta, el límite exacto de 0.70, confianza baja, módulo `Otro` y ausencia de resultado. Otra prueba verificó que una respuesta tardía no reemplaza la clasificación manual.
- **Edge con Groq real.** Dos quejas ficticias devolvieron `201`. La clara quedó en `Clasificada`, con módulo `Learning`. La ambigua quedó en `Revisión manual`, con módulo `Otro`. PostgreSQL confirmó ambos resúmenes y el actor de IA vacío.
- **Corrección y permisos.** Administración filtró el caso ambiguo y lo corrigió. El autor vio la transición a `Clasificada`, sin acceder a los detalles internos de la IA. Se retiraron únicamente las incidencias y la cuenta temporales de esta prueba.
- **Compilación y contrato.** Backend y Angular compilaron. Swagger expone las descripciones de registro, bandeja, corrección e historial.

## Reproducir en el equipo

Con Docker Desktop abierto y la configuración local de Support ya guardada:

```powershell
docker compose up -d --wait
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project .\src\Support.Infrastructure --startup-project .\src\Support.API --context ComplaintsDbContext
dotnet run --project .\src\Support.API
```

En otra terminal ejecuta `npm start` desde `frontend`. La [interfaz](http://127.0.0.1:4200/) usa la API en el puerto 5006. El [contrato interactivo](http://localhost:5006/swagger/index.html) sigue disponible en desarrollo. Para ejecutar el caso de PostgreSQL del proyecto xUnit, usa la configuración `SUPPORT_TEST_POSTGRES` descrita en la Entrega 02.

La referencia del proveedor para la solicitud JSON es [Structured Outputs de Groq](https://console.groq.com/docs/structured-outputs).
