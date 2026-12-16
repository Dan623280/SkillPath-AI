# Entrega 02 · Separación de proyectos y puerto 5006

Base publicada de la Entrega 01: [commit faa7b95 y diff completo](https://github.com/Dan623280/SkillPath-AI/commit/faa7b95ffa4ea5623f85321e0647ee2e9eeae15b).

## Resultado

La solución `ComplaintsAPI.sln` ahora contiene cuatro proyectos de producción separados y el proyecto de pruebas. Conservé el nombre del archivo de solución y el directorio `ComplaintsAPI` para mantener el punto de entrada del repositorio. El proyecto ejecutable se llama **Support.API** y su perfil HTTP usa el puerto **5006**. Angular sigue en el puerto 4200 y el Compose mantiene PostgreSQL.

| Proyecto | Responsabilidad | Dependencias internas |
|---|---|---|
| `src/Support.Domain` | Entidades, estados y reglas del dominio. | Ninguna. |
| `src/Support.Application` | Registro, listado, clasificación manual, historial y contrato de repositorio. | Domain. |
| `src/Support.Infrastructure` | Repositorios, DbContext, migraciones, implementación local de cuentas. | Application; accede a Domain mediante esa referencia. |
| `src/Support.API` | Controladores HTTP, contratos, JWT, Swagger y configuración de dependencias. | Application e Infrastructure. |
| `tests/ComplaintsAPI.Tests` | Cuatro pruebas en memoria y una integración real de PostgreSQL. | Infrastructure, que expone Application y Domain de forma transitiva. |

Las declaraciones de namespace existentes se conservaron para evitar un renombrado masivo ajeno a la separación. Las tres migraciones y el snapshot se movieron a `Support.Infrastructure`. Se comprobó con EF Core que el modelo no tiene cambios pendientes respecto de esas migraciones. Los endpoints y las reglas de autorización de la Entrega 01 se conservan.

### Fragmento real de referencias

```xml
<ItemGroup>
  <ProjectReference Include="..\Support.Application\Support.Application.csproj" />
  <ProjectReference Include="..\Support.Infrastructure\Support.Infrastructure.csproj" />
</ItemGroup>
```

Ese grupo está en `Support.API.csproj`. Domain y Application no referencian EF Core, ASP.NET Core ni la API. En desarrollo, los secretos de usuario siguen vinculados por el mismo identificador. El perfil HTTP, Swagger, la plantilla de Rider y el proxy de Angular apuntan al nuevo puerto. La configuración de JWT de práctica conserva la audiencia local anterior para compatibilidad con tokens ya emitidos en desarrollo.

## Prueba reproducible de PostgreSQL

`PostgresWorkflowTests.cs` crea una base de prueba con nombre aleatorio, aplica las migraciones y comprueba dos escenarios: guardar el cambio completo y forzar un fallo al insertar una auditoría duplicada. Después del fallo, la incidencia debe seguir en `Recibida` y carecer de clasificación nueva. La prueba elimina únicamente la base temporal que creó. No modifica las quejas del entorno de desarrollo.

Con Compose iniciado, desde la carpeta `ComplaintsAPI` y usando PowerShell:

```powershell
docker compose up -d --wait
$projectPath = ".\src\Support.API\Support.API.csproj"
$secretsId = ([xml](Get-Content -LiteralPath $projectPath -Raw)).Project.PropertyGroup.UserSecretsId
$secretFile = Join-Path $env:APPDATA "Microsoft\UserSecrets\$secretsId\secrets.json"
$env:SUPPORT_TEST_POSTGRES = (Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json).'ConnectionStrings:Support'
try {
    dotnet test .\ComplaintsAPI.sln --configuration Release
} finally {
    Remove-Item Env:SUPPORT_TEST_POSTGRES -ErrorAction SilentlyContinue
}
```

Sin `SUPPORT_TEST_POSTGRES`, el caso de PostgreSQL se marca como omitido y se ejecutan las cuatro pruebas en memoria. La conexión de esta prueba debe pertenecer a una instancia de desarrollo en la que el usuario pueda crear bases temporales.

## Arranque local

Desde la carpeta `ComplaintsAPI`:

```powershell
docker compose up -d --wait
dotnet run --project .\src\Support.API
```

En otra terminal, desde `ComplaintsAPI\frontend`, ejecuta `npm start`. Usa [el frontend](http://127.0.0.1:4200/) y [Swagger](http://localhost:5006/swagger/index.html). Para futuras migraciones, indica explícitamente el proyecto de Infraestructura y el de inicio:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project .\src\Support.Infrastructure --startup-project .\src\Support.API --context ComplaintsDbContext
```

## Revisión de lo que sigue

- **Nombres.** Se mantienen `Learning` para el módulo de Cursos y `Billing` para Suscripciones como códigos actuales de clasificación. El caso de un curso publicado que no aparece corresponde a `Learning` en la planificación actual. La confirmación de los nombres y la operación concreta de catálogo queda a cargo del equipo.
- **Reclasificación simultánea.** Dos revisiones de una incidencia ya `Clasificada` pueden quedar en el historial. El filtro toma la clasificación más reciente. Rechazar revisiones obsoletas requeriría un control por versión; este cambio de arquitectura no introdujo esa regla.
- **Próximo flujo.** Siguen pendientes el clasificador con IA, el diagnóstico, las propuestas y el ciclo de aprobación, reparación y verificación. El despliegue integrado queda pendiente.

El parche adjunto reproduce los cambios respecto de `faa7b95`. El ZIP ofrece el código completo para revisar los archivos sin depender de la vista previa del diff. La Entrega 02 queda en el entorno local para revisión.

## Verificación de esta entrega

- Compilación de la solución en Release con 0 errores y 0 advertencias. Compilación de Angular correcta.
- Cinco pruebas xUnit aprobadas, incluida la integración con PostgreSQL y el rollback al fallar la auditoría.
- EF Core ubicó las tres migraciones en Infraestructura y verificó que el modelo no tiene cambios pendientes.
- Swagger y OpenAPI respondieron en 5006. En Edge se repitieron el alta, la clasificación manual, los filtros y el historial desde Angular a través del nuevo proxy.
