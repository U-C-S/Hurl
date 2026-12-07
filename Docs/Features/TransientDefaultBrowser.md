# Transient default browser

Use the dropdown in the selector's **Select a browser** heading to choose **15 min**, **30 min**,
**1 hour**, or **2 hours**, then select a browser or one of its alternate launch profiles.
After that browser launches successfully, Hurl sends subsequent links to the saved selection until the timer
expires.

Choose **This link only** to return to a one-time selection.

## Managing an active timer

Open the selector from Hurl's existing tray icon. The heading shows the browser name and time remaining,
for example **Firefox · 30 min left**. Note that, Remaining time is rounded up.

- **Add 15 minutes** adds to the existing expiry time.
- **End now** clears the transient default immediately.
- Other browser tiles are dimmed and disabled until the timer ends.
- The selected browser tile remains available and uses the saved profile and launch arguments.
- Currently, You need to end the timer before choosing a different browser or profile.

## Routing and State

Order of precedence: [Quick View keyboard shortcut](./QuickView.md) > transient default > [routing rules](./RuleMatching.md)

The selection state is stored in `%APPDATA%\Hurl\AppState.json`, separately from `UserSettings.json`.
Its expiry is an absolute UTC timestamp, so restarting Hurl or sleeping the computer does not restart timer.
