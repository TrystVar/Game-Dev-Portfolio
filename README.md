# Portfolio

Two sites built from one ASP.NET Core (.NET 10) codebase in `src/Portfolio.Web`:

- `trystvar.dev`: game-dev portfolio, content in `content/`.
- `code.trystvar.dev`: software-engineering portfolio, content in `content-swe/`.

The `Content__Root` setting (environment variable) picks which content folder a running instance serves.

## Run and test

Run from the repository root.

```bash
# Game site, http://localhost:5160 (launch profile "http")
dotnet watch --project src/Portfolio.Web --launch-profile http

# Software-engineering site, http://localhost:5161 (launch profile "swe", sets Content__Root=../../content-swe)
dotnet watch --project src/Portfolio.Web --launch-profile swe

dotnet test
dotnet format --verify-no-changes
```

Use `dotnet run` instead of `dotnet watch` if you do not want reloads. The site refuses to start if the content is invalid; the error names the file and field.

## Add content

Add or edit files under `content/` (or `content-swe/`) and restart. Every field and a copy-paste template are in [content/README.md](content/README.md).

## Deploy

Both sites run from one Docker image on a HostUp VPS. Everything is in `deploy/`:

- `Dockerfile`: builds the image; the site is chosen at run time with `Content__Root`.
- `compose.yaml`: services `game` (127.0.0.1:8080, `content/`) and `swe` (127.0.0.1:8081, `content-swe/`), each with a `/healthz` health check. Start with `docker compose -f deploy/compose.yaml up -d --build`.
- `Caddyfile`: routes by host name to the two services and sets security headers.
- Cloudflare Tunnel: one tunnel sends both hostnames to Caddy over plain HTTP (Cloudflare terminates HTTPS). The tunnel is configured in Cloudflare, not in this repo.
- `smoke.sh`: checks both running services. `setup-server.sh`: one-time Ubuntu server setup. `backup.sh`: archives both content folders.

Project plan and status: [docs/plan.md](docs/plan.md).
