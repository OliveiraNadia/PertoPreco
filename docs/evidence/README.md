# Evidências — matriz de rastreabilidade e checklist

Todas as evidências abaixo foram geradas por execuções reais em 21–22/12/2026, na máquina de desenvolvimento (macOS + Colima) e no GitHub Actions.
Nada foi simulado. Onde falta a evidência, o item aparece como **PENDENTE**.

## Matriz de rastreabilidade (critérios do professor × implementação)

| # | Critério (pontos) | Implementação | Evidência (arquivo ou link) | Resultado esperado | Resultado obtido |
|---|---|---|---|---|---|
| 1 | 4 microsserviços CRUD (2,0) | `backend/Supermarkets`, `Products`, `PricesOffers`, `ShoppingLists` | [`logs/smoke-test.txt`](logs/smoke-test.txt); integração `*ApiTests` em [`tests/integration-tests.trx`](tests/integration-tests.trx); Swagger [`screenshots/08..11`](screenshots/) | POST/GET/PUT/DELETE funcionando nos 4 serviços | ✅ 44/44 verificações do smoke test; CRUD coberto pelos testes de integração |
| 2 | Testes unitários + integração + UI (1,0) | `tests/unit`, `tests/integration` (Testcontainers), `tests/ui` (Playwright) | [`tests/unit-tests.trx`](tests/unit-tests.trx), [`tests/integration-tests.trx`](tests/integration-tests.trx), [`tests/playwright-junit.xml`](tests/playwright-junit.xml), [`tests/playwright-report/`](tests/playwright-report/), [`tests/dotnet-test-output.txt`](tests/dotnet-test-output.txt) | As 3 suítes executam e passam | ✅ 95/95 · 16/16 · 21/21 |
| 3 | Banco de dados (1,0) | PostgreSQL 16, 1 banco e 1 usuário por serviço, migrations EF Core, seed | `infrastructure/database/init`, `backend/*/*/Infrastructure/Migrations`; teste `Crud_persists_in_postgres...`; persistência após restart (docs/deployment) | Dados persistidos, consultados e mantidos após reinício | ✅ registro mantido após `restart` e após `down`/`up` |
| 4 | Deploy via Docker (1,0) | Dockerfiles (5 serviços + front-end), `docker-compose.yml` | Saída de `docker compose ps` (slide 9 da apresentação); job **e2e** do CI | `docker compose up --build` sobe tudo *healthy* | ✅ 8 containers *healthy* (local e no runner do GitHub) |
| 5 | Comunicação síncrona + Swagger (1,0) | REST entre Listas → Catálogo, Supermercados, Preços; Swagger em :5101–:5105 | [`screenshots/08..11-swagger-*.png`](screenshots/); testes `Comparison_orchestrates...` e `Comparison_returns_503...` | Chamadas HTTP funcionais e contratos documentados | ✅ comparação orquestrada entre 3 serviços; 503 tratado |
| 6 | Comunicação assíncrona (1,0) | RabbitMQ, outbox, consumidores idempotentes, retry, DLQ | [`logs/event-flow.md`](logs/event-flow.md); testes `Duplicate_event...`, `Failing_event_is_retried_then_dead_lettered...`, `Product_update_event_refreshes...` | Evento publicado, consumido e processado, visível em log ou consulta | ✅ `ProductCreated` publicado → consumido por Preços → réplica consultável; retry → DLQ comprovado |
| 7 | Front-end (2,0) | React + TypeScript (`frontend/`), 6 telas | [`screenshots/01..07`](screenshots/); suíte Playwright | Telas funcionais integradas às APIs | ✅ 6 telas com dados reais; 21 testes de UI aprovados |
| 8 | Webhook Teams (0,5) | Worker `Notifications` → Adaptive Card | Testes `TeamsEventHandlerTests`, `Price_crud..._teams_notification`, `Failing_event...alert_reaches_teams`; [guia](../deployment/teams-webhook.md) | Mensagem recebida em um canal do Teams | ⚠️ **PARCIAL**: o envio foi verificado contra um endpoint capturado; a entrega em canal real não foi realizada nesta entrega |
| 9 | CI/CD (0,5) | `.github/workflows/ci.yml`, `codeql.yml`, `cd.yml` | [Execução #24 na main](https://github.com/OliveiraNadia/PertoPreco/actions/runs/50943455816) · [`screenshots/12-github-actions-ci.png`](screenshots/12-github-actions-ci.png) · CodeQL na main: sucesso | Pipeline executa build, testes, qualidade e imagens com sucesso | ✅ 12/12 jobs com sucesso em 8 min 53 s (commit `ca7ebd6`): 95 unitários, 16 de integração, smoke 44/44, 21 de UI, 6 imagens com Trivy publicadas no GHCR. CD na AWS não executado (sem conta) |

## Checklist de validação final

- [x] Quatro microsserviços independentes (código, banco, Dockerfile e Swagger próprios)
- [x] CRUD completo nos quatro serviços
- [x] Testes unitários executados (95/95)
- [x] Testes de integração executados (16/16, Testcontainers)
- [x] Testes de UI executados (21/21, Playwright)
- [x] Banco de dados persistindo informações (verificado após restart e down/up)
- [x] Docker Compose executando a aplicação (`docker compose up --build`)
- [x] Comunicação REST funcional
- [x] Swagger disponível nos 5 serviços
- [x] Eventos publicados e consumidos (logs + réplicas + testes)
- [x] Front-end integrado às APIs
- [ ] **Webhook do Teams funcionando em canal real** (não realizado nesta entrega)
- [x] Pipeline GitHub Actions executado
- [x] README atualizado (16 seções)
- [x] Diagramas atualizados (arquitetura, comunicação, eventos, Docker, CI/CD)
- [x] Apresentação PowerPoint preenchida (`docs/presentation/PertoPreco_Trabalho2.pptx`)
- [x] Link do GitHub validado (repositório público: <https://github.com/OliveiraNadia/PertoPreco>)
- [ ] **Vídeo de demonstração gravado** (não entregue nesta versão; [roteiro](../presentation/roteiro-video.md))

## Arquivos

| Pasta | Conteúdo |
|---|---|
| `screenshots/` | Telas reais da aplicação (desktop e mobile) e do Swagger |
| `tests/` | Resultados brutos dos testes (TRX, JUnit, saída do console, relatório HTML do Playwright) |
| `logs/` | Saída do smoke test e do fluxo de eventos (requisições, logs dos containers, filas e bindings do RabbitMQ) |
