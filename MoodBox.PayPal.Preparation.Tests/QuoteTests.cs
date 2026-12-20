using MoodBox.PayPal.Preparation;
using NUnit.Framework;

namespace MoodBox.PayPal.Preparation.Tests;

public class QuoteTests
{
    [Test]
    public void ConvertsUsingMidpointAndRoundsUsd()
    {
        var rate = new ExchangeRate(0.709m, new DateOnly(2026, 12, 20));
        var quote = PaymentQuote.Create(Guid.NewGuid(), 15m, rate);
        Assert.That(quote.AmountUsd, Is.EqualTo(21.16m));
        Assert.That(quote.Rate, Is.EqualTo(rate));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void RejectsInvalidAmounts(decimal amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PaymentQuote.Create(Guid.NewGuid(), amount,
            new ExchangeRate(0.709m, new DateOnly(2026, 12, 20))));

    [Test]
    public void ParsesOnlyFreshMatchingUsdRows()
    {
        const string html = "<span id=\"MainContent_lstData_lblIndicatorDate_0\">2026/12/20</span>" +
            "<span id=\"MainContent_lstData_lblUSDLow_0\">708</span>" +
            "<span id=\"MainContent_lstData_lblUSDHight_0\">710</span>";
        Assert.That(CbjRateParser.Parse(html, new DateOnly(2026, 12, 20)).JodPerUsd, Is.EqualTo(0.709m));
        Assert.Throws<InvalidOperationException>(() => CbjRateParser.Parse(html, new DateOnly(2026, 12, 30)));
        Assert.Throws<InvalidOperationException>(() => CbjRateParser.Parse(html.Replace("Hight_0", "Hight_1"), new DateOnly(2026, 12, 20)));
    }

    [Test]
    public void RejectsMismatchedOrIncompleteCapture()
    {
        var id = Guid.NewGuid();
        var quote = PaymentQuote.Create(id, 30m, new ExchangeRate(0.709m, new DateOnly(2026, 12, 20)));
        Assert.That(quote.MatchesCapture(id, "USD", 42.31m, "COMPLETED", "capture-id"), Is.True);
        Assert.That(quote.MatchesCapture(id, "JOD", 42.31m, "COMPLETED", "capture-id"), Is.False);
        Assert.That(quote.MatchesCapture(Guid.NewGuid(), "USD", 42.31m, "COMPLETED", "capture-id"), Is.False);
        Assert.That(quote.MatchesCapture(id, "USD", 42.30m, "COMPLETED", "capture-id"), Is.False);
        Assert.That(quote.MatchesCapture(id, "USD", 42.31m, "PENDING", "capture-id"), Is.False);
        Assert.That(quote.MatchesCapture(id, "USD", 42.31m, "COMPLETED", ""), Is.False);
    }

    [Test]
    public async Task UnavailableRateDoesNotProduceCheckoutQuote()
    {
        using var client = new HttpClient(new UnavailableHandler());
        var service = new CheckoutQuoteService(new CbjRateProvider(), client);
        Assert.That(await service.TryPrepareAsync(Guid.NewGuid(), 15m, new DateOnly(2026, 12, 20),
            CancellationToken.None), Is.Null);
    }

    private sealed class UnavailableHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
    }

    [Test, Explicit("Requires access to the public Central Bank of Jordan rates page.")]
    public async Task FetchesCurrentOfficialRate()
    {
        using var client = CbjRateProvider.CreateClient();
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).DateTime);
        var rate = await new CbjRateProvider().TryGetAsync(client, today, CancellationToken.None);
        Assert.That(rate, Is.Not.Null);
        Assert.That(rate!.JodPerUsd, Is.InRange(0.5m, 1m));
    }
}
