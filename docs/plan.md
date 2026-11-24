# Game Dev Portfolio: Development Checklist

Purpose: a portfolio site for a PhD application (information technology / game development, Sweden).
Stack: ASP.NET Core Razor Pages (.NET 10), HTML, CSS, JavaScript. Hosted on a home server.
Source of games: https://trystvar.itch.io/

**Positioning:** a general game-dev portfolio, not a PhD-specific site. It is designed so that the PhD criteria are easy to verify: digital game development, interdisciplinary teams, external stakeholders, playtesting and player-data analysis, tool development and UX, quantitative and qualitative methods, communication across roles, and English communication. These appear as general-purpose tags and "Highlights" (e.g. Playtesting, Stakeholders, Award), not as PhD wording.

## Architecture

- **Solution:** `Portfolio.Web` (Razor Pages) and `Portfolio.Tests` (xUnit, `WebApplicationFactory`, Playwright).
- **Content:** one folder per project, `content/projects/<slug>/`, containing `index.md` and its images and media. The YAML header holds the structured fields, and the Markdown body holds the write-up. Parsed with Markdig and YamlDotNet. CV data lives in `content/cv.yml`, and site-wide settings (name, intro, social links) live in `content/site.yml`.
- **Project fields:** `title`, `slug`, `tagline`, `roles[]`, `team` (size, or `solo`), `engine`, `context` (e.g. Global Game Jam 2026, course, personal), `year`, `order`, `featured`, `draft`, `tags[]`, `highlights[]`, `cover`, `media[]`, `links[]`.
- **Adding and removing projects (no code changes):**
  - Add: create `content/projects/<slug>/` with `index.md` and a cover, then restart or redeploy.
  - Remove: delete the folder, or set `draft: true` to hide it without losing it.
  - Reorder: change `order`. `featured: true` puts a project in the top row.
  - Filters are built from the tags and roles present in the content, so new roles or tags show up automatically.
  - A `README` in `content/` documents every field with a copy-paste template.
- **Links to other websites:** `links[]` on each project is a list of `{ label, url, kind }`, where `kind` is one of `itch`, `steam`, `github`, `video`, `press`, `website` or `other`. `kind` picks the icon, and anything unknown falls back to a generic link icon. `site.yml` holds the site-wide links (itch.io profile, GitHub, LinkedIn, email). External links open in a new tab with `rel="noopener noreferrer"`, an external-link icon, and screen-reader text. Validation requires absolute `https` URLs.
- **Extensible pages:** new top-level pages (e.g. a Research or Thesis page later) are a new Razor Page plus a nav entry in `site.yml`.
- **Validation:** content is loaded and validated at startup (required fields, valid URLs, unique slugs, cover file exists, known `kind` values), and the app refuses to start on bad content. The error message names the file and field.
- **Pages:**
  - `/`: intro with a two-sentence research interest, then the project grid.
  - `/projects/{slug}`: a detail page that can be linked to directly, with media first, then roles, team, engine and context, highlights, the write-up, a "What I learned" section, and the project's links (itch.io, Steam, GitHub, video, press, and so on).
  - `/cv`: the CV as its own page, with a **Download PDF** button and icon at the top.
- **Filtering:** by role (Design, Programming, Art, Audio, Management) and by type (Solo, Team, Mod), generated from the content. Filtering happens on the server via the query string (e.g. `/?role=audio`), so it works without JS and the links can be shared. JS only makes it instant, without reloading the page.
- **Frontend:** plain CSS with design tokens, and small ES modules for filtering and the theme toggle. No framework and no build step. Icons are inline SVG.
- **Media:** cover images and GIFs or clips are copied to the server, not loaded from itch.io. They're lazy-loaded with fixed dimensions.
- **Privacy:** no analytics and no cookies. The theme choice is stored only in the visitor's browser (`localStorage`).
- **CV PDF:** a file the developer uploads to `wwwroot/files/`. The site doesn't generate it.
- **Hosting:** Docker with Caddy (HTTPS and security headers) and Cloudflare Tunnel with edge caching to cover short outages. Uptime monitoring with alerts. A static backup copy is optional.

## Working rules (every stage)
- Write tests alongside the code (test-first for logic).
- End each stage with a short refactoring pass: remove duplication, fix naming, clear analyzer warnings, run `dotnet format`, and confirm all tests pass with no behaviour change.

## Stage 0: Content and decisions (blocks everything else)
- [x] For each of the 10 games, write your role (done, see `stage0-project-notes.md`).
- [x] Team size, engine and context for all games.
- [x] Playtest data confirmed as qualitative (player experience and game feel). Quantitative methods come from the thesis.
- [ ] Thesis: ships as a hidden project entry (`content/projects/thesis/`, Unreal Engine). Fill in its content and remove `draft: true` when ready.
- [ ] Per game, note any evidence for the criteria: playtesting or player data, tools or UX work, external stakeholders, and methods used (quantitative or qualitative).
- [ ] Per game, a short write-up and a "what I learned" paragraph.
- [x] Home page intro line (see `stage0-project-notes.md`).
- [ ] Domain name and server exposure: placeholders for now (`example.com`, Cloudflare Tunnel assumed). Decide before Stage 7.

## Stage 1: Foundation
- [ ] Create the .NET 10 solution with `Portfolio.Web` and `Portfolio.Tests`.
- [ ] Add `.gitignore`, `.editorconfig`, nullable, and analyzers treated as errors.
- [ ] Add CI that builds and tests on push (GitHub Actions).
- [ ] Set up the shared layout, header and nav (Projects, CV), and footer with contact links.
- [ ] Add a CSS design-token file (colours, spacing, type) with light and dark themes.

## Stage 2: Content model (test-first)
- [ ] Define the `Project`, `ProjectLink`, `CvProfile` and `SiteSettings` models.
- [ ] Write the folder-per-project loader (skipping `draft: true`), plus the CV and site loaders.
- [ ] Serve project images from `content/projects/<slug>/` through a static-file mapping.
- [ ] Add startup validation that refuses to start on bad content and names the file and field.
- [ ] Unit tests: happy path, missing fields, bad or non-https URL, unknown link kind, duplicate slug, missing cover, draft hidden, ordering and featured, empty folder.
- [ ] Integration test: adding a fixture project folder makes it appear, and removing it makes it disappear, with no code change.
- [ ] Write `content/README.md` with field docs and a copy-paste project template.
- [ ] Turn the Stage 0 notes into project folders, `cv.yml` and `site.yml`.

## Stage 3: Projects (home and detail)
- [ ] Home intro with the research interest.
- [ ] Card grid with cover, title, roles, tags, and a link to the detail page.
- [ ] Query-string filtering by role and type on the server.
- [ ] `/projects/{slug}` detail page (media, facts, highlights, write-up, reflection, and a link bar built from `links[]` with icons per `kind`). An unknown slug or a draft returns 404.
- [ ] Tests: filtering logic, integration tests for the 200 and 404 responses and rendered cards.
- [ ] Add Playwright smoke tests and axe accessibility checks to CI.

## Stage 4: CV page
- [ ] `/cv` sections: summary, education, experience, skills, languages, publications and projects.
- [ ] **Download PDF** button with an icon at the top of the page (`download` attribute, file size shown).
- [ ] Print stylesheet.
- [ ] Tests: the page renders, the PDF link resolves with the correct content type, and the button can be reached by keyboard.

## Stage 5: Interactivity and UX
- [ ] JS enhancement for instant filtering, keeping the URL in sync (`history.replaceState`).
- [ ] Light/dark toggle that saves the choice and respects `prefers-color-scheme`.
- [ ] Skip link, visible focus states, and `prefers-reduced-motion` support (GIFs paused or swapped for a still).
- [ ] Responsive from 320px to desktop.
- [ ] Small JS unit tests for the filter logic, and Playwright tests for the filter, theme toggle and CV download.

## Stage 6: Quality gates (before launch)
- [ ] Axe checks at zero violations (WCAG AA).
- [ ] Lighthouse at 90+ in every category (manual).
- [ ] Keyboard-only and screen reader pass.
- [ ] Browsers: Chrome, Firefox, Safari/WebKit and mobile.
- [ ] Final cleanup: remove dead CSS and JS, and confirm coverage hasn't dropped.

## Stage 7: Deployment (home server)
- [ ] Dockerfile and compose file with a health check and a restart policy.
- [ ] Caddy reverse proxy: HTTPS, security headers (CSP, HSTS), and compression and caching.
- [ ] Cloudflare Tunnel, DNS, and edge caching rules.
- [ ] Uptime monitoring with alerts.
- [ ] Back up `content/` and the CV PDF.
- [ ] Optional: a static backup copy on a free host.

## Stage 8: Launch
- [ ] Meta tags, Open Graph previews, and a favicon.
- [ ] Final proofread against the PhD criteria list.
- [ ] Check every itch.io link, the media, and the PDF download on mobile.
- [ ] Put the URL on the CV and application.

## Separate tasks (not part of the stages above)
- [ ] **Cover images and media:** collect a cover image with alt text, and optionally a GIF or clip, for each game. Claude should prompt for this before Stage 3 starts.

## Change log
| Date | Change | Reason | Stages affected |
|------|--------|--------|-----------------|
| 2026-11-24 | Visual direction set: Option A, dark dithered background, retro Game Boy / Tower of Sacrifice accents | Developer's choice after mockups | 1, 3, 5 |
| 2026-11-24 | Final palette: Tower of Sacrifice colours with a Game Boy green accent (#9bbc0f), plus self-hosted Source Serif 4 and Silkscreen fonts | Chosen from the second round of mockups | 1, 3, 5 |

## Open items
- Roles are recorded. Team, engine, duration and criteria evidence are still needed (Stage 0).
- Playtesting, tools/UX and research-methods evidence are the biggest gaps against the PhD criteria.
