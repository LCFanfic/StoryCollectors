# StoryCollectors

The JSON exports are imported by `scripts/import-mbs-stories.ps1` and `scripts/import-ao3-stories.ps1` in the sibling repository `LCFanficSource`. Renaming a field or changing its meaning breaks them.

## Access to lcficmbs.com

- Every request needs the header `x-whitelist-request` and the cookie `humans_21909=1`. The board rejects a request that carries the cookie twice.
- The header value is a secret. It comes from the command line only. Never write it to code, tests, docs, logs or commit messages.
- Automated tests never contact the live site. Run the collector against it only when asked, with as few requests as possible.

## How the board behaves

- `/topics/<n>` takes the number of **any** post and opens the page holding it. On later pages `og:url` names the first post of that page, not the thread.
- The key `mbs<n>` is the lowest `post_id` of a TOC topic, never its `topic_id`.
- TOC posts are often written by a moderator, so their user is not the author of the story.
- The CSS class of a username depends on the role (`username`, `adminname`, `globalmodname`).
- Times in `toc-entries.json` are UTC; times on the pages are not. Never compare the two.
- `last_edited_timestamp` is `null` for edits made with "Mark As Edited" unticked. The fingerprints in the state file catch these. On a first run they may be missed, which is accepted.

## Decisions of the owner

- A story part ends at the first reply by someone else. Longer posts of the author after that are only logged, for now.
- Short "bump" posts are exported and logged. They are cut by hand.
- A completed story with a missing or unreadable chapter fails as a whole. Old stories that fail because of this are accepted.
- Merging an `mbs<n>` record with its archived story is manual, because there is not always an obvious match.

## Code

- Inject collaborators as services through the constructor. Do not pass delegates to methods.
- A string or pattern that carries data, a decision or logic is defined once. Text that merely happens to be the same, such as messages or column names, is not duplication.
- Use prepared, compiled regexes only.
- An error about one entry of a file must say which entry.
- Prefer the simplest code that reads the known page structure over handling cases the board does not produce.
- Test data is short and uses lorem ipsum, never real story text.

## Git

- Always rebase a branch on top of `main` before merging it. Resolve a conflict in the commit where it happens, never in the merge commit.
- Merge with a merge commit, never fast-forward. Afterwards rebase the other open branches.
- Fold review fixes into the commits they belong to before merging.
- Push only when asked.
- `docs/` holds local working files. Do not commit it.
