# Webhook do Microsoft Teams

## Como funciona

```mermaid
sequenceDiagram
    participant API as Microsserviço (ex.: Supermercados)
    participant MQ as RabbitMQ
    participant NT as Notificações Worker
    participant T as Microsoft Teams
    API->>API: grava dado + evento na outbox (1 transação)
    API->>MQ: publica SupermarketCreated
    MQ->>NT: fila notifications.teams (binding "#")
    NT->>NT: idempotência, filtro Teams__Events, monta Adaptive Card
    NT->>T: HTTPS POST (URL de TEAMS_WEBHOOK_URL)
    T-->>NT: 200/202 → "TEAMS SENT" no log
    Note over NT,T: 408/429/5xx/rede → exceção → retry (até 3) → DLQ<br/>4xx permanente → "Failed" registrado, sem retry
```

Eventos notificados por padrão (`Teams__Events`): `SupermarketCreated`, `ProductCreated`, `PricePublished`, `OfferPublished`, `PriceFlaggedForReview` e `EventProcessingFailed` (erro crítico: mensagem que foi para a DLQ).

Cada mensagem traz: **nome do evento**, **data e horário** (Brasília), **descrição**, **identificação** do supermercado/unidade/produto/preço, serviço de origem e `correlationId`.

Os eventos da carga inicial (`demo-seed`) não são enviados, para não inundar o canal.

## Configurar (sem expor a URL)

1. No Teams, no canal desejado: **⋯ → Workflows → "Enviar alertas de webhook a um canal"** (*Post to a channel when a webhook request is received*). Conclua e **copie a URL** gerada.
   (Conectores "Incoming Webhook" legados também funcionam; o payload é um Adaptive Card compatível com os dois.)
2. Na raiz do projeto, no arquivo **`.env`** (que está no `.gitignore` e nunca é versionado):
   ```bash
   TEAMS_WEBHOOK_URL=https://...cole-a-url-aqui...
   ```
3. Recrie o worker: `docker compose up -d notifications`
4. Confira: `curl -s localhost:5105/api/notifications/status` → `{"teamsConfigured":true,…}` (a URL nunca é devolvida).
5. Teste: `curl -s -X POST localhost:5105/api/notifications/test` ou cadastre um supermercado na tela **Supermercados**.
6. O resultado de cada envio aparece no **Dashboard** ("Eventos recentes"), em `GET /api/notifications` e no log: `docker compose logs notifications | grep TEAMS`.

No GitHub Actions o webhook **não** é configurado (os testes usam um endpoint capturado, sem rede).

## Estado da entrega real

| Item | Situação |
|---|---|
| Código do envio, filtro, retry, DLQ, idempotência, registro do resultado | Implementado e testado (unitários `TeamsEventHandlerTests`, `TeamsMessageBuilderTests`; integração confirmando o POST com o conteúdo esperado) |
| URL por variável de ambiente, fora do código | Implementado (`TEAMS_WEBHOOK_URL` → `Teams__WebhookUrl`) |
| **Mensagem recebida em um canal real do Teams** | **NÃO REALIZADA nesta entrega** — o webhook do canal não foi configurado. Sem ela, as notificações são registradas como *Skipped* ("Webhook do Teams não configurado"). |

Quando a URL for configurada e a mensagem aparecer no canal, registrar a captura em `docs/evidence/screenshots/13-teams-mensagem.png` e atualizar este quadro e a matriz de evidências.
