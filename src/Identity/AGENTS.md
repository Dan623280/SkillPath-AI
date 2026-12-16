# Instrucciones de desarrollo — Identity
Trabajar solo en `src/Identity` y en la rama de Identity. No modificar las APIs de otros integrantes.
- .NET 10, API/Application/Domain/Infrastructure, EF Core y PostgreSQL.
- Esquema identity, puerto 5001, UUID Guid, UTC y columnas snake_case; JSON camelCase.
- El contrato JWT y endpoints del README son compartidos. No cambiar claims o rutas sin coordinar con el equipo.
- No incluir secretos, claves privadas, JWT reales ni datos personales reales en Git, fixtures o logs.
- No implementar elevación de roles por registro público. Revisar permisos y estado de cuenta en cada caso de uso.
- Aplicar migraciones solo al esquema identity; no emplear bases de producción para pruebas.
- Ejecutar compilación y pruebas, revisar cambios y solicitar revisión de PR antes de integrar en develop.
