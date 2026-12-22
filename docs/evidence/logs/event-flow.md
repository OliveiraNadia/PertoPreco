# Fluxo assíncrono — evidência capturada em 2026-12-22T00:56:26Z

$ POST /api/products (correlation id demo-evento-001)
{"id":"6f9820ba-5a30-4899-9a3d-f14009d57bb0","name":"Achocolatado em Pó","brand":"Doce Lar","ean":"7899100000132","categoryId":"20000000-0000-0000-0000-000000000003","categoryName":"Bebidas","packageSize":400.000,"packageUnit":"g","packaging":"400 g","description":null,"status":"Active","createdAt":"2026-12-22T00:56:26.39219+00:00","updatedAt":"2026-12-22T00:56:26.392201+00:00"}
HTTP 201

$ docker compose logs (filtrado por correlationId demo-evento-001)
notifications-1  | {"Timestamp":"2026-12-22T00:56:27.119Z ","EventId":0,"LogLevel":"Information","Category":"PertoPreco.BuildingBlocks.Messaging.EventConsumerService","Message":"EVENT RECEIVED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb queue=notifications.teams attempt=1","State":{"Message":"EVENT RECEIVED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb queue=notifications.teams attempt=1","EventType":"ProductCreated","EventId":"90dbd791-bdd2-4d6b-af66-bab07acef8bb","Queue":"notifications.teams","Attempt":1,"{OriginalFormat}":"EVENT RECEIVED {EventType} id={EventId} queue={Queue} attempt={Attempt}"},"Scopes":[{"Message":"System.Collections.Generic.Dictionary\u00602[System.String,System.Object]","CorrelationId":"demo-evento-001"}]}
notifications-1  | {"Timestamp":"2026-12-22T00:56:27.120Z ","EventId":0,"LogLevel":"Information","Category":"PertoPreco.Notifications.Worker.Application.TeamsEventHandler","Message":"TEAMS SKIPPED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb: Webhook do Teams n\u00E3o configurado (TEAMS_WEBHOOK_URL vazio)","State":{"Message":"TEAMS SKIPPED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb: Webhook do Teams n\u00E3o configurado (TEAMS_WEBHOOK_URL vazio)","EventType":"ProductCreated","EventId":"90dbd791-bdd2-4d6b-af66-bab07acef8bb","Reason":"Webhook do Teams n\u00E3o configurado (TEAMS_WEBHOOK_URL vazio)","{OriginalFormat}":"TEAMS SKIPPED {EventType} id={EventId}: {Reason}"},"Scopes":[{"Message":"System.Collections.Generic.Dictionary\u00602[System.String,System.Object]","CorrelationId":"demo-evento-001"}]}
products-1       | {"Timestamp":"2026-12-22T00:56:27.122Z ","EventId":0,"LogLevel":"Information","Category":"PertoPreco.BuildingBlocks.Messaging.RabbitMqEventPublisher","Message":"EVENT PUBLISHED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb routingKey=products.ProductCreated correlationId=demo-evento-001","State":{"Message":"EVENT PUBLISHED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb routingKey=products.ProductCreated correlationId=demo-evento-001","EventType":"ProductCreated","EventId":"90dbd791-bdd2-4d6b-af66-bab07acef8bb","RoutingKey":"products.ProductCreated","CorrelationId":"demo-evento-001","{OriginalFormat}":"EVENT PUBLISHED {EventType} id={EventId} routingKey={RoutingKey} correlationId={CorrelationId}"},"Scopes":[]}
prices-1         | {"Timestamp":"2026-12-22T00:56:27.120Z ","EventId":0,"LogLevel":"Information","Category":"PertoPreco.BuildingBlocks.Messaging.EventConsumerService","Message":"EVENT RECEIVED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb queue=prices.references attempt=1","State":{"Message":"EVENT RECEIVED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb queue=prices.references attempt=1","EventType":"ProductCreated","EventId":"90dbd791-bdd2-4d6b-af66-bab07acef8bb","Queue":"prices.references","Attempt":1,"{OriginalFormat}":"EVENT RECEIVED {EventType} id={EventId} queue={Queue} attempt={Attempt}"},"Scopes":[{"Message":"System.Collections.Generic.Dictionary\u00602[System.String,System.Object]","CorrelationId":"demo-evento-001"}]}
prices-1         | {"Timestamp":"2026-12-22T00:56:27.125Z ","EventId":0,"LogLevel":"Information","Category":"PertoPreco.PricesOffers.Api.Application.ReferenceEventsHandler","Message":"EVENT PROCESSED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb by prices.references: product reference \u0027Achocolatado em P\u00F3\u0027 upserted (active=True)","State":{"Message":"EVENT PROCESSED ProductCreated id=90dbd791-bdd2-4d6b-af66-bab07acef8bb by prices.references: product reference \u0027Achocolatado em P\u00F3\u0027 upserted (active=True)","EventType":"ProductCreated","EventId":"90dbd791-bdd2-4d6b-af66-bab07acef8bb","Consumer":"prices.references","Outcome":"product reference \u0027Achocolatado em P\u00F3\u0027 upserted (active=True)","{OriginalFormat}":"EVENT PROCESSED {EventType} id={EventId} by {Consumer}: {Outcome}"},"Scopes":[{"Message":"System.Collections.Generic.Dictionary\u00602[System.String,System.Object]","CorrelationId":"demo-evento-001"}]}

$ GET /api/references/products (réplica no serviço de Preços)
{"productId": "6f9820ba-5a30-4899-9a3d-f14009d57bb0", "name": "Achocolatado em Pó", "brand": "Doce Lar", "ean": "7899100000132", "packaging": "400 g", "active": true, "lastEventAt": "2026-12-22T00:56:26.394624+00:00"}

$ rabbitmqctl list_queues
name	messages	consumers
prices.references.retry	0	0
prices.references.dlq	0	0
shoppinglists.products.retry	0	0
prices.references	0	1
notifications.teams.retry	0	0
notifications.teams.dlq	0	0
shoppinglists.products.dlq	0	0
shoppinglists.products	0	1
notifications.teams	0	1

$ rabbitmqctl list_bindings (exchange pertopreco.events)
pertopreco.events	notifications.teams	#
pertopreco.events	prices.references	products.*
pertopreco.events	shoppinglists.products	products.ProductDeactivated
pertopreco.events	shoppinglists.products	products.ProductUpdated
pertopreco.events	prices.references	supermarkets.SupermarketDeactivated
pertopreco.events	prices.references	supermarkets.SupermarketUpdated
pertopreco.events	prices.references	supermarkets.UnitCreated
pertopreco.events	prices.references	supermarkets.UnitStatusChanged
pertopreco.events	prices.references	supermarkets.UnitUpdated
