using PertoPreco.BuildingBlocks.Errors;

namespace PertoPreco.Products.Api.Domain;

public enum ProductStatus { Active, Inactive }

public enum PackageUnit { un, g, kg, ml, L }

public sealed class Category
{
    private Category() { }
    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }

    public static Category Create(string name, Guid? id = null) =>
        new() { Id = id ?? Guid.NewGuid(), Name = Validate(name), CreatedAt = DateTimeOffset.UtcNow };

    public void Rename(string name) => Name = Validate(name);

    private static string Validate(string name) =>
        string.IsNullOrWhiteSpace(name) || name.Trim().Length < 2
            ? throw new DomainValidationException(nameof(Name), "Nome da categoria deve ter ao menos 2 caracteres.")
            : name.Trim();
}

/// <summary>Standardised product identified by EAN/GTIN so the same item is compared across stores (PR06).</summary>
public sealed class Product
{
    private Product() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Brand { get; private set; } = "";
    public string Ean { get; private set; } = "";
    public Guid CategoryId { get; private set; }
    public Category? Category { get; private set; }
    public decimal PackageSize { get; private set; }
    public PackageUnit PackageUnit { get; private set; }
    public string? Description { get; private set; }
    public ProductStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public string Packaging => $"{PackageSize:0.###} {PackageUnit}";

    public static Product Create(string name, string brand, string ean, Guid categoryId, decimal packageSize,
        PackageUnit packageUnit, string? description, Guid? id = null)
    {
        var p = new Product { Id = id ?? Guid.NewGuid(), Status = ProductStatus.Active, CreatedAt = DateTimeOffset.UtcNow };
        p.Update(name, brand, ean, categoryId, packageSize, packageUnit, description, ProductStatus.Active);
        return p;
    }

    public void Update(string name, string brand, string ean, Guid categoryId, decimal packageSize,
        PackageUnit packageUnit, string? description, ProductStatus status)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length < 2)
            throw new DomainValidationException(nameof(Name), "Nome do produto deve ter ao menos 2 caracteres.");
        if (string.IsNullOrWhiteSpace(brand))
            throw new DomainValidationException(nameof(Brand), "Marca é obrigatória.");
        if (!Gtin.IsValid(ean))
            throw new DomainValidationException(nameof(Ean), "EAN/GTIN inválido (dígito verificador não confere).");
        if (packageSize <= 0)
            throw new DomainValidationException(nameof(PackageSize), "Tamanho da embalagem deve ser maior que zero.");
        if (categoryId == Guid.Empty)
            throw new DomainValidationException(nameof(CategoryId), "Categoria é obrigatória.");

        Name = name.Trim();
        Brand = brand.Trim();
        Ean = Gtin.Normalize(ean);
        CategoryId = categoryId;
        PackageSize = packageSize;
        PackageUnit = packageUnit;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Status = status;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Logical delete: product leaves searches and comparisons but price history is preserved.</summary>
    public void Deactivate()
    {
        Status = ProductStatus.Inactive;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

/// <summary>GTIN-8/12/13/14 check-digit validation (mod 10, weights 3/1 from the right).</summary>
public static class Gtin
{
    public static string Normalize(string? value) => new((value ?? "").Where(char.IsDigit).ToArray());

    public static bool IsValid(string? value)
    {
        var digits = Normalize(value);
        if (digits.Length is not (8 or 12 or 13 or 14) || digits.Length != (value ?? "").Trim().Length) return false;
        var sum = 0;
        var weight = 3;
        for (var i = digits.Length - 2; i >= 0; i--)
        {
            sum += (digits[i] - '0') * weight;
            weight = weight == 3 ? 1 : 3;
        }
        return (10 - sum % 10) % 10 == digits[^1] - '0';
    }
}
