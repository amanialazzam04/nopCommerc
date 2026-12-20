using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;
using Nop.Plugin.Shipping.FixedByWeightByTotal.Services;
using Nop.Services.Directory;
using Nop.Services.Helpers;
using Nop.Services.Localization;
using Nop.Services.Orders;
using Nop.Services.Plugins;
using Nop.Services.Shipping;
using Nop.Services.Shipping.Tracking;

namespace MoodBox.Promotions.Shipping;

public class DiscountedSubtotalShipping : BasePlugin, IShippingRateComputationMethod
{
    private readonly IShippingByWeightByTotalService _rates;
    private readonly IShippingMethodsService _methods;
    private readonly IShippingService _shipping;
    private readonly ICountryService _countries;
    private readonly IShoppingCartService _cart;
    private readonly IOrderTotalCalculationService _totals;
    private readonly ILocalizationService _localization;
    private readonly IWebHelper _web;

    public DiscountedSubtotalShipping(IShippingByWeightByTotalService rates, IShippingMethodsService methods,
        IShippingService shipping, ICountryService countries, IShoppingCartService cart,
        IOrderTotalCalculationService totals, ILocalizationService localization, IWebHelper web)
    {
        _rates = rates; _methods = methods; _shipping = shipping; _countries = countries;
        _cart = cart; _totals = totals; _localization = localization; _web = web;
    }

    public async Task<GetShippingOptionResponse> GetShippingOptionsAsync(GetShippingOptionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = new GetShippingOptionResponse();
        var address = request.ShippingAddress;
        if (address?.CountryId == null || request.Customer == null) return result;
        var country = await _countries.GetCountryByIdAsync(address.CountryId.Value);
        if (country == null || !country.AllowsShipping) return result;
        var cart = await _cart.GetShoppingCartAsync(request.Customer, ShoppingCartType.ShoppingCart, request.StoreId);
        if (cart.Count == 0) return result;
        // Native totals include product and order-subtotal discounts and exclude tax.
        var subtotal = (await _totals.GetShoppingCartSubTotalAsync(cart, false)).subTotalWithDiscount;
        var weight = await _shipping.GetTotalWeightAsync(request, ignoreFreeShippedItems: true);
        foreach (var method in await _methods.GetAllShippingMethodsAsync(country.Id))
        {
            var rate = await _rates.FindRecordsAsync(method.Id, request.StoreId, request.WarehouseFrom?.Id ?? 0,
                country.Id, address.StateProvinceId ?? 0, address.ZipPostalCode, weight, subtotal);
            if (rate == null) continue;
            var amount = rate.AdditionalFixedCost
                + Math.Max(0, weight - rate.LowerWeightLimit) * rate.RatePerWeightUnit
                + subtotal * rate.PercentageRateOfSubtotal / 100;
            result.ShippingOptions.Add(new ShippingOption
            {
                Name = await _localization.GetLocalizedAsync(method, x => x.Name),
                Description = await _localization.GetLocalizedAsync(method, x => x.Description),
                Rate = Math.Max(0, amount), TransitDays = rate.TransitDays
            });
        }
        return result;
    }

    public Task<decimal?> GetFixedRateAsync(GetShippingOptionRequest request) => Task.FromResult<decimal?>(null);
    public Task<IShipmentTracker> GetShipmentTrackerAsync() => Task.FromResult<IShipmentTracker>(null);
    public override string GetConfigurationPageUrl() => _web.GetStoreLocation() + "Admin/FixedByWeightByTotal/Configure";
}
