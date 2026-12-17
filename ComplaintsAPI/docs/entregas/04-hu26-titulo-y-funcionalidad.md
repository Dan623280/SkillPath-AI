# HU-26 · Completar el registro de incidencias

Historia [HU-26 (#27)](https://github.com/Dan623280/SkillPath-AI/issues/27). Rama de trabajo `feature/api-complaints`, base de esta entrega `479b2c5`.

## Qué cambió

- El formulario **Nueva solicitud** pide **Título** y **Funcionalidad afectada** además de la descripción. La funcionalidad la indica el usuario en texto libre, con un ejemplo en pantalla.
- `POST /api/complaints` exige `title` y `affectedFunctionality` para una incidencia nueva. Se recortan espacios al inicio y al final. Cada valor debe tener de 1 a 120 caracteres. Si falta uno o es inválido, la API devuelve `400` antes de crear la incidencia.
- El registro conserva UUID, fecha UTC y recepción inicial. Con Groq configurado puede devolverse el estado resultante de HU-28. La confirmación sigue mostrando el número de solicitud.
- El título identifica la fila en **Mis solicitudes** y en la **Bandeja administrativa**. Al abrirla se ven la descripción y la funcionalidad declarada.
- HU-28 conserva el módulo sugerido por la IA como un dato independiente. Groq sigue recibiendo la descripción para clasificar.
- La migración `AddComplaintTitleAndAffectedFunctionality` añade dos columnas anulables en `support.complaints`. Para los reportes anteriores, se mantiene la descripción en el listado y se omite la funcionalidad si no fue registrada. El contrato de alta sí exige los dos campos nuevos.

## Contrato

```json
{
  "kind": "Queja",
  "title": "Curso de algoritmos ausente",
  "description": "El curso de algoritmos no aparece en el catálogo.",
  "affectedFunctionality": "Catálogo de cursos"
}
```

`courseId` sigue siendo opcional. Swagger documenta los campos requeridos y la respuesta de validación. La plantilla compartida de Rider ya envía ambos campos.

## Archivos y verificación

| Capa | Cambios |
|---|---|
| Dominio y Aplicación | `Complaint.cs` aporta los dos campos. `RegisterComplaint.cs` valida y guarda antes de llamar al clasificador. |
| API | `CreateComplaintRequest.cs` y `ComplaintsController.cs` exponen los campos; `ComplaintsAPI.http.example` contiene el ejemplo actualizado. |
| Infraestructura | Configuración de EF Core, migración y snapshot que agregan `title` y `affected_functionality` como `varchar(120)`. |
| Angular | Contrato del cliente HTTP, controles del formulario, mensajes y vistas de autor y administrador. |
| Pruebas | Reglas de campos obligatorios, recorte de espacios y límites. La prueba de PostgreSQL aplica primero la migración anterior, inserta una incidencia histórica y verifica que sigue disponible al aplicar la nueva. |

Se aplicó la migración al PostgreSQL local y pasaron las **16 pruebas xUnit**, incluida PostgreSQL. Angular compiló. En Edge se verificó que los campos vacíos bloquean el envío, que la API responde `400` si falta cualquiera de ellos y que un envío válido devuelve `201`. El autor y el administrador vieron el título y la funcionalidad guardados en PostgreSQL.

La documentación se conserva en el repositorio. El ZIP adjunto incluye el código de todos los archivos añadidos o modificados en esta entrega, sin formularios privados, tokens ni claves. El cambio está local para revisión. La integración en `develop` seguirá el acuerdo de entregar la rama al líder.
