# Game Dev Portfolio: Design

Date: 2026-11-24
Status: draft, awaiting approval
Companion docs: `docs/plan.md` (staged checklist), `docs/stage0-project-notes.md` (content source)

## Intent

A personal portfolio site for a game developer. It shows their games, their role on each, and their CV. The immediate use is a PhD application (information technology / game development, Sweden), and the site will stay in use after that. Reviewers should be able to check, within a minute or two, the experience the position asks for: interdisciplinary teamwork, external stakeholders, playtesting, communication across disciplines, and breadth of roles. The site should not read as written for one application.

## Goals
- Projects page (home) with an intro line, featured projects first, and filtering by role and team type.
- A detail page per project that can be linked directly: media, roles, team, engine, context, highlights, write-up, what was learned, and links to external sites.
- A CV page with a Download PDF button and icon at the top.
- Adding, removing, hiding and reordering projects by editing content files only, with no code changes.
- Arbitrary external links per project (itch.io, Steam, GitHub, video, press, other) and site-wide social links.
- Accessible (WCAG AA), responsive from 320px, fast, and usable without JavaScript.
- Self-hosted on the developer's home server.

## Non-goals
- No CMS or admin UI. Content is edited as files.
- No database, user accounts, comments, or contact form (a `mailto:` link only).
- No analytics or cookies.
- No generated CV PDF. The developer uploads the file.
- No thesis or research page yet. The architecture allows one later.

## Anti-goals (would count as failure even if it works)
- A link that's dead when a reviewer clicks it.
- Reading as a PhD-specific site, or describing the developer as Godot-only (the thesis was made in Unreal).
- Flashy interaction that slows the page down or gets in the way of reading.
- Needing a code change to add a game.

## Constraints
- Stack: ASP.NET Core Razor Pages on .NET 10, with plain HTML, CSS and JavaScript. No frontend framework or JS build step.
- Hosting: home server, Docker. The domain and how the server is exposed are placeholders (`example.com`, Cloudflare Tunnel assumed).
- Content is written by the developer. Nothing is invented. Facts come from `stage0-project-notes.md`.

## Approaches considered

1. **Razor Pages + Markdown/YAML content folders (chosen).** Server-rendered pages, with content in one folder per project. It keeps adding a project to dropping in a folder, needs no database, can be tested with `WebApplicationFactory`, and matches the requested stack.
2. **Razor Pages + a single `content.json`.** Simpler to load, but long prose in JSON strings is painful to write and review, and images live apart from their project.
3. **Blazor (WebAssembly or Server).** Richer interactivity, but heavier than a content site needs, worse first load and SEO (WASM), and it moves away from plain HTML, CSS and JS.

The developer chose Razor Pages, and agreed to Markdown folders over JSON after the trade-offs were discussed.

## Decisions made with the developer
- Razor Pages on .NET 10, hosted at home in Docker.
- Pages: `/`, `/projects/{slug}`, `/cv`. The CV is its own page, with a Download PDF button and icon at the top.
- Detail pages are their own URLs, not modals.
- The home page opens with this intro:
  > I'm a game developer who is confident with design, programming, 3D art and sound. I care about how games feel to play. I value the communication of every aspect of video games and I aim to learn what plays well in the hands of players.
- Filters by role (Design, Programming, Art, Audio, Management) and by type (Solo, Team, Mod).
- A general portfolio that takes the PhD criteria into account through tags and highlights, not PhD wording.
- Playtesting is described as qualitative (player experience and game feel). Quantitative methods will come from the thesis, which is added later.
- One folder per project. External links are a list of `{label, url, kind}`.
- Cover images are a separate task, prompted for before Stage 3.
- Hosting details are placeholders.

## Architecture

### Projects
- `Portfolio.Web`: Razor Pages app.
- `Portfolio.Tests`: xUnit unit and integration tests (`WebApplicationFactory`), and Playwright with axe for end-to-end and accessibility checks.

### Content layout
```
content/
  README.md            field docs and a copy-paste template
  site.yml             name, intro, nav, social links
  cv.yml               CV sections
  files/cv.pdf         uploaded CV
  projects/
    essomenic/
      index.md         YAML header + Markdown write-up
      cover.webp
      clip.mp4
    ...
```

### Project header fields
| Field | Required | Notes |
|---|---|---|
| `title`, `slug` | yes | `slug` must match the folder name and be unique |
| `tagline` | yes | one line |
| `roles[]` | yes | mapped to filter groups (see below) |
| `team` | yes | an integer, or `solo` |
| `engine` | yes | free text (Godot, Unreal, Caves of Qud modding…) |
| `context` | yes | e.g. "Global Game Jam 2026", "Agile Development course", "Personal project" |
| `year` | no | |
| `order` | no | lower numbers come first. Ties are sorted by title |
| `featured` | no | featured projects appear first |
| `draft` | no | `true` hides the project everywhere (404 on the detail page) |
| `type` | yes | `team`, `solo` or `mod` |
| `tags[]`, `highlights[]` | no | e.g. Playtesting, Stakeholders, Award: "SGA 2025 nominee" |
| `cover`, `coverAlt` | yes | a file in the project folder |
| `media[]` | no | `{kind: image\|gif\|video\|youtube, src, alt}` |
| `links[]` | no | `{label, url, kind: itch\|steam\|github\|video\|press\|website\|other}` |

The Markdown body uses `## Overview`, `## My role` and `## What I learned` as its sections.

### Loading and validation
- Content loads once at startup into an in-memory, read-only `IContentStore`. To change content, the app is restarted.
- Validation fails startup with messages that name the file and field when it finds: a missing required field, a non-`https` URL, an unknown link or media `kind`, a slug that doesn't match its folder, a duplicate slug, or a missing cover or media file.
- Markdown is rendered with Markdig, with raw HTML disabled.

### Roles to filter groups
A fixed map in code: Design (game designer, concept artist), Programming (programmer, developer), Art (3D artist, artist), Audio (sound designer, composer), Management (project manager). Unknown roles are still shown on cards but don't produce a filter. The validator logs a warning for them.

### Filtering
`GET /?role=audio&type=team` filters on the server and renders the result, so it works without JS and the links can be shared. A JS module intercepts the chip clicks, filters the cards that are already rendered on the client using the same rules, and keeps the URL in sync. The server-side filter logic is a pure function with unit tests.

### Frontend
- CSS: `tokens.css` (colours, type and spacing for both themes), `base.css`, `components.css`, `pages.css`. No preprocessor.
- JS: ES modules `filter.js` and `theme.js`. The theme is stored in `localStorage` and respects `prefers-color-scheme`.
- Icons: inline SVG partials, one per link `kind`, plus the download and external-link icons.
- Media: lazy-loaded with fixed `width`/`height`. GIFs and videos respect `prefers-reduced-motion`. YouTube loads through a click-to-play `youtube-nocookie` placeholder, so nothing loads before the click.
- External links use `target="_blank" rel="noopener noreferrer"`, with an external icon and screen-reader text.

### Serving content assets
Project media is served from `content/projects/<slug>/` under `/media/<slug>/…` through a `PhysicalFileProvider`, with long cache headers. `files/cv.pdf` is served at `/files/cv.pdf`.

### Hosting
- Docker image of the published app. `content/` is mounted as a volume, so content changes need only a container restart, not a rebuild.
- Caddy in front handles HTTPS, compression, and security headers (CSP without `unsafe-inline` scripts, HSTS, `X-Content-Type-Options`, `Referrer-Policy`).
- Cloudflare Tunnel with edge caching for static assets and HTML.
- `/healthz` endpoint for the container health check and uptime monitoring.

## Testing
- **Unit:** the content parser and validator (every failure case), the role-to-group map, filtering, and ordering, featured and draft handling.
- **Integration (`WebApplicationFactory`, with a fixture content folder):** 200 and 404 responses, cards rendered, query-string filters, CV page and PDF content type, adding or removing a fixture folder changes the output, and the security headers are present.
- **End-to-end (Playwright):** filter chips, theme toggle, opening a project, CV download, keyboard navigation, and axe with zero violations.
- **CI:** build, test, and `dotnet format --verify-no-changes` on every push.
- A short refactoring pass ends each stage. Lighthouse is a manual check before launch.

## Left to the builder (Claude's calls, open to review)
- The CSS class naming scheme and exact token values, within the visual direction once it's decided.
- The YAML library configuration, and the exact wording of validation messages.
- Image formats: accept `webp/jpg/png/gif/mp4` as provided, with no image processing pipeline.
- Thesis: a later addition, as a CV publication entry first.

## Open decisions (the developer's)
- Display name: real name or the TrystVar handle (see the hand-over message).
- Visual direction (see the hand-over message).
- CV content: prompted for before Stage 4.
- Cover images and media: prompted for before Stage 3.
- Domain and exposure: before Stage 7.
