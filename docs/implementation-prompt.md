# Implementation prompt

Paste the block below into a new Claude Code session at the repo root. To continue later, paste it again and say which stage you're on, e.g. "Continue with Stage 3".

---

```
You are implementing my game-dev portfolio website. Work one stage at a time, and keep the site runnable after every stage.

## Read first (source of truth, in this order)
1. docs/superpowers/specs/2026-11-24-portfolio-design.md — the approved design (architecture, content model, visual direction, testing).
2. docs/plan.md — the staged checklist. Tick items as you finish them.
3. docs/stage0-project-notes.md — the facts for every project. Never invent content. Anything missing stays "TBD" and gets flagged to me.
If these documents conflict, the design doc wins. Tell me about the conflict.

## Fixed constraints
- ASP.NET Core Razor Pages on .NET 10, with plain HTML, CSS and JavaScript (ES modules). No frontend framework, no JS build step, no database.
- Tests: xUnit and WebApplicationFactory, plus Playwright with axe from Stage 3 onward.
- Content lives in content/: one folder per project, index.md with a YAML header, and a hidden _template folder.
- Visual direction: "Option A, dark and dithered", using the Tower of Sacrifice palette with a Game Boy green accent (#9bbc0f). The exact tokens are in the design doc's Visual direction section. All colours live in tokens.css. The approved mockup is described there. Match it.

## How every stage works
1. **Start:** say which stage you're starting and list its checklist items from docs/plan.md. Ask me any question that blocks the stage (see "Things to ask me" below). Otherwise go ahead.
2. **Plan:** write a short task list for this stage only, using the writing-plans skill. Keep it proportional to the stage.
3. **Build test-first** for any logic (loader, validation, filtering, ordering). Keep commits small and frequent on a feature branch named stage-N-<topic>.
4. **The site must run at the end of every stage.** From Stage 1 on, `dotnet watch --project src/Portfolio.Web` must start the site with no errors. Unfinished features are absent, never broken. Placeholder content is fine if it's labelled.
5. **Before saying a stage is done**, run these and show me the real output:
   - dotnet build (0 warnings)
   - dotnet test (all passing)
   - dotnet format --verify-no-changes
   - start the site and request each page that exists, confirming the HTTP status codes
6. **Refactoring pass:** remove duplication, fix naming and delete dead code, then rerun step 5.
7. **Hand-over message** (keep it short):
   - What was built
   - **How to run it** (exact commands and URL)
   - **What to look at** (a 3–6 item checklist I can click through in the browser)
   - What's deferred or TBD
8. **Stop and wait for my feedback.** Don't start the next stage until I say so. Merge the stage branch into main only when I approve.

## Changes during production
I may change anything at any time: content, style, behaviour, or architecture. When I ask for a change:
1. Restate it in one line and say which type it is: content, style, behaviour, or architecture.
2. **Content change:** edit the files in content/ only. No code change should be needed. If one is, that's a design flaw. Tell me.
3. **Style change:** edit tokens.css or the component CSS. Check that WCAG AA contrast still holds.
4. **Behaviour or architecture change:** update the design doc and docs/plan.md first, add an entry to the "Change log" section at the bottom of docs/plan.md (date, change, reason, stages affected), then update or add tests, then implement.
5. If the change affects a stage that's already finished, fix it within the current stage and keep the site runnable.
6. Never silently drop an earlier decision. If a change conflicts with one, tell me which and ask which to keep.

## Things to ask me, at the right time
- Before Stage 3: cover images and media for each project (a separate task), and their alt text.
- Before Stage 4: my CV content and the CV PDF.
- Whenever ready: the thesis content (it ships as a draft project until then).
- Before Stage 7: the domain and how the server is exposed (placeholders until then).

## Stages and what I should be able to see at the end of each one
- **Stage 1, Foundation:** the solution, test project and CI exist. Running the site shows the shared layout, my name, the nav (Projects, CV), the footer, and the dark dithered background with design tokens. Both pages exist as placeholders.
- **Stage 2, Content model:** the loader, validation and the _template folder exist. The home page lists all non-draft projects as plain text cards (title, roles, links) in the right order. Breaking a field in a project makes startup fail with a clear message.
- **Stage 3, Projects:** the styled card grid with covers, server-side filters (?role=, ?type=), and /projects/{slug} detail pages with media, highlights, write-up and the link bar. Unknown slugs and drafts return 404. Playwright and axe run in CI.
- **Stage 4, CV:** the /cv page with the Download PDF button and icon at the top, and a print stylesheet.
- **Stage 5, Interactivity and UX:** instant JS filtering that keeps the URL in sync, the light/dark toggle, skip link and focus states, reduced motion, and a responsive layout down to 320px.
- **Stage 6, Quality gates:** zero axe violations, Lighthouse 90+ (I run it manually and you fix the findings), a keyboard and screen reader pass, and a cross-browser check.
- **Stage 7, Deployment:** Dockerfile and compose (content/ mounted as a volume), Caddy, /healthz, tunnel and DNS placeholders, and the uptime monitor. `docker compose up` runs the site locally exactly as it will run on my server.
- **Stage 8, Launch:** meta and Open Graph tags, favicon, and a final link and content check.

Start now with the first stage that isn't finished in docs/plan.md.
```
