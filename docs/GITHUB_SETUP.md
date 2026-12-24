# Setting up the team repository

Do this once, at the start of the project. Every member then contributes through their own account.

## 1. Create the repository (Project Coordinator)

1. Create a new **public** repository on GitHub (for example `mizan-weighbridge`) under one member's account or a GitHub
   organization for the team. Do not add a README there (this one already has it).
2. In *Settings > Collaborators*, invite every team member with **Write** access.
3. Push the code:

```
git init
git add .
git commit -m "Initial import of the Mizan prototype"
git branch -M main
git remote add origin https://github.com/OWNER/REPO.git
git push -u origin main
git checkout -b develop
git push -u origin develop
```

4. Replace `OWNER/REPO` in `README.md` (the CI badge and the clone address).

## 2. Protect the branches (Project Manager)

*Settings > Branches > Add rule* for `main` and for `develop`:

* Require a pull request before merging, with 1 approval.
* Require status checks to pass: **build-and-check** (appears after the first CI run).
* Do not allow bypassing the settings.

Set `develop` as the default branch (*Settings > General*), so pull requests target it automatically.

## 3. Plan the work (Project Manager)

1. Create a **Project** board (*Projects > New project > Board*) with columns *Backlog, Sprint, In progress, Review, Done*.
2. Turn each requirement of the PAD (FR-.., NFR-..) and each planned item (coverage, fuzz tests, pilot, manual) into an
   issue with the *Feature or task* template, and assign it to a member following the work distribution in the PAD.
3. Create one **milestone** per checkpoint: PAD (week 4), Mid-project review (week 8), Pilot (week 12), Final (week 14).

## 4. Each member

```
git clone https://github.com/OWNER/REPO.git
git config user.name  "Your Name"
git config user.email "you@example.com"     # the e-mail of your GitHub account, so commits count for you
```

Then follow `CONTRIBUTING.md` for every task: branch from `develop`, commit, push, pull request, review.

## 5. Releases (Project Manager)

At each milestone, open a pull request from `develop` into `main`, merge it after review, and tag it:

```
git checkout main && git pull
git tag -a v2.1.0 -m "Mid-project review"
git push origin v2.1.0
```

Attach the installer (`installer\output\Mizan_Setup_*.exe`) to the GitHub release.
