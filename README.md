# CIBN API for Odoo — .NET

An ASP.NET Core (.NET 10) port of the Node/Express/TypeORM `cibn-api-for-odoo` service. It exposes the same HTTP API
(routes, status codes, JSON shapes), reads the same two SQL Server databases, and uses the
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
| `ODOO_API_KEY_SHA256` | SHA-256 hash of Odoo's read-only API key for this environment (see below) |
| `RATE_LIMIT_API_KEY_PER_MIN` `RATE_LIMIT_IP_PER_MIN` `RATE_LIMIT_AUTH_PER_15_MIN` *(optional)* | rate limits (see below); default 300, 100 and 10 |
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
- Every list returns an object, with the records in `data`:
  ```json
  { "data": [ ... ], "total": 1250, "page": 1, "limit": 10, "totalPages": 125 }
  ```
  `total` is the number of matching records across all pages, `page` is the page returned, `limit` is the page size and
  `totalPages` is `total` divided by `limit`, rounded up.
- Use `sort=asc` or `sort=desc` to set the direction. The default is `desc`; any other value returns `400`.
- `/api/paymentcategory` pages only when `page` or `limit` is given. With neither, it sends every category as one page,
  with `limit` equal to the number sent.
- The `X-Total-Count` response header also gives `total`.
- A page with no records returns `200` and `"data": []`.
- The order is fixed by column: members, journals and payment categories by ID, payments by `datePaid` then ID,
  outstandings by `datePaid` then member ID, the Odoo view by member ID and account codes by due code (numerically).
  `sort` sets the direction of every column.
- `/api/members` and `/api/memberodooview` carry both `memberId` and `Memberid` (numbers), and both `stateId` (the code)
  and the state name (`state` / `State`). Each is read from the other source, so a member missing there gets `null`.

**Rate limits**

| Who | Counted per | Limit |
| --- | --- | --- |
| Odoo, with a valid `X-API-Key` | key | 300 requests a minute |
| Everyone else on `/api`, including requests with an invalid key | IP address | 100 requests a minute |
| `/api/auth` (login, register, refresh-token) | IP address | 10 requests every 15 minutes |

- Over the limit, the API answers `429` with `{ "statusCode": 429, "message": "Too many requests, try again later" }`.
  Wait the number of seconds in the `Retry-After` header, then retry.
- Change the limits with `RATE_LIMIT_API_KEY_PER_MIN`, `RATE_LIMIT_IP_PER_MIN` and `RATE_LIMIT_AUTH_PER_15_MIN`.
- The app trusts one proxy hop (`X-Forwarded-For`), so behind Azure each caller's own IP is counted.
- Counts are kept in memory on each instance. If the Azure app is scaled to more than one instance, each instance allows
  the full limit.

Example for Odoo (Python, using `requests`, which ships with Odoo). It waits for `Retry-After` on a `429`, gives up
after a few tries, and reads every page of a list:

```python
import time
import requests

BASE_URL = "https://<api-host>/api"
API_KEY = "<odoo api key>"  # keep it in an Odoo system parameter, not in code
MAX_RETRIES = 5


def cibn_get(path, params=None):
    """GET from the CIBN API, waiting and retrying when rate limited."""
    for attempt in range(MAX_RETRIES + 1):
        response = requests.get(
            f"{BASE_URL}{path}",
            params=params,
            headers={"X-API-Key": API_KEY},
            timeout=30,
        )
        if response.status_code != 429 or attempt == MAX_RETRIES:
            response.raise_for_status()
            return response.json()
        # Retry-After is in seconds. Fall back to 60 if it is missing.
        time.sleep(int(response.headers.get("Retry-After", 60)))


def cibn_get_all(path, params=None, limit=500):
    """Read every page of a list endpoint, e.g. cibn_get_all("/members")."""
    params = dict(params or {}, limit=limit, page=1)
    while True:
        body = cibn_get(path, params)
        yield from body["data"]
        if params["page"] >= body["totalPages"]:
            return
        params["page"] += 1
```

Run a long sync as a scheduled action (cron) rather than in a user's request, since a wait can last up to a minute.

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
  Dtos/             requests, responses, the PRODUCT_FIELDS table
  Security/         JWT (TokenService), bcrypt (PasswordHasher), Odoo API key
  Middleware/       ExceptionHandlingMiddleware + ErrorResponseWriter (the port of `errorHandling()`)
  Infrastructure/   JSON converters, culture-safe dates
  Configuration/    options, DI wiring, .env loader
tests/Cibn.Api.Tests/   xUnit
docs/refresh_tokens.sql
```

## Tests

```sh
dotnet test
```

No database is needed, and the suite never reads a real `.env`.

* **Interoperability with the Node version.** `NodeVectors.cs` holds values produced by the *original* libraries
  (`bcryptjs`, `jsonwebtoken`): Node-made bcrypt hashes and JWTs are accepted, and a Node-signed JWT authenticates through the real pipeline.
  `.env` parsing was also compared against `dotenv` on a real file.
* **API behaviour** through the real HTTP pipeline (EF in-memory databases): every route, auth,
  filters, paging, exact error bodies, CORS, Swagger.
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
* A `429` carries `Retry-After` but not the `RateLimit` and `RateLimit-Policy` headers that the Node version sends.
* The member endpoints read only the columns they return, so the password hash is never loaded.
* Secrets are not logged. Node logged request headers.
* The eBills endpoints (`/api/validate`, `/api/notification`, `/api/reset`) and everything behind them (AES keys, FTP,
  SMTP) are not part of this API.
* Decimals are written without trailing zeros (`5000`, not `5000.00`) so numbers keep the JSON type they had in Node.
  Dates are written like `Date.toISOString()`.

Preserved on purpose (the Node API behaved this way; change them deliberately, not by accident):

* Status codes such as 404 for "email already in use" / "wrong password", and the wording of messages.
* `/api/members` filters on `category` only (`status`, `state`, `branch`, `searchTerm` are accepted and ignored);
  `/api/journals` ignores `searchTerm`, `startDate`, `endDate`.
* A date range is inclusive at both ends, and `endDate=2024-02-10` means midnight UTC at the start of that day.
* Refresh tokens are stored as a bcrypt hash of the JWT. bcrypt only reads the first 72 bytes, so only the head of the
  token is compared with the stored hash (the JWT signature and expiry are still verified first). Same as Node.

## Column types

The TypeORM entities declared many column types wrongly; Node tolerated that, EF Core does not (a mismatch throws
`InvalidCastException`, and a NULL in a non-nullable property throws `SqlNullValueException`, as soon as a row is read).
The entities follow the **real** schema of `TestDB`, read from `INFORMATION_SCHEMA.COLUMNS`:

* Every money column is SQL `float`. The API keeps `decimal`; `MoneyConvention` in `Data/CibnDbContext.cs` converts.
* `AccountCode.DueCode` is `varchar` holding whole numbers; the API returns it as a number.
* `Members.Telephone` / `OfficePhone` are `float`; the API returns them as text. `InstitutionStatus` and `DateFilled` are
  text.
* `Journal`: `Journal_Seqno` is `int`, `Amount_Paid` is `float`, the dates are `datetime`.
* `vw_membersODO.MemberId` and `Members.MemberId` are `bigint`.
* `outstanding.TransactionID` and `PaymentDetail.TransactionID` allow NULL; `PaymentDetail` is keyed on `Id` alone.

Before pointing the API at another database (e.g. production), compare its schema with the entities:

```sql
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, IS_NULLABLE FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME IN ('AccountCode','Members','outstanding','PaymentDetail','PaymentCategory','refresh_tokens',
                     'vw_membersODO','Journal')
ORDER BY TABLE_NAME, ORDINAL_POSITION;
```

`refresh_tokens` is not created by the app. `docs/refresh_tokens.sql` is provided for fresh environments only.
