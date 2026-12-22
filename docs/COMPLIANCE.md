# Relatório final de conformidade — Gate de 10 pontos

Auditoria feita em 22/12/2026 sobre o repositório <https://github.com/OliveiraNadia/PertoPreco>.
Um item só é **CONCLUÍDO** se tiver implementação funcional e evidência real. Detalhes de cada evidência: [docs/evidence/README.md](evidence/README.md).

| # | Critério | Pontos | Status | Evidência principal | O que falta |
|---|---|---|---|---|---|
| 1 | 4 microsserviços com CRUD | 2,0 | **CONCLUÍDO** | smoke test 44/44; testes de integração de CRUD nos 4 serviços | — |
| 2 | Testes unitários + integração + UI | 1,0 | **CONCLUÍDO** | 95 + 16 + 21 aprovados (TRX/JUnit/HTML em `docs/evidence/tests`) | — |
| 3 | Banco de dados | 1,0 | **CONCLUÍDO** | PostgreSQL por serviço, migrations, persistência após restart e down/up | — |
| 4 | Deploy via Docker | 1,0 | **CONCLUÍDO** | `docker compose up --build`: 8 containers *healthy* (local e no CI) | — |
| 5 | Comunicação síncrona API + Swagger | 1,0 | **CONCLUÍDO** | comparação entre 3 serviços; Swagger em :5101–:5105; 503 tratado | — |
| 6 | Comunicação assíncrona por eventos | 1,0 | **CONCLUÍDO** | `logs/event-flow.md`; testes de idempotência e de retry → DLQ | — |
| 7 | Front-end funcional | 2,0 | **CONCLUÍDO** | 6 telas integradas; 21 testes Playwright | — |
| 8 | Webhook Microsoft Teams | 0,5 | **PARCIAL** | envio verificado contra um endpoint capturado (integração); falhas e retry testados | Entrega em canal real não realizada nesta entrega (URL não configurada). Para concluir: [guia](deployment/teams-webhook.md) |
| 9 | Pipeline CI/CD | 0,5 | **CONCLUÍDO** | [execução #24 na main](https://github.com/OliveiraNadia/PertoPreco/actions/runs/50943455816): 12/12 jobs verdes (build, testes, Trivy, imagens no GHCR); CodeQL verde | — (CD na AWS documentado como condicionado a credenciais, não executado) |

**Pontuação com evidência comprovada: 9,5 de 10.** Os 0,5 ponto restantes (webhook) dependem só da URL do canal do Teams. O código está pronto e testado.

## Demais entregáveis

| Entregável | Status |
|---|---|
| README (16 seções) | CONCLUÍDO |
| Diagramas (arquitetura, comunicação, eventos, Docker, CI/CD) | CONCLUÍDO (`docs/architecture`, Mermaid validado na renderização) |
| Documentação de testes, API e deploy | CONCLUÍDO |
| Matriz de rastreabilidade e checklist | CONCLUÍDO (`docs/evidence/README.md`) |
| Apresentação PowerPoint no modelo da FIAP | CONCLUÍDO (`docs/presentation/PertoPreco_Trabalho2.pptx`); sem link de vídeo (não entregue) |
| Roteiro do vídeo | CONCLUÍDO (`docs/presentation/roteiro-video.md`) |
| Vídeo de demonstração (Loom) | **NÃO CONCLUÍDO**: não entregue nesta versão (roteiro disponível) |
| Link do GitHub | CONCLUÍDO (repositório público) |

## Como fechar as pendências (após a entrega, se desejado)

1. **Teams**:
   - No canal: ⋯ → Workflows → "Enviar alertas de webhook a um canal" e copie a URL.
   - Coloque a URL em `.env` como `TEAMS_WEBHOOK_URL=...` e rode `docker compose up -d notifications`.
   - Rode `curl -X POST localhost:5105/api/notifications/test` e depois cadastre um supermercado.
   - Capture a mensagem do canal em `docs/evidence/screenshots/13-teams-mensagem.png` e atualize os quadros (critério 8 → CONCLUÍDO).
2. **Vídeo**:
   - Grave seguindo o roteiro (≈ 10 min).
   - Coloque o link do Loom no slide 16 da apresentação e no README.
3. **CD AWS** (opcional, fora da pontuação): siga [docs/deployment](deployment/README.md#cd--o-que-falta-para-produção).

## Limitações assumidas (escopo do MVP)

- Sem autenticação e perfis (US01, CT01–CT02).
- Sem importação de planilha (US10, CT13).
- Sem alertas push ao consumidor (US12, CT17 parcial via Teams).
- Distância em linha reta.
- Um PostgreSQL com 4 bancos isolados, em vez de um RDS por serviço.
- Cobertura de código não medida.
