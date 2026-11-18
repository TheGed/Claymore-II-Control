# Google Drive backup: setting up the app's Google client (owner, once)

Users only click **Settings › General › Backup › Connect Google Drive…** and sign in. For that to work, the app needs
**one** Google Cloud "Desktop app" client, made once by the owner (not by every user). Until it is set, the app says
"Not available in this copy of the app yet" and never contacts Google.

**Status (2026-11-18): written, built, not yet tested end to end.** Testing needs the client below.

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
- For releases: put both values into `BuiltInClientId` / `BuiltInClientSecret` at the top of
  `app/ClaymoreIIControl/Services/DriveBackup.cs` and build. Google says a desktop app's client secret "is not treated
  as a secret" (it ships in every copy); the sign-in is protected by PKCE and the 127.0.0.1 redirect.
  The repository is private until v2.0; decide before going public whether the values stay in the source.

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
