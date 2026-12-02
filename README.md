# site/ — the public home page and privacy policy (v2.0)

Google's sign-in screen needs a public home page and a privacy policy on a domain the owner has verified, before the
"Claymore II Control" Google app can leave "Testing" (ROADMAP "v2.0 = going public"). Owner's pick (2026-12-02):
GitHub Pages.

- `index.html` — what the app is, download link, privacy summary, Google Drive paragraph, disclaimer.
- `privacy.html` — the privacy policy (same facts as `PRIVACY.md`; change both together). Holds the Google
  "Limited Use" statement.
- `code-signing.html` — the code signing policy the SignPath Foundation program asks for (team, roles, what is
  signed, the attribution line).
- `style.css` — no scripts, no trackers, no web fonts; light / dark from the browser.

## Publishing (only after the repo is public; GitHub Pages of a private repo needs a paid plan)
1. Repo Settings › Pages › Source: **GitHub Actions** is not needed. Pick "Deploy from a branch", branch `gh-pages`, folder `/`.
2. Make the branch from this folder: `git subtree push --prefix site origin gh-pages` (re-run after each change).
3. Address: `https://theged.github.io/Claymore-II-Control/` (+ `privacy.html`).
4. Google Cloud console › Google Auth Platform › Branding: home page = that address, privacy policy = `…/privacy.html`,
   authorised domain `theged.github.io`; verify the domain in Google Search Console (the owner's Google sign-in;
   for a `github.io` page this is a URL-prefix property proved with an HTML file or meta tag: add it to `site/`).
   **Unverified:** whether Google accepts `theged.github.io` as an authorised domain (github.io is on the public
   suffix list, so it should count as its own domain); if it refuses, a cheap own domain pointed at Pages is the fallback.
5. Audience › Publish app, then Verification Center (brand verification). Test with a Google account that is not a
   test user.

If the app gets a new name (trademark research, 2026-12-02), change the title, texts and logo here too.
