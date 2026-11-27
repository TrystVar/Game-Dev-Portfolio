Read docs/swe-plan.md and implement its Code section. Do not deploy anything and do not commit, push or open a PR; leave changes uncommitted.

Context: the repo is a Razor Pages (.NET 10) game-dev portfolio. I'm adding a second, software-engineering site from the same codebase. It runs as a separate instance with Content__Root=content-swe, a light theme and a CV-first home page. Layout is mockup A at https://claude.ai/artifact/7iXuw3R6fzg5ifY17bMnQm (artboard "Main"); read it with the Artifact tool's read action.

Work:
1. Study the existing code first: SiteSettings and SiteParser, ContentValidator, Pages/Index, Pages/Cv, the project card partials, tokens.css and base.css.
2. Add `theme` and `home` to site.yml. Defaults must leave the game site's output unchanged.
3. Add the light palette to tokens.css under [data-theme="light"], with AA contrast, and set data-theme on <html>.
4. Build the home page for `home: cv` to match mockup A: intro with Download CV button, tech-stack box, Experience in a date-ledger layout, three project cards with stack tags, Education, Languages. No filter bar.
5. Let a project set an external `url` (absolute https only, validated like other links). Its card then links there, opens in a new tab with rel="noopener noreferrer", and shows the external-link icon and screen-reader text.
6. Create content-swe/ with placeholder content from the resume at docs/ or the PDF I provide: site.yml, cv.yml, four projects (retry queue, nopCommerce plugin, graph theory, ESSOMENIC with url https://trystvar.com). Mark every placeholder clearly (GitHub links, the retry queue "Approach").
7. Add the tests listed in the checklist. Keep the existing tests green. No front-end or style tests.

Rules: follow docs/plan.md's module boundaries and the .editorconfig. Run `dotnet build` (0 warnings), `dotnet test` and `dotnet format --verify-no-changes`. Start both sites (Content__Root=content and content-swe on different ports) and check every page returns the expected status.

When finished, STOP and report: what changed per file, gate results, the HTTP status of each page on both sites, a check that the game site has no link to the new site and that only the ESSOMENIC card links out, anything you assumed, and any placeholder I still need to fill. Then wait for my approval before anything else.