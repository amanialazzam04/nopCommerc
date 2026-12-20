using Microsoft.AspNetCore.Http;
using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Services.Payments;
using Nop.Services.Orders;
using Nop.Services.Plugins;

namespace MoodBox.CashOnDelivery;

// Offline payment only. Order administration handles collection and marking paid.
public sealed class CashOnDeliveryPaymentProcessor : BasePlugin, IPaymentMethod
{
    private readonly IWorkContext _work;
    private readonly IShoppingCartService _cart;

    public CashOnDeliveryPaymentProcessor(IWorkContext work, IShoppingCartService cart)
    {
        _work = work;
        _cart = cart;
    }

    public Task<ProcessPaymentResult> ProcessPaymentAsync(ProcessPaymentRequest request) =>
        Task.FromResult(new ProcessPaymentResult { NewPaymentStatus = PaymentStatus.Pending });
    public Task PostProcessPaymentAsync(PostProcessPaymentRequest request) => Task.CompletedTask;
    public async Task<bool> HidePaymentMethodAsync(IList<ShoppingCartItem> cart) =>
        !await _cart.ShoppingCartRequiresShippingAsync(cart);
    public Task<decimal> GetAdditionalHandlingFeeAsync(IList<ShoppingCartItem> cart) => Task.FromResult(0m);
    public Task<CapturePaymentResult> CaptureAsync(CapturePaymentRequest request) =>
        Task.FromResult(new CapturePaymentResult { Errors = ["Online capture is not supported."] });
    public Task<RefundPaymentResult> RefundAsync(RefundPaymentRequest request) =>
        Task.FromResult(new RefundPaymentResult { Errors = ["Online refunds are not supported."] });
    public Task<VoidPaymentResult> VoidAsync(VoidPaymentRequest request) =>
        Task.FromResult(new VoidPaymentResult { Errors = ["Online voids are not supported."] });
    public Task<ProcessPaymentResult> ProcessRecurringPaymentAsync(ProcessPaymentRequest request) =>
        Task.FromResult(new ProcessPaymentResult { Errors = ["Recurring payments are not supported."] });
    public Task<CancelRecurringPaymentResult> CancelRecurringPaymentAsync(CancelRecurringPaymentRequest request) =>
        Task.FromResult(new CancelRecurringPaymentResult { Errors = ["Recurring payments are not supported."] });
    public Task<bool> CanRePostProcessPaymentAsync(Order order) => Task.FromResult(false);
    public Task<IList<string>> ValidatePaymentFormAsync(IFormCollection form) => Task.FromResult<IList<string>>([]);
    public Task<ProcessPaymentRequest> GetPaymentInfoAsync(IFormCollection form) => Task.FromResult(new ProcessPaymentRequest());
    public Type GetPublicViewComponent() => null;
    public async Task<string> GetPaymentMethodDescriptionAsync() => (await _work.GetWorkingLanguageAsync()).Rtl
        ? "ادفع نقداً عند استلام الطلب."
        : "Pay in cash when your order is delivered.";
    public bool SupportCapture => false;
    public bool SupportPartiallyRefund => false;
    public bool SupportRefund => false;
    public bool SupportVoid => false;
    public RecurringPaymentType RecurringPaymentType => RecurringPaymentType.NotSupported;
    public PaymentMethodType PaymentMethodType => PaymentMethodType.Standard;
    public bool SkipPaymentInfo => true;
}
