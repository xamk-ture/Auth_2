# Vaihe 4: Paginointi ja Autentikointi — Teoriakysymykset

Vastaa alla oleviin kysymyksiin omin sanoin. Kirjoita vastauksesi kysymysten alle.

> **Vinkki:** Jos jokin kysymys tuntuu vaikealta, palaa lukemaan [JWT-teoriamateriaalin](https://github.com/xamk-mire/Xamk-wiki/blob/main/C%23/fin/04-Advanced/Authentication/JWT.md).

---

## Osa 1: Paginointi

### Kysymys 1: Miksi paginointi?

Miksi kaikkien tuotteiden palauttaminen yhdellä pyynnöllä on ongelma? Anna vähintään kaksi konkreettista haittaa.

**Vastaus:**


---

### Kysymys 2: Skip ja Take

Selitä miten `Skip((page - 1) * pageSize).Take(pageSize)` toimii. Anna esimerkki: jos `page = 3` ja `pageSize = 10`, mitkä rivit haetaan?

**Vastaus:**


---

### Kysymys 3: Paginoinnin metadata

Miksi pelkkä tuotelista ei riitä — miksi palautetaan myös `totalCount`, `totalPages`, `hasNextPage` jne.? Mitä hyötyä näistä on asiakkaalle (frontend)?

**Vastaus:**


---

## Osa 2: Salasanan suojaus

### Kysymys 4: Miksi ei plain text?

Miksi salasanaa ei saa tallentaa tietokantaan sellaisenaan (plain text)? Mitä tapahtuu jos tietokanta vuotaa?

**Vastaus:**


---

### Kysymys 5: Hashaus vs. salaus

Salasana **hashataan** BCryptillä eikä **salata**. Mitä eroa näillä on? Miksi hashaus on oikea tapa salasanoille?

**Vastaus:**


---

### Kysymys 6: BCrypt.Verify

Miten `BCrypt.Net.BCrypt.Verify(password, passwordHash)` toimii? Miten se voi tarkistaa salasanan oikeellisuuden vaikka alkuperäistä salasanaa ei ole tallennettu?

**Vastaus:**


---

## Osa 3: JWT-token

### Kysymys 7: JWT:n rakenne

JWT koostuu kolmesta osasta eroteltuina pisteillä. Nimeä ne ja selitä lyhyesti mitä kukin sisältää.

**Vastaus:**


---

### Kysymys 8: Claims

Mitä `claims` tarkoittavat JWT:ssa? Anna esimerkki kolmesta claimista jotka tässä harjoituksessa lisätään tokeniin.

**Vastaus:**


---

### Kysymys 9: Tilattomuus

JWT-autentikointi on **tilatonta** (stateless). Mitä tämä tarkoittaa? Miten se eroaa sessiopohjaisesta autentikoinnista, jossa palvelin tallentaa kirjautumistilan?

**Vastaus:**


---

### Kysymys 10: Tokenin vanhentuminen

Miksi JWT-tokenilla on vanhentumisaika (`exp`)? Mitä haittaa olisi jos token ei vanhenisi koskaan?

**Vastaus:**


---

## Osa 4: Middleware ja ASP.NET Core -autentikointi

### Kysymys 11: Middleware-putki

Mitä middleware tarkoittaa ASP.NET Coressa? Selitä omin sanoin miten HTTP-pyyntö kulkee middleware-putken läpi.

**Vastaus:**


---

### Kysymys 12: UseAuthentication ja UseAuthorization

Miksi `app.UseAuthentication()` täytyy olla ennen `app.UseAuthorization()` `Program.cs`:ssä? Mitä tapahtuu jos ne ovat väärässä järjestyksessä?

**Vastaus:**


---

### Kysymys 13: [Authorize]-attribuutti

Mitä `[Authorize]`-attribuutti tekee endpointissa? Mikä statuskoodi palautetaan jos käyttäjä lähettää pyynnön ilman tokenia?

**Vastaus:**


---

### Kysymys 14: 401 vs. 403

Selitä ero näiden kahden statuskoodin välillä autentikoinnin kontekstissa:

- **401 Unauthorized:**
- **403 Forbidden:**

Anna esimerkki tilanteesta missä kukin palautetaan.

---

## Osa 5: Turvallisuus

### Kysymys 15: Salainen avain

Miksi JWT:n salainen avain (`SecretKey`) tallennetaan User Secretsiin eikä `appsettings.json`-tiedostoon? Mitä tapahtuisi jos avain päättyisi GitHubiin?

**Vastaus:**


---

### Kysymys 16: Payload ei ole salattu

JWT:n payload on vain Base64-koodattu — kuka tahansa voi lukea sen. Mitä tietoa tokeniin saa laittaa ja mitä ei? Miksi?

**Vastaus:**


---

### Kysymys 17: Autentikointi vs. valtuutus

Selitä ero **autentikoinnin** (authentication) ja **valtuutuksen** (authorization) välillä. Anna käytännön esimerkki kummastakin tästä harjoituksesta.

**Vastaus:**


---
