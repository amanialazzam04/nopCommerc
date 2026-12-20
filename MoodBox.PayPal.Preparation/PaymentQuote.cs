using System.Globalization;

namespace MoodBox.PayPal.Preparation;

public sealed record ExchangeRate(decimal JodPerUsd, DateOnly Date);

// Persist this server-side with the order before creating a PayPal order.
// A quote alone is never evidence of a payment.
public sealed record PaymentQuote(Guid OrderGuid, decimal AmountJod, decimal AmountUsd, ExchangeRate Rate)
{
    public static PaymentQuote Create(Guid orderGuid, decimal amountJod, ExchangeRate rate)
    {
        ArgumentNullException.ThrowIfNull(rate);
        if (orderGuid == Guid.Empty)
            throw new ArgumentException("An order reference is required.", nameof(orderGuid));
        if (amountJod <= 0 || decimal.Round(amountJod, 3) != amountJod)
            throw new ArgumentOutOfRangeException(nameof(amountJod));
        if (rate.JodPerUsd < 0.5m || rate.JodPerUsd > 1m)
            throw new ArgumentOutOfRangeException(nameof(rate));
        var usd = decimal.Round(amountJod / rate.JodPerUsd, 2, MidpointRounding.AwayFromZero);
        if (usd <= 0)
            throw new ArgumentOutOfRangeException(nameof(amountJod));
        return new PaymentQuote(orderGuid, amountJod, usd, rate);
    }

    // Call only with data retrieved from the authenticated PayPal API.
    // Durable capture-ID uniqueness and order locking must be enforced by the caller.
    public bool MatchesCapture(Guid orderGuid, string currency, decimal amount, string status, string captureId) =>
        OrderGuid != Guid.Empty && OrderGuid == orderGuid &&
        string.Equals(currency, "USD", StringComparison.Ordinal) &&
        amount == AmountUsd && AmountUsd > 0 &&
        string.Equals(status, "COMPLETED", StringComparison.Ordinal) &&
        !string.IsNullOrWhiteSpace(captureId);

    public string Display(bool rtl) => rtl
        ? string.Format(CultureInfo.InvariantCulture, "{0:0.000} د.أ ≈ {1:0.00} USD", AmountJod, AmountUsd)
        : string.Format(CultureInfo.InvariantCulture, "JOD {0:0.000} ≈ USD {1:0.00}", AmountJod, AmountUsd);
}
