# Contributing to Mizan

This is how our team works on the repository. Following it keeps `main` always working and makes every member's
contribution visible in the history.

## Branches

| Branch | Purpose | Who merges |
|---|---|---|
| `main` | Released, tested versions only. Each release is tagged (`v2.0.0`, `v2.1.0`, ...). | Project Manager, at a milestone |
| `develop` | The integration branch. Always builds and passes all checks. | Any member, through a reviewed pull request |
| `feature/<issue>-<name>` | One feature or task, e.g. `feature/23-truck-fees` | You, into `develop`, after review |
| `fix/<issue>-<name>` | A bug fix | You, into `develop`, after review |
| `hotfix/<name>` | Urgent fix to a release: branch from `main`, merge into `main` **and** `develop` | Project Manager |

Both `main` and `develop` are protected on GitHub: no direct pushes, one approving review, and the CI check must pass.

## Workflow for one task

```
git checkout develop
git pull
git checkout -b feature/23-truck-fees
# ... work, commit often ...
dotnet run --project tests/Mizan.SelfCheck -c Release
git push -u origin feature/23-truck-fees
```

Then open a pull request into `develop` on GitHub, fill in the template, link the issue and ask a teammate to review.

## Commits

* One logical change per commit, written in the imperative: `Add fee per truck type to receipts`.
* Reference the issue: `Add fee per truck type to receipts (#23)`.
* Commit under your **own** name and e-mail (`git config user.name` / `user.email`), so the history shows who did what.

## Tests first

For a new rule, write the failing check in `tests/Mizan.SelfCheck` first, then make it pass (test-driven development),
and commit both. Business rules live in `Mizan.Core`, never in a screen, so they can always be checked without a window.

## Code style

* Follow the layering in `docs/ARCHITECTURE.md`: Core knows nothing about Avalonia or SQLite.
* Public types and members get `///` XML comments.
* Every visible text goes into the translation table in English and Amharic (`docs/TRANSLATIONS.md`).
* Never commit secrets, licence private keys, databases or customer data.

## Reviews

The reviewer checks that the change does what the issue says, that checks were added, that the CI is green, and that the
code is readable. Approve, or leave concrete comments. Resolve every comment before merging.
