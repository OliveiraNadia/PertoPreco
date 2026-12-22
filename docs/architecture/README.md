# Arquitetura — PertoPreço (Trabalho 2)

Este documento descreve a arquitetura **implementada** e a relaciona com a arquitetura-alvo do Trabalho 1 (AWS).
Todos os diagramas estão em Mermaid (renderizados pelo GitHub e exportáveis em <https://mermaid.live>).

## 1. Arquitetura geral

```mermaid
flowchart LR
    user([Consumidor / Supermercado / Admin]) -->|HTTP :8080| fe

    subgraph edge["rede pertopreco-edge"]
        fe["Front-end React + TypeScript<br/>servido por nginx<br/>(SPA + API gateway)"]
    end

    subgraph backend["rede interna pertopreco-backend"]
        sm["Supermercados API<br/>.NET 8 · :8080"]
        pr["Catálogo de Produtos API<br/>.NET 8 · :8080"]
        pc["Preços e Ofertas API<br/>.NET 8 · :8080"]
        sl["Listas de Compras API<br/>.NET 8 · :8080"]
        nt["Notificações Worker<br/>.NET 8 · :8080"]
        mq[("RabbitMQ<br/>exchange topic<br/>pertopreco.events")]
        subgraph pg["PostgreSQL 16 (1 instância, 1 banco + 1 usuário por serviço)"]
            db1[(supermarkets)]
            db2[(products)]
            db3[(prices)]
            db4[(shoppinglists)]
        end
    end

    fe -->|/api/supermarkets, /api/units| sm
    fe -->|/api/products, /api/categories| pr
    fe -->|/api/prices, /api/offers, /api/references| pc
    fe -->|/api/shopping-lists| sl
    fe -->|/api/notifications| nt

    sm --- db1
    pr --- db2
    pc --- db3
    sl --- db4

    sl -->|REST: unidades no raio| sm
    sl -->|REST: validar produto| pr
    sl -->|REST: lookup de preços| pc

    sm -. eventos .-> mq
    pr -. eventos .-> mq
    pc -. eventos .-> mq
    mq -. prices.references .-> pc
    mq -. shoppinglists.products .-> sl
    mq -. notifications.teams .-> nt
    nt -->|HTTPS POST Adaptive Card| teams([Microsoft Teams])
```

| Microsserviço | Bounded context (Trabalho 1) | Responsabilidade | Banco próprio |
|---|---|---|---|
| **Supermercados** | Supermercados e Unidades | Redes, CNPJ, unidades com geolocalização, aprovação/inativação, busca por raio | `supermarkets` |
| **Catálogo de Produtos** | Catálogo | Produtos por EAN/GTIN, marca, categoria, embalagem, busca | `products` |
| **Preços e Ofertas** | Preços e Ofertas | Preço por produto × unidade, validade, ofertas, histórico, revisão de discrepâncias | `prices` (+ réplicas de leitura) |
| **Listas de Compras** | Listas e Perfil | Listas, itens, quantidades, raio/localização, **comparação e ranking** | `shoppinglists` |
| Notificações (worker de apoio) | Observabilidade / Admin | Consome eventos e envia ao Microsoft Teams | — (log em memória) |

> O worker de Notificações é um componente de apoio exigido pelo critério de webhook; ele não substitui nenhum dos quatro microsserviços de domínio com CRUD.

### Decisões principais

| Decisão | Motivo |
|---|---|
| **Database per Service** — 1 banco e 1 usuário PostgreSQL por serviço (`infrastructure/database/init`) com `REVOKE ... FROM PUBLIC` | Nenhum serviço consegue ler o banco de outro, nem por engano. Mantém o isolamento do Trabalho 1 com custo de 1 container. |
| Réplicas de leitura (`product_references`, `unit_references`) no serviço de Preços, alimentadas por eventos | Preços valida produto/unidade **sem consulta síncrona** e sem acessar o banco alheio (consistência eventual). |
| **Transactional Outbox** em cada serviço produtor | O evento é gravado na mesma transação da alteração; um `OutboxDispatcher` publica no RabbitMQ. Sem perda de evento se o broker cair. |
| **Inbox / idempotência** (`processed_messages`) em cada consumidor | Entrega "pelo menos uma vez" do RabbitMQ não gera processamento duplicado. |
| Comparação síncrona orquestrada pelo serviço de Listas | É uma leitura que precisa de dados atuais de 3 serviços; usa `HttpClient` tipado com timeout, retry e circuit breaker (`Microsoft.Extensions.Http.Resilience`). |
| nginx como gateway | Um só endereço para o navegador (sem CORS), roteamento por prefixo e `resolver` do Docker — papel do API Gateway da AWS no Trabalho 1. |
| Exclusão lógica (`Inactive`) | Preserva histórico de preços e integridade referencial (PR02, US08). |

## 2. Comunicação entre os microsserviços

```mermaid
sequenceDiagram
    autonumber
    actor U as Consumidor
    participant FE as Front-end (nginx)
    participant SL as Listas de Compras
    participant SM as Supermercados
    participant PC as Preços e Ofertas

    U->>FE: Abrir comparador (lista, local, raio)
    FE->>SL: GET /api/shopping-lists/{id}/comparison?lat&lng&radiusKm
    Note over SL: X-Correlation-Id propagado em todas as chamadas
    SL->>SM: GET /api/units?latitude&longitude&radiusKm&status=Active
    SM-->>SL: unidades ativas + distância (Haversine)
    SL->>PC: GET /api/prices/lookup?productIds=…&unitIds=…
    PC-->>SL: preços + validade (Current / Expired / UnderReview)
    Note over SL: ComparisonCalculator<br/>total por loja, itens faltantes,<br/>ranking (total → distância), economia
    SL-->>FE: 200 ranking + matriz de preços
    FE-->>U: Ranking, total por loja, economia

    alt Preços indisponível
        SL--xPC: timeout / conexão recusada (2 retries + circuit breaker)
        SL-->>FE: 503 ProblemDetails "O serviço 'Preços e Ofertas' está indisponível"
    end
```

Outras chamadas síncronas: ao incluir um item na lista, **Listas → Catálogo** (`GET /api/products/{id}`) valida se o produto existe e está ativo e grava um *snapshot* (nome, marca, embalagem).

## 3. Fluxo dos eventos (assíncrono)

```mermaid
flowchart LR
    subgraph prod["Produtor (ex.: Catálogo)"]
        api["POST /api/products"] --> tx{{"1 transação"}}
        tx --> t1[(products)]
        tx --> t2[(outbox_messages)]
        t2 --> disp["OutboxDispatcher<br/>(1s, lote 50,<br/>publisher confirms)"]
    end
    disp -->|"routing key<br/>products.ProductCreated"| ex{{"exchange topic<br/>pertopreco.events"}}

    ex -->|"products.*<br/>supermarkets.Unit*…"| q1["prices.references"]
    ex -->|"products.ProductUpdated<br/>products.ProductDeactivated"| q2["shoppinglists.products"]
    ex -->|"#"| q3["notifications.teams"]

    q1 --> c1["Preços: ReferenceEventsHandler<br/>inbox + upsert da réplica"]
    q2 --> c2["Listas: ProductEventsHandler<br/>atualiza snapshot dos itens"]
    q3 --> c3["Notificações: TeamsEventHandler<br/>Adaptive Card → Teams"]

    c1 -. falha .-> r1["*.retry<br/>(TTL → volta à fila)"]
    r1 -. "após 3 retries" .-> d1["*.dlq"]
    d1 -. "EventProcessingFailed" .-> ex
```

| Evento | Produtor | Consumidores e efeito |
|---|---|---|
| `SupermarketCreated` / `SupermarketUpdated` | Supermercados | Notificações (Teams); Preços atualiza nome da rede nas réplicas de unidade |
| `SupermarketDeactivated` | Supermercados | Preços inativa as unidades replicadas → preços somem da comparação |
| `UnitCreated` / `UnitUpdated` / `UnitStatusChanged` | Supermercados | Preços cria/atualiza réplica de unidade (só unidades ativas aceitam preço) |
| `ProductCreated` / `ProductUpdated` / `ProductDeactivated` | Catálogo | Preços (réplica de produto); Listas (snapshot do item); Notificações |
| `PricePublished` / `PriceUpdated` / `PriceDeactivated` | Preços | Notificações (Teams) |
| `OfferPublished` | Preços | Notificações (Teams) |
| `PriceFlaggedForReview` | Preços | Notificações — alerta ao administrador (US11) |
| `EventProcessingFailed` | Qualquer consumidor (mensagem enviada à DLQ) | Notificações — "erro crítico" no Teams |

**Garantias implementadas**: outbox (sem perda), publisher confirms, filas *durable* e mensagens persistentes, ack manual, retry com atraso via fila `.retry` (TTL + dead-letter de volta à fila principal), DLQ após 3 tentativas, idempotência por `EventId` + consumidor, descarte de *snapshots* antigos (`LastEventAt`), JSON malformado vai direto para a DLQ.

### Equivalência com AWS SNS/SQS (Trabalho 1)

| Local (Docker) | AWS (Trabalho 1) |
|---|---|
| Exchange topic `pertopreco.events` | Tópico SNS por domínio (ou EventBridge bus) |
| Binding com routing key (`products.*`) | Subscription SNS → SQS com *filter policy* (`eventType`) |
| Fila `prices.references`, `shoppinglists.products`, `notifications.teams` | Filas SQS por consumidor |
| Fila `.retry` com TTL | *Visibility timeout* / `DelaySeconds` do SQS |
| Fila `.dlq` após 3 tentativas | *Redrive policy* do SQS com `maxReceiveCount = 3` |
| Tabela `processed_messages` | Idempotência no consumidor (DynamoDB/RDS) — igual |
| Outbox + dispatcher | Outbox + dispatcher (ou DynamoDB Streams / EventBridge Pipes) |

Trocar o broker exige somente outra implementação de `IEventPublisher` e do consumidor em `BuildingBlocks/Messaging`; os *handlers* de domínio não mudam.

## 4. Infraestrutura Docker

```mermaid
flowchart TB
    subgraph host["Host (docker compose up --build)"]
        p8080(["localhost:8080"]) --> fe
        p5101(["localhost:5101-5105<br/>(Swagger de cada API)"])
        p15672(["127.0.0.1:15672<br/>RabbitMQ Management"])
        p5433(["127.0.0.1:5433<br/>PostgreSQL"])
    end

    subgraph edgeNet["network: pertopreco-edge"]
        fe["frontend<br/>nginx:1.29-alpine"]
    end

    subgraph backNet["network: pertopreco-backend"]
        pg[("postgres:16-alpine<br/>volume pertopreco-pgdata<br/>init: 4 bancos + 4 usuários")]
        mq[("rabbitmq:3.13-management<br/>volume pertopreco-rabbitmq-data")]
        sm["supermarkets"]
        pr["products"]
        pc["prices"]
        sl["shopping-lists"]
        nt["notifications"]
    end

    fe --> sm & pr & pc & sl & nt
    sm & pr & pc & sl --> pg
    sm & pr & pc & sl & nt --> mq
    p5101 -.-> sm & pr & pc & sl & nt
    p15672 -.-> mq
    p5433 -.-> pg
```

Ordem de inicialização garantida por `depends_on: condition: service_healthy`:

```mermaid
flowchart LR
    pg[postgres healthy] --> sm & pr & pc
    mq[rabbitmq healthy] --> sm & pr & pc & nt
    sm[supermarkets healthy] --> sl
    pr[products healthy] --> sl
    pc[prices healthy] --> sl
    sl[shopping-lists healthy] --> fe[frontend]
    nt[notifications healthy] --> fe
```

- Health checks: `pg_isready` no último banco criado pelo script de init (garante que os 4 bancos existem), `rabbitmq-diagnostics check_port_connectivity`, `GET /health/live` nas APIs (o endpoint `GET /health` também verifica banco e broker), `GET /healthz` no nginx.
- Imagens multi-stage (SDK → runtime Alpine), usuário não-root (UID 10001), `apk upgrade` para correções de segurança.
- Portas de infraestrutura publicadas apenas em `127.0.0.1`.

## 5. Pipeline CI/CD

```mermaid
flowchart LR
    trig(["push na main<br/>ou pull request"]) --> b & f
    b["backend<br/>restore · dotnet format<br/>build -warnaserror<br/>NuGet vulneráveis<br/>testes unitários"] --> i["integração<br/>Testcontainers<br/>(PostgreSQL + RabbitMQ)"]
    f["frontend<br/>npm ci · tsc · vite build<br/>npm audit"] --> e
    b --> e["e2e<br/>docker compose up --build --wait<br/>smoke test (44 verificações)<br/>Playwright (21 testes)"]
    i --> img
    e --> img["imagens (matriz × 6)<br/>buildx · Trivy HIGH/CRITICAL<br/>push GHCR (somente main)"]
    img --> r{{"resultado<br/>falha se qualquer job falhar"}}
    trig --> cq["CodeQL<br/>C# + TypeScript"]
    img -. "vars.AWS_DEPLOY_ENABLED" .-> cd["CD (cd.yml)<br/>GHCR → ECR → ECS<br/>condicionado a credenciais AWS"]
```

## 6. Relação com a topologia AWS do Trabalho 1

| Trabalho 1 (produção) | Trabalho 2 (implementado, local) |
|---|---|
| CloudFront + S3 (front-end) | nginx servindo o build do Vite |
| API Gateway + Cognito | nginx como gateway (autenticação fora do escopo do MVP — ver limitações) |
| ECS Fargate (1 serviço por microsserviço) | 1 container por microsserviço no Docker Compose |
| RDS PostgreSQL por serviço | PostgreSQL 16 com 1 banco + 1 usuário por serviço |
| SNS + SQS + DLQ | RabbitMQ: exchange topic + filas + retry + DLQ |
| CloudWatch / X-Ray | Logs JSON no stdout + `X-Correlation-Id` ponta a ponta + health checks |
| GitHub Actions → ECR → ECS | GitHub Actions → GHCR; `cd.yml` pronto para ECR/ECS quando houver conta AWS |
