using System.Globalization;

namespace LS.Domain.Shared;

/// <summary>
/// The product's short technical prefix (<c>LS</c>), read from this assembly's root namespace, and its product code.
/// </summary>
public static class ProductIdentity
{
    public static readonly string Prefix = typeof(ProductIdentity).Namespace!.Split('.')[0];

    /// <summary>This product's number in the vendor's product list (docs/development/product-codes.md). It is never reused.</summary>
    public const int ProductNumber = 2;

    /// <summary>The prefix and product number, for example LS02. Products that share initials still have different codes.</summary>
    public static readonly string ProductCode = string.Create(CultureInfo.InvariantCulture, $"{Prefix}{ProductNumber:00}");
}
