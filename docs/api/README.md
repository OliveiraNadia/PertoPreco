# APIs REST e Swagger

Cada microsserviço publica seu contrato OpenAPI 3 (Swashbuckle). Com a stack no ar (`docker compose up --build`):

| Microsserviço | Swagger UI | Contrato JSON | Via gateway |
|---|---|---|---|
| Supermercados | <http://localhost:5101/swagger> | `/swagger/v1/swagger.json` | `http://localhost:8080/api/supermarkets`, `/api/units` |
| Catálogo de Produtos | <http://localhost:5102/swagger> | `/swagger/v1/swagger.json` | `/api/products`, `/api/categories` |
| Preços e Ofertas | <http://localhost:5103/swagger> | `/swagger/v1/swagger.json` | `/api/prices`, `/api/offers`, `/api/references` |
| Listas de Compras | <http://localhost:5104/swagger> | `/swagger/v1/swagger.json` | `/api/shopping-lists` |
| Notificações (apoio) | <http://localhost:5105/swagger> | `/swagger/v1/swagger.json` | `/api/notifications` |

Capturas: [`docs/evidence/screenshots/08..11-swagger-*.png`](../evidence/screenshots/).

## Padrões comuns

- **DTOs** (`record`) de entrada e saída em `Application/Dtos.cs`; entidades de domínio nunca são expostas.
- **Validação** em duas camadas: *DataAnnotations* nos DTOs (400 automático) e invariantes no domínio (`DomainValidationException` → 400 com `errors` por campo).
- **Erros padronizados** em `application/problem+json` (RFC 7807) por `GlobalExceptionHandler`, sempre com `correlationId`:

| Situação | HTTP |
|---|---|
| Criado | 201 + header `Location` |
| Atualizado / consultado | 200 |
| Excluído (lógico) | 204 |
| Validação (DTO ou domínio), referência inexistente | 400 |
| Recurso inexistente | 404 |
| Duplicidade (CNPJ, EAN, preço ativo do mesmo produto na unidade), categoria em uso | 409 |
| Dependência indisponível (comunicação síncrona) | 503 |
| Erro inesperado (sem detalhes internos) | 500 |

```json
{
  "title": "Dados inválidos",
  "status": 400,
  "detail": "Um ou mais campos não passaram na validação.",
  "instance": "/api/supermarkets",
  "errors": { "Cnpj": ["CNPJ inválido."] },
  "correlationId": "demo-123"
}
```

- **Rastreabilidade**: header `X-Correlation-Id` aceito/gerado em toda requisição, devolvido na resposta, propagado nas chamadas HTTP entre serviços e gravado nos eventos e nos logs JSON.
- **Paginação** em listagens grandes (`page`, `pageSize` → `{ items, page, pageSize, total }`).
- **Versionamento**: o contrato atual é `v1` (documento `swagger/v1`). Mudanças incompatíveis entrariam como `v2` em paralelo; o MVP mantém rotas sem prefixo de versão para simplificar a demonstração.

## Endpoints

### Microsserviço 1 — Supermercados

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/supermarkets` | Cadastra rede (CNPJ validado, único) → `SupermarketCreated` |
| GET | `/api/supermarkets?search=&status=` | Lista redes com suas unidades |
| GET | `/api/supermarkets/{id}` | Consulta rede |
| PUT | `/api/supermarkets/{id}` | Atualiza rede → `SupermarketUpdated` |
| DELETE | `/api/supermarkets/{id}` | Inativa rede **e suas unidades** (lógico) → `SupermarketDeactivated` |
| GET | `/api/supermarkets/{id}/units` | Unidades da rede |
| POST | `/api/supermarkets/{id}/units` | Cadastra unidade (status `PendingApproval`) → `UnitCreated` |
| GET | `/api/units?latitude=&longitude=&radiusKm=&status=&supermarketId=` | **Busca por localização** (raio 1–20 km, padrão 5; distância Haversine) |
| GET | `/api/units/{id}` | Consulta unidade |
| PUT | `/api/units/{id}` | Atualiza unidade → `UnitUpdated` |
| PATCH | `/api/units/{id}/status` | Aprova / inativa unidade (ativação exige coordenadas válidas e rede ativa) → `UnitStatusChanged` |
| DELETE | `/api/units/{id}` | Inativa unidade |

### Microsserviço 2 — Catálogo de Produtos

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/products` | Cadastra produto (EAN-8/12/13/14 com dígito verificador, único) → `ProductCreated` |
| GET | `/api/products?search=&categoryId=&status=&page=&pageSize=` | Busca por nome, marca ou EAN (paginada) |
| GET | `/api/products/{id}` | Consulta produto |
| GET | `/api/products/ean/{ean}` | Identificação por código de barras |
| PUT | `/api/products/{id}` | Atualiza → `ProductUpdated` |
| DELETE | `/api/products/{id}` | Inativa (lógico) → `ProductDeactivated` |
| GET/POST | `/api/categories` | Lista / cadastra categoria |
| PUT/DELETE | `/api/categories/{id}` | Atualiza / exclui categoria (409 se houver produtos) |

### Microsserviço 3 — Preços e Ofertas

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/prices` | Publica preço para produto × unidade (sem validade → 7 dias; >50 % da média regional → `UnderReview`) → `PricePublished` / `OfferPublished` / `PriceFlaggedForReview` |
| GET | `/api/prices?productId=&unitId=&status=&onlyCurrent=&offersOnly=` | Consulta por produto e/ou estabelecimento |
| GET | `/api/prices/{id}` | Consulta preço |
| PUT | `/api/prices/{id}` | Atualiza valor, oferta ou validade (gera histórico) → `PriceUpdated` / `OfferPublished` |
| DELETE | `/api/prices/{id}` | Inativa (lógico, mantém histórico) → `PriceDeactivated` |
| GET | `/api/prices/{id}/history` | Histórico de alterações |
| PATCH | `/api/prices/{id}/review` | Decisão do administrador sobre preço em revisão (US11) |
| GET | `/api/prices/lookup?productIds=&unitIds=` | Consulta em lote usada **sincronamente** pelo serviço de Listas |
| GET | `/api/offers?latitude=&longitude=&radiusKm=` | Ofertas vigentes (patrocinadas primeiro) |
| GET | `/api/references/products`, `/api/references/units` | Réplicas locais alimentadas por eventos (evidência do fluxo assíncrono) |

### Microsserviço 4 — Listas de Compras

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/shopping-lists` | Cria lista (nome, localização opcional, raio 1–20 km) |
| GET | `/api/shopping-lists` | Lista as listas |
| GET | `/api/shopping-lists/{id}` | Consulta lista com itens |
| PUT | `/api/shopping-lists/{id}` | Atualiza nome, localização e raio |
| DELETE | `/api/shopping-lists/{id}` | Exclui lista |
| POST | `/api/shopping-lists/{id}/items` | Adiciona produto (**valida no Catálogo via REST**; repetido soma a quantidade) |
| PUT | `/api/shopping-lists/{id}/items/{itemId}` | Altera quantidade (1–99) |
| DELETE | `/api/shopping-lists/{id}/items/{itemId}` | Remove produto |
| GET | `/api/shopping-lists/{id}/comparison?latitude=&longitude=&radiusKm=&sortBy=Total\|Distance\|CostBenefit` | **Comparação**: Supermercados (unidades no raio) + Preços (lookup) → ranking |

### Notificações (apoio ao webhook)

| Método | Rota | Descrição |
|---|---|---|
| GET | `/api/notifications` | Últimas entregas (Sent / Skipped / Failed) |
| GET | `/api/notifications/status` | Se o webhook está configurado (sem expor a URL) |
| POST | `/api/notifications/test` | Envia mensagem de teste ao Teams |

## Exemplos (curl pelo gateway)

```bash
# Comparação da lista de demonstração "Compra do mês" a partir do MASP, raio 5 km
curl -s "http://localhost:8080/api/shopping-lists/30000000-0000-0000-0000-000000000001/comparison" | jq '.stores[] | {unitName, total, distanceKm, availabilityLabel}'

# Erro padronizado com correlation id
curl -s -X POST http://localhost:8080/api/supermarkets -H 'content-type: application/json' \
  -H 'X-Correlation-Id: demo-123' -d '{"name":"X","cnpj":"11111111111111"}' | jq
```

Script completo com CRUD dos quatro serviços: [`scripts/smoke-test.sh`](../../scripts/smoke-test.sh) — saída real em [`docs/evidence/logs/smoke-test.txt`](../evidence/logs/smoke-test.txt).
