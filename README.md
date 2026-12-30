# Pocket POS

A mobile-first point-of-sale prototype for small Malaysian food and beverage stalls, built with **C# · ASP.NET Core Razor Pages · EF Core 10 · SQLite**.

[Run locally](#run-locally) · [Try a sale](#try-a-sale) · [Architecture and data model](docs/architecture.md) · [All eight screenshots](docs/screenshot-manifest.md)

![Quick Sale on desktop with eight menu items, Cash and QR options, and daily totals](docs/screenshots/quick-sale-desktop.png)

*All screenshots show fictional sales recorded on 30 December 2026 in Malaysia.*

## One tap → one item → one order

I built Pocket POS independently to explore a common task at a busy stall. A customer orders a drink, the seller taps its menu card, and the next sale can start immediately. Each tap records one unit. The seller can keep Cash as the default and switch to QR for just one sale.

The important distinction is **when a sale is recorded and when payment is confirmed**. Cash counts as collected immediately. A QR sale stays pending until the seller checks receipt of funds separately and selects **Confirm paid**. Pocket POS records that decision and does not contact a bank or payment gateway.

<p align="center">
  <img src="docs/screenshots/quick-sale-mobile.png" width="310" alt="Mobile Quick Sale with a two-column menu and a one-sale payment override">
  <img src="docs/screenshots/pending-qr-confirmation.png" width="310" alt="Four outstanding QR payments with individual confirmation buttons">
</p>

## Live Demo

**[Launch Pocket POS](https://pocketposdemo.runasp.net/)**

Try the mobile-first POS experience directly in your browser.
No installation or registration is required.

> This is a public portfolio demonstration using fictional
> product and transaction data. All visitors share the same
> demo database. QR payment confirmation is simulated;
> no real payments are processed.

## Sales and collections

![Dashboard comparing recorded sales, confirmed collections and pending QR payments](docs/screenshots/dashboard-overview.png)

In the fictional 30 December example, **RM 16.00** of the day's sales still awaited confirmation.

| Metric | Demo value | What counts |
| --- | ---: | --- |
| Recorded sales | RM 70.90 | All non-voided orders for the day, including unpaid QR sales |
| Confirmed collections | RM 54.90 | RM 30.90 in cash plus RM 24.00 in confirmed QR payments |
| Pending QR | RM 16.00 | Four non-voided QR sales awaiting confirmation |
| Active transactions | 24 | Orders included in the daily figures |
| Historical transactions | 26 | All orders in this example, including two voids |

Daily figures follow the **sale date** in Malaysia. The outstanding QR list spans all dates, so an unpaid sale remains visible after midnight.

## Technology stack

C# and ASP.NET Core Razor Pages on .NET 10 render HTML with responsive CSS. JavaScript handles quick sales and retries. jQuery Validation supports product forms. EF Core 10 maps orders and payments to SQLite, and xUnit v3 exercises the business rules.

## Engineering highlights

- **Atomic writes.** A SQLite transaction saves the order, item and payment together. A test forces the payment insert to fail and verifies that all three tables remain empty.
- **Safe retries.** If the sale response is lost, the browser can resubmit the same request ID. A unique index protects against duplicate orders. A new tap gets a new ID, even for the same product. A separate totals request can fail without reporting a saved sale as failed.
- **Historical prices.** Sellers can [add, edit or hide products](docs/screenshots/product-management.png). Each sale captures the name and price at checkout. After Teh Tarik rose to RM 3.20, the [original order](docs/screenshots/order-details.png) still showed RM 2.80.
- **Payment and order states.** [Sales](docs/screenshots/transaction-history.png) filters by date, method and status. A [voided sale](docs/screenshots/voided-transaction.png) stays in history and leaves the totals. The server rejects later QR confirmation. Voiding does not refund money.

[See the architecture, entity relationships and interrupted-response sequence](docs/architecture.md).

## Run locally

Use Git, a modern browser and a stable **.NET 10 SDK**. [global.json](global.json) selects the highest installed 10.0 feature band and patch from 10.0.100 onward. The verified SDK was 10.0.201. No separate database server or payment credentials are required.

Clone from a parent directory, then run all remaining commands from the repository root.

```powershell
git clone https://github.com/cheeyaokhoo/PocketPos.git
cd PocketPos
dotnet --version
dotnet restore PocketPos.slnx
dotnet build PocketPos.slnx -c Debug --no-restore
dotnet build PocketPos.slnx -c Release --no-restore
```

**Startup automatically applies pending migrations to the configured database.** Back up any existing database before pointing the app at it. For a fresh local demo, run this block in a new PowerShell window. Each run creates a separate temporary directory for the database and Data Protection keys.

```powershell
$demo = Join-Path ([IO.Path]::GetTempPath()) ("PocketPos-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $demo -ErrorAction Stop
$env:ConnectionStrings__PocketPos = "Data Source=$demo/pocketpos.db"
$env:PocketPos__KeyDirectory = Join-Path $demo "keys"
dotnet run --project PocketPos --no-build --no-launch-profile -- --environment Development --urls http://127.0.0.1:51942
```

Open [Pocket POS on localhost](http://127.0.0.1:51942) once the console reports that it is listening. Press **Ctrl+C** to stop the server, then close that PowerShell window to clear the overrides. The files remain in the printed directory.

Without overrides, the app uses `Data Source=pocketpos.db` relative to its working directory and `App_Data/keys` under the application content root. [Startup](PocketPos/Program.cs) runs the [migrations](PocketPos/Migrations) and [seeds eight products](PocketPos/Data/SeedData.cs) if the product table is empty. A new database has no orders. The 26-sale screenshot dataset is not distributed.

## Try a sale

Start with a fresh database and use fictional transactions only. Keep the steps within one Malaysian business day.

1. In **Quick Sale**, select **Cash** and tap **Teh O**. Sales and collections each reach RM 2.00.
2. Check **This sale only**, select **QR Payment** and tap **Milo**. The Dashboard now shows RM 5.00 recorded, RM 2.00 collected and RM 3.00 pending.
3. Simulate receipt of the payment and select **Confirm paid**. Collections rise to RM 5.00. Recorded sales stay at RM 5.00.
4. Open **Sales** and inspect the Milo order. In **Products**, change Milo to RM 3.50 and save. Reopen the order to verify its original RM 3.00 price.
5. Open the Teh O order and select **Void sale**. Both orders remain in history. The Dashboard now counts one active sale and RM 3.00 collected.

## Testing and verification

Run the [17 xUnit v3 cases](PocketPos.Tests/SalesTests.cs) after the Debug build.

```powershell
dotnet test PocketPos.slnx --no-build
```

The standard command passed in a clean source copy. In one Windows workspace, process and named-pipe permissions prevented test host startup. The same suite passed there using the in-process runner.

```powershell
dotnet PocketPos.Tests/bin/Debug/net10.0/PocketPos.Tests.dll -noColor
```

Tests use isolated SQLite files for migrations, rollback, concurrent retries, payment restrictions, historical prices and Malaysian day boundaries. The suite passed on Windows and in a Linux container using UTC. Separate Chrome checks covered sales, product validation, voids, interrupted responses and failed totals refreshes. Layout checks covered 360 × 800, 390 × 844, 768 × 1024 and 1440 × 900 browser viewports. Physical phones were not tested.

## Scope and possible extensions

This independent prototype is for local development and demonstration. It has no multi-item cart, quantity picker, offline synchronization, multi-store support or production deployment. Sales shows the latest 100 matching records. There is no complete authentication or authorization system. Keep the app on localhost. Security and accessibility checks were limited in scope.

Possible extensions include multi-item orders, inventory tracking, printable receipts and role-based access. These are ideas for future work.

## Contributors and acknowledgements

Celebrating the collaboration between Me and GPT throughout the development of PocketPos.

## License

No project-level open-source license has been selected. Public visibility does not grant unrestricted reuse rights. Bundled [third-party libraries](PocketPos/wwwroot/lib) retain their own notices and license files.
