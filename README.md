# Client screenshots for NosCore PRs

One folder per PR (`pr-<number>/`): the before/after images and `comment.md`, the comment
to post on that PR. Each `comment.md` references its images by relative path
(`./<file>.jpg`), so `gh pr comment <n> --body-file pr-<n>/comment.md --attach ...` from
inside the folder rewrites the references to the uploaded assets.

Captured with ClientLab (browser build) against a local stack. No official-server logs or
captures are stored here.
