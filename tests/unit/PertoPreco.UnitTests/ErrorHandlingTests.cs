using System.Net;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Moq.Protected;
using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.ShoppingLists.Api.Infrastructure;

namespace PertoPreco.UnitTests;

/// <summary>Standardised error responses (RFC 7807).</summary>
public class GlobalExceptionMappingTests
{
    [Fact]
    public void Not_found_maps_to_404() =>
        GlobalExceptionHandler.Map(new NotFoundException("Produto", 1)).Status.Should().Be(404);

    [Fact]
    public void Conflict_maps_to_409() => GlobalExceptionHandler.Map(new ConflictException("dup")).Status.Should().Be(409);

    [Fact]
    public void Validation_with_field_maps_to_400_validation_problem()
    {
        var problem = GlobalExceptionHandler.Map(new DomainValidationException("Ean", "EAN inválido"));
        problem.Status.Should().Be(400);
        problem.Should().BeOfType<ValidationProblemDetails>().Which.Errors["Ean"].Should().Contain("EAN inválido");
    }

    [Fact]
    public void Dependency_unavailable_maps_to_503() =>
        GlobalExceptionHandler.Map(new DependencyUnavailableException("Preços", "")).Status.Should().Be(503);

    [Fact]
    public void Unknown_exception_maps_to_500_without_leaking_details()
    {
        var problem = GlobalExceptionHandler.Map(new InvalidOperationException("connection string secret"));
        problem.Status.Should().Be(500);
        problem.Detail.Should().NotContain("secret");
    }
}

/// <summary>Failure handling of the synchronous REST clients (Moq on HttpMessageHandler).</summary>
public class ServiceClientTests
{
    private static HttpClient ClientReturning(HttpStatusCode status, string body = "{}")
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });
        return new HttpClient(handler.Object) { BaseAddress = new Uri("http://test") };
    }

    [Fact]
    public async Task Product_not_found_returns_null()
    {
        var client = new ProductsClient(ClientReturning(HttpStatusCode.NotFound));
        (await client.GetAsync(Guid.NewGuid(), default)).Should().BeNull();
    }

    [Fact]
    public async Task Product_is_deserialised()
    {
        var id = Guid.NewGuid();
        var client = new ProductsClient(ClientReturning(HttpStatusCode.OK,
            $$"""{"id":"{{id}}","name":"Arroz","brand":"X","ean":"7899100000019","packaging":"5 kg","status":"Active"}"""));
        var product = await client.GetAsync(id, default);
        product!.Name.Should().Be("Arroz");
    }

    [Fact]
    public async Task Server_error_becomes_dependency_unavailable()
    {
        var client = new PricesClient(ClientReturning(HttpStatusCode.InternalServerError));
        var act = () => client.LookupAsync([Guid.NewGuid()], [], default);
        await act.Should().ThrowAsync<DependencyUnavailableException>().WithMessage("*Preços e Ofertas*");
    }

    [Fact]
    public async Task Network_failure_becomes_dependency_unavailable()
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("connection refused"));
        var client = new SupermarketsClient(new HttpClient(handler.Object) { BaseAddress = new Uri("http://test") });
        var act = () => client.FindActiveUnitsAsync(-23.5, -46.6, 5, default);
        await act.Should().ThrowAsync<DependencyUnavailableException>().WithMessage("*Supermercados*");
    }

    [Fact]
    public async Task Price_lookup_sends_all_product_and_unit_ids()
    {
        HttpRequestMessage? captured = null;
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Callback<HttpRequestMessage, CancellationToken>((r, _) => captured = r)
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") });
        var client = new PricesClient(new HttpClient(handler.Object) { BaseAddress = new Uri("http://test") });
        Guid p1 = Guid.NewGuid(), p2 = Guid.NewGuid(), u1 = Guid.NewGuid();
        await client.LookupAsync([p1, p2], [u1], default);
        captured!.RequestUri!.Query.Should().Contain($"productIds={p1}").And.Contain($"productIds={p2}").And.Contain($"unitIds={u1}");
    }
}
