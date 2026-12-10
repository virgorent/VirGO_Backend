# Auditorías previas

Auditoría propia del equipo antes de la evaluación, con las preguntas de los prompts v2 del profesor (18/11/2026).

| Archivo | Contenido |
|---|---|
| [backend.md](backend.md) | Sección 1: VirGO_Backend |
| [movil.md](movil.md) | Secciones 2 y 3: VirGO_Movil |

Cada fila cita su evidencia. Las pruebas corridas en otros equipos se registran en la sección final de cada archivo como *reportadas*, con su evidencia adjunta en `evidencias/`.

## Porcentaje de seguridad reproducible

El porcentaje DevSecOps se calcula con un script de reglas fijas, no con un modelo de IA, para que dé lo mismo en cualquier computadora:

```bash
python auditorias/auditar.py --backend RUTA/VirGO_Backend --movil RUTA/VirGO_Movil
```

- Hace `git fetch` y revisa `origin/main` de los dos repos sin cambiar de rama (`--ref` para otra rama, `--sin-fetch` para no descargar).
- Cada control vale 1 o 0 según una comprobación fija sobre los archivos del commit; la salida muestra el SHA y la evidencia.
- El WAF cuenta solo si está en `template.yaml` **y** la variable de Actions `ENABLE_WAF` vale `true` (se lee con `gh`; requiere sesión de `gh`).
- Mismo commit = mismo resultado. Si dos personas obtienen números distintos, comparen el SHA: uno de los dos no tiene `origin/main` actualizado.
- Los asistentes de IA (opencode, Claude) deben **ejecutar el script y copiar su tabla**, no calcular el porcentaje por su cuenta.
