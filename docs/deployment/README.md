# Deploy com Docker e pipeline CI/CD

## Pré-requisitos

- Docker Engine 24+ com Docker Compose v2 (Docker Desktop, Colima ou Linux nativo). Recomendado: 4 CPUs e 6 GB de RAM para o Docker.
- Portas livres no host: `8080` (front-end), `5101–5105` (Swagger das APIs), `127.0.0.1:5433` (PostgreSQL), `127.0.0.1:5672` e `127.0.0.1:15672` (RabbitMQ).

> Colima (macOS, sem Docker Desktop): `brew install colima docker docker-compose && colima start --cpu 4 --memory 6`.

## Subir a aplicação (um comando)

```bash
git clone https://github.com/OliveiraNadia/PertoPreco.git
cd PertoPreco
cp .env.example .env        # opcional: todos os valores têm padrão local
docker compose up --build
```

Na primeira execução as imagens são compiladas (≈ 3–5 min). Com `-d --wait` o comando só retorna quando todos os containers estão *healthy*:

```bash
docker compose up -d --build --wait
```

| O quê | Endereço |
|---|---|
| Aplicação web | <http://localhost:8080> |
| Swagger — Supermercados / Produtos / Preços / Listas / Notificações | <http://localhost:5101/swagger> … <http://localhost:5105/swagger> |
| RabbitMQ Management | <http://localhost:15672> (usuário/senha de `RABBITMQ_USER` / `RABBITMQ_PASSWORD`, padrão `pertopreco`/`pertopreco`) |
| PostgreSQL | `localhost:5433` (usuário `postgres`, senha `POSTGRES_PASSWORD`) |

Na inicialização cada serviço aplica suas **migrations EF Core** (com retry enquanto o banco sobe) e grava os **dados de demonstração** se o banco estiver vazio (`SeedDemoData=true`).

## Verificar

```bash
docker compose ps                                    # todos "Up (healthy)"
curl -s localhost:5101/health | jq                   # {"status":"Healthy","checks":[self, database, rabbitmq]}
for p in 5101 5102 5103 5104 5105; do curl -s -o /dev/null -w "$p %{http_code}\n" localhost:$p/health; done
curl -s localhost:8080/healthz                       # ok (nginx)
./scripts/smoke-test.sh                              # CRUD dos 4 serviços + eventos + comparação (44 verificações)
docker compose logs -f prices | grep EVENT           # eventos consumidos
docker compose exec rabbitmq rabbitmqctl list_queues name messages consumers
docker compose exec postgres psql -U postgres -d prices_db -c 'select count(*) from prices;'
```

## Desligar, reiniciar e limpar

| Ação | Comando | Dados |
|---|---|---|
| Parar sem remover | `docker compose stop` | mantidos |
| Iniciar de novo | `docker compose start` | mantidos |
| Reiniciar tudo / um serviço | `docker compose restart` / `docker compose restart prices` | mantidos |
| Derrubar containers e redes | `docker compose down` | **mantidos** (volumes nomeados) |
| Recompilar após mudar o código | `docker compose up -d --build` | mantidos |
| Zerar tudo (volta ao seed) | `docker compose down -v` | **apagados** |

Persistência verificada em 21/12/2026: um supermercado criado via API continuou disponível após `docker compose restart` e após `docker compose down` + `up` (volumes `pertopreco-pgdata` e `pertopreco-rabbitmq-data`).

## Configuração (variáveis de ambiente)

Nenhuma senha ou URL fica no código. O `docker-compose.yml` lê o `.env` (não versionado) e usa padrões locais seguros quando a variável não existe.

| Variável | Uso | Padrão local |
|---|---|---|
| `POSTGRES_PASSWORD` | Superusuário do PostgreSQL (apenas init) | `postgres_local_pass` |
| `SUPERMARKETS_DB_PASSWORD`, `PRODUCTS_DB_PASSWORD`, `PRICES_DB_PASSWORD`, `SHOPPINGLISTS_DB_PASSWORD` | Usuário exclusivo de cada banco (Database per Service) | `*_pass` |
| `RABBITMQ_USER`, `RABBITMQ_PASSWORD` | Credenciais do broker | `pertopreco` |
| `TEAMS_WEBHOOK_URL` | Webhook do Microsoft Teams (vazio = notificações registradas como *Skipped*) | vazio |
| `FRONTEND_PORT` | Porta do front-end no host | `8080` |

Dentro dos containers as configurações chegam como variáveis do ASP.NET Core (`ConnectionStrings__Default`, `RabbitMq__Host`, `Services__Products`, `Teams__WebhookUrl`, `SeedDemoData`…).

## Imagens

| Serviço | Dockerfile | Base de runtime |
|---|---|---|
| supermarkets / products / prices / shopping-lists / notifications | `backend/<Serviço>/<Projeto>/Dockerfile` (contexto `./backend`) | `mcr.microsoft.com/dotnet/aspnet:8.0-alpine`, usuário não-root, `HEALTHCHECK` |
| frontend | `frontend/Dockerfile` | build `node:22-alpine` → `nginx:1.29-alpine` |

Scan local com Trivy (21/12/2026, `--ignore-unfixed --severity HIGH,CRITICAL`): **0 vulnerabilidades** nas 6 imagens após `apk upgrade` no estágio de runtime.

## Pipeline CI/CD

Workflows em [`.github/workflows/`](../../.github/workflows):

| Workflow | Gatilho | Etapas |
|---|---|---|
| `ci.yml` | push na `main`, pull request para `main`, manual | **backend**: checkout → setup .NET 8 → restore → `dotnet format --verify-no-changes` → build Release `-warnaserror` → checagem de pacotes NuGet vulneráveis → testes unitários (TRX como artefato)<br>**integration**: testes de integração com Testcontainers (Docker do runner)<br>**frontend**: `npm ci` → `tsc` + `vite build` → `npm audit --audit-level=high`<br>**e2e**: `docker compose up --build --wait` → smoke test → Playwright (relatório HTML e logs dos containers como artefatos)<br>**images** (matriz de 6): buildx com cache → **Trivy** (falha em HIGH/CRITICAL corrigível) → push para **GHCR** somente em push na `main`<br>**result**: falha se qualquer job falhar ou for pulado |
| `codeql.yml` | push, PR e semanal | Análise estática de segurança C# e TypeScript (CodeQL) |
| `cd.yml` | após CI verde na `main`, ou manual | **CD condicionado**: só roda com `vars.AWS_DEPLOY_ENABLED == 'true'` e segredo `AWS_DEPLOY_ROLE_ARN` (OIDC). Copia a imagem validada do GHCR para o ECR e força novo deploy no ECS (topologia do Trabalho 1). |
| `dependabot.yml` | semanal | Atualização de NuGet, npm, Actions e imagens base |

Ordem: `backend` e `frontend` em paralelo → `integration` e `e2e` → `images` → `result`. Qualquer teste falhando interrompe o pipeline (os jobs seguintes dependem dos anteriores).

### CD — o que falta para produção

Não há conta AWS configurada para este trabalho, portanto **o CD não foi executado**. Para habilitar:

1. Criar repositórios ECR `pertopreco-<serviço>`, cluster ECS `pertopreco` e um serviço por microsserviço (Fargate), RDS PostgreSQL e Amazon MQ (RabbitMQ) ou SNS/SQS.
2. Criar uma role IAM com *trust* OIDC para `token.actions.githubusercontent.com` restrita a este repositório.
3. No GitHub: segredo `AWS_DEPLOY_ROLE_ARN`, variáveis `AWS_REGION` e `AWS_DEPLOY_ENABLED=true`, e o *environment* `production` (com aprovação manual, se desejado).
