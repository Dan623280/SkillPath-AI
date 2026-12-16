# Soporte | SkillPath AI

Interfaz local para reportar incidencias, consultar las solicitudes propias y abrir
la bandeja administrativa. El código del módulo está en src/app/support para
integrarlo posteriormente con el frontend y la sesión del equipo.

Con ComplaintsAPI escuchando en http://localhost:5087, ejecuta en esta carpeta:

    npm ci
    npm start

Abre http://localhost:4200 para crear una cuenta local o iniciar sesión. El backend de desarrollo necesita PostgreSQL y la clave LocalIdentity:SigningKey en sus secretos de usuario.
El proxy de Angular reenvía las rutas /api al backend local.
