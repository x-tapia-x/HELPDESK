# Hoja de ruta — HELPDESK-IA

Estado: Fase 7, en desarrollo y revisión. Las siguientes tareas son propuestas pendientes, no funcionalidades ya implementadas ni compromisos de fecha.

## Prioridad alta: revisión y estabilidad (Fase 8)

- [ ] Validar en navegador todos los flujos con administrador, responsable, técnico y empleado.
- [ ] Verificar instalación desde un clon limpio, migraciones y creación del administrador inicial.
- [ ] Revisar permisos, IDOR, antiforgery, sesiones, notas internas y archivos adjuntos.
- [ ] Revisar casos límite del ciclo de incidencias, concurrencia, confirmaciones vencidas y reaperturas.
- [ ] Verificar indicadores, filtros, paginación y coherencia de datos.
- [ ] Revisar accesibilidad, navegación por teclado y diseño en móvil, tablet y escritorio.
- [ ] Corregir incidencias detectadas y ampliar pruebas de regresión donde proceda.
- [ ] Incorporar capturas reales anonimizadas y documentación técnica actualizada.

## Mejoras de lógica de negocio

- [ ] Revisar y completar la edición de usuarios y roles, con protección frente a la pérdida del último administrador activo.
- [ ] Gestionar categorías y cambios de prioridad con permisos e historial.
- [ ] Evaluar el flujo de solicitudes de autoasignación existente en el modelo, antes de habilitarlo en la interfaz.
- [ ] Definir acuerdos de nivel de servicio (SLA), escalados y recordatorios de confirmación.
- [ ] Revisar reglas de participación, cierre y reapertura según necesidades reales.

## Seguridad, rendimiento y mantenimiento

- [ ] Diseñar cuotas de almacenamiento, análisis antimalware, hashes de adjuntos y reconciliación de archivos huérfanos.
- [ ] Revisar auditoría de intentos fallidos, retención y protección de registros.
- [ ] Medir consultas con volúmenes representativos antes de añadir índices.
- [ ] Evaluar paginación y archivado de notificaciones, y paginación del listado de usuarios.
- [ ] Documentar copias de seguridad y restauración conjunta de SQLite y adjuntos.
- [ ] Configurar CI con GitHub Actions y un SDK .NET 11 compatible; ejecutar restore, build y tests en cada cambio.
- [ ] Revisar dependencias y configuración antes de cualquier despliegue real.

## Evolución opcional (por estudiar)

- [ ] Notificaciones por correo y recordatorios automáticos.
- [ ] Exportación de informes y métricas operativas.
- [ ] Base de conocimiento de soluciones frecuentes.
- [ ] Estudiar asistencia mediante IA para clasificación, sugerencias de solución o búsqueda, con revisión humana y protección de datos. No existe todavía este módulo.

No se considera una versión de producción hasta completar y validar los criterios de aceptación correspondientes.
