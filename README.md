# CIBN API for Odoo — .NET

An ASP.NET Core (.NET 10) port of the Node/Express/TypeORM `cibn-api-for-odoo` service. It exposes the same HTTP API
(routes, status codes, JSON shapes, encrypted eBills payloads), reads the same two SQL Server databases, and uses the
**same environment variable names**, so an existing `.env` file or Azure *Application settings* work unchanged.

## Docs

With the app running, the API documentation (Swagger UI) is at:

```sh
http://localhost:3000/api-docs/
```

## Getting started

Requirements: the **.NET 10 SDK** (runtime **10.0.16 or newer** — earlier 10.0.x releases have a published
denial-of-service advisory), network access to the SQL Server databases, and on Linux the `libicu` package
(`Microsoft.Data.SqlClient` does not work in globalization-invariant mode).

```sh
cp .env.example .env        # or copy the .env you already use with the Node version, as is
dotnet run --project src/Cibn.Api
```

The app listens on `PORT` (default **3000**). Settings are read from real environment variables first, then from a
`.env` file found in the working directory (or a parent). `.env` parsing follows Node's `dotenv` exactly (same grammar,
no `$VAR` interpolation, existing environment variables are never overridden).

| Variable | Purpose |
| --- | --- |
| `DB_HOST` `DB_PORT` `DB_USER` `DB_PASSWORD` `DB_NAME` | main CIBN database (members, payments, outstandings, …) |
| `JOURNAL_DB_HOST` `JOURNAL_DB_PORT` `JOURNAL_DB_USER` `JOURNAL_DB_PASSWORD` `JOURNAL_DB_NAME` | journal database |
| `JWT_SECRET`, `REFRESH_TOKEN_SECRET` | sign access tokens (1 h) and refresh tokens (7 d); ≥ 16 characters |
| `PORT` | listening port |
| `BILLER_NAME` | base64 of it is the expected `Authorization` header on eBills calls |
| `ODOO_API_KEY_SHA256` | SHA-256 hash of Odoo's read-only API key for this environment (see below) |
| `FTP_HOST` `FTP_PORT` `FTP_USER` `FTP_PASSWORD` | FTP server holding the shared AES key file |
| `MAIL_HOST` `MAIL_PORT` `MAIL_USER` `MAIL_PASS` `MAIL_FROM` `MAIL_TO` | SMTP, used to email regenerated keys |
| `Keys__FilePath` *(new, optional)* | where the local copy of the AES keys lives (default: `keys.json` next to the app) |
| `ConnectionStrings__Cibn`, `ConnectionStrings__Journal` *(new, optional)* | full connection strings, instead of the `DB_*` parts |

Databases use an encrypted connection with the server certificate trusted, as before. `TEST_DB_*` is not used: the test
suite needs no database.

Deploying: `dotnet publish src/Cibn.Api -c Release`. `.github/workflows/main_cibn-api-for-erpsoftapp.yml` is the
Node workflow translated to .NET (same Azure app name and secret names).

## Odoo API key

Odoo reads data with its own key instead of a member login. The key works on the GET endpoints for members, journals,
payments, outstandings, memberodooview, paymentcategory and accountcode. It cannot change anything.

```sh
curl -H "X-API-Key: <key>" "https://<api-host>/api/paymentcategory"
```

Staging and live each have their own key. The API stores only the key's SHA-256 hash, so a lost key cannot be recovered,
only replaced. The header, setting and hash format are the same as in the Node version, so a key works with either.

A write (POST, PUT, PATCH or DELETE) that carries the key is refused with `403`, even on a path that has no write route.
A wrong key is `401`. Login and registration do not use the key.

**Lists**

- Use `page` and `limit`. The default `limit` is 10 (100 on `/search`) and the maximum is 500.
- The `X-Total-Count` response header gives the number of matching records. The body is still a plain array.
- A page with no records returns `200` and `[]`.
- The order is fixed: members and journals ascending by ID, payments newest `datePaid` first.
- `/api/members` and `/api/memberodooview` carry both `memberId` and `Memberid` (numbers), and both `stateId` (the code)
  and the state name (`state` / `State`). Each is read from the other source, so a member missing there gets `null`.

**Issue a key**

1. Run `dotnet run scripts/generate-api-key.cs staging` (or `live`). The key is shown once.
2. Set `ODOO_API_KEY_SHA256` to the printed hash in that environment's Azure settings. If staging is a deployment slot,
   tick "Deployment slot setting" so the value stays with its slot during a swap.
3. Send the key to the Odoo team through a password manager.

**Replace a key**: set `ODOO_API_KEY_SHA256` to both hashes, separated by a comma. Once Odoo uses the new key, remove the
old hash.

**Revoke a key**: remove its hash. With no hash set, every API key is rejected.

In code, GET endpoints use `[Authorize(Policy = ReadAccess.Policy)]` (key or member token). Use a plain `[Authorize]`
(member token only) on anything that changes data.

## Layout

```
src/Cibn.Api/
  Controllers/      one per route group; thin, they call a service and throw HttpException for errors
  Services/         data access + mapping (EF Core), one per area, behind interfaces
  Entities/         EF models of the legacy tables/view, column names exactly as in the database
  Data/             CibnDbContext, JournalDbContext, startup connection check
  Dtos/             requests, responses, the eBills payloads, the PRODUCT_FIELDS table
  Security/         AES keys + signatures (KeyService), JWT (TokenService), bcrypt (PasswordHasher), Odoo API key
  Filters/          SignatureValidationFilter for the eBills endpoints
  Middleware/       ExceptionHandlingMiddleware + ErrorResponseWriter (the port of `errorHandling()`)
  Infrastructure/   FTP, SMTP + template, JSON converters, culture-safe dates
  Configuration/    options, DI wiring, .env loader
tests/Cibn.Api.Tests/   xUnit
docs/refresh_tokens.sql
```

## Tests

```sh
dotnet test
```

No database, FTP or SMTP server is needed, and the suite never reads a real `.env`.

* **Interoperability with the Node version.** `NodeVectors.cs` holds values produced by the *original* libraries
  (`crypto`, `bcryptjs`, `jsonwebtoken`): the AES-128-CBC ciphertext, daily signature and HMAC are asserted byte for
  byte, Node-made bcrypt hashes and JWTs are accepted, and a Node-signed JWT authenticates through the real pipeline.
  `.env` parsing was also compared against `dotenv` on a real file.
* **API behaviour** through the real HTTP pipeline (EF in-memory databases, fake FTP and mailer): every route, auth,
  filters, paging, exact error bodies, encrypted eBills requests/responses, CORS, Swagger.
* **SQL Server translation.** Every service query is run against the real SQL Server provider with the connection
  intercepted, so translation and the generated SQL are checked without a server.

## Differences from the Node version

Intentional (the Node behaviour was an accident or a defect):

* Invalid, expired or tampered tokens are **401** (`jwt expired`, `invalid signature`, `jwt malformed`). Node answered 500.
* A non-numeric id in a path or query (`/api/members/abc`, `?memberId=abc`) or an unparseable `startDate`/`endDate` is
  **400**. Node answered 500 from the database layer.
* `?memberId=` on `/api/memberodooview` and `/api/memberodooview/outstandings` **works**. Node failed with
  "Property memberId was not found".
* Login/register without email+password is **400**; refresh without a token is **401**. Node answered 500.
* `fullName` skips missing parts. Node produced the text `Doe John null`.
* Listings have a **deterministic order** (by key) where Node had none; paging is therefore stable.
* The member endpoints read only the columns they return, so the password hash is never loaded.
* Secrets are not logged. Node logged the AES keys, decrypted payloads and request headers.
* eBills `Authorization` / `signature` comparisons are constant-time.
* Writing the key file over FTP no longer downloads the existing file first (Node did, and failed if it didn't exist).
  Reading is unchanged: a failed read still throws and **never** triggers regeneration of the keys.
* Decimals are written without trailing zeros (`5000`, not `5000.00`) so numbers keep the JSON type they had in Node.
  Dates are written like `Date.toISOString()`.

Preserved on purpose (the Node API behaved this way; change them deliberately, not by accident):

* `GET /api/validate` is public and returns today's *valid* `signature` (and, when `BILLER_NAME` is lower case, the
  matching `Authorization` value), which undermines the signature check on `/api/validate` and `/api/notification`.
  `POST /api/reset` is public: anyone can rotate the AES keys and trigger the email. Both look like development
  helpers; consider protecting or removing them.
* The sample's `expectedAuth` uses the lower-cased biller name but the check uses the name as written, so they only
  agree if `BILLER_NAME` is already lower case.
* Status codes such as 404 for "email already in use" / "wrong password", and the wording of messages, including the
  typos `Subscription Amoount Mismatch` and `Member ID must valid`. eBills error bodies say `HasError: false`.
* `/api/members` filters on `category` only (`status`, `state`, `branch`, `searchTerm` are accepted and ignored);
  `/api/journals` ignores `searchTerm`, `startDate`, `endDate`.
* A date range is inclusive at both ends, and `endDate=2024-02-10` means midnight UTC at the start of that day.
* Refresh tokens are stored as a bcrypt hash of the JWT. bcrypt only reads the first 72 bytes, so only the head of the
  token is compared with the stored hash (the JWT signature and expiry are still verified first). Same as Node.
* SMTP server certificates are not validated, as in the Node transport.

## Things to confirm against your real database

The Node version never validated column types (TypeORM ran with `synchronize: false`), and no SQL Server was available
while porting, so these were taken from the TypeORM entities:

* **`Journal`**: `Journal_Date`, `Check_Date` and `Amount_Paid` are mapped as **strings**, as in the TypeORM entity. If
  the real columns are `datetime`/`money`, reading them throws; change the property type in `Entities/Journal.cs`.
  The same applies to `Members.LastLogin` and `Members.Datemodified`.
* `Members.MemberId` is mapped as a 64-bit integer, which reads both `int` and `bigint` columns.
* `refresh_tokens` is not created by the app. `docs/refresh_tokens.sql` is provided for fresh environments only.
