---
title: NAS settings are set from the web UI; what is saved there is applied as the environment variable and wins over compose
author: Claude
date: 2026-12-15
branch: main
cost: { minutes: 7, tokens: 69405 }
id: l-6a01c4dc
scope: repo
status: active
src: agent
touches:
  - CHANGELOG.md
  - package.json
  - package-lock.json
  - frontend/src/pages/GameDetails.tsx
  - frontend/src/pages/Status.tsx
  - frontend/src/utils/__tests__/formatBytes.test.ts
  - frontend/src/utils/__tests__/gogDownloads.test.ts
  - frontend/src/utils/formatBytes.ts
  - frontend/src/utils/gogDownloads.ts
  - src/RetroArr.Api.V3/DownloadClients/DownloadClientController.cs
---

## Decided
The owner wants every NAS setting on a settings page instead of in the compose file. The NAS edition already reads its settings as environment variables in many places (FILE_ACTIONS, CLEANUP_DAYS, PS_ZSTD_LIBRARY and so on). So the page does not change how any job reads them. It works like this:
- The page saves values in nas-settings.json in the config folder.
- They are set as the environment variables at startup, before any service is built, and again on every save.
- A saved value wins over compose. An emptied field gets compose's value back, kept from startup, and failing that RetroArr's own default.
- The archive password list (archive-passwords.txt) is edited on the same page.

## Tried and ruled out
Putting API keys and account passwords on the page (OPENAI_API_KEY and the like). They stay in compose, so they never sit in a JSON file the API hands out.

## Watch out
- Some jobs read a variable once when they are built: the BIOS folder, the cleanup days and folders, the Switch parts folder and merge interval. A change to those takes effect after a restart. The page says so.
- A new NAS setting must be added to NasSettingsService.Definitions to show up on the page.
- The sidebar label goes through t('settingsNas'), because a contract test fails on untranslated labels.

In the code: Configuration/NasSettingsService.cs, Api.V3/Settings/NasSettingsController.cs (/api/v3/settings/nas, /passwords), Program.cs (Apply before services), frontend/src/components/settings/NasSettingsTab.tsx, translations settingsNas.
