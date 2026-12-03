# Plan — 906 Inteligencia artificial con Gemini

| Campo | Valor |
|---|---|
| Módulo | `906-ia-bedrock` |
| Versión | 0.2.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-12-02 |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |
| Constitución | v1.3.0 (propuesta) |

## 1. Resumen técnico

- `Application/Ai`: contratos (`IAiTextGenerator`, `IAiUsageLimiter`, `AssistantOptions`), `PersonalDataRedactor` y los casos de uso `AiIdeasHandler` y `AssistantHandler`.
- `Infrastructure/Ai`: `GeminiTextGenerator` (HTTP a `generateContent`), `DisabledAiTextGenerator` y `DistributedAiUsageLimiter` (contadores en Redis).
- `Api`: `AiController` con los dos endpoints.
- Sin paquetes nuevos de terceros: solo `Microsoft.Extensions.Options` en `Application`.

## 2. Contexto técnico

| Aspecto | Decisión |
|---|---|
| Proveedor | Gemini API v1beta, `POST models/{modelo}:generateContent` |
| Formato | `systemInstruction`, `contents` (roles `user` y `model`) y `generationConfig` con `responseMimeType = application/json` y `responseJsonSchema` |
| Persistencia | Ninguna para conversaciones; contadores diarios en la caché distribuida con caducidad de 26 h |
| Configuración | Sección `Assistant` (`Enabled`, `ModelId`, `MaxOutputTokens`, `DailyLimitPerUser`, `GlobalDailyLimit`) y `Gemini:ApiKey` desde SSM |

## 3. Constitution Check

| Art. | Tema | Resultado | Cómo se cumple |
|---|---|---|---|
| VII | Costo | ✅ | Plan gratuito sin facturación; topes propios por debajo de la cuota |
| V | Seguridad | ✅ | Clave en SSM, roles, filtros de datos personales y esquema de salida |
| III | Arquitectura | ✅ | El dominio no conoce al proveedor; se cambia por configuración |

## 4. Estructura

```text
src/VirGo.Application/Ai/       # contratos, redactor y casos de uso
src/VirGo.Infrastructure/Ai/    # Gemini, generador apagado y contadores
src/VirGo.Api/Controllers/AiController.cs
```

## 5. Decisiones técnicas (ADR)

| ADR | Decisión | Alternativas descartadas | Motivo |
|---|---|---|---|
| ADR-48 | HTTP directo con `HttpClient` | SDK de Google | Sin dependencias nuevas; el contrato es pequeño |
| ADR-49 | Apagado por defecto | Activo al desplegar | Se enciende solo con acuerdo |
| ADR-50 | Salida JSON con esquema | Texto libre | La API valida y recorta lo que devuelve el modelo |

## 6. Diseño

### 6.1 Límites

| Límite | Valor inicial |
|---|---|
| Peticiones por persona al día | 20 |
| Peticiones totales al día | 500 |
| *Tokens* de salida por respuesta | 600 |
| Historial enviado | 10 turnos |
| Tiempo máximo por llamada | 15 s |

### 6.2 Respuestas de error

| Caso | HTTP |
|---|---|
| Datos inválidos | 400 (Problem Details por campo) |
| Evento ajeno o inexistente | 404 |
| Límite por persona | 429 |
| Apagado, tope global, cuota de Gemini o falla del proveedor | 503 |

## 7. DevSecOps y CI/CD

| Gate | Herramienta | Cuándo |
|---|---|---|
| Pruebas | xUnit con un proveedor falso (sin red) | PR |
| Secretos | Gitleaks | PR |

## 8. Estrategia de pruebas

| Nivel | Dónde | Qué cubre |
|---|---|---|
| Unitarias | `VirGo.UnitTests/AiTests.cs` | Redactor, ideas, cliente de Gemini, límites y apagado |
| Integración | `VirGo.IntegrationTests/AiTests.cs` | Contrato HTTP, 400, 401 y 503 |
| Humo | T90604 | Una pregunta real con el asistente activo |

## 9. Riesgos y mitigaciones

| Riesgo | Mitigación |
|---|---|
| Google retira el modelo | `Assistant__ModelId` se cambia sin código |
| Cuota gratuita agotada | 503 claro; topes propios menores que la cuota |
| Alguien activa la facturación | Regla explícita en el spec y en `memoria.md` |

## 10. Fases

| Fase | Contenido | Tareas |
|---|---|---|
| F0 | Decisiones de proveedor y clave | T90601 |
| F1 | Implementación y pruebas | T90602–T90603 |
| F2 | Activación y cierre | T90604–T90605 |
