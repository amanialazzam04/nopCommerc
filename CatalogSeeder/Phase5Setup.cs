using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Core.Domain.Shipping;
using Nop.Plugin.Payments.CheckMoneyOrder;
using Nop.Plugin.Shipping.FixedByWeightByTotal;
using Nop.Plugin.Shipping.FixedByWeightByTotal.Domain;
using Nop.Plugin.Shipping.FixedByWeightByTotal.Services;
using Nop.Services.Configuration;
using Nop.Services.Customers;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Services.Payments;
using Nop.Services.Plugins;
using Nop.Services.Shipping;
using Nop.Services.ScheduleTasks;
using Nop.Services.Topics;
using Nop.Services.Catalog;

public static class Phase5Setup
{
    public static async Task VerifyRatesAsync(IServiceProvider services)
    {
        var countries = services.GetRequiredService<ICountryService>();
        var states = services.GetRequiredService<IStateProvinceService>();
        var customers = services.GetRequiredService<ICustomerService>();
        var products = services.GetRequiredService<IProductService>();
        var plugins = services.GetRequiredService<IPluginService>();
        var method = (await plugins.GetPluginsAsync<IShippingRateComputationMethod>())
            .Single(x => x.PluginDescriptor.SystemName == "Shipping.FixedByWeightByTotal");
        var jordan = await countries.GetCountryByTwoLetterIsoCodeAsync("JO");
        var customer = await customers.InsertGuestCustomerAsync();
        var product = await products.GetProductBySkuAsync("MB-AR-02") ?? throw new InvalidOperationException("Test product missing");
        foreach (var (code, quantity, expected) in new[] {
            ("IRB",1,2m), ("AMM",1,3m), ("ZRQ",1,4m), ("ZRQ",4,4m), ("ZRQ",5,0m)
        })
        {
            var state = await states.GetStateProvinceByAbbreviationAsync(code, jordan.Id);
            var item = new ShoppingCartItem { ProductId = product.Id, CustomerId = customer.Id,
                StoreId = 1, Quantity = quantity, ShoppingCartTypeId = 1 };
            var request = new GetShippingOptionRequest { Customer = customer, StoreId = 1,
                ShippingAddress = new Address { CountryId = jordan.Id, StateProvinceId = state.Id } };
            request.Items.Add(new GetShippingOptionRequest.PackageItem(item, product));
            var response = await method.GetShippingOptionsAsync(request);
            var actual = response.ShippingOptions.Single().Rate;
            Console.WriteLine($"{code} qty {quantity}: {actual} JOD");
            if (actual != expected) throw new InvalidOperationException("Unexpected shipping rate");
        }
    }
    public static async Task CreateDemoCustomersAsync(IServiceProvider services)
    {
        var customers = services.GetRequiredService<ICustomerService>();
        var registration = services.GetRequiredService<ICustomerRegistrationService>();
        foreach (var label in new[] { "a", "b" })
        {
            var email = $"phase5-demo-{label}@moodbox.local";
            if (await customers.GetCustomerByEmailAsync(email) != null) continue;
            var password = Environment.GetEnvironmentVariable($"MOODBOX_DEMO_{label.ToUpperInvariant()}");
            if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("Missing private demo password");
            var customer = await customers.InsertGuestCustomerAsync();
            var result = await registration.RegisterCustomerAsync(new CustomerRegistrationRequest(customer,
                email, email, password, PasswordFormat.Hashed, 1, true));
            if (!result.Success) throw new InvalidOperationException("Demo registration failed");
            Console.WriteLine("Created demonstration customer " + label);
        }
    }

    public static async Task InstallAsync(IServiceProvider services)
    {
        var plugins = services.GetRequiredService<IPluginService>();
        foreach (var name in new[] { "Shipping.FixedByWeightByTotal", "Payments.CheckMoneyOrder" })
        {
            var installed = await plugins.GetPluginDescriptorBySystemNameAsync<IPlugin>(name);
            if (installed == null) await plugins.PreparePluginToInstallAsync(name);
        }
        await plugins.InstallPluginsAsync();
        Console.WriteLine("Requested installation of the two local plugins. Restart the seeder before configuration.");
    }

    public static async Task ConfigureAsync(IServiceProvider services)
    {
        var settings = services.GetRequiredService<ISettingService>();
        var localization = services.GetRequiredService<ILocalizationService>();
        var languages = services.GetRequiredService<ILanguageService>();
        var localized = services.GetRequiredService<ILocalizedEntityService>();
        var ar = (await languages.GetAllLanguagesAsync(true)).First(x => x.LanguageCulture == "ar-JO");
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        var translations = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(
            File.ReadAllText(Path.Combine(root, "CatalogSeeder/phase5-arabic.json")))!;
        await localization.AddOrUpdateLocaleResourceAsync(translations, ar.Id);
        await localization.AddOrUpdateLocaleResourceAsync("MoodBox.CartEmptyText", "Explore the collections and add something to your daily ritual.", "en-US");
        await localization.AddOrUpdateLocaleResourceAsync("MoodBox.CartEmptyText", "استكشف المجموعات وأضف ما يناسب روتينك اليومي.", "ar-JO");
        var en = (await languages.GetAllLanguagesAsync(true)).First(x => x.LanguageCulture == "en-US");
        var countries = services.GetRequiredService<ICountryService>();
        var states = services.GetRequiredService<IStateProvinceService>();
        var jordan = await countries.GetCountryByTwoLetterIsoCodeAsync("JO")
            ?? throw new InvalidOperationException("Jordan is missing");
        foreach (var country in await countries.GetAllCountriesAsync(showHidden: true))
        {
            var allow = country.Id == jordan.Id;
            if (country.AllowsShipping != allow)
            {
                country.AllowsShipping = allow;
                await countries.UpdateCountryAsync(country);
            }
        }
        await localized.SaveLocalizedValueAsync(jordan, x => x.Name, "الأردن", ar.Id);
        var governorates = new (string Name, string Arabic, string Code)[] {
            ("Amman","عمّان","AMM"), ("Irbid","إربد","IRB"), ("Ajloun","عجلون","AJL"),
            ("Aqaba","العقبة","AQB"), ("Balqa","البلقاء","BLQ"), ("Jerash","جرش","JRS"),
            ("Karak","الكرك","KRK"), ("Ma'an","معان","MAN"), ("Madaba","مادبا","MDB"),
            ("Mafraq","المفرق","MFQ"), ("Tafilah","الطفيلة","TFL"), ("Zarqa","الزرقاء","ZRQ")
        };
        var stateIds = new Dictionary<string,int>();
        foreach (var (name, arabic, code) in governorates)
        {
            var state = await states.GetStateProvinceByAbbreviationAsync(code, jordan.Id);
            if (state == null)
            {
                state = new StateProvince { CountryId = jordan.Id, Name = name, Abbreviation = code,
                    Published = true, DisplayOrder = stateIds.Count };
                await states.InsertStateProvinceAsync(state);
            }
            stateIds[name] = state.Id;
            await localized.SaveLocalizedValueAsync(state, x => x.Name, arabic, ar.Id);
        }
        var methods = services.GetRequiredService<IShippingMethodsService>();
        var method = (await methods.GetAllShippingMethodsAsync()).FirstOrDefault(x => x.Name == "MoodBox Jordan delivery");
        if (method == null)
        {
            method = new ShippingMethod { Name = "MoodBox Jordan delivery", Description = "Demonstration delivery within Jordan." };
            await methods.InsertShippingMethodAsync(method);
        }
        await localized.SaveLocalizedValueAsync(method, x => x.Name, "توصيل مودبوكس داخل الأردن", ar.Id);
        await localized.SaveLocalizedValueAsync(method, x => x.Description, "توصيل تجريبي داخل الأردن.", ar.Id);
        var rateService = services.GetRequiredService<IShippingByWeightByTotalService>();
        var existing = await rateService.FindRecordsAsync(method.Id, 0, 0, 0, 0, null, null, null, 0, int.MaxValue);
        foreach (var (stateId, from, to, rate) in new (int,decimal,decimal,decimal)[] {
            (0,0,49.999m,4), (0,50,999999999,0),
            (stateIds["Irbid"],0,49.999m,2), (stateIds["Amman"],0,49.999m,3)
        })
        {
            var record = existing.FirstOrDefault(x => x.CountryId == jordan.Id && x.StateProvinceId == stateId &&
                x.StoreId == 0 && x.WarehouseId == 0 && string.IsNullOrEmpty(x.Zip) && x.OrderSubtotalFrom == from)
                ?? new ShippingByWeightByTotalRecord();
            record.ShippingMethodId = method.Id;
            record.CountryId = jordan.Id;
            record.StateProvinceId = stateId;
            record.WeightFrom = 0; record.WeightTo = 999999999;
            record.OrderSubtotalFrom = from; record.OrderSubtotalTo = to;
            record.AdditionalFixedCost = rate; record.PercentageRateOfSubtotal = 0; record.RatePerWeightUnit = 0;
            if (record.Id == 0) await rateService.InsertShippingByWeightRecordAsync(record);
            else await rateService.UpdateShippingByWeightRecordAsync(record);
        }
        var shipping = await settings.LoadSettingAsync<FixedByWeightByTotalSettings>();
        shipping.ShippingByWeightByTotalEnabled = true;
        shipping.LimitMethodsToCreated = true;
        await settings.SaveSettingAsync(shipping);
        var shippingSettings = await settings.LoadSettingAsync<ShippingSettings>();
        shippingSettings.FreeShippingOverXEnabled = false;
        shippingSettings.ActiveShippingRateComputationMethodSystemNames = new List<string> { "Shipping.FixedByWeightByTotal" };
        shippingSettings.AllowPickupInStore = false;
        shippingSettings.BypassShippingMethodSelectionIfOnlyOne = false;
        await settings.SaveSettingAsync(shippingSettings);
        var address = await settings.LoadSettingAsync<AddressSettings>();
        address.CountryEnabled = true; address.StateProvinceEnabled = true;
        address.DefaultCountryId = jordan.Id;
        address.CityEnabled = true; address.CityRequired = true;
        address.StreetAddressEnabled = true; address.StreetAddressRequired = true;
        await settings.SaveSettingAsync(address);
        var orderSettings = await settings.LoadSettingAsync<OrderSettings>();
        orderSettings.OnePageCheckoutEnabled = false;
        orderSettings.MinimumOrderPlacementInterval = 1;
        await settings.SaveSettingAsync(orderSettings);
        var cartSettings = await settings.LoadSettingAsync<ShoppingCartSettings>();
        cartSettings.ShowDiscountBox = false;
        cartSettings.ShowGiftCardBox = false;
        await settings.SaveSettingAsync(cartSettings);
        var rewards = await settings.LoadSettingAsync<RewardPointsSettings>();
        rewards.Enabled = false;
        await settings.SaveSettingAsync(rewards);
        var topics = services.GetRequiredService<ITopicService>();
        var shippingTopic = await topics.GetTopicBySystemNameAsync("MoodBox-moodbox-shipping");
        if (shippingTopic != null)
        {
            shippingTopic.Body = "<p>Demonstration delivery is available within Jordan. Shipping is 2 JOD in Irbid, 3 JOD in Amman and 4 JOD in other governorates.</p><p>Eligible orders with a shippable subtotal of 50 JOD or more receive free shipping. Cash on delivery is available for this demonstration. No carrier or delivery schedule is connected.</p><p>Contact MoodBox for questions about returns.</p>";
            await topics.UpdateTopicAsync(shippingTopic);
            await localized.SaveLocalizedValueAsync(shippingTopic, x => x.Body,
                "<p>يتوفر التوصيل التجريبي داخل الأردن. رسوم الشحن ديناران في إربد و3 دنانير في عمّان و4 دنانير في باقي المحافظات.</p><p>الشحن مجاني للطلبات المؤهلة التي تبلغ قيمة منتجاتها القابلة للشحن 50 ديناراً أو أكثر. يتوفر الدفع نقداً عند الاستلام في هذه التجربة. لا يوجد ربط بشركة شحن أو جدول تسليم.</p><p>تواصل مع مودبوكس للاستفسار عن الإرجاع.</p>", ar.Id);
        }
        var payment = await settings.LoadSettingAsync<CheckMoneyOrderPaymentSettings>();
        payment.DescriptionText = "<p>Pay in cash on delivery. This demonstration does not collect payment online.</p>";
        payment.AdditionalFee = 0; payment.AdditionalFeePercentage = false; payment.ShippableProductRequired = true;
        await settings.SaveSettingAsync(payment);
        var paymentSettings = await settings.LoadSettingAsync<PaymentSettings>();
        paymentSettings.ActivePaymentMethodSystemNames = new List<string> { "Payments.CheckMoneyOrder" };
        paymentSettings.BypassPaymentMethodSelectionIfOnlyOne = false;
        paymentSettings.ShowPaymentMethodDescriptions = true;
        await settings.SaveSettingAsync(paymentSettings);
        await localization.SaveLocalizedSettingAsync(payment, x => x.DescriptionText, ar.Id,
            "<p>ادفع نقداً عند الاستلام. لا تجمع هذه التجربة أي دفعات عبر الإنترنت.</p>");
        var plugins = services.GetRequiredService<IPluginService>();
        var cod = (await plugins.GetPluginsAsync<IPaymentMethod>()).Single(x => x.PluginDescriptor.SystemName == "Payments.CheckMoneyOrder");
        await localization.SaveLocalizedFriendlyNameAsync(cod, en.Id, "Cash on Delivery");
        await localization.SaveLocalizedFriendlyNameAsync(cod, ar.Id, "الدفع عند الاستلام");
        await localization.AddOrUpdateLocaleResourceAsync("Plugins.Payment.CheckMoneyOrder.PaymentMethodDescription",
            "Pay in cash when the order is delivered.", "en-US");
        await localization.AddOrUpdateLocaleResourceAsync("Plugins.Payment.CheckMoneyOrder.PaymentMethodDescription",
            "ادفع نقداً عند استلام الطلب.", "ar-JO");
        var messages = services.GetRequiredService<IMessageTemplateService>();
        // Keep test notifications in the local queue until SMTP is deliberately configured.
        var tasks = services.GetRequiredService<IScheduleTaskService>();
        foreach (var task in await tasks.GetAllTasksAsync())
            if (task.Type.StartsWith("Nop.Services.Messages.QueuedMessagesSendTask,", StringComparison.Ordinal) && task.Enabled)
            {
                task.Enabled = false;
                await tasks.UpdateTaskAsync(task);
            }
        foreach (var (name, enText, arText) in new[] {
            ("OrderPlaced.CustomerNotification","We received your order.","استلمنا طلبك."),
            ("ShipmentSent.CustomerNotification","Your shipment has been sent.","تم إرسال شحنتك."),
            ("ShipmentDelivered.CustomerNotification","Your shipment was marked delivered.","تم تسجيل تسليم شحنتك.")
        })
        {
            foreach (var template in await messages.GetMessageTemplatesByNameAsync(name))
            {
                template.Subject = "MoodBox | %Order.OrderNumber%";
                template.Body = $"<p>{enText}</p><p>Order %Order.OrderNumber%</p><p>%Order.OrderURLForCustomer%</p><p>MoodBox</p>";
                await messages.UpdateMessageTemplateAsync(template);
                await localized.SaveLocalizedValueAsync(template, x => x.Subject, "مودبوكس | %Order.OrderNumber%", ar.Id);
                await localized.SaveLocalizedValueAsync(template, x => x.Body,
                    $"<p>{arText}</p><p>الطلب %Order.OrderNumber%</p><p>%Order.OrderURLForCustomer%</p><p>مودبوكس</p>", ar.Id);
            }
        }
        Console.WriteLine("Configured Jordan rates, offline payment, checkout and customer notification templates.");
    }
}
