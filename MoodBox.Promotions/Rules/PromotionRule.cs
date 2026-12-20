using System.Text.Json;
using Nop.Core.Domain.Orders;
using Nop.Services.Catalog;
using Nop.Services.Configuration;
using Nop.Services.Customers;
using Nop.Services.Discounts;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Plugins;
using Nop.Services.Tax;
using Nop.Web.Framework.Mvc.Routing;

namespace MoodBox.Promotions.Rules;

public class PromotionPolicy
{
    public bool RegisteredOnly { get; set; }
    public bool FirstOrderOnly { get; set; }
    public decimal MinimumSubtotal { get; set; }
    public bool Exclusive { get; set; }
    public bool RequireEligibleProducts { get; set; }
}

public class PromotionRule : BasePlugin, IDiscountRequirementRule
{
    public const string SystemName = "DiscountRequirement.MoodBoxEligibility";
    public const string RouteName = "MoodBoxPromotionRule.Configure";
    public static string SettingKey(int id) => $"MoodBox.PromotionRule.{id}";

    private readonly ISettingService _settings;
    private readonly IDiscountService _discounts;
    private readonly ICustomerService _customers;
    private readonly IOrderService _orders;
    private readonly IShoppingCartService _cart;
    private readonly IProductService _products;
    private readonly ITaxService _tax;
    private readonly ILocalizationService _localization;
    private readonly INopUrlHelper _url;
    private readonly IWebHelper _web;

    public PromotionRule(ISettingService settings, IDiscountService discounts, ICustomerService customers,
        IOrderService orders, IShoppingCartService cart, IProductService products, ITaxService tax,
        ILocalizationService localization, INopUrlHelper url, IWebHelper web)
    {
        _settings = settings; _discounts = discounts; _customers = customers; _orders = orders;
        _cart = cart; _products = products; _tax = tax; _localization = localization; _url = url; _web = web;
    }

    public async Task<DiscountRequirementValidationResult> CheckRequirementAsync(DiscountRequirementValidationRequest request)
    {
        async Task<DiscountRequirementValidationResult> Reject(string key) => new()
        {
            IsValid = false, UserError = await _localization.GetResourceAsync("MoodBox.Promo." + key)
        };
        if (request?.Customer == null || request.Store == null) return await Reject("Ineligible");
        var requirement = await _discounts.GetDiscountRequirementByIdAsync(request.DiscountRequirementId);
        var json = await _settings.GetSettingByKeyAsync<string>(SettingKey(request.DiscountRequirementId));
        if (requirement == null || string.IsNullOrEmpty(json)) return await Reject("Ineligible");
        PromotionPolicy policy;
        try { policy = JsonSerializer.Deserialize<PromotionPolicy>(json); }
        catch (JsonException) { return await Reject("Ineligible"); }
        if (policy == null || policy.MinimumSubtotal < 0) return await Reject("Ineligible");
        var customer = request.Customer;
        if ((policy.RegisteredOnly || policy.FirstOrderOnly) && !await _customers.IsRegisteredAsync(customer))
            return await Reject("Registered");
        if (policy.Exclusive)
        {
            var discount = await _discounts.GetDiscountByIdAsync(requirement.DiscountId);
            var codes = await _customers.ParseAppliedDiscountCouponCodesAsync(customer);
            if (discount == null || codes.Any(c => !string.Equals(c, discount.CouponCode, StringComparison.OrdinalIgnoreCase)))
                return await Reject("Exclusive");
        }
        if (policy.FirstOrderOnly)
        {
            var prior = await _orders.SearchOrdersAsync(storeId: request.Store.Id, customerId: customer.Id,
                osIds: [(int)OrderStatus.Pending, (int)OrderStatus.Processing, (int)OrderStatus.Complete],
                pageSize: 1, getOnlyTotalCount: true);
            if (prior.TotalCount > 0) return await Reject("FirstOrder");
        }
        if (policy.RequireEligibleProducts)
        {
            var cart = await _cart.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, request.Store.Id);
            var eligible = false;
            foreach (var item in cart)
                if (await _products.GetDiscountAppliedToProductAsync(item.ProductId, requirement.DiscountId) != null)
                {
                    eligible = true;
                    break;
                }
            if (!eligible) return await Reject("Products");
        }
        if (policy.MinimumSubtotal > 0)
        {
            var cart = await _cart.GetShoppingCartAsync(customer, ShoppingCartType.ShoppingCart, request.Store.Id);
            decimal subtotal = 0;
            // Item subtotals include product discounts and exclude order-subtotal discounts.
            foreach (var item in cart)
            {
                var product = await _products.GetProductByIdAsync(item.ProductId);
                if (product == null || product.IsGiftCard) continue;
                var amount = (await _cart.GetSubTotalAsync(item, true)).subTotal;
                subtotal += (await _tax.GetProductPriceAsync(product, amount, false, customer)).price;
            }
            if (subtotal < policy.MinimumSubtotal)
            {
                var message = await _localization.GetResourceAsync("MoodBox.Promo.Minimum");
                return new() { IsValid = false, UserError = string.Format(message, policy.MinimumSubtotal.ToString("0.000")) };
            }
        }
        return new() { IsValid = true };
    }

    public string GetConfigurationUrl(int discountId, int? discountRequirementId) =>
        _url.RouteUrl(RouteName, new { discountId, discountRequirementId }, _web.GetCurrentRequestProtocol());
}
