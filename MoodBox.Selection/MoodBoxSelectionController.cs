using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Services.Catalog;
using Nop.Services.Localization;
using Nop.Services.Media;
using Nop.Services.Seo;

namespace MoodBox.Selection;

public class SelectionItem
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Sku { get; set; }
    public string Category { get; set; }
    public string CategoryKey { get; set; }
    public string Slug { get; set; }
    public string Picture { get; set; }
    public decimal Price { get; set; }
}

public class SelectionModel
{
    public bool Arabic { get; set; }
    public string Budget { get; set; }
    public int[] SelectedIds { get; set; } = [];
    public IList<SelectionItem> Products { get; set; } = [];
    public decimal? Total { get; set; }
    public decimal? Remaining { get; set; }
    public string Error { get; set; }
    public bool Suggested { get; set; }
    public string Recipient { get; set; }
    public string Occasion { get; set; }
    public string Preference { get; set; }
}

// This is a deterministic local selection tool. It does not call an AI service.
public class MoodBoxSelectionController : Controller
{
    private readonly IProductService _products;
    private readonly ICategoryService _categories;
    private readonly IPriceCalculationService _prices;
    private readonly IPictureService _pictures;
    private readonly IUrlRecordService _urls;
    private readonly ILocalizationService _localization;
    private readonly IWorkContext _work;
    private readonly IStoreContext _store;

    public MoodBoxSelectionController(IProductService products, ICategoryService categories,
        IPriceCalculationService prices, IPictureService pictures, IUrlRecordService urls,
        ILocalizationService localization, IWorkContext work, IStoreContext store)
    {
        _products = products; _categories = categories; _prices = prices; _pictures = pictures;
        _urls = urls; _localization = localization; _work = work; _store = store;
    }

    private static bool Available(Product p, DateTime now) =>
        p != null && p.Published && !p.Deleted && p.VisibleIndividually &&
        p.ProductType == ProductType.SimpleProduct && !p.CustomerEntersPrice &&
        (!p.AvailableStartDateTimeUtc.HasValue || p.AvailableStartDateTimeUtc <= now) &&
        (!p.AvailableEndDateTimeUtc.HasValue || p.AvailableEndDateTimeUtc >= now) &&
        (p.ManageInventoryMethod != ManageInventoryMethod.ManageStock || p.StockQuantity > 0);

    private async Task<SelectionModel> PrepareAsync()
    {
        var language = await _work.GetWorkingLanguageAsync();
        var store = await _store.GetCurrentStoreAsync();
        var customer = await _work.GetCurrentCustomerAsync();
        var model = new SelectionModel { Arabic = language.Rtl };
        var cats = (await _categories.GetAllCategoriesAsync(store.Id)).ToDictionary(x => x.Id);
        foreach (var p in await _products.SearchProductsAsync(storeId: store.Id, visibleIndividuallyOnly: true))
        {
            if (!Available(p, DateTime.UtcNow)) continue;
            var price = (await _prices.GetFinalPriceAsync(p, customer, store, includeDiscounts: false)).finalPrice;
            var category = (await _categories.GetProductCategoriesByProductIdAsync(p.Id))
                .FirstOrDefault(c => cats.ContainsKey(c.CategoryId));
            var picture = (await _products.GetProductPicturesByProductIdAsync(p.Id)).FirstOrDefault();
            model.Products.Add(new SelectionItem { Id = p.Id, Sku = p.Sku,
                CategoryKey = category == null ? "" : cats[category.CategoryId].Name,
                Name = await _localization.GetLocalizedAsync(p, x => x.Name, language.Id),
                Category = category == null ? "" : await _localization.GetLocalizedAsync(cats[category.CategoryId], x => x.Name, language.Id),
                Slug = await _urls.GetActiveSlugAsync(p.Id, nameof(Product), 0),
                Picture = await _pictures.GetPictureUrlAsync(picture?.PictureId ?? 0, 320), Price = price });
        }
        return model;
    }

    [HttpGet]
    public async Task<IActionResult> Index() => View("~/Themes/MoodBox/Views/MoodBoxSelection/Index.cshtml", await PrepareAsync());

    // Resolve an Arabic punctuation suffix added by the external chat renderer.
    [HttpGet]
    public async Task<IActionResult> ChatProductLink(string slug)
    {
        // Some chat renderers leave Markdown emphasis before the punctuation.
        slug = slug?.TrimEnd('*');
        if (string.IsNullOrEmpty(slug) ||
            !System.Text.RegularExpressions.Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            return NotFound();

        var record = await _urls.GetBySlugAsync(slug);
        if (record == null || !record.IsActive || record.EntityName != nameof(Product))
            return NotFound();

        var product = await _products.GetProductByIdAsync(record.EntityId);
        if (product == null || product.Deleted || !product.Published)
            return NotFound();

        return LocalRedirect("/" + slug);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(string budget, int[] selectedIds)
    {
        var model = await PrepareAsync();
        model.Budget = budget;
        model.SelectedIds = selectedIds ?? [];
        string L(string en, string ar) => model.Arabic ? ar : en;
        if (!decimal.TryParse(budget, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var limit))
            model.Error = L("Enter a positive budget in JOD.", "أدخل ميزانية موجبة بالدينار.");
        else
        {
            var result = SelectionBudget.Evaluate(limit, model.SelectedIds,
                model.Products.ToDictionary(p => p.Id, p => p.Price));
            switch (result.Status)
            {
                case SelectionStatus.InvalidBudget:
                    model.Error = L("Enter a positive budget in JOD.", "أدخل ميزانية موجبة بالدينار.");
                    break;
                case SelectionStatus.Empty:
                case SelectionStatus.InvalidProducts:
                    model.Error = L("Choose distinct available products from the list.", "اختر منتجات متاحة وغير مكررة من القائمة.");
                    break;
                case SelectionStatus.OverBudget:
                    model.Total = result.Total;
                    model.Remaining = result.Remaining;
                    model.Error = L("Your selection exceeds the budget.", "تتجاوز التشكيلة الميزانية.");
                    break;
                case SelectionStatus.Valid:
                    model.Total = result.Total;
                    model.Remaining = result.Remaining;
                    break;
            }
        }
        return View("~/Themes/MoodBox/Views/MoodBoxSelection/Index.cshtml", model);
    }

    // Rules-based suggestions use current store prices and availability. No AI or cart mutation.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Suggest(string budget, string recipient, string occasion, string preference)
    {
        var model = await PrepareAsync();
        model.Budget = budget;
        string L(string en, string ar) => model.Arabic ? ar : en;
        var categories = new[] { "Relaxation & Aromatherapy", "Journaling & Mindfulness", "Sleep & Comfort", "Self-Care Gift Boxes" };
        var recipients = new[] { "self", "friend", "colleague" };
        var occasions = new[] { "everyday", "thanks", "birthday" };
        if (!decimal.TryParse(budget, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var limit)
            || limit <= 0 || limit > 100000 || !recipients.Contains(recipient)
            || !occasions.Contains(occasion) || !(string.IsNullOrEmpty(preference) || categories.Contains(preference)))
            model.Error = L("Choose valid preferences and a positive budget.", "اختر تفضيلات صحيحة وميزانية موجبة.");
        else
        {
            model.Recipient = recipient; model.Occasion = occasion; model.Preference = preference;
            var favored = occasion == "thanks" || recipient == "colleague" ? categories[1]
                : occasion == "birthday" || recipient == "friend" ? categories[3] : categories[0];
            var chosen = new List<SelectionItem>();
            var remaining = limit;
            while (chosen.Count < 3)
            {
                var next = model.Products.Where(p => p.Price > 0 && p.Price <= remaining && !chosen.Contains(p))
                    .OrderByDescending(p => !string.IsNullOrEmpty(preference) && p.CategoryKey == preference)
                    .ThenByDescending(p => !chosen.Any(c => c.CategoryKey == p.CategoryKey))
                    .ThenByDescending(p => p.CategoryKey == favored)
                    .ThenBy(p => p.Price).ThenBy(p => p.Sku).FirstOrDefault();
                if (next == null) break;
                chosen.Add(next); remaining -= next.Price;
            }
            if (chosen.Count == 0)
                model.Error = L("No available product fits this budget.", "لا يوجد منتج متاح ضمن هذه الميزانية.");
            else
            {
                model.SelectedIds = chosen.Select(p => p.Id).ToArray();
                model.Total = limit - remaining; model.Remaining = remaining; model.Suggested = true;
            }
        }
        return View("~/Themes/MoodBox/Views/MoodBoxSelection/Index.cshtml", model);
    }
}
