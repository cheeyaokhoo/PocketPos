# Pocket POS architecture

[Back to the project](../README.md) · [Screenshot index](screenshot-manifest.md)

## Request paths

Pocket POS runs as one ASP.NET Core application. [Program.cs](../PocketPos/Program.cs) registers Razor Pages, a scoped sales service and an EF Core SQLite context. At startup the application applies pending migrations and initializes an empty menu.

```mermaid
flowchart TD
    B["Browser · HTML and CSS"] -->|Navigation and forms| P["Razor Pages and PageModels"]
    B --> J["quick-sale.js"]
    J -->|Sale POST and separate metrics GET| P
    P -->|Record sale, confirm QR, calculate totals| S["PosService"]
    P -->|Menu, pending list, history and voids| D["PocketPosContext"]
    S --> D
    S --> T["MalaysiaTime"]
    P --> T
    D -->|EF Core 10| DB[("SQLite")]
    X["xUnit v3 tests"] -.-> S
    X -.-> D
```

The dashed arrows show test entry points. Integration tests configure a separate SQLite file for each test.

| Code | Responsibility |
| --- | --- |
| [Quick Sale](../PocketPos/Pages/Index.cshtml.cs) and [browser script](../PocketPos/wwwroot/js/quick-sale.js) | Load active products, issue an antiforgery token and handle JSON requests. The browser stores the default payment method locally and an unresolved sale in session storage. |
| [Products](../PocketPos/Pages/Products/Index.cshtml.cs) | Validate names and prices on the server, save edits and control menu visibility. [Validation scripts](../PocketPos/Pages/Shared/_ValidationScriptsPartial.cshtml) give earlier feedback in the browser. |
| [Dashboard](../PocketPos/Pages/Dashboard.cshtml.cs) and [PosService](../PocketPos/Services/PosService.cs) | List outstanding QR payments, confirm eligible payments, save sales and calculate daily totals. |
| [History](../PocketPos/Pages/Transactions/Index.cshtml.cs) and [order details](../PocketPos/Pages/Transactions/Detail.cshtml.cs) | Filter orders, display snapshots and mark an order void without deleting its records. |
| [PocketPosContext](../PocketPos/Data/PocketPosContext.cs) | Map the four entities, configure monetary precision and enforce unique indexes through migrations. |

## Entity relationships

The diagram uses [C# model](../PocketPos/Models) types. The two connectors represent database foreign keys. Product lookup is described separately because SQLite does not enforce that association.

```mermaid
erDiagram
    Order ||--o{ OrderItem : contains
    Order ||--o| Payment : has
    Product {
        int Id PK
        string Name
        decimal Price
        bool IsActive
        DateTime CreatedAt
    }
    Order {
        int Id PK
        Guid SaleRequestId UK "nullable for earlier orders"
        string OrderNumber UK
        DateTime CreatedAt
        decimal TotalAmount
        string Status
    }
    OrderItem {
        int Id PK
        int OrderId FK
        int ProductId "nullable logical reference"
        string ProductNameSnapshot
        decimal UnitPriceSnapshot
        int Quantity
        decimal LineTotal
    }
    Payment {
        int Id PK
        int OrderId FK, UK
        string Method
        string Status
        decimal Amount
        DateTime CreatedAt
        DateTime ConfirmedAt "nullable until confirmed"
    }
```

- The [initial migration](../PocketPos/Migrations/20261025174410_InitialCreate.cs) requires every item and payment to reference an order. A unique index on `Payment.OrderId` allows at most one payment per order. The schema permits zero or more items. Quick Sale creates exactly one item with quantity one and one payment.
- `OrderItem.ProductId` records the source product when known. The service copies its name and price into the item at sale time. History can display the original values independently of later menu changes.
- `OrderNumber` is the unique display reference. The [request ID migration](../PocketPos/Migrations/20261230105942_SaleRequestId.cs) adds a separate unique index on `SaleRequestId`. Older orders may keep a null ID. New sale requests require a nonempty GUID.

## What happens if the response is lost?

The following sequence traces one sale that commits before the connection breaks. It combines the PageModel and service into one application participant.

```mermaid
sequenceDiagram
    participant B as Quick Sale
    participant A as Pocket POS
    participant D as SQLite
    B->>B: Store intent and request ID in session storage
    B->>A: Submit product, method and request ID
    A->>D: Begin transaction and check for prior request
    A->>D: Read active product and save order, item and payment
    A->>D: Commit
    A--xB: Response lost after commit
    B->>A: Retry with the same ID, product and method
    A->>D: Look up the saved request
    D-->>A: Existing order and payment
    A-->>B: Return the original order number
    B->>B: Clear unresolved request
    B->>A: Fetch current totals separately
```

**Write consistency.** The replay check and insert share a SQLite write transaction. The unique index also protects the database against duplicate IDs. Reusing an ID with another product or payment method is rejected. A collision on the separate display number permits up to three save attempts. A [rollback test](../PocketPos.Tests/SalesTests.cs) aborts the payment insert with a SQLite trigger and checks all three tables from a fresh context.

**Recovery limits.** The browser keeps the pending intent across a reload in the same tab. A retry that reaches the server for the first time uses the current active product and price. Check Sales before retrying. Closing the tab or clearing storage can lose the ID. A new purchase uses a fresh ID. If only the totals request fails, the browser reports the completed sale and asks for a refresh.

## Order and payment states

| Event | Order status | Payment status | Effect on the sale day's figures |
| --- | --- | --- | --- |
| Cash sale | Completed | Paid | Sales and collections increase |
| QR sale | Completed | Pending | Sales and pending QR increase |
| Manual QR confirmation | Completed | Paid | Pending decreases and collections increase |
| Void | Voided | Previous status retained | The order leaves all active totals |

`ConfirmAsync` uses one conditional database update. It sets the status and UTC confirmation time only for a pending QR payment whose order is still eligible. If a void commits first, a stale confirmation affects zero rows. If confirmation commits first, the subsequent void preserves the paid record. Neither operation transfers funds.

## Malaysian business days

[MalaysiaTime](../PocketPos/Data/MalaysiaTime.cs) converts Malaysian midnight to UTC using the configured time zone ID `Singapore Standard Time`. The Dashboard and Sales date filter include the start instant and exclude the next midnight. The sale date determines which day receives the collection, even when confirmation comes later.

For example, 30 December 2026 in Malaysia runs from 29 December 16:00 UTC up to 30 December 16:00 UTC. In a Linux container with a UTC clock, an order stored at 11:47 UTC appeared at 7:47 PM in both history and details. The [test suite](../PocketPos.Tests/SalesTests.cs) also checks both sides of midnight.
