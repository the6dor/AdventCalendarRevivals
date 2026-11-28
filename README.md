# Advent Calendar for Revivals

A Christmas advent calendar for **Prometheus-based** Roblox revivals. Players open one door a day from December 1 to 25 and get Robux or an item. Staff pick each day's reward in the admin panel.

- 25 doors on the home page, shown only December 1–25 (days change at midnight UTC)
- Each day's reward is either Robux or one regular (non-limited) wearable item
- Rewards stay hidden until a player opens that door; day 25 is shown as a "Christmas surprise"
- One claim per player per day, safe against double clicks and races (economy lock + advisory lock)
- Admin page to set or clear each day; a day can't be changed once someone has opened it
- Staff preview of any December day: `/home?adventPreview=2026-12-09` (read-only)

## Files

| File | Goes to (Prometheus layout) |
|---|---|
| `migrations/20261128120000_addAdventCalendar.js` | `services/api/migrations/` |
| `backend/AdventCalendarService.cs` | `services/Roblox/Roblox.Services/` |
| `backend/AdventCalendarController.cs` | `services/Roblox/Roblox.Website/Controllers/v1/` |
| `tests/AdventCalendarTests.cs` | `services/Roblox/Roblox.Libraries.UnitTest/` (optional) |
| `frontend/services/advent.js` | `services/2016-roblox-main/services/` |
| `frontend/components/adventCalendar/` | `services/2016-roblox-main/components/` |
| `admin/AdventCalendar.svelte` | `services/admin/src/pages/` |

## Install

1. **Copy the files** to the places in the table.

2. **Run the migration** (creates the tables `advent_day` and `advent_claim`), the same way you run your other migrations, for example `npx knex migrate:latest` in `services/api`.

3. **Show the calendar on the home page.** In your home page component (Prometheus: `components/prometheusHome/index.js`):
   ```js
   import AdventCalendar from '../adventCalendar';
   // ...where you want it in the page:
   <AdventCalendar />
   ```
   It renders nothing outside December 1–25.

4. **Let the Robux counter update right away** (optional). In `stores/authentication.js`, add `setRobux` next to `robux` in the returned object:
   ```js
   robux,
   setRobux,
   ```

5. **Add the admin page.** In `services/admin/src/App.svelte`:
   ```svelte
   import AdventCalendar from "./pages/AdventCalendar.svelte";
   <!-- inside the router: -->
   <Route path="/admin/advent">
       <AdventCalendar />
   </Route>
   ```
   In `components/templates/SideNav.svelte`, import `GiftIcon` from `svelte-feather-icons` and add a link:
   ```js
   { name: "Advent Calendar", link: "/admin/advent", icon: GiftIcon, permission: "ManagePromocodes" },
   ```
   Then rebuild the admin bundle.

6. **Rebuild and restart** the backend and frontend, then set rewards for all 25 days before December 1.

## Customising

- **Who can manage it:** it uses the `ManagePromocodes` permission (promo codes also hand out free Robux and items). Change `Access.ManagePromocodes` in the controller if you want another one.
- **Which items can be rewards:** `IsRewardable` in `AdventCalendarService.cs`.
- **Main + alt share one gift:** by default every account gets its own gift. If your revival links accounts (for example by Discord), change `ClaimKey` in `AdventCalendarService.cs` to return something linked accounts have in common. There's an example in the comment above it.
- **Colours:** `adventCalendar.module.css` uses your site's CSS variables (`--text`, `--muted`, `--line`, `--card`, `--tile`) with dark defaults, and switches to green when `<html>` or `<body>` has the class `theme-christmas`.
- **Title text:** `frontend/components/adventCalendar/index.js`.

## API

| Method | Path | Who |
|---|---|---|
| GET | `/apisite/advent/v1/calendar` | signed-in player (`?asOf=YYYY-MM-DD` = staff preview) |
| POST | `/apisite/advent/v1/claim` | signed-in player |
| GET | `/admin-api/api/advent?year=2026` | staff |
| POST | `/admin-api/api/advent/{year}/{day}` body `{ "robux": 100 }` or `{ "assetId": 123 }` | staff |
| POST | `/admin-api/api/advent/{year}/{day}/clear` | staff |

Made for the Prometheus revival.
