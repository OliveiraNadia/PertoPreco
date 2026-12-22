using PertoPreco.BuildingBlocks.Errors;
using PertoPreco.Products.Api.Domain;
using PertoPreco.ShoppingLists.Api.Domain;
using PertoPreco.Supermarkets.Api.Domain;

namespace PertoPreco.UnitTests;

/// <summary>US09 / CT16 — unit approval rules.</summary>
public class SupermarketDomainTests
{
    private static Supermarket NewSupermarket() => Supermarket.Create("Mercado Teste", "11222333000181", "a@b.com", null);

    [Fact]
    public void New_unit_starts_pending_approval()
    {
        var s = NewSupermarket();
        var unit = s.AddUnit("Centro", "Rua A, 10", "São Paulo", "SP", "01310-200", -23.56, -46.65, null);
        unit.Status.Should().Be(UnitStatus.PendingApproval);
    }

    [Fact]
    public void Unit_with_coordinates_can_be_activated()
    {
        var s = NewSupermarket();
        var unit = s.AddUnit("Centro", "Rua A, 10", "São Paulo", "SP", "01310200", -23.56, -46.65, null);
        unit.ChangeStatus(UnitStatus.Active, s);
        unit.Status.Should().Be(UnitStatus.Active);
    }

    [Fact]
    public void Unit_without_coordinates_cannot_be_activated()
    {
        var s = NewSupermarket();
        var unit = s.AddUnit("Centro", "Rua A, 10", "São Paulo", "SP", "01310200", null, null, null);
        var act = () => unit.ChangeStatus(UnitStatus.Active, s);
        act.Should().Throw<DomainValidationException>().WithMessage("*coordenadas*");
    }

    [Fact]
    public void Deactivating_supermarket_deactivates_all_units()
    {
        var s = NewSupermarket();
        var u = s.AddUnit("Centro", "Rua A, 10", "São Paulo", "SP", "01310200", -23.56, -46.65, null);
        u.ChangeStatus(UnitStatus.Active, s);
        s.Deactivate();
        s.Status.Should().Be(SupermarketStatus.Inactive);
        u.Status.Should().Be(UnitStatus.Inactive);
    }

    [Fact]
    public void Inactive_supermarket_cannot_receive_units()
    {
        var s = NewSupermarket();
        s.Deactivate();
        var act = () => s.AddUnit("Centro", "Rua A, 10", "São Paulo", "SP", "01310200", -23.56, -46.65, null);
        act.Should().Throw<DomainValidationException>();
    }

    [Theory]
    [InlineData("1234567", "SP")]   // CEP with 7 digits
    [InlineData("01310200", "SPP")] // invalid state
    public void Invalid_address_is_rejected(string zip, string state)
    {
        var s = NewSupermarket();
        var act = () => s.AddUnit("Centro", "Rua A, 10", "São Paulo", state, zip, null, null, null);
        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Invalid_cnpj_is_rejected_on_create()
    {
        var act = () => Supermarket.Create("Mercado", "11222333000180", null, null);
        act.Should().Throw<DomainValidationException>().Which.Errors.Should().ContainKey("Cnpj");
    }
}

public class ProductDomainTests
{
    [Fact]
    public void Product_is_created_active_with_packaging_label()
    {
        var p = Product.Create("Arroz", "Marca", "7899100000019", Guid.NewGuid(), 5, PackageUnit.kg, null);
        p.Status.Should().Be(ProductStatus.Active);
        p.Packaging.Should().Be("5 kg");
    }

    [Fact]
    public void Product_with_invalid_ean_is_rejected()
    {
        var act = () => Product.Create("Arroz", "Marca", "7899100000010", Guid.NewGuid(), 5, PackageUnit.kg, null);
        act.Should().Throw<DomainValidationException>().Which.Errors.Should().ContainKey("Ean");
    }

    [Fact]
    public void Product_with_zero_package_size_is_rejected()
    {
        var act = () => Product.Create("Arroz", "Marca", "7899100000019", Guid.NewGuid(), 0, PackageUnit.kg, null);
        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Deactivate_is_a_logical_delete()
    {
        var p = Product.Create("Arroz", "Marca", "7899100000019", Guid.NewGuid(), 5, PackageUnit.kg, null);
        p.Deactivate();
        p.Status.Should().Be(ProductStatus.Inactive);
    }
}

/// <summary>US03 / US04 / CT04 — radius and list limits.</summary>
public class ShoppingListDomainTests
{
    private static ProductSnapshot Product(int n) => new(Guid.NewGuid(), $"Produto {n}", "Marca", "1 un", true);

    [Theory]
    [InlineData(0.5)]
    [InlineData(25)]
    public void Radius_outside_1_to_20_km_is_rejected(double radius)
    {
        var act = () => ShoppingList.Create("Lista", null, -23.5, -46.6, radius);
        act.Should().Throw<DomainValidationException>().WithMessage("O raio deve estar entre 1 e 20 km.");
    }

    [Fact]
    public void Default_radius_is_5_km() => ShoppingList.Create("Lista", null, null, null, null).RadiusKm.Should().Be(5);

    [Fact]
    public void Adding_same_product_twice_adds_up_the_quantity()
    {
        var list = ShoppingList.Create("Lista", null, null, null, null);
        var p = Product(1);
        list.AddItem(p, 2);
        list.AddItem(p, 3);
        list.Items.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public void List_accepts_at_most_50_items()
    {
        var list = ShoppingList.Create("Lista", null, null, null, null);
        for (var i = 0; i < 50; i++) list.AddItem(Product(i), 1);
        var act = () => list.AddItem(Product(51), 1);
        act.Should().Throw<DomainValidationException>().WithMessage("*50*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Quantity_must_be_between_1_and_99(int qty)
    {
        var list = ShoppingList.Create("Lista", null, null, null, null);
        var act = () => list.AddItem(Product(1), qty);
        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Quantity_can_be_changed_and_item_removed()
    {
        var list = ShoppingList.Create("Lista", null, null, null, null);
        var item = list.AddItem(Product(1), 1);
        list.ChangeQuantity(item.Id, 4).Quantity.Should().Be(4);
        list.RemoveItem(item.Id);
        list.Items.Should().BeEmpty();
    }

    [Fact]
    public void Removing_unknown_item_raises_not_found()
    {
        var list = ShoppingList.Create("Lista", null, null, null, null);
        var act = () => list.RemoveItem(Guid.NewGuid());
        act.Should().Throw<NotFoundException>();
    }
}
