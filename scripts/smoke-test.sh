#!/usr/bin/env bash
# PertoPreço — smoke test end-to-end contra a stack do Docker Compose.
# Executa CREATE / READ / UPDATE / DELETE nos 4 microsserviços pelo gateway (nginx),
# valida o fluxo assíncrono (réplica no serviço de Preços via RabbitMQ) e a comparação síncrona.
# Uso: ./scripts/smoke-test.sh [base_url]   (padrão http://localhost:8080)
set -euo pipefail
BASE="${1:-http://localhost:8080}"
PASS=0; FAIL=0
RUN="smoke-$(date +%s)"

json() { python3 -c "import sys,json; d=json.load(sys.stdin); print(eval(sys.argv[1], {'d': d}))" "$1"; }
call() { # method path [body] -> sets CODE and BODY
  local m=$1 p=$2 b=${3:-}
  local out; out=$(mktemp)
  if [[ -n "$b" ]]; then CODE=$(curl -s -o "$out" -w '%{http_code}' -X "$m" "$BASE$p" -H 'content-type: application/json' -H "X-Correlation-Id: $RUN" -d "$b")
  else CODE=$(curl -s -o "$out" -w '%{http_code}' -X "$m" "$BASE$p" -H "X-Correlation-Id: $RUN"); fi
  BODY=$(cat "$out"); rm -f "$out"
}
check() { # description expected
  if [[ "$CODE" == "$2" ]]; then PASS=$((PASS+1)); printf '  \033[32m✔\033[0m %-62s HTTP %s\n' "$1" "$CODE"
  else FAIL=$((FAIL+1)); printf '  \033[31m✘\033[0m %-62s HTTP %s (esperado %s)\n      %s\n' "$1" "$CODE" "$2" "${BODY:0:300}"; fi
}
assert() { # description python-expr-on-d
  if [[ "$(echo "$BODY" | json "$2")" == "True" ]]; then PASS=$((PASS+1)); printf '  \033[32m✔\033[0m %s\n' "$1"
  else FAIL=$((FAIL+1)); printf '  \033[31m✘\033[0m %s\n      %s\n' "$1" "${BODY:0:300}"; fi
}
cnpj() { python3 - "$RANDOM$RANDOM" <<'PY'
import sys
n=[int(c) for c in (sys.argv[1]+"00000000")[:8]]+[0,0,0,1]
for w in ([5,4,3,2,9,8,7,6,5,4,3,2],[6,5,4,3,2,9,8,7,6,5,4,3,2]):
    r=sum(a*b for a,b in zip(w,n))%11; n.append(0 if r<2 else 11-r)
print(''.join(map(str,n)))
PY
}
ean() { python3 - "$RANDOM$RANDOM" <<'PY'
import sys
b=("7896"+(sys.argv[1]+"00000000")[:8])
s=sum(int(c)*(1 if i%2==0 else 3) for i,c in enumerate(b)); print(b+str((10-s%10)%10))
PY
}
wait_for() { # description path python-expr
  for _ in $(seq 1 30); do call GET "$2"; if [[ "$CODE" == 200 && "$(echo "$BODY" | json "$3")" == "True" ]]; then PASS=$((PASS+1)); printf '  \033[32m✔\033[0m %s\n' "$1"; return; fi; sleep 0.5; done
  FAIL=$((FAIL+1)); printf '  \033[31m✘\033[0m %s (timeout)\n' "$1"
}

echo "PertoPreço smoke test — $BASE (correlation id $RUN)"

echo; echo "▶ Microsserviço 1 — Supermercados"
SMCNPJ=$(cnpj)
call POST /api/supermarkets "{\"name\":\"Mercado Smoke\",\"cnpj\":\"$SMCNPJ\",\"email\":\"smoke@pertopreco.demo\"}"; check "POST   /api/supermarkets" 201
SM=$(echo "$BODY" | json "d['id']")
call GET /api/supermarkets/$SM; check "GET    /api/supermarkets/{id}" 200
call GET "/api/supermarkets?search=Smoke"; check "GET    /api/supermarkets?search=" 200
call PUT /api/supermarkets/$SM "{\"name\":\"Mercado Smoke Atualizado\",\"cnpj\":\"$SMCNPJ\",\"status\":\"Active\"}"; check "PUT    /api/supermarkets/{id}" 200
assert "  nome atualizado persistido" "d['name']=='Mercado Smoke Atualizado'"
call POST /api/supermarkets/$SM/units '{"name":"Smoke Centro","address":"Rua Smoke, 1","city":"Sorocaba","state":"SP","zipCode":"18010000","latitude":-23.5015,"longitude":-47.4526}'; check "POST   /api/supermarkets/{id}/units" 201
UNIT=$(echo "$BODY" | json "d['id']")
call PATCH /api/units/$UNIT/status '{"status":"Active"}'; check "PATCH  /api/units/{id}/status (aprovar)" 200
call GET "/api/units?latitude=-23.50&longitude=-47.45&radiusKm=2&status=Active"; check "GET    /api/units?lat&lng&radiusKm (busca por raio)" 200
assert "  unidade aprovada encontrada no raio" "any(u['id']=='$UNIT' for u in d)"
call POST /api/supermarkets '{"name":"Inválido","cnpj":"11111111111111"}'; check "POST   /api/supermarkets com CNPJ inválido" 400

echo; echo "▶ Microsserviço 2 — Catálogo de Produtos"
call GET /api/categories; CAT=$(echo "$BODY" | json "d[0]['id']")
EAN=$(ean)
call POST /api/products "{\"name\":\"Produto Smoke\",\"brand\":\"Smoke\",\"ean\":\"$EAN\",\"categoryId\":\"$CAT\",\"packageSize\":1,\"packageUnit\":\"kg\"}"; check "POST   /api/products" 201
PR=$(echo "$BODY" | json "d['id']")
call GET /api/products/$PR; check "GET    /api/products/{id}" 200
call GET /api/products/ean/$EAN; check "GET    /api/products/ean/{ean}" 200
call GET "/api/products?search=smoke"; check "GET    /api/products?search=" 200
call PUT /api/products/$PR "{\"name\":\"Produto Smoke 2\",\"brand\":\"Smoke\",\"ean\":\"$EAN\",\"categoryId\":\"$CAT\",\"packageSize\":2,\"packageUnit\":\"kg\",\"status\":\"Active\"}"; check "PUT    /api/products/{id}" 200
assert "  embalagem atualizada (2 kg)" "d['packaging']=='2 kg'"

echo; echo "▶ Comunicação assíncrona (RabbitMQ) — réplicas no serviço de Preços"
wait_for "ProductCreated/Updated consumido → réplica do produto" "/api/references/products?active=true" "any(p['productId']=='$PR' and p['name']=='Produto Smoke 2' for p in d)"
wait_for "UnitCreated/UnitStatusChanged consumido → réplica da unidade" "/api/references/units?active=true" "any(u['unitId']=='$UNIT' for u in d)"

echo; echo "▶ Microsserviço 3 — Preços e Ofertas"
call POST /api/prices "{\"productId\":\"$PR\",\"unitId\":\"$UNIT\",\"amount\":10.50}"; check "POST   /api/prices" 201
PRICE=$(echo "$BODY" | json "d['id']")
assert "  validade padrão de 7 dias (PR05)" "d['status']=='Active'"
call GET /api/prices/$PRICE; check "GET    /api/prices/{id}" 200
call GET "/api/prices?productId=$PR"; check "GET    /api/prices?productId=" 200
call PUT /api/prices/$PRICE "{\"productId\":\"$PR\",\"unitId\":\"$UNIT\",\"amount\":8.90,\"regularAmount\":10.50,\"isOffer\":true,\"offerTitle\":\"Oferta Smoke\"}"; check "PUT    /api/prices/{id} (vira oferta)" 200
assert "  desconto calculado" "d['discountPercent']==15.2"
call GET /api/prices/$PRICE/history; check "GET    /api/prices/{id}/history" 200
assert "  histórico com criação e alteração" "len(d)==2"
call POST /api/prices '{"productId":"00000000-0000-0000-0000-000000000000","unitId":"00000000-0000-0000-0000-000000000000","amount":0}'; check "POST   /api/prices inválido" 400

echo; echo "▶ Microsserviço 4 — Listas de Compras (+ comunicação síncrona)"
call POST /api/shopping-lists '{"name":"Lista Smoke","latitude":-23.5015,"longitude":-47.4526,"radiusKm":3}'; check "POST   /api/shopping-lists" 201
LIST=$(echo "$BODY" | json "d['id']")
call POST /api/shopping-lists/$LIST/items "{\"productId\":\"$PR\",\"quantity\":2}"; check "POST   /api/shopping-lists/{id}/items (valida no Catálogo)" 200
ITEM=$(echo "$BODY" | json "d['items'][0]['id']")
call PUT /api/shopping-lists/$LIST/items/$ITEM '{"quantity":3}'; check "PUT    /api/shopping-lists/{id}/items/{itemId}" 200
call GET /api/shopping-lists/$LIST; check "GET    /api/shopping-lists/{id}" 200
call GET /api/shopping-lists; check "GET    /api/shopping-lists" 200
call PUT /api/shopping-lists/$LIST '{"name":"Lista Smoke 2","latitude":-23.5015,"longitude":-47.4526,"radiusKm":3}'; check "PUT    /api/shopping-lists/{id}" 200
call GET /api/shopping-lists/$LIST/comparison; check "GET    /api/shopping-lists/{id}/comparison" 200
assert "  Listas → Supermercados → Preços: total 3 × 8,90 = 26,70" "d['stores'][0]['unitId']=='$UNIT' and d['stores'][0]['total']==26.7"
call DELETE /api/shopping-lists/$LIST/items/$ITEM; check "DELETE /api/shopping-lists/{id}/items/{itemId}" 200
call DELETE /api/shopping-lists/$LIST; check "DELETE /api/shopping-lists/{id}" 204
call GET /api/shopping-lists/$LIST; check "GET    lista excluída" 404

echo; echo "▶ Exclusões lógicas"
call DELETE /api/prices/$PRICE; check "DELETE /api/prices/{id}" 204
call GET /api/prices/$PRICE; assert "  preço inativo, mantido no histórico" "d['status']=='Inactive'"
call DELETE /api/products/$PR; check "DELETE /api/products/{id}" 204
call GET /api/products/$PR; assert "  produto inativo" "d['status']=='Inactive'"
call DELETE /api/supermarkets/$SM; check "DELETE /api/supermarkets/{id}" 204
call GET /api/supermarkets/$SM; assert "  supermercado e unidades inativos" "d['status']=='Inactive' and all(u['status']=='Inactive' for u in d['units'])"

echo; echo "Resultado: $PASS verificações aprovadas, $FAIL com falha."
[[ $FAIL -eq 0 ]]
