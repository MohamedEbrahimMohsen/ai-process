# Process V2 — the .NET feature pipeline

Three stages, three models, one artifact each.

| Stage | Agent | Model | Writes | Touches code? |
|-------|-------|-------|--------|---------------|
| 1 Design | `feature-planner` | **Opus** | `01-plan.md` | no |
| 2 Build | `feature-implementer` | **Sonnet** | code + tests, `02-implementation.md` | yes |
| 3 Gate | `feature-reviewer` | **Opus** | `03-review.md` | no |

`/feature <description>` runs all three.

---

## Why it is shaped this way

**The plan is the whole spec.** Sonnet never sees your original request — only `01-plan.md`. That is deliberate: it forces Opus to resolve every ambiguity in writing, in the *Decisions* table, where the reviewer can later check whether the code honoured them. A plan that leaves a question open gets an invented answer.

**The implementer declares deviations instead of improvising.** When the plan turns out to be impossible, Sonnet writes what happened into `## Deviations` rather than quietly picking something else. A declared deviation is a normal outcome. A hidden one is the failure mode this pipeline exists to catch — which is why the reviewer treats `Deviations: None.` as a claim to verify, not a fact.

**The reviewer is blind and read-only.** It has no memory of stages 1–2 and it never fixes what it finds. The moment the reviewer starts patching, it stops being an independent check and becomes a second implementer.

**Rework gets a fresh reviewer.** A reviewer that watched its own findings get obeyed will approve them. Round 2 always launches a new one.

**Two rounds, then stop.** Two failed reviews means the plan was wrong, not the implementation. Re-plan; do not retry.

---

## Install

Copy `.claude/` and `conventions/` into your repo root:

```
your-repo/
├── .claude/
│   ├── agents/
│   │   ├── feature-planner.md
│   │   ├── feature-implementer.md
│   │   └── feature-reviewer.md
│   ├── commands/
│   │   └── feature.md
│   └── skills/
│       └── dotnet-feature/
│           └── SKILL.md          ← vendored, not read from your machine
└── conventions/
    └── dotnet-testing.md
```

Nothing is resolved from `~/.claude/`. All three agents read `.claude/skills/dotnet-feature/SKILL.md` from the repo and are instructed **not** to fall back to a machine-installed skill or to load one via the Skill tool. That matters for two reasons: the pipeline stays reproducible for anyone who clones the repo, and the reviewer is guaranteed to judge against the same copy the implementer built from — otherwise a skill that drifted on one machine produces invented findings.

Because it sits at `.claude/skills/`, Claude Code also picks it up as a project skill, which takes precedence over the account-level one inside that repo. The upside is that ad-hoc requests outside `/feature` get the same style guide. The consequence is that **you must not drop this into a repo governed by a different skill** — `morabh-feature`, for instance, explicitly supersedes `dotnet-feature`. For the Morabh solution, vendor that skill here instead and repoint the three agents.

Vendored copy: byte-identical to `dotnet-feature.skill` as attached (`md5 c7e34cc9…`). When you update the skill upstream, re-vendor it and re-run the example to confirm nothing drifted.

Artifacts land in `.process/<feature-slug>/`. Commit them — they are the audit trail, and a plan is the best possible PR description.

## Run

```
/feature Admins need to be able to suspend a tenant. Suspending an already-suspended
tenant is an error, not a no-op. The action must be auditable and return updated state.
```

You get one gate: approve the plan before the implementation spends anything. Everything after that is automatic until a verdict.

---

## The one conflict you should know about

`dotnet-feature/SKILL.md` §8 ends with **"No test projects created."**

This pipeline overrides that line, and only that line. `conventions/dotnet-testing.md` is the companion the skill never had — xUnit + NSubstitute + FluentAssertions, naming, factories, and the coverage contract. Every other rule in the skill applies in test code too.

The vendored copy is deliberately left unedited so it stays diffable against the skill you maintain. Keep §8's line as-is and keep the override in `conventions/`; the skill stays honest about your production repos, and the pipeline is where tests are mandatory.

---

## Worked example — `example-suspend-tenant/`

The pipeline was run end to end against `sandbox/BoardManagement`, a 16-file skeleton in the skill's style with `Tenant.Suspend()` deliberately absent.

- `01-plan.md` — Opus. 13 numbered decisions, 8 files to create, 11 named tests.
- `02-implementation.md` — Sonnet. Eight files created, five modified, zero deviations.
- `03-review.md` — Opus. **APPROVED**, round 1, with four non-blocking notes.

The decision worth reading is **#1**: the request said "auditable", and `AuditEntity.UpdatedBy`/`UpdationDate` look like they cover it — but any later `Update(name, slug)` overwrites them and the suspension audit is lost. So the plan added dedicated `SuspendedAt`/`SuspendedBy`, and then **#3** made `Activate()` clear them to hold the invariant `SuspendedAt is not null ⇔ Status == Suspended`. That is the kind of call that is cheap in a plan and expensive in a diff.

**Decision #4** is the other one: `Suspend()` has no `Terminated` guard even though `Activate()` does. Nothing in the repo ever assigns `Terminated`, so the branch would be unreachable and untestable without reflection — which the testing convention forbids. The plan deferred it and recorded why; the reviewer independently re-derived the same conclusion and logged it as a standing domain-design finding rather than a block.

### Caveat on the example

The container had no .NET SDK and the sandbox has no `.csproj` for production code, so **`dotnet build` and `dotnet test` were never run** — the 11 tests are written, not green. Sonnet said so plainly instead of claiming a build, and the reviewer confirmed the disclosure was honest. That exchange is itself part of what the example demonstrates.

Run it in a real repo and the implementer will actually build and test.

---

## Extending it

The natural next pieces, in order of value:

1. **A `dotnet-feature` testing section** upstream, so the override in `conventions/` can be retired and the vendored copy needs no companion.
2. **`react-feature` variant** — the same three agents pointed at a vendored copy of your React skill; the handoff contract is stack-agnostic.
3. **Integration stage** — a fourth agent for EF configurations, migrations, and DI wiring, which this pipeline explicitly leaves out.
4. **Plan reuse** — when review fails twice, feed `03-review.md` back to the *planner*, not the implementer.
