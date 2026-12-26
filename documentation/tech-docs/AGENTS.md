# AGENTS.md

## What this is

Static technical documentation for Nullref.Timesheets: plain HTML, no framework, light and dark themes.

## Rules

- Edit `_src/parts/<page>.html` (the page body, starting with an `<h1>`), then run `python3 _src/build.py`. It rewrites the pages in this folder and checks every page exists, has an `<h1>` and has no broken links or anchors. `--check` verifies without writing.
- Never edit the generated `*.html` files in this folder.
- To add a page, add it to `PAGES` in `build.py` and add its part.
- Content summarises the `AGENTS.md` files, `docs/pay-rules.md` and `SCHEMA.md`. When those change, update the parts. Do not invent behaviour: check the code.
- `../index.html` is the non-technical feature tour and must stay free of stack detail.
