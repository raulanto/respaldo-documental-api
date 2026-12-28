# Guía de uso de los endpoints

Esta API usa JSON y, salvo las lecturas públicas y las rutas de autenticación
indicadas, requiere un token JWT. En desarrollo, la URL base es
`http://localhost:5227`; Swagger está disponible en `/swagger`.

## Respuestas y autenticación

Las respuestas de la API suelen tener esta estructura:

```json
{
  "success": true,
  "message": "Operación exitosa",
  "data": {},
  "errors": null,
  "pagination": null,
  "timestamp": "2026-11-13T20:00:00Z"
}
```

En las listas paginadas, `pagination` contiene `page`, `pageSize`,
`totalItems`, `totalPages`, `hasNextPage` y `hasPreviousPage`. Para una petición
protegida, envía el token obtenido en el inicio de sesión:

```http
Authorization: Bearer <token>
```

Los permisos se conceden mediante roles. Las rutas que requieren un permiso
devuelven `403 Forbidden` si el usuario autenticado no lo tiene.

## Autenticación: `/api/auth`

| Método y ruta | Acceso | Uso |
|---|---|---|
| `POST /api/auth/register` | Público | Solicitar una cuenta con `nombreUsuario`, `correo` y `password`. Queda inactiva y no devuelve tokens. |
| `POST /api/auth/login` | Público | Iniciar sesión con `usernameOrEmail` y `password`. `403` si la cuenta no está activa; `429` tras 5 intentos fallidos por cuenta e IP en 15 minutos. |
| `POST /api/auth/refresh` | Público | Renovar la sesión con `refreshToken`; reemplaza ambos tokens con los de la respuesta. |
| `POST /api/auth/logout` | Público | Revocar el `refreshToken` enviado. |
| `PUT /api/auth/cambiar-password` | JWT + `usuarios.editar` | Cambiar la contraseña de otro usuario mediante `userId` y `newPassword`. Cierra todas las sesiones de ese usuario. |
| `PUT /api/auth/actualizar-password` | JWT | Cambiar la contraseña propia con `currentPassword` y `newPassword`. Cierra las demás sesiones y devuelve `token`, `refreshToken` y `profile` nuevos, que reemplazan a los actuales. |
| `PUT /api/auth/nombre-usuario` | JWT | Cambiar el nombre de usuario propio: `{ "nombreUsuario": "jperez" }` (3 a 50 caracteres, sin espacios ni `@`). Devuelve el perfil. `409` si ya está en uso. El token actual conserva el nombre anterior hasta el siguiente refresh. |
| `PUT /api/auth/foto-perfil` | JWT | Subir (o reemplazar) la foto de perfil propia: `multipart/form-data`, campo `file` (PNG/JPG/WEBP/GIF, hasta 5 MB). Devuelve el perfil con `fotoPerfilUrl` actualizado; borra la foto anterior. |
| `DELETE /api/auth/foto-perfil` | JWT | Quitar la foto de perfil propia. Devuelve el perfil con `fotoPerfilUrl: null`. |
| `GET /api/auth/perfil` | JWT | Obtener perfil, roles, permisos, área, cargo y `fotoPerfilUrl` del usuario autenticado. |
| `GET /api/auth/usuarios` | JWT + `usuarios.editar` | Listar identificadores, nombres, `fotoPerfilUrl` y los IDs/nombres de área y cargo. |
| `PATCH /api/auth/usuarios/{id}/area-cargo` | JWT + `usuarios.editar` | Asignar o limpiar el área y cargo usando IDs. |

Ejemplos:

```http
### Registrar
POST http://localhost:5227/api/auth/register
Content-Type: application/json

{
  "nombreUsuario": "ana",
  "correo": "ana@ejemplo.com",
  "password": "Cambiar-esta-clave"
}

### Iniciar sesión
POST http://localhost:5227/api/auth/login
Content-Type: application/json

{
  "usernameOrEmail": "ana",
  "password": "Cambiar-esta-clave"
}

### Renovar sesión
POST http://localhost:5227/api/auth/refresh
Content-Type: application/json

{
  "refreshToken": "<refreshToken-anterior>"
}

### Cerrar sesión
POST http://localhost:5227/api/auth/logout
Content-Type: application/json

{
  "refreshToken": "<refreshToken>"
}
```

El inicio de sesión devuelve `data.token`, `data.refreshToken` y `data.profile`.
Usa `data.token` como Bearer token en las llamadas protegidas. El registro crea
cuentas inactivas y sin permisos; un administrador debe activarlas y asignarles roles.
`login` y `register` admiten 30 solicitudes por IP y minuto.

`PUT /api/auth/cambiar-password` recibe el `userId` en el cuerpo y exige el
permiso `usuarios.editar`: sin token responde `401` y sin el permiso, `403`.
Para un usuario que cambia su propia contraseña, usa
`PUT /api/auth/actualizar-password`.

Los tres cambios de contraseña revocan los refresh tokens del usuario. Un token de
acceso ya emitido sigue siendo válido hasta que vence (`JwtSettings:ExpirationMinutes`).

```http
### Cambiar la contraseña de otro usuario
PUT http://localhost:5227/api/auth/cambiar-password
Authorization: Bearer <token-con-usuarios.editar>
Content-Type: application/json

{
  "userId": "12",
  "newPassword": "Nueva-clave-segura"
}

### Cambiar la contraseña propia
PUT http://localhost:5227/api/auth/actualizar-password
Authorization: Bearer <token>
Content-Type: application/json

{
  "currentPassword": "Clave-anterior",
  "newPassword": "Nueva-clave-segura"
}
```

Ejemplos protegidos:

```http
### Consultar el propio perfil
GET http://localhost:5227/api/auth/perfil
Authorization: Bearer <token>

### Listar usuarios y su área/cargo
GET http://localhost:5227/api/auth/usuarios
Authorization: Bearer <token-con-usuarios.editar>

### Actualizar área y cargo
PATCH http://localhost:5227/api/auth/usuarios/12/area-cargo
Authorization: Bearer <token-con-usuarios.editar>
Content-Type: application/json

{
  "areaId": 2,
  "cargoId": 8
}
```

Envía ambos IDs como `null` para limpiar la asignación. Si se indica un cargo,
también debe indicarse su área y ambos IDs deben estar activos y relacionados.

## Administración de áreas, usuarios, roles y permisos

Todas estas rutas requieren JWT. Los cambios se autorizan con permisos
heredados de roles:

| Método y ruta | Permiso | Uso |
|---|---|---|
| `GET /api/areas` | JWT | Listar áreas activas. |
| `GET /api/areas/{id}` | JWT | Consultar un área, incluso si está inactiva. |
| `POST /api/areas` | `areas.editar` | Crear área. |
| `PUT /api/areas/{id}` | `areas.editar` | Renombrar, editar y activar/desactivar área. |
| `DELETE /api/areas/{id}` | `areas.editar` | Desactivar área sin borrar referencias. |
| `GET /api/areas/{areaId}/cargos` | JWT | Listar cargos activos de un área activa. |
| `GET /api/areas/{areaId}/cargos/{cargoId}` | JWT | Consultar un cargo. |
| `POST /api/areas/{areaId}/cargos` | `areas.editar` | Crear cargo dentro del área. |
| `PUT /api/areas/{areaId}/cargos/{cargoId}` | `areas.editar` | Editar y activar/desactivar cargo. |
| `DELETE /api/areas/{areaId}/cargos/{cargoId}` | `areas.editar` | Desactivar cargo sin borrar referencias. |
| `GET /api/usuarios` | `usuarios.editar` | Listar usuarios, área/cargo, roles y permisos heredados. |
| `GET /api/usuarios/{id}` | `usuarios.editar` | Consultar usuario. |
| `POST /api/usuarios` | `usuarios.editar` | Crear usuario con contraseña y asignación opcional. |
| `PUT /api/usuarios/{id}` | `usuarios.editar` | Editar usuario, estado y área/cargo. |
| `DELETE /api/usuarios/{id}` | `usuarios.editar` | Desactivar usuario; no elimina el registro. |
| `PUT /api/usuarios/{id}/password` | `usuarios.editar` | Restablecer contraseña administrativa. Cierra todas las sesiones de ese usuario. |
| `GET /api/usuarios/{id}/roles` | `usuarios.roles.editar` | Consultar roles asignados al usuario. |
| `POST /api/usuarios/{id}/roles/{roleId}` | `usuarios.roles.editar` | Asignar un rol activo. |
| `DELETE /api/usuarios/{id}/roles/{roleId}` | `usuarios.roles.editar` | Quitar la asignación de rol. |
| `GET /api/roles` y `GET /api/roles/{id}` | `roles.editar` o `usuarios.roles.editar` | Consultar roles. |
| `POST /api/roles` | `roles.editar` | Crear rol. |
| `PUT /api/roles/{id}` | `roles.editar` | Editar o activar/desactivar rol. |
| `DELETE /api/roles/{id}` | `roles.editar` | Desactivar rol sin borrar sus asignaciones. |
| `GET /api/permisos` | `roles.editar` | Listar permisos disponibles para asignar. |
| `GET /api/roles/{id}/permisos` | `roles.editar` | Consultar permisos de un rol. |
| `POST /api/roles/{id}/permisos/{permissionId}` | `roles.editar` | Asignar permiso a rol. |
| `DELETE /api/roles/{id}/permisos/{permissionId}` | `roles.editar` | Quitar permiso de rol. |

Las áreas y cargos se relacionan por IDs. Para un usuario, `cargoId` debe
pertenecer al `areaId`; ambos pueden ser `null` para quitar su asignación. La
desactivación es lógica para preservar documentos y registros históricos. Los
permisos de un usuario se calculan desde sus roles activos.

Ejemplos de las operaciones principales:

```http
### Crear área (areas.editar)
POST http://localhost:5227/api/areas
Authorization: Bearer <token>
Content-Type: application/json

{
  "nombre": "Operaciones",
  "descripcion": "Área de operaciones"
}

### Crear cargo dentro del área 2 (areas.editar)
POST http://localhost:5227/api/areas/2/cargos
Authorization: Bearer <token>
Content-Type: application/json

{
  "nombre": "Analista",
  "descripcion": null
}

### Crear usuario (usuarios.editar)
POST http://localhost:5227/api/usuarios
Authorization: Bearer <token>
Content-Type: application/json

{
  "nombreUsuario": "ana",
  "correo": "ana@ejemplo.com",
  "password": "Cambiar-esta-clave",
  "areaId": 2,
  "cargoId": 8
}

### Asignar rol 3 al usuario 12 (usuarios.roles.editar)
POST http://localhost:5227/api/usuarios/12/roles/3
Authorization: Bearer <token>

### Asignar permiso 5 al rol 3 (roles.editar)
POST http://localhost:5227/api/roles/3/permisos/5
Authorization: Bearer <token>
```

Consulta primero `GET /api/areas` y `GET /api/areas/{areaId}/cargos` para
obtener IDs válidos, `GET /api/permisos` para elegir un permiso y
`GET /api/roles` para seleccionar un rol.

## Blogs y documentos: `/api/blogs`

Las categorías válidas al crear contenido son `BLOG`, `CIRCULARES`, `MANUALES`,
`PROCEDIMIENTOS`, `POLITICAS`, `CODIGOS`, `REGLAMENTOS`, `LINEAMIENTOS`, `GUIAS`, `PLANES` y `PROGRAMAS`. La categoría no se cambia al editar. Las
solicitudes de creación y edición usan el formato Markdown de blogs.

| Método y ruta | Acceso | Uso |
|---|---|---|
| `POST /api/blogs` | JWT + `blogs.crear` | Crear blog o documento. Con `borrador: true` (documentos) guarda una versión `BORRADOR` sin enviarla a validación ni publicarla; el grupo y los apartados son opcionales. |
| `GET /api/blogs` | JWT + `blogs.ver-todos`, o el permiso de la categoría filtrada | Listar contenido con filtros y paginación. |
| `GET /api/blogs/disponibles` | JWT | Listar documentos publicados y validados visibles para el usuario según su audiencia. |
| `GET /api/blogs/conteos` | JWT | Total por categoría de lo que el usuario vería en `GET /api/blogs?categoria=` (badges del menú): `[{ "categoria": "MANUALES", "total": 12 }]`. Solo las categorías que puede listar (todas con `blogs.ver-todos`; si no, las de sus permisos `blog-ver-*`); sin `blogs.ver-todos` excluye lo `PRIVADO` ajeno. |
| `GET /api/blogs/pendientes-validacion` | JWT + `documentos.aprobar` o revisor asignado | Consultar documentos con versiones pendientes que el usuario puede revisar. |
| `GET /api/blogs/pendientes-validacion/versiones` | JWT | Listar versiones pendientes con `blogId`, ID de versión y estado individual de cada revisor. |
| `GET /api/blogs/mis-blogs` | JWT + `blogs.crear` o `blogs.ver-todos` | Listar contenido propio. |
| `GET /api/blogs/{id}` | JWT | Obtener el detalle. El autor y revisores pueden consultar borradores; la lectura publicada también respeta el acceso del documento. |
| `GET /api/blogs/{id}/pdf` | JWT + autor o `blogs.pdf.descargar` | Descargar el PDF adjunto (`contenidoPdfMediaId`) como archivo (`Content-Disposition: attachment`), leído del disco en vez de la URL estática `/uploads`. `404` si no tiene PDF o el archivo no está disponible. |
| `GET /api/blogs/{id}/versiones` | JWT + autor, revisor asignado, `blogs.ver-todos` o `documentos.aprobar` | Consultar el historial, contenido, grupo y validaciones individuales. |
| `GET /api/blogs/{id}/versiones/{versionId}` | Mismos permisos del historial | Consultar una versión específica. |
| `POST /api/blogs/{id}/versiones` | JWT + autor o `blogs.editar` | Crear una nueva versión de documento y asignarla a un grupo revisor. |
| `POST /api/blogs/{id}/versiones/{versionId}/validaciones` | JWT + integrante asignado a esa versión | Registrar la validación individual del usuario autenticado. |
| `POST /api/blogs/{id}/versiones/{versionId}/publicar` | JWT + autor o `blogs.publicar` | Publicar una versión después de la validación unánime. |
| `POST /api/blogs/{id}/versiones/{versionId}/reactivar` | JWT + autor o `blogs.publicar` | Reactivar una versión reemplazada (`REEMPLAZADO`): vuelve a ser el contenido publicado del documento y la versión publicada actual pasa a `REEMPLAZADO`. No requiere nueva validación de revisores. |
| `PUT /api/blogs/{id}` | JWT + autor o `blogs.editar` | En blogs, actualizar contenido. En documentos, crear una versión pendiente; el contenido publicado no cambia hasta publicar la versión aprobada. Con `borrador: true` guarda/actualiza la versión `BORRADOR`; si ya hay un borrador, `borrador: false` lo envía a validación (o publica la circular sin grupo). |
| `DELETE /api/blogs/{id}` | JWT + autor o `blogs.eliminar` | Eliminar lógicamente el contenido. |
| `PATCH /api/blogs/{id}/estado` | JWT + autor o `blogs.editar`/`blogs.publicar` según el estado | Cambiar estado de blogs; para documentos, publicar mediante la ruta de publicar versión. |
| `POST /api/blogs/{id}/validaciones` | JWT + `documentos.aprobar` y revisor asignado | Ruta compatible que valida la versión documental pendiente más reciente. |
| `PATCH /api/blogs/{id}/visibilidad` | JWT + autor o `blogs.compartir` | Cambiar a `PRIVADO`, `INVITADOS` o `PUBLICO`. |
| `PATCH /api/blogs/{id}/versiones/{versionId}/etiqueta` | JWT + autor o `documentos.versiones.editar` | Cambiar el número visible de la versión: `{ "etiqueta": "2.1.2" }` (1 a 4 números separados por puntos; acepta prefijo `v`). `409` si otra versión del documento ya lo usa. No toca contenido ni estado. |
| `POST /api/blogs/{id}/versiones/{versionId}/duplicar` | JWT + autor o `documentos.versiones.editar` | Crear un `BORRADOR` copiando contenido, grupo y apartados de esa versión; cuerpo opcional `{ "etiqueta": "2.2.0" }`. `409` si ya hay un borrador. |
| `POST /api/blogs/{id}/versiones/{versionId}/enviar` | JWT + autor o `documentos.versiones.editar` | Enviar un `BORRADOR` a validación (o publicar la circular sin grupo). `400` si le falta grupo o apartados; `409` si no es borrador. |
| `PATCH /api/blogs/{id}/versiones/{versionId}/descripcion` | JWT + autor o `documentos.versiones.editar` | Editar la descripción de la modificación del control de cambios: `{ "descripcion": "..." }` (hasta 1000; vacía o `null` = se muestran los apartados afectados). No crea versión ni pasa por revisión. |
| `DELETE /api/blogs/{id}/versiones/{versionId}` | JWT + autor o `documentos.versiones.eliminar` | Eliminar una versión (borrado lógico, `204`). `409` si es la `PUBLICADO` vigente. |
| `PATCH /api/blogs/{id}/plantilla` | JWT + autor o `blogs.editar` | Cambiar solo la plantilla visual (`{ "plantillaId": "..." }`, `null` = sin plantilla). Se aplica de inmediato, aunque esté publicado o tenga una versión en revisión: no crea versión, no pasa por revisión ni notifica. `400` si la plantilla no existe. |
| `PATCH /api/blogs/{id}/destino` | JWT + autor o `blogs.editar` | Reemplazar las áreas/cargos destino de un documento y, opcionalmente, su `visibilidad`, sin crear versión ni tocar el contenido. |
| `POST /api/blogs/media` | JWT + `blogs.crear` o `blogs.editar` | Subir una imagen o video como `multipart/form-data`, campo `file`. |
| `GET /api/blogs/leer/{slug}` | Público, sujeto a las reglas de acceso | Leer un contenido publicado mediante su slug. Los documentos dirigidos a áreas/cargos requieren usuario autenticado y coincidencia con al menos un destino. Esta lectura y las de `compartido`/`invitacion` incluyen `controlCambios`: `[{ "versionId", "version", "fecha", "responsable", "descripcion" }]` con las versiones publicadas (vigente y reemplazadas), de la más antigua a la más reciente. |
| `GET /api/blogs/compartido/{token}?codigo=...` | Público, limitado a 20 solicitudes por IP/minuto | Leer mediante enlace compartido; `codigo` se envía si el enlace está protegido. Vale aunque el contenido sea `PRIVADO` o tenga destinos, si está publicado. |
| `GET /api/blogs/invitacion/{token}?codigo=...` | Público, limitado a 20 solicitudes por IP/minuto | Leer con el token de una invitación, sin sesión. La primera lectura la marca `ACEPTADA`; cada lectura cuenta para `maxUsos`. `403` si falta el código o es incorrecto; `404` si es inválida, revocada o vencida; `409` si el contenido aún no se publica; `410` si se agotaron las lecturas. |
| `GET /api/blogs/{id}/vistas` | JWT + autor o `blogs.ver-todos` | Conteo de vistas: total, anónimas y desglose por usuario (veces, primera y última vista). |
| `POST /api/blogs/{id}/acuse` | JWT | Acuse de enterado: registra que el usuario autenticado ya leyó una circular publicada (solo circulares). Idempotente. |
| `GET /api/blogs/{id}/acuses` | JWT + autor o `blogs.ver-todos` | Lista quién confirmó haber leído la circular y cuándo. |
| `GET /api/blogs/{id}/enlaces` | JWT + autor o `blogs.compartir` | Listar los enlaces del contenido con su `url` del lector público y, si tiene, su `codigo` de acceso. Leer por enlace exige el código aunque quien lo abra tenga sesión de autor. |
| `POST /api/blogs/{id}/enlaces` | JWT + autor o `blogs.compartir` | Crear enlace de lectura, opcionalmente con vencimiento, máximo de usos y código. |
| `DELETE /api/blogs/{id}/enlaces/{linkId}` | JWT + autor o `blogs.compartir` | Revocar un enlace (deja de funcionar; sigue en el listado como revocado). |
| `DELETE /api/blogs/{id}/enlaces/{linkId}/permanente` | JWT + autor o `blogs.compartir` | Eliminar el enlace definitivamente (`204`). |
| `GET /api/blogs/{id}/invitaciones` | JWT + autor o `blogs.compartir` | Listar invitaciones del contenido. |
| `POST /api/blogs/{id}/invitaciones` | JWT + autor o `blogs.compartir` | Invitar a un usuario o correo (exactamente uno) y enviarle por correo el enlace de acceso. Acepta `codigo` (obligatorio si es por `email`; va en el correo) y `maxUsos` (máximo de lecturas). |
| `DELETE /api/blogs/{id}/invitaciones/{invitationId}` | JWT + autor o `blogs.compartir` | Revocar una invitación. |
| `DELETE /api/blogs/{id}/invitaciones/{invitationId}/permanente` | JWT + autor o `blogs.compartir` | Eliminar la invitación definitivamente (`204`). |
| `GET /api/blogs/plantillas` | JWT | Listar plantillas de estilo visual disponibles. |
| `GET /api/blogs/plantillas/{id}` | Público | Consultar una plantilla (solo estilos; la usa el lector público). |
| `POST /api/blogs/plantillas` | JWT + `blogs.editar` | Crear una plantilla. |
| `PUT /api/blogs/plantillas/{id}` | JWT + `blogs.editar` | Reemplazar una plantilla completa (incluye renombrar). |
| `DELETE /api/blogs/plantillas/{id}` | JWT + `blogs.editar` | Eliminar una plantilla. Los blogs que la usaban quedan con `plantillaId = null`. |

### Grupos de revisión: `/api/documentos/grupos-revision`

La administración requiere `documentos.grupos.editar`. La consulta de grupos
también está disponible para usuarios con `documentos.aprobar`. Cada versión
copia su lista de revisores al crearse: modificar posteriormente el grupo no
cambia quién debe validar una versión que ya está pendiente.

| Método y ruta | Acceso | Uso |
|---|---|---|
| `GET /api/documentos/grupos-revision` | JWT + `documentos.grupos.editar` o `documentos.aprobar` | Listar grupos y miembros; los administradores también ven grupos inactivos. |
| `GET /api/documentos/grupos-revision/{groupId}` | Mismo permiso de consulta | Obtener un grupo y sus usuarios; un revisor solo puede consultar grupos activos. |
| `POST /api/documentos/grupos-revision` | JWT + `documentos.grupos.editar` | Crear grupo con `{ "nombre": "Comité documental" }`. |
| `PUT /api/documentos/grupos-revision/{groupId}` | JWT + `documentos.grupos.editar` | Renombrar y activar/desactivar un grupo. Cuerpo: `{ "nombre": "Comité documental", "activo": true }`. |
| `POST /api/documentos/grupos-revision/{groupId}/usuarios/{userId}` | JWT + `documentos.grupos.editar` | Agregar un usuario activo al grupo. Repite la llamada para cada usuario. |
| `DELETE /api/documentos/grupos-revision/{groupId}/usuarios/{userId}` | JWT + `documentos.grupos.editar` | Quitar al usuario; versiones existentes conservan sus revisores. |

Ejemplo de administración: crea el grupo, agrega a cada usuario activo usando
su ID (`GET /api/usuarios` requiere `usuarios.editar`) y consulta el grupo para
confirmar sus miembros. Un grupo debe tener al menos un usuario antes de
asignarlo a una versión.

### Crear un blog o documento

Campos: `titulo` (máximo 250 caracteres), `descripcion` (500), `contenidoMd`
(máximo 1 MB), `portadaUrl`, `etiquetas` y `mediaIds`. La categoría opcional
por omisión es `BLOG`. Los documentos que no sean blogs quedan pendientes de
validación. Al crear un documento se debe incluir `grupoRevisionId` y
`apartadosAfectados`; la versión inicial guarda el contenido y se asigna a
todos los usuarios activos del grupo.

**Excepción: `CIRCULARES`.** El grupo revisor es opcional. Si se envía
`grupoRevisionId` (con `apartadosAfectados`), la circular sigue el mismo flujo
de versión/validación que el resto de documentos. Si **no** se envía, la
circular se publica de inmediato (`estado: PUBLICADO`) sin pasar por
aprobación (`estadoAprobacion: NO_REQUERIDA`); editarla más tarde sin grupo la
sigue actualizando directamente, y editarla indicando un grupo la manda a
revisión como corrección pendiente.

Cualquier blog o documento puede llevar como contenido Markdown
(`contenidoMd`) o un PDF (`contenidoPdfMediaId`), o ambos. El PDF se sube
primero con `POST /api/blogs/media` (acepta `application/pdf`, hasta 20 MB);
el `id` devuelto se envía en `contenidoPdfMediaId` — no es necesario
repetirlo también en `mediaIds`, la API lo asocia automáticamente. Al leer el
contenido, el PDF reemplaza al Markdown renderizado.

`CIRCULARES`, `MANUALES`, `PROCEDIMIENTOS`, `POLITICAS`, `CODIGOS`, `REGLAMENTOS`, `LINEAMIENTOS`, `GUIAS`, `PLANES` y `PROGRAMAS` aceptan
las listas `areaDestinoIds` y `cargoDestinoIds`. Cada ID debe corresponder a un
área o cargo activo. Si se envía cualquier destino, el documento se entrega a
usuarios que coincidan con **al menos uno** de los destinos. No es necesario
enviar el área padre junto con un cargo. Los campos antiguos `areaDestinoId` y
`cargoDestinoId` siguen aceptándose para clientes existentes y equivalen a una
lista de un elemento; las respuestas incluyen los destinos completos en
`areasDestino` y `cargosDestino`, además de los campos antiguos con el primer
destino.

Los campos `codigo`, `tipoProceso`, `macroproceso` y `subproceso` son
metadatos opcionales de clasificación (pensados para CIRCULARES, MANUALES,
PROCEDIMIENTOS, POLITICAS, CODIGOS, REGLAMENTOS, LINEAMIENTOS, GUIAS, PLANES y PROGRAMAS); se omiten o envían `null` si no aplican y no son
obligatorios para crear un blog o documento.

`plantillaId` es opcional y asocia el blog/documento a una plantilla de estilo
visual (ver "Plantillas de documento" más abajo). Debe ser el `id` de una
plantilla existente o `null`; si no existe, la API responde `400`.

```http
POST http://localhost:5227/api/blogs
Authorization: Bearer <token-con-blogs.crear>
Content-Type: application/json

{
  "titulo": "Procedimiento de respaldo documental",
  "descripcion": "Instrucciones para resguardar expedientes.",
  "contenidoMd": "# Objetivo\nDescribir el procedimiento.",
  "portadaUrl": null,
  "etiquetas": ["respaldo"],
  "categoria": "PROCEDIMIENTOS",
  "codigo": "PRO-001",
  "tipoProceso": "Operativo",
  "macroproceso": "Gestión documental",
  "subproceso": "Respaldo de expedientes",
  "plantillaId": "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4",
  "grupoRevisionId": 4,
  "apartadosAfectados": ["Objetivo", "Responsabilidades"],
  "areaDestinoIds": [2, 3],
  "cargoDestinoIds": [8, 9],
  "mediaIds": []
}
```

Las áreas y cargos se combinan con lógica **OR**. En el ejemplo, el documento
queda disponible para usuarios de las áreas 2 o 3, o que tengan los cargos 8 o
9. Envía ambas listas vacías u omítelas para no restringir por audiencia.

Circular con PDF y sin grupo revisor (se publica de inmediato):

```http
POST http://localhost:5227/api/blogs/media
Authorization: Bearer <token-con-blogs.crear>
Content-Type: multipart/form-data; boundary=----Boundary

------Boundary
Content-Disposition: form-data; name="file"; filename="circular-01.pdf"
Content-Type: application/pdf

<contenido binario del PDF>
------Boundary--

POST http://localhost:5227/api/blogs
Authorization: Bearer <token-con-blogs.crear>
Content-Type: application/json

{
  "titulo": "Circular 01-2026: horario especial",
  "descripcion": "Horario especial de atención.",
  "contenidoMd": "",
  "portadaUrl": null,
  "etiquetas": ["horarios"],
  "categoria": "CIRCULARES",
  "contenidoPdfMediaId": 57
}
```

La respuesta ya trae `estado: "PUBLICADO"` y `contenidoPdfUrl` apuntando al
archivo. A partir de ahí, cualquier usuario autenticado puede confirmar su
lectura con `POST /api/blogs/{id}/acuse`.

### Listas y filtros

`GET /api/blogs`, `/api/blogs/mis-blogs`, `/api/blogs/disponibles` y
`GET /api/blogs/pendientes-validacion` aceptan `page` (por omisión 1),
`pageSize` (por omisión 20, máximo 100), `search` y `categoria`. La lista
general también admite `estado` y `etiqueta`. La búsqueda se aplica al título;
la etiqueta puede ser su nombre o slug.

```http
GET http://localhost:5227/api/blogs/disponibles?categoria=PROCEDIMIENTOS&page=1&pageSize=20
Authorization: Bearer <token>
```

`GET /api/blogs?categoria=...` (listado completo, no el de audiencia) acepta
además un permiso específico por categoría en vez de `blogs.ver-todos`:
`blog-ver-circulares`, `blog-ver-procedimientos`, `blog-ver-manuales`,
`blog-ver-politicas`, `blog-ver-codigos`, `blog-ver-reglamentos`,
`blog-ver-lineamientos`, `blog-ver-guias`, `blog-ver-planes` y `blog-ver-programas`. Sin filtro de categoría (o con `categoria=BLOG`,
que no tiene permiso dedicado) sigue exigiendo `blogs.ver-todos`.

### Revisar y publicar una versión documental

Consulta `GET /api/blogs/pendientes-validacion/versiones` para obtener los IDs
exactos del documento y su versión, además del estado de cada revisor. Cada
integrante asignado valida por separado. La versión solo cambia a
`VALIDADO` cuando todos los revisores la aprobaron; después el autor o un
usuario con `blogs.publicar` la publica. Mientras hay cambios pendientes, los
lectores siguen viendo el contenido de la última versión publicada.

```http
GET http://localhost:5227/api/blogs/pendientes-validacion/versiones?page=1&pageSize=20
Authorization: Bearer <token-del-revisor-o-documentos.aprobar>

POST http://localhost:5227/api/blogs/42/versiones/81/validaciones
Authorization: Bearer <token-del-revisor-asignado>

POST http://localhost:5227/api/blogs/42/versiones/81/publicar
Authorization: Bearer <token-del-autor-o-blogs.publicar>
```

Para volver a una versión anterior (`GET /api/blogs/{id}/versiones` muestra su
estado como `REEMPLAZADO`), usa `POST /api/blogs/{id}/versiones/{versionId}/reactivar`.
No crea una versión nueva ni exige revalidación: intercambia el estado entre
la versión reactivada (pasa a `PUBLICADO`) y la que estaba vigente (pasa a
`REEMPLAZADO`), y copia su contenido/etiquetas/medios al documento.

```http
POST http://localhost:5227/api/blogs/42/versiones/75/reactivar
Authorization: Bearer <token-del-autor-o-blogs.publicar>
```

`GET /api/blogs/disponibles` incluye un documento dirigido si el usuario
pertenece a cualquiera de las áreas seleccionadas o tiene cualquiera de los
cargos seleccionados. Sin destinos, los manuales, procedimientos, códigos, reglamentos, lineamientos, guías, planes y programas siguen
disponibles para usuarios activos autenticados; circulares y políticas
conservan sus reglas de visibilidad (`PUBLICO` o invitación aceptada).

### Editar y cambiar estado/visibilidad

El cuerpo de `PUT /api/blogs/{id}` para un documento también requiere
`grupoRevisionId` y `apartadosAfectados`. Esta operación conserva intacta la
versión publicada y crea una revisión nueva. `POST /api/blogs/{id}/versiones`
acepta el mismo contenido para crear explícitamente una versión. El historial
incluye número, estado, contenido, etiquetas, medios, apartados, grupo,
responsable, fecha y validaciones individuales.

```http
PUT http://localhost:5227/api/blogs/42
Authorization: Bearer <token-del-autor-o-blogs.editar>
Content-Type: application/json

{
  "titulo": "Procedimiento actualizado",
  "descripcion": null,
  "contenidoMd": "# Versión nueva",
  "portadaUrl": null,
  "etiquetas": ["respaldo"],
  "codigo": "PRO-001",
  "tipoProceso": "Operativo",
  "macroproceso": "Gestión documental",
  "subproceso": "Respaldo de expedientes",
  "plantillaId": "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4",
  "mediaIds": []
}

PATCH http://localhost:5227/api/blogs/42/visibilidad
Authorization: Bearer <token-del-autor-o-blogs.compartir>
Content-Type: application/json

{
  "visibilidad": "INVITADOS"
}

PATCH http://localhost:5227/api/blogs/42/destino
Authorization: Bearer <token-del-autor-o-blogs.editar>
Content-Type: application/json

{
  "areaDestinoIds": [2, 3],
  "cargoDestinoIds": [8],
  "visibilidad": "PUBLICO"
}

DELETE http://localhost:5227/api/blogs/42
Authorization: Bearer <token-del-autor-o-blogs.eliminar>
```

`PATCH /api/blogs/{id}/destino` reemplaza por completo la lista de áreas y
cargos destino (no es un `PUT` del blog: no cambia título, contenido ni
estado, y en documentos no crea una versión pendiente). Solo aplica a
categorías distintas de `BLOG` (`400` si no); enviar ambas listas vacías u
omitirlas quita toda restricción de audiencia. Cada ID debe ser un área o
cargo activo, igual que al crear. `visibilidad` es opcional (`PRIVADO`,
`INVITADOS` o `PUBLICO`); si se omite se conserva la actual. Un documento
`PRIVADO` solo lo ve su autor aunque tenga destinos (y los revisores mientras
tenga una versión pendiente).

### Medios y lectura

La subida usa `multipart/form-data` y el campo se llama `file`. Se admiten
imágenes y videos validados por extensión, MIME y firma; el límite es 10 MB para
imágenes y 200 MB para videos. La respuesta incluye el ID que se agrega a
`mediaIds` al crear o editar.

```http
POST http://localhost:5227/api/blogs/media
Authorization: Bearer <token-con-permiso-de-creación-o-edición>
Content-Type: multipart/form-data; boundary=----Boundary

------Boundary
Content-Disposition: form-data; name="file"; filename="portada.png"
Content-Type: image/png

<contenido binario del archivo>
------Boundary--

GET http://localhost:5227/api/blogs/leer/procedimiento-de-respaldo-documental

GET http://localhost:5227/api/blogs/compartido/<token>?codigo=<codigo-si-aplica>
```

Los medios asociados también se sirven bajo `/uploads/blog-media/`.
`GET /api/blogs/{id}` incluye el historial de validaciones (`usuarioId` y
`validadoEn`) cuando se consulta el detalle autorizado.

### Conteo de vistas

Cada lectura exitosa por `leer/{slug}` o `compartido/{token}` queda registrada
en `BlogAccesosLog`. `GET /api/blogs/{id}/vistas` resume ese registro: total
de vistas, cuántas fueron anónimas (sin sesión) y, por cada usuario
identificado, cuántas veces vio el contenido y sus fechas de primera y última
vista. Aplica a cualquier categoría (blog o documento).

```http
GET http://localhost:5227/api/blogs/42/vistas
Authorization: Bearer <token-del-autor-o-blogs.ver-todos>
```

```json
{
  "blogId": 42,
  "totalVistas": 15,
  "vistasAnonimas": 3,
  "vistas": [
    { "usuarioId": 7, "veces": 9, "primeraVez": "2026-11-01T10:00:00Z", "ultimaVez": "2026-11-15T09:30:00Z" },
    { "usuarioId": 12, "veces": 3, "primeraVez": "2026-11-05T12:00:00Z", "ultimaVez": "2026-11-10T08:00:00Z" }
  ]
}
```

### Acuse de enterado (solo circulares)

Una vez publicada, cualquier usuario autenticado puede confirmar que ya la
leyó con `POST /api/blogs/{id}/acuse`; la API guarda su `usuarioId` y la fecha
y hora exactas (`enteradoEn`). Es idempotente: si el usuario ya tenía un acuse
registrado, devuelve el mismo `enteradoEn` original sin crear uno nuevo.
Devuelve `400` si el contenido no es una circular y `409` si aún no está
publicada. `GET /api/blogs/{id}/acuses` (autor o `blogs.ver-todos`) lista
quién la ha leído y cuándo — ver también
[CIRCULARES_FLUJO.md](./CIRCULARES_FLUJO.md).

```http
POST http://localhost:5227/api/blogs/42/acuse
Authorization: Bearer <token>

GET http://localhost:5227/api/blogs/42/acuses
Authorization: Bearer <token-del-autor-o-blogs.ver-todos>
```

```json
[
  { "usuarioId": 7, "enteradoEn": "2026-11-16T09:12:00Z" },
  { "usuarioId": 12, "enteradoEn": "2026-11-16T10:03:00Z" }
]
```

### Plantillas de documento: `/api/blogs/plantillas`

Una plantilla define el estilo visual con el que se renderiza un blog o
documento (tamaño de títulos, colores claro/oscuro, tipografía, espaciado,
índice, y visibilidad/estilo del encabezado y del bloque "Estado del
documento"). Son independientes del contenido: un blog solo guarda el
`plantillaId` de la plantilla que usa (ver "Crear un blog o documento"
arriba); borrar una plantilla deja ese campo en `null` en los blogs que la
usaban, no los borra. Consultar (`GET`) solo requiere JWT; crear, editar y
eliminar requieren `blogs.editar`. `POST` y `PUT` reciben el mismo cuerpo
completo; `PUT` también se usa para renombrar.

```http
POST http://localhost:5227/api/blogs/plantillas
Authorization: Bearer <token-con-blogs.editar>
Content-Type: application/json

{
  "nombre": "Plantilla estándar",
  "mostrarIndice": true,
  "tocPosition": "lateral",
  "fuentes": {
    "titulo": "\"Stack Sans Headline\", sans-serif",
    "subtitulo": "\"Stack Sans Headline\", sans-serif",
    "contenido": "Roboto, sans-serif"
  },
  "paragraphFontSize": 1,
  "headings": { "h1": 2.25, "h2": 1.875, "h3": 1.5, "h4": 1.25, "h5": 1.125, "h6": 1 },
  "coloresClaro": {
    "texto": "#1b1b1f",
    "enlaces": "#4f46e5",
    "acento": "#4f46e5",
    "primario": "#4f46e5",
    "tablaEncabezadoFondo": "#eef0f6",
    "tablaEncabezadoTexto": "#1b1b1f",
    "tablaBorde": "#d5d7de",
    "tablaFilaAlterna": "#f6f7fb",
    "citaFondo": "#f4f4f8"
  },
  "coloresOscuro": {
    "texto": "#e4e2e6",
    "enlaces": "#b4c5ff",
    "acento": "#b4c5ff",
    "primario": "#b4c5ff",
    "tablaEncabezadoFondo": "#2a2b33",
    "tablaEncabezadoTexto": "#ffffff",
    "tablaBorde": "#44464f",
    "tablaFilaAlterna": "#23242b",
    "citaFondo": "#24252c"
  },
  "coloresEncabezadosClaro": { "h1": "#1b1b1f", "h2": "#1b1b1f", "h3": "#1b1b1f", "h4": "#1b1b1f", "h5": "#1b1b1f", "h6": "#1b1b1f" },
  "coloresEncabezadosOscuro": { "h1": "#ffffff", "h2": "#ffffff", "h3": "#ffffff", "h4": "#ffffff", "h5": "#ffffff", "h6": "#ffffff" },
  "espaciado": {
    "interlineado": 1.7,
    "espacioParrafo": 1,
    "espacioBloques": 1,
    "espacioListas": 0.25,
    "sangriaListas": 1.5,
    "anchoContenido": 48
  },
  "encabezado": {
    "titulo": true,
    "descripcion": true,
    "codigo": true,
    "tipoProceso": true,
    "macroproceso": true,
    "subproceso": true,
    "estado": true
  },
  "headerStyle": "tarjeta",
  "estadoStyle": "tarjeta",
  "densidad": "normal",
  "tabla": {
    "estilo": "cuadricula",
    "densidad": "normal",
    "tamanoFuente": 0.95,
    "grosorBorde": 1,
    "radioBorde": 0,
    "anchoCompleto": true,
    "resaltarFila": true,
    "encabezadoNegrita": true,
    "encabezadoTransformacion": "ninguna",
    "encabezadoAlineacion": "izquierda"
  },
  "estiloTitulos": {
    "pesoFuente": 700,
    "alturaLinea": 1.25,
    "espaciadoLetras": 0,
    "transformacion": "ninguna",
    "margenSuperior": 1.6,
    "margenInferior": 0.55,
    "decoracion": "ninguna",
    "numeracion": false,
    "niveles": {
      "h1": { "pesoFuente": 700, "transformacion": "ninguna", "decoracion": "ninguna", "alineacion": "heredar", "cursiva": false },
      "h2": { "pesoFuente": 700, "transformacion": "ninguna", "decoracion": "ninguna", "alineacion": "heredar", "cursiva": false },
      "…": "igual para h3, h4, h5 y h6"
    }
  },
  "citas": {
    "estilo": "barra",
    "cursiva": false
  },
  "alineacionContenido": "justificado",
  "pdfViewer": {
    "contenidoInicial": "pdf",
    "mostrarBarraHerramientas": true,
    "permitirImprimir": true,
    "permitirDescargar": true,
    "permitirCopiarTexto": true,
    "mostrarIndice": true,
    "mostrarBuscador": true,
    "permitirRotar": true,
    "mostrarControlesZoom": true,
    "mostrarNavegacionPaginas": true,
    "permitirModoPresentacion": true,
    "zoomInicial": "auto"
  }
}
```

La respuesta agrega `id` (string generado por el backend, p. ej. un GUID sin
guiones), `creadoEn` y `actualizadoEn`. Todas las secciones son obligatorias al
crear y al editar. Valores aceptados:

| Campo | Valores |
|---|---|
| `tocPosition` | `lateral`, `superior`, `dividido` (H1 a la izquierda, H2-H6 de la sección a la derecha, con anterior/siguiente H1 bajo el contenido) |
| `headerStyle` | `tarjeta`, `minimo`, `insignias`, `banner`, `centrado` |
| `estadoStyle` | `tarjeta`, `compacta`, `apilada`, `minimo`, `banner` |
| `densidad`, `tabla.densidad` | `compacta`, `normal`, `amplia` |
| `tabla.estilo` | `cuadricula`, `rayada`, `horizontal`, `minima`, `tarjeta` |
| `tabla.encabezadoTransformacion`, `estiloTitulos.transformacion` | `ninguna`, `mayusculas`, `capitalizar` |
| `tabla.encabezadoAlineacion` | `izquierda`, `centro`, `derecha` |
| `estiloTitulos.decoracion` | `ninguna`, `subrayado`, `barra`, `fondo` |
| `citas.estilo` | `barra`, `tarjeta`, `minima`, `destacada` |
| `alineacionContenido` | `izquierda`, `centro`, `derecha`, `justificado` (por omisión `izquierda`) |
| `estiloTitulos.pesoFuente` | entero entre 100 y 900 |
| `estiloTitulos.niveles` | opcional; objeto con `h1`…`h6`, cada uno con `pesoFuente` (100–900), `transformacion`, `decoracion`, `alineacion` (`heredar`, `izquierda`, `centro`, `derecha`) y `cursiva`. Si se omite, cada nivel usa los valores generales de `estiloTitulos`. |
| `pdfViewer.zoomInicial` | `auto`, `page-fit`, `page-width`, `75`, `100`, `125`, `150`, `200` |
| `pdfViewer.contenidoInicial` | `pdf`, `markdown` |

Los nueve colores de `coloresClaro` y `coloresOscuro` son obligatorios (cadena CSS
de hasta 50 caracteres). Las medidas numéricas no pueden ser negativas, salvo
`estiloTitulos.espaciadoLetras`. Los campos de `fuentes` son cualquier string de
`font-family` CSS, sin validación de lista.

`pdfViewer` controla el visor de contenidos con PDF adjunto (`contenidoPdfMediaId`,
ver "Crear un blog o documento"): sus campos booleanos muestran u ocultan cada
control del visor (barra de herramientas, imprimir, descargar, copiar texto,
índice, buscador, rotar, zoom, navegación de páginas, modo presentación);
`mostrarBarraHerramientas: false` oculta también el resto de botones.
`contenidoInicial` decide, cuando el documento tiene Markdown y PDF a la vez, cuál
se muestra al entrar; el frontend agrega pestañas para cambiar al otro. Con solo
uno de los dos no hay pestañas: se muestra ese.

Las plantillas guardadas antes de agregar tablas, citas, estilo de títulos,
densidad y el visor de PDF se devuelven completas: los campos que les faltan
se rellenan con los valores por omisión del ejemplo anterior (los mismos que
usa el frontend).

```http
GET http://localhost:5227/api/blogs/plantillas
Authorization: Bearer <token>

DELETE http://localhost:5227/api/blogs/plantillas/a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4
Authorization: Bearer <token-con-blogs.editar>
```

### Enlaces compartidos e invitaciones

El cuerpo para crear un enlace acepta `expiraEn` (fecha futura opcional, ISO 8601
con zona horaria, por ejemplo `Z` o `-06:00`; se normaliza a UTC),
`maxUsos` (entero positivo opcional) y `codigo` (opcional). Si se devuelve un
código, guárdalo: solo se muestra al crear el enlace.

Las respuestas de enlaces e invitaciones incluyen `url`, armada con
`EmailSettings:UrlFrontend`. Abre el **lector público** del frontend, un layout
propio que no pasa por el panel ni exige sesión:

| Recurso | URL del frontend | Endpoint que usa |
|---|---|---|
| Enlace | `{UrlFrontend}/blog/compartido/{token}` | `GET /api/blogs/compartido/{token}` |
| Invitación | `{UrlFrontend}/blog/invitacion/{token}` | `GET /api/blogs/invitacion/{token}` |

Respuesta de `POST /enlaces`:

```json
{
  "id": 7,
  "token": "<token>",
  "url": "http://localhost:4200/blog/compartido/<token>",
  "codigo": "Acceso-privado-2026",
  "expiraEn": "2026-12-01T00:00:00Z",
  "maxUsos": 10
}
```

```http
POST http://localhost:5227/api/blogs/42/enlaces
Authorization: Bearer <token-del-autor-o-blogs.compartir>
Content-Type: application/json

{
  "expiraEn": "2026-12-01T00:00:00Z",
  "maxUsos": 10,
  "codigo": "Acceso-privado-2026"
}

GET http://localhost:5227/api/blogs/42/enlaces
Authorization: Bearer <token-del-autor-o-blogs.compartir>

DELETE http://localhost:5227/api/blogs/42/enlaces/7
Authorization: Bearer <token-del-autor-o-blogs.compartir>
```

Para una invitación, envía exactamente uno de `usuarioId` o `email`.
`expiraEn` es opcional, pero si se envía debe incluir zona horaria y ser una fecha
futura; se normaliza a UTC. Al crearla
se deja en la bandeja de salida (`documentos.CorreosSalida`) un correo con el
enlace de acceso: a la dirección indicada o, si es un usuario, a su correo
registrado. Un usuario con una invitación activa para el mismo contenido
devuelve `409`.

```json
{
  "id": 9,
  "token": "<token>",
  "url": "http://localhost:4200/blog/invitacion/<token>",
  "expiraEn": null,
  "correoEnviado": true
}
```

```http
POST http://localhost:5227/api/blogs/42/invitaciones
Authorization: Bearer <token-del-autor-o-blogs.compartir>
Content-Type: application/json

{
  "usuarioId": 12,
  "email": null,
  "expiraEn": null
}

GET http://localhost:5227/api/blogs/42/invitaciones
Authorization: Bearer <token-del-autor-o-blogs.compartir>

DELETE http://localhost:5227/api/blogs/42/invitaciones/9
Authorization: Bearer <token-del-autor-o-blogs.compartir>

GET http://localhost:5227/api/blogs/invitacion/<token>

POST http://localhost:5227/api/invitaciones/<token>/aceptar
Authorization: Bearer <token-del-usuario-invitado>
```

`GET /api/blogs/invitacion/{token}` abre el contenido con el token, sin sesión,
y marca la invitación como `ACEPTADA` en la primera lectura (si quien la abre
tiene sesión y es el destinatario del correo, también se le asocia). El token
es la credencial: no lo compartas fuera del destinatario. `POST /aceptar` se
conserva para aceptar con sesión; requiere el usuario/correo destinatario y
devuelve `404` si la invitación es inválida, vencida o de otro usuario.

## Proyectos: `/api/proyectos`

Un proyecto es una colección con nombre de blogs/documentos **ya existentes** (de cualquier
categoría), guardados por referencia (`blogId`), no por copia. Sirve para agrupar contenido
disperso y compartirlo con un único enlace público. El **autor** (`creadoPorId`) puede
administrar su propio proyecto sin los permisos `proyectos.*`.

| Método y ruta | Acceso | Uso |
|---|---|---|
| `POST /api/proyectos` | JWT + `proyectos.crear` | Crear un proyecto: `nombre`, `descripcion` opcional, `blogIds` opcional para adjuntar documentos desde la creación. |
| `GET /api/proyectos` | JWT | Listar proyectos con paginación y `search` por nombre. Sin `proyectos.ver-todos`, solo los propios. |
| `GET /api/proyectos/{id}` | JWT + autor o `proyectos.ver-todos` | Detalle del proyecto con sus documentos adjuntos (`blogId`, título, slug, categoría, estado). |
| `PUT /api/proyectos/{id}` | JWT + autor o `proyectos.editar` | Renombrar o cambiar la descripción. |
| `DELETE /api/proyectos/{id}` | JWT + autor o `proyectos.eliminar` | Eliminar lógicamente el proyecto (`204`). |
| `POST /api/proyectos/{id}/documentos` | JWT + autor o `proyectos.editar` | Adjuntar un documento: `{ "blogId": 10 }`. Exige que quien lo hace ya pueda ver ese blog/documento; si no, `403`. |
| `DELETE /api/proyectos/{id}/documentos/{blogId}` | JWT + autor o `proyectos.editar` | Quitar un documento del proyecto (`204`). |
| `GET /api/proyectos/{id}/enlaces` | JWT + autor o `proyectos.compartir` | Listar los enlaces del proyecto con su `url` y, si tiene, su `codigo` de acceso. |
| `POST /api/proyectos/{id}/enlaces` | JWT + autor o `proyectos.compartir` | Crear un enlace: `codigo`, `expiraEn` y `maxUsos` opcionales (igual que un enlace de blog). |
| `DELETE /api/proyectos/{id}/enlaces/{linkId}` | JWT + autor o `proyectos.compartir` | Revocar el enlace (`204`); deja de funcionar pero sigue listado. |
| `DELETE /api/proyectos/{id}/enlaces/{linkId}/permanente` | JWT + autor o `proyectos.compartir` | Borrar el enlace definitivamente (`204`). |
| `GET /api/proyectos/{id}/invitaciones` | JWT + autor o `proyectos.compartir` | Listar las invitaciones del proyecto con su `url` y, si tiene, su `codigo` de acceso. |
| `POST /api/proyectos/{id}/invitaciones` | JWT + autor o `proyectos.compartir` | Invitar a un usuario del sistema (`usuarioId`) o por correo (`email`, exige `codigo`); `expiraEn`/`maxUsos` opcionales. Por correo, deja el enlace y el código en la bandeja de salida (`CorreoEnviado: true`). |
| `DELETE /api/proyectos/{id}/invitaciones/{invitationId}` | JWT + autor o `proyectos.compartir` | Revocar la invitación (`204`); deja de funcionar pero sigue listada. |
| `DELETE /api/proyectos/{id}/invitaciones/{invitationId}/permanente` | JWT + autor o `proyectos.compartir` | Borrar la invitación definitivamente (`204`). |
| `GET /api/proyectos/invitacion/{token}?codigo=...` | Público, limitado a 20 solicitudes por IP/minuto | Leer el proyecto con el token de una invitación (la marca aceptada en la primera lectura); mismo filtro de documentos publicados que el enlace. `403` código incorrecto; `404` inválida, revocada, vencida o agotada. |
| `GET /api/proyectos/compartido/{token}?codigo=...` | Público, limitado a 20 solicitudes por IP/minuto | Leer el proyecto y sus documentos sin sesión, con el contenido de cada uno ya listo (`contenidoHtml` renderizado, `contenidoPdfUrl` si tiene PDF). Cada documento solo aparece si está publicado (y validado si sigue el flujo de revisión); no exige código, audiencia ni `blogs.ver-todos`, ni que el visitante pueda verlo por otra vía. `403` si falta el código o es incorrecto; `404` si el enlace es inválido, vencido, revocado o agotó sus usos. |

```http
POST http://localhost:5227/api/proyectos
Authorization: Bearer <token-con-proyectos.crear>
Content-Type: application/json

{
  "nombre": "Auditoría 2026",
  "descripcion": "Documentos de respaldo para la auditoría anual.",
  "blogIds": [12, 45]
}

POST http://localhost:5227/api/proyectos/7/documentos
Authorization: Bearer <token-del-autor>
Content-Type: application/json

{
  "blogId": 103
}

POST http://localhost:5227/api/proyectos/7/enlaces
Authorization: Bearer <token-del-autor>
Content-Type: application/json

{
  "codigo": "auditoria26",
  "maxUsos": 50
}

GET http://localhost:5227/api/proyectos/compartido/<token>?codigo=auditoria26

POST http://localhost:5227/api/proyectos/7/invitaciones
Authorization: Bearer <token-del-autor>
Content-Type: application/json

{
  "email": "auditor@externo.com",
  "codigo": "x7Qp2mNa",
  "maxUsos": 3
}

GET http://localhost:5227/api/proyectos/invitacion/<token>?codigo=x7Qp2mNa
```

## Búsqueda global: `/api/busqueda`

Documentos (de cualquier categoría visible para el usuario) y proyectos, en una sola
llamada que hace una única consulta por tipo (sin recorrer categoría por categoría).

| Método y ruta | Acceso | Uso |
|---|---|---|
| `GET /api/busqueda?q=...&limit=6` | JWT | Busca por título/nombre. `limit` (1-20, por defecto 6) aplica a cada lista por separado. Documentos: solo las categorías que el usuario puede listar (`blogs.ver-todos` o sus `blog-ver-*`); mismo filtro de privacidad que `GET /api/blogs`. Proyectos: los propios, o todos con `proyectos.ver-todos`. Con `q` de 2+ caracteres responde `{ "documentos": [...BlogSummaryDto], "proyectos": [...ProyectoSummaryDto] }`. Con `q` vacío o de 1 carácter (vista previa, p. ej. al abrir el buscador) ignora el texto y responde en cambio `{ "documentos": [], "proyectos": [...4 más recientes], "recientesPorCategoria": [{ "categoria": "...", "documentos": [...4 más recientes de esa categoría] }] }`. |

```http
GET http://localhost:5227/api/busqueda?q=auditoria&limit=6
Authorization: Bearer <token>
```

## Etiquetas: `/api/etiquetas`

| Método y ruta | Acceso | Uso |
|---|---|---|
| `GET /api/etiquetas` | JWT + `blogs.crear` o `blogs.ver-todos` | Listar etiquetas disponibles. |
| `POST /api/etiquetas` | JWT + `blogs.crear` | Crear o recuperar una etiqueta por nombre. |

```http
GET http://localhost:5227/api/etiquetas
Authorization: Bearer <token>

POST http://localhost:5227/api/etiquetas
Authorization: Bearer <token-con-blogs.crear>
Content-Type: application/json

{
  "nombre": "respaldo"
}
```

El nombre es obligatorio y admite hasta 60 caracteres. Las etiquetas existentes
se reutilizan al crear contenido.

## Salud del servicio

| Método y ruta | Acceso | Uso |
|---|---|---|
| `GET /health` | Público | Comprobar la salud de la API y su conexión con SQL Server. |

```http
GET http://localhost:5227/health
```

## Referencias

- [README del proyecto](./README.md): configuración, SQL Server y permisos.
- [Archivo de ejemplos HTTP](./ApiRespaldoDocumental.http): solicitudes para
  ejecutar desde VS Code.
