using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Nop.Web.Framework.Mvc.Routing;

namespace MoodBox.Selection;

public class RouteProvider : IRouteProvider
{
    public int Priority => 10;
    public void RegisterRoutes(IEndpointRouteBuilder routes)
    {
        // Chat renderers may append Arabic punctuation or Markdown emphasis.
        routes.MapControllerRoute("MoodBox.Selection.ChatProductLink", "{slug}،",
            new { controller = "MoodBoxSelection", action = "ChatProductLink" });
        routes.MapControllerRoute("MoodBox.Selection.ChatProductSemicolon", "{slug}؛",
            new { controller = "MoodBoxSelection", action = "ChatProductLink" });
        routes.MapControllerRoute("MoodBox.Selection.ChatProductEmphasis", "{slug}**؛",
            new { controller = "MoodBoxSelection", action = "ChatProductLink" });
        routes.MapControllerRoute("MoodBox.Selection.Suggest", "build-your-moodbox/suggest",
            new { controller = "MoodBoxSelection", action = "Suggest" });
        routes.MapControllerRoute("MoodBox.Selection", "build-your-moodbox",
            new { controller = "MoodBoxSelection", action = "Index" });
    }
}
