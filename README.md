# Shop

Jednoduchý e-shop v C# s automatizovanými testy. Má webové rozhraní, REST API a databázi SQLite.

## Co je potřeba

- .NET 10 SDK
- Google Chrome (pro Selenium testy)
- internet při prvním spuštění (stáhnou se balíčky a ovladač pro Chrome)

## Spuštění aplikace

Ve složce se souborem `Projekt_Luksik_T4_PRG.slnx`:

```
dotnet run --project Projekt_Luksik_T4_PRG
```

Aplikace běží na http://localhost:59438. Databáze `shop.db` se vytvoří sama.

| Uživatel | Heslo | Role |
|---|---|---|
| admin | Admin123! | správce |
| zakaznik | Zakaznik123! | zákazník |

Slevové kódy: `SLEVA10` (10 %) a `SLEVA20` (20 % při nákupu od 2000 Kč).

## Spuštění testů

Všech 40 testů:

```
dotnet test
```

Jen část testů:

| Příkaz | Co spustí |
|---|---|
| `dotnet test --filter UnitTests` | 15 jednotkových testů |
| `dotnet test --filter IntegrationTests` | 15 integračních testů API |
| `dotnet test --filter SeleniumTests` | 10 testů webu v prohlížeči |
| `dotnet test --filter Scenario` | 3 komplexní scénáře |

Každý druh testů má vlastní projekt a v něm soubor `Tests.cs`. Testy nemění data v aplikaci, integrační a Selenium testy mají vlastní databázi v paměti.

Prohlížeč při Selenium testech není vidět. Zobrazí se po nastavení proměnné v PowerShellu:

```
$env:SELENIUM_HEADED = "1"
dotnet test --filter SeleniumTests
```
