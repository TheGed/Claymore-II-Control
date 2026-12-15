# Google Drive backup: setting up the app's Google client (owner, once)

Users only click **Settings › General › Backup › Connect Google Drive…** and sign in. For that to work, the app needs
**one** Google Cloud "Desktop app" client, made once by the owner (not by every user). Until it is set, the app says
"Not set up in this copy of the app." and never contacts Google.

**Status (2026-11-30): the owner's client exists** (project "Claymore II Control" on the owner's second Google account;
Google Cloud now requires 2-step verification on the account). Its values are in the git-ignored `Services/DriveClient.local.cs` and built into releases (v1.9.13).
Test 2026-11-30 (owner): Connect + Back up now worked (folder and zip in Drive); tests 3-7 still to run. Before v2.0 (public repo) decide whether the values stay in the source.
The app is in **Testing** with the owner's sign-in account as the only test user (sign-ins expire after 7 days).
**Publish app** stays greyed out until Branding has a public home page + privacy policy link (+ their authorized
domain); the repo is private, so there is nothing public to link yet - do it for v2.0 (repo page + PRIVACY.md).

## 1. Make the client (about 10 minutes, free)
1. Open <https://console.cloud.google.com/> with the Google account that should own the project.
2. **Create a project**, e.g. "Claymore II Control".
3. **APIs & Services › Library** → search **Google Drive API** → **Enable**.
4. **APIs & Services › OAuth consent screen** (Google Auth Platform):
   - User type **External**; app name "Claymore II Control"; your support e-mail; developer e-mail.
   - **Data access / Scopes:** add only `.../auth/drive.file` ("See, edit, create and delete only the specific Google
     Drive files you use with this app"). It is a *non-sensitive* scope, so Google needs no security review.
   - **Audience:** while it says **Testing**, only the Google accounts listed under *Test users* can sign in (up to
     100), and their sign-in expires after 7 days. Add your own account for testing. For v2.0 (public) press
     **Publish app**: with only `drive.file` that needs no verification; users then see the app name on the sign-in page.
5. **APIs & Services › Credentials › Create credentials › OAuth client ID** → type **Desktop app** → name it → Create.
   Copy the **Client ID** and **Client secret**.

## 2. Put it into the app
- Quick test without building: Settings › Backup › **Use your own Google client (advanced)** → paste both → **Use this
  client** → **Connect Google Drive…**.
- For releases (v1.9.13, user: the values never go into git): create the git-ignored
  `app/ClaymoreIIControl/Services/DriveClient.local.cs` (`*.local.cs` is in .gitignore):
  `sealed partial class DriveBackup { static partial void BuiltInClient(ref string id, ref string secret) { id = "…"; secret = "…"; } }`
  in namespace `ClaymoreIIControl.Services`. The owner's PC has it; on another PC copy it over before `build.ps1 -Release`
  (without it the app says "Not set up in this copy of the app."). Google says a desktop app's client secret "is not
  treated as a secret" (it is inside every released exe); the sign-in is protected by PKCE and the 127.0.0.1 redirect.

## 3. What the app does (for the privacy notes)
- Sign-in opens Google's page in the user's browser; the answer comes back to a one-off listener on 127.0.0.1 (random
  port, no admin rights, closed right after).
- Access is limited to files the app made: one folder **"Claymore II Control backups"** with the backup zips
  (`ClaymoreIIControl-backup-<date>.zip`, the same zip as "Back up settings…"). The app can't see anything else.
- The lasting access (refresh token) is encrypted with Windows DPAPI for this user on this PC
  (`drive-token.bin` next to the settings) and is never put into a backup. Drive state (folder id, last upload) is in
  `drive-state.json`.
- Daily backup (off by default): at most once a day, only when the settings changed; keeps the newest 10.
- **Disconnect** deletes the token and asks Google to revoke it; the backups stay in the user's Drive.
- Hosts used: `accounts.google.com`, `oauth2.googleapis.com`, `www.googleapis.com`. Nothing else goes online.

## 4. Test list (once the client exists)
1. Connect → browser sign-in → "connected" page → the app shows "Connected · no backup yet".
2. Back up now → the folder and zip appear in drive.google.com.
3. Restore from Drive… → pick it → choose parts → settings come back (a local copy goes to `Backups\auto-*.zip` first).
4. Turn on the daily backup, change a setting, restart the app: an upload about 2 minutes later; none on the next
   start the same day; none when nothing changed.
5. 11 backups → the oldest is deleted.
6. Remove the app's access in the Google account (myaccount.google.com › Security › Third-party access) → the next
   backup says to connect again.
7. Disconnect → token file gone; Drive backups still there.

## 5. For everyone, not only test users (research 2026-12-02, for v2.0)

**The client secret has to stay in the app.** Google's native-app guide calls desktop apps "public clients" that
"cannot keep secrets confidential" and lists `client_secret` as optional for PKCE, but our "Desktop app" client was
tested on 2026-12-02: the token endpoint answers `invalid_request: client_secret is missing.` without it. So:
- the id + secret live in the git-ignored `Services/DriveClient.local.cs` on the owner's PC, and in the repo secrets
  `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET` for `.github/workflows/release.yml` (written into that file at build
  time, never committed);
- every released exe carries them (anyone can read them out). That is how Google's desktop flow works; PKCE + the
  127.0.0.1 redirect protect each sign-in, and `drive.file` only reaches the backups this Google project made.
- No token server (decided 2026-11-30: a server, cost, against "local / private").

**What "everyone can sign in" needs:**
- `drive.file` is a **non-sensitive** scope (Drive API scope guide): no security assessment (CASA), no 100-user cap
  of unverified sensitive apps. Google: "it is not mandatory for your app to complete the app verification process"
  for non-sensitive scopes; app name / logo on the consent screen need the lighter **brand verification**.
- Testing status = refresh tokens expire after 7 days (Google's OAuth 2.0 overview); Production removes that.
- Brand verification needs: a home page on a verified domain that describes the app (not only a sign-in page), the
  privacy policy on the same domain and linked from the consent screen, every authorised domain verified in Google
  Search Console by a project owner, Google's branding rules for any "Sign in with Google" button.
- Steps: repo public → GitHub Pages from `site/` (`site/README.md`) → Search Console (URL-prefix property
  `https://theged.github.io/`, HTML-file proof added to `site/`) → Branding page (home, privacy, authorised domain,
  optional 120 x 120 logo) → Audience › Publish app → Verification Center › brand verification → test with a Google
  account that is not a test user. **Unverified:** whether Google accepts the `github.io` URL-prefix proof for an
  authorised domain; fallback is a cheap own domain pointed at GitHub Pages.
- Owner-only (needs the owner's Google sign-in): Search Console, Branding, Publish, Verification Center.

Sources: developers.google.com/identity/protocols/oauth2/native-app, support.google.com/cloud/answer/13463073 and
13464321, developers.google.com/workspace/drive/api/guides/api-specific-auth, developers.google.com/identity/protocols/oauth2.

**Done 2026-12-02 (Claude in the owner's browser, owner's OK):** repo public; GitHub Pages
`https://theged.github.io/Claymore-II-Control/` (branch `gh-pages` = `site/`, push with
`git subtree push --prefix site origin gh-pages`); root repo `TheGed/TheGed.github.io` holds the Search Console file
`googlee09db23c5e0cf933.html` (keep it) and forwards to the project page; Search Console URL-prefix property
`https://theged.github.io/` verified; Branding: home + privacy + authorised domain `theged.github.io` saved (Google
accepted it); Data Access: only `drive.file` (non-sensitive); Audience: **In production**. Verification Center: data
access verification "not required"; branding "not shown to users" until brand verification (optional, not
submitted at first). **Tested 2026-12-02 16:35:** Connect Google Drive with `theged129` (not a test user) on the
owner's PC → connected, Back up now uploaded, Restore from Drive listed only that new backup (fresh Drive). Later the same
day: 120 x 120 logo (`Assets/logo.png` scaled) saved in Branding and **Verify branding** started (Branding › Information
and summary panel). Result: "The website of your home page URL … is not registered to you. Verify ownership …, then
wait 24 hours before retrying" (the Search Console property was verified the same day). **Next (2026-12-03 or later):**
Branding › Information and summary › View issues → "I have fixed the issues" → Proceed. Until then the consent screen
shows no logo; sign-in works as before. **Still to check:** the sign-in still works after 7 days (desk test).
  **Brand verification approved (seen by the owner 2026-12-15):** the consent screen now shows the C II logo and
  "Claymore II Control wants access to your Google Account", with access to "only the specific Google Drive files you
  use with this app". The 2026-12-09 "home page not registered to you" result no longer blocks it.
- v1.19.1: the browser page after Google's answer is a small card (logo-less, light / dark like the browser) that tries
  to close its tab after 3 s; browsers only allow that for some tabs, so otherwise its last line says "You can close
  this tab." The app comes to the front after a successful connect. **Unverified** in Edge / Chrome until the next
  connect.
