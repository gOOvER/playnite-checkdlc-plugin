<!-- markdownlint-disable MD033 MD041 -->

# CheckDLC-NG

[![GitHub release (latest by date)](https://img.shields.io/github/v/release/gOOvER/playnite-checkdlc-plugin?style=flat-square)](https://github.com/gOOvER/playnite-checkdlc-plugin/releases)
[![Website](https://img.shields.io/badge/playnite.goover.dev-Showcase%20%26%20Downloads-ea8024?style=flat-square&logo=googlechrome&logoColor=white)](https://playnite.goover.dev)
[![License: AGPL v3](https://img.shields.io/badge/License-AGPL_v3-blue.svg?style=flat-square)](LICENSE)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-Support-F16061?style=flat-square&logo=ko-fi&logoColor=white)](https://ko-fi.com/goover)
[![Discord](https://img.shields.io/badge/Discord-Join%20Community-5865F2?style=flat-square&logo=discord&logoColor=white)](https://dsc.gg/goover)

> **CheckDLC-NG** is an advanced extension for the [Playnite](https://playnite.link/ "Playnite - video game library manager") video game library manager that helps you inspect, discover, track, and manage downloadable content (DLCs) across your game libraries directly within Playnite.
>
> Originally created as [CheckDlc](https://github.com/Lacro59/playnite-checkdlc-plugin) by Lacro59, now modernized, secured, and actively maintained as **CheckDLC-NG** by [gOOvER](https://github.com/gOOvER).

🌐 **Official Showcase & Direct Downloads**: [https://playnite.goover.dev/](https://playnite.goover.dev/)  
[GitHub Repository](https://github.com/gOOvER/playnite-checkdlc-plugin) | [Issue Tracker](https://github.com/gOOvER/playnite-checkdlc-plugin/issues) | [Discord](https://dsc.gg/goover)

---

## 🌟 Key Improvements in CheckDLC-NG

- **Responsive Settings & GOG Fix (v1.0.3)**: Eliminated UI thread freeze when opening settings and resolved GOG DLC `NullReferenceException` on empty descriptions.
- **DLC List Display Fix (v1.0.2)**: Fixed default price filter bug that caused paid DLC lists to display as empty.
- **Clean UI & Rounded Corners (v1.0.2)**: Eliminated overlapping header text and added 8px rounded corners matching the Penumbra design system.
- **High-Performance Library Scans (v1.0.1)**: Scans are filtered upfront to supported store libraries, eliminating massive UI thread hangs and reducing scan times from 18+ minutes to seconds.
- **Optimized SteamKit2 & Circuit Breakers**: Fast Steam AppDetails queries with intelligent backoff and bot-challenge protection for Epic GraphQL endpoints.
- **Modern SDK-Style Project**: Converted to .NET SDK project targeting `.NET Framework 4.6.2` with C# 10 language features.

---

## ✨ Features

- **Multi-Store DLC Discovery**: Retrieves DLC listings and ownership data from Steam, Epic Games Store, GOG (including GOG OSS), EA App / Origin, PlayStation Network (PSN), and Nintendo eShop.
- **Ownership & Price Tracking**: Instantly see which DLCs you already own, which are unowned, and highlight free DLCs.
- **Price Change Notifications**: Monitors selected DLCs and notifies you when prices change or discounts occur.
- **Automatic Tagging & Feature Badges**: Optionally adds tags to games with available DLCs or marks games where you own 100% of all DLCs.
- **Manual Game & DLC Matching**: Search and manually assign store IDs (such as Steam AppIDs) to games that cannot be matched automatically.
- **Seamless Theme Integration**: Provides ready-to-use custom element hooks (`PluginButton`, `PluginListDlcAll`, `PluginListDlcOwned`, `PluginListDlcNotOwned`) natively integrated with themes such as [Penumbra Themes](https://github.com/gOOvER/Penumbra-Themes).
- **Data Export**: Export DLC listings and ownership statuses to CSV with built-in formula sanitization.

---

## 📸 Screenshots

<div align="left">
  <picture>
    <img alt="CheckDLC-NG Main DLC Overview" src="https://raw.githubusercontent.com/gOOvER/playnite-checkdlc-plugin/main/forum/main_01.jpg" height="220px">
  </picture>
  <picture>
    <img alt="CheckDLC-NG Settings Panel" src="https://raw.githubusercontent.com/gOOvER/playnite-checkdlc-plugin/main/forum/settings_01.jpg" height="220px">
  </picture>
</div>

---

## 🌐 Community & Translations

- **Translations**: Help translate CheckDLC-NG into your language on [Crowdin](https://crowdin.com/project/playnite-extensions).
- **External Dependencies**: CheckDLC-NG leverages the modern [SteamKit2](https://github.com/SteamRE/SteamKit) library for high-speed, secure communication with Steam Web APIs.

---

## ☕ Support & Donate

If you enjoy CheckDLC-NG and would like to support ongoing development:

[![Discord](https://img.shields.io/badge/Discord-Join%20Community-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://dsc.gg/goover)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-Support%20gOOvER-F16061?style=for-the-badge&logo=ko-fi&logoColor=white)](https://ko-fi.com/goover)

Direct link: [https://ko-fi.com/goover](https://ko-fi.com/goover)

---

## 📄 License

This project is licensed under the **GNU Affero General Public License v3.0 (AGPL-3.0)**. See [LICENSE](LICENSE) for details.
