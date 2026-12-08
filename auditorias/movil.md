# Auditoría previa — Móvil (VirGO_Movil)

| Campo | Valor |
|---|---|
| Base | Prompts de evaluación v2 (18/11/2026), secciones 2 y 3 |
| Código auditado | `develop` con la **0.3.2** (`versionCode` 5): push #74, ML Kit #79, pausar/eliminar salón #75, sesión renovable #76 |
| Fecha | 2026-12-08 (actualizada; primera versión 2026-12-03) |
| Elaboró | Karasu + Claude |

> **Nota para quien audite:** los conteos salen de `develop` en `24cce47` (**0.3.2**, `versionCode` 5) y del CI `movil-build-test` de cada PR (en verde). Lo marcado como **No** o **Parcial** está pendiente de verdad.

## 1. Seguridad

| # | Pregunta | Respuesta | Evidencia |
|---|---|---|---|
| 1 | % de seguridad DevSecOps | **≈ 83 %** con 12 controles: cumple 10 (HTTPS obligatorio sin *cleartext*, *certificate pinning*, token cifrado con Tink + Android Keystore, respaldo desactivado, ofuscación R8 en release, un solo componente exportado (*launcher*), permisos mínimos, gitleaks + dependency-review, CodeQL, firma de release con secretos) y falta en 2 (Play Integrity / detección de *root*, MFA) | ver abajo |
| 2 | OWASP Mobile Top 10 | M1 credenciales: token en almacenamiento cifrado ✅ · M2 cadena de suministro: Dependabot + dependency-review ✅ · M3 autenticación: JWT del servidor, cierre por 401 ✅ · M4 validación de entradas: validación en app + servidor ✅ · M5 comunicación: HTTPS + *pinning* hasta 2027-12-31 ✅ · M6 privacidad: permisos mínimos, aviso de privacidad (#67) ✅ · M7 protección binaria: **Parcial** (R8 activo, sin verificación de integridad) · M8 configuración: sin *cleartext*, `networkSecurityConfig` ✅ · M9 almacenamiento: DataStore cifrado con Tink + Keystore, respaldo desactivado ✅ · M10 criptografía: la del sistema, sin algoritmos propios ✅ | `app/src/main/res/xml/network_security_config.xml`, `core/datastore/.../TokenStoreImpl.kt`, `AndroidManifest.xml` |
| 3 | Vulnerabilidades críticas | **Ninguna abierta** en CodeQL, gitleaks y dependency-review de los PRs. Riesgo conocido: sin Play Integrity / detección de *root* | CI de #54 y #65 |
| 4 | ¿Nivel bancario/fintech? | **No.** Faltaría Play Integrity, detección de *root*/emulador, MFA y pentest | — |
| 5 | DevSecOps en CI | `movil-ci`: **ktlint, detekt, Android lint, pruebas unitarias, PIT (mutación)**, compilación; `movil-codeql`: **CodeQL**; `security`: **gitleaks** y **dependency-review**; Dependabot | `.github/workflows/` |
| 6 | DevSecOps en CD | `movil-release`: `assembleRelease` + `bundleRelease` **firmados** con la llave en GitHub Secrets (se decodifica en el runner y no queda en el repo); publicación en Play (prueba interna) | `movil-release.yml` |

## 2. Alcance y proceso

| # | Pregunta | Respuesta | Evidencia |
|---|---|---|---|
| 7 | Endpoints que consume la app | **79** métodos HTTP en las interfaces Retrofit de `core/network`, usados por **40** pantallas (`*Screen.kt`). **Todas responden en producción**, incluidas reseñas y contacto (08/12) | `core/network/src/main/.../api/` |
| 8 | Agentes de IA | **10**: 5 globales + 5 de móvil (`arquitecto-movil`, `dev-android`, `qa-movil`, `seguridad-ci`, `ui-designsystem`) | `.opencode/agents/`, `VirGo-Movil/.opencode/agents/` |
| 9 | Skills | **6**: 2 globales + 4 de móvil (`compilar-publicar-apk`, `registrar-memoria`, `sdd-flujo`, `verificar-constitucion`) | `VirGo-Movil/.opencode/skills/` |
| 10 | ¿Memoria? | **Sí:** `Memoria.md` (global) y `VirGo-Movil/memoria.md` | — |
| 16 | MCP | `figma` y `github` | `VirGo-Movil/opencode.json` |

## 3. Pruebas

| # | Pregunta | Respuesta |
|---|---|---|
| 11 | Unitarias | **Sí: 918 métodos `@Test`** en `src/test` (ViewModels, repositorios con MockWebServer, validadores). CI `movil-build-test` en verde en `develop` |
| 12 | Seguridad | **Sí:** 4 pruebas en dispositivo (`SecurityDeviceTest`: permisos —solo ubicación aproximada—, respaldo desactivado, *cleartext* bloqueado, API por HTTPS) + pruebas unitarias (`CertificatePinningConfigTest`, cierre por 401, token fuera del `PUT` a S3, validación de entradas) |
| 13 | Integración / instrumentadas | **Sí: 14 pruebas en dispositivo** (`androidTest`, spec `039`): validación del acceso y sesión real contra la API (entrar, recorrer pestañas y cerrar sesión). En el PR #64 |
| 14 | Pantallas con consumo de endpoints sin alguna prueba | Las pantallas de 045–050 (verificar correo, avisos, ayuda, fotos, galería, decidir cotización) tienen **unitarias**, pero **no** pruebas en dispositivo. Lo mismo chat, proveedores y fotos: solo unitarias |
| 15 | Otras pruebas | **PIT** (mutación), ktlint, detekt, Android lint, revisión visual de Cesar en #65 |

## 4. Funciones

| # | Pregunta | Respuesta |
|---|---|---|
| 17 | ¿Se valida la carga de imágenes contra contenido inapropiado? | **Parcial.** El servidor revisa que sea **JPG o PNG real** (bytes) y de **máximo 5 MB**. La app (spec `056`, #79) etiqueta la foto **en el teléfono con ML Kit** antes de subirla y avisa si no parece de un salón o evento. **No** detecta contenido explícito: el modelo base de ML Kit no tiene etiquetas para eso |
| 18 | ¿Se valida texto inapropiado? | **Sí, en el servidor** (spec `104`): lista de palabras con normalización de acentos, números que imitan letras y letras separadas. Aplica a registro, salones, eventos, cotizaciones, chat, asistente y contacto; responde 400 por campo |
| 19 | ¿Módulo para eliminar la cuenta? | **Sí:** Perfil → Eliminar cuenta → `DELETE /api/v1/users/me`. Borrado **definitivo**; con reservas activas muestra el mensaje del servidor (409) sin cerrar la sesión |
| 20 | Permisos | `INTERNET` y **ubicación aproximada** (`ACCESS_COARSE_LOCATION`), pedida solo al tocar «Cerca de mí» o «Usar mi ubicación». Con push (spec `055`, #74) se agrega **`POST_NOTIFICATIONS`** (Android 13+), pedido una vez tras iniciar sesión; la app funciona si se niega. Fotos con el selector del sistema, sin permiso de archivos |
| 21 | ¿Persiste la sesión? | **Sí.** El token se guarda cifrado (DataStore + Tink/Keystore); al cerrar y abrir la app sigue la sesión hasta *logout*, borrado de cuenta o 401 |
| 22 | Machine Learning | **Sí (spec `056`, #79, en `develop`):** **Google ML Kit Image Labeling** con el modelo base incluido en la app. Corre en el teléfono, sin red ni costo, y etiqueta las fotos de salones y galerías antes de subirlas para avisar si no parecen de un salón o evento. La foto no se envía a ningún servicio para esto |
| 23 | IA generativa | **Sí:** asistente de planeación y Studio de ideas de decoración con costo, vía la API (Google Gemini). La app no tiene la llave; 503 = no disponible, 429 = límite diario |
| 24 | ¿Logout con endpoint? | **Sí:** `POST /api/v1/auth/logout` (`AccountRepositoryImpl.logout`) |
| 25 | Notificaciones push | **Sí:** Firebase Cloud Messaging. Backend #104 (spec `105`, **desplegado**): `POST`/`DELETE /api/v1/devices` y envío asíncrono por la cola desde el worker. App (spec `055`, #74, en `develop`): servicio de Firebase, canal «Avisos de VirGo», token registrado al iniciar sesión y borrado al cerrarla. **Flujos:** cotización nueva (al dueño), cotización respondida (al cliente), reserva creada (cliente y dueño), reserva confirmada o cancelada (al cliente) y mensaje de chat (al otro participante). Al tocarla abre la cotización, la reserva o el chat. Texto genérico, sin datos personales en la pantalla de bloqueo |

## 5. Automatización en dispositivo (sección 3)

Requisitos: depuración USB activa y el teléfono visible en `adb devices`.

```powershell
cd VirGo-Movil
$env:VIRGO_E2E_EMAIL = "<correo de una cuenta cliente de prueba>"
$env:VIRGO_E2E_PASSWORD = "<su contraseña>"
.\scripts\pruebas-dispositivo.ps1
```

El script corre `:app:connectedDebugAndroidTest`. Sin las dos variables, la prueba de sesión se omite (no falla) y las de acceso corren igual.

## 6. Pendientes reales

| Pendiente | Responsable |
|---|---|
| ✅ Hecho: #54, #61, #62, #63, #64, #66, #67, #68 y la 0.3.0/0.3.1 (#70–#72) ya están en `develop` | — |
| Seguridad de los datos en Play: declarar el asistente (Gemini) como datos compartidos | Karasu |
| Denunciar y bloquear usuarios en el chat (requisito de Play para producción) | Equipo |
| Publicar push y ML en Play (0.3.2): el AAB debe compilarse con `virgo.firebase.*` para que lleguen las notificaciones | Karasu |
| Play Integrity, moderación de contenido explícito en imágenes | Después de la entrega |

## 7. Pruebas ejecutadas en otros equipos

Pruebas que el equipo reporta haber corrido fuera de este repositorio. **Evidencia por adjuntar** (captura o log en `auditorias/evidencias/`):

| Prueba | Quién | Fecha | Resultado reportado | Evidencia |
|---|---|---|---|---|
| | | | | Pendiente |
