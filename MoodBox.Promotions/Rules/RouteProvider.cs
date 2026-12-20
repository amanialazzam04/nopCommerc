using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Nop.Web.Framework;
using Nop.Web.Framework.Mvc.Routing;

namespace MoodBox.Promotions.Rules;

public class RouteProvider : IRouteProvider
{
    public int Priority => 0;
    public void RegisterRoutes(IEndpointRouteBuilder routes) =>
        routes.MapControllerRoute(PromotionRule.RouteName, "Admin/MoodBoxPromotionRule/Configure",
            new { controller = "MoodBoxPromotionRule", action = "Configure", area = AreaNames.ADMIN });
}
