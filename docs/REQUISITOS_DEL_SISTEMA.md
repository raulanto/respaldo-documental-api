# Especificación Funcional de Requisitos del Sistema
## Plataforma de Respaldo y Gestión Documental Institucional

---

### Introducción y Propósito General

La **Plataforma de Respaldo y Gestión Documental Institucional** es una solución integral diseñada para centralizar, organizar, proteger y difundir el conocimiento normativo, operativo y comunicativo de la organización.

Su objetivo principal es garantizar que todos los colaboradores accedan de manera oportuna, clara y segura a las normativas vigentes (manuales, procedimientos, políticas, circulares, códigos, reglamentos, lineamientos, guías, planes y programas), asegurando que cualquier cambio pase por un proceso riguroso de revisión colegiada antes de su publicación, y permitiendo una distribución dirigida a las áreas y puestos correspondientes.

---

## Módulo 1: Gestión de Identidad, Cuentas y Accesos

Este módulo administra el ingreso seguro de los colaboradores a la plataforma y la gestión de sus cuentas de usuario.

### 1.1 Inicio y Cierre de Sesión
- **Acceso seguro mediante credenciales:** Los colaboradores pueden iniciar sesión utilizando su nombre de usuario o dirección de correo electrónico institucional junto con su contraseña personal.
- **Persistencia de sesión sin interrupciones:** El sistema mantiene la sesión del usuario activa de forma segura mientras trabaje en la plataforma, renovándola automáticamente sin requerir que reingrese sus credenciales constantemente.
- **Cierre de sesión seguro:** Los colaboradores pueden cerrar su sesión en cualquier momento para proteger la confidencialidad de la información en equipos compartidos.

### 1.2 Perfil de Usuario y Autoservicio
- **Consulta de información de perfil:** Cada colaborador puede consultar sus datos personales, su área de adscripción, su puesto laboral y los roles o privilegios asignados.
- **Actualización personal de contraseña:** El colaborador puede cambiar su propia contraseña en cualquier momento, validando su contraseña actual por motivos de seguridad.

### 1.3 Restablecimiento y Gestión Administrativa de Claves
- **Restablecimiento por administradores:** En caso de olvido o bloqueo, un administrador autorizado puede generar una nueva contraseña temporal para el colaborador.
- **Notificación por correo:** Al generarse una contraseña temporal, el sistema envía un correo al colaborador con sus datos de acceso e instrucciones para que realice el cambio obligatorio desde su menú de configuración.

---

## Módulo 2: Estructura Organizacional (Áreas y Puestos)

Permite modelar la estructura interna de la empresa para organizar a los colaboradores y dirigir la documentación a las audiencias correctas.

### 2.1 Catálogo de Áreas (Departamentos)
- **Administración de áreas:** Creación, edición, consulta y desactivación de departamentos, direcciones o divisiones de la empresa.
- **Unicidad de nombres:** El sistema impide duplicar nombres de áreas existentes.
- **Baja lógica:** Las áreas que ya no se utilicen se desactivan sin eliminar su historial para preservar la coherencia de los documentos emitidos en el pasado.

### 2.2 Catálogo de Cargos (Puestos de Trabajo)
- **Puestos vinculados a áreas:** Cada cargo laboral pertenece a un área específica (por ejemplo, "Analista de Crédito" dentro del área "Operaciones").
- **Administración de puestos:** Alta, modificación y desactivación de cargos dentro de cada área.
- **Consistencia jerárquica:** Al asignar un cargo a un colaborador, el sistema valida que el puesto pertenezca efectivamente al área seleccionada.

---

## Módulo 3: Directorio de Usuarios, Perfiles y Permisos

Controla quién tiene acceso a la plataforma, qué funciones puede realizar y a qué información confidencial puede acceder.

### 3.1 Directorio Centralizado de Colaboradores
- **Alta de colaboradores:** Registro de nuevos colaboradores con nombre completo, correo institucional, nombre de usuario y adscripción a un área y cargo específicos.
- **Actualización de datos laborales:** Modificación de datos de contacto o cambios de puesto y departamento por traslados internos o ascensos.
- **Desactivación de cuentas:** Posibilidad de desactivar el acceso a colaboradores que ya no laboren en la institución, impidiendo su ingreso sin borrar la autoría de sus publicaciones históricas.

### 3.2 Roles de Usuario y Perfiles de Responsabilidad
- **Creación de perfiles funcionales:** Definición de perfiles de trabajo (por ejemplo: Administrador del Sistema, Revisor Normativo, Autor de Contenido, Consulta General).
- **Asignación múltiple de roles:** Un colaborador puede tener asignado uno o varios roles según sus responsabilidades en la empresa.

### 3.3 Asignación de Permisos de Operación
- **Control granular de acciones:** Los permisos no se otorgan a personas de forma individual, sino a los roles, garantizando orden y gobernanza.
- **Capacidades reguladas por permisos:**
  - Crear, editar o eliminar blogs y artículos informativos.
  - Dictaminar y aprobar versiones de documentos normativos.
  - Administrar usuarios, áreas, cargos, roles y asignación de permisos.
  - Gestionar grupos de revisión colegiada.
  - Administrar plantillas de diseño visual.
  - Acceder a documentos confidenciales o restringidos según categoría.

---

## Módulo 4: Gestión de Documentos Institucionales y Blogs

Constituye el núcleo de la plataforma para la creación, redacción y clasificación del patrimonio documental de la institución.

### 4.1 Categorización Documental
El sistema clasifica el contenido en dos grandes universos:

1. **Blogs y Artículos Informativos (`BLOG`):**
   - Contenido ágil de comunicación interna, noticias, anuncios y eventos.
   - No requiere aprobación por comités ni control de versiones estricto; se publica y edita de forma directa por su autor.
2. **Documentos Normativos y Operativos Oficiales:**
   - Comprenden: **Manuales**, **Procedimientos**, **Políticas**, **Circulares**, **Códigos** (de ética, de conducta), **Reglamentos** (interiores de trabajo, de seguridad), **Lineamientos**, **Guías**, **Planes** y **Programas**.
   - Están sujetos a flujos formales de revisión y aprobación antes de entrar en vigencia.

### 4.2 Redacción y Enriquecimiento de Contenido
- **Editor de texto enriquecido:** Capacidad de redactar textos estructurados con títulos, subtítulos, listas, tablas comparativas, citas, llamadas de atención y enlaces.
- **Seguridad en el contenido:** El sistema filtra y sanea automáticamente el contenido para evitar inserciones maliciosas o formatos defectuosos, admitiendo elementos multimedia seguros (como videos demostrativos institucionales).
- **Identificador amigable de lectura:** A cada documento se le asigna un título descriptivo y un identificador legible para facilitar su búsqueda y referencia.

### 4.3 Clasificación por Procesos Institucionales
Para facilitar la alineación con sistemas de gestión de calidad y auditoría, los documentos oficiales pueden clasificarse mediante:
- **Código Oficial:** Clave interna única del documento (por ejemplo, `MAN-OP-001`).
- **Tipo de Proceso:** Clasificación estratégica (Estratégico, Operativo, Soporte).
- **Macroproceso:** Proceso sombrilla institucional.
- **Proceso:** Proceso específico al que pertenece el documento.
- **Subproceso:** Actividad o línea operativa detallada.

### 4.4 Gestión de Archivos Adjuntos y Medios
- **Carga de recursos visuales y complementarios:** Posibilidad de adjuntar imágenes para portadas, infografías, diagramas de flujo, videos explicativos y archivos PDF complementarios.
- **Control de formatos y pesos permitidos:** Validación estricta para asegurar que solo se suban archivos válidos y de tamaño controlado (imágenes hasta 10 MB, videos hasta 200 MB y PDFs hasta 20 MB).
- **Circulares en formato PDF:** Las circulares pueden emitirse como texto redactado, como documento PDF completo (escaneado o diseñado formalmente), o una combinación de ambos.
- **Limpieza automática:** Los archivos adjuntos que se suban pero nunca se vinculen a un documento final son depurados periódicamente por el sistema para optimizar el almacenamiento.

### 4.5 Plantillas de Estilo Visual
- **Diseño corporativo homogéneo:** Creación y selección de plantillas con esquemas de colores, tipografías y estilos predefinidos.
- **Presentación profesional:** Permite que los documentos mantengan una identidad visual corporativa unificada sin requerir conocimientos de diseño por parte de los redactores.

### 4.6 Clasificación por Etiquetas (Tags)
- **Organización temática:** Los autores pueden clasificar documentos con palabras clave o etiquetas (por ejemplo: `crédito`, `prevención de lavado`, `recursos humanos`, `seguridad`).
- **Facilidad de localización:** Los colaboradores pueden filtrar y encontrar documentos relacionados mediante estas etiquetas.

---

## Módulo 5: Control de Versiones y Flujo de Aprobación Documental

Garantiza la trazabilidad, rigor normativo y calidad operativa de los documentos oficiales, asegurando que ninguna directiva institucional se publique sin el debido consenso.

### 5.1 Comités y Grupos de Revisión
- **Definición de grupos revisores:** Creación de comités evaluadores integrados por colaboradores clave (por ejemplo: Comité de Riesgos, Comité de Cumplimiento, Dirección de Operaciones).
- **Asignación obligatoria:** Todo documento oficial normativo debe tener asignado un grupo revisor responsable.

### 5.2 Edición No Destructiva y Versiones en Borrador
- **Protección del documento vigente:** Cuando un documento oficial ya publicado requiere una actualización o corrección, la edición **no sobreescribe** lo que los colaboradores están consultando actualmente.
- **Generación de nueva versión:** La edición crea una nueva versión en revisión (`PENDIENTE`). El personal continúa viendo la versión autorizada hasta que la nueva versión cumpla todo su ciclo de aprobación.
- **Identificación de apartados afectados:** Cada versión debe especificar obligatoriamente qué capítulos o secciones cambiaron respecto a la anterior, permitiendo a los revisores concentrarse en los cambios realizados.

### 5.3 Dictamen y Validación Unánime
- **Asignación de revisores a la versión:** Los integrantes del grupo revisor asignado se convierten en evaluadores de la versión emitida.
- **Revisión individual e independiente:** Cada revisor analiza la versión y emite su aprobación personal.
- **Regla de unanimidad:** La versión únicamente pasa al estado de `VALIDADO` cuando el 100% de los revisores designados ha otorgado su visto bueno.

### 5.4 Publicación e Historial de Versiones
- **Publicación controlada:** Una vez validada por todos los revisores, el autor o un usuario autorizado realiza la publicación formal del documento.
- **Sustitución ordenada:** Al publicarse la nueva versión, la versión anterior pasa a estado de `REEMPLAZADO` y el contenido vigente de la plataforma se actualiza inmediatamente.
- **Memoria histórica inviolable:** Ninguna versión previa se destruye. Los administradores y auditores pueden consultar el historial completo de versiones con sus fechas, autores, apartados modificados y quiénes aprobaron cada una.
- **Reactivación de versiones anteriores:** Si una normativa necesita retroceder a una versión histórica previa, el sistema permite reactivarla formalmente sin necesidad de reescribir el contenido.

### 5.5 Flujo Flexible para Circulares
- **Circulares de publicación inmediata:** Comunicados informativos urgentes o de rutina que no requieren comité pueden publicarse de inmediato sin pasar por revisión previa.
- **Circulares con revisión formal:** Circulares de alto impacto operativo o legal pueden vincularse opcionalmente a un grupo revisor; en este caso siguen el mismo flujo estricto de aprobación unánime antes de su difusión.

---

## Módulo 6: Control de Audiencias, Visibilidad y Confirmación de Lectura

Regula con precisión qué colaboradores pueden consultar cada documento y proporciona mecanismos para certificar que el personal ha tomado conocimiento de las instrucciones.

### 6.1 Niveles de Visibilidad y Audiencias Dirigidas
El sistema ofrece cuatro esquemas de acceso:

1. **Público:** Accesible para cualquier colaborador activo de la organización (ideal para códigos de conducta, reglamentos generales o políticas institucionales).
2. **Segmentado por Audiencias (Áreas y Cargos):**
   - El autor puede seleccionar una o varias Áreas específicas (por ejemplo: solo personal de "Auditoría" y "Crédito").
   - O bien seleccionar Cargos específicos (por ejemplo: "Gerentes de Sucursal").
   - Un colaborador podrá ver el documento si pertenece a cualquiera de las áreas o cargos destinatarios.
   - Si un manual o procedimiento no define destinatarios específicos, queda disponible para todos los colaboradores activos.
3. **Restringido a Invitados:** Solo aquellos colaboradores que reciban una invitación individual expresa pueden abrir el documento.
4. **Privado / En Proceso:** Visible exclusivamente para el autor y los miembros del comité revisor mientras se encuentra en dictamen.

### 6.2 Acuse de Enterado (Confirmación de Lectura de Circulares)
Para dar certeza jurídica y operativa de que una disposición oficial fue recibida y comprendida:
- **Confirmación individual con un clic:** Los colaboradores autenticados pueden registrar formalmente su "Acuse de Enterado" en cualquier circular publicada.
- **Garantía de registro único e inmutable:** El sistema guarda la fecha y hora exacta de la confirmación; intentos posteriores no duplican ni alteran la fecha original.
- **Tablero de control para emisores:** El autor y los directivos autorizados tienen acceso a un reporte en tiempo real que lista qué colaboradores ya confirmaron la lectura y quiénes aún la tienen pendiente.

---

## Módulo 7: Distribución Segura, Enlaces Compartidos e Invitaciones

Facilita la difusión controlada de documentos sin comprometer la seguridad ni exigir inicio de sesión a usuarios externos o eventuales.

### 7.1 Enlaces Compartidos Protegidos
Permite compartir un documento publicado mediante un enlace web directo para consulta rápida:
- **Protección por clave o PIN de seguridad:** El emisor puede establecer una clave de acceso obligatoria. Cualquier persona que abra el enlace deberá introducir correctamente dicha clave para visualizar el contenido.
- **Consulta de claves activas:** El creador del enlace puede consultar la clave asignada en el panel para recordarla o proporcionarla a los interesados.
- **Límite de lecturas (contador de usos):** Posibilidad de fijar un número máximo de aperturas permitidas (por ejemplo, permitir únicamente 5 lecturas). Al agotarse, el enlace expira automáticamente.
- **Fecha de caducidad:** Opción de programar una fecha y hora límite de vigencia.
- **Cancelación inmediata:** Posibilidad de revocar o eliminar el enlace en cualquier momento para suspender el acceso de inmediato.

### 7.2 Invitaciones Directas
- **Invitaciones por usuario o correo electrónico:** Envío de invitaciones dirigidas a un colaborador interno específico o a un correo electrónico externo.
- **Código de seguridad obligatorio para correos:** Si la invitación se envía por correo, se exige una clave de acceso que se entrega en el mismo mensaje.
- **Límite de lecturas:** Las invitaciones también admiten un número máximo de consultas antes de inactivarse.
- **Aceptación formal:** El receptor confirma su invitación al abrirla por primera vez.

---

## Módulo 8: Centro de Notificaciones por Correo Electrónico

Mantiene comunicada a toda la organización de forma oportuna y automatizada ante cualquier evento relevante en el ciclo documental.

### 8.1 Garantía y Fiabilidad en las Notificaciones
- **Entrega garantizada sin pérdidas:** El registro de notificaciones se efectúa de manera simultánea con la operación del sistema; si el servidor de correo experimenta fallas momentáneas, el sistema reintenta el envío automáticamente de forma escalonada.
- **Prevención de duplicados:** Mecanismos de control para que ningún colaborador reciba notificaciones repetidas de un mismo evento.
- **Diseño institucional:** Mensajes con diseño visual corporativo formal, logotipo oficial institucional e hipervínculos directos a la plataforma.

### 8.2 Catálogo de Notificaciones Automáticas

| Evento del Sistema | ¿A quién se le notifica? | Propósito del Mensaje |
|---|---|---|
| **Nuevo documento publicado** | A todos los colaboradores de las áreas y cargos destinatarios (o a toda la empresa si es público). | Informar que hay una nueva normativa o circular disponible para su consulta y cumplimiento. |
| **Documento enviado a revisión** | A los integrantes del grupo revisor asignado. | Notificar que tienen una nueva versión pendiente de análisis y aprobación colegiada. |
| **Aprobación completada** | Al autor del documento y a quien elaboró la versión. | Informar que todos los revisores dieron su visto bueno y que el documento ya está listo para ser publicado. |
| **Alta de nuevo colaborador** | Al nuevo colaborador en su correo institucional. | Bienvenida a la plataforma con sus credenciales de acceso iniciales y solicitud de cambio de clave. |
| **Restablecimiento de contraseña** | Al colaborador cuya clave fue modificada por un administrador. | Entrega de contraseña temporal e instrucciones obligatorias de cambio en el primer ingreso. |
| **Invitación a lectura** | Al correo o usuario invitado. | Enlace directo y clave de acceso para consultar el documento compartido. |

### 8.3 Privacidad de la Información
- Para salvaguardar la privacidad de los colaboradores, el contenido de correos que transporten contraseñas temporales se limpia del historial interno una vez que el mensaje ha sido despachado exitosamente.

---

## Módulo 9: Auditoría, Trazabilidad y Mantenimiento

Provee a la dirección y a las áreas de control interno los elementos necesarios para verificar el uso del sistema y mantener un entorno ordenado.

### 9.1 Bitácora de Lecturas y Consultas
- **Registro de visualización:** Cada vez que un usuario consulta un documento (en la plataforma, mediante enlace compartido o por invitación), queda registrado el momento del acceso, el documento leído y el medio utilizado.
- **Métricas de impacto:** Permite a los emisores saber qué documentos tienen mayor consulta y verificar el alcance de la difusión institucional.

### 9.2 Auditoría de Operaciones Administrativas
- **Trazabilidad de cambios:** Registro continuo de eventos críticos de seguridad (altas, bajas o cambios de roles y permisos de usuarios).
- **Identificación de actores:** Cada acción administrativa registra quién la realizó, sobre qué usuario o catálogo se aplicó y en qué fecha exacta.

### 9.3 Tareas Automáticas de Mantenimiento
- **Depuración de archivos temporales:** El sistema revisa periódicamente archivos multimedia que quedaron sin asociar a ningún documento y los remueve de forma segura.
- **Expiración de accesos temporales:** Las invitaciones y enlaces compartidos que rebasen su fecha límite de vigencia son clasificados automáticamente como expirados para cerrar el acceso.

---

## Resumen de Reglas de Negocio Clave

1. **Aprobación Obligatoria:** Todo documento oficial normativo (Manuales, Procedimientos, Políticas, Códigos, Reglamentos, Lineamientos, Guías, Planes y Programas) exige aprobación unánime de su grupo revisor para poder ser publicado.
2. **Edición Segura de Normativas:** Editar un documento oficial ya publicado nunca altera el texto en vigencia de inmediato; genera una versión en revisión que requiere nueva validación unánime.
3. **Flexibilidad en Circulares:** Las circulares pueden emitirse de manera directa para avisos ágiles, o someterse a revisión colegiada si contienen disposiciones normativas de alto impacto.
4. **Acuse de Enterado en Circulares:** Cualquier colaborador autenticado puede confirmar de manera única su lectura de una circular publicada, permitiendo al emisor supervisar el nivel de cumplimiento.
5. **Acceso Jerárquico y por Roles:** Ningún colaborador puede realizar acciones administrativas ni acceder a documentos restringidos a menos que su rol posea explícitamente el permiso requerido.
6. **Conservación de la Memoria Histórica:** La información de versiones y acuses nunca se sobreescribe ni se destruye; el sistema mantiene el historial íntegro de lo que ha estado vigente en la empresa.
