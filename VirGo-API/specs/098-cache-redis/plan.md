# Plan — 098 Caché distribuida con Redis

| Campo | Valor |
|---|---|
| Módulo | `098-cache-redis` |
| Estado | Código e invalidación listos; falta crear Upstash y guardar su conexión en SSM |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Resumen técnico

`ICacheService` vive en Application. `DistributedCacheService` lo implementa sobre `IDistributedCache`, y `CachedVenueRepository` decora `IVenueRepository`, sin cambiar controladores ni casos de uso.

## 2. Decisiones técnicas (ADR)

| ADR | Decisión | Alternativas descartadas | Motivo |
|---|---|---|---|
| ADR-34 | **Upstash, plan gratuito**, región `us-east-1`, conexión por TLS. Elegido por Karasu el 2026-11-29 como excepción externa del Art. VII | ElastiCache | ElastiCache tiene costo mínimo mensual y requiere VPC; una Lambda en VPC necesitaría NAT para llegar a Atlas (~US$32/mes), prohibido por el Art. VII |
| ADR-35 | Fallo abierto: si Redis falla se usa la base | Fallar la solicitud | La caché nunca debe tumbar la API |
| ADR-36 | Sesiones y bloqueos siguen en MongoDB | Blacklist en Redis, como la referencia | Un logout debe ser definitivo aunque Redis se reinicie |
| ADR-37 | **Versión del catálogo** en la llave de cada lista (`cache:venues:version`). Editar o publicar un salón borra la versión; la siguiente lectura crea otra | Borrar llave por llave; `KEYS`/`SCAN` | Las llaves de lista son hashes de los filtros y no se pueden enumerar; `SCAN` cuesta comandos y no escala. La versión es un `DEL` por cambio y un `GET` extra por lectura |

## 3. Configuración

| Clave | Origen |
|---|---|
| `Redis:ConnectionString` | SSM `/virgo/prod/Redis/ConnectionString` (SecureString). La API carga todo `/virgo/prod/` al arrancar (`Aws:ParameterPrefix`), así que **no hay que cambiar `template.yaml`** |

Formato de StackExchange.Redis para Upstash:

```text
<endpoint>.upstash.io:6379,password=<token>,ssl=True,abortConnect=False
```

El valor solo se escribe en SSM (`aws ssm put-parameter --type SecureString`), nunca en el repositorio, el chat ni los logs.

## 4. Costo

$0 con el plan gratuito de Upstash: 256 MB y 500 000 comandos al mes, según su página de precios. Confirmarlo al crear la base. Cada lectura del catálogo usa 2 o 3 comandos (versión, lista y, si falta, escritura).

## 5. Riesgos

| Riesgo | Mitigación |
|---|---|
| Agotar los comandos gratuitos | Solo catálogo público, TTL cortos y fallo abierto: al agotarse, la API sigue con MongoDB |
| Datos desactualizados | Detalle, «mis salones» y todas las listas se borran al editar o publicar (ADR-37); el resto vence en 30–60 s |
| Sin Redis, cada Lambda tiene su caché en memoria y no ve los borrados de las demás | Por eso se conecta Upstash; mientras tanto el desfase máximo es de 60 s |
