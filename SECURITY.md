# Security

Claymore II Control has a keyboard hook, so security reports matter a lot to us.

**Please report a problem privately**: on GitHub, open the repository's **Security** tab and choose **Report a
vulnerability**. Please do not open a public issue for it. You'll get an answer as soon as the owner can; fixes go out
as a normal release with a note in the release text.

What counts: anything that lets another program or user read key presses through this app, run commands through its
macros or its named pipe, write to its settings from outside your Windows account, or makes the updater install
something that isn't the real release. What the app is meant to read and send is in [PRIVACY.md](PRIVACY.md).
