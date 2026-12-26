# AGENTS.md

Generates once into InMemory with the clock pinned to 2026-10-24 and checks the plan's shape (10 facilities, 3+ zones including
California, 40 assignments, every timesheet and invoice status, two payroll batches), gap-free invoice numbers, one live invoice per timesheet,
the payroll adjustment, determinism by seed, and that a non-empty database is cleared before generating. About 30 s, because generation drives the whole service graph.
