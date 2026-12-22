# PertoPreço

**O menor preço, perto de você.** Plataforma de comparação de preços de supermercados por proximidade.

> FIAP · MBA em Engenharia de Software · *Software Engineering Development* — Trabalho 2
> Prof. André Pontes Sampaio · **Startup One — Nádia e Letícia**

[![CI](https://github.com/OliveiraNadia/PertoPreco/actions/workflows/ci.yml/badge.svg)](https://github.com/OliveiraNadia/PertoPreco/actions/workflows/ci.yml)
[![CodeQL](https://github.com/OliveiraNadia/PertoPreco/actions/workflows/codeql.yml/badge.svg)](https://github.com/OliveiraNadia/PertoPreco/actions/workflows/codeql.yml)

![Comparador de preços](docs/evidence/screenshots/06-comparador.png)

## Sumário

1. [Apresentação](#1-apresentação)
2. [Objetivo da aplicação](#2-objetivo-da-aplicação)
3. [Arquitetura da solução](#3-arquitetura-da-solução)
4. [Tecnologias utilizadas](#4-tecnologias-utilizadas)
5. [Os quatro microsserviços](#5-os-quatro-microsserviços)
6. [Endpoints](#6-endpoints)
7. [Banco de dados](#7-banco-de-dados)
8. [Comunicação síncrona](#8-comunicação-síncrona)
9. [Comunicação assíncrona](#9-comunicação-assíncrona)
10. [Webhook do Microsoft Teams](#10-webhook-do-microsoft-teams)
11. [Testes automatizados](#11-testes-automatizados)
12. [Execução com Docker](#12-execução-com-docker)
13. [Pipeline CI/CD](#13-pipeline-cicd)
14. [Variáveis de ambiente](#14-variáveis-de-ambiente)
15. [Passo a passo para demonstração](#15-passo-a-passo-para-demonstração)
16. [Limitações conhecidas](#16-limitações-conhecidas)

Documentação complementar: [arquitetura e diagramas](docs/architecture/README.md) · [APIs](docs/api/README.md) · [testes](docs/testing/README.md) · [deploy](docs/deployment/README.md) · [Teams](docs/deployment/teams-webhook.md) · [evidências e matriz de rastreabilidade](docs/evidence/README.md) · [apresentação (PowerPoint)](docs/presentation/PertoPreco_Trabalho2.pptx) · [roteiro do vídeo](docs/presentation/roteiro-video.md) · [relatório de conformidade](docs/COMPLIANCE.md)

---

## 1. Apresentação

O consumidor gasta tempo e dinheiro sem saber qual supermercado próximo tem a compra completa mais barata: os preços mudam todo dia, as ofertas ficam espalhadas e comparar item a item é inviável.

O **PertoPreço** resolve isso: o consumidor informa sua localização e um raio de busca, monta a lista de compras e vê **o ranking dos supermercados mais vantajosos**, considerando o **total da lista** e a **distância**. Os supermercados parceiros cadastram unidades, produtos, preços e ofertas.

| Público-alvo | Valor |
|---|---|
| Consumidores (famílias, quem faz compra do mês) | Economia no total da lista sem visitar várias lojas |
| Supermercados de bairro e redes | Visibilidade das ofertas para quem está perto |
| Administração da plataforma | Qualidade dos dados (aprovação de unidades, revisão de preços discrepantes) |

## 2. Objetivo da aplicação

Transformar a arquitetura do Trabalho 1 em um **MVP funcional, executável e testado**, que demonstra na prática:
quatro microsserviços com CRUD, banco por serviço, comunicação REST e por eventos, front-end integrado, testes unitários/integração/UI, conteinerização, integração com Teams e pipeline CI/CD.

Funcionalidades do Trabalho 1 no MVP:

| F | Funcionalidade (Trabalho 1) | Trabalho 2 |
|---|---|---|
| F01 | Cadastrar e autenticar consumidor | ❌ fora do MVP |
| F02 | Gerenciar perfil e localização | ◐ localização (GPS, pontos de referência ou coordenadas) salva na lista; sem perfil/conta |
| F03 | Definir raio de busca | ✅ 1–20 km, padrão 5 km |
| F04 | Pesquisar produtos e montar lista | ✅ |
| F05 | Consultar preços por estabelecimento | ✅ |
| F06 | Comparar preços e calcular distância | ✅ |
| F07 | Listar supermercados mais vantajosos | ✅ ranking + economia |
| F08 | Visualizar ofertas | ✅ |
| F09 | Cadastrar e gerenciar supermercados | ✅ redes e unidades |
| F10 | Publicar produtos e preços | ✅ |
| F11 | Administrar plataforma e dados | ◐ aprovação de unidades e revisão de preços discrepantes |
| F12 | Receber alertas de oferta | ◐ ofertas notificadas no Teams (canal da equipe), sem push ao consumidor |

## 3. Arquitetura da solução

```mermaid
flowchart LR
    user([Navegador]) -->|:8080| fe["Front-end React<br/>nginx (SPA + gateway)"]
    fe --> sm["Supermercados"] & pr["Catálogo de Produtos"] & pc["Preços e Ofertas"] & sl["Listas de Compras"] & nt["Notificações"]
    sm --- d1[(supermarkets_db)]
    pr --- d2[(products_db)]
    pc --- d3[(prices_db)]
    sl --- d4[(shoppinglists_db)]
    sl -->|REST| sm
    sl -->|REST| pr
    sl -->|REST| pc
    sm & pr & pc -. eventos .-> mq{{RabbitMQ<br/>pertopreco.events}}
    mq -.-> pc & sl & nt
    nt -->|webhook| teams([Microsoft Teams])
```

- **Microsserviços** independentes em .NET 8, cada um com seu banco, migrations, Swagger, health check e Dockerfile.
- **Database per Service**: um banco e um usuário PostgreSQL por serviço; nenhum serviço acessa o banco de outro.
- **Event-driven**: *transactional outbox* nos produtores, consumidores idempotentes, retry e DLQ.
- **Gateway**: nginx serve o front-end e roteia `/api/*` para cada serviço (papel do API Gateway da AWS).
- Código compartilhado mínimo em `backend/BuildingBlocks` (erros, correlação, mensageria, hosting), sem regras de domínio.

Os cinco diagramas (arquitetura geral, comunicação, eventos, Docker e CI/CD) e a relação com a topologia AWS do Trabalho 1 estão em **[docs/architecture](docs/architecture/README.md)**.

Estrutura do repositório:

```
backend/
  BuildingBlocks/            erros RFC 7807, correlation id, RabbitMQ, outbox/inbox, hosting
  Supermarkets/              Microsserviço 1  (Domain · Application · Infrastructure · Controllers)
  Products/                  Microsserviço 2
  PricesOffers/              Microsserviço 3
  ShoppingLists/             Microsserviço 4
  Notifications/             worker de apoio: eventos → Microsoft Teams
frontend/                    React 18 + TypeScript + Vite; nginx.conf (gateway)
infrastructure/database/     script de init: 4 bancos + 4 usuários
tests/unit · tests/integration · tests/ui
scripts/smoke-test.sh        CRUD ponta a ponta dos 4 serviços
.github/workflows/           ci.yml · codeql.yml · cd.yml
docs/                        architecture · api · testing · deployment · evidence · presentation
docker-compose.yml · .env.example
```

## 4. Tecnologias utilizadas

| Camada | Tecnologias |
|---|---|
| Backend | C# 12, .NET 8 (LTS), ASP.NET Core Web API, Entity Framework Core 8 + Npgsql, Swashbuckle (OpenAPI 3), RabbitMQ.Client, Microsoft.Extensions.Http.Resilience |
| Front-end | React 18, TypeScript 5, Vite 5, React Router 7, lucide-react, CSS próprio responsivo (design system em `styles.css`) |
| Persistência | PostgreSQL 16, EF Core Migrations |
| Mensageria | RabbitMQ 3.13 (exchange topic, filas de retry e DLQ) |
| Testes | xUnit, Moq, FluentAssertions, Testcontainers, Microsoft.AspNetCore.Mvc.Testing, Playwright |
| Infraestrutura | Docker, Docker Compose, nginx |
| CI/CD e qualidade | GitHub Actions, GHCR, Trivy, CodeQL, `dotnet format`, `npm audit`, Dependabot |
| Integração | Microsoft Teams (Workflows / Incoming Webhook, Adaptive Card) |

Padrões: microsserviços, DDD (agregados e invariantes no domínio), camadas inspiradas em Clean Architecture (Domain → Application → Infrastructure/API), DTOs, REST, Event-Driven, Outbox/Inbox, Database per Service, SOLID (serviços por interface, `TimeProvider` injetado, *handlers* de evento separados). Repository Pattern não foi usado: o `DbContext` do EF Core já cumpre esse papel e uma camada extra não agregaria valor.

## 5. Os quatro microsserviços

| # | Serviço | Responsabilidades | Eventos publicados | Consome |
|---|---|---|---|---|
| 1 | **Supermercados** (`:5101`) | Redes (CNPJ validado), unidades com endereço e geolocalização, aprovação/inativação, **busca de unidades por raio** (Haversine) | `SupermarketCreated/Updated/Deactivated`, `UnitCreated/Updated/StatusChanged` | — |
| 2 | **Catálogo de Produtos** (`:5102`) | Produtos por EAN/GTIN (dígito verificador), marca, categoria, embalagem; busca por nome/marca/EAN | `ProductCreated/Updated/Deactivated` | — |
| 3 | **Preços e Ofertas** (`:5103`) | Preço por produto × unidade, **validade** (padrão 7 dias), ofertas e patrocínio, **histórico**, revisão de preço discrepante (> 50 % da média) | `PricePublished/Updated/Deactivated`, `OfferPublished`, `PriceFlaggedForReview` | produtos e unidades (réplicas locais) |
| 4 | **Listas de Compras** (`:5104`) | Listas, itens e quantidades, localização e raio, **comparação da lista entre supermercados** e ranking | — | `ProductUpdated/Deactivated` (snapshot dos itens) |
| + | Notificações (`:5105`, apoio) | Consome eventos e envia ao Microsoft Teams | `EventProcessingFailed` (via DLQ) | todos (`#`) |

`DELETE` é **exclusão lógica** (`Inactive`) em supermercados, unidades, produtos e preços, para preservar histórico e integridade. Listas e itens são excluídos fisicamente (dados do próprio usuário, sem dependentes).

## 6. Endpoints

CRUD obrigatório (todos implementados e testados):

| Serviço | POST | GET (lista) | GET | PUT | DELETE |
|---|---|---|---|---|---|
| Supermercados | `/api/supermarkets` | `/api/supermarkets` | `/api/supermarkets/{id}` | `/api/supermarkets/{id}` | `/api/supermarkets/{id}` |
| Produtos | `/api/products` | `/api/products` | `/api/products/{id}` | `/api/products/{id}` | `/api/products/{id}` |
| Preços | `/api/prices` | `/api/prices` | `/api/prices/{id}` | `/api/prices/{id}` | `/api/prices/{id}` |
| Listas | `/api/shopping-lists` | `/api/shopping-lists` | `/api/shopping-lists/{id}` | `/api/shopping-lists/{id}` | `/api/shopping-lists/{id}` |

Além disso: unidades (`/api/supermarkets/{id}/units`, `/api/units?latitude&longitude&radiusKm`, `PATCH /api/units/{id}/status`), categorias, `GET /api/products/ean/{ean}`, histórico e revisão de preços, ofertas, itens da lista e **`GET /api/shopping-lists/{id}/comparison`**.

Lista completa, códigos HTTP e formato de erro: **[docs/api](docs/api/README.md)**. Swagger: <http://localhost:5101/swagger> … <http://localhost:5105/swagger>.

## 7. Banco de dados

- **PostgreSQL 16**, uma instância com **um banco e um usuário por serviço** (`supermarkets_db`, `products_db`, `prices_db`, `shoppinglists_db`), criados por [`infrastructure/database/init/01-create-service-databases.sh`](infrastructure/database/init/01-create-service-databases.sh). `REVOKE CONNECT ... FROM PUBLIC` impede que um serviço conecte no banco de outro.
- **Migrations versionadas** do EF Core em `backend/<Serviço>/*/Infrastructure/Migrations`, aplicadas no startup.
- Integridade: FKs (unidade → rede, produto → categoria com `Restrict`, histórico → preço, item → lista com `Cascade`), **índices únicos** (CNPJ, EAN, item por lista, preço ativo por produto × unidade via índice parcial), índices de busca (status, coordenadas, validade).
- Tabelas técnicas por serviço: `outbox_messages` (eventos a publicar) e `processed_messages` (idempotência).
- **Dados de demonstração** persistidos no primeiro start: 3 redes, 6 unidades em São Paulo, 6 categorias, 12 produtos (EANs fictícios válidos), uma matriz de preços com ofertas, um preço vencido e um em revisão, e a lista "Compra do mês".
- Volume `pertopreco-pgdata`: os dados sobrevivem a `restart` e a `down`/`up` (verificado).

| Serviço | Tabelas |
|---|---|
| Supermercados | `supermarkets`, `store_units` |
| Produtos | `categories`, `products` |
| Preços | `prices`, `price_history`, `product_references`, `unit_references` |
| Listas | `shopping_lists`, `shopping_list_items` |

## 8. Comunicação síncrona

REST/JSON com `HttpClient` tipado, **timeout de 2 s por tentativa, 2 retries com backoff e circuit breaker**, e propagação do `X-Correlation-Id`:

- **Listas → Catálogo**: ao adicionar um item, valida se o produto existe e está ativo e guarda um snapshot.
- **Listas → Supermercados → Preços**: a comparação busca as unidades ativas no raio e depois os preços desses produtos nessas unidades (`/api/prices/lookup`), e calcula o ranking.
- Se uma dependência falhar → **503** `ProblemDetails` com o nome do serviço indisponível (testado).

## 9. Comunicação assíncrona

RabbitMQ com exchange topic `pertopreco.events` e routing key `<origem>.<Evento>` (ex.: `products.ProductCreated`).

| Fila | Consumidor | Efeito |
|---|---|---|
| `prices.references` | Preços | Mantém réplicas de produtos e unidades. Só aceita preço para produto ativo em unidade ativa, sem chamar outro serviço. |
| `shoppinglists.products` | Listas | Atualiza nome, marca e embalagem dos itens quando o produto muda |
| `notifications.teams` | Notificações | Envia ao Teams |

Fluxo demonstrável: **cadastrar produto → persistir + outbox → `ProductCreated` publicado → Preços consome e cria a réplica → preço pode ser publicado → Teams notificado**, verificável nos logs (`EVENT PUBLISHED` / `EVENT RECEIVED` / `EVENT PROCESSED` com o mesmo `correlationId`) e em `GET /api/references/products`. Evidência real: [docs/evidence/logs/event-flow.md](docs/evidence/logs/event-flow.md).

Confiabilidade: outbox, publisher confirms, ack manual, **retry** (fila `.retry` com TTL, 3 tentativas), **DLQ**, **idempotência** (`processed_messages`), alerta `EventProcessingFailed`. Equivalência com **SNS/SQS** do Trabalho 1: [docs/architecture §3](docs/architecture/README.md#equivalência-com-aws-snssqs-trabalho-1).

## 10. Webhook do Microsoft Teams

O worker de Notificações consome os eventos e envia um **Adaptive Card** com nome do evento, data/hora, descrição e identificação do supermercado ou produto. A URL vem **somente** de `TEAMS_WEBHOOK_URL` (arquivo `.env`, fora do Git). Falhas transitórias (408/429/5xx/rede) seguem para retry e DLQ; falhas permanentes e envios ignorados são registrados e aparecem no Dashboard.

> **Situação:** implementação testada com um endpoint capturado nos testes de integração. **A entrega em um canal real do Teams não foi realizada nesta entrega (webhook do canal não configurado).** Passo a passo: [docs/deployment/teams-webhook.md](docs/deployment/teams-webhook.md).

## 11. Testes automatizados

| Categoria | Ferramentas | Testes | Última execução |
|---|---|---|---|
| Unitários | xUnit, Moq, FluentAssertions | 95 | ✅ 95/95 |
| Integração | Testcontainers (PostgreSQL + RabbitMQ reais), WebApplicationFactory | 16 | ✅ 16/16 |
| UI | Playwright (Chromium desktop + mobile) contra o Docker Compose | 21 | ✅ 21/21 |
| Smoke de API | `scripts/smoke-test.sh` | 44 verificações | ✅ 44/44 |

Cenários, estratégia, mapeamento CT01–CT17 e como executar: **[docs/testing](docs/testing/README.md)**. Resultados brutos (TRX, JUnit, relatório HTML): [docs/evidence/tests](docs/evidence/tests/). Cobertura de código não foi medida.

```bash
dotnet test tests/unit/PertoPreco.UnitTests
dotnet test tests/integration/PertoPreco.IntegrationTests     # requer Docker
cd tests/ui && npm ci && npx playwright install chromium && npx playwright test   # com a stack no ar
```

## 12. Execução com Docker

```bash
docker compose up --build            # sobe tudo: PostgreSQL, RabbitMQ, 5 serviços e front-end
# ou, em segundo plano, aguardando todos ficarem healthy:
docker compose up -d --build --wait
```

| | |
|---|---|
| Aplicação | <http://localhost:8080> |
| Swagger | <http://localhost:5101/swagger> (Supermercados) · `:5102` Produtos · `:5103` Preços · `:5104` Listas · `:5105` Notificações |
| RabbitMQ | <http://localhost:15672> (`pertopreco` / `pertopreco`) |

```bash
docker compose ps                 # verificar (todos healthy)
./scripts/smoke-test.sh           # verificar ponta a ponta
docker compose stop | start       # desligar / ligar mantendo dados
docker compose restart            # reiniciar
docker compose down               # remover containers (dados mantidos nos volumes)
docker compose down -v            # zerar dados (volta ao seed)
```

Redes `pertopreco-backend` (interna) e `pertopreco-edge`, volumes persistentes, health checks em todos os containers e inicialização ordenada por `depends_on: service_healthy`. Detalhes: **[docs/deployment](docs/deployment/README.md)**.

## 13. Pipeline CI/CD

GitHub Actions ([`.github/workflows`](.github/workflows)), em todo push na `main` e em pull requests:

```
backend (format · build -warnaserror · NuGet vulneráveis · unitários) ─┬─ integration (Testcontainers) ─┐
frontend (npm ci · tsc · vite build · npm audit) ──────────────────────┴─ e2e (compose up · smoke · Playwright) ─┴─ images ×6 (build · Trivy · push GHCR na main) ─ result
CodeQL (C# + TypeScript)
CD (cd.yml): GHCR → ECR → ECS, condicionado a AWS_DEPLOY_ENABLED + credenciais OIDC
```

Última execução na `main`: [12/12 jobs com sucesso](https://github.com/OliveiraNadia/PertoPreco/actions/runs/50943455816), com imagens publicadas no GHCR ([captura](docs/evidence/screenshots/12-github-actions-ci.png)). O pipeline para se qualquer teste falhar e publica TRX, relatório do Playwright e logs dos containers como artefatos. **O CD para a AWS não foi executado** (não há conta AWS para o trabalho). O workflow está pronto e documentado em [docs/deployment](docs/deployment/README.md#cd--o-que-falta-para-produção).

## 14. Variáveis de ambiente

Copie `.env.example` para `.env` (opcional: todos os valores têm padrão local). O `.env` está no `.gitignore`.

| Variável | Descrição | Padrão |
|---|---|---|
| `POSTGRES_PASSWORD` | Superusuário do PostgreSQL | `postgres_local_pass` |
| `SUPERMARKETS_DB_PASSWORD` · `PRODUCTS_DB_PASSWORD` · `PRICES_DB_PASSWORD` · `SHOPPINGLISTS_DB_PASSWORD` | Usuário de cada banco | `*_pass` |
| `RABBITMQ_USER` · `RABBITMQ_PASSWORD` | Broker | `pertopreco` |
| `TEAMS_WEBHOOK_URL` | Webhook do Teams (vazio = desativado) | vazio |
| `FRONTEND_PORT` | Porta do front-end | `8080` |

## 15. Passo a passo para demonstração

1. `docker compose up -d --build --wait` e depois `docker compose ps`: 8 containers *healthy*.
2. Abra <http://localhost:8080>. O **Dashboard** mostra os totais vindos das APIs, as ofertas e os eventos recentes.
3. **Supermercados** → *Novo supermercado* → *Unidade* (lat/long) → *Aprovar*.
4. **Produtos** → *Novo produto* (EAN válido, ex.: `7899100000149`) → pesquise pelo nome ou pelo EAN.
5. **Preços e ofertas** → *Novo preço* para o produto e a unidade criados. Edite e marque como oferta, depois veja o *Histórico*.
6. **Listas de compras** → abra "Compra do mês" ou crie uma lista → adicione produtos e ajuste as quantidades.
7. **Comparador** → ranking, total por loja, distância, economia, preço por produto. Mude o raio (5 → 10 km) e a ordenação.
8. **Swagger** (<http://localhost:5103/swagger>): execute `GET /api/prices/lookup` ou `POST /api/prices`.
9. **Evento**: `docker compose logs -f products prices notifications | grep EVENT` e cadastre um produto. Confira em `GET /api/references/products` e no RabbitMQ Management (<http://localhost:15672>).
10. **Teams** (com `TEAMS_WEBHOOK_URL` configurada): cadastre um supermercado e veja a mensagem no canal.
11. **Testes**: os três comandos da seção 11 mais `./scripts/smoke-test.sh`.
12. **Pipeline**: aba *Actions* do repositório.

Roteiro cronometrado do vídeo: [docs/presentation/roteiro-video.md](docs/presentation/roteiro-video.md).

## 16. Limitações conhecidas

| Limitação | Observação |
|---|---|
| **Autenticação e perfis** (US01, CT01–CT02) não implementados | Todas as telas são abertas. No Trabalho 1 isso fica no Cognito + API Gateway. A arquitetura já isola o gateway (nginx) para recebê-la. |
| **Webhook do Teams: entrega real não realizada** | Implementado e testado; o canal não foi configurado ([como configurar](docs/deployment/teams-webhook.md)). |
| **Vídeo de demonstração não entregue** | O roteiro está em [docs/presentation/roteiro-video.md](docs/presentation/roteiro-video.md); a aplicação pode ser executada com `docker compose up --build`. |
| **CD na AWS não executado** | Sem conta e credenciais AWS. CI, imagens e publicação no GHCR estão implementados. |
| Geolocalização | Distância em **linha reta** (Haversine), não rota. Não há geocodificação de CEP: as coordenadas são informadas ou escolhidas entre pontos de referência, ou vêm do GPS do navegador. |
| Importação de planilha de preços (US10, CT13), alertas push ao consumidor (US12, CT17), app móvel | Fora do MVP. Os preços são cadastrados individualmente e as ofertas são notificadas no Teams. |
| PostgreSQL único com 4 bancos | Isolamento lógico (banco e usuário por serviço). Em produção seria um RDS por serviço, como no Trabalho 1. |
| Log de entregas do Teams em memória | É reiniciado com o container. O resultado de cada envio também fica no log (stdout). |
| Cobertura de código | Não medida. Nenhum percentual é informado. |
| Dados de demonstração | Fictícios (redes, endereços, EANs e preços inventados para a demo). |
