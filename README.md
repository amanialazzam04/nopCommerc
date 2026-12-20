# MoodBox

MoodBox is a bilingual self-care and gifting storefront built on nopCommerce 5.00.2. It combines a custom editorial theme with a curated catalog, promotions, delivery options, and an AI-assisted shopping experience.

![MoodBox desktop storefront](docs/screenshots/home-desktop.png)

<details>
<summary>Mobile storefront</summary>

![MoodBox mobile storefront](docs/screenshots/home-mobile.png)

</details>

## Features

- MoodBox theme, responsive layouts, and Arabic RTL / English LTR support
- Product catalog, categories, search, wishlist, cart, checkout, and order history
- Cash on Delivery, shipping rules, and promotional discounts
- Build Your MoodBox with deterministic product selection and server-side budget calculations
- Jotform AI chatbot integration for bilingual shopping assistance
- nopCommerce administration for products, orders, discounts, and settings

## Technology

ASP.NET Core MVC, .NET 10, SQL Server, and nopCommerce 5.00.2. Custom plugins and supporting code are in the `MoodBox.*` directories. The platform source and custom theme are under `Source`.

## Local setup

1. Install the .NET 10 SDK and SQL Server. Visual Studio 2026 is recommended.
2. Open `Source/src/NopCommerce.sln` and select `Nop.Web` as the startup project.
3. Build the solution. Run the `Nop.Web` profile to open `http://localhost:5188`.
4. On a fresh installation, use the official nopCommerce installer with your own SQL Server database and administrator account. Runtime configuration is deliberately excluded from Git.
5. Install and configure the MoodBox plugins and theme in the admin panel. Catalog seed assets and setup code are under `CatalogSeeder`; review them before running against a new development database. Never run the seeder against production or an existing store without reviewing its behavior.
6. Configure your own Jotform agent and its public embed in the widget settings. Jotform service access is required for live AI responses.

To build from the command line, run from the `Source` directory:

```powershell
dotnet build src/NopCommerce.sln
dotnet run --project src/Presentation/Nop.Web --launch-profile Nop.Web
```

The admin is available at `http://localhost:5188/admin` after signing in. No database backup, customer data, credentials, or local runtime configuration is included.

## PayPal status

PayPal is **not enabled**. The official PayPal Commerce source is included, and `MoodBox.PayPal.Preparation` contains standalone JOD-to-USD quote preparation using Central Bank of Jordan rates and preliminary capture checks. It is not connected to checkout or a live PayPal transaction. Sandbox credentials, secure secret storage, durable quote and idempotency handling, and end-to-end sandbox verification remain necessary. Cash on Delivery remains available.

## License

The original nopCommerce license and third-party notices remain with the platform source. See [Source/LICENSE.md](Source/LICENSE.md).
