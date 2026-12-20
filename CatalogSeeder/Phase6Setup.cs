using System.Text.Json;
using Nop.Core.Domain.Discounts;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Shipping;
using Nop.Services.Catalog;
using Nop.Core.Domain.Customers;
using Nop.Services.Customers;
using Nop.Services.Configuration;
using Nop.Services.Discounts;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Microsoft.Data.SqlClient;

public static class Phase6Setup
{
    public static async Task VerifyDatabaseAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        const string query = """
            SELECT 'Published products', COUNT(*) FROM Product WHERE Published=1 AND Deleted=0
            UNION ALL SELECT 'Distinct SKUs', COUNT(DISTINCT Sku) FROM Product WHERE Deleted=0
            UNION ALL SELECT 'Published main categories', COUNT(*) FROM Category WHERE Published=1 AND Deleted=0 AND ParentCategoryId=0
            UNION ALL SELECT 'MoodBox promotions active', COUNT(*) FROM Discount WHERE CouponCode IN ('WELCOME10','MOOD5','SELFCARE15') AND IsActive=1
            UNION ALL SELECT 'Promotion usage entries', COUNT(*) FROM DiscountUsageHistory h JOIN Discount d ON d.Id=h.DiscountId WHERE d.CouponCode IN ('WELCOME10','MOOD5','SELFCARE15')
            UNION ALL SELECT 'Queued emails', COUNT(*) FROM QueuedEmail
            UNION ALL SELECT 'Sent emails', COUNT(*) FROM QueuedEmail WHERE SentOnUtc IS NOT NULL
            UNION ALL SELECT 'Enabled email sender tasks', COUNT(*) FROM ScheduleTask WHERE Enabled=1 AND Type LIKE '%QueuedMessagesSendTask%'
            """;
        await using var command = new SqlCommand(query, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) Console.WriteLine($"{reader.GetString(0)}: {reader.GetInt32(1)}");
    }
    public static async Task CreateDemoAsync(IServiceProvider services)
    {
        var customers = services.GetRequiredService<ICustomerService>();
        var registration = services.GetRequiredService<ICustomerRegistrationService>();
        foreach (var label in new[] { "a", "b" })
        {
            var email = $"phase6-demo-{label}@moodbox.local";
            if (await customers.GetCustomerByEmailAsync(email) != null) continue;
            var password = Environment.GetEnvironmentVariable($"MOODBOX_DEMO_{label.ToUpperInvariant()}");
            if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("Missing demo secret");
            var customer = await customers.InsertGuestCustomerAsync();
            var result = await registration.RegisterCustomerAsync(new CustomerRegistrationRequest(customer,
                email, email, password, PasswordFormat.Hashed, 1, true));
            if (!result.Success) throw new InvalidOperationException("Demo registration failed");
            Console.WriteLine("Created Phase 6 demonstration customer " + label);
        }
    }
    private sealed class Policy
    {
        public bool RegisteredOnly { get; set; }
        public bool FirstOrderOnly { get; set; }
        public decimal MinimumSubtotal { get; set; }
        public bool Exclusive { get; set; }
        public bool RequireEligibleProducts { get; set; }
    }

    public static async Task ExportAsync(IServiceProvider services, string root)
    {
        var discounts = services.GetRequiredService<IDiscountService>();
        var products = services.GetRequiredService<IProductService>();
        var settings = services.GetRequiredService<ISettingService>();
        var timestamp = DateTime.UtcNow;
        var records = new List<object>();
        var rows = new List<string> { "ExportedUtc,Code,Type,Value,MinimumJod,RegisteredOnly,FirstOrderOnly,Exclusive,RequireEligibleProducts,Active,StartUtc,EndUtc,EligibleSkus,EligibleProducts" };
        static string Csv(object value) => "\"" + (value?.ToString() ?? "").Replace("\"", "\"\"") + "\"";
        foreach (var code in new[] { "WELCOME10", "MOOD5", "SELFCARE15" })
        {
            var discount = (await discounts.GetAllDiscountsAsync(couponCode: code, showHidden: true, isActive: null)).Single();
            var rule = (await discounts.GetAllDiscountRequirementsAsync(discount.Id))
                .Single(r => r.DiscountRequirementRuleSystemName == Rule);
            var policy = JsonSerializer.Deserialize<Policy>(await settings.GetSettingByKeyAsync<string>($"MoodBox.PromotionRule.{rule.Id}"));
            var eligible = discount.DiscountType == DiscountType.AssignedToSkus
                ? (await products.GetProductsWithAppliedDiscountAsync(discount.Id, true)).Select(p => new { p.Sku, p.Name }).ToArray()
                : [];
            var value = discount.UsePercentage ? discount.DiscountPercentage : discount.DiscountAmount;
            var type = discount.UsePercentage ? "Percentage" : "Fixed";
            var active = discount.IsActive && (!discount.StartDateUtc.HasValue || discount.StartDateUtc <= timestamp)
                && (!discount.EndDateUtc.HasValue || discount.EndDateUtc >= timestamp);
            records.Add(new { ExportedUtc = timestamp, Code = code, Type = type, Value = value, discount.DiscountType,
                policy.MinimumSubtotal, policy.RegisteredOnly, policy.FirstOrderOnly, policy.Exclusive, policy.RequireEligibleProducts,
                Active = active, discount.StartDateUtc, discount.EndDateUtc, discount.DiscountLimitation,
                discount.LimitationTimes, EligibleProducts = eligible });
            rows.Add(string.Join(",", new object[] { timestamp.ToString("O"), code, type, value, policy.MinimumSubtotal,
                policy.RegisteredOnly, policy.FirstOrderOnly, policy.Exclusive, policy.RequireEligibleProducts, active, discount.StartDateUtc?.ToString("O"),
                discount.EndDateUtc?.ToString("O"), string.Join("|", eligible.Select(p => p.Sku)),
                string.Join("|", eligible.Select(p => p.Name)) }.Select(Csv)));
        }
        var directory = Path.Combine(root, "catalog-export");
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "promotions.json"), JsonSerializer.Serialize(records,
            new JsonSerializerOptions { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }));
        await File.WriteAllLinesAsync(Path.Combine(directory, "promotions.csv"), rows);
        Console.WriteLine("Promotion snapshots exported.");
    }
    private const string Rule = "DiscountRequirement.MoodBoxEligibility";
    private const string Shipping = "Shipping.MoodBoxDiscountedSubtotal";
    public static readonly string[] EligibleSkus = [
        "MB-AR-01", "MB-AR-02", "MB-AR-03", "MB-AR-04", "MB-AR-05",
        "MB-JR-01", "MB-JR-02", "MB-JR-03", "MB-JR-04", "MB-JR-05"
    ];

    public static async Task InstallAsync(IServiceProvider services)
    {
        var plugins = services.GetRequiredService<IPluginService>();
        foreach (var name in new[] { Rule, Shipping })
            if (await plugins.GetPluginDescriptorBySystemNameAsync<IPlugin>(name) == null)
                await plugins.PreparePluginToInstallAsync(name);
        await plugins.InstallPluginsAsync();
        Console.WriteLine("Local MoodBox promotion plugins installed. Restart the seeder before configuration.");
    }

    public static async Task ConfigureAsync(IServiceProvider services, string root)
    {
        var discounts = services.GetRequiredService<IDiscountService>();
        var products = services.GetRequiredService<IProductService>();
        var settings = services.GetRequiredService<ISettingService>();
        var localization = services.GetRequiredService<ILocalizationService>();
        var languages = services.GetRequiredService<ILanguageService>();
        var ar = (await languages.GetAllLanguagesAsync(true)).Single(x => x.LanguageCulture == "ar-JO");
        var resources = JsonSerializer.Deserialize<Dictionary<string,string>>(
            File.ReadAllText(Path.Combine(root, "CatalogSeeder/phase6-arabic.json")))!;
        await localization.AddOrUpdateLocaleResourceAsync(resources, ar.Id);
        foreach (var (key, value) in new[] {
            ("Ineligible","This offer is not available."), ("Registered","Sign in with a registered account to use this offer."),
            ("FirstOrder","This offer is for your first eligible order only."),
            ("Exclusive","Remove the other coupon before applying this offer."),
            ("Minimum","The eligible merchandise subtotal must be at least {0} JOD."),
            ("Heading","MoodBox offers"), ("Copy","Copy code"), ("Copied","Code copied"),
            ("CopyFailed","Select and copy the code."), ("WELCOME10","Welcome offer"),
            ("MOOD5","A little care"), ("SELFCARE15","Self-care selection"),
            ("Percent","{0}% off"), ("Fixed","{0} JOD off"),
            ("FirstCondition","For registered customers on their first eligible order."),
            ("MinimumCondition","Minimum merchandise subtotal {0} JOD."),
            ("ProductCondition","Selected products only."), ("ExclusiveCondition","Cannot be combined with another coupon."),
            ("ProductLabel","Eligible for SELFCARE15"), ("Products","Add an eligible product to use this offer.")
            ,("Remove","Remove coupon")
        })
            await localization.AddOrUpdateLocaleResourceAsync("MoodBox.Promo." + key, value, "en-US");

        foreach (var (code, type, percentage, amount, registered, first, minimum) in new[] {
            ("WELCOME10", DiscountType.AssignedToOrderSubTotal, true, 10m, true, true, 0m),
            ("MOOD5", DiscountType.AssignedToOrderSubTotal, false, 5m, false, false, 30m),
            ("SELFCARE15", DiscountType.AssignedToSkus, true, 15m, false, false, 0m)
        })
        {
            var matches = await discounts.GetAllDiscountsAsync(couponCode: code, showHidden: true, isActive: null);
            if (matches.Count > 1) throw new InvalidOperationException("Duplicate coupon " + code);
            var discount = matches.SingleOrDefault();
            if (discount == null)
            {
                discount = new Discount { Name = code, CouponCode = code, DiscountType = type,
                    RequiresCouponCode = true, IsActive = false };
                await discounts.InsertDiscountAsync(discount);
            }
            discount.Name = code; discount.DiscountType = type; discount.UsePercentage = percentage;
            discount.DiscountPercentage = percentage ? amount : 0;
            discount.DiscountAmount = percentage ? 0 : amount;
            discount.RequiresCouponCode = true; discount.CouponCode = code; discount.IsCumulative = false;
            discount.DiscountLimitation = first ? DiscountLimitationType.NTimesPerCustomer : DiscountLimitationType.Unlimited;
            discount.LimitationTimes = first ? 1 : 0;
            // Activate only after the requirement and product mappings exist.
            discount.IsActive = false;
            await discounts.UpdateDiscountAsync(discount);
            var requirements = await discounts.GetAllDiscountRequirementsAsync(discount.Id);
            var group = requirements.FirstOrDefault(r => r.IsGroup && !r.ParentId.HasValue);
            if (group == null)
            {
                group = new DiscountRequirement { DiscountId = discount.Id, IsGroup = true,
                    InteractionType = RequirementGroupInteractionType.And,
                    DiscountRequirementRuleSystemName = "MoodBox requirements" };
                await discounts.InsertDiscountRequirementAsync(group);
            }
            var rule = requirements.FirstOrDefault(r => r.DiscountRequirementRuleSystemName == Rule);
            if (rule == null)
            {
                rule = new DiscountRequirement { DiscountId = discount.Id, ParentId = group.Id,
                    DiscountRequirementRuleSystemName = Rule };
                await discounts.InsertDiscountRequirementAsync(rule);
            }
            await settings.SetSettingAsync($"MoodBox.PromotionRule.{rule.Id}", JsonSerializer.Serialize(new {
                RegisteredOnly = registered, FirstOrderOnly = first, MinimumSubtotal = minimum, Exclusive = true,
                RequireEligibleProducts = code == "SELFCARE15"
            }));
            if (code == "SELFCARE15")
            {
                foreach (var sku in EligibleSkus)
                {
                    var product = await products.GetProductBySkuAsync(sku)
                        ?? throw new InvalidOperationException("Missing SKU " + sku);
                    if (await products.GetDiscountAppliedToProductAsync(product.Id, discount.Id) == null)
                        await products.InsertDiscountProductMappingAsync(new DiscountProductMapping { EntityId = product.Id, DiscountId = discount.Id });
                }
            }
            discount.IsActive = true;
            await discounts.UpdateDiscountAsync(discount);
        }
        var cartSettings = await settings.LoadSettingAsync<ShoppingCartSettings>();
        cartSettings.ShowDiscountBox = true;
        await settings.SaveSettingAsync(cartSettings);
        var shippingSettings = await settings.LoadSettingAsync<ShippingSettings>();
        shippingSettings.ActiveShippingRateComputationMethodSystemNames = [Shipping];
        await settings.SaveSettingAsync(shippingSettings);
        Console.WriteLine("Configured three MoodBox promotions and discounted-subtotal shipping.");
    }
}
