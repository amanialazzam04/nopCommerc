using System.Globalization;
using System.Text.RegularExpressions;

namespace MoodBox.PayPal.Preparation;

public static class CbjRateParser
{
    private static readonly Regex Dates = new(
        @"id=""MainContent_lstData_lblIndicatorDate_(\d+)"">\s*(\d{4}/\d{2}/\d{2})\s*</span>",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static ExchangeRate Parse(string html, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(html);
        var candidates = new List<ExchangeRate>();
        foreach (Match match in Dates.Matches(html))
        {
            var index = Regex.Escape(match.Groups[1].Value);
            if (!DateOnly.TryParseExact(match.Groups[2].Value, "yyyy/MM/dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date) || date > today || today.DayNumber - date.DayNumber > 7)
                continue;
            decimal? Read(string field)
            {
                var value = Regex.Match(html,
                    $@"id=""MainContent_lstData_lblUSD{field}_{index}"">\s*(\d+(?:\.\d+)?)\s*</span>",
                    RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
                return value.Success && decimal.TryParse(value.Groups[1].Value, NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var number) ? number : null;
            }
            var low = Read("Low");
            var high = Read("Hight");
            // CBJ publishes fils per USD. Reject malformed or implausible rows.
            if (low is null || high is null || low < 500 || high > 1000 || high < low)
                continue;
            candidates.Add(new ExchangeRate((low.Value + high.Value) / 2000m, date));
        }
        return candidates.OrderByDescending(rate => rate.Date).FirstOrDefault()
            ?? throw new InvalidOperationException("No fresh, valid CBJ USD rate is available.");
    }
}

public sealed class CbjRateProvider
{
    public const string SourceUrl = "https://www.cbj.gov.jo/en/Pages/foreignexchangerates";

    // Supply a dedicated HTTPS client with redirects disabled and a short timeout.
    public async Task<ExchangeRate?> TryGetAsync(HttpClient client, DateOnly today, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            using var response = await client.GetAsync(SourceUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 1_000_000)
                return null;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var reader = new StreamReader(stream);
            var buffer = new char[1_000_001];
            var count = await reader.ReadBlockAsync(buffer.AsMemory(), timeout.Token);
            if (count > 1_000_000)
                return null;
            return CbjRateParser.Parse(new string(buffer, 0, count), today);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException or RegexMatchTimeoutException)
        {
            return null;
        }
    }

    public static HttpClient CreateClient() => new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };
}
