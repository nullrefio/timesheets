# AGENTS.md

## What this is

**Nullref.Timesheets** — time capture, approval, invoicing and payroll export for running locums and travel assignments. A proof of concept, not a live service.

## Start here

Read order when arriving cold: `C:\code\standards.md`, then
[`PLAN.md`](PLAN.md). If the plan and the standard disagree, **stop and ask**. Don't improvise.

## Layout

```
PLAN.md          The step-by-step implementation plan.
docs/            pay-rules.md (the pay engine spec), step-1-decisions.md, redesign-plan.md (steps 19-27) and next-phase-plan.md (steps 28-49).
src/             Everything that builds (.NET solution + the Website npm project). See src/AGENTS.md.
deploy/          Docker Compose template for a single host (see deploy/README.md).
deploy-private/   Git-ignored: deploy.bat, rebuild-db.bat, reset-db.bat: Lightsail deploy, demo-data load and database wipe (HireHub pattern). `deploy.bat` has run: `deploy-run.log` shows a completed deploy to timesheets.cc on 2026-10-26 (images built, `migrate` container exited, `ts-api` started). The demo-data load and the live site have not been checked from here.
documentation/   Feature tour + tech-docs (empty until the documentation step).
```

## Known gaps / verification status

Implemented step by step from PLAN.md; each step is one commit. The honest status of each project is
in its own `AGENTS.md` and in `src/AGENTS.md`. `deploy.bat` ran on Windows and the migrations ran against PostgreSQL on the Lightsail host (2026-10-26); see `src/AGENTS.md` for exactly what has and has not been verified.
