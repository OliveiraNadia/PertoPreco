# Testes automatizados

> Todos os números abaixo vêm de execuções reais. Os arquivos de resultado estão em [`docs/evidence/tests/`](../evidence/tests/).
> **Cobertura de código não foi medida** — por isso nenhum percentual de cobertura é informado.

## Resumo da última execução local (21/12/2026)

| Categoria | Ferramentas | Projeto | Testes | Resultado | Evidência |
|---|---|---|---|---|---|
| Unitários | xUnit 2, Moq 4, FluentAssertions | `tests/unit/PertoPreco.UnitTests` | **95** (69 métodos, incluindo `[Theory]`) | **95 aprovados, 0 falhas** | `unit-tests.trx`, `dotnet-test-output.txt` |
| Integração | xUnit, `WebApplicationFactory`, **Testcontainers** (PostgreSQL 16 + RabbitMQ 3.13 reais) | `tests/integration/PertoPreco.IntegrationTests` | **16** | **16 aprovados, 0 falhas** | `integration-tests.trx`, `dotnet-test-output.txt` |
| UI (E2E) | **Playwright** 1.66 (Chromium desktop + Pixel 7) contra a stack do Docker Compose | `tests/ui` | **21** | **21 aprovados, 0 falhas** | `playwright-output.txt`, `playwright-junit.xml`, `playwright-report/` |
| Smoke (API E2E) | bash + curl contra o gateway | `scripts/smoke-test.sh` | **44 verificações** | **44 aprovadas, 0 falhas** | `docs/evidence/logs/smoke-test.txt` |

No GitHub Actions as quatro suítes rodam a cada push/PR (ver [CI/CD](../deployment/README.md#pipeline-cicd)); o pipeline para se qualquer uma falhar.

## Estratégia

```mermaid
flowchart TB
    ui["UI — Playwright (21)<br/>fluxos reais no navegador contra docker compose"]
    smoke["Smoke API (44 verificações)<br/>CRUD dos 4 serviços pelo gateway"]
    it["Integração (16)<br/>APIs reais + PostgreSQL + RabbitMQ em Testcontainers"]
    unit["Unitários (95)<br/>domínio, regras, cálculo, validações, erros"]
    ui --- smoke --- it --- unit
```

- **Unitários** isolam regras de negócio (domínio puro, sem I/O). Moq substitui somente fronteiras externas (`HttpMessageHandler`, `ITeamsNotifier`).
- **Integração** sobe os 5 serviços em memória (`WebApplicationFactory`) apontando para **um PostgreSQL e um RabbitMQ reais e descartáveis** (Testcontainers). Cada serviço usa seu próprio banco, as migrations EF Core são aplicadas no startup e o broker real faz o roteamento. A única dependência simulada é o endpoint HTTP do Teams (um `HttpMessageHandler` que captura o corpo) e, num teste de falha, o serviço de Preços.
- **UI** roda o navegador contra a aplicação completa no Docker (front-end → nginx → APIs → banco/broker). Dados de cada teste são criados pela própria interface ou pela API com nomes únicos, então a suíte é repetível. Dois testes usam `page.route` apenas para **simular falha** de servidor (tratamento de erro).
- Os dados de demonstração (seed) são usados como referência fixa pelos testes do comparador (os totais esperados foram calculados a partir da matriz de preços do seed).

## Cenários cobertos

### Unitários (95)

| Área | Classe | Casos | Exemplos |
|---|---|---|---|
| Validações | `CnpjTests`, `GtinTests`, `GeoMathTests` | 24 | CNPJ com dígitos verificadores e máscara; EAN-8/12/13/14; coordenadas (0,0 rejeitado); Haversine MASP → loja ≈ 200 m, SP → RJ ≈ 360 km |
| Regras de domínio | `SupermarketDomainTests`, `ProductDomainTests`, `ShoppingListDomainTests` | 21 | unidade nasce *PendingApproval*; ativação exige coordenadas; inativar rede inativa unidades; EAN inválido; quantidade 1–99; máx. 50 itens; raio 1–20 km (padrão 5) |
| Preços e ofertas | `PricingTests` | 18 | preço > 0; **validade padrão 7 dias (PR05)**; preço vencido = desatualizado; preço futuro agendado; oferta exige preço normal maior; patrocínio só em oferta; **CT15** discrepância > 50 % → revisão; aprovação mantém histórico |
| Cálculo da lista e ranking | `ComparisonCalculatorTests` | 10 | quantidade × preço; **CT08** menor total vence e economia vs. loja mais cara; **CT09** empate desempata pela distância; **CT10** preço vencido e "x de y itens"; lojas completas antes das incompletas; ordenação por distância e custo-benefício; top 3 em destaque |
| Tratamento de erros | `GlobalExceptionMappingTests`, `ServiceClientTests` | 10 | 400/404/409/503/500 (sem vazar detalhes); falha de rede e 5xx viram `DependencyUnavailable`; 404 do Catálogo → `null` |
| Notificações | `TeamsEventHandlerTests`, `TeamsMessageBuilderTests` | 12 | evento configurado é enviado com nome, data/hora e referência; sem URL → *Skipped*; falha transitória relança (retry do broker); falha permanente só registra; entrega duplicada processada uma vez; URL precisa ser https |

### Integração (16) — PostgreSQL + RabbitMQ reais

| Classe | Teste | O que comprova |
|---|---|---|
| `SupermarketsApiTests` | `Crud_persists_in_postgres_and_delete_is_logical` | CRUD via HTTP, leitura direta no banco e exclusão lógica |
| | `Events_are_written_to_the_outbox_and_published` | Outbox grava o evento e o dispatcher marca `PublishedAt` |
| | `Unit_approval_and_radius_search` | Unidade pendente não aparece; aprovada aparece no raio; fora do raio não |
| | `Invalid_requests_return_problem_details` | 400 com `errors` e `correlationId`, 409 CNPJ duplicado, 404, raio > 20 km |
| | `Correlation_id_is_echoed` | Rastreabilidade (`X-Correlation-Id`) |
| `ProductsApiTests` | `Product_crud_and_search_by_name_brand_and_ean` | CRUD, busca por nome/marca/EAN, embalagem, inativação |
| | `Validation_uniqueness_and_referential_integrity` | 409 EAN duplicado, EAN inválido, categoria inexistente, categoria em uso (FK), migrations aplicadas |
| `PricesAndEventsTests` | `Price_crud_with_default_validity_history_offer_and_teams_notification` | **Evento ProductCreated/UnitCreated consumido** → preço aceito; validade 7 dias; oferta; histórico; **mensagem chega ao webhook do Teams** |
| | `Discrepant_price_goes_to_review_and_admin_can_approve` | US11/CT15 ponta a ponta |
| | `Prices_reject_unknown_references_and_hide_deactivated_supermarkets` | Referência inexistente → 400; `SupermarketDeactivated` consumido tira os preços da comparação |
| | `Duplicate_event_is_processed_only_once` | **Idempotência**: mesmo evento publicado 2× → 1 registro em `processed_messages` |
| | `Failing_event_is_retried_then_dead_lettered_and_a_critical_alert_reaches_teams` | **Retry (1 + 3) → DLQ** com `x-retry-count` e `x-last-error`; alerta "Erro crítico" no Teams |
| `ShoppingListsTests` | `List_crud_with_items_validated_synchronously_in_the_catalogue` | CRUD da lista e itens; produto inexistente rejeitado pelo Catálogo (REST) |
| | `Comparison_orchestrates_supermarkets_and_prices_and_ranks_stores` | **Integração síncrona entre 3 serviços**: ranking, total 46,90, economia 3,08 (6,2 %), "1 de 2 itens", sugestão de ampliar raio |
| | `Product_update_event_refreshes_the_list_item_snapshot` | `ProductUpdated` consumido pelo serviço de Listas |
| | `Comparison_returns_503_when_prices_service_is_down` | **Tratamento de falha** da comunicação síncrona (503 ProblemDetails) |

### UI — Playwright (21)

| Arquivo | Fluxos |
|---|---|
| `app.spec.ts` | Abertura da aplicação; dashboard com indicadores vindos das APIs; navegação para todas as telas |
| `supermarkets.spec.ts` | Cadastro de supermercado + unidade + aprovação; edição e inativação; validação de CNPJ |
| `products.spec.ts` | Cadastro, pesquisa por nome e EAN (CT05), edição, inativação; **CT06** pesquisa sem resultado; EAN inválido e duplicado (erro da API exibido) |
| `prices.spec.ts` | Publicação de preço associado a produto e unidade; edição como oferta; histórico; validações; preço em revisão e desatualizado |
| `shopping-list.spec.ts` | Montagem da lista: inclusão, quantidades (+/−), remoção, persistência após recarregar, exclusão |
| `compare.spec.ts` | Ranking, total por loja, distância, economia, destaque top 3; preço por produto; ordenações; raio maior / **CT12** raio sem lojas |
| `errors.spec.ts` | Falha 503 com "Tentar novamente"; servidor fora do ar; indicador de carregamento; rota inexistente |
| `responsive.spec.ts` | Layout móvel (Pixel 7): menu, comparador |

### Rastreabilidade com os cenários do Trabalho 1

| CT (Trabalho 1) | Objetivo | Situação no Trabalho 2 | Coberto por |
|---|---|---|---|
| CT01 | Criação de conta | **Não implementado** (autenticação fora do MVP) | — |
| CT02 | Bloqueio por força bruta | **Não implementado** (autenticação fora do MVP) | — |
| CT03 | Busca restrita ao raio | Coberto | integração `Unit_approval_and_radius_search`, `Comparison_orchestrates...`; `GeoMathTests`; UI `compare.spec.ts` |
| CT04 | Raio de 25 km rejeitado com orientação | Coberto | `ShoppingListDomainTests.Radius_outside_1_to_20_km_is_rejected`; integração `Invalid_requests_return_problem_details` |
| CT05 | Busca de produto | Coberto | UI `products.spec.ts` (nome e EAN); integração `Product_crud_and_search...` |
| CT06 | Busca sem resultado | Coberto | UI `products.spec.ts › CT06` |
| CT07 | Montar lista | Coberto | UI `shopping-list.spec.ts`; integração `List_crud...`; `ShoppingListDomainTests` |
| CT08 | Menor total + economia | Coberto | `ComparisonCalculatorTests.CT08_...`; integração `Comparison_orchestrates...`; UI `compare.spec.ts` |
| CT09 | Empate desempatado pela distância | Coberto | `ComparisonCalculatorTests.CT09_...` |
| CT10 | Preço vencido / item faltante ("x de y itens") | Coberto | `ComparisonCalculatorTests.CT10_...`; UI `compare.spec.ts`, `prices.spec.ts` |
| CT11 | Falha de geolocalização sem distância fictícia | **Parcial** — sem coordenadas válidas nenhuma distância é calculada (0,0 rejeitado) e a UI pede localização; não há serviço de geocodificação de CEP | `GeoMathTests.Coordinates_are_validated` |
| CT12 | Sem lojas no raio → sugerir ampliar | Coberto | `ComparisonCalculatorTests.Empty_list_or_no_stores...`; integração e UI `compare.spec.ts` |
| CT13 | Importação de planilha de preços | **Não implementado** (cadastro individual por API/tela) | — |
| CT14 | Publicação de preço | Coberto | UI `prices.spec.ts`; integração `Price_crud...`; `PricingTests` |
| CT15 | Preço discrepante → revisão | Coberto | `PricingTests.CT15_...`; integração `Discrepant_price...`; UI `prices.spec.ts` |
| CT16 | Ativação de unidade pelo administrador | Coberto | `SupermarketDomainTests`; integração `Unit_approval_and_radius_search`; UI `supermarkets.spec.ts` |
| CT17 | Alerta de oferta ao consumidor | **Parcial** — `OfferPublished` é notificado no canal do Teams (administração); alerta push ao consumidor não implementado | integração `Price_crud..._teams_notification`; `TeamsEventHandlerTests` |

## Como executar

```bash
# Pré-requisitos: .NET 8 SDK, Node 22, Docker em execução

# 1) Unitários
dotnet test tests/unit/PertoPreco.UnitTests

# 2) Integração (Testcontainers sobe PostgreSQL e RabbitMQ automaticamente)
dotnet test tests/integration/PertoPreco.IntegrationTests
#   Colima no macOS: export DOCKER_HOST=unix://$HOME/.colima/default/docker.sock TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock

# 3) UI — com a aplicação no ar
docker compose up -d --build --wait
cd tests/ui && npm ci && npx playwright install chromium && npx playwright test
npx playwright show-report          # relatório HTML

# 4) Smoke test das APIs
./scripts/smoke-test.sh
```

## Falhas encontradas durante o desenvolvimento (e corrigidas)

Registradas por transparência — todas foram encontradas pelos testes e corrigidas no código:

| Teste | Problema real encontrado | Correção |
|---|---|---|
| `PricingTests.CT15_...` | Motivo da revisão formatava "50 %" e "R$ 20.00" | Formatação pt-BR no domínio |
| Integração `Invalid_requests_return_problem_details` | `errors` por campo não era serializado (tipo base `ProblemDetails`) | Serialização pelo tipo em tempo de execução no `GlobalExceptionHandler` |
| UI `errors.spec.ts` | Lista sem localização salva mostrava "Av. Paulista" no seletor mas não enviava coordenadas | Fallback para o primeiro ponto de referência no comparador |
| Smoke (manual) | Binding `supermarkets.Unit*` não casava (curinga só por palavra inteira no RabbitMQ) | Bindings explícitos por evento |
