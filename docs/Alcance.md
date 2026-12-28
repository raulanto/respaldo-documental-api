A continuación se presenta un análisis detallado **módulo por módulo** de la plataforma, identificando la situación actual, los cuellos de botella u oportunidades de optimización, y los **nuevos alcances y mejoras funcionales** que pueden elevar la plataforma al nivel de un sistema empresarial de gestión documental (*EDMS*) y cumplimiento normativo de primer nivel (especialmente valioso para una entidad financiera).

---

### Módulo 1: Gestión de Identidad, Cuentas y Accesos

#### Estado actual
Acceso por usuario/correo y contraseña, refresh tokens rotativos, cambio de contraseña personal y restablecimiento por un administrador con envío de correo.

#### Mejoras y Nuevos Alcances Recomendados
1. **Recuperación de Contraseña por Autoservicio ("Olvidé mi contraseña"):**
   - *Alcance:* Permitir que el propio colaborador solicite un enlace o código temporal seguro a su correo institucional para restablecer su clave, reduciendo la carga operativa del equipo de TI/Administración.
2. **Autenticación Multifactor (MFA / 2FA):**
   - *Alcance:* Implementar un segundo factor de autenticación (código por aplicación autenticadora tipo Google Authenticator o código por correo/SMS) para roles con acceso sensible (Directores, Administradores, Auditores y Comités).
3. **Integración con Directorio Corporativo (SSO / Single Sign-On):**
   - *Alcance:* Permitir el inicio de sesión único con Microsoft 365 / Entra ID o Google Workspace, de modo que los colaboradores ingresen con la misma cuenta que usan en sus computadoras de trabajo.
4. **Políticas de Seguridad de Contraseñas:**
   - *Alcance:* Vigencia periódica de contraseñas (por ejemplo, cambio obligatorio cada 90 o 180 días), bloqueo temporal tras $N$ intentos fallidos consecutivos para prevenir ataques, y control para no reutilizar las últimas contraseñas.

---

### Módulo 2: Estructura Organizacional (Áreas y Puestos)

#### Estado actual
Catálogo simple de Áreas y Cargos pertenecientes a un Área.

#### Mejoras y Nuevos Alcances Recomendados
1. **Jerarquía Multonivel (Direcciones, Subdirecciones y Sucursales):**
   - *Alcance:* Permitir que las áreas tengan sub-áreas o dependencias territoriales (ej. *Dirección Comercial → Gerencia Regional → Sucursal Centro*). Esto permite emitir normativas aplicables a toda una región o red de sucursales.
2. **Relación de Supervisión / Jefaturas Directas:**
   - *Alcance:* Vincular a cada puesto o colaborador con su líder inmediato. Permite que los gerentes de área tengan un panel para ver el cumplimiento de lectura de todo su equipo a cargo.
3. **Organigrama Visual Interactivo:**
   - *Alcance:* Visualización del mapa de la organización para que cualquier colaborador identifique rápidamente a los responsables de cada departamento.

---

### Módulo 3: Directorio de Usuarios, Perfiles y Permisos

#### Estado actual
Control de accesos basado en roles (RBAC) donde los permisos se asignan a roles y los roles a usuarios.

#### Mejoras y Nuevos Alcances Recomendados
1. **Delegación Temporal de Funciones (Suplencias por Vacaciones o Incapacidad):**
   - *Alcance:* Si un miembro de un comité revisor sale de vacaciones o tiene licencia, permitir designar a un suplente con vigencia temporal (fecha inicio y fin) para que los flujos de aprobación no se detengan.
2. **Perfiles de Auditoría y Consulta de Solo Lectura:**
   - *Alcance:* Rol especial para auditorías internas o inspectores regulatorios que permita consultar todo el patrimonio documental, versiones históricas y bitácoras, pero sin facultades de edición ni publicación.
3. **Historial de Puestos de los Colaboradores:**
   - *Alcance:* Registrar los movimientos internos del personal (cambios de puesto o área a lo largo del tiempo) para mantener consistencia con los documentos que aprobaron o leyeron en funciones pasadas.

---

### Módulo 4: Gestión de Documentos Institucionales y Blogs

#### Estado actual
Creación de blogs y 10 tipos de documentos oficiales (manuales, procedimientos, políticas, circulares, códigos, reglamentos, lineamientos, guías, planes, programas). Campos de macroproceso, proceso, subproceso, código, medios y plantillas de estilo.

#### Mejoras y Nuevos Alcances Recomendados
1. **Control de Ciclo de Vida y Vigencia Normativa (Revisión Periódica Obligatoria):**
   - *Alcance:* Asignar una periodicidad de revisión obligatoria a cada política o manual (ej. "Revisar cada 12 meses"). El sistema emitirá alertas automáticas a los responsables 30 y 15 días antes de que venza el periodo de revisión anual.
2. **Generador de Documentos Oficiales en PDF con Formato Institucional:**
   - *Alcance:* Convertir el documento Markdown a un PDF oficial con carátula institucional, tabla de control de versiones, firmas digitales de los revisores, código de barras/QR de autenticidad y pie de página estandarizado.
3. **Marcas de Agua Dinámicas de Seguridad:**
   - *Alcance:* Si un usuario descarga o imprime un documento confidencial, el visor insertará una marca de agua diagonal con el nombre del usuario, fecha, hora y la leyenda *"Copia No Controlada"*, desincentivando filtraciones.
4. **Glosario Institucional Interactivo:**
   - *Alcance:* Definición centralizada de términos técnicos y acrónimos financieros; al pasar el cursor sobre un término en cualquier manual, se desplegará una tarjeta con su definición oficial.

---

### Módulo 5: Control de Versiones y Flujo de Aprobación Documental

#### Estado actual
Grupos revisores predefinidos; edición no destructiva (genera nueva versión); validación unánime requerida; sustitución de versión publicada y reactivación histórica.

#### Mejoras y Nuevos Alcances Recomendados
1. **Circuito de Observaciones y Retroalimentación (Comentarios por Apartado):**
   - *Alcance:* Si un revisor no está de acuerdo, actualmente no existe un mecanismo formal para registrar el rechazo con notas. Se debe permitir añadir observaciones o solicitar ajustes específicos al autor directamente sobre el apartado en cuestión.
2. **Comparador Visual de Cambios entre Versiones (*Diff Visual*):**
   - *Alcance:* Herramienta visual en pantalla dividida que resalte en verde los textos agregados y en rojo tachado los eliminados entre la versión vigente y la nueva versión propuesta, facilitando enormemente el dictamen a los comités.
3. **Reglas de Aprobación Flexibles (Quórum o Mayoría):**
   - *Alcance:* Además de la unanimidad, permitir configurar reglas por tipo de documento (por ejemplo: "Requiere 3 de 5 votos favorables" o "Aprobación escalonada secuencial: primero el área legal y luego el director general").
4. **Tiempos Límite de Dictamen (SLA de Revisión):**
   - *Alcance:* Establecer plazos máximos para que los revisores dictaminen (ej. 5 días hábiles), con recordatorios automáticos de vencimiento para evitar que los documentos queden estancados.

---

### Módulo 6: Control de Audiencias, Visibilidad y Confirmación de Lectura

#### Estado actual
Visibilidad pública, segmentada por áreas/cargos, por invitados o privada. Acuse de enterado exclusivo para circulares.

#### Mejoras y Nuevos Alcances Recomendados
1. **Extensión del Acuse de Enterado a Manuales y Políticas Clave:**
   - *Alcance:* Permitir activar el "Acuse de Enterado Obligatorio" no solo en circulares, sino en cualquier política crítica (ej. *Política de Prevención de Lavado de Dinero*, *Código de Ética*), exigiendo que cada colaborador confirme su lectura al ingresar o renovarse la norma.
2. **Evaluaciones Breves de Comprensión (Quizzes de Cumplimiento):**
   - *Alcance:* Para normativas regulatorias estrictas, incluir un cuestionario breve (3 a 5 preguntas de opción múltiple) que el colaborador deba aprobar para que su lectura sea certificada como válida.
3. **Bandeja de "Mis Lecturas Obligatorias Pendientes":**
   - *Alcance:* Una sección en el panel del colaborador que muestre una lista clara de documentos pendientes de confirmar lectura, con semáforos de urgencia y fecha límite de cumplimiento.
4. **Tablero Gerencial de Cumplimiento:**
   - *Alcance:* Indicador porcentual por área (*"Área de Operaciones: 94% de lectura confirmada"*), con alertas para que los gerentes den seguimiento a los colaboradores rezagados.

---

### Módulo 7: Distribución Segura, Enlaces Compartidos e Invitaciones

#### Estado actual
Enlaces protegidos con contraseña, límite de aperturas y fecha de expiración. Invitaciones directas por usuario o correo.

#### Mejoras y Nuevos Alcances Recomendados
1. **Restricción de Enlaces por Dominio de Correo:**
   - *Alcance:* Permitir que un enlace compartido solo pueda abrirse si el lector valida pertenecer a un dominio específico (ej. `@fincrece.com` o el dominio de un auditor externo).
2. **Modo "Solo Lectura Protegida" (Sin Descarga ni Copia):**
   - *Alcance:* Visor web que inhabilite la selección de texto, el clic derecho y la descarga directa del documento en PDF para documentos de alta confidencialidad.
3. **Reenvío Ágil y Extensión de Vigencia de Enlaces:**
   - *Alcance:* Permitir al autor renovar la fecha de caducidad o ampliar el límite de usos de un enlace existente sin necesidad de generar uno nuevo y distribuirlo otra vez.

---

### Módulo 8: Centro de Notificaciones y Comunicación

#### Estado actual
Notificaciones por correo electrónico mediante bandeja de salida persistente con reintentos programados.

#### Mejoras y Nuevos Alcances Recomendados
1. **Bandeja de Notificaciones en la Aplicación (*Campanita / In-App*):**
   - *Alcance:* Alerta visual dentro de la plataforma para que el usuario vea sus avisos pendientes en tiempo real sin depender exclusivamente de revisar su bandeja de entrada de correo.
2. **Canales Alternativos de Comunicación:**
   - *Alcance:* Integración con canales institucionales modernos como Microsoft Teams, Slack o notificaciones push para avisos de carácter urgente o vencimientos próximos.
3. **Boletín Semanal de Novedades Normativas (Digest):**
   - *Alcance:* Resumen semanal automático por correo para colaboradores que consolide: *"Esta semana se publicaron 2 nuevas políticas, 1 circular y tienes 1 acuse pendiente"*, evitando saturar la bandeja de entrada con correos individuales.

---

### Módulo 9: Auditoría, Trazabilidad, Métricas y Mantenimiento

#### Estado actual
Registro de accesos/lecturas, bitácora de acciones administrativas y tareas automáticas de limpieza.

#### Mejoras y Nuevos Alcances Recomendados
1. **Tablero Ejecutivo de Métricas y Uso (Analytics):**
   - *Alcance:* Gráficas de adopción: documentos más consultados, áreas con mayor y menor lectura, tiempos promedio de revisión de comités y documentos obsoletos que no se han actualizado en más de dos años.
2. **Exportación de Informes de Cumplimiento para Auditoría:**
   - *Alcance:* Generación de reportes en Excel o PDF para auditores con la evidencia completa de una circular o política: quiénes la revisaron, fechas de aprobación, fecha de publicación y la lista nominal de colaboradores que firmaron su acuse.
3. **Módulo de Búsqueda Inteligente (Full-Text Search y Filtros Avanzados):**
   - *Alcance:* Buscador global que no solo busque en títulos, sino dentro del contenido del texto de los manuales y de los archivos PDF adjuntos, permitiendo filtros combinados por proceso, etiqueta, fecha y área.

---

### Resumen de Priorización Recomendada (Hoja de Ruta)

| Prioridad | Iniciativas de Mayor Impacto | Módulos Involucrados | Valor de Negocio |
|---|---|---|---|
| **Fase 1 (Corto Plazo)** | • Comparador visual de cambios (*Diff*)<br>• Flujo de observaciones/comentarios de revisores<br>• Extensión de Acuses de Enterado a Políticas/Manuales<br>• Notificaciones dentro de la app (campanita) | Módulos 5, 6 y 8 | Agiliza el trabajo de los comités revisores y fortalece el cumplimiento normativo. |
| **Fase 2 (Mediano Plazo)** | • Alertas de vigencia y revisión periódica obligatoria<br>• Tablero gerencial de cumplimiento de lectura<br>• Buscador avanzado en contenido y PDFs<br>• Descarga de PDF oficial con carátula y QR | Módulos 4, 6 y 9 | Facilita auditorías de calidad (ISO) y regulatorias financieras. |
| **Fase 3 (Largo Plazo)** | • Integración Single Sign-On (M365 / Entra ID)<br>• Autenticación Multifactor (2FA)<br>• Quizzes breves de comprensión<br>• Delegación temporal de funciones | Módulos 1, 3 y 6 | Máxima seguridad, gobierno corporativo y garantía de aprendizaje. |