# Vaihe 4: Paginointi ja Autentikointi — Mallivastaukset

> Nämä ovat **mallivastauksia**. Vastaa ensin itse [questions.md](../questions.md)-tiedostoon, ja vertaa sitten omia vastauksiasi näihin. Tärkeintä on ymmärtäminen, ei sanamuoto.

---

## Osa 1: Paginointi

### Kysymys 1: Miksi paginointi?

Miksi kaikkien tuotteiden palauttaminen yhdellä pyynnöllä on ongelma?

**Vastaus:**

1. **Suorituskyky** — Jos tietokannassa on 10 000 tuotetta, `SELECT * FROM Products` lataa kaikki muistiin ja lähettää ne verkon yli. Tämä on hidasta ja kuormittaa sekä palvelinta, tietokantaa että asiakasta.
2. **Verkkoliikenne** — Suuri JSON-vastaus (megatavuja) hidastaa vastausta ja voi aiheuttaa aikakatkon.
3. **Käyttökokemus** — Käyttäjä ei koskaan tarvitse 10 000 tuotetta näkyviin kerralla. Sivutusnapit tai "lataa lisää" -nappi on paljon parempi UX.
4. **Muistinkäyttö** — Kaikki entiteetit ladataan muistiin kerralla, mikä voi aiheuttaa muistiongelmia palvelimella.

---

### Kysymys 2: Skip ja Take

Selitä miten `Skip((page - 1) * pageSize).Take(pageSize)` toimii.

**Vastaus:**

`Skip` ohittaa tietyn määrän rivejä ja `Take` hakee seuraavat N riviä. EF Core kääntää nämä SQL:n `OFFSET` ja `LIMIT` -lauseiksi, joten tietokanta tekee työn — kaikki rivit eivät lataudu muistiin.

Esimerkki: `page = 3`, `pageSize = 10`:
- `Skip((3 - 1) * 10)` = `Skip(20)` — ohita ensimmäiset 20 riviä
- `Take(10)` — hae rivit 21–30
- SQL: `SELECT * FROM Products ORDER BY Id OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY`

---

### Kysymys 3: Paginoinnin metadata

Miksi pelkkä tuotelista ei riitä — miksi palautetaan myös metadata?

**Vastaus:**

Ilman metadataa asiakas ei tiedä:
- **Monta sivua on yhteensä** (`totalPages`) — tarvitaan sivutusnapit (1, 2, 3, ... N)
- **Onko seuraavaa sivua** (`hasNextPage`) — tarvitaan "Seuraava"-napin näyttämiseen/piilottamiseen
- **Monta tuotetta yhteensä** (`totalCount`) — tarvitaan käyttäjälle näytettävään tietoon (esim. "Näytetään 21–30 / 53 tuotteesta")

Pelkällä listalla asiakas voisi vain arvata onko lisää sivuja (esim. "jos lista on tyhjä, sivuja ei ole enää") — tämä on epäluotettavaa ja huonoa UX:ää.

---

## Osa 2: Salasanan suojaus

### Kysymys 4: Miksi ei plain text?

**Vastaus:**

Jos salasanat ovat tietokannassa selkokielisinä ja tietokanta vuotaa (tietomurto, varmuuskopion vuoto, SQL-injektio), hyökkääjä saa **kaikkien käyttäjien salasanat suoraan**. Koska monet käyttäjät käyttävät samaa salasanaa useissa palveluissa, yksi vuoto vaarantaa heidän kaikki tilinsä.

Hashattuna salasanat ovat turvassa — vaikka hyökkääjä saa hashin, hän ei voi johtaa alkuperäistä salasanaa siitä (yksisuuntainen funktio).

---

### Kysymys 5: Hashaus vs. salaus

**Vastaus:**

- **Salaus** (encryption) on **kaksisuuntainen**: datan voi salata ja purkaa avaimella takaisin alkuperäiseksi. Jos avain vuotaa, kaikki salatut salasanat paljastuvat.
- **Hashaus** (hashing) on **yksisuuntainen**: hashista ei voi laskea alkuperäistä salasanaa. Edes palvelimen ylläpitäjä ei voi nähdä käyttäjien salasanoja.

Hashaus on oikea tapa salasanoille, koska palvelimen **ei koskaan tarvitse tietää alkuperäistä salasanaa** — riittää, että voi tarkistaa vastaako käyttäjän syöttämä salasana tallennettu hashia.

BCrypt lisää automaattisesti **suolan** (salt) jokaiseen hashiin, mikä tarkoittaa, että kaksi samaa salasanaa tuottavat eri hashit. Tämä estää sateenkaaritauluhyökkäykset (rainbow table attack).

---

### Kysymys 6: BCrypt.Verify

**Vastaus:**

BCryptin hash sisältää **suolan** (random salt) osana hashia. Kun `Verify` kutsutaan:

1. Se lukee suolan tallennetun hashin alusta
2. Hashaa syötetyn salasanan samalla suolalla ja algoritmilla
3. Vertaa tulosta tallennettuun hashiin
4. Jos ne täsmäävät → salasana on oikea

Alkuperäistä salasanaa ei tarvita — riittää, että voidaan toistaa sama hashausprosessi. Tämä on yksisuuntaisen hashauksen perusperiaate.

---

## Osa 3: JWT-token

### Kysymys 7: JWT:n rakenne

**Vastaus:**

JWT koostuu kolmesta osasta eroteltuina pisteillä: `xxxxx.yyyyy.zzzzz`

1. **Header** — Sisältää algoritmin (esim. HS256) ja tokenin tyypin (JWT). Base64-koodattu.
2. **Payload** — Sisältää claimsit (käyttäjätieto): user ID, email, rooli, vanhentumisaika jne. Base64-koodattu.
3. **Signature** — Allekirjoitus, joka luodaan headerista, payloadista ja salaisesta avaimesta. Varmistaa, ettei tokenia ole muutettu.

---

### Kysymys 8: Claims

**Vastaus:**

Claims ovat avain-arvo -pareja, jotka sisältävät tietoa käyttäjästä tokenin sisällä. Ne "väittävät" jotain käyttäjästä (esim. "tämä käyttäjä on admin").

Tässä harjoituksessa tokeniin lisätään kolme claimia:
1. `ClaimTypes.NameIdentifier` — käyttäjän ID (esim. `"5"`)
2. `ClaimTypes.Email` — käyttäjän sähköposti (esim. `"testi@example.com"`)
3. `ClaimTypes.Role` — käyttäjän rooli (esim. `"User"` tai `"Admin"`)

Palvelin lukee nämä claimsit tokenista `User.FindFirst(ClaimTypes.Email)` -kutsulla ilman tietokantakyselyä.

---

### Kysymys 9: Tilattomuus

**Vastaus:**

**Tilaton (stateless)** tarkoittaa, että palvelin **ei tallenna kirjautumistilaa** mihinkään. Kaikki tarvittava tieto (kuka käyttäjä on, mikä rooli, milloin token vanhenee) on tokenin sisällä. Jokainen pyyntö on itsenäinen.

**Sessiopohjainen autentikointi** (stateful) toimii eri tavalla: palvelin luo session (istunnon) ja tallentaa sen muistiin tai tietokantaan. Asiakas saa session ID:n evästeessä. Jokaisen pyynnön yhteydessä palvelin hakee session tiedot muistista.

| | JWT (tilaton) | Sessio (tilallinen) |
|---|---|---|
| **Tila palvelimella** | Ei mitään | Session-olio muistissa/tietokannassa |
| **Skaalautuvuus** | Helppo — mikä tahansa palvelin voi tarkistaa tokenin | Vaikea — session pitää jakaa palvelimien välillä |
| **Tokenin mitätöinti** | Vaikea — token on validi kunnes vanhenee | Helppo — poista session palvelimelta |

---

### Kysymys 10: Tokenin vanhentuminen

**Vastaus:**

Vanhentumisaika (`exp`) rajoittaa vahinkoa, jos token vuotaa. Jos token on ikuisesti voimassa:
- **Vuotanut token** — hyökkääjä voi käyttää sitä loputtomasti
- **Oikeuksien muutos** — jos käyttäjän rooli muuttuu (esim. admin → user), vanha token antaa edelleen admin-oikeudet
- **Käyttäjän poistaminen** — poistettu käyttäjä voi yhä käyttää palvelua vanhan tokenin avulla

Tyypillinen vanhentumisaika on 15–60 minuuttia. Lyhyempi = turvallisempi, mutta käyttäjän pitää kirjautua useammin.

---

## Osa 4: Middleware ja ASP.NET Core -autentikointi

### Kysymys 11: Middleware-putki

**Vastaus:**

Middleware on komponentti, joka käsittelee HTTP-pyyntöä ja -vastausta ASP.NET Coressa. Middlewaret muodostavat **putken** (pipeline), jonka läpi jokainen pyyntö kulkee järjestyksessä:

```
HTTP-pyyntö → Middleware 1 → Middleware 2 → Middleware 3 → Endpoint (Controller)
HTTP-vastaus ← Middleware 1 ← Middleware 2 ← Middleware 3 ← Endpoint
```

Jokainen middleware voi:
1. Tehdä jotain pyyntöön (tarkistaa, lokittaa, muokata)
2. Välittää pyynnön seuraavalle middlewarelle
3. TAI palauttaa vastauksen suoraan (esim. 401 ilman tokenia)

Esimerkkejä: `UseHttpsRedirection` ohjaa HTTP → HTTPS, `UseAuthentication` tarkistaa JWT-tokenin, `UseAuthorization` tarkistaa onko käyttäjällä oikeus.

---

### Kysymys 12: UseAuthentication ja UseAuthorization

**Vastaus:**

`UseAuthentication` **tunnistaa** käyttäjän — se tarkistaa JWT-tokenin ja asettaa `User`-olion (ClaimsPrincipal), joka sisältää claimsit.

`UseAuthorization` **valtuuttaa** käyttäjän — se tarkistaa onko endpointissa `[Authorize]`-attribuutti ja onko tunnistetulla käyttäjällä oikeus.

Jos ne ovat **väärässä järjestyksessä** (UseAuthorization ensin), valtuutuskerros yrittää tarkistaa oikeuksia ennen kuin käyttäjä on tunnistettu. Tuloksena **kaikki `[Authorize]`-endpointit palauttavat 401**, koska `User`-olio on tyhjä (tokenia ei ole vielä tarkistettu).

---

### Kysymys 13: [Authorize]-attribuutti

**Vastaus:**

`[Authorize]` merkitsee endpointin **suojatuksi** — vain tunnistetut käyttäjät (joilla on voimassa oleva JWT-token) voivat kutsua sitä.

Jos käyttäjä lähettää pyynnön **ilman tokenia** tai **virheellisellä tokenilla**, palautetaan **401 Unauthorized**. Middleware hylkää pyynnön eikä se koskaan pääse controller-metodiin.

---

### Kysymys 14: 401 vs. 403

- **401 Unauthorized:** Käyttäjä **ei ole tunnistettu** — tokeni puuttuu, on vanhentunut tai virheellinen. Esimerkki: `POST /api/products` ilman tokenia → 401.

- **403 Forbidden:** Käyttäjä **on tunnistettu** mutta hänellä **ei ole oikeutta** kyseiseen operaatioon. Esimerkki: Tavallinen käyttäjä (Role = "User") yrittää kutsua `[Authorize(Roles = "Admin")]` -endpointtia → 403.

Yksinkertaisesti: 401 = "kuka olet?" (et kertonut), 403 = "tiedän kuka olet, mutta et saa tehdä tätä".

---

## Osa 5: Turvallisuus

### Kysymys 15: Salainen avain

**Vastaus:**

`appsettings.json` commitoidaan Git-repositorioon, joten se on näkyvissä kaikille joilla on pääsy repoon (tai julkisissa repoissa kaikille). Jos salainen avain päätyy GitHubiin:

1. **Kuka tahansa voi luoda valideja tokeneita** — hyökkääjä voi generoida tokenin millä tahansa roolilla (esim. Admin) ja päästä käsiksi suojattuihin endpointteihin.
2. **Kaikki olemassa olevat tokenit ovat vaarassa** — avaimella voi myös lukea ja muokata tokeneita.

User Secrets tallentaa avaimen **käyttäjäprofiiliin** (ei projektin kansioon), joten se ei koskaan päädy Gitiin. Tuotannossa avain tallennetaan ympäristömuuttujiin tai Azure Key Vaultiin.

---

### Kysymys 16: Payload ei ole salattu

**Vastaus:**

JWT:n payload on **Base64-koodattu**, ei salattu. Kuka tahansa voi dekoodata sen (esim. jwt.io -sivustolla). Siksi:

**Saa laittaa:** Käyttäjän ID, sähköposti, rooli, tokenin vanhentumisaika — tietoa, joka ei ole arkaluontoista mutta jota palvelin tarvitsee käyttäjän tunnistamiseen.

**Ei saa laittaa:** Salasanaa, luottokorttitietoja, henkilötunnusta, yksityisiä tietoja — mitään, mikä olisi haitallista jos joku lukee sen.

Allekirjoitus (signature) suojaa tokenin **eheyttä** (ei ole muutettu), mutta **ei suojaa sisältöä**.

---

### Kysymys 17: Autentikointi vs. valtuutus

**Vastaus:**

- **Autentikointi** (authentication) = **kuka olet?** — Käyttäjän tunnistaminen. Esimerkki: Käyttäjä kirjautuu sisään (`POST /api/auth/login`) ja saa JWT-tokenin. Seuraavissa pyynnöissä `UseAuthentication`-middleware tarkistaa tokenin ja tunnistaa käyttäjän.

- **Valtuutus** (authorization) = **mitä saat tehdä?** — Käyttäjän oikeuksien tarkistaminen. Esimerkki: `[Authorize]`-attribuutti tarkistaa, onko tunnistettu käyttäjä olemassa. `[Authorize(Roles = "Admin")]` tarkistaa onko käyttäjä admin.

Autentikointi tulee aina ensin — et voi tarkistaa oikeuksia, jos et tiedä kuka käyttäjä on.

---
