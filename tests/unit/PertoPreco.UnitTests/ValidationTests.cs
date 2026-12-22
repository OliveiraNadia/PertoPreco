using PertoPreco.BuildingBlocks.Hosting;
using PertoPreco.Products.Api.Domain;
using PertoPreco.Supermarkets.Api.Domain;

namespace PertoPreco.UnitTests;

public class CnpjTests
{
    [Theory]
    [InlineData("11.222.333/0001-81")]
    [InlineData("11222333000181")]
    [InlineData("12345678000195")]
    public void Valid_cnpj_is_accepted(string cnpj) => Cnpj.IsValid(cnpj).Should().BeTrue();

    [Theory]
    [InlineData("11222333000180")] // wrong check digit
    [InlineData("11111111111111")] // repeated digits
    [InlineData("1122233300018")]  // 13 digits
    [InlineData("")]
    [InlineData(null)]
    public void Invalid_cnpj_is_rejected(string? cnpj) => Cnpj.IsValid(cnpj).Should().BeFalse();

    [Fact]
    public void Cnpj_is_formatted_with_mask() => Cnpj.Format("11222333000181").Should().Be("11.222.333/0001-81");
}

/// <summary>CT05 — the barcode (EAN/GTIN) identifies the exact product.</summary>
public class GtinTests
{
    [Theory]
    [InlineData("7899100000019")] // EAN-13
    [InlineData("7891234567895")]
    [InlineData("96385074")]      // EAN-8
    [InlineData("036000291452")]  // UPC-A (GTIN-12)
    public void Valid_gtin_is_accepted(string gtin) => Gtin.IsValid(gtin).Should().BeTrue();

    [Theory]
    [InlineData("7899100000010")] // wrong check digit
    [InlineData("789910000001")]  // 12 digits, wrong digit
    [InlineData("78991000000AB")]
    [InlineData("7899 100000019")]
    [InlineData("12345")]
    public void Invalid_gtin_is_rejected(string gtin) => Gtin.IsValid(gtin).Should().BeFalse();
}

public class GeoMathTests
{
    [Fact]
    public void Haversine_distance_between_masp_and_paulista_store_is_about_200m()
    {
        var d = GeoMath.HaversineKm(-23.5614, -46.6559, -23.5629, -46.6544);
        d.Should().BeApproximately(0.22, 0.03);
    }

    [Fact]
    public void Haversine_distance_sao_paulo_to_rio_is_about_360km() =>
        GeoMath.HaversineKm(-23.5505, -46.6333, -22.9068, -43.1729).Should().BeApproximately(357, 5);

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(0d, 0d, false)]
    [InlineData(91d, 10d, false)]
    [InlineData(-23.5, -46.6, true)]
    public void Coordinates_are_validated(double? lat, double? lng, bool expected) => GeoMath.IsValidCoordinate(lat, lng).Should().Be(expected);
}
