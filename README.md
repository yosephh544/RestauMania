# Ember — deployment setup

This repository deploys the ASP.NET Core 9 API (`Api/`) and the Angular 20 client (`Client/`)
to IIS on every push to `main`. The workflow is `.github/workflows/deploy-main.yml` and
the technical reference is [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md).

Configure the settings below **once**. After that, a merge or push to `main` updates
every configured server automatically.

---

## Step 1 — Create the `production` environment

1. Open the repository on GitHub: <https://github.com/yosephh544/Restaurant-Management-System>
2. **Settings → Environments → New environment**
3. Name it exactly: `production`
4. Click **Configure environment**

> The name matters. The workflow reads its variables and secrets from the environment
> called `production`; any other name leaves them empty and the run fails at
> *Resolve servers*.

Optional: tick **Required reviewers** and add yourself if deployments should wait for
manual approval.

---

## Step 2 — Add environment variables

**Where:** Settings → Environments → `production` → **Environment variables** → *Add variable*

Set **either** `IIS_SERVERS` (recommended, supports one or many servers) **or**
`IIS_SERVER_IP` (single server only). Do not need both — `IIS_SERVERS` wins when set.

### Recommended: `IIS_SERVERS`

**Name:** `IIS_SERVERS`

**Value** — a JSON array, one object per server:

```json
[
  {
    "name": "main",
    "ip": "196.190.251.194",
    "apiApp": "RestaurantManagementApi",
    "clientApp": "RestoPro"
  }
]
```

Adding a second, similar server is just another object in the array:

```json
[
  {
    "name": "main",
    "ip": "196.190.251.194",
    "apiApp": "RestaurantManagementApi",
    "clientApp": "RestoPro"
  },
  {
    "name": "store-2",
    "ip": "41.184.10.22",
    "apiApp": "RestoPro2/Api",
    "clientApp": "RestoPro2/Web"
  }
]
```

Per-server fields:

| Field | Required | What to put |
| --- | --- | --- |
| `ip` | yes | The server's IP address as reached from the internet |
| `name` | no | Label for the Actions run; defaults to the IP |
| `apiApp` | no | IIS path of the API, e.g. `RestaurantManagementApi` or `RestoPro2/Api`. Default `RestaurantManagementApi` |
| `clientApp` | no | IIS path of the Angular site, e.g. `RestoPro` or `RestoPro2/Web`. Default `RestoPro` |
| `wmsvcPort` | no | Web Deploy port; default `8172` |
| `scheme` | no | `https` (default) or `http` for the `msdeploy.axd` endpoint |

`apiApp` / `clientApp` must be an IIS site or application that **already exists** on the
server. The pipeline copies files; it does not create sites or app pools.

### Single server: `IIS_SERVER_IP`

If you prefer the simple form, set these instead:

| Name | Value |
| --- | --- |
| `IIS_SERVER_IP` | `196.190.251.194` |
| `IIS_API_APP` *(optional)* | `RestaurantManagementApi` — IIS path of the API |
| `IIS_CLIENT_APP` *(optional)* | `RestoPro` — IIS path of the Angular site |

---

## Step 3 — Add environment secrets

**Where:** Settings → Environments → `production` → **Environment secrets** → *Add secret*

| Secret name | Value |
| --- | --- |
| `IIS_DEPLOY_USERNAME` | Web Deploy / Windows user that can publish to both apps on the server. Simplest working value: `Administrator` (the local administrator account). For a domain account use `DOMAIN\user` |
| `IIS_DEPLOY_PASSWORD` | The password of that account — the **same** password on every server in `IIS_SERVERS` |

Both are required. A missing one fails the deploy job with
*"Set the IIS_DEPLOY_USERNAME and IIS_DEPLOY_PASSWORD secrets…"*.

These are only the *transport* credentials. The API's database connection string and
encryption keys are **not** stored in GitHub — see Step 5.

---

## Step 4 — Prepare each IIS server

Do this on every server in `IIS_SERVERS` (the current server is already running, so
verify rather than reinstall):

1. **Web Deploy 3.6** installed, and in IIS Manager under the server node →
   **Management Service**:
   - *Enable remote connections* ✔
   - **Windows credentials** and **IIS Manager credentials** allowed (Basic auth)
   - Port `8172` open in Windows Firewall and reachable from the internet
2. **.NET 9 Hosting Bundle** installed — `dotnet --list-runtimes` on the server shows
   `Microsoft.AspNetCore.App 9.x`
3. The API site/application exists and its app pool is set to **No Managed Code**.
4. The client site/application exists and its app pool is **No Managed Code**.
5. The deployment account from Step 3 has **IIS Manager → permissions** on both
   applications (automatic for a local administrator).

---

## Step 5 — Server-side application settings (not in GitHub)

**Where:** on the server, in the deployed API folder (typically
`C:\inetpub\wwwroot\RestaurantManagementApi\`), edit `appsettings.Production.json`.
Location shown in IIS as the
API application's **Physical path**.

**What to set** — the API reads `appsettings.Production.json` on the server and
`appsettings.Development.json` on a developer machine; there is no shared
`appsettings.json`. The pipeline never overwrites the server's copy:

| JSON key | Value |
| --- | --- |
| `ConnectionStrings.DefaultConnection` | Your SQL Server connection string, e.g. `Server=localhost;Database=RestaurantManagement;User Id=sa;Password=<password>;TrustServerCertificate=True` |
| `Jwt.Key` | A long random string, at least 32 characters. Generate with `openssl rand -base64 48` |
| `ResponseEncryption.Key` | Only when `LegacyEncryptedProfile` is `true`: a random string of exactly 32 characters (AES-256) |
| `Arifpay.WebhookSecret` | Value from the Arifpay dashboard, if payments are enabled |
| `Cors.AllowedOrigins` | Add each server's client URL, e.g. `http://41.184.10.22:4309`. Keep the existing `http://196.190.251.194:4309` entry |
| `Urls` | Leave `http://0.0.0.0:6066`, or change the port here **and** in the IIS site binding |

After saving, recycle the API app pool (IIS Manager → Application Pools → *Recycle*).

Because these files are skipped by the deployment, they persist across all future
releases. Re-saving the same values on the other servers keeps every server independent.

---

## Step 6 — Run the first deployment

**Where:** GitHub → **Actions** tab → **Deploy to IIS** → **Run workflow** → branch `main`

- Leave `servers` empty to deploy to every server in `IIS_SERVERS`.
- Enter e.g. `41.184.10.22` to deploy to just one.
- Set **sync_all_files = true** only for a **brand-new** server that has no
  `web.config`/`appsettings` yet. It overwrites those files, so on an existing server
  run it **without** that option so the settings from Step 5 survive.

Normal pushes to `main` then deploy on their own. Pushes touching only `docs/**`,
`mobileapp/**` or `*.md` are ignored.

Each server gets its own job (`Deploy <name>`), shown with the IIS paths it wrote to:
one unreachable server fails only its own job.

---

## Values to change when adding a server

1. Append the server to `IIS_SERVERS` (Step 2) with its IP and IIS app paths.
2. Install the same prerequisites (Step 4).
3. Fill in `appsettings.Production.json` on that server (Step 5), including its own URL
   in `Cors.AllowedOrigins`.
4. Run the workflow once with `sync_all_files = true` for that server.

> **Known limitation:** the client bundle has the API address compiled in from
> `Client/src/environments/environment.prod.ts` (`apiOrigin`, currently
> `http://196.190.251.194:6066`). Every server receives the same bundle, so a second
> server whose API runs on a different address needs that file updated (or a
> per-server build) — otherwise its web client calls the main server's API.

## Checklist

- [ ] Environment `production` exists
- [ ] `IIS_SERVERS` (or `IIS_SERVER_IP`) set, with valid IPs and IIS app paths
- [ ] `IIS_DEPLOY_USERNAME` and `IIS_DEPLOY_PASSWORD` set
- [ ] Web Deploy 3.6 + WMSVC on port 8172 reachable on each server
- [ ] .NET 9 Hosting Bundle installed on each server
- [ ] IIS sites/app pools exist, app pools set to *No Managed Code*
- [ ] Server `appsettings.Production.json` filled in (DB, JWT key, CORS)
- [ ] First workflow run is green in the Actions tab
