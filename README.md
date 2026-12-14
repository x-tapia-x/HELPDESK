# HELPDESK | Nexus Solutions

![Estado: en desarrollo](https://img.shields.io/badge/estado-en%20desarrollo-orange) ![.NET 11](https://img.shields.io/badge/.NET-11-512BD4)

Aplicación web de gestión interna de incidencias informáticas para **Nexus Solutions**, una empresa ficticia. Proyecto académico y de portfolio orientado al desarrollo de aplicaciones empresariales, con especial atención a la seguridad, la trazabilidad y la experiencia de usuario.

> **Estado del proyecto: en desarrollo y revisión.** Esta versión corresponde a la Fase 7. Aunque ya incluye los principales módulos, no es una versión final ni está certificada para producción. Quedan pendientes la validación funcional completa en navegador, la revisión de la lógica de negocio, mejoras de seguridad y nuevas funcionalidades. La IA forma parte de la metodología de desarrollo; actualmente la aplicación no incorpora un módulo de inteligencia artificial.

## Metodología de desarrollo mediante inteligencia artificial

HELPDESK es también un proyecto experimental de ingeniería de software asistida por inteligencia artificial generativa. Su propósito es explorar cómo transformar requisitos empresariales en una aplicación funcional mediante herramientas de IA, con dirección humana y un proceso de revisión incremental.

**Aproximadamente el 90-95 % de la implementación del código ha sido generado por IA.** Este porcentaje es una estimación personal, no una medición exacta. La IA ha realizado la mayor parte del trabajo de implementación, incluyendo código, interfaces, pruebas automatizadas y correcciones propuestas. No presento ese código como si lo hubiera escrito íntegramente de forma manual.

Mi aportación al proyecto se centra en:

- Definir los requisitos funcionales y técnicos y las reglas de negocio.
- Establecer los roles, permisos, flujos de trabajo y criterios de aceptación.
- Planificar el desarrollo por fases y mantener el contexto y las restricciones del proyecto.
- Elaborar prompts e instrucciones técnicas para orientar el trabajo de la IA.
- Evaluar las propuestas y decidir qué cambios incorporar.
- Integrar las versiones, ejecutar compilaciones y pruebas automatizadas en mi entorno local.
- Identificar errores, solicitar correcciones y verificar sus resultados.
- Revisar progresivamente la lógica, la seguridad, la usabilidad y el código generado; esta tarea sigue en curso.

El objetivo es demostrar mi capacidad para utilizar la IA como herramienta de desarrollo, comunicar requisitos con precisión, organizar un proyecto y evaluar críticamente sus resultados. No pretende sustituir el aprendizaje de programación ni acreditar que he implementado manualmente todos los componentes.

El código generado por IA puede contener errores y necesita revisión humana. Las pruebas superadas son una evidencia parcial de calidad, no una garantía de seguridad o de preparación para producción. La validación funcional completa y la incorporación de más lógica de negocio permanecen pendientes.

La posible incorporación de funciones de IA dentro de la propia aplicación es una ampliación futura, distinta de la metodología utilizada para construirla.

## Funcionalidades actuales

- Autenticación con ASP.NET Core Identity y gestión de usuarios activos/inactivos.
- Creación, consulta, asignación y seguimiento de incidencias con numeración correlativa diaria.
- Participantes, colaboradores, comentarios públicos y notas internas restringidas.
- Historial de estados y asignaciones, resolución y confirmación por el solicitante.
- Notificaciones internas persistentes y centro de lectura.
- Adjuntos con descarga protegida y validación estructural de formatos.
- Auditoría administrativa con filtros y paginación.
- Dashboards por perfil, búsqueda avanzada y paginación de incidencias en servidor.
- Interfaz responsive basada en Razor y Bootstrap personalizado.

## Tecnologías y arquitectura

C#, ASP.NET Core MVC (.NET 11), Entity Framework Core 11.0.1, SQLite, Identity, Razor, Bootstrap, HTML, CSS, JavaScript y xUnit.

| Proyecto | Responsabilidad |
| --- | --- |
| `HELPDESK.Web` | MVC, vistas, configuración y presentación. |
| `HELPDESK.Application` | Contratos y modelos de aplicación. |
| `HELPDESK.Domain` | Entidades y enumeraciones. |
| `HELPDESK.Infrastructure` | Persistencia, Identity y servicios. |
| `HELPDESK.Tests` | Pruebas automatizadas. |

## Cómo descargar y probar (Windows / PowerShell)

### 1. Requisitos

- SDK de .NET 11 compatible con los proyectos (`net11.0`).
- Git, si se desea clonar el repositorio; también puede descargarse desde **Code → Download ZIP**.
- Navegador web. Visual Studio es opcional; no se necesita instalar un servidor SQLite independiente.

Comprueba el SDK:

```powershell
dotnet --list-sdks
```

### 2. Descargar el código

Clona el repositorio utilizando su URL real desde GitHub, o extrae el ZIP. Abre PowerShell en el directorio que contiene `HELPDESK.slnx`.

```powershell
dotnet restore .\HELPDESK.slnx
dotnet build .\HELPDESK.slnx --no-restore
dotnet test .\HELPDESK.slnx --no-build --verbosity normal
```

Si falla algún comando, resuelve el error antes de continuar. No es necesario instalar `dotnet-ef` para la primera puesta en marcha descrita a continuación.

### 3. Configurar una base SQLite local y crear el primer administrador

La base de datos no se distribuye con el repositorio. Usa una ruta absoluta para que las herramientas y el servidor trabajen con el mismo archivo. Desde la raíz de la solución:

```powershell
$db = Join-Path (Get-Location).Path 'helpdesk.db'
$env:ConnectionStrings__DefaultConnection = "Data Source=$db"
$env:Database__ApplyMigrationsOnStartup = 'true'
$env:AdminUser__Email = 'admin@nexus.example'
$clave = Read-Host 'Introduce una contraseña de administrador' -AsSecureString
$env:AdminUser__Password = [System.Net.NetworkCredential]::new('', $clave).Password
```

Escoge una contraseña larga con mayúsculas, minúsculas, números y símbolos. No existe una contraseña pública predeterminada. El correo indicado es ficticio, únicamente para la demostración local.

El arranque aplicará las migraciones existentes y creará los roles y el administrador inicial si su correo no existe. No uses `migrations add` para instalar la aplicación.

### 4. Iniciar el servidor

En la **misma ventana de PowerShell**:

```powershell
dotnet dev-certs https --trust
dotnet run --project .\HELPDESK.Web\HELPDESK.Web.csproj --launch-profile https
```

Abre <https://localhost:7209> (o la URL que indique la consola). Inicia sesión con `admin@nexus.example` y la contraseña que acabas de elegir. Acepta el certificado de desarrollo cuando el sistema lo solicite, únicamente para el entorno local.

### 5. Probar los perfiles

Desde **Usuarios**, crea cuentas ficticias con contraseñas diferentes. Los roles internos son `Administrador`, `Responsable` y `Tecnico`; una cuenta sin roles actúa como empleado. Usa ventanas privadas o perfiles de navegador separados para probar las distintas sesiones.

1. Como empleado, crea una incidencia y añade un comentario público.
2. Como responsable, asigna un técnico activo.
3. Como técnico, inicia el trabajo, añade una nota interna, adjunta un archivo de prueba y registra la solución.
4. Como empleado, revisa la notificación y confirma o rechaza la resolución.
5. Como administrador, revisa los indicadores, filtros, usuarios y auditoría.
6. Comprueba que otra cuenta sin acceso no puede consultar la incidencia ni descargar sus adjuntos.

Esta secuencia es una guía de comprobación, no una certificación de que todos los escenarios hayan sido validados manualmente.

### 6. Detener y volver a iniciar

Pulsa `Ctrl+C`. Cuando hayas comprobado la creación del administrador, elimina las credenciales temporales de la sesión:

```powershell
Remove-Item Env:AdminUser__Email, Env:AdminUser__Password, Env:Database__ApplyMigrationsOnStartup -ErrorAction SilentlyContinue
Remove-Variable clave -ErrorAction SilentlyContinue
```

En futuras sesiones de PowerShell, desde la raíz de la solución, conserva la misma ruta de base de datos:

```powershell
$db = Join-Path (Get-Location).Path 'helpdesk.db'
$env:ConnectionStrings__DefaultConnection = "Data Source=$db"
dotnet run --project .\HELPDESK.Web\HELPDESK.Web.csproj --launch-profile https
```

No hace falta recrear el administrador. El inicializador no restablece contraseñas ni eleva automáticamente cuentas existentes. Conserva la base de datos y el directorio de adjuntos si quieres mantener tus datos.

## Configuración y problemas habituales

| Situación | Solución |
| --- | --- |
| Migraciones pendientes | Comprueba la conexión y habilita temporalmente `Database__ApplyMigrationsOnStartup=true` para aplicar las migraciones existentes. Haz copia de seguridad si ya hay datos. |
| No existe administrador activo | Verifica que estás usando la base correcta y configura las dos variables `AdminUser__Email` y `AdminUser__Password` antes del arranque inicial. |
| Debes configurar correo y contraseña | Ambas variables deben estar presentes o ambas ausentes. Configúralas en la misma terminal. |
| No reconoce .NET 11 | Instala el SDK compatible y comprueba `dotnet --list-sdks`. |
| Error HTTPS | Comprueba el certificado de desarrollo y la URL de la consola. |

`appsettings.json` contiene únicamente valores de plantilla. El límite de adjuntos es `Adjuntos:MaxBytes` (10 MiB por defecto), y el directorio es `App_Data/Adjuntos`, fuera de `wwwroot`. Las variables de entorno permiten sobrescribir la configuración sin publicar secretos. No expongas esta instalación de desarrollo directamente a Internet.

## Pruebas y estado de validación

Última comprobación local comunicada por el autor (Fase 7): **55 pruebas correctas, 0 errores, 0 omitidas**, duración 71,6 s; compilación correcta. EF Core indicó que no había cambios pendientes en el modelo desde la última migración. La puesta en marcha requirió aplicar las migraciones a la base utilizada y configurar el administrador inicial.

Estos resultados corresponden a esa ejecución local, no a una ejecución nueva de CI ni a una validación de producción. La revisión manual integral de los flujos permanece pendiente.

## Próximos pasos

Consulta [ROADMAP.md](ROADMAP.md) para conocer las tareas pendientes, las mejoras de lógica y las posibles ampliaciones. El alcance futuro se revisará según las necesidades del proyecto.

## Autoría y licencia

Proyecto dirigido por Geison Tapia, con implementación mayoritariamente generada mediante IA, desarrollado con fines académicos y de portfolio. Nexus Solutions es ficticia. No se ha seleccionado todavía una licencia para el código propio; su publicación no concede automáticamente permisos de reutilización. Las bibliotecas de terceros conservan sus licencias originales en `HELPDESK.Web/wwwroot/lib`.
