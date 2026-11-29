# CLAUDE.md — promptcards

This repo follows the portfolio cooperation rules in [`../platform/CLAUDE.md`](../platform/CLAUDE.md) (a private sibling repo): the PA ticket flow, red then green, ADRs in `docs/adr/`, Terraform via CI only, and the autonomy tiers. Read them before starting any ticket. The rules below only add to them.

## Jira

- Project **PA** (`Portfolio Apps`, https://lukaszkot03.atlassian.net), label **`promptcards`**.
- Epics start at PA-198. Ticket summaries carry no code prefix; dependencies are "Blocks" links.

## Repo-specific rules

- **This repo is public.** Never commit secrets, personal data, or tenant, subscription or other cloud identifiers. Those belong in Key Vault or GitHub Actions variables and secrets.
- **Requirements:** `docs/design-spec.md` is the source of truth. Change it in the same PR as the work that depends on the change, and record the change in its Decision log. `docs/reference/` is background research only, not requirements.
- `main` is protected: every change goes through a PR.
