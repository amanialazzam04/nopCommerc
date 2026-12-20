using Microsoft.Data.SqlClient;
using Nop.Services.Topics;
using Nop.Services.Menus;
using Nop.Services.Stores;
using Autofac.Extensions.DependencyInjection;
using Nop.Core.Configuration;
using Nop.Core.Infrastructure;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Localization;
using Nop.Services.Catalog;
using Nop.Services.Directory;
using Nop.Services.Localization;
using Nop.Services.Media;
using Nop.Services.Seo;
using Nop.Services.Configuration;
using Nop.Web.Framework.Infrastructure.Extensions;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../.."));
var web = Path.Combine(root,"Source/src/Presentation/Nop.Web");
var config = File.ReadAllText(Path.Combine(web,"App_Data/appsettings.json"));
using var configJson=JsonDocument.Parse(config);
var connection=new SqlConnectionStringBuilder(configJson.RootElement.GetProperty("ConnectionStrings").GetProperty("ConnectionString").GetString());
if (!string.Equals(connection.InitialCatalog,"MoodBoxDevDB",StringComparison.OrdinalIgnoreCase) || !string.Equals(connection.DataSource,"localhost",StringComparison.OrdinalIgnoreCase) || !connection.IntegratedSecurity) throw new Exception("Unexpected database configuration");
Directory.SetCurrentDirectory(web);
var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
 ContentRootPath=web, ApplicationName=typeof(Nop.Web.Program).Assembly.FullName,
 EnvironmentName="Production"
});
builder.Configuration.AddJsonFile(NopConfigurationDefaults.AppSettingsFilePath,true,true);
builder.Configuration.AddEnvironmentVariables();
builder.Services.ConfigureApplicationSettings(builder);
if (Singleton<AppSettings>.Instance.Get<CommonConfig>().UseAutofac)
 builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
else builder.Host.UseDefaultServiceProvider(o=>{o.ValidateScopes=false;o.ValidateOnBuild=true;});
builder.Services.ConfigureApplicationServices(builder);
using var app=builder.Build();
app.ConfigureRequestPipeline();
using var scope=app.Services.CreateScope();
var sp=scope.ServiceProvider;
if (args.Contains("--dev-sync-stock"))
{
 var sourceConnection=Environment.GetEnvironmentVariable("MOODBOX_SOURCE_CONNECTION_STRING")
     ?? throw new InvalidOperationException("Set MOODBOX_SOURCE_CONNECTION_STRING for the optional stock sync.");
 var sourceConfig=new SqlConnectionStringBuilder(sourceConnection);
 if (!sourceConfig.IntegratedSecurity || sourceConfig.ApplicationIntent.ToString() != "ReadOnly")
     throw new InvalidOperationException("Stock sync requires a read-only integrated-security source connection.");
 await using var source=new SqlConnection(sourceConfig.ConnectionString);
 await source.OpenAsync();
 using var cmd=new SqlCommand("SELECT Sku, StockQuantity FROM Product WHERE Deleted=0 AND Sku IS NOT NULL",source);
 using var reader=await cmd.ExecuteReaderAsync();
 var stock=new Dictionary<string,int>();
 while(await reader.ReadAsync()) stock.Add(reader.GetString(0),reader.GetInt32(1));
 var productService=sp.GetRequiredService<IProductService>();
 var count=0;
 foreach(var entry in stock)
 {
  var product=await productService.GetProductBySkuAsync(entry.Key) ?? throw new Exception("Missing SKU "+entry.Key);
  if(product.StockQuantity==entry.Value) continue;
  product.StockQuantity=entry.Value;
  await productService.UpdateProductAsync(product);
  count++;
 }
 Console.WriteLine($"Updated stock on {count} development products.");
 return;
}
if (args.Contains("--dev-store-settings"))
{
 var settingsService=sp.GetRequiredService<ISettingService>();
 var info=await settingsService.LoadSettingAsync<Nop.Core.Domain.StoreInformationSettings>();
 info.DefaultStoreTheme="MoodBox";
 await settingsService.SaveSettingAsync(info);
 var devStoreService=sp.GetRequiredService<IStoreService>();
 var devStore=await devStoreService.GetStoreByIdAsync(1);
 devStore.Url="http://localhost:5188/";
 await devStoreService.UpdateStoreAsync(devStore);
 Console.WriteLine("MoodBox theme and development URL configured.");
 return;
}
if (args.Contains("--phase8-localize"))
{
 var language = (await sp.GetRequiredService<ILanguageService>().GetAllLanguagesAsync(true))
  .Single(l => l.LanguageCulture == "ar-JO");
 var translations = JsonSerializer.Deserialize<Dictionary<string,string>>(
  File.ReadAllText(Path.Combine(root, "CatalogSeeder", "phase8-arabic.json")))!;
 await sp.GetRequiredService<ILocalizationService>().AddOrUpdateLocaleResourceAsync(translations, language.Id);
 Console.WriteLine($"Updated {translations.Count} Arabic interface resources.");
 return;
}
if (args.Contains("--phase8-art"))
{
 var artProducts = sp.GetRequiredService<IProductService>();
 var artPictures = sp.GetRequiredService<IPictureService>();
 var updates = new List<(int PictureId, string File, string Slug, string Name)>();
 using var sql = new SqlConnection(connection.ConnectionString);
 await sql.OpenAsync();
 foreach (var sku in new[] { "MB-GB-01", "MB-GB-02", "MB-GB-06", "MB-GB-07", "MB-GB-08", "MB-GB-13", "MB-GB-15" })
 {
  var product = await artProducts.GetProductBySkuAsync(sku) ?? throw new Exception("Missing SKU " + sku);
  var mapping = (await artProducts.GetProductPicturesByProductIdAsync(product.Id)).Single();
  using var check = new SqlCommand("SELECT COUNT(*) FROM Product_Picture_Mapping WHERE PictureId=@id", sql);
  check.Parameters.AddWithValue("@id", mapping.PictureId);
  if ((int)await check.ExecuteScalarAsync() != 1) throw new Exception("Shared picture " + sku);
  var file = Path.Combine(root, "CatalogSeeder", "phase8-art", sku + ".jpg");
  if (!File.Exists(file)) throw new Exception("Missing illustration " + sku);
  updates.Add((mapping.PictureId, file, sku.ToLowerInvariant(), product.Name));
 }
 foreach (var update in updates)
  await artPictures.UpdatePictureAsync(update.PictureId, await File.ReadAllBytesAsync(update.File),
   "image/jpeg", update.Slug, update.Name + " contents illustration", update.Name, isNew: true);
 Console.WriteLine($"Updated {updates.Count} gift illustrations.");
 return;
}
if (args.Contains("--phase7-configure-jotform"))
{
 var id = Environment.GetEnvironmentVariable("MOODBOX_JOTFORM_AGENT_ID");
 if (id == null || !Regex.IsMatch(id, "^[a-f0-9]{36}$")) throw new Exception("Invalid Jotform agent ID");
 var service = sp.GetRequiredService<ISettingService>();
 var jotformSettings = await service.LoadSettingAsync<Nop.Plugin.Widgets.Jotform.JotformSettings>();
 jotformSettings.EmbedCode = $"<script src='https://cdn.jotfor.ms/agent/embedjs/{id}/embed.js'></script>";
 jotformSettings.Enabled = true;
 await service.SaveSettingAsync(jotformSettings);
 Console.WriteLine("Jotform widget configured.");
 return;
}
if (args.Contains("--phase7-export"))
{
 await Phase7Knowledge.ExportAsync(sp, root);
 return;
}
if (args.Contains("--phase7-install"))
{
 await Phase7Knowledge.InstallAsync(sp);
 return;
}
if (args.Contains("--phase6-install"))
{
 await Phase6Setup.InstallAsync(sp);
 return;
}
if (args.Contains("--phase6-export"))
{
 await Phase6Setup.ExportAsync(sp, root);
 return;
}
if (args.Contains("--phase6-verify"))
{
 await Phase6Setup.VerifyDatabaseAsync(connection.ConnectionString);
 return;
}
if (args.Contains("--phase6-demo"))
{
 await Phase6Setup.CreateDemoAsync(sp);
 return;
}
if (args.Contains("--phase6"))
{
 await Phase6Setup.ConfigureAsync(sp, root);
 return;
}
if (args.Contains("--phase5-rates"))
{
 await Phase5Setup.VerifyRatesAsync(sp);
 return;
}
if (args.Contains("--phase5-demo"))
{
 await Phase5Setup.CreateDemoCustomersAsync(sp);
 return;
}
if (args.Contains("--phase5-install"))
{
 await Phase5Setup.InstallAsync(sp);
 return;
}
if (args.Contains("--phase5"))
{
 await Phase5Setup.ConfigureAsync(sp);
 return;
}
if (args.Contains("--phase4"))
{
 await Phase4Content.ApplyAsync(sp, root);
 return;
}
var storeService=sp.GetRequiredService<IStoreService>();
var store=await storeService.GetStoreByIdAsync(1);
store.DefaultTitle="MoodBox"; store.HomepageTitle="A little care, a better day"; store.HomepageDescription="Explore MoodBox self-care essentials, journals, comfort and thoughtful gifts.";
await storeService.UpdateStoreAsync(store);
var languages=sp.GetRequiredService<ILanguageService>();
var local=sp.GetRequiredService<ILocalizationService>();
var localized=sp.GetRequiredService<ILocalizedEntityService>();
var currencies=sp.GetRequiredService<ICurrencyService>();
var settings=sp.GetRequiredService<ISettingService>();
var cats=sp.GetRequiredService<ICategoryService>();
var products=sp.GetRequiredService<IProductService>();
var tags=sp.GetRequiredService<IProductTagService>();
var pictures=sp.GetRequiredService<IPictureService>();
var urls=sp.GetRequiredService<IUrlRecordService>();
var langs=await languages.GetAllLanguagesAsync(true);
var en=langs.First(x=>x.LanguageCulture=="en-US");
var ar=langs.FirstOrDefault(x=>x.LanguageCulture=="ar-JO");
if(ar==null){
 ar=new Language{Name="العربية",LanguageCulture="ar-JO",UniqueSeoCode="ar",Rtl=true,Published=false,DisplayOrder=2};
 await languages.InsertLanguageAsync(ar);
}
if(!ar.Published){
 var xml=XDocument.Parse((await local.ExportResourcesToXmlAsync(en)).TrimStart('\uFEFF'));
 var translations=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(root,"CatalogSeeder/arabic-ui.json")));
 foreach(var item in xml.Descendants("LocaleResource")){
  var key=(string)item.Attribute("Name");
  if(key!=null && translations.TryGetValue(key,out var value)) item.Element("Value")!.Value=value;
 }
 using var stream=new MemoryStream(Encoding.UTF8.GetBytes(xml.ToString()));
 using var reader=new StreamReader(stream);
 await local.ImportResourcesFromXmlAsync(ar,reader);
}
var uiTranslations=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(root,"CatalogSeeder/arabic-ui.json")));
await local.AddOrUpdateLocaleResourceAsync(uiTranslations,ar.Id);
var topicService=sp.GetRequiredService<ITopicService>();
var topicTitles=new Dictionary<string,string>{{"AboutUs","من نحن"},{"ConditionsOfUse","شروط الاستخدام"},{"PrivacyInfo","إشعار الخصوصية"},{"ShippingInfo","الشحن والإرجاع"}};
foreach(var topic in await topicService.GetAllTopicsAsync(0,true,true))
 if(topicTitles.TryGetValue(topic.SystemName,out var title))
  await localized.SaveLocalizedValueAsync(topic,x=>x.Title,title,ar.Id);
await localized.SaveLocalizedValueAsync(store,x=>x.DefaultTitle,"مودبوكس",ar.Id);
var menuService=sp.GetRequiredService<IMenuService>();
var menuTranslations=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(root,"CatalogSeeder/arabic-menu.json")));
foreach(var menu in await menuService.GetAllMenusAsync(showHidden:true)){
 if(menuTranslations.TryGetValue(menu.Name,out var translated))
  await localized.SaveLocalizedValueAsync(menu,x=>x.Name,translated,ar.Id);
 foreach(var item in await menuService.GetAllMenuItemsAsync(menuId:menu.Id,showHidden:true)){
  if(item.Title!=null && menuTranslations.TryGetValue(item.Title,out var title))
   await localized.SaveLocalizedValueAsync(item,x=>x.Title,title,ar.Id);
 }
}
await localized.SaveLocalizedValueAsync(store,x=>x.HomepageTitle,"قليل من العناية، يوم أفضل",ar.Id);
await localized.SaveLocalizedValueAsync(store,x=>x.HomepageDescription,"اكتشف مستلزمات مودبوكس للعناية والتدوين والراحة والهدايا المختارة.",ar.Id);
var currency=await currencies.GetCurrencyByCodeAsync("JOD");
if(currency==null){
 currency=new Currency{Name="Jordanian Dinar",CurrencyCode="JOD",Rate=1,CustomFormatting="0.000 'JOD'",Published=true,DisplayOrder=0,CreatedOnUtc=DateTime.UtcNow,UpdatedOnUtc=DateTime.UtcNow};
 await currencies.InsertCurrencyAsync(currency);
}
var cs=await settings.LoadSettingAsync<CurrencySettings>();
cs.PrimaryStoreCurrencyId=currency.Id;cs.PrimaryExchangeRateCurrencyId=currency.Id;cs.AutoUpdateEnabled=false;
await settings.SaveSettingAsync(cs);
var usd=await currencies.GetCurrencyByCodeAsync("USD");
if(usd!=null && usd.Published){usd.Published=false;await currencies.UpdateCurrencyAsync(usd);}
var catalogSettings=await settings.LoadSettingAsync<CatalogSettings>(); catalogSettings.EnablePriceRangeFiltering=true; catalogSettings.SearchPagePriceRangeFiltering=true; await settings.SaveSettingAsync(catalogSettings);
var catInfo=new[]{
 ("Relaxation & Aromatherapy","الاسترخاء والعطور","Relaxation and aromatherapy","Explore candles, scent oils and fragrance accessories for quiet spaces.","اكتشف الشموع والزيوت العطرية وإكسسوارات التعطير للمساحات الهادئة.","aroma","AR"),
 ("Journaling & Mindfulness","التدوين واليقظة الذهنية","Journaling and mindfulness","Discover journals, planners and cards for thoughtful daily reflection.","اكتشف دفاتر التدوين والمخططات والبطاقات للتأمل اليومي.","journal","JR"),
 ("Sleep & Comfort","النوم والراحة","Sleep and comfort","Find soft textiles and comforting accessories for restful evenings.","اختر منسوجات وإكسسوارات ناعمة لأمسيات مريحة.","sleep","SL"),
 ("Self-Care Gift Boxes","صناديق هدايا العناية بالنفس","Self care gift boxes","Explore curated gift boxes for everyday gestures and special occasions.","اكتشف صناديق هدايا مختارة للمناسبات واللفتات اليومية.","gift","GB")
};
var rows=File.ReadAllLines(Path.Combine(root,"CatalogSeeder/products.tsv")).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Split('|')).ToArray();
if(rows.Length!=60 || rows.Any(x=>x.Length!=5)) throw new Exception("Invalid dataset");
var export=new List<object>();
var csv=new List<string>{"ProductId,SKU,NameEnglish,NameArabic,ShortDescriptionEnglish,ShortDescriptionArabic,FullDescriptionEnglish,FullDescriptionArabic,Category,Price,Currency,URL,Tags,StockQuantity,InStock"};
for(int c=0;c<4;c++){
 var (name,arabic,slug,desc,descAr,group,prefix)=catInfo[c];
 var all=await cats.GetAllCategoriesAsync(showHidden:true);
 var cat=all.FirstOrDefault(x=>x.Name==name && x.ParentCategoryId==0 && !x.Deleted);
 if(cat==null){
  var pic=await pictures.InsertPictureAsync(File.ReadAllBytes(Path.Combine(root,$"Source/src/Presentation/Nop.Web/Themes/MoodBox/Content/images/{group}.svg")),"image/svg+xml",slug, name);
  cat=new Category{Name=name,Description=desc,MetaTitle=name+" | MoodBox",MetaDescription=desc,
   PictureId=pic.Id,Published=true,ShowOnHomepage=true,DisplayOrder=(c+1)*10,PageSize=12,AllowCustomersToSelectPageSize=true,PageSizeOptions="12,24,36",CreatedOnUtc=DateTime.UtcNow,UpdatedOnUtc=DateTime.UtcNow};
  await cats.InsertCategoryAsync(cat);
 }
 cat.PriceRangeFiltering=true; cat.ManuallyPriceRange=false; await cats.UpdateCategoryAsync(cat);
 await localized.SaveLocalizedValueAsync(cat,x=>x.Name,arabic,ar.Id);
 await localized.SaveLocalizedValueAsync(cat,x=>x.Description,descAr,ar.Id);
 await localized.SaveLocalizedValueAsync(cat,x=>x.MetaTitle,arabic+" | MoodBox",ar.Id);
 await localized.SaveLocalizedValueAsync(cat,x=>x.MetaDescription,descAr,ar.Id);
 await urls.SaveSlugAsync(cat,await urls.ValidateSeNameAsync(cat,slug,name,true),0);
 for(int n=0;n<15;n++){
  var row=rows[c*15+n];var sku=$"MB-{prefix}-{n+1:00}";
  var price=decimal.Parse(row[2],System.Globalization.CultureInfo.InvariantCulture);
  var p=await products.GetProductBySkuAsync(sku);
  if(p!=null && p.Name!=row[0]) throw new Exception("SKU collision "+sku);
  var full=row[3]+" "+new[]{"Place it within your everyday scent ritual. Follow the care and safety instructions supplied with the item.","Keep it close for a few minutes of writing or reflection each day.","A considered addition to a comfortable home routine. Follow the included care instructions.","Arranged as a ready-to-give collection for a personal gesture."}[c];
  var fullAr=row[4]+" "+new[]{"يمكن إضافته إلى روتين التعطير اليومي مع اتباع تعليمات الاستخدام والسلامة.","احتفظ به لتخصيص بضع دقائق يومياً للكتابة أو التأمل.","إضافة لروتين الراحة المنزلي. يرجى اتباع تعليمات العناية المرفقة.","مجموعة جاهزة للإهداء بلمسة شخصية."}[c];
  if(p==null){
   p=new Product{Name=row[0],ShortDescription=row[3],FullDescription=full,MetaTitle=row[0]+" | MoodBox",MetaDescription=row[3],
    ProductType=ProductType.SimpleProduct,VisibleIndividually=true,ShowOnHomepage=n==0||n==1,
    Price=price,Sku=sku,ManageInventoryMethod=ManageInventoryMethod.ManageStock,StockQuantity=18+(n*7+c*3)%24,
    DisplayStockAvailability=true,AllowCustomerReviews=true,IsShipEnabled=true,OrderMinimumQuantity=1,OrderMaximumQuantity=10000,
    Published=true,DisplayOrder=n*10,CreatedOnUtc=DateTime.UtcNow,UpdatedOnUtc=DateTime.UtcNow};
   await products.InsertProductAsync(p);
  }
  await localized.SaveLocalizedValueAsync(p,x=>x.Name,row[1],ar.Id);
  await localized.SaveLocalizedValueAsync(p,x=>x.ShortDescription,row[4],ar.Id);
  await localized.SaveLocalizedValueAsync(p,x=>x.FullDescription,fullAr,ar.Id);
  await localized.SaveLocalizedValueAsync(p,x=>x.MetaTitle,row[1]+" | MoodBox",ar.Id);
  await localized.SaveLocalizedValueAsync(p,x=>x.MetaDescription,row[4],ar.Id);
  var slugName=await urls.ValidateSeNameAsync(p,"",row[0],true);
  await urls.SaveSlugAsync(p,slugName,0);
  if(!(await cats.GetProductCategoriesByProductIdAsync(p.Id,true)).Any(x=>x.CategoryId==cat.Id))
   await cats.InsertProductCategoryAsync(new ProductCategory{ProductId=p.Id,CategoryId=cat.Id,DisplayOrder=n*10,IsFeaturedProduct=n<2});
  if(!(await products.GetProductPicturesByProductIdAsync(p.Id)).Any()){
   var pic=await pictures.InsertPictureAsync(File.ReadAllBytes(Path.Combine(root,"CatalogSeeder/images",sku+".jpg")),"image/jpeg",slugName,row[0],row[0]);
   await products.InsertProductPictureAsync(new ProductPicture{ProductId=p.Id,PictureId=pic.Id,DisplayOrder=0});
  }
  var tagNames=new[]{name,"MoodBox"};
  await tags.UpdateProductTagsAsync(p,tagNames);
  var linked=await tags.GetAllProductTagsByProductIdAsync(p.Id);
  foreach(var tag in linked) await localized.SaveLocalizedValueAsync(tag,x=>x.Name,tag.Name=="MoodBox"?"مودبوكس":arabic,ar.Id);
  var url="http://localhost:5188/"+slugName;
  export.Add(new{productId=p.Id,sku,nameEnglish=row[0],nameArabic=row[1],shortDescriptionEnglish=row[3],shortDescriptionArabic=row[4],fullDescriptionEnglish=full,fullDescriptionArabic=fullAr,category=name,price,currency="JOD",url,tags=tagNames,stockQuantity=p.StockQuantity,inStock=p.StockQuantity>0});
  string Q(object v)=>"\""+Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture).Replace("\"","\"\"")+"\"";
  csv.Add(string.Join(",",new object[]{p.Id,sku,row[0],row[1],row[3],row[4],full,fullAr,name,price,"JOD",url,string.Join("; ",tagNames),p.StockQuantity,p.StockQuantity>0}.Select(Q)));
 }
 Console.WriteLine("Seeded "+name);
}
ar.Published=true;ar.DefaultCurrencyId=currency.Id;await languages.UpdateLanguageAsync(ar);
Directory.CreateDirectory(Path.Combine(root,"catalog-export"));
File.WriteAllText(Path.Combine(root,"catalog-export/catalog.json"),JsonSerializer.Serialize(export,new JsonSerializerOptions{WriteIndented=true}),Encoding.UTF8);
File.WriteAllLines(Path.Combine(root,"catalog-export/catalog.csv"),csv,Encoding.UTF8);
Console.WriteLine("Exported "+export.Count+" products.");
Directory.SetCurrentDirectory(root);











