using ECommerce.Admin.Areas.Admin.Models;

namespace ECommerce.Admin.Tabs;

/// <summary>
/// Adds a "Sales" tab to the product editor. It lives outside the product views on purpose:
/// it is the reference for how a plugin contributes a tab.
/// </summary>
public sealed class ProductSalesTabProvider : IAdminTabProvider
{
    public IEnumerable<AdminTab> GetTabs(string tabStripName, object? model)
    {
        if (tabStripName != "product-edit" || model is not ProductModel { Id: { Length: > 0 } productId })
            yield break;

        yield return new AdminTab("sales", "Sales")
        {
            Order = 100,
            ViewComponent = "ProductSales",
            Arguments = new { productId }
        };
    }
}
