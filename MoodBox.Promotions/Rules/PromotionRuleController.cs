using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Nop.Core.Domain.Discounts;
using Nop.Services.Configuration;
using Nop.Services.Discounts;
using Nop.Services.Security;
using Nop.Web.Framework;
using Nop.Web.Framework.Controllers;
using Nop.Web.Framework.Mvc.Filters;

namespace MoodBox.Promotions.Rules;

public class PromotionRuleModel : PromotionPolicy
{
    public int DiscountId { get; set; }
    public int RequirementId { get; set; }
}

[AuthorizeAdmin]
[Area(AreaNames.ADMIN)]
[AutoValidateAntiforgeryToken]
public class MoodBoxPromotionRuleController : BasePluginController
{
    private readonly IDiscountService _discounts;
    private readonly ISettingService _settings;
    public MoodBoxPromotionRuleController(IDiscountService discounts, ISettingService settings)
    {
        _discounts = discounts; _settings = settings;
    }

    [CheckPermission(StandardPermission.Promotions.DISCOUNTS_VIEW)]
    public async Task<IActionResult> Configure(int discountId, int? discountRequirementId)
    {
        if (await _discounts.GetDiscountByIdAsync(discountId) == null) return NotFound();
        var id = discountRequirementId ?? 0;
        var requirement = id == 0 ? null : await _discounts.GetDiscountRequirementByIdAsync(id);
        if (id != 0 && (requirement?.DiscountId != discountId ||
            requirement.DiscountRequirementRuleSystemName != PromotionRule.SystemName)) return NotFound();
        var json = await _settings.GetSettingByKeyAsync<string>(PromotionRule.SettingKey(id));
        var policy = string.IsNullOrEmpty(json) ? new PromotionPolicy() : JsonSerializer.Deserialize<PromotionPolicy>(json);
        return View("~/Plugins/DiscountRules.MoodBox/Views/Configure.cshtml", new PromotionRuleModel
        {
            DiscountId = discountId, RequirementId = id, RegisteredOnly = policy.RegisteredOnly,
            FirstOrderOnly = policy.FirstOrderOnly, MinimumSubtotal = policy.MinimumSubtotal, Exclusive = policy.Exclusive,
            RequireEligibleProducts = policy.RequireEligibleProducts
        });
    }

    [HttpPost]
    [CheckPermission(StandardPermission.Promotions.DISCOUNTS_CREATE_EDIT_DELETE)]
    public async Task<IActionResult> Configure(PromotionRuleModel model)
    {
        if (!ModelState.IsValid || model.MinimumSubtotal < 0 || await _discounts.GetDiscountByIdAsync(model.DiscountId) == null)
            return BadRequest();
        var requirement = model.RequirementId == 0 ? null : await _discounts.GetDiscountRequirementByIdAsync(model.RequirementId);
        if (model.RequirementId != 0 && (requirement?.DiscountId != model.DiscountId ||
            requirement.DiscountRequirementRuleSystemName != PromotionRule.SystemName)) return BadRequest();
        if (requirement == null)
        {
            requirement = new DiscountRequirement { DiscountId = model.DiscountId,
                DiscountRequirementRuleSystemName = PromotionRule.SystemName };
            await _discounts.InsertDiscountRequirementAsync(requirement);
        }
        var policy = new PromotionPolicy { RegisteredOnly = model.RegisteredOnly,
            FirstOrderOnly = model.FirstOrderOnly, MinimumSubtotal = model.MinimumSubtotal, Exclusive = model.Exclusive,
            RequireEligibleProducts = model.RequireEligibleProducts };
        await _settings.SetSettingAsync(PromotionRule.SettingKey(requirement.Id), JsonSerializer.Serialize(policy));
        return Json(new { NewRequirementId = requirement.Id });
    }
}
