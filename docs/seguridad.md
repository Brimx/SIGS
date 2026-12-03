# Revisión de ciberseguridad — SIGS

**Alcance:** inspección estática del código y configuración del repositorio actual para SIGS (Avalonia/.NET, varias cajas, PostgreSQL/Supabase). No se ejecutó la aplicación ni se modificó el repositorio. Las líneas citadas son del árbol revisado. La guía IBM se usa como taxonomía para identidad/acceso, datos, cifrado, infraestructura y registros; se omiten categorías no pertinentes a este cliente de escritorio académico ([IBM, guía de ciberseguridad](https://www.ibm.com/mx-es/think/cybersecurity)).

**Prioridades:** alta = riesgo directo si se usa fuera de demo; media = control faltante con impacto plausible; baja = mejora acotada.

## 1. Autenticación, contraseñas y sesiones

**Estado encontrado.** Login admite clave o PIN ([ServicioAutenticacion.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioAutenticacion.cs:23)); verifica clave/PIN guardados como hash ([Usuario.cs](C:/proyectos/SIGS/Supermercado.Entidades/Personal/Usuario.cs:7), [HasheadorBCrypt.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/HasheadorBCrypt.cs:3)). BCrypt.Net-Next genera/verifica hashes; BCrypt genera sal aleatoria incorporada al hash ([Supermercado.Logica.csproj](C:/proyectos/SIGS/Supermercado.Logica/Supermercado.Logica.csproj:9), [BCrypt.Net-Next](https://github.com/BcryptNet/bcrypt.net)). El login registra intentos fallidos y bloquea al llegar al umbral configurable; la semilla define cinco ([ServicioAutenticacion.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioAutenticacion.cs:146), [Usuario.cs](C:/proyectos/SIGS/Supermercado.Entidades/Personal/Usuario.cs:17), [ValoresIniciales.cs](C:/proyectos/SIGS/Supermercado.Datos/Semilla/ValoresIniciales.cs:102)). El desbloqueo requiere un usuario con permiso de gestión de personal ([ServicioUsuarios.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioUsuarios.cs:25)). La sesión es un objeto en memoria del proceso, singleton; no hay expiración por inactividad visible en el contrato/implementación ([ExtensionesLogica.cs](C:/proyectos/SIGS/Supermercado.Logica/ExtensionesLogica.cs:35), [SesionActual.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/SesionActual.cs:7)).

**Brechas y recomendación.** **Alta:** el código de login contiene credenciales de demostración precargables y muestra clave y PIN en un mensaje ([LoginViewModel.cs](C:/proyectos/SIGS/Supermercado.GUI/ViewModels/LoginViewModel.cs:188), [LoginViewModel.cs](C:/proyectos/SIGS/Supermercado.GUI/ViewModels/LoginViewModel.cs:252)); la vista expone el panel demo ([LoginView.axaml](C:/proyectos/SIGS/Supermercado.GUI/Views/LoginView.axaml:234)). Deshabilitarlo en configuraciones no demo y no incluir secretos de demo en builds de operación; rotar cualquier credencial compartida. **Alta:** PIN de cuatro dígitos permite poca entropía, aunque tenga hash, y el flujo de autorización supervisora no aplica contador/bloqueo de fallos ([ServicioAutenticacion.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioAutenticacion.cs:59)); requerir PIN más largo o preferir clave para operaciones privilegiadas y limitar intentos. **Media:** no se observa expiración/timeout de sesión ni invalidación inmediata al cambiar permisos de otro terminal; agregar cierre por inactividad y revalidar estado/rol en operaciones sensibles.

**OAuth 2.0 / MFA.** OAuth 2.0 está pensado principalmente para autorización delegada entre aplicaciones/servicios; no aporta mucho al login local de un cliente de escritorio conectado directamente a PostgreSQL y exigiría un proveedor de identidad. Para este contexto académico es excesivo salvo que se añada SSO organizacional. MFA tampoco existe: clave y PIN son dos secretos memorizados (mismo factor), no dos factores. MFA puede ser proporcional para administradores o acceso remoto, pero primero conviene retirar credenciales demo, endurecer PIN, roles y conexión DB. IBM enumera OAuth y MFA dentro de IAM; su mera disponibilidad no implica que sean necesarios ([IBM](https://www.ibm.com/mx-es/think/cybersecurity)).

**Supuestos explícitos**

| Supuesto | En qué me baso | Cómo verificarlo | Riesgo si es falso |
|---|---|---|---|
| Las credenciales demo podrían estar habilitadas en el producto entregado. | El ViewModel y botones demo existen en código actual. | Revisar el artefacto/build y probar configuración de publicación sin ejecutar sobre datos reales. | Acceso no autorizado a cuentas demo con permisos elevados. |
| No hay timeout de sesión. | `SesionActual` no muestra temporizador ni expiración. | Revisar flujos de navegación y pruebas operativas de sesión. | Sesión abandonada abierta en una caja compartida. |
| La cuenta operativa real usa credenciales diferentes de la demo. | El generador de datos demo incluye usuarios/roles predeterminados ([GeneradorDatosDemo.cs](C:/proyectos/SIGS/Supermercado.Logica/DatosDemo/GeneradorDatosDemo.cs:374)). | Verificar la base productiva y política de sembrado. | Compromiso de cuentas si se reutilizaron secretos demo. |

## 2. Autorización

**Estado encontrado.** Roles almacenan una máscara enum `[Flags]` de permisos; la semilla define perfiles iniciales ([Rol.cs](C:/proyectos/SIGS/Supermercado.Entidades/Personal/Rol.cs:6), [Permiso.cs](C:/proyectos/SIGS/Supermercado.Entidades/Seguridad/Permiso.cs:3), [ValoresIniciales.cs](C:/proyectos/SIGS/Supermercado.Datos/Semilla/ValoresIniciales.cs:17)). La GUI filtra navegación por permiso ([ShellViewModel.cs](C:/proyectos/SIGS/Supermercado.GUI/ViewModels/ShellViewModel.cs:159)); la lógica vuelve a comprobar `sesion.Exigir(...)` en los casos de uso ([ServicioVentas.cs](C:/proyectos/SIGS/Supermercado.Logica/Ventas/ServicioVentas.cs:34), [ServicioCaja.cs](C:/proyectos/SIGS/Supermercado.Logica/Ventas/ServicioCaja.cs:26)). La base de datos no implementa autorización por usuario final/RLS para las operaciones de la aplicación: el acceso se realiza por el `DbContext` con la conexión configurada ([ExtensionesDatos.cs](C:/proyectos/SIGS/Supermercado.Datos/ExtensionesDatos.cs:22)).

**Brechas y recomendación.** **Alta:** la autorización efectiva vive en lógica/UI, no en PostgreSQL. Si las cajas comparten credencial DB con permisos amplios, una conexión alternativa evita RBAC de SIGS. Usar una cuenta PostgreSQL restringida a la aplicación, no superusuario, y limitar red/puerto; nunca distribuir una cuenta administrativa. **Media:** la sesión retiene el objeto `Usuario`/rol cargado al iniciar sesión ([SesionActual.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/SesionActual.cs:9)); un cambio de rol desde otra caja podría tardar hasta nueva autenticación. Revalidar operaciones privilegiadas. UI es usabilidad, no frontera de seguridad. La página de despliegue/RLS de Supabase no se verificó en entorno real.

**Supuestos explícitos**

| Supuesto | En qué me baso | Cómo verificarlo | Riesgo si es falso |
|---|---|---|---|
| Las cajas usan una cuenta DB compartida. | El cliente configura una cadena global desde entorno, sin identidad DB por empleado. | Inspeccionar roles PostgreSQL y secreto desplegado. | Si la cuenta es privilegiada, compromiso de una caja da control amplio de la BD. |
| La conexión tiene permisos más amplios que CRUD mínimo. | No hay GRANT/rol de aplicación configurado en código ni compose. | Consultar `\du`, `\dp` y configuración efectiva. | Lectura/escritura/borrado de tablas más allá de lo que permite SIGS. |
| No hay RLS aplicada a datos remotos. | El cliente usa REST Supabase con API key; el repo no prueba la configuración activa. | Revisar dashboard, políticas RLS y esquema desplegado. | Exposición o modificación remota de eventos/datos. |

## 3. Cifrado en tránsito

**Estado encontrado.** Npgsql recibe la cadena sin fijar modo SSL ([ExtensionesDatos.cs](C:/proyectos/SIGS/Supermercado.Datos/ExtensionesDatos.cs:22)); el `.env.example` tampoco lo especifica ([.env.example](C:/proyectos/SIGS/.env.example:4)). Npgsql documenta `SSL Mode=Prefer` por defecto: intenta SSL, pero permite conexión sin cifrar y no valida certificado; `verify-full` verifica CA y nombre ([Npgsql, parámetros](https://www.npgsql.org/doc/connection-string-parameters), [Supabase, conexión PostgreSQL](https://supabase.com/docs/guides/database/connecting-to-postgres)). Compose publica el puerto 5432 sin limitar interfaz ([docker-compose.yml](C:/proyectos/SIGS/docker-compose.yml:10)). El envío Supabase usa URL configurable y bearer/apikey; no valida que el esquema sea HTTPS en código ([ClienteSincronizacionSupabase.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ClienteSincronizacionSupabase.cs:26), [ClienteSincronizacionSupabase.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ClienteSincronizacionSupabase.cs:43)). Las URLs predeterminadas de TRM y Open Food Facts son HTTPS; los clientes no configuran handler/callback que desactive la validación TLS ([OpcionesApisExternas.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/OpcionesApisExternas.cs:5), [ClienteTrmDatosGov.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ClienteTrmDatosGov.cs:16)).

**Brechas y recomendación.** **Alta:** para varias cajas sobre LAN, configurar PostgreSQL con TLS obligatorio y certificado; usar `SSL Mode=VerifyFull` y CA apropiada en los clientes. Si se limita estrictamente a LAN académica, al menos firewall/VLAN y limitar el bind del puerto, pero asumir el riesgo de sniffing. **Alta:** Supabase requiere HTTPS explícito en URL; validar esquema/host en configuración y no enviar bearer a endpoint arbitrario. **Media:** limitar puerto del compose a loopback para desarrollo o a interfaz/red autorizada para despliegue. Supabase documenta enforcement SSL independiente para conexiones DB y TLS obligatorio para APIs HTTP ([Supabase SSL](https://supabase.com/docs/guides/platform/ssl-enforcement)).

**Supuestos explícitos**

| Supuesto | En qué me baso | Cómo verificarlo | Riesgo si es falso |
|---|---|---|---|
| El PostgreSQL local acepta conexiones sin TLS. | El cliente no fuerza SSL y compose no configura TLS. | Probar configuración efectiva del servidor y capturar parámetros de conexión en un entorno aislado. | Intercepción de contraseña, datos personales y operaciones en LAN. |
| La URL de Supabase en producción es HTTPS y el certificado se valida por defecto. | Valor de URL viene de configuración; `HttpClient` estándar y no hay handler custom visible. | Inspeccionar valor efectivo y DI/handler del entorno. | Clave/API key y payload podrían enviarse en claro o a un host controlado por tercero. |
| Las APIs predeterminadas alcanzan HTTPS legítimos. | Constantes actuales usan `https://`. | Revisar DNS, certificados y proxy/red de despliegue. | Manipulación de respuestas o fuga de datos de consultas. |

## 4. Cifrado en reposo y respaldos

**Estado encontrado.** No se observa cifrado de campos de DB ni cifrado de archivo implementado por SIGS. Se almacenan hashes, nombres/documentos de empleados y clientes, correo/teléfono/dirección, ventas/pagos/puntos, auditoría y parámetros ([Usuario.cs](C:/proyectos/SIGS/Supermercado.Entidades/Personal/Usuario.cs:7), [Cliente.cs](C:/proyectos/SIGS/Supermercado.Entidades/Clientes/Cliente.cs:1), [RegistroAuditoria.cs](C:/proyectos/SIGS/Supermercado.Entidades/Seguridad/RegistroAuditoria.cs:5)). Claves API y tokens se pueden guardar como parámetros texto ([ServicioParametros.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioParametros.cs:15), [ValoresIniciales.cs](C:/proyectos/SIGS/Supermercado.Datos/Semilla/ValoresIniciales.cs:146)). Respaldo copia un archivo SQLite a disco sin cifrar ([ServicioRespaldo.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ServicioRespaldo.cs:21), [ServicioRespaldo.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ServicioRespaldo.cs:42)); no es un respaldo PostgreSQL. La documentación de Supabase describe servicios/respaldos, pero cifrado/configuración efectiva del proyecto SIGS es **no verificado**.

**Brechas y recomendación.** **Alta:** restringir ACL del directorio de datos, logs y respaldos a cuentas del sistema necesarias; cifrar disco/volumen (BitLocker/LUKS) y copias fuera del equipo. **Alta:** excluir claves/tokens de parámetros generales; guardarlos en almacén de secretos del sistema operativo o variables protegidas y restringir el acceso DB. La clave técnica DIAN está codificada en la semilla ([ValoresIniciales.cs](C:/proyectos/SIGS/Supermercado.Datos/Semilla/ValoresIniciales.cs:140)); tratarla como expuesta, retirarla del código y rotarla si es real. **Media:** implementar respaldo específico para PostgreSQL, cifrado, retención y prueba periódica de restauración; el servicio actual falla como respaldo real cuando el proveedor es PostgreSQL. La nube no sustituye cifrado/control de accesos de copias exportadas.

**Supuestos explícitos**

| Supuesto | En qué me baso | Cómo verificarlo | Riesgo si es falso |
|---|---|---|---|
| PostgreSQL local y respaldos no tienen cifrado de volumen garantizado por la app. | No hay configuración de cifrado en repositorio; compose usa volumen Docker normal. | Revisar host, filesystem, Docker volume y políticas de backup. | Robo/copia de disco expone datos personales, ventas y credenciales. |
| La clave DIAN codificada es operativa o fue copiada de un entorno real. | Hay un valor no vacío en semilla. | Confirmar con responsable DIAN si es ficticia/de prueba; revocar si es real. | Uso indebido de clave de generación documental. |
| Los parámetros de secretos se guardan en claro en DB. | `Parametro.Valor` se retorna/actualiza texto directamente y no hay cifrador visible. | Inspeccionar filas de una copia protegida de DB y confirmar esquema. | Filtración de Supabase/TRM/correo junto con copia de BD. |
| Se pretende usar ServicioRespaldo con PostgreSQL. | Existe proveedor dual y servicio de respaldo basado en archivo SQLite. | Revisar procedimiento operativo real. | Creer que existe respaldo válido cuando no se está copiando la DB activa. |

## 5. Secretos y configuración

**Estado encontrado.** La cadena PostgreSQL se toma de `SIGS_POSTGRES_CONNECTION` o argumento (`ExtensionesDatos.cs:17-25`); el ejemplo incluye usuario/contraseña de demo en texto claro ([.env.example](C:/proyectos/SIGS/.env.example:4), [docker-compose.yml](C:/proyectos/SIGS/docker-compose.yml:6)). Supabase, TRM y verificador de correo leen URL/tokens de entorno, con fallback posible a parámetros de DB ([OpcionesApisExternas.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/OpcionesApisExternas.cs:26), [ClienteSincronizacionSupabase.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ClienteSincronizacionSupabase.cs:26)). Login/demo contiene credenciales compartidas mencionadas arriba. La clave técnica DIAN está en código. `.env.example` es una plantilla versionada, no prueba que `.env` real esté versionado; el valor efectivo de producción es **no verificado**.

**Brechas y recomendación.** **Alta:** retirar del código/build las credenciales demo; cambiar las credenciales de compose por secretos de entorno solo para desarrollo y nunca reutilizar en despliegue. Usar secreto individual por ambiente, privilegio mínimo y rotación. **Alta:** limpiar y rotar la clave DIAN si es real; revisar historial Git porque borrar en un commit no elimina exposición histórica. **Media:** impedir que personal con permiso general de parámetros lea/modifique secretos; separar secreto/configuración no sensible. No se copiaron aquí los valores de secretos.

**Supuestos explícitos**

| Supuesto | En qué me baso | Cómo verificarlo | Riesgo si es falso |
|---|---|---|---|
| Los valores del archivo de ejemplo no se usan en producción. | El archivo se llama `.env.example`, pero compose tiene valores estáticos. | Revisar secretos y configuración del servicio desplegado. | Acceso a DB usando credenciales públicas/de muestra. |
| Ninguna credencial real quedó en historial. | Solo inspección de archivos actuales, no auditoría de todos los blobs/ramas. | Escanear historial y rotar cualquier secreto real detectado. | Credencial recuperable desde Git, incluso si fue borrada del árbol actual. |
| Variables de entorno se protegen en equipos compartidos. | La app las lee directamente; no gestiona almacén seguro. | Revisar ACL de servicio, shell, CI y perfiles. | Usuarios locales o procesos pueden leer secretos. |

## 6. Consultas SQL e inyección

**Estado encontrado.** Consultas de repositorios usan LINQ de EF Core con valores pasados como expresiones ([Repositorio.cs](C:/proyectos/SIGS/Supermercado.Datos/Repositorios/Repositorio.cs:12), [VentaRepositorio.cs](C:/proyectos/SIGS/Supermercado.Datos/Repositorios/VentaRepositorio.cs:22)). La única llamada SQL raw encontrada por búsqueda es DDL constante para índice único, sin concatenar entrada ([InicializadorBaseDatos.cs](C:/proyectos/SIGS/Supermercado.Datos/InicializadorBaseDatos.cs:39)). No encontré interpolación de entrada de usuario dentro de SQL. El nombre de tabla REST Supabase sí se concatena en URL, lo cual no es SQL injection, pero es configuración de endpoint no validada ([ClienteSincronizacionSupabase.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ClienteSincronizacionSupabase.cs:40)).

**Brechas y recomendación.** **Baja:** no se identifica una inyección SQL directa en el código inspeccionado. Mantener LINQ/parametrización; si se incorpora SQL raw, usar parámetros y no concatenar identificadores desde entradas/configuración. Validar tabla Supabase con lista permitida y host esperado (prioridad media por riesgo de enviar datos/credencial a destino no autorizado).

**Supuestos explícitos**

| Supuesto | En qué me baso | Cómo verificarlo | Riesgo si es falso |
|---|---|---|---|
| LINQ y EF Core se traducen a consultas parametrizadas en el proveedor usado. | Patrones observados en repositorios; no se inspeccionó SQL generado en runtime. | Revisar logs SQL de un entorno de prueba sin registrar parámetros sensibles. | Inyección si hubiera interpolación/función raw no detectada. |
| No existen consultas raw adicionales fuera de carpetas examinadas. | Búsqueda estática de `ExecuteSql`, `FromSql`, `SqlRaw`. | Repetir búsqueda en todo el repositorio y paquetes/extensiones. | Posible ruta de inyección fuera del alcance revisado. |

## 7. Auditoría y registros

**Estado encontrado.** Auditoría guarda hora, empleado, acción, entidad/ID y detalle ([ServicioAuditoria.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioAuditoria.cs:12), [RegistroAuditoria.cs](C:/proyectos/SIGS/Supermercado.Entidades/Seguridad/RegistroAuditoria.cs:5)). Login registra éxito y fallos incluyendo nombre de usuario en intentos ([ServicioAutenticacion.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioAutenticacion.cs:137), [ServicioAutenticacion.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioAutenticacion.cs:165)). Auditoría de supervisor incluye nombre y permiso; respaldo registra ruta; parámetros registran nombre de clave, no valor ([ServicioAutenticacion.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioAutenticacion.cs:96), [ServicioRespaldo.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ServicioRespaldo.cs:44), [ServicioParametros.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioParametros.cs:42)). Logger local conserva warnings/excepciones y escribe excepción completa ([LoggerArchivo.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/LoggerArchivo.cs:18)). En sincronización, errores HTTP y excepciones se guardan en el evento Outbox ([ClienteSincronizacionSupabase.cs](C:/proyectos/SIGS/Supermercado.Logica/Servicios/ClienteSincronizacionSupabase.cs:80)). Reset de clave retorna la temporal y el ViewModel la muestra en pantalla ([ServicioUsuarios.cs](C:/proyectos/SIGS/Supermercado.Logica/Seguridad/ServicioUsuarios.cs:43), [PersonalRolesViewModel.cs](C:/proyectos/SIGS/Supermercado.GUI/ViewModels/PersonalRolesViewModel.cs:408)).

**Brechas y recomendación.** **Alta:** claves temporales y credenciales demo visibles en pantalla; entregar temporal por canal individual seguro y no dejarla en mensajes persistentes/capturas. **Media:** revisar contenido de errores HTTP/exception antes de guardar; pueden reflejar datos del proveedor o detalles internos. Sanitizar/redactar y limitar longitud. **Media:** logs/auditoría no muestran protección contra alteración ni política de retención; limitar permisos de lectura/escritura, definir retención y exportar copia protegida. Evitar PII innecesaria en detalles y no registrar credenciales/tokens. No se observó que auditoría registre contraseñas directamente.

**Supuestos explícitos**

| Supuesto | En qué me baso | Cómo verificarlo | Riesgo si es falso |
|---|---|---|---|
| Logs, auditoría y Outbox pueden contener información operacional sensible. | Detalles, rutas, mensajes de error y payload se guardan. | Revisar muestras anonimizadas de archivos/tablas. | Exposición de PII, rutas internas o respuesta remota. |
| Los logs no tienen ACL/retención externas implementadas por la app. | El logger solo escribe archivo; no se ve política de permisos/rotación. | Revisar ACL, backups, retención y acceso de operador. | Lectura o manipulación local; crecimiento hasta llenar disco. |
| Respuestas de error no reflejan secretos. | El cuerpo HTTP completo se concatena en error Outbox. | Probar errores con datos sintéticos y revisar respuestas del proveedor. | Secreto o datos personales replicados en Outbox/auditoría. |

## Referencias

- IBM, categorías de ciberseguridad (guía usada para delimitar identidad, datos, cifrado, infraestructura y amenazas): [https://www.ibm.com/mx-es/think/cybersecurity](https://www.ibm.com/mx-es/think/cybersecurity)
- Npgsql, parámetros de conexión y valor por defecto de SSL Mode: [https://www.npgsql.org/doc/connection-string-parameters](https://www.npgsql.org/doc/connection-string-parameters)
- Supabase, conexión PostgreSQL y modos SSL: [https://supabase.com/docs/guides/database/connecting-to-postgres](https://supabase.com/docs/guides/database/connecting-to-postgres)
- Supabase, enforcement SSL para base y TLS de API: [https://supabase.com/docs/guides/platform/ssl-enforcement](https://supabase.com/docs/guides/platform/ssl-enforcement)
- BCrypt.Net-Next, implementación de BCrypt para .NET: [https://github.com/BcryptNet/bcrypt.net](https://github.com/BcryptNet/bcrypt.net)