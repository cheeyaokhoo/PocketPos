# Pocket POS

A mobile-first Razor Pages demo for recording single-item sales at a Malaysian food or beverage stall.

## Prerequisites

- .NET 10 SDK

## Run locally

From the repository root:

```powershell
dotnet restore PocketPos.slnx
dotnet run --project PocketPos
```

Open the URL printed by ASP.NET Core (normally `https://localhost:xxxx` or `http://localhost:xxxx`). The first launch creates `PocketPos/pocketpos.db`, applies the included EF Core migration, and seeds eight sample menu items.

## Database changes

The app automatically applies migrations at startup. To create a migration after changing the models:

```powershell
dotnet ef migrations add YourMigrationName --project PocketPos --startup-project PocketPos
```

The SQLite file holds all products, sales, and payment status. Do not delete it if you want to retain demo data.

## Demo notes

- Cash sales are immediately marked paid.
- QR sales are intentionally recorded as **Pending** and need manual confirmation from Dashboard.
- Voided sales remain in history but are excluded from active daily figures.
- This is a server-connected demonstration only; it does not process actual payments or work offline.
