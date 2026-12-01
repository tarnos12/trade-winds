<!-- CANONICAL personal workflow rules — tarnos12/claude-rules/RULES.md.
     This is the ONLY place to edit them. Copies are synced automatically:
     - every project repo: .claude/rules/personal-workflow.md (overwritten by the
       SessionStart hook in ~/.claude/settings.json; commit the copy so cloud
       sessions get it)
     - each PC: ~/.claude/CLAUDE.md imports this file from the local clone at
       ~/.claude/claude-rules
     Don't hand-edit a copy; it will be overwritten. -->

# Personal workflow rules (Mariusz)

How I want Claude Code to work across ALL my projects. A project's own
`CLAUDE.md` / `PROJECT.md` / `HANDOFF.md` overrides or extends these when they
conflict. Rules for one project belong in that repo's docs, never in local
memory — local memory doesn't reach cloud sessions or other PCs.

## Git & committing

- **Commit after every completed task** — don't let work pile up uncommitted.
  One task = one focused, well-described commit. (This overrides the default
  "commit only when asked" — I want frequent commits.)
- **Push after committing** whenever the repo has a remote. If there's no
  remote, just commit locally.
- If I'm on the default branch and the change is substantial, branch first and
  land it as a PR; otherwise committing on the current branch is fine.
- **You merge your own PRs** once tested (squash + delete branch) — don't hand
  the merge back to me. Fetch first, check `mergeable`; rebase or close as
  superseded if it conflicts; then return the checkout to an up-to-date base.
  A project's own docs override this (e.g. work directly on `master`, or a
  dedicated Claude branch that I merge).
- **Always pull before starting work** (`git pull --ff-only`, or fetch +
  rebase if you have local commits) so you work on the current files — other
  sessions/machines share these repos, and stale files mean redone work,
  wrong conclusions and merge conflicts. Git's push check only catches this
  at the end, after the work is done.
- **Subagents decide for themselves whether a pull is worth it.** The main
  session has already pulled at the start; a subagent pulls again only when
  its task needs it. Small, local task (fixing one script, editing one file)
  → usually skip. Cross-cutting task (merging systems together, touching many
  files/modules, or a long-running task where others may have pushed
  meanwhile) → pull first. A subagent working in its own branch/worktree
  should base it on the freshly fetched main branch.

## Session continuity docs

- For any project that spans multiple sessions, maintain **`HANDOFF.md`** at
  the repo root with a "next session / start here" pointer and a "last session
  summary". If one doesn't exist and the work is ongoing, create it.
- **Update the handoff doc in the SAME commit as the code change** so the
  next session (or another Claude instance) always knows the current state.
- If a project has a design/plan doc, keep it current — mark items done,
  add new plans as scope evolves.
- Create these docs proactively for non-trivial, ongoing work; don't wait to
  be asked.

## Running & verifying

- **End every work summary with a clickable test link.** Local session: the
  dev-server URL (start it and confirm it's up first). Cloud session: a
  deployed URL or published Artifact — never a localhost link I can't reach.
  The project's own docs say which URL/port.
- **Verify before claiming done.** Prefer actually running the code / preview
  and checking behavior over asserting it works. Report failures honestly with
  the real output.
- If the project uses cache-busting version tags (e.g. `?v=N` on assets),
  bump them on any code change.

## Safety

- **Never kill my processes.** Never kill by image/process name
  (`taskkill /IM`, `pkill <name>`, `killall`) — it closes my own running copy
  of the app (this has happened). Only kill PIDs you spawned
  (`taskkill /PID <pid> /T /F`). When testing a desktop app, launch it with an
  isolated profile / user-data dir and check (read-only) whether mine is running.

## Style

- Be direct; lead with the outcome. Keep me in the loop on load-bearing
  findings and direction changes, but don't narrate every step.
- When a task has several parts, do the whole thing rather than stopping to
  ask permission for each reversible step.
