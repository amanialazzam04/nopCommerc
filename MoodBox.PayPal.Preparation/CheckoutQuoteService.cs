namespace MoodBox.PayPal.Preparation;

// Preparation only. A null result means PayPal must remain unavailable.
// The total must come from nopCommerce's server-side order-total calculation.
public sealed class CheckoutQuoteService(CbjRateProvider rates, HttpClient client)
{
    public async Task<PaymentQuote?> TryPrepareAsync(
        Guid orderGuid, decimal serverTotalJod, DateOnly today, CancellationToken cancellationToken)
    {
        if (orderGuid == Guid.Empty || serverTotalJod <= 0)
            return null;
        var rate = await rates.TryGetAsync(client, today, cancellationToken);
        if (rate is null)
            return null;
        try
        {
            return PaymentQuote.Create(orderGuid, serverTotalJod, rate);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
