# Code signing and privacy

**SmartSidebar releases are not digitally signed yet.** Windows may therefore show a SmartScreen warning ("Windows protected
your PC") when you open the installer: choose "More info", then "Run anyway". If Smart App Control is on, Windows may block
the installer altogether.

SmartSidebar is a sidebar for Windows, open source under the [MIT license](LICENSE). What it does is described in the
[README](README.md).

## How releases are built

The files published as [GitHub releases](https://github.com/Vito-Dem/SmartSidebar/releases), `SmartSidebar-Setup.exe` and
`SmartSidebar-win-x64.zip`, are built from this repository by GitHub Actions
([`.github/workflows/release.yml`](.github/workflows/release.yml)) from a version tag. Third-party libraries (MailKit, MimeKit,
System.Management and the other NuGet packages) are included as published by their authors.

## How to check a download

GitHub shows the SHA-256 digest of each file on the release page. Compare it with the one of the file you downloaded:

```powershell
Get-FileHash .\SmartSidebar-Setup.exe -Algorithm SHA256
```

The update button in the bar makes the same check on the zip before installing it.

## Team roles

SmartSidebar is maintained by one person.

- Committers and reviewers: [Vito-Dem](https://github.com/Vito-Dem)
- Releases: [Vito-Dem](https://github.com/Vito-Dem)

Changes from anyone else arrive as pull requests and are reviewed before they are merged.

## Privacy policy

This program will not transfer any information to other networked systems unless specifically requested by the user or the
person installing or operating it.

The connections it makes, each one started by a choice of the user:

| When | Where | What is sent | How to turn it off |
|------|-------|--------------|--------------------|
| Weather card, after you search and choose a city | [Open-Meteo](https://open-meteo.com) ([terms and privacy](https://open-meteo.com/en/terms)) | the city name you type, then its coordinates | do not choose a city, or hide the card |
| Mail card, for the accounts you add | the IMAP servers of those accounts | your address and password, to read the mailbox (read-only) | remove the accounts |
| Update check, every 6 hours | GitHub API ([GitHub privacy statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement)) | a request for the latest release of this repository, with no personal data | Settings > General > "Avvisami quando c'è una nuova versione" |

Mail passwords are stored only on this PC, encrypted with Windows DPAPI. Everything else stays in `%APPDATA%\SmartSidebar`.
SmartSidebar also reads, without changing them, the files that Claude Code keeps on this PC, to show its sessions; nothing is
sent anywhere.

Updates are installed only after the user clicks the update button. The installer installs for the current user only, asks
before turning on start with Windows, and can be removed from Windows Settings > Apps.
