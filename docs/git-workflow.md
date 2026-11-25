# Git workflow

How work moves from a backlog item to `main`. It applies the feature loop and checkpointing rules in `docs/plan.md` ("Workflow") to Git and GitHub. If this file and `plan.md` disagree, `plan.md` wins; report the conflict.

**Commit rule (always true):** nothing is committed, pushed, merged, tagged, reverted or reset without explicit approval from the human developer. Agents prepare the change, show the gate output and the proposed commit message, then wait.

## Where things live

| Thing | Where |
|-------|-------|
| Backlog | GitHub issues in `TrystVar/Game-Dev-Portfolio`, one per `plan.md` checklist item |
| Board | GitHub Project "TrystVar's Game Dev Portfolio Project" |
| Stages | Milestones `Stage 0` … `Stage 8`, plus `Separate tasks` |
| Source of truth for scope | `docs/plan.md` (an issue is a pointer to a plan item, not a second spec) |

### Labels
- **Type:** `type:feature`, `type:test`, `type:infra`, `type:content`, `type:docs`, `type:quality`, `type:checkpoint`.
- **Owner:** `owner:human` for items only the human developer can do (content, CV PDF, domain, manual checks). Unlabelled items are worked by the agents.

## Board statuses and the feature loop

| Status | Meaning | Feature-loop steps | Moved by |
|--------|---------|--------------------|----------|
| **Backlog** | Not in the current stage | | |
| **Ready** | In the current stage and unblocked | | Claude at stage start |
| **In progress** | Being built | 1–5 (analyse, examine, identify, base implementation, tester) | Claude when step 1 starts |
| **In review** | Reviewer reflection and refinement | 6–8 (review, refine, document) | Claude when step 6 starts |
| **Done** | Commit approved and pushed to the stage branch | 9 (checkpoint) | Claude after the human developer approves |

Blocked items stay in their status and get a comment saying what blocks them and who must act. The issue closes when the stage PR merges into `main`.

## Branches

- `main`: only validated, approved states. Every merge into it is tagged `stage-N-done`.
- `stage-N-<topic>` (e.g. `stage-1-foundation`): one per stage, branched from `main` at stage start. All feature commits for the stage go here.
- No other long-lived branches. Throwaway experiments stay local and are never pushed.

## Lifecycle

### Stage start
1. Confirm the previous stage is merged and tagged.
2. `git switch main && git pull`, then `git switch -c stage-N-<topic>`.
3. Move the stage's issues from Backlog to Ready.
4. Open a **draft** PR `stage-N-<topic>` → `main` titled "Stage N: <topic>" so the stage has one place for review notes. (Pushing the empty branch to open it counts as a checkpoint and needs approval.)

### Each feature (one issue, sometimes two closely linked ones)
1. Move the issue to **In progress**. The developer agent writes the acceptance criteria as an issue comment (feature-loop step 1).
2. Steps 2–5 happen locally. Nothing is committed.
3. Move to **In review** for steps 6–8. Post the reviewer's verdict as an issue comment.
4. **Checkpoint:** show the human developer the gate output (`dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`) and the proposed commit message. On approval: commit, push the stage branch, move the issue to **Done**.

Gates must be green before the checkpoint. Never commit a red state.

### Stage end
1. Refactoring pass, then the gates again (one approved commit if anything changed).
2. Reviewer reviews `git diff main...HEAD`; post the verdict on the PR.
3. Mark the PR ready for review, with `Closes #…` for every issue in the stage.
4. On the human developer's approval: merge with a **merge commit** (not squash, so per-feature commits stay as rollback points), then `git tag stage-N-done` on `main` and push the tag.
5. Delete the stage branch.

## Commit messages

```
<area>: <imperative summary, ≤ 72 chars>

<why, if not obvious>

Refs #<issue>
```

`<area>` is a module from `plan.md` (e.g. `content`, `filtering`, `pages`, `css`, `js`, `deploy`, `tests`, `docs`, `ci`). Use `Refs`, not `Closes`, on stage-branch commits; the stage PR closes the issues.

## Rollback

- **One feature:** `git revert <commit>` on the stage branch, approved like any commit. Move the issue back to In progress.
- **Whole stage:** reset the stage branch to the last `stage-N-done` tag. Needs explicit approval, and a force-push of the stage branch only (never `main`).
- **After merge to `main`:** `git revert -m 1 <merge commit>`, never a force-push.
- Every rollback gets a row in the `plan.md` change log.

## Plan changes

A new or changed requirement is a change to `plan.md` first (with a change-log row), then a new or edited issue that points to it. Removing a plan item closes its issue as "not planned" with a link to the change-log row.
