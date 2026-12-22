# Roteiro do vídeo de demonstração (≈ 10 min)

**Preparação, antes de gravar:**

- `docker compose down -v && docker compose up -d --build --wait` para começar com os dados de demonstração limpos.
- Deixe abertos:
  - o navegador em <http://localhost:8080>;
  - uma aba com <http://localhost:5103/swagger>;
  - uma aba com <http://localhost:15672>;
  - o canal do Teams, se o webhook estiver configurado;
  - o GitHub em *Actions*;
  - dois terminais, na raiz do projeto.
- Feche notificações do sistema e aumente a fonte do terminal.

| # | Tempo | Cena | O que mostrar / dizer |
|---|---|---|---|
| 1 | 0:00–0:40 | **Abertura** | Slide de capa. "PertoPreço, da Startup One (Nádia e Letícia): comparação de preços de supermercados por proximidade. O consumidor monta a lista e vê qual supermercado perto dele tem o menor total." |
| 2 | 0:40–1:30 | **Docker** | Terminal: `docker compose up -d --build --wait` (já com cache) e `docker compose ps`, com 8 containers *healthy*. Mencionar: 4 microsserviços, notificações, front-end, PostgreSQL com 1 banco por serviço, RabbitMQ. |
| 3 | 1:30–2:10 | **Front-end / Dashboard** | Indicadores vindos das APIs, ofertas e eventos recentes. Mostrar rapidamente o layout responsivo (DevTools mobile). |
| 4 | 2:10–3:00 | **Cadastro de supermercado** | Supermercados → *Novo supermercado* (CNPJ válido, ex.: `45.678.901/0001-75`) → *Unidade* com lat `-23.5600`, long `-46.6580` → *Aprovar*. Mostrar a validação de CNPJ inválido. |
| 5 | 3:00–3:40 | **Cadastro de produto** | Produtos → *Novo produto* "Achocolatado em Pó", EAN `7899100000132`, 400 g → pesquisar pelo nome e pelo EAN. |
| 6 | 3:40–4:30 | **Cadastro de preço** | Preços e ofertas → *Novo preço*: o produto e a unidade novos aparecem porque chegaram **por evento**. R$ 9,90 → editar como oferta → *Histórico*. Mostrar um preço "Em revisão" (regra dos 50 %). |
| 7 | 4:30–5:10 | **Lista de compras** | Listas → "Compra do mês" → adicionar o achocolatado, alterar quantidade (+/−), remover um item. |
| 8 | 5:10–6:10 | **Comparação e ranking** | Comparador: ranking, 1º lugar com economia, total por loja, distância, "4 de 5 itens", matriz de preço por produto. Trocar raio 5 → 10 km (Família Santana assume o 1º lugar) e ordenar por distância. |
| 9 | 6:10–6:50 | **Swagger** | :5103/swagger → `GET /api/prices/lookup` ou `POST /api/prices` com *Try it out*. Mostrar um 400 com ProblemDetails e `correlationId`. |
| 10 | 6:50–7:40 | **Evento assíncrono** | Terminal 2: `docker compose logs -f products prices notifications \| grep -E "EVENT\|TEAMS"`. Cadastrar um produto pela tela: aparecem `EVENT PUBLISHED` (products), `EVENT RECEIVED/PROCESSED` (prices) e `TEAMS` (notifications) com o mesmo correlationId. Mostrar as filas no RabbitMQ Management. |
| 11 | 7:40–8:10 | **Webhook Teams** | Cadastrar um supermercado → mensagem (Adaptive Card) no canal do Teams. *Se o webhook ainda não estiver configurado, mostrar o status "não configurado" no Dashboard e dizer que a entrega real está pendente (não simular).* |
| 12 | 8:10–9:10 | **Testes** | `dotnet test tests/unit/PertoPreco.UnitTests` (95), `dotnet test tests/integration/PertoPreco.IntegrationTests` (16, Testcontainers subindo PostgreSQL e RabbitMQ), `cd tests/ui && npx playwright test` (21) e `npx playwright show-report`. Opcional: `./scripts/smoke-test.sh` (44). |
| 13 | 9:10–9:50 | **CI/CD** | GitHub → Actions → última execução do CI na `main`: jobs backend, integração, front-end, e2e, imagens (Trivy, GHCR) e resultado. Mostrar *Packages* (imagens no GHCR) e o `cd.yml` condicionado à AWS. |
| 14 | 9:50–10:20 | **Encerramento** | Slide de links: GitHub e vídeo. "Os 9 critérios estão implementados e evidenciados no README e em docs/evidence. Pendências declaradas: entrega real no Teams (se ainda não houver URL) e CD na AWS sem conta." |

Dicas: grave em 1080p; corte as esperas de build; use os valores dos dados de demonstração (Economia Consolação R$ 119,50, economia R$ 2,02) para conferir a tela ao vivo.
