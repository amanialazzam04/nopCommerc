using System.Text.Json;
using Nop.Core.Domain.Topics;
using Nop.Services.Topics;
using Nop.Services.Localization;
using Nop.Services.Seo;
using Nop.Services.Catalog;
using Nop.Core.Domain.Catalog;

public static class Phase4Content
{
    private record Page(string Slug, string Title, string ArabicTitle, string Body, string ArabicBody);

    public static async Task ApplyAsync(IServiceProvider services, string root)
    {
        var topics = services.GetRequiredService<ITopicService>();
        var localized = services.GetRequiredService<ILocalizedEntityService>();
        var languages = services.GetRequiredService<ILanguageService>();
        var resources = services.GetRequiredService<ILocalizationService>();
        var urls = services.GetRequiredService<IUrlRecordService>();
        var arabic = (await languages.GetAllLanguagesAsync(true)).First(x => x.LanguageCulture == "ar-JO");
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var pages = JsonSerializer.Deserialize<List<Page>>(File.ReadAllText(Path.Combine(root, "CatalogSeeder/phase4-pages.json")), options);
        foreach (var page in pages)
        {
            var systemName = "MoodBox-" + page.Slug;
            var topic = await topics.GetTopicBySystemNameAsync(systemName);
            if (topic == null)
            {
                topic = new Topic { SystemName = systemName, Published = true, IncludeInSitemap = true };
                topic.Title = page.Title;
                topic.Body = page.Body;
                topic.MetaTitle = page.Title + " | MoodBox";
                await topics.InsertTopicAsync(topic);
            }
            else
            {
                topic.Title = page.Title;
                topic.Body = page.Body;
                topic.MetaTitle = page.Title + " | MoodBox";
                topic.Published = true;
                await topics.UpdateTopicAsync(topic);
            }
            var existing = await urls.GetBySlugAsync(page.Slug);
            if (existing != null && (existing.EntityId != topic.Id || existing.EntityName != "Topic"))
                throw new InvalidOperationException("Topic slug is already in use: " + page.Slug);
            await urls.SaveSlugAsync(topic, page.Slug, 0);
            await localized.SaveLocalizedValueAsync(topic, x => x.Title, page.ArabicTitle, arabic.Id);
            await localized.SaveLocalizedValueAsync(topic, x => x.Body, page.ArabicBody, arabic.Id);
            await localized.SaveLocalizedValueAsync(topic, x => x.MetaTitle, page.ArabicTitle + " | MoodBox", arabic.Id);
            Console.WriteLine("Updated " + page.Slug);
        }
        // Link existing products through the native related-product service.
        // Preserve any relationships already curated by the store owner.
        var products = services.GetRequiredService<IProductService>();
        foreach (var prefix in new[] { "AR", "JR", "SL", "GB" })
        {
            var group = new List<Product>();
            for (var n = 1; n <= 15; n++)
                group.Add(await products.GetProductBySkuAsync($"MB-{prefix}-{n:00}")
                    ?? throw new InvalidOperationException("Missing planned product"));
            for (var n = 0; n < group.Count; n++)
            {
                var existing = await products.GetRelatedProductsByProductId1Async(group[n].Id, true);
                if (existing.Count != 0) continue;
                for (var offset = 1; offset <= 3; offset++)
                    await products.InsertRelatedProductAsync(new RelatedProduct
                    {
                        ProductId1 = group[n].Id,
                        ProductId2 = group[(n + offset) % group.Count].Id,
                        DisplayOrder = offset
                    });
            }
        }
        // The native registration form links to the platform's PrivacyInfo topic.
        var privacy = await topics.GetTopicBySystemNameAsync("PrivacyInfo");
        var privacyPage = pages.Single(x => x.Slug == "moodbox-privacy");
        if (privacy != null)
        {
            privacy.Title = privacyPage.Title;
            privacy.Body = privacyPage.Body;
            await topics.UpdateTopicAsync(privacy);
            await localized.SaveLocalizedValueAsync(privacy, x => x.Title, privacyPage.ArabicTitle, arabic.Id);
            await localized.SaveLocalizedValueAsync(privacy, x => x.Body, privacyPage.ArabicBody, arabic.Id);
        }
        var contact = await topics.GetTopicBySystemNameAsync("ContactUs");
        if (contact != null)
        {
            contact.Title = "";
            contact.Body = "<p>Have a question about a product or gift? Use the form below to send us your enquiry.</p>";
            await topics.UpdateTopicAsync(contact);
            await localized.SaveLocalizedValueAsync(contact, x => x.Title, "", arabic.Id);
            await localized.SaveLocalizedValueAsync(contact, x => x.Body,
                "<p>لديك سؤال عن منتج أو هدية؟ استخدم النموذج أدناه لإرسال استفسارك.</p>", arabic.Id);
        }
        var loginInfo = await topics.GetTopicBySystemNameAsync("LoginRegistrationInfo");
        if (loginInfo != null)
        {
            loginInfo.Title = "";
            loginInfo.Body = "<p>Create an account to save your details and view your order history.</p>";
            await topics.UpdateTopicAsync(loginInfo);
            await localized.SaveLocalizedValueAsync(loginInfo, x => x.Title, "", arabic.Id);
            await localized.SaveLocalizedValueAsync(loginInfo, x => x.Body,
                "<p>أنشئ حساباً لحفظ بياناتك والاطلاع على سجل طلباتك.</p>", arabic.Id);
        }
        var labels = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(root, "CatalogSeeder/phase4-arabic.json")));
        await resources.AddOrUpdateLocaleResourceAsync(labels, arabic.Id);
        var english = (await languages.GetAllLanguagesAsync(true)).First(x => x.LanguageCulture == "en-US");
        var englishLabels = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(root, "CatalogSeeder/phase4-english.json")));
        await resources.AddOrUpdateLocaleResourceAsync(englishLabels, english.Id);
    }
}
