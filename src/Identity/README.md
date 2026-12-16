# SkillPath AI — Identity API

Responsable: Daniel Alvarez. Rama: `feature/api-auth`. Backend independiente en .NET 10, Clean Architecture, EF Core y PostgreSQL. Una vez integrado, solo escribe en el esquema `identity` de la base compartida. El frontend Angular se integra después con el contrato de esta API.

## Estructura

- `Identity.Domain`: usuarios, roles y auditoría.
- `Identity.Application`: casos de uso, contratos y validaciones.
- `Identity.Infrastructure`: DbContext, repositorio PostgreSQL, hash de contraseñas y migración inicial.
- `Identity.API`: endpoints, JWT RS256, autorización, Swagger y manejo de errores.
- `Identity.Tests`: pruebas unitarias y de integración HTTP con PostgreSQL.

## Arranque local (Linux)

Desde `src/Identity`. Requiere .NET SDK 10, PostgreSQL (o Docker Compose) y OpenSSL. Usa una base de desarrollo, distinta de pruebas/producción.

```bash
# Si no existe un PostgreSQL local:
read -rsp "Contraseña de PostgreSQL local: " POSTGRES_PASSWORD; echo
export POSTGRES_PASSWORD
docker compose -f compose.identity.yml up -d

# Crear una clave RSA exclusivamente local; no compartir su parte privada.
umask 077
mkdir -p "$HOME/.skillpath-identity"
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out "$HOME/.skillpath-identity/private.pem"
openssl pkey -in "$HOME/.skillpath-identity/private.pem" -pubout -out "$HOME/.skillpath-identity/public.pem"

export ConnectionStrings__Identity="Host=localhost;Port=5432;Database=skillpath;Username=skillpath_local;Password=$POSTGRES_PASSWORD"
export Jwt__PrivateKeyPath="$HOME/.skillpath-identity/private.pem"

# Crear las tablas y el administrador inicial con credenciales elegidas por ti.
export Database__ApplyMigrationsOnStartup=true
export BootstrapAdmin__Enabled=true
read -rp "Correo administrador: " BootstrapAdmin__Email
read -rsp "Contraseña administrador (mín. 12 caracteres): " BootstrapAdmin__Password; echo
export BootstrapAdmin__Email BootstrapAdmin__Password

dotnet run --project Identity.API
```

Swagger: http://localhost:5001/swagger. Una vez creado el administrador, detén la API, desactiva el bootstrap y elimina la contraseña inicial de tu entorno:

```bash
unset BootstrapAdmin__Enabled BootstrapAdmin__Email BootstrapAdmin__Password
dotnet run --project Identity.API
```

No ejecutes la generación de claves sobre una clave existente. Cada ambiente necesita sus propias claves y base de datos. Usa gestores de secretos y HTTPS en producción; el HTTP de launchSettings está destinado exclusivamente al equipo local. Si se utiliza TLS en un proxy, coordinar los encabezados reenviados y confianza del proxy. No compartas JWT reales, contraseñas ni la clave privada. Configura CORS por ambiente mediante `Cors__AllowedOrigins__0`.

## Migraciones

Por defecto no se aplican automáticamente. En integración coordinar una sola ejecución por servicio con el rol PostgreSQL dueño de su esquema. Para preparar la base desde CLI sin arrancar la API:

```bash
dotnet tool install --global dotnet-ef --version 10.0.16
dotnet ef database update --project Identity.Infrastructure --startup-project Identity.API
```

La migración inicial crea `identity.users`, `identity.user_audits` e historial `identity."__EFMigrationsHistory"`. No modifica esquemas ajenos. Los UUID los genera el backend; no hay FK hacia otras APIs. Control de cambios concurrentes y auditoría administrativa.

## Contrato para los módulos

| Método y ruta | Permiso / función |
|---|---|
| POST /api/auth/register | Público; solo Alumno. `email`, `password`, `displayName`. |
| POST /api/auth/login | Público; `email`, `password`. |
| POST /api/auth/logout | Usuario; 204, el cliente debe descartar el token. |
| GET /api/auth/me | Usuario; consulta su perfil. |
| PATCH /api/auth/me | Usuario; `displayName`. No modifica correo, rol ni estado. |
| GET /api/users | Admin; filtros `search`, `role`, `isActive`, `page`, `pageSize`. |
| GET /api/users/{id} | Admin; consulta de usuario. |
| GET /api/users/{id}/status | Usuario propietario o admin; los servicios propagan el JWT del usuario. |
| PATCH /api/users/{id}/role | Admin; `role`: Alumno, Profesor o Administrador. |
| PATCH /api/users/{id}/status | Admin; `isActive`: boolean. |

`POST /api/auth/login` responde:

```json
{
  "accessToken": "JWT emitido por Identity",
  "tokenType": "Bearer",
  "expiresIn": 900,
  "userId": "UUID del usuario",
  "role": "Alumno"
}
```

JWT: algoritmo RS256, issuer `skillpath-identity`, audience `skillpath-api`, `sub` UUID, `role` exacto, `iat`, `exp` (15 minutos), `jti` y `ver` (versión de acceso). Las cinco APIs deben recibir la **clave pública** confiable del ambiente; nunca firmar tokens ni desactivar las validaciones. Validar firma, algoritmo, emisor, audiencia y expiración. El rol se deriva del token, no del cuerpo. Desactivar o cambiar un rol invalida la sesión en Identity; para operaciones protegidas, cada API consulta el estado con el JWT vigente y deniega si se rechaza o no está disponible. `GET /api/users/{id}/status` responde `{ userId, isActive, role }` o rechaza el acceso, no divulga información personal.

Cierre de sesión: el frontend elimina el JWT; no hay refresh tokens ni revocación inmediata por logout, de acuerdo con el MVP. Al cambiar rol o estado se rota `ver`; el token anterior no permite operar en Identity. No guardar tokens de producción en repositorios ni logs.

## Pruebas

```bash
dotnet restore Identity.slnx
dotnet build Identity.slnx
dotnet test Identity.slnx --filter "Category!=Integration"
```

Para la prueba HTTP completa, crea una **base PostgreSQL de pruebas vacía y desechable** y configura `IDENTITY_TEST_CONNECTION` con su conexión (no usar desarrollo compartido ni producción). Después ejecuta:

```bash
dotnet test Identity.slnx --filter "Category=Integration"
```

La prueba aplica la migración, genera una clave RSA y credenciales efímeras, prueba registro, duplicado, login, roles, perfil, autorización y desactivación. Usa datos aleatorios; no borra bases.

## Historias

- HU-05: registro (#8).
- HU-06: inicio y cierre de sesión (#7).
- HU-07: consulta y edición de perfil (#6).
- HU-08: roles y control de acceso (#5).
- HU-09: administración de usuarios (#9).

Decisiones del MVP: perfil cambia únicamente el nombre; contraseña mínima de 12 caracteres; no se permite que un admin cambie su propio estado/rol; solo el administrador inicial se crea con configuración privada. La API no inicia una sesión con cuentas desactivadas, ni devuelve hashes. Pagos, cursos, evaluaciones, tutores y soporte conservan sus propias APIs. La interfaz Angular y el Compose compartido se entregan en fase de integración.
