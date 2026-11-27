# Software Engineering Portfolio: Checklist

A second site for software engineering roles, served from the same codebase at `dev.trystvar.com`. It has its own content (`content-swe/`), CV PDF and light theme. The game site never links to it. The only link from this site to the game site is the ESSOMENIC project card.

**Layout:** mockup A (single column): intro and Download CV, tech-stack box, Experience, three project cards, Education, Languages. Mockups: https://claude.ai/artifact/7iXuw3R6fzg5ifY17bMnQm

## Code
- [ ] `site.yml` gets `theme` (`dark` default, `light`) and `home` (`projects` default, `cv`); invalid values fail startup naming file and field.
- [ ] Light palette in `tokens.css` under `[data-theme="light"]`; text contrast meets WCAG AA.
- [ ] CV-first home (`home: cv`) per mockup A: no filter bar, no project grid.
- [ ] Project cards with stack tags; a project can set an external `url` and its card then links there (used by ESSOMENIC).
- [ ] Page titles and meta use the `site.yml` name and tagline.
- [ ] Tests: settings parsing and validation; the CV-first home renders with `data-theme="light"`; the game site's existing tests stay green.

## Content (owner)
- [ ] `content-swe/site.yml`, `cv.yml`, `files/cv.pdf` (the software engineering resume).
- [ ] Projects: retry queue, nopCommerce plugin, graph theory, and ESSOMENIC (links to the game site).
- [ ] Replace placeholder GitHub links and the retry queue write-up.

## Before deployment (report back first)
- [ ] All build, test and format gates green; both sites start and return 200 on their pages.
- [ ] Only the ESSOMENIC card links to the game site; the game site has no link to this one.
- [ ] Owner reviews the report, then deployment starts.

## Deployment (after approval)
- [ ] Second instance on port 5001 with `Content__Root=content-swe`; Cloudflare DNS record and tunnel rule for `dev.trystvar.com`.
- [ ] Uptime monitoring and backup of `content-swe/`.
