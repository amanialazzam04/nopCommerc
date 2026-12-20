using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nop.Services.Catalog;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Nop.Services.Seo;
using Nop.Services.Topics;
using Nop.Core.Domain.Catalog;

public static class Phase7Knowledge
{
    public static async Task InstallAsync(IServiceProvider services)
    {
        var plugins = services.GetRequiredService<IPluginService>();
        foreach (var name in new[] { "Widgets.Jotform", "Misc.MoodBoxSelection" })
            if (await plugins.GetPluginDescriptorBySystemNameAsync<IPlugin>(name) == null)
                await plugins.PreparePluginToInstallAsync(name);
        await plugins.InstallPluginsAsync();
        Console.WriteLine("Local plugins installed. Jotform remains disabled without embed code.");
    }

    public static async Task ExportAsync(IServiceProvider services, string root)
    {
        var products = services.GetRequiredService<IProductService>();
        var categories = services.GetRequiredService<ICategoryService>();
        var tags = services.GetRequiredService<IProductTagService>();
        var languages = services.GetRequiredService<ILanguageService>();
        var loc = services.GetRequiredService<ILocalizationService>();
        var urls = services.GetRequiredService<IUrlRecordService>();
        var topics = services.GetRequiredService<ITopicService>();
        var ar = (await languages.GetAllLanguagesAsync(true)).Single(x => x.LanguageCulture == "ar-JO");
        var cats = (await categories.GetAllCategoriesAsync()).ToDictionary(x => x.Id);
        var all = await products.SearchProductsAsync(visibleIndividuallyOnly: true);
        static string Plain(string value) => WebUtility.HtmlDecode(Regex.Replace(value ?? "", "<[^>]+>", " ")).Trim();
        static string Csv(object value) => "\"" + (Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "").Replace("\"", "\"\"") + "\"";
        var records = new List<object>();
        var csv = new List<string> { "ProductId,SKU,NameEnglish,NameArabic,ShortDescriptionEnglish,ShortDescriptionArabic,FullDescriptionEnglish,FullDescriptionArabic,Category,Price,Currency,URL,Tags,StockQuantity,InStock" };
        var knowledge = new StringBuilder();
        var index = new StringBuilder("MoodBox public product index. Each line is one real product. Prices are JOD snapshots. Use the exact SKU, name, price and URL. Do not add the contents of a ready-made box as separate charges.\n");
        knowledge.AppendLine("MoodBox AI | Public catalog snapshot | " + DateTime.UtcNow.ToString("O"));
        knowledge.AppendLine("Prices in JOD. Stock, prices and promotions are snapshots. Confirm current details on the product page and in checkout.");
        foreach (var cat in cats.Values)
            knowledge.AppendLine($"Category: {cat.Name} / {await loc.GetLocalizedAsync(cat, x => x.Name, ar.Id)}");
        foreach (var p in all.OrderBy(x => x.Sku))
        {
            var nameAr = await loc.GetLocalizedAsync(p, x => x.Name, ar.Id);
            var shortAr = Plain(await loc.GetLocalizedAsync(p, x => x.ShortDescription, ar.Id));
            var fullAr = Plain(await loc.GetLocalizedAsync(p, x => x.FullDescription, ar.Id));
            var category = (await categories.GetProductCategoriesByProductIdAsync(p.Id))
                .Where(x => cats.ContainsKey(x.CategoryId)).Select(x => cats[x.CategoryId].Name).ToArray();
            var tagNames = (await tags.GetAllProductTagsByProductIdAsync(p.Id)).Select(x => x.Name).ToArray();
            var slug = await urls.GetActiveSlugAsync(p.Id, nameof(Product), 0);
            var url = "http://localhost:5188/" + slug;
            var available = p.Published && !p.Deleted && (p.ManageInventoryMethod != ManageInventoryMethod.ManageStock || p.StockQuantity > 0 || p.BackorderMode != BackorderMode.NoBackorders);
            var row = new { productId = p.Id, sku = p.Sku, nameEnglish = p.Name, nameArabic = nameAr,
                shortDescriptionEnglish = Plain(p.ShortDescription), shortDescriptionArabic = shortAr,
                fullDescriptionEnglish = Plain(p.FullDescription), fullDescriptionArabic = fullAr,
                category = string.Join("; ", category), price = p.Price, currency = "JOD", url,
                tags = tagNames, stockQuantity = p.StockQuantity, inStock = available };
            records.Add(row);
            index.AppendLine($"{p.Sku} | {p.Name} | {nameAr} | {row.category} | {p.Price:0.000} JOD | {url} | In stock: {available}");
            csv.Add(string.Join(",", new object[] { p.Id, p.Sku, p.Name, nameAr, row.shortDescriptionEnglish, shortAr,
                row.fullDescriptionEnglish, fullAr, row.category, p.Price, "JOD", url, string.Join("; ", tagNames), p.StockQuantity, available }.Select(Csv)));
            knowledge.AppendLine($"\n{p.Sku} | ID {p.Id} | {p.Name} / {nameAr}");
            knowledge.AppendLine($"Category: {row.category}; Tags: {string.Join(", ", tagNames)}; Price: {p.Price:0.000} JOD; In stock: {available}");
            knowledge.AppendLine($"URL: {url}\n{row.fullDescriptionEnglish}\n{fullAr}");
        }
        var dir = Path.Combine(root, "catalog-export");
        await File.WriteAllTextAsync(Path.Combine(dir, "catalog.json"), JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true }));
        await File.WriteAllLinesAsync(Path.Combine(dir, "catalog.csv"), csv);
        await Phase6Setup.ExportAsync(services, root);
        knowledge.AppendLine("\nPromotions are conditional and cannot be combined. Check the current rules at checkout.");
        knowledge.AppendLine("Jordan delivery: Irbid 2 JOD, Amman 3 JOD, other governorates 4 JOD. Free at 50 JOD merchandise subtotal after applicable discounts, excluding tax. Cash on delivery only. No external carrier is connected.");
        knowledge.AppendLine("التوصيل داخل الأردن: إربد 2 دينار، عمّان 3 دنانير، وباقي المحافظات 4 دنانير. الشحن مجاني عند بلوغ مجموع المنتجات بعد الخصم وقبل الضريبة 50 ديناراً. الدفع عند الاستلام فقط.");
        knowledge.AppendLine(await File.ReadAllTextAsync(Path.Combine(dir, "promotions.json")));
        foreach (var slug in new[] { "moodbox-about", "moodbox-faq", "moodbox-shipping", "moodbox-returns", "moodbox-terms" })
        {
            var topic = await topics.GetTopicBySystemNameAsync("MoodBox-" + slug);
            if (topic == null || !topic.Published) continue;
            knowledge.AppendLine($"\n{topic.Title} | {slug}\n{Plain(topic.Body)}\n{Plain(await loc.GetLocalizedAsync(topic, x => x.Body, ar.Id))}");
        }
        await File.WriteAllTextAsync(Path.Combine(dir, "jotform-public-knowledge.txt"), knowledge.ToString(), Encoding.UTF8);
        await File.WriteAllTextAsync(Path.Combine(dir, "jotform-public-product-index.txt"), index.ToString(), Encoding.UTF8);
        Console.WriteLine($"Refreshed public snapshots for {records.Count} products. No data uploaded.");
    }
}
