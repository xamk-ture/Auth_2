# Vaihe 4: Paginointi, Validointi ja Autentikointi

Tervetuloa neljänteen vaiheeseen. Tässä harjoituksessa opit neljä tärkeää konseptia:

1. **Paginointi** — Suurten tuotelistojen jakaminen sivuihin suorituskyvyn ja käytettävyyden parantamiseksi
2. **Middleware** — Miten ASP.NET Core käsittelee jokaisen pyynnön putken läpi ja miksi järjestyksellä on väliä
3. **Validointi** — Syötteiden tarkistaminen eri kerroksissa ennen kuin virheellinen data pääsee tietokantaan
4. **JWT-autentikointi** — Käyttäjähallinto, roolipohjainen valtuutus ja endpointtien suojaaminen tokeneilla

---

## Lisämateriaali

**Teoriamateriaalit:**
- [JWT (JSON Web Token)](https://github.com/xamk-mire/Xamk-wiki/blob/main/C%23/fin/04-Advanced/Authentication/JWT.md) - JWT:n rakenne, claims ja toteutus ASP.NET Coressa
- [HTTP-statuskoodit](https://github.com/xamk-mire/Xamk-wiki/blob/main/C%23/fin/04-Advanced/WebAPI/HTTP-Reference.md) - 401 vs. 403 selitettynä
- [User Secrets](https://github.com/xamk-mire/Xamk-wiki/blob/main/C%23/fin/04-Advanced/Secrets-Management/User-Secrets.md) - Salaisuuksien hallinta kehityksessä

**Ulkoiset linkit:**
- [Microsoft: JWT Authentication in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/jwt-authn)
- [BCrypt.Net-Next NuGet](https://www.nuget.org/packages/BCrypt.Net-Next)
- [Microsoft: ASP.NET Core Middleware](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/middleware)

---

## Mitä tarvitset?

Tämä harjoitus jatkaa **Vaihe 3: Service-kerros** -harjoituksesta. Sinulla pitää olla:

- `ProductApi` jossa on `AppDbContext`, SQLite-tietokanta, service-kerros, repository-kerros ja Result Pattern toiminnassa

> **Aloituskoodi saatavilla:** Kansiosta [`Starter code/ProductApi/`](Starter%20code/ProductApi/) löytyy valmis aloituskoodi, joka vastaa Vaihe 3 (Service-kerros) -harjoituksen lopputilannetta. Siinä on kolmikerroksinen arkkitehtuuri (Controller → Service → Repository), Result Pattern ja API-dokumentaatio valmiina.

### Ennen kuin aloitat

Varmista, että aloituskoodi toimii ennen kuin alat lisäämään uusia ominaisuuksia:

**1. Luo tietokanta migraatioilla:**
```bash
dotnet ef migrations add InitialCreate
dotnet ef database update
```

**2. Käynnistä sovellus:**
```bash
dotnet run
```

**3. Testaa Swaggerilla**, että kaikki endpointit toimivat (GET, POST, PUT, DELETE).

---

## Mitä rakennamme?

```
Paginointi:
GET  /api/products?page=1&pageSize=10  → Sivutettu tuotelista metadatalla

Autentikointi:
POST /api/auth/register        → Rekisteröidy (luo käyttäjätili)
POST /api/auth/register-admin  → Rekisteröidy adminina
POST /api/auth/login           → Kirjaudu sisään (saa JWT-token)
GET  /api/auth/me              → Oma profiili (vaatii tokenin)

Suojaus (roolipohjainen):
GET  /api/products         → Julkinen — kaikki voivat hakea
POST /api/products         → Admin — vaatii admin-roolin
PUT  /api/products/{id}    → Admin — vaatii admin-roolin
DELETE /api/products/{id}  → Admin — vaatii admin-roolin
```

### Pyynnön kulku sovelluksessa

```
HTTP-pyyntö saapuu
    ↓
[ Middleware-putki ]       → HTTPS, autentikointi, valtuutus
    ↓
[ Controller ]             → Vastaanottaa pyynnön, validoi syötteet (Data Annotations)
    ↓
[ Service ]                → Liiketoimintalogiikka, validointi (business rules)
    ↓
[ Repository ]             → Tietokantaoperaatio
    ↓
HTTP-vastaus palautuu
```

### Autentikointivirta

```
1. Käyttäjä rekisteröityy: POST /api/auth/register
   → Validoidaan syötteet (email-muoto, salasanan pituus)
   → Salasana hashataan BCryptillä
   → Tallennetaan tietokantaan

2. Käyttäjä kirjautuu: POST /api/auth/login
   → Tarkistetaan salasana
   → Palautetaan JWT-token (sisältää roolin)

3. Käyttäjä tekee suojatun pyynnön:
   → Lisää tokenin Authorization-headeriin: Bearer eyJhb...
   → ASP.NET Core tarkistaa tokenin automaattisesti
   → 401 jos token puuttuu, 403 jos rooli ei riitä
```

---

# Ohjattu osio A — Paginointi

## Vaihe 1: Miksi paginointi?

### Miksi tämä vaihe?

Nykyinen `GET /api/products` palauttaa **kaikki tuotteet kerralla**. Se toimii 10 tuotteella, mutta entä 10 000 tuotteella?

| Ongelma | Ilman paginointia | Paginoinnilla |
|---------|-------------------|---------------|
| **Tietokantakuorma** | Hakee kaikki rivit kerralla | Hakee vain pyydetyn sivun (esim. 10 riviä) |
| **Verkkoliikenne** | Suuri JSON-vastaus (megatavuja) | Pieni vastaus (kilotavuja) |
| **Käyttökokemus** | Hidas lataus, selain jumittaa | Nopea lataus, sivutusnapit |
| **Muisti** | Kaikki oliot muistissa | Vain sivun oliot muistissa |

Paginointi toteutetaan **koko ketjun läpi**: Repository → Service → Controller.

### Mitä tehdään?

**1. Luo `Common/PagedResult.cs`:**

Tämä geneerinen luokka kapseloi sivutetun tuloksen metadatan **ja rajoittaa sivukoon**:

```csharp
namespace ProductApi.Common;

public class PagedResult<T>
{
    public const int MaxPageSize = 100;
    public const int DefaultPageSize = 10;

    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}
```

Kentät:
- `MaxPageSize` / `DefaultPageSize` — **Vakiorajat** sivukoolle (selitetään alla)
- `Items` — Kyseisen sivun tuotteet
- `Page` / `PageSize` — Mikä sivu ja kuinka monta per sivu
- `TotalCount` — Kaikkien tuotteiden kokonaismäärä tietokannassa
- `TotalPages` — Laskettu automaattisesti (esim. 53 tuotetta / 10 per sivu = 6 sivua)
- `HasPreviousPage` / `HasNextPage` — Onko edellinen/seuraava sivu olemassa

### Miksi sivukoon rajoitus on tärkeä?

Paginoinnin koko idea on **estää liian suurten tulosten hakeminen kerralla**. Ilman rajoituksia asiakas voisi ohittaa paginoinnin kokonaan:

```
GET /api/products?page=1&pageSize=999999
```

Tämä hakisi käytännössä **kaikki tuotteet kerralla** — eli juuri sen ongelman, jonka paginointi oli tarkoitus ratkaista!

| Uhka | Mitä tapahtuu ilman rajoitusta | Miten estetään |
|------|-------------------------------|----------------|
| **Palvelunesto (DoS)** | Hyökkääjä lähettää `pageSize=1000000` → palvelin lataa miljoona riviä muistiin → muisti loppuu, palvelu kaatuu | `MaxPageSize = 100` rajoittaa yhden pyynnön kokoa |
| **Tietokantakuorma** | `SELECT * FROM Products` ilman `LIMIT`-rajoitusta → tietokanta jumittaa | Service-kerros tarkistaa parametrit ennen tietokantakyselyä |
| **Verkkokuorma** | Megatavujen JSON-vastaus → hidas vastaus, aikakatko | Pieni sivukoko = pieni vastaus |
| **Negatiiviset arvot** | `page=-1` tai `pageSize=0` → virheellinen `Skip`/`Take` → odottamaton tulos tai poikkeus | `page >= 1` ja `pageSize >= 1` tarkistukset |

> **Nyrkkisääntö:** Älä koskaan luota asiakkaan lähettämiin parametreihin. Vaikka oma frontend lähettäisi aina järkeviä arvoja, kuka tahansa voi kutsua API:a suoraan (esim. Postman, curl, hyökkääjä). Validointi tapahtuu **aina palvelimella**.

---

## Vaihe 2: Repository- ja Service-kerros

### Miksi tämä vaihe?

Paginointi tapahtuu **tietokantatasolla** — EF Core generoi SQL-kyselyin `OFFSET` ja `LIMIT`, joten vain pyydetyt rivit haetaan muistiin. Siksi paginointilogiikka lisätään ensin repositoryyn.

### Mitä tehdään?

**Lisää `IProductRepository`-interfaceen uusi metodi:**

```csharp
Task<(List<Product> Items, int TotalCount)> GetPagedAsync(int page, int pageSize);
```

> **Huom:** Paluutyyppi on **tuple** `(List<Product>, int)` — repository palauttaa sekä sivun tuotteet että kokonaismäärän. Service muuntaa nämä `PagedResult<T>`-olioksi.

**Toteuta `ProductRepository`:ssa:**

```csharp
public async Task<(List<Product> Items, int TotalCount)> GetPagedAsync(int page, int pageSize)
{
    int totalCount = await _context.Products.CountAsync();

    List<Product> items = await _context.Products
        .OrderBy(p => p.Id)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync();

    return (items, totalCount);
}
```

### Mitä tässä tapahtuu?

- `CountAsync()` — Hakee **kokonaismäärän** tietokannasta (SQL: `SELECT COUNT(*) FROM Products`)
- `OrderBy(p => p.Id)` — Järjestää ennen sivutusta (pakollinen, muuten rivien järjestys voi vaihdella)
- `Skip((page - 1) * pageSize)` — Ohittaa aiempien sivujen rivit (SQL: `OFFSET`)
- `Take(pageSize)` — Hakee sivun verran rivejä (SQL: `LIMIT`)

Esimerkki: Sivu 3, pageSize 10 → `Skip(20).Take(10)` → Hakee rivit 21–30.

**Lisää `IProductService`-interfaceen:**

```csharp
Task<Result<PagedResult<ProductResponse>>> GetAllPagedAsync(int page, int pageSize);
```

**Toteuta `ProductService`:ssa:**

```csharp
public async Task<Result<PagedResult<ProductResponse>>> GetAllPagedAsync(int page, int pageSize)
{
    try
    {
        if (page < 1)
            return Result.Failure<PagedResult<ProductResponse>>(
                "Sivunumero ei voi olla pienempi kuin 1");

        if (pageSize < 1 || pageSize > PagedResult<ProductResponse>.MaxPageSize)
            return Result.Failure<PagedResult<ProductResponse>>(
                $"Sivukoon on oltava välillä 1-{PagedResult<ProductResponse>.MaxPageSize}");

        var (items, totalCount) = await _repository.GetPagedAsync(page, pageSize);

        var pagedResult = new PagedResult<ProductResponse>
        {
            Items = items.Select(p => p.ToResponse()).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };

        return Result.Success(pagedResult);
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Virhe tuotteiden sivutetussa haussa");
        return Result.Failure<PagedResult<ProductResponse>>("Tuotteiden haku epäonnistui");
    }
}
```

### Mitä tässä tapahtuu?

- **Validointi ennen tietokantakyselyä** — Estää vaaralliset arvot **ennen kuin ne pääsevät repositoryyn**:
  - `page < 1` → Negatiivinen sivunumero aiheuttaisi virheellisen `Skip`-arvon
  - `pageSize < 1` → Nollalla tai negatiivisella ei voi hakea mitään järkevää
  - `pageSize > MaxPageSize` → **Kriittinen esto!** Ilman tätä asiakas voisi pyytää `pageSize=999999` ja ohittaa paginoinnin kokonaan (ks. Vaihe 1: "Miksi sivukoon rajoitus on tärkeä?")
- **`PagedResult<T>.MaxPageSize`** — Rajaa käytetään vakiosta, joten arvo on yhdessä paikassa ja helppo muuttaa
- **Tuple-purku** — `var (items, totalCount)` purkaa repositoryn palauttaman tuplen muuttujiin
- **DTO-muunnos** — Entiteetit muunnetaan `ProductResponse`:ksi kuten ennenkin
- **Result Pattern** — Onnistunut tulos kääritään `Result.Success`-olioon, virhe `Result.Failure`-olioon

---

## Vaihe 3: Controller ja testaus

### Mitä tehdään?

**Päivitä `ProductsController`:n `GetAll`-metodi:**

Korvaa nykyinen `GetAll` seuraavalla:

```csharp
[HttpGet]
[ProducesResponseType(typeof(PagedResult<ProductResponse>), StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status500InternalServerError)]
public async Task<ActionResult<PagedResult<ProductResponse>>> GetAll(
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 10)
{
    Result<PagedResult<ProductResponse>> result = await _service.GetAllPagedAsync(page, pageSize);

    if (result.IsFailure)
        return BadRequest(new { error = result.Error });

    return Ok(result.Value);
}
```

Lisää tarvittava `using`:

```csharp
using ProductApi.Common;
```

### Mitä tässä tapahtuu?

- **`[FromQuery]`** — Parametrit tulevat URL:n query stringistä: `GET /api/products?page=2&pageSize=5`
- **Oletusarvot** — `page = 1, pageSize = 10` — toimii ilman parametreja (ensimmäinen sivu, 10 tuotetta)
- **`ProducesResponseType`** — Swagger dokumentoi uuden palautustyypin `PagedResult<ProductResponse>`

### Testaaminen

Käynnistä sovellus ja testaa Swaggerilla:

1. **Luo muutama tuote** `POST /api/products` -endpointilla
2. **Hae ilman parametreja:** `GET /api/products` → Palauttaa ensimmäisen sivun (page=1, pageSize=10)
3. **Hae pienellä sivukoolla:** `GET /api/products?page=1&pageSize=2` → Näet vain 2 tuotetta
4. **Hae seuraava sivu:** `GET /api/products?page=2&pageSize=2` → Seuraavat 2 tuotetta

Vastaus näyttää tältä:

```json
{
  "items": [
    { "id": 1, "name": "Kahvikuppi", "price": 12.99, ... },
    { "id": 2, "name": "Muistikirja", "price": 8.50, ... }
  ],
  "page": 1,
  "pageSize": 2,
  "totalCount": 5,
  "totalPages": 3,
  "hasPreviousPage": false,
  "hasNextPage": true
}
```

> **Huomaa metadata:** Asiakas tietää nyt monta sivua on, onko seuraavaa sivua olemassa ja kuinka monta tuotetta yhteensä on. Tämä mahdollistaa sivutusnapit frontendissä.

---

# Ohjattu osio B — Middleware

## Vaihe 4: Middleware-putki — miten ASP.NET Core käsittelee pyynnön?

### Miksi tämä vaihe?

Ennen kuin lisäämme validointia tai autentikointia, on tärkeää ymmärtää **miten ASP.NET Core käsittelee jokaisen HTTP-pyynnön**. Kaikki myöhemmät konseptit (validointi, autentikointi, valtuutus) rakentuvat tämän päälle.

### Mikä on HTTP-pyyntö?

HTTP (Hypertext Transfer Protocol) on **protokolla**, jolla selain (tai mikä tahansa asiakas) ja palvelin kommunikoivat. Jokainen vuorovaikutus koostuu kahdesta osasta: **pyynnöstä** (request) ja **vastauksesta** (response).

**Pyyntö** — mitä asiakas lähettää palvelimelle:

```
POST /api/auth/login HTTP/1.1        ← Metodi + polku + protokolla
Host: localhost:5000                  ← Palvelimen osoite
Content-Type: application/json        ← Sisällön tyyppi
Authorization: Bearer eyJhbGci...     ← Token (jos kirjautunut)

{                                     ← Body (datan sisältö)
  "email": "testi@example.com",
  "password": "Salasana123"
}
```

**Vastaus** — mitä palvelin palauttaa:

```
HTTP/1.1 200 OK                       ← Statuskoodi
Content-Type: application/json

{                                     ← Body (vastauksen data)
  "token": "eyJhbGciOiJIUzI1NiI..."
}
```

| Osa | Selitys | Esimerkki |
|-----|---------|-----------|
| **Metodi** | Mitä halutaan tehdä | `GET` = hae, `POST` = luo, `PUT` = päivitä, `DELETE` = poista |
| **Polku** | Mihin resurssiin kohdistuu | `/api/products`, `/api/auth/login` |
| **Headers** | Metatietoa pyynnöstä | `Authorization: Bearer ...`, `Content-Type: application/json` |
| **Body** | Lähetettävä data (POST/PUT) | JSON-muotoinen data |
| **Statuskoodi** | Onnistuiko pyyntö | `200 OK`, `201 Created`, `400 Bad Request`, `401 Unauthorized` |

> **Tärkeimmät statuskoodit tässä harjoituksessa:**
> - **200 OK** — pyyntö onnistui
> - **201 Created** — uusi resurssi luotiin (POST)
> - **400 Bad Request** — virheellinen syöte (validointi epäonnistui)
> - **401 Unauthorized** — token puuttuu tai on virheellinen
> - **403 Forbidden** — token on validi, mutta rooli ei riitä
> - **404 Not Found** — resurssia ei löydy

Kun ymmärrät HTTP-pyynnön rakenteen, on helpompi ymmärtää mitä middleware tekee — se käsittelee juuri näitä pyyntöjä ja vastauksia.

### Mikä on middleware?

Middleware on komponentti, joka istuu HTTP-pyynnön ja -vastauksen välissä. Jokainen middleware:

1. **Vastaanottaa pyynnön** edelliseltä middlewarelta
2. **Tekee jotain** (tarkistaa, muokkaa, lokittaa, hylkää)
3. **Välittää pyynnön eteenpäin** seuraavalle middlewarelle — tai **palauttaa vastauksen** suoraan (lyhytsulku)

Middleware-putki on kuin **turvatarkastus lentokentällä**: jokainen vaihe tarkistaa eri asian, ja jos jokin ei ole kunnossa, sinut käännytetään takaisin ennen kuin pääset portille (controllerille).

```
HTTP-pyyntö saapuu
    ↓
┌──────────────────────────┐
│  UseHttpsRedirection     │  → Ohjaa HTTP → HTTPS
└───────────┬──────────────┘
            ↓
┌──────────────────────────┐
│  UseAuthentication       │  → Tarkistaa JWT-tokenin
│                          │    → Validi: asettaa User-olion (kuka olet)
│                          │    → Ei tokenia: jatkaa anonyymina
└───────────┬──────────────┘
            ↓
┌──────────────────────────┐
│  UseAuthorization        │  → Tarkistaa [Authorize]-attribuutin
│                          │    → Käyttäjä + oikea rooli: päästää läpi
│                          │    → Ei käyttäjää: palauttaa 401
│                          │    → Väärä rooli: palauttaa 403
└───────────┬──────────────┘
            ↓
┌──────────────────────────┐
│  MapControllers          │  → Ohjaa oikealle controllerille
│                          │    → [ApiController] validoi Data Annotations
│                          │    → Controller kutsuu Serviceä
└──────────────────────────┘
```

### Jokainen middleware voi katkaista putken

Tärkeä konsepti: middleware ei ole pakko välittää pyyntöä eteenpäin. Se voi **palauttaa vastauksen suoraan** — tätä kutsutaan lyhytsuluksi (short-circuit):

```csharp
// Esimerkki: UseAuthorization lyhytsulkee pyynnön
// Jos endpoint vaatii [Authorize] mutta tokenia ei ole:

// Pyyntö: POST /api/products (ilman tokenia)
//   → UseHttpsRedirection: OK, jatka
//   → UseAuthentication: ei tokenia, User on tyhjä, jatka
//   → UseAuthorization: [Authorize] vaadittu, mutta User on tyhjä → PALAUTA 401
//   → MapControllers: EI KOSKAAN SUORITU
```

Tämä on tehokas malli: turha pyyntö hylätään **mahdollisimman aikaisin**, ennen kuin se kuormittaa controlleria, serviceä tai tietokantaa.

### Miksi järjestyksellä on väliä?

Middleware-putki suoritetaan **täsmälleen siinä järjestyksessä** kuin ne on rekisteröity `Program.cs`:ssä:

```csharp
// OIKEIN:
app.UseAuthentication();   // 1. Kuka olet? (tunnistaa tokenin)
app.UseAuthorization();    // 2. Onko sinulla oikeus? (tarkistaa roolin)

// VÄÄRIN:
app.UseAuthorization();    // 1. Onko sinulla oikeus? → Ei tiedä kuka olet!
app.UseAuthentication();   // 2. Kuka olet? → Liian myöhäistä!
```

Jos `UseAuthorization` tulee ensin, se ei tiedä kuka käyttäjä on, koska `UseAuthentication` ei ole vielä tunnistanut tokenia. Tulos: **kaikki `[Authorize]`-endpointit palauttavat 401**, vaikka token olisi oikea.

> **Nyrkkisääntö:** `UseAuthentication()` aina ennen `UseAuthorization()`. Muista: ensin **tunnistetaan** (authentication), sitten **valtuutetaan** (authorization).

### Koko putki yhteenvetona

| Järjestys | Middleware | Mitä tekee | Jos epäonnistuu |
|-----------|-----------|-----------|-----------------|
| 1 | `UseHttpsRedirection` | Ohjaa HTTP → HTTPS | Uudelleenohjaus |
| 2 | `UseAuthentication` | Tunnistaa JWT-tokenin, asettaa `User`-olion | Jatkaa anonyymina |
| 3 | `UseAuthorization` | Tarkistaa `[Authorize]` ja roolit | 401 tai 403 |
| 4 | `MapControllers` | Ohjaa controllerille, validoi syötteet | 400 tai 404 |

---

# Ohjattu osio C — Validointi

## Vaihe 5: Syötteiden validointi — miksi ja miten?

### Miksi tämä vaihe?

Ennen kuin rakennamme autentikoinnin, opettelemme **validoimaan käyttäjän syötteet**. Tämä on kriittinen taito, koska:

- **Virheellinen data tietokannassa** aiheuttaa bugeja myöhemmin
- **Hyökkääjät** lähettävät tahallaan virheellistä dataa (SQL-injektio, tyhjät kentät, liian pitkät syötteet)
- **Hyvä käyttökokemus** vaatii selkeitä virheilmoituksia (ei "Internal Server Error")

### Validointi tapahtuu eri tasoilla

ASP.NET Core -sovelluksessa syötteet tarkistetaan **useassa paikassa**, ja jokaisella tasolla on oma roolinsa:

```
HTTP-pyyntö: POST /api/auth/register { "email": "", "password": "ab" }
    ↓
┌──────────────────────────────────────────────────────────────┐
│ TASO 1: Controller — Data Annotations                        │
│ [Required] → "email" on tyhjä → 400 Bad Request              │
│ Pyyntö EI PÄÄSE eteenpäin                                    │
└──────────────────────────────────────────────────────────────┘
    ↓ (jos taso 1 läpäisty)
┌──────────────────────────────────────────────────────────────┐
│ TASO 2: Service — Liiketoimintasäännöt                        │
│ "Onko email jo käytössä?" → Kyllä → 409 Conflict             │
│ "Onko pageSize > MaxPageSize?" → Kyllä → 400 Bad Request     │
└──────────────────────────────────────────────────────────────┘
    ↓ (jos taso 2 läpäisty)
┌──────────────────────────────────────────────────────────────┐
│ TASO 3: Tietokanta — Rajoitteet (constraints)                │
│ UNIQUE(email) → duplikaatti → poikkeus                       │
│ Viimeinen turvaverkko — ei pitäisi koskaan aktivoitua         │
└──────────────────────────────────────────────────────────────┘
```

| Taso | Missä | Mitä validoi | Esimerkki |
|------|-------|-------------|-----------|
| **Data Annotations** | DTO-luokka → Controller | Muoto, pakollisuus, pituus | `[Required]`, `[EmailAddress]`, `[MinLength(8)]` |
| **Liiketoimintasäännöt** | Service-kerros | Sovelluskohtainen logiikka | "Email jo käytössä", "pageSize max 100" |
| **Tietokantarajoitteet** | Tietokanta | Datan eheys (viimeinen turvaverkko) | `UNIQUE`, `NOT NULL`, `CHECK` |

### Miten Data Annotations toimii ASP.NET Coressa?

Kun controller on merkitty `[ApiController]`-attribuutilla (kuten meidän controllerit ovat), ASP.NET Core **validoi automaattisesti** kaikki Data Annotation -attribuutit ennen kuin controller-metodi suoritetaan. Jos validointi epäonnistuu, palautetaan **400 Bad Request** automaattisesti — ilman yhtään koodiriviä controllerissa.

### Mitä tehdään?

Lisätään Data Annotations olemassa olevaan `CreateProductRequest`-luokkaan. Avaa `Models/Dtos/CreateProductRequest.cs`:

**Ennen:**
```csharp
namespace ProductApi.Models.Dtos;

public class CreateProductRequest
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
}
```

**Jälkeen:**
```csharp
using System.ComponentModel.DataAnnotations;

namespace ProductApi.Models.Dtos;

public class CreateProductRequest
{
    [Required(ErrorMessage = "Tuotteen nimi on pakollinen")]
    [StringLength(200, ErrorMessage = "Nimi saa olla enintään 200 merkkiä")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Kuvaus saa olla enintään 1000 merkkiä")]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, 99999.99, ErrorMessage = "Hinnan on oltava välillä 0.01–99999.99")]
    public decimal Price { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "CategoryId on pakollinen")]
    public int CategoryId { get; set; }
}
```

### Testaa validointia Swaggerilla

Käynnistä sovellus ja kokeile lähettää `POST /api/products` virheellisellä datalla:

```json
{
  "name": "",
  "description": "testi",
  "price": -5,
  "categoryId": 0
}
```

Vastaus (400 Bad Request):
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "errors": {
    "Name": ["Tuotteen nimi on pakollinen"],
    "Price": ["Hinnan on oltava välillä 0.01–99999.99"],
    "CategoryId": ["CategoryId on pakollinen"]
  }
}
```

> **Huomaa:** Sinun ei tarvitse kirjoittaa yhtään validointikoodia controlleriin! `[ApiController]`-attribuutti hoitaa kaiken automaattisesti. Tämä on esimerkki siitä, miten ASP.NET Core käyttää **middleware-tyyppistä automaatiota** — validointi tapahtuu ennen kuin koodisi suoritetaan.

### Miten tämä liittyy middlewareen?

Data Annotations -validointi ei ole varsinainen middleware (se ei ole `app.Use...`-kutsu), mutta se toimii **samalla periaatteella**: se tarkistaa pyynnön **ennen kuin controller-metodi suoritetaan** ja palauttaa 400-vastauksen automaattisesti jos validointi epäonnistuu. Pyyntö ei koskaan pääse service- tai repository-kerrokseen.

```
Middleware-putki: UseAuthentication → UseAuthorization → MapControllers
                                                              ↓
                                                    [ApiController] validoi
                                                    Data Annotations automaattisesti
                                                              ↓
                                                    Jos virhe → 400 (lyhytsulku)
                                                    Jos OK → controller-metodi suoritetaan
```

> **Muista Vaihe 1:** Paginoinnin `pageSize`-validointi (`MaxPageSize`, `page >= 1`) tapahtuu **Service-kerroksessa** — se on liiketoimintasääntö, ei muotovalidointia. Data Annotations tarkistaa **muotoa** (onko email validi, onko nimi tyhjä), Service tarkistaa **logiikkaa** (onko pageSize liian suuri, onko email jo käytössä).

---

# Ohjattu osio D — JWT-autentikointi

## Vaihe 6: Mikä on JWT?

### Miksi tämä vaihe?

Ennen kuin toteutamme autentikoinnin, on tärkeää ymmärtää **mikä JWT on ja miten se toimii**. JWT (JSON Web Token) on tapa siirtää käyttäjätietoa turvallisesti asiakkaan ja palvelimen välillä.

### JWT on kolme osaa pisteillä eroteltuna

JWT-token näyttää tältä (rivitetty luettavuuden vuoksi):

```
eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9
.
eyJuYW1laWQiOiI1IiwiZW1haWwiOiJ0ZXN0aUBleGFtcGxlLmNvbSIsInJvbGUiOiJBZG1pbiIsImV4cCI6MTcxMDEyMzQ1NiwiaXNzIjoiUHJvZHVjdEFwaSIsImF1ZCI6IlByb2R1Y3RBcGlVc2VycyJ9
.
SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c
```

Kolme osaa eroteltuina pisteillä: **Header.Payload.Signature**

Jokainen osa on **Base64-koodattu** — kuka tahansa voi dekoodata sen (esim. [jwt.io](https://jwt.io)). Siksi tokeniin **ei saa laittaa** salasanoja tai arkaluontoista tietoa.

### Osat purettuna

**1. Header** — Algoritmi ja tyyppi:
```json
{
  "alg": "HS256",
  "typ": "JWT"
}
```
Kertoo miten token on allekirjoitettu (HMAC-SHA256).

**2. Payload** — Claims (käyttäjätieto):
```json
{
  "nameid": "5",
  "email": "testi@example.com",
  "role": "Admin",
  "exp": 1710123456,
  "iss": "ProductApi",
  "aud": "ProductApiUsers"
}
```

| Claim | Selitys | Mistä tulee |
|-------|---------|-------------|
| `nameid` | Käyttäjän ID | `ClaimTypes.NameIdentifier` — tietokannasta |
| `email` | Sähköposti | `ClaimTypes.Email` — tietokannasta |
| `role` | Rooli (`"User"` tai `"Admin"`) | `ClaimTypes.Role` — tietokannasta |
| `exp` | Vanhentumisaika (Unix timestamp) | `ExpirationMinutes`-asetuksesta |
| `iss` | Issuer — kuka loi tokenin | `JwtSettings.Issuer`-asetuksesta |
| `aud` | Audience — kenelle token on tarkoitettu | `JwtSettings.Audience`-asetuksesta |

> **Palvelin lukee nämä claimsit tokenista** jokaisessa pyynnössä ilman tietokantakyselyä. Tämä tekee JWT:stä **tilattoman** (stateless) — palvelimen ei tarvitse tallentaa sessioita.

**3. Signature** — Allekirjoitus:
```
HMAC-SHA256(
  base64(header) + "." + base64(payload),
  "salainen-avain"
)
```
Allekirjoitus **varmistaa, ettei tokenia ole muutettu**. Jos joku muuttaa payloadin sisältöä (esim. vaihtaa `"role": "User"` → `"role": "Admin"`), allekirjoitus ei täsmää ja palvelin hylkää tokenin.

### Miksi JWT eikä sessio?

| | JWT (tilaton) | Sessio (tilallinen) |
|---|---|---|
| **Palvelimella** | Ei mitään — kaikki tieto tokenissa | Session-olio muistissa/tietokannassa |
| **Skaalautuvuus** | Helppo — mikä tahansa palvelin voi tarkistaa tokenin | Vaikea — sessio pitää jakaa palvelimien välillä |
| **Mitätöinti** | Vaikea — token on validi kunnes `exp` umpeutuu | Helppo — poista session palvelimelta |
| **Sopii** | API:t, mikropalvelut, mobiilit | Perinteiset web-sovellukset |

---

## Vaihe 7: User-entiteetti ja migraatio

### Miksi tämä vaihe?

Tarvitaan tietokantataulu käyttäjien tallentamiseen. Tallennamme **salasanan hashin**, emme koskaan alkuperäistä salasanaa.

### Mitä tehdään?

**Luo `Models/User.cs`:**

**Visual Studiolla:** Klikkaa `Models`-kansiota oikealla → Add → Class → `User`.

```csharp
namespace ProductApi.Models;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
}
```

Kentät:
- `Email` — kirjautumistunnus
- `PasswordHash` — salasanan hash (ei koskaan alkuperäinen salasana)
- `Role` — käyttäjärooli, oletuksena `"User"` (voit lisätä `"Admin"` myöhemmin)

> **Huomaa:** `User` **ei peri** `BaseEntity`-luokkaa, koska käyttäjätaulu ei tarvitse `CreatedAt`/`UpdatedAt`-kenttiä tässä harjoituksessa.

**Lisää `DbSet` `AppDbContext`-luokkaan:**

```csharp
public DbSet<Product> Products { get; set; }
public DbSet<Category> Categories { get; set; }
public DbSet<User> Users { get; set; }    // Lisää tämä rivi
```

**Luo migraatio ja päivitä tietokanta:**

**Komentorivillä:**
```bash
dotnet ef migrations add AddUsers
dotnet ef database update
```

**Visual Studiolla (Package Manager Console):**
```powershell
Add-Migration AddUsers
Update-Database
```

---

## Vaihe 8: NuGet-paketit

### Miksi tämä vaihe?

JWT-autentikointi tarvitsee kaksi lisäpakettia: JWT Bearer -middlewaren autentikointiin ja BCrypt-kirjaston salasanojen hashaukseen.

### Mitä tehdään?

**Komentorivillä:**
```bash
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add package BCrypt.Net-Next
```

**Visual Studiolla:** Tools → NuGet Package Manager → Manage NuGet Packages → hae ja asenna:
- `Microsoft.AspNetCore.Authentication.JwtBearer`
- `BCrypt.Net-Next`

---

## Vaihe 9: JWT-asetukset

### Miksi tämä vaihe?

JWT-token allekirjoitetaan salaisella avaimella. Avain täytyy tallentaa turvallisesti — ei koodiin, eikä GitHubiin.

### Mitä tehdään?

**Lisää asetukset `appsettings.json`:**

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=productapi.db"
  },
  "JwtSettings": {
    "Issuer": "ProductApi",
    "Audience": "ProductApiUsers",
    "ExpirationMinutes": 60
  }
}
```

> **Huom:** Salainen avain (`SecretKey`) **ei** mene `appsettings.json`-tiedostoon, koska se commitoitaisiin vahingossa GitHubiin. Se tallennetaan User Secretsiin kehityksessä.

**Lisää salainen avain User Secretsiin:**

**Komentorivillä:**
```bash
dotnet user-secrets init
dotnet user-secrets set "JwtSettings:SecretKey" "tama-on-salainen-avain-joka-on-tarpeeksi-pitka-256-bittia"
```

**Visual Studiolla:** Klikkaa projektin nimeä Solution Explorerissa oikealla → Manage User Secrets → lisää:

```json
{
  "JwtSettings": {
    "SecretKey": "tama-on-salainen-avain-joka-on-tarpeeksi-pitka-256-bittia"
  }
}
```

> Avaimen täytyy olla vähintään 32 merkkiä pitkä (256 bittiä HMAC-SHA256:lle).

### Miten HMAC-SHA256 toimii?

HMAC-SHA256 on **allekirjoitusalgoritmi**, jota JWT käyttää varmistamaan tokenin aitouden. Se yhdistää kaksi asiaa:

1. **SHA-256** — hajautusfunktio (hash), joka muuttaa minkä tahansa datan kiinteän pituiseksi 256-bittiseksi sormenjäljeksi
2. **HMAC** (Hash-based Message Authentication Code) — mekanismi, joka lisää salaisen avaimen hashaukseen

```
Allekirjoituksen luonti (palvelin luo tokenin):

  HMAC-SHA256(
    base64(header) + "." + base64(payload),     ← tokenin sisältö
    "tama-on-salainen-avain-joka-on..."          ← salainen avain
  )
  = SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV...      ← allekirjoitus (signature)


Allekirjoituksen tarkistus (palvelin vastaanottaa tokenin):

  1. Lue header ja payload tokenista
  2. Laske HMAC-SHA256 uudelleen samalla salaisella avaimella
  3. Vertaa: täsmääkö laskettu allekirjoitus tokenin allekirjoitukseen?
     → Kyllä: token on aito ja muuttamaton → päästä läpi
     → Ei: joku on muuttanut tokenin sisältöä → hylkää (401)
```

**Miksi 256 bittiä (32 merkkiä)?**

SHA-256 tuottaa 256-bittisen hashin. Jos salainen avain on lyhyempi kuin hash, allekirjoituksen turvallisuus heikkenee — hyökkääjä voisi arvata avaimen brute force -hyökkäyksellä. Siksi avain on **vähintään yhtä pitkä** kuin algoritmin tuottama hash: 256 bittiä = 32 tavua = 32 ASCII-merkkiä.

| Jos joku yrittää... | Mitä tapahtuu |
|---------------------|---------------|
| Muuttaa payloadia (esim. `"role": "User"` → `"Admin"`) | Allekirjoitus ei täsmää → palvelin hylkää tokenin |
| Luoda oman tokenin ilman avainta | Ei voi laskea oikeaa allekirjoitusta → palvelin hylkää |
| Arvata avaimen (brute force) | 256-bittinen avain = 2²⁵⁶ mahdollisuutta → mahdotonta |

> **Yksinkertaisesti:** HMAC-SHA256 varmistaa, että **vain palvelin** (joka tietää salaisen avaimen) voi luoda ja tarkistaa tokeneja. Kukaan muu ei voi luoda validia tokenia tai muuttaa olemassa olevaa.

**Luo asetusluokka `Models/JwtSettings.cs`:**

```csharp
namespace ProductApi.Models;

public class JwtSettings
{
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 60;
}
```

---

## Vaihe 10: AuthService

### Miksi tämä vaihe?

Autentikointilogiikka kuuluu serviceen, aivan kuten tuotelogiikka on `ProductService`:ssä. `AuthService` hoitaa rekisteröinnin (salasanan hashaus), kirjautumisen (salasanan tarkistus) ja JWT-tokenin luonnin.

### Mitä tehdään?

**Luo `Services/IAuthService.cs`:**

```csharp
using ProductApi.Models;

namespace ProductApi.Services;

public interface IAuthService
{
    Task<User?> RegisterAsync(string email, string password, string role = "User");
    Task<string?> LoginAsync(string email, string password);
}
```

> **Huomaa:** `role`-parametrilla on oletusarvo `"User"`. Tavallinen rekisteröinti ei välitä roolia (oletusarvo riittää), mutta admin-rekisteröinti antaa arvon `"Admin"`.

**Luo `Services/AuthService.cs`:**

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ProductApi.Data;
using ProductApi.Models;

namespace ProductApi.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private readonly JwtSettings _jwtSettings;

    public AuthService(AppDbContext context, IConfiguration configuration)
    {
        _context = context;
        _jwtSettings = configuration.GetSection("JwtSettings").Get<JwtSettings>()!;
    }

    public async Task<User?> RegisterAsync(string email, string password, string role = "User")
    {
        var existing = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (existing != null)
            return null;

        var user = new User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = role
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        return user;
    }

    public async Task<string?> LoginAsync(string email, string password)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return null;

        return GenerateToken(user);
    }

    private string GenerateToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.ExpirationMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

### Mitä tässä tapahtuu?

**Rekisteröinti:**
- `BCrypt.Net.BCrypt.HashPassword(password)` — hashataan salasana, ei tallenneta alkuperäistä
- Tarkistetaan ettei sama sähköposti ole jo käytössä — tämä on **Service-tason validointi** (liiketoimintasääntö, ks. Vaihe 5)
- `role`-parametri mahdollistaa eri roolien luonnin (oletuksena `"User"`)

**Kirjautuminen:**
- `BCrypt.Net.BCrypt.Verify(password, user.PasswordHash)` — verrataan syötettyä salasanaa hashiin
- Jos täsmää, luodaan JWT-token **joka sisältää roolin**

**Token (ks. Vaihe 6):**
- `ClaimTypes.Role` — tokenin payload sisältää roolin, jolloin `[Authorize(Roles = "Admin")]` toimii automaattisesti
- Allekirjoitetaan salaisella avaimella
- Vanhenee määritetyn ajan kuluttua

---

## Vaihe 11: AuthController, DTO:t ja validointi

### Miksi tämä vaihe?

Controller tarjoaa HTTP-rajapinnan autentikointipalveluille. Tarvitsemme DTO:t pyyntöjen datalle — ja nyt lisäämme niihin **Data Annotations -validoinnin** (kuten Vaiheessa 5 opimme).

### Mitä tehdään?

**Luo `Models/AuthRequests.cs` validoinnilla:**

```csharp
using System.ComponentModel.DataAnnotations;

namespace ProductApi.Models;

public class RegisterRequest
{
    [Required(ErrorMessage = "Sähköposti on pakollinen")]
    [EmailAddress(ErrorMessage = "Virheellinen sähköpostiosoite")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Salasana on pakollinen")]
    [MinLength(8, ErrorMessage = "Salasanan on oltava vähintään 8 merkkiä")]
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required(ErrorMessage = "Sähköposti on pakollinen")]
    [EmailAddress(ErrorMessage = "Virheellinen sähköpostiosoite")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Salasana on pakollinen")]
    public string Password { get; set; } = string.Empty;
}
```

> **Huomaa Vaihe 5 käytännössä:** `[Required]` estää tyhjän emailin, `[EmailAddress]` varmistaa oikean muodon, `[MinLength(8)]` pakottaa salasanan vähimmäispituuden. ASP.NET Core palauttaa automaattisesti 400 Bad Request ja selkeät virheilmoitukset, **ennen kuin koodi pääsee AuthServiceen**.

**Luo `Controllers/AuthController.cs`:**

**Visual Studiolla:** Klikkaa `Controllers`-kansiota oikealla → Add → Class → `AuthController`.

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductApi.Models;
using ProductApi.Services;
using System.Security.Claims;

namespace ProductApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var user = await _authService.RegisterAsync(request.Email, request.Password);

        if (user == null)
            return Conflict("Sähköpostiosoite on jo käytössä.");

        return Ok(new { message = "Rekisteröinti onnistui.", email = user.Email });
    }

    [HttpPost("register-admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterAdmin(RegisterRequest request)
    {
        var user = await _authService.RegisterAsync(request.Email, request.Password, "Admin");

        if (user == null)
            return Conflict("Sähköpostiosoite on jo käytössä.");

        return Ok(new { message = "Admin-rekisteröinti onnistui.", email = user.Email, role = user.Role });
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var token = await _authService.LoginAsync(request.Email, request.Password);

        if (token == null)
            return Unauthorized("Väärä sähköposti tai salasana.");

        return Ok(new { token });
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Me()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var email = User.FindFirst(ClaimTypes.Email)?.Value;
        var role = User.FindFirst(ClaimTypes.Role)?.Value;

        return Ok(new { userId, email, role });
    }
}
```

### Mitä tässä tapahtuu?

- **`Register`** — Luo tavallisen käyttäjän (Role = `"User"`)
- **`RegisterAdmin`** — Luo admin-käyttäjän (Role = `"Admin"`) — huomaa kolmas parametri `"Admin"`
- **`Login`** — Palauttaa JWT-tokenin joka sisältää käyttäjän roolin
- **`Me`** — Lukee claimsit tokenista (ei tietokantakyselyä!)
- **`[ProducesResponseType(Status400BadRequest)]`** — Dokumentoi Swaggeriin, että Data Annotations voi palauttaa 400

> **Huomaa:** `RegisterAdmin`-endpoint on olemassa **oppimista varten**. Oikeassa sovelluksessa admin-käyttäjiä ei luotaisi julkisella endpointilla — vaan esim. seed-datana, admin-paneelin kautta tai olemassa olevan adminin toimesta.

---

## Vaihe 12: JWT-konfiguraatio Program.cs:ssä

### Miksi tämä vaihe?

ASP.NET Core täytyy konfiguroida tarkistamaan JWT-tokenit automaattisesti jokaisesta pyynnöstä. Tämä tarkoittaa JWT Bearer -middlewaren lisäämistä middleware-putkeen (kuten Vaiheessa 4 selitettiin).

### Mitä tehdään?

Korvaa koko `Program.cs` sisältö:

```csharp
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ProductApi.Data;
using ProductApi.Models;
using ProductApi.Repositories;
using ProductApi.Services;

var builder = WebApplication.CreateBuilder(args);

// Tietokanta
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// Repositoryt
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();

// Servicet
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IAuthService, AuthService>();

// JWT-asetukset
var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()!;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings.SecretKey))
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger JWT-tuella
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Kirjoita: Bearer {token}"
    });
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Middleware-putki — järjestyksellä on väliä! (ks. Vaihe 4)
app.UseHttpsRedirection();
app.UseAuthentication();   // 1. Kuka olet? (tarkistaa JWT-tokenin)
app.UseAuthorization();    // 2. Onko sinulla oikeus? (tarkistaa [Authorize])
app.MapControllers();

app.Run();
```

### Mitä tässä tapahtuu?

| Osa | Mitä tekee |
|-----|-----------|
| `AddAuthentication(JwtBearerDefaults.AuthenticationScheme)` | Rekisteröi JWT Bearer -autentikoinnin |
| `TokenValidationParameters` | Määrittää mitä tokenista tarkistetaan (issuer, audience, allekirjoitus, voimassaolo) |
| `AddAuthorization()` | Rekisteröi valtuutuspalvelun (`[Authorize]`-attribuutti) |
| `AddSwaggerGen(c => ...)` | Lisää Swagger UI:hin "Authorize"-napin, jolla token syötetään |
| `UseAuthentication()` | Middleware joka tarkistaa tokenin |
| `UseAuthorization()` | Middleware joka tarkistaa `[Authorize]`-attribuutin |

> **Muista Vaihe 4:** `UseAuthentication()` **ennen** `UseAuthorization()`. Ensin tunnistetaan, sitten valtuutetaan.

---

## Vaihe 13: Suojaa endpointit ja roolit

### Miksi tämä vaihe?

Nyt JWT-autentikointi on konfiguroitu. Enää tarvitsee merkitä mitkä endpointit vaativat kirjautumisen — ja **millä roolilla**. Tuotteiden lukeminen on julkista, mutta luominen, muokkaaminen ja poistaminen vaatii **admin-roolin**.

### [Authorize] vs. [Authorize(Roles = "Admin")]

ASP.NET Core tarjoaa kaksi suojaustasoa:

| Attribuutti | Mitä tarkistaa | Virhekoodi |
|------------|----------------|-----------|
| `[Authorize]` | Onko käyttäjä kirjautunut (mikä tahansa validi token) | 401 Unauthorized |
| `[Authorize(Roles = "Admin")]` | Onko käyttäjä kirjautunut **JA** onko rooli `"Admin"` | 401 tai 403 Forbidden |

- **401 Unauthorized** = "Et kertonut kuka olet" (token puuttuu tai on virheellinen)
- **403 Forbidden** = "Tiedän kuka olet, mutta et saa tehdä tätä" (rooli ei riitä)

### Mitä tehdään?

Lisää `[Authorize(Roles = "Admin")]` `ProductsController`:n kirjoitusendpointteihin ja tarvittava `using`:

```csharp
using Microsoft.AspNetCore.Authorization;
```

```csharp
[Authorize(Roles = "Admin")]
[HttpPost]
[ProducesResponseType(typeof(ProductResponse), StatusCodes.Status201Created)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public async Task<ActionResult<ProductResponse>> Create(CreateProductRequest request)
{
    // ... sama koodi kuin ennen
}

[Authorize(Roles = "Admin")]
[HttpPut("{id}")]
[ProducesResponseType(typeof(ProductResponse), StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public async Task<ActionResult<ProductResponse>> Update(int id, UpdateProductRequest request)
{
    // ... sama koodi kuin ennen
}

[Authorize(Roles = "Admin")]
[HttpDelete("{id}")]
[ProducesResponseType(StatusCodes.Status204NoContent)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public async Task<IActionResult> Delete(int id)
{
    // ... sama koodi kuin ennen
}
```

### Mitä tässä tapahtuu?

- **Metodien sisäinen koodi ei muutu lainkaan!** Ainoa muutos on attribuutin lisääminen.
- `[Authorize(Roles = "Admin")]` tarkistaa, onko tokenin `role`-claim arvoltaan `"Admin"`.
- ASP.NET Core lukee roolin automaattisesti JWT:n claimsista — sinun ei tarvitse kirjoittaa mitään koodia tätä varten.
- Middleware-putki (Vaihe 4) hoitaa kaiken: `UseAuthentication` lukee tokenin → `UseAuthorization` tarkistaa roolin → controller suoritetaan vain jos kaikki on OK.

---

## Vaihe 14: Testaaminen Swaggerilla

### Mitä tehdään?

**Komentorivillä:**
```bash
dotnet run
```

**Visual Studiolla:** Paina F5.

**1. Testaa validointi (Vaihe 5):**
- `POST /api/auth/register` bodyllä `{ "email": "ei-email", "password": "ab" }` → **400 Bad Request** (virheelliset kentät)
- `POST /api/products` bodyllä `{ "name": "", "price": -5 }` → **400 Bad Request** (Data Annotations)

**2. Testaa ilman tokenia:**
- `POST /api/products` → **401 Unauthorized** (ei tokenia)
- `GET /api/products` → **200 OK** (julkinen, toimii ilman tokenia)

**3. Rekisteröidy tavallisena käyttäjänä:**
- Swagger → `POST /api/auth/register`
- Body: `{ "email": "testi@example.com", "password": "Salasana123" }`

**4. Kirjaudu sisään:**
- Swagger → `POST /api/auth/login`
- Sama email ja salasana → kopioi `token`-arvo

**5. Lisää token Swaggeriin:**
- Klikkaa Swaggerin yläkulmassa **"Authorize"** -nappia
- Kirjoita kenttään: `Bearer eyJhbGciO...` (Bearer + välilyönti + token)
- Klikkaa "Authorize"

**6. Testaa roolia — tavallinen käyttäjä:**
- `POST /api/products` → **403 Forbidden** (olet kirjautunut, mutta et ole admin!)
- `GET /api/auth/me` → Näet `"role": "User"`

**7. Luo admin-käyttäjä:**
- Poista token Swaggerista (Logout)
- `POST /api/auth/register-admin` — Body: `{ "email": "admin@example.com", "password": "Admin12345" }`
- `POST /api/auth/login` — Kirjaudu adminina → kopioi uusi token → lisää Swaggeriin

**8. Testaa roolia — admin:**
- `POST /api/products` → **201 Created** (admin saa luoda tuotteita!)
- `GET /api/auth/me` → Näet `"role": "Admin"`

**9. Testaa paginointi:**
- Luo useita tuotteita (admin-tokenilla)
- `GET /api/products?page=1&pageSize=2` → Sivutettu vastaus metadatalla

> **Yhteenveto testistä:** Kolme eri suojaustasoa toimivat yhdessä:
> - **Validointi** (Vaihe 5) → 400 virheellisillä syötteillä
> - **Autentikointi** → 401 ilman tokenia
> - **Valtuutus + roolit** → 403 väärällä roolilla, 200/201 oikealla roolilla

---

## Yhteenveto — Mitä opimme?

| Käsite | Mitä opittiin |
|--------|---------------|
| **Paginointi** | Suurten listojen jakaminen sivuihin — `Skip`, `Take`, `MaxPageSize` |
| `PagedResult<T>` | Geneerinen sivutusluokka metadatalla + sisäänrakennetut rajat |
| **Middleware** | Pyynnön kulku putken läpi — `UseAuthentication` → `UseAuthorization` → `MapControllers` |
| Lyhytsulku | Middleware voi palauttaa vastauksen suoraan (401, 403) ilman controlleria |
| **Validointi** | Syötteiden tarkistaminen eri tasoilla — Data Annotations (muoto) vs. Service (logiikka) |
| Data Annotations | `[Required]`, `[EmailAddress]`, `[Range]` — automaattinen 400 Bad Request |
| **JWT** | Tilaton token: Header.Payload.Signature — palvelin ei tallenna sessioita |
| Claims | Käyttäjätieto tokenin payloadissa — `nameid`, `email`, `role` |
| BCrypt | Salasanojen yksisuuntainen hashaus — hash + salt, ei alkuperäistä salasanaa |
| **Roolipohjainen valtuutus** | `[Authorize(Roles = "Admin")]` — 401 (ei tokenia) vs. 403 (väärä rooli) |
| User Secrets | Salaisuuksien hallinta — JWT-avain ei commitoida GitHubiin |

---

# Itsenäiset harjoitukset

Nämä harjoitukset soveltavat ohjatussa osiossa opittuja asioita **uusiin konteksteihin**. Mallivastaukset löydät `Solution/`-kansiosta kun olet ensin yrittänyt itse.

---

## Harjoitus 1: Suojaa CategoriesController — perus-autentikointi

Lisää `CategoriesController`:iin autentikointi **ilman rooleja** — kuka tahansa kirjautunut käyttäjä (User tai Admin) voi luoda ja poistaa kategorioita.

**Periaate:**
- **GET**-metodit → **julkisia** — kaikki voivat lukea kategorioita
- **POST** ja **DELETE** → **suojattuja** `[Authorize]`:lla (ei roolia)

**Mitä tehdään:**
1. Lisää `using Microsoft.AspNetCore.Authorization;` tiedoston alkuun
2. Lisää `[Authorize]`-attribuutti `Create`- ja `Delete`-metodeihin
3. Lisää `[ProducesResponseType(StatusCodes.Status401Unauthorized)]` suojattuihin endpointteihin

**Testaa Swaggerilla:**
- `POST /api/categories` ilman tokenia → **401 Unauthorized**
- Kirjaudu tavallisena käyttäjänä → `POST /api/categories` → **201 Created** (toimii ilman admin-roolia!)

> **Huomaa ero:** `ProductsController` vaatii `[Authorize(Roles = "Admin")]` (vain admin), mutta `CategoriesController` käyttää `[Authorize]` (kuka tahansa kirjautunut). Tämä on tyypillinen malli: eri resurssit vaativat eri suojaustasoja.

---

## Harjoitus 2: Roolipohjainen suojaus — vain admin voi poistaa kategorioita

Päivitä `CategoriesController`:n suojausta niin, että kategorian **luominen** vaatii kirjautumisen, mutta **poistaminen** vaatii admin-roolin.

**Mitä tehdään:**
1. `Create`-metodi: pidä `[Authorize]` (kuka tahansa kirjautunut)
2. `Delete`-metodi: vaihda `[Authorize(Roles = "Admin")]`
3. Lisää `[ProducesResponseType(StatusCodes.Status403Forbidden)]` `Delete`-metodiin

**Testaa Swaggerilla:**
- Kirjaudu tavallisena käyttäjänä → `POST /api/categories` → **201 Created**
- Sama käyttäjä → `DELETE /api/categories/1` → **403 Forbidden**
- Kirjaudu adminina → `DELETE /api/categories/1` → **204 No Content**

---

## Harjoitus 3: Validointi — lisää Data Annotations muihin DTO:ihin

Ohjatussa osiossa lisäsimme validoinnin `CreateProductRequest`:iin ja `AuthRequests`:iin (Vaiheet 5 ja 11). Lisää nyt vastaava validointi **muihin DTO:ihin**.

**Päivitä `UpdateProductRequest`:**
- `Name`: `[Required]`, `[StringLength(200)]`
- `Description`: `[StringLength(1000)]`
- `Price`: `[Range(0.01, 99999.99)]`
- `CategoryId`: `[Range(1, int.MaxValue)]`

**Päivitä `CreateCategoryRequest`:**
- `Name`: `[Required]`, `[StringLength(100)]`

**Päivitä `UpdateCategoryRequest`:**
- `Name`: `[Required]`, `[StringLength(100)]`

**Testaa:** Lähetä virheellinen pyyntö (tyhjä nimi, negatiivinen hinta) → 400 Bad Request automaattisilla virheilmoituksilla.

> **Muista Vaihe 5:** `[ApiController]`-attribuutti hoitaa validoinnin automaattisesti. Sinun ei tarvitse lisätä yhtään koodiriviä controlleriin — pelkät attribuutit DTO-luokissa riittävät.

---

## Harjoitus 4: Paginointi Categories-endpointtiin

Lisää paginointi `CategoriesController`:iin samalla periaatteella kuin `ProductsController`:iin (ks. Ohjattu osio A, Vaiheet 1-3).

**Toteuta koko ketju:**

1. **Repository:** Lisää `ICategoryRepository`:iin `GetPagedAsync(int page, int pageSize)` ja toteuta se `CategoryRepository`:ssa (`CountAsync`, `OrderBy`, `Skip`, `Take`)
2. **Service:** Lisää `ICategoryService`:iin `GetAllPagedAsync(int page, int pageSize)` ja toteuta se `CategoryService`:ssa (validointi `PagedResult<T>.MaxPageSize`:lla, tuple-purku, `PagedResult<CategoryResponse>`)
3. **Controller:** Päivitä `CategoriesController`:n `GetAll`-metodi käyttämään `[FromQuery]`-parametreja ja `GetAllPagedAsync`-metodia

**Testaa:** `GET /api/categories?page=1&pageSize=2` → sivutettu vastaus metadatalla.

---

## Harjoitus 5: Teoriakysymykset

Vastaa tiedoston [`questions.md`](questions.md) kysymyksiin **omin sanoin**. Kysymykset kattavat viisi aihealuetta:

1. **Paginointi** — miksi, miten, metadata
2. **Salasanan suojaus** — hashaus vs. salaus, BCrypt
3. **JWT-token** — rakenne, claims, tilattomuus
4. **Middleware** — putki, järjestys, `[Authorize]`
5. **Turvallisuus** — salainen avain, payload, autentikointi vs. valtuutus

> **Vinkki:** Jos jokin kysymys tuntuu vaikealta, palaa lukemaan ohjatun osion selityksiä tai [JWT-teoriamateriaalia](https://github.com/xamk-mire/Xamk-wiki/blob/main/C%23/fin/04-Advanced/Authentication/JWT.md). Mallivastaukset löydät tiedostosta [`Solution/questions.md`](Solution/questions.md) — vertaa omia vastauksiasi niihin **vasta kun olet ensin vastannut itse**.

---

## Itsearviointi — kuinka pitkälle pääsit?

Käytä tätä listaa oman edistymisesi seurantaan:

| Taso | Mitä sait tehtyä |
|------|-----------------|
| **Perus** | Ohjatut vaiheet (1-14) toteutettu: paginointi, validointi, JWT-autentikointi ja roolipohjainen suojaus toimivat |
| **Hyvä** | Edellisen lisäksi: Harjoitukset 1-3 (CategoriesController suojattu, roolipohjainen Delete, validointi muissa DTO:issa) |
| **Erinomainen** | Edellisten lisäksi: Harjoitukset 4-5 (Categories-paginointi koko ketjussa, teoriakysymykset vastattu ja ymmärretty) |

> Kaikkiin tasoihin pääseminen ei ole pakollista. Tärkeintä on, että **ymmärrät mitä teit ja miksi** — ei pelkkä koodin kopioiminen.

---

## Mallivastaukset (`Solution/`)

`Solution/`-kansiosta löytyy:

- **Koko toimiva projekti** ([`Solution/ProductApi/`](Solution/ProductApi/)) — kaikki kooditiedostot valmiina, sisältäen:
  - Ohjattu osio: paginointi + validointi + JWT-autentikointi + roolipohjainen suojaus
  - Harjoitus 1-2: CategoriesController suojattu (`[Authorize]` + admin-rooli Deletelle)
  - Harjoitus 3: Data Annotations kaikissa DTO:issa
  - Harjoitus 4: Categories-paginointi koko ketjussa (Repository → Service → Controller)
- **Teoriakysymysten mallivastaukset** — [`Solution/questions.md`](Solution/questions.md)

**Näin käytät mallivastauksia:**

1. **Tee ensin itse.** Käy läpi ohjatut vaiheet ja itsenäiset harjoitukset oman ymmärryksesi pohjalta.
2. **Vertaa omaa ratkaisuasi** mallivastauksiin vasta kun olet valmis tai jumiudut.
3. **Vastaa teoriakysymyksiin** ([`questions.md`](questions.md)) omin sanoin ennen mallivastausten lukemista. Vertaa sitten omia vastauksiasi mallivastauksiin ja korjaa/täydennä tarvittaessa.
4. **Kirjaa ylös** asiat, joita et täysin ymmärtänyt — nämä käsitellään opettajan kanssa.

---

## Palauttaminen

Palauta Learnissä:

1. **Linkki GitHub-repoosi**, jossa tehtävä on tehtynä
2. **Teoriavastaukset** — `questions.md`-tiedosto täytettynä (lisää repoon tai palauta erikseen)
3. **Lyhyt viesti opettajalle**, jossa kerrot:
   - Mitkä osat sait tehtyä (ohjattu osio, mitkä itsenäiset harjoitukset)
   - **Kysymyksiä** asioista, joita et täysin ymmärtänyt — opettaja auttaa näissä

> Tehtävän tarkoitus on **oppia**, ei saada "täydellistä" palautusta. Mallivastaukset ovat sinua varten — käytä niitä rohkeasti. Jos jokin jäi epäselväksi mallivastauksista huolimatta, se on juuri se asia, josta opettaja haluaa kuulla!

---

## Tuki ja hyödylliset linkit

### Teoria-aineisto
- [JWT (JSON Web Token)](https://github.com/xamk-mire/Xamk-wiki/blob/main/C%23/fin/04-Advanced/Authentication/JWT.md) — JWT:n rakenne ja toteutus
- [HTTP-statuskoodit](https://github.com/xamk-mire/Xamk-wiki/blob/main/C%23/fin/04-Advanced/WebAPI/HTTP-Reference.md) — 401 vs. 403

### Viralliset dokumentaatiot
- [Microsoft: JWT Authentication in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/jwt-authn)
- [Microsoft: ASP.NET Core Middleware](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/middleware)

### Hyödylliset komennot

```bash
# Käynnistä sovellus
dotnet run

# Luo migraatio
dotnet ef migrations add MigrationName

# Päivitä tietokanta
dotnet ef database update

# Lisää User Secret
dotnet user-secrets set "JwtSettings:SecretKey" "your-secret-key-here"
```
