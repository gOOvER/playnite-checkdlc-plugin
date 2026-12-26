# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [Unreleased]

### Changed
- **Massive DLC Scan Speedup (20×–75× faster on Steam & GOG)**:
  - Switched Steam DLC discovery to `store.steampowered.com/api/dlcforapp` (150 ms pacing, caches 0-DLC games for 7 days) and batch-fetched up to **50 Steam DLCs per single HTTP request** via Valve's official `IStoreBrowseService/GetItems/v1` API (replacing sequential 1.2s-per-DLC `appdetails` calls, with automatic fallback).
  - Added **50-ID batch fetching** for GOG DLC metadata via `api.gog.com/products?ids=...&expand=description` (`GogApi.GetProductDetailsBatch`).
  - Added **store-level parallelism** in `CheckDlcDatabase.Refresh()` so Steam, GOG, Epic, Origin, PSN, and Nintendo libraries scan concurrently with thread-safe database updates.
  - Replaced O(N) linear ownership scans in `StoreApi.IsDlcOwned()` with an O(1) `HashSet<string>` lookup and avoided redundant DB writes in `SteamDlc`/`GogDlc`/`EpicDlc` by using `GetOnlyCache()`.
- **Steam Store Caching & Rate-Limit Pacing**: Extended `SteamApi.GetAppDetails` local cache from 24 hours (`1440` min) to 7 days (`10080` min) so repeat scans skip already cached Steam app/DLC metadata, and improved network pacing (`1200ms` base delay + `15s`/`30s` adaptive backoff on HTTP 429).
- **Reusable Store Clients & Pre-Filtered Refresh**: Reused `SteamDlc`, `GogDlc`, `EpicDlc`, `OriginDlc`, `PsnDlc`, and `NintendoDlc` client instances across games instead of reallocating per game, and filtered out disabled stores upfront in `CheckDlcDatabase.Refresh()`.

### Fixed
- **Notification Spam on Unauthenticated Stores**: Deduplicated unauthenticated store notifications in `GogDlc` and `EpicDlc` so users are notified once per session instead of once per game.
- **Playnite Freeze / Crash After Large Refresh (`0xc0000409`)**: Fixed `CheckDlcDatabase.ActionAfterRefresh()` unconditionally calling `API.Instance.Database.Games.Update(game)` on every game even when `DlcFeature` was already present, which caused a massive event storm on `EndBufferUpdate()` after scanning 1,700+ games in 32-bit Playnite.
- **Steam Owned DLCs Marked as Not Owned**: Fixed `SteamApi.GetGamesDlcsOwned()` returning early with only base games from `GetOwnedGames` (which omits DLC AppIDs) instead of merging `UserData.RgOwnedApps`, and ensured `GetDlcInfos()` still checks cached owned DLCs on disk when the Steam web cookie expires.
- **PluginListDlc Card Redesign**: Replaced the oversized 150px-row list layout and theme-gradient `ListBoxItem` fill in `PluginListDlc.xaml` with sleek compact dark cards, properly aspect-fitted 184×86 rounded thumbnails, green Owned / cyan Free / styled Price pills, smooth pixel scrolling (`CanContentScroll="False"`), and zero wasted vertical height when descriptions are collapsed.
- **GOG DLC Null Safety**: Added null guards for null product entries and empty `Slug` values in `GogApi.GetDlcInfos()`.
- **Refresh Duration Logging**: Fixed elapsed time formatting in `CheckDlcDatabase.Refresh()` to log total minutes (`(int)ts.TotalMinutes`) instead of wrapping at 60 minutes.

---

## [1.0.3] - 2026-10-17

### Fixed
- **Settings UI Freeze & Hang**: Fixed Playnite freeze and crash when opening CheckDLC settings caused by synchronous offscreen CEF browser navigation (`GetNewWebCookies`) within `GogApi.GetIsUserLoggedIn()`.
- **GOG Currency Initialization**: Made GOG currency loading non-blocking by populating standard currencies immediately and refreshing store currencies asynchronously in the background.
- **NullReferenceException in GOG DLC Fetching**: Fixed `NullReferenceException` in `GogApi.GetDlcInfos()` and `GetProductDetail()` when DLC description is null or empty after promo stripping.
- **Safe HTML Promo Stripping**: Hardened `RemoveDescriptionPromos()` in `GogApi` to always return a non-null string and handle parsing errors gracefully.

---

## [1.0.2] - 2026-10-06

### Fixed
- **DLC List Display**: Fixed bug in `CheclDlcGameView` where default price limit of 0 filtered out all paid DLCs, causing the list to appear completely empty with 0 results found.
- **UI Header Text Overlap**: Removed abandoned price limit controls that were occupying the same grid column as the hidden count text, fixing text collision and overlapping in the game view header.
- **Rounded Corners**: Added `CornerRadius="{DynamicResource ControlCornerRadius}"` to the filter options border container in accordance with the Penumbra design guidelines.

---

## [1.0.1] - 2026-10-06

### Fixed
- **Library Refresh Performance Bottleneck**: Overrode `Refresh` in `CheckDlcDatabase` to filter games upfront to only supported store libraries (Steam, GOG, Epic, etc.) or manual games, eliminating redundant iterations and UI updates over thousands of unsupported titles.
- **Removed Loop Sleep Delay**: Eliminated arbitrary 100ms thread sleep inside the refresh iteration loop.
- **Steam App Details Rate Limiting**: Reduced initial delay in `GetAppDetails` from 1,000ms to 250ms and capped retries with sane 2-second backoff (max 3 attempts instead of 10 with 20s backoff), preventing library scans from hanging for 18+ minutes per title.
- **Steam Auth Hang on Expired Cookies**: Prevented unauthenticated Steam lookups from locking the UI thread in offscreen browser renewal loops.
- **Epic Store GraphQL 404 / Bot Challenge Crash**: Safely handled non-JSON and HTTP error responses from dead/Cloudflare-protected Epic GraphQL endpoint with circuit breaker, stopping endless exception loops.

---

## [1.0.0] - 2026-10-06

### Added
- **Rebranding to CheckDLC-NG**: Official modernization and rebirth of the project as **CheckDLC-NG** maintained by gOOvER, starting at version `1.0.0`.
- **SDK-style Project Conversion**: Modernized `CheckDlc.csproj` to SDK-style (`Microsoft.NET.Sdk` with `net462` and `UseWpf`) enabling fast CLI builds via `dotnet build` and modern C# 10 language features.
- **Direct Integration of `playnite-plugincommon`**: Removed `.gitmodules` and integrated common store and control sources directly into the repository, eliminating git submodule friction.
- **Process Security**: Enforced URI scheme validation and `UseShellExecute` before opening external links to prevent command injection.
- **Dual Custom Element & Settings Support**: Registered both `CheckDlc` and `CheckDLC-NG` source names to guarantee 100% backward compatibility with existing community themes (e.g. Penumbra Themes).

### Removed
- **Legacy Package Management**: Removed `.gitmodules`, `packages.config`, and legacy `packages/` folder in favor of native NuGet `PackageReference`.

### Fixed
- **Settings Store Configuration**: Fixed bug in `CheckDlcSettingsViewModel.EndEdit()` where `CheckDlc.EpicApi.StoreSettings` was incorrectly assigned `Settings.SteamStoreSettings` instead of `Settings.EpicStoreSettings`.
- **NullReferenceException in Settings**: Added null checks for `SteamApi`, `EpicApi`, and `GogApi` during settings initialization and save operations when individual store integrations are disabled.
- **Custom Theme Button Hook**: Fixed copy-paste error in `CheckDlc.cs` where `OnCustomThemeButtonClick` listened for `PART_CustomHowLongToBeatButton` instead of `PART_CustomCheckDlcButton`.
- **Price Notification Crash**: Fixed unhandled `NullReferenceException` in background price check task when newly discovered DLC items were not present in previous database records.
- **Nintendo eShop Search Query Typo**: Removed unwanted trailing `'t'` character appended to search queries in `NintendoDlc.cs` (`select?q={term}t&fq=...`).
- **Control DataContext Recursion**: Fixed self-referencing getter recursion in `PluginButton.xaml.cs` and `PluginListDlc.xaml.cs` (`ControlDataContext = (Type)controlDataContext;`).
- **Tagging False Positive**: Fixed `GameDlc.HasAllDlc` evaluating to `true` for games with 0 DLCs, which caused false "100%" tags.
- **Manual AppId Parsing**: Added `uint.TryParse` fallback in manual Steam game assignment dialog to prevent `FormatException`.
- **Win32 File Handle Leak**: Fixed OS file handle leak in `Paths.GetFinalPathName(path)` where UNC paths returned early without closing the Kernel32 file handle.
- **Command Injection Vulnerability**: Hardened `ProcessStarter.StartUrl` and `Commands.NavigateUrl` with strict HTTP/HTTPS URI scheme validation and secure argument quoting on `cmd.exe /C start` fallback.
- **StoreApi Cookie Deletion Crash**: Guarded `CookiesDomains.ForEach` with null check in `StoreApi.cs` when clearing web cookies.
- **StoreApi Disk I/O Bottleneck**: Cached `CurrentGamesDlcsOwned` in memory to eliminate redundant disk writes and file reads on every property access.
- **Origin API Null References**: Added null checks for `GetAccessToken()` and `GetAccountInfo()` in `OriginApi.cs` to prevent NRE crashes when sessions are expired or unauthenticated.
- **SteamKit2 Hardening**: Added null and `KeyValue.Invalid` checks for SteamKit WebAPI responses (`ISteamApps`, `IStoreService`, `ISteamUser`, `IPlayerService`, `ISteamUserStats`), guarded `ulong.TryParse` for Steam IDs, and standardized achievement percentage parsing to `CultureInfo.InvariantCulture`.
- **Steam App Details Safe Lookup**: Replaced unsafe dictionary indexer in `SteamApi.GetAppDetails` with `TryGetValue` to avoid unhandled `KeyNotFoundException`.
- **GOG Image URL Handling**: Prevented invalid `"https:"` URL construction in `GogApi.cs` when product `Logo2x` is null or empty.
- **Web Redirect Loop Protection**: Added maximum redirect depth limit (5 hops) in `Web.DownloadStringData` to prevent stack overflow on circular HTTP redirects.
- **Memory & Socket Leaks in Epic API**: Removed orphaned and unused `HttpClient` instantiation in `EpicApi.QueryWishList` and ensured proper disposal via `using` statements.

### Changed
- **Price Parsing Performance**: Optimized `Dlc.PriceNumeric` and `PriceBaseNumeric` to eliminate repetitive runtime regex parsing and string allocations on data binding.
- **LINQ Allocations**: Converted redundant enumeration chains in `CheclDlcGameView.xaml.cs` and database lookups to short-circuiting calls.
- **CSV Export**: Replaced quadratic string concatenation in `GetCsvData` with `StringBuilder` and added quote escaping.

---

## [1.3] - 2025-03-24

### Added
- GOG OSS Library support.
- Manual DLC inclusion feature.
- PlayStation Store & Nintendo eShop (Europe) DLC support (experimental).

### Changed
- Updated localizations via Crowdin.
- UI improvements across views.
- Updated CSV data export format.

### Fixed
- Fixed bug where DLC covers were displayed incorrectly or failed to load.

---

## [1.2] - 2024-10-19

### Added
- Ability to manually flag specific DLCs as owned.
- Option to automatically add a tag when 100% of DLCs are owned.
- Export functionality for all owned DLCs to CSV/Excel document.

### Changed
- Updated localizations.
- UI enhancements.

### Fixed
- Fixed owned DLC detection and incorrect store links.

---

## [1.1] - 2024-09-06

### Added
- New elements and integration points for custom themes (see Wiki).

### Changed
- Updated localizations.
- UI improvements.

### Fixed
- Fixed issue with store authentication.

---

## [1.0.1] - 2023-01-02

### Changed
- Updated localizations.

### Fixed
- Minor bug fixes.

---

## [1.0] - 2022-09-24

### Added
- Compatibility exclusively with Playnite 10+.
- Display total number of owned DLCs in the DLC details view.

### Changed
- Updated localizations.

### Fixed
- Miscellaneous bug fixes.

---

## [0.6] - 2022-05-09

### Added
- Origin (EA) store DLC support.
- Notification system when tracked DLC prices change.

### Changed
- Updated localizations.

### Fixed
- Fixed currency handling issues.
- Minor bug fixes.

---

## [0.5] - 2022-02-22

### Changed
- Improved Epic Games Store DLC support.
- UI tweaks and improvements.
- Updated localizations.

### Fixed
- Minor bug fixes.

---

## [0.4.1] - 2022-01-04

### Added
- Settings options for GOG currencies.

### Fixed
- Fixed GOG currency selection bug.
- Fixed issue with free Steam DLC price display.
- Minor bug fixes.

---

## [0.4] - 2021-12-31

### Added
- Filters in DLC view (owned, hidden, free, price limit).
- New configuration options in settings.

### Changed
- UI styling and layout adjustments.
- Updated localizations.

### Fixed
- Minor bug fixes.

---

## [0.3] - 2021-12-22

### Added
- Ignorable terms configuration for import filtering.
- Controls for custom Playnite theme integration.

### Changed
- Updated localizations.

### Fixed
- Minor bug fixes.

---

## [0.2] - 2021-12-18

### Added
- Pricing display for unowned DLCs.
- Epic Games Store DLC integration.
- Dedicated view for unowned free DLCs.

### Changed
- Updated localizations.

### Fixed
- Minor bug fixes.

---

## [0.1.1] - 2021-12-15

### Changed
- Performance improvements during library scanning.
- Updated localizations.

### Fixed
- Minor bug fixes.

---

## [0.1] - 2021-12-11

### Added
- Initial release of CheckDlc for Playnite.
- Basic Steam DLC tracking and metadata retrieval.

---

## [Legacy] - Common Store & Steam Improvements (Submodule & Dependencies)

*The following notes document shared submodule updates and dependencies from commit `805bbe1`:*

### Dependencies
- **SteamKit2**: Upgraded `2.x` → `2.5.0` (latest compatible with .NET Framework 4.6.2).
- **PlayniteSDK**: Upgraded `6.11.0` → `6.16.0`.

### Bug Fixes (`SteamApi.cs` in `playnite-plugincommon`)
- **`GetGameInfos`**: Replaced `uint.Parse(id)` with `uint.TryParse` — invalid IDs no longer throw `FormatException`.
- **`GetAchievementsSchema`**: Added `TryParse` fix; returns empty collection instead of throwing.
- **`GetAchievements`**: Replaced `.Count()` (LINQ enumeration) with `.Count` (O(1) property) on `ObservableCollection`.
- **`RemoveWishlist`**: Added missing `return false` after `sessionid` check failure; removed incorrect `string.Format(UrlWishlistRemove, UserId)`.
- **`GetUsersStats`**: Replaced `ulong.Parse` with `ulong.TryParse`; returns empty list on invalid `UserId`.
- **`CheckIsPublic(AccountInfos)`**: Replaced `ulong.Parse` with `ulong.TryParse` with warn + `false` fallback.
- **`GetScreeshotsPath`**: Replaced `ulong.Parse` with `ulong.TryParse` with early return on invalid `UserId`.
- **`GetWishlistByApi`**: Fixed URL format bug where item object was passed instead of `x.Appid`; added null safety.
- **`GetAccountGamesInfosByWeb`**: Added null guard for `gamesListTemplate` before accessing `GetAttribute`.
- **`GetAchievementsByWeb`**: Replaced query selectors with null-safe access (`?.InnerHtml ?? string.Empty`).
- **`GetCurrentFriendsInfosByWeb`**: Added null-safe access (`?.`) on DOM QuerySelector calls.
- **`GetSteamUsers`**: Replaced `ulong.Parse` with `ulong.TryParse` in `loginusers.vdf` parsing.
- **`ParseDescription`**: Added null guard; returns `string.Empty` on null.
- **`GetAppDetails`**: Converted unbounded recursion into a bounded `while` loop (max 10 attempts).
- **`Login`**: Added null check for `g_rgProfileData` parse result.

### Bug Fixes (`SteamKit.cs` & `GameJoltApi.cs` in `playnite-plugincommon`)
- **WebAPI parameters**: Changed `Dictionary<string, string>` to `Dictionary<string, object>` for SteamKit2 2.5.0 API.
- **`GetAppList`**: Migrated from deprecated `ISteamApps/GetAppList` to `IStoreService/GetAppList/v1` with cursor-based pagination and fallback.
- **`GetUserStatsForGame`**: Upgraded from v1 to v2 endpoint.
- Removed stale `using SuccessStory.Models;` import in `GameJoltApi.cs`.

### New Features (`SteamApi.cs`)
- **`GetAppId` — FuzzySharp fallback**: When no exact name match is found, `Fuzz.Ratio` is used to find candidate with score ≥ 90.
- **`GetGamesDlcsOwned` — API key path**: When `UseAuth = false` and API key is set, `IPlayerService/GetOwnedGames` is used with fallback.

### Code Quality & Build
- Removed dead code: `GetDlcFromSteamDb`, `SetExtensionsAchievementsFromSteamDb`, and unused URL constants.
- Removed redundant intermediate lists and simplified field initializers.
- Fixed `PostBuildEvent` PowerShell invocation quoting in `CheckDlc.csproj`.
