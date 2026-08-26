---
description: Design → implement → review a .NET feature (Opus plans, Sonnet implements, Opus reviews)
argument-hint: <feature description>
allowed-tools: Task, Read, Write, Bash, Grep, Glob
---

Run the three-stage feature pipeline for: **$ARGUMENTS**

You are the orchestrator. You do not plan, implement, or review yourself — you route, gate, and report. Writing code yourself defeats the entire pipeline.

## Setup

Derive a kebab-case `<feature-slug>` from the request and create `.process/<feature-slug>/`.

## Stage 1 — Plan (Opus)

Launch the `feature-planner` subagent with the raw feature request and the slug.

It writes `.process/<feature-slug>/01-plan.md`.

**Gate.** Show the user the plan's *Goal*, *Scope*, *Decisions*, and *Files to create* — not the whole document — and ask for approval before spending an implementation. If the plan comes back `BLOCKED`, stop and surface the decision it needs.

## Stage 2 — Implement (Sonnet)

Launch the `feature-implementer` subagent with the path to `01-plan.md` and the slug. Pass the path, not the contents — it must read the plan itself.

It writes `.process/<feature-slug>/02-implementation.md`.

## Stage 3 — Review (Opus)

Launch the `feature-reviewer` subagent with the paths to `01-plan.md` and `02-implementation.md` and the slug. It reads the working tree itself.

It writes `.process/<feature-slug>/03-review.md`, whose first line is `VERDICT: APPROVED` or `VERDICT: CHANGES_REQUESTED`.

## The loop

- **APPROVED** → done. Report the summary below.
- **CHANGES_REQUESTED, round 1** → launch a fresh `feature-implementer` in rework mode with `03-review.md`. Then launch a **fresh** `feature-reviewer` on the result (never continue the previous reviewer — a reviewer that watched itself get obeyed stops being independent). Write `03-review-r2.md`.
- **CHANGES_REQUESTED, round 2** → stop. Do not start round 3. Present the still-open findings and hand the decision to the user. Two failed rounds means the plan was wrong, not the implementation — the fix is usually to re-plan, not to retry.

## Report

When the pipeline ends, give the user:

- Verdict and how many rounds it took
- Files created and modified, with line counts
- Any deviations the implementer declared
- Any non-blocking findings, as a follow-up list
- Whether the build and tests were actually run, or only claimed

Do not paste the artifacts into chat. Link the three files under `.process/<feature-slug>/` and keep the summary short.

## Rules

- Never skip a stage, even for a one-line change. A one-line change with no plan is how the wrong one-line change ships.
- Never let one subagent do two stages.
- Never edit the artifacts yourself. They are the audit trail.
