# FileHub

A read-only cloud for browsing and sharing files from mounted disks. Point it at a disk, give
people accounts, and hand out links to individual files or folders.

- Accounts and roles — an admin decides which mounted paths each account may see
- Browse from any device; download a file directly, or a whole folder as a streamed ZIP
- Public share links that work without an account, with an optional download limit
- Link previews (Open Graph) so shares unfurl in chat apps
- Two-factor sign-in (TOTP), password reset and email change by mail
- Installs as an app on a phone or desktop (PWA), and tells you when a new version is ready
- Single Docker image, SQLite storage, no external services

## Running it

The repo ships a working `docker-compose.yml` and a documented `.env.example`.

```bash
cp .env.example .env                        # set APP_BASE_URL at minimum
$EDITOR docker-compose.yml                  # mount the directories you want to serve, read-only
mkdir -p ./data
docker compose up -d
```

The container never runs as root. Compose runs it as `PUID:PGID` from your `.env` (default
`1000:1000`), so `./data` needs no `chown` as long as those match whoever owns it — `id -u` and
`id -g`. If they do not, the first run cannot create the database and exits on the migration.

The compose file publishes port **4122 on `127.0.0.1` only** and mounts `./data` at `/var/srv`,
where the database and the encryption keys live. FileHub speaks plain HTTP — TLS belongs at the
reverse proxy — so publishing it on all interfaces would put the login form and every download on
the internet in cleartext, around nginx. If your proxy runs on another host, bind the port to the
interface that host reaches you on and add that proxy to `TRUSTED_PROXIES`.

### First run

There is no registration page. On a fresh database the only account is the one FileHub seeds.

1. **Read the admin password.** If you left `ADMIN_PASSWORD` empty, FileHub generates one and
   prints it to the container's console **once**, on the run that creates the account. It is
   printed rather than logged on purpose — the log is also a table in the database, and a
   bootstrap credential should not outlive its first use:

   ```bash
   docker compose logs app | grep -A2 "initial administrator"
   ```

2. **Sign in** at `APP_BASE_URL` with `ADMIN_EMAIL` (default `admin@filehub.local`).
3. **Change the password.** The bootstrap credential is good for exactly that; until it is
   replaced, every other page answers with a request to change it.
4. **Admin → Paths → add a base path.** This is a path *inside the container* — `/srv/storage`
   for the mount in the example compose file, not the host directory it comes from. Anything
   below a base path is browsable; nothing above it is reachable.
5. **Browse it.** An admin sees every base path, so there is nothing to grant yourself — the disk
   is already there under *directories*. Everybody else sees only what they are given in step 8.
6. **Admin → Email → enter your SMTP settings and send a test.** Do this before step 7:
   invitations are the only way an account comes into existence, and they arrive by mail. The
   password is write-only — later edits can leave it blank to keep it, *except* when you change the
   host, port, transport or username, which clears it rather than sending your secret to a server
   it was never given to. The screen says so when it happens.
7. **Admin → Users → invite.** The invited person gets a link that sets their first password and
   confirms their address in one step.
8. **Give them access to something.** Either per account — Admin → Users → the row's menu → *Base
   paths* — or, when several people need the same disks, **Admin → Groups**: create a group, put
   accounts in it, and grant the group its paths. An account's access is the union of its own
   grants and its groups', so a group only ever adds. An account with neither sees an empty list.

## Configuration

Everything is environment variables; see `.env.example` for the full comments.

| Variable | What it does | Default |
| --- | --- | --- |
| `APP_BASE_URL` | **Public origin, no trailing slash.** Share links and the links in invitation and reset mails are built from it, so a wrong value hands out links nobody can open. | `http://localhost:4122` |
| `TRUSTED_PROXIES` | **Whose `X-Forwarded-For`/`X-Forwarded-Proto` FileHub believes** — IPs and/or CIDR blocks (host bits clear), comma separated. Get this wrong and the login rate limit counts the whole internet as one caller, and auth cookies lose their `Secure` flag. Narrow it to your proxy. A malformed entry stops the app rather than being skipped. | loopback + the private ranges |
| `ADMIN_EMAIL` | Address of the seeded admin. Only used on a database with no admin. | `admin@filehub.local` |
| `ADMIN_PASSWORD` | Bootstrap password. Leave empty to have one generated and printed once — safer than a value sitting in a file before anyone has signed in. | *(generated)* |
| `PUID` / `PGID` | The uid:gid the container runs as. Match them to the owner of `./data` and the bind mount needs no `chown`. | `1000` / `1000` |
| `CONNECTION_STRING` | SQLite file. Keep it under `/var/srv` or it dies with the container. | `Data Source=/var/srv/filehub.db` |
| `DATA_PROTECTION_KEY_PATH` | Where the encryption key ring is written. Same volume, same reason. | `/var/srv/keys` |
| `LOG_LEVEL` | Minimum level for the console and the `Logs` table. | `Information` |
| `LOKI_ENABLED`, `LOKI_URI` | Also ship logs from Information up to [Grafana Loki](https://grafana.com/oss/loki/), labelled `app="filehub"` and `env`. The URI is Loki's address, e.g. `http://loki.example.ch:3100`; the push path is added by the sink. | off |
| `EMAIL_SMTP_HOST`, `EMAIL_PORT`, `EMAIL_USERNAME`, `EMAIL_PASSWORD`, `EMAIL_FROM_ADDRESS`, `EMAIL_FROM_NAME`, `EMAIL_SECURE_SOCKET_OPTIONS` | SMTP. These only *seed* the settings row — once an admin saves the mail settings in the UI, that row is what gets used. | port `587`, `StartTls` |
| `TMDB_API_KEY`, `TMDB_LANGUAGE` | Optional. Lets an admin mark a base path as **media**: every folder directly under it gets an info button with the poster, year, rating and summary from [TMDb](https://www.themoviedb.org/). The v3 key or the read access token both work. | off, `en-US` |
| `IGDB_CLIENT_ID`, `IGDB_CLIENT_SECRET` | Optional. The same for a base path marked **games**, from [IGDB](https://www.igdb.com/) through a Twitch developer application. | off |
| `MEDIA_POSTER_PATH` | Where the downloaded posters are kept. Same volume as the database. | `/var/srv/posters` |

Only `APP_BASE_URL`, `ADMIN_EMAIL` and the SMTP block need real values; the rest have defaults that
work, though `TRUSTED_PROXIES` is worth narrowing from the private ranges to your proxy's own
address.

## Access model

- **Signing in is required for everything except share links.** Unauthenticated API calls get a
  401, not a redirect.
- **An account sees exactly the base paths it was granted**, directly or through a group it
  belongs to. There is no other way in — except the Admin role, which sees every base path.
- **Groups are named sets of accounts.** Grant a path to a group and every member gets it; a
  member's access is the union of their own grants and their groups'.
- **A share link is normally the one anonymous surface.** It is an unguessable id, it may carry a
  download limit, and it stops working when the share or its base path is deleted — or when its
  creator loses every route to that base path. A link can instead be aimed at a **group**, chosen
  when the link is created, in which case it answers only signed-in members of that group and looks
  like a dead link to everyone else, link previews included — so it cannot usefully be forwarded
  outside the group. Deleting a group deletes the links aimed at it, rather than quietly making
  them public.
- `..` traversal is refused, and so is any path that resolves out of the base path through a
  symlink, however many links deep.
- **Two-factor is per account**, enabled from the account screen; enrolling and regenerating
  recovery codes both ask for the current password, so a stolen session cannot pair a second
  factor of its own.

## Movie, series and game info

A base path can be marked as **media** or **games** in the admin area. The folders directly under
it — one per title, like `Dune Part Two (2024)` or `Cyberpunk 2077` — then carry an info button in
the browser that opens a card with the poster, year, rating, genres and a summary. Movies and
series come from TMDb, games from IGDB; both need a key (see the table above), and without one the
button says so.

Each folder is looked up **once**, the first time somebody asks, and the answer and poster are kept
in FileHub's own database and volume. A folder nothing matched is remembered too. An answer is
refreshed after six months, which is what TMDb's terms allow, or when an admin presses *Look up
again* on the card. A wrong match is corrected by renaming the folder — to the title and year, or
with the source's id in curly braces (`Scrubs (2001) {tmdb-tv-4556}`, `Dune {tmdb-movie-438631}`,
`GTA V {igdb-1020}`), which pins it — and looking it up again. TMDb numbers movies and shows
separately, so its tag names the type; a bare `{tmdb-4556}` is settled by whichever of the two
carries the folder's title.

FileHub uses the TMDB API but is not endorsed or certified by TMDB. Game data is provided by
IGDB.com. Both require that notice, and the about screen carries it.

## Listening to audiobooks

Any folder with audio in it gets a headphones button in the browser, which opens a player. That
covers both shapes an audiobook comes in:

1. **One long file** (an `.m4b`, an `.mp3`, …). Its chapters come from the file itself, or from a
   `.cue` sheet beside it.
2. **One file per chapter.** The files play one after the other in natural order — `Chapter 2`
   before `Chapter 10` — and disc folders (`CD1`, `Disc 2`, `Part 3`) count as part of the book. An
   `.m3u` in the folder decides the order instead, when it lists exactly the folder's files.

It plays mp3, m4a, m4b, aac, opus, ogg, flac and wav, in whatever the browser itself can decode.
The cover is a `cover.jpg`, `folder.jpg` or `front.jpg` in the folder, else any image there, else
the picture embedded in the first file.

The player has a chapter list, 30-second skips, speed and a sleep timer, and the phone's lock
screen and headphone buttons control it. **Where you stopped is kept in the browser** (local
storage), per book: a book reopens where it was left on that device, and a phone and a laptop each
keep their own place.

A share link to such a folder or file offers the same player, under a *Listen here* button. **Only
a link without a download limit gets one**: listening counts no downloads, so on a limited link it
would be a way round the limit.

## Installing it as an app

FileHub ships a web manifest and a service worker, so a browser will offer to install it — *Install*
in Chrome's address bar, *Add to Home Screen* on a phone. It then opens in its own window with no
browser chrome.

Two things are worth knowing:

- **It needs HTTPS.** A browser only registers a service worker on a secure origin, so an install
  offer appears behind your reverse proxy but not on a plain-HTTP `http://host:4122`. (`localhost`
  is exempt, which is how it is tested.)
- **Nothing you browse is cached.** The worker caches the app itself so it starts instantly; it
  never caches a directory listing or a file, because both change on the disk underneath it.
  Offline the app opens and says it cannot sign you in, which is the truth.

When you pull a new image, an already-installed copy notices — on its next start, or within a few
hours if it is left open — and offers a reload rather than taking one.

## Behind a reverse proxy

`nginx.example.conf` is a working reference. Three things in it are not optional:

- **`proxy_buffering off`** — otherwise nginx spools a multi-gigabyte download or a generated ZIP
  to its own disk before sending a byte, and raise `proxy_read_timeout`: building a large ZIP
  produces no output for a while, which the default 60s kills.
- **`X-Forwarded-Proto` and `X-Forwarded-For`**, *and* the proxy's address in `TRUSTED_PROXIES`.
  Sending the headers is half of it: FileHub ignores them from anywhere it was not told to trust,
  and then thinks every request is plain HTTP (auth cookies lose `Secure`) and that the whole
  internet is one caller (the login rate limit becomes a single bucket).
- **The two rate-limit zones.** `limit_req`/`limit_conn` are used in the site file, but
  `limit_req_zone` and `limit_conn_zone` are only valid in `http { }` — copy those two lines from
  the comment at the top of `nginx.example.conf` into `nginx.conf`, or nginx will not start.

It also sets HSTS, `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy` and a CSP. HSTS with
`includeSubDomains` is a commitment — turn it on once every subdomain is on TLS.

## Backups

Back up the `./data` volume. It holds the SQLite database *and* the Data Protection key ring —
restoring the database without the keys signs everyone out and makes the stored SMTP password
unreadable (re-enter it under Admin → Email). Restore it owned by the `PUID:PGID` the container
runs as, the same as a fresh install.

## Development

Needs the .NET 10 SDK and Node 22+.

The repository has two halves: `backend/` holds every .NET project and the solution file,
`frontend/` holds the SPA.

```bash
dotnet run --project backend/FileHub.Api   # http://localhost:5000
dotnet test backend/FileHub.slnx
```

```bash
cd frontend
npm ci
npm run watch     # rebuilds into ../backend/FileHub.Api/wwwroot; the API live-reloads on it
npm test
```

The API serves the SPA out of `backend/FileHub.Api/wwwroot`, so `npm run watch` alongside
`dotnet run` is the whole loop — there is no separate dev server and no proxy to configure. In
Development the database and key ring land in `backend/FileHub.Api/data`, and SMTP points at
`localhost:1025`, where a local mail catcher such as Mailpit will show you the invitation and reset
mails.

Database migrations are EF Core migrations in `backend/FileHub.Dal/Migrations`, applied
automatically at startup.

## License

MIT — see [LICENSE](LICENSE). That covers the source code. The logo does not travel under it — see
below.

### The logo, and what you have to do if you fork this commercially

The wordmark in `frontend/public/file-hub.svg` is set in **[Greater
Theory](https://brandsemut.com/product/greater-theory/) by brandsemut**, and the letterforms are
stored as outlines rather than as live text, so the file renders the same whether or not the viewer
has the typeface installed.

**Greater Theory is licensed for personal use only.** Its author requires a paid licence for
promotional or commercial use. Running FileHub for yourself, your household or a hobby project is
personal use and needs nothing. **If you use FileHub commercially — a business, a paid service, or
anything else promotional — you must either**

1. buy a commercial licence from <https://brandsemut.com/product/greater-theory/>, or
2. replace the wordmark with your own.

Replacing it is one file and one folder. `frontend/public/file-hub.svg` is the wordmark, used in the
app header and above every sign-in screen. Its F is also the app's mark: on a square as the
installed app's icon and splash in `frontend/public/icons/`, and on its own as
`frontend/public/favicon.svg`, from which `favicon.ico` and `filehub.png` (the logo in mails and
link previews) are rendered. Drop in your own SVG under the same name, re-render those from it —
the icons at the sizes `manifest.webmanifest` lists — and rebuild.

`frontend/public/filehub.svg`, the older "F" mark, is this project's own artwork and is covered by
the MIT licence above.
