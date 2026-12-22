using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PertoPreco.BuildingBlocks.Http;
using PertoPreco.Products.Api.Application;
using PertoPreco.Products.Api.Infrastructure;
using PertoPreco.Supermarkets.Api.Application;
using PertoPreco.Supermarkets.Api.Domain;
using PertoPreco.Supermarkets.Api.Infrastructure;

namespace PertoPreco.IntegrationTests;

[Collection(PlatformCollection.Name)]
public class SupermarketsApiTests(PlatformFixture platform)
{
    private readonly HttpClient _http = platform.Supermarkets.CreateClient();

    [Fact]
    public async Task Crud_persists_in_postgres_and_delete_is_logical()
    {
        var create = await _http.PostAsJsonAsync("/api/supermarkets", new { name = "Mercado Integração", cnpj = TestData.Cnpj(), email = "it@test.demo" });
        await create.EnsureStatus(HttpStatusCode.Created);
        create.Headers.Location.Should().NotBeNull();
        var created = await create.ReadAs<SupermarketResponse>();

        (await (await _http.GetAsync($"/api/supermarkets/{created.Id}")).ReadAs<SupermarketResponse>()).Name.Should().Be("Mercado Integração");

        var update = await _http.PutAsJsonAsync($"/api/supermarkets/{created.Id}", new { name = "Mercado Integração 2", cnpj = created.Cnpj, status = "Active" });
        (await (await update.EnsureStatus(HttpStatusCode.OK)).ReadAs<SupermarketResponse>()).Name.Should().Be("Mercado Integração 2");

        (await _http.DeleteAsync($"/api/supermarkets/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = platform.Supermarkets.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SupermarketsDbContext>();
        var row = await db.Supermarkets.AsNoTracking().SingleAsync(s => s.Id == created.Id);
        row.Status.Should().Be(SupermarketStatus.Inactive);
        row.Name.Should().Be("Mercado Integração 2");
    }

    [Fact]
    public async Task Events_are_written_to_the_outbox_and_published()
    {
        var created = await (await _http.PostAsJsonAsync("/api/supermarkets", new { name = "Mercado Outbox", cnpj = TestData.Cnpj() })).ReadAs<SupermarketResponse>();
        using var scope = platform.Supermarkets.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SupermarketsDbContext>();
        await PlatformFixture.Eventually(async () =>
            (await db.OutboxMessages.AsNoTracking().Where(m => m.EventType == "SupermarketCreated" && m.PublishedAt != null).ToListAsync())
                .Any(m => m.Payload.Contains(created.Id.ToString())),
            "SupermarketCreated published from the outbox");
    }

    [Fact]
    public async Task Unit_approval_and_radius_search()
    {
        var s = await (await _http.PostAsJsonAsync("/api/supermarkets", new { name = "Mercado Raio", cnpj = TestData.Cnpj() })).ReadAs<SupermarketResponse>();
        var unit = await (await (await _http.PostAsJsonAsync($"/api/supermarkets/{s.Id}/units", new
        {
            name = "Raio Centro",
            address = "Rua Teste, 100",
            city = "Curitiba",
            state = "PR",
            zipCode = "80010000",
            latitude = -25.4284,
            longitude = -49.2733
        })).EnsureStatus(HttpStatusCode.Created)).ReadAs<UnitResponse>();
        unit.Status.Should().Be(UnitStatus.PendingApproval);

        var near = "/api/units?latitude=-25.4300&longitude=-49.2700&radiusKm=2&status=Active";
        (await (await _http.GetAsync(near)).ReadAs<List<UnitResponse>>()).Should().NotContain(u => u.Id == unit.Id, "pending units are not searchable");

        await (await _http.PatchAsJsonAsync($"/api/units/{unit.Id}/status", new { status = "Active" })).EnsureStatus(HttpStatusCode.OK);
        var found = await (await _http.GetAsync(near)).ReadAs<List<UnitResponse>>();
        found.Should().ContainSingle(u => u.Id == unit.Id).Which.DistanceKm.Should().BeLessThan(1);

        var far = await (await _http.GetAsync("/api/units?latitude=-25.5300&longitude=-49.2700&radiusKm=5&status=Active")).ReadAs<List<UnitResponse>>();
        far.Should().NotContain(u => u.Id == unit.Id);
    }

    [Fact]
    public async Task Invalid_requests_return_problem_details()
    {
        var invalid = await _http.PostAsJsonAsync("/api/supermarkets", new { name = "X Mercado", cnpj = "11111111111111" });
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        invalid.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await invalid.ReadAs<ValidationProblemDetails>();
        problem.Errors.Should().ContainKey("Cnpj");
        problem.Extensions.Should().ContainKey("correlationId");

        var cnpj = TestData.Cnpj();
        await _http.PostAsJsonAsync("/api/supermarkets", new { name = "Original", cnpj });
        (await _http.PostAsJsonAsync("/api/supermarkets", new { name = "Duplicado", cnpj })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await _http.GetAsync($"/api/supermarkets/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _http.GetAsync("/api/units?latitude=-23.5&longitude=-46.6&radiusKm=25")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Correlation_id_is_echoed()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/supermarkets");
        request.Headers.Add(CorrelationContext.HeaderName, "it-correlation-123");
        var response = await _http.SendAsync(request);
        response.Headers.GetValues(CorrelationContext.HeaderName).Should().ContainSingle("it-correlation-123");
    }
}

[Collection(PlatformCollection.Name)]
public class ProductsApiTests(PlatformFixture platform)
{
    private readonly HttpClient _http = platform.Products.CreateClient();

    private async Task<Guid> CategoryAsync(string name)
    {
        var list = await (await _http.GetAsync("/api/categories")).ReadAs<List<CategoryResponse>>();
        var existing = list.FirstOrDefault(c => c.Name == name);
        if (existing is not null) return existing.Id;
        return (await (await _http.PostAsJsonAsync("/api/categories", new { name })).ReadAs<CategoryResponse>()).Id;
    }

    [Fact]
    public async Task Product_crud_and_search_by_name_brand_and_ean()
    {
        var category = await CategoryAsync("Mercearia IT");
        var ean = TestData.Ean();
        var created = await (await (await _http.PostAsJsonAsync("/api/products", new
        {
            name = "Granola Integração",
            brand = "Marca IT",
            ean,
            categoryId = category,
            packageSize = 800,
            packageUnit = "g"
        })).EnsureStatus(HttpStatusCode.Created)).ReadAs<ProductResponse>();
        created.Packaging.Should().Be("800 g");
        created.CategoryName.Should().Be("Mercearia IT");

        (await (await _http.GetAsync("/api/products?search=granola")).ReadAs<PagedResult<ProductResponse>>()).Items.Should().Contain(p => p.Id == created.Id);
        (await (await _http.GetAsync("/api/products?search=marca%20it")).ReadAs<PagedResult<ProductResponse>>()).Items.Should().Contain(p => p.Id == created.Id);
        (await (await _http.GetAsync($"/api/products/ean/{ean}")).ReadAs<ProductResponse>()).Id.Should().Be(created.Id);

        var updated = await (await _http.PutAsJsonAsync($"/api/products/{created.Id}", new
        {
            name = "Granola Tradicional",
            brand = "Marca IT",
            ean,
            categoryId = category,
            packageSize = 1,
            packageUnit = "kg",
            status = "Active"
        })).ReadAs<ProductResponse>();
        updated.Packaging.Should().Be("1 kg");

        (await _http.DeleteAsync($"/api/products/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await (await _http.GetAsync($"/api/products/{created.Id}")).ReadAs<ProductResponse>()).Status.ToString().Should().Be("Inactive");
        (await (await _http.GetAsync("/api/products?search=granola&status=Active")).ReadAs<PagedResult<ProductResponse>>()).Items.Should().NotContain(p => p.Id == created.Id);
    }

    [Fact]
    public async Task Validation_uniqueness_and_referential_integrity()
    {
        var category = await CategoryAsync("Bebidas IT");
        var ean = TestData.Ean();
        var body = new { name = "Suco IT", brand = "Marca", ean, categoryId = category, packageSize = 1, packageUnit = "L" };
        await (await _http.PostAsJsonAsync("/api/products", body)).EnsureStatus(HttpStatusCode.Created);
        (await _http.PostAsJsonAsync("/api/products", body)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await _http.PostAsJsonAsync("/api/products", body with { ean = "7891234567890" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _http.PostAsJsonAsync("/api/products", body with { ean = TestData.Ean(), categoryId = Guid.NewGuid() })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _http.DeleteAsync($"/api/categories/{category}")).StatusCode.Should().Be(HttpStatusCode.Conflict, "category still has products");

        using var scope = platform.Products.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProductsDbContext>();
        (await db.Database.GetAppliedMigrationsAsync()).Should().Contain(m => m.EndsWith("_InitialCreate"));
    }
}
