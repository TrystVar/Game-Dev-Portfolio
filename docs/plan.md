# Project overview

Two portfolio sites served by one ASP.NET Core Razor Pages (.NET 10) codebase. Each site is a separate instance; `Content__Root` selects its content folder.

| Site | Content | Theme | Home |
|------|---------|-------|------|
| Game development | `content/` | dark | project grid |
| Software engineering | `content-swe/` | light (`theme: light`) | CV first (`home: cv`) |

Each site links to the other through one project card.

## Architecture

- **Solution:** `Portfolio.Web` (Razor Pages) and `Portfolio.Tests` (xUnit, `WebApplicationFactory`).
- **Content:** one folder per project under `projects/<slug>/` with `index.md` (YAML header plus Markdown body) and its media. CV data is in `cv.yml` and site settings in `site.yml`. Field reference: [content/README.md](../content/README.md).
- **Frontend:** plain CSS with design tokens, a small ES module for filtering, inline SVG icons. No framework or build step.
- **Hosting:** one Docker image run as two containers behind Caddy, which routes by host name.

| Module | Responsibility |
|--------|----------------|
| `Content/Models` | Records for projects, links, CV and site settings. |
| `Content/Parsing` | Reads one `index.md` or YAML file into a model. |
| `Content/Validation` | Checks a parsed model set; errors name file and field. |
| `Content/Repository` | Loads content at startup, skips drafts and `_` folders, orders and exposes queries. |
| `Filtering` | Filters projects by `role` and `type` and builds the filter chips. |
| `Pages` | Razor Pages and partials. |
| `wwwroot/css`, `wwwroot/js` | Tokens, base and component styles, print styles; progressive-enhancement filtering. |
| `deploy/` | Dockerfile, compose, Caddyfile, server scripts. |

## Status

- [x] Foundation: solution, test project, CI, layout, design tokens
- [x] Content model, parsing, validation and loading
- [x] Project grid, filtering and project detail pages
- [x] CV page with PDF download and print styles
- [x] Interactivity and accessibility: instant filtering, skip link, focus states, reduced motion, responsive layout
- [x] Quality gates: Lighthouse 90+ in every category, dead code removed
- [x] Deployment: health check, Docker image and compose, Caddy, tunnel and DNS, monitoring, smoke checks, backups
- [x] Launch: meta tags, Open Graph and favicon per site, proofreading, link and media checks, cross-site links, README
- [x] Software engineering site: light theme, CV-first home, external project URLs, content
