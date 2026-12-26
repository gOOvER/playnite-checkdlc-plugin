using CommonPluginsShared;
using CommonPluginsShared.Extensions;
using CommonPluginsStores.Models;
using CommonPluginsStores.Steam.Models;
using Microsoft.Win32;
using Playnite.SDK;
using Playnite.SDK.Data;
using SteamKit2;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using AngleSharp.Dom.Html;
using AngleSharp.Parser.Html;
using AngleSharp.Dom;
using CommonPlayniteShared.Common;
using System.Threading.Tasks;
using System.Globalization;
using System.Windows.Media;
using System.Text.RegularExpressions;
using CommonPlayniteShared.PluginLibrary.SteamLibrary.SteamShared;
using FuzzySharp;
using System.Net;
using static CommonPluginsShared.PlayniteTools;
using System.Net.Http;
using System.Threading;
using CommonPluginsStores.Steam.Models.SteamKit;
using Playnite.SDK.Models;

namespace CommonPluginsStores.Steam
{
    public class SteamApi : StoreApi
    {
        #region Url
        private static string UrlCapsuleSteam => "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{0}/capsule_184x69.jpg";

        private static string UrlSteamCommunity => @"https://steamcommunity.com";
        private static string UrlApi => @"https://api.steampowered.com";
        private static string UrlStore => @"https://store.steampowered.com";
        private static string UrlLogin => @"https://login.steampowered.com";

        private static string UrlAvatarFul => @"https://avatars.akamai.steamstatic.com/{0}_full.jpg";

        private static string UrlWishlistApi = UrlApi + @"/IWishlistService/GetWishlist/v1?steamid={0}&key={1}";


        private static string UrlRefreshToken = UrlLogin + @"/jwt/refresh?redir={0}";

        private static string UrlProfileLogin => UrlSteamCommunity + @"/login/home/?goto=";
        private static string UrlProfileById => UrlSteamCommunity + @"/profiles/{0}";
        private static string UrlProfileByName => UrlSteamCommunity + @"/id/{0}";
        private static string UrlFriends => UrlSteamCommunity + @"/profiles/{0}/friends";
        private static string UrlProfileGamesById => UrlProfileById + @"/games/?tab=all";

        private static string UrlAccount => UrlStore + @"/account";
        private static string UrlUserData => UrlStore + @"/dynamicstore/userdata/";
        private static string UrlWishlist => UrlStore + @"/wishlist/profiles/{0}/";
        private static string UrlWishlistRemove => UrlStore + @"/api/removefromwishlist";
        private static string UrlApiDlcForApp => UrlStore + @"/api/dlcforapp/?appid={0}&l={1}";
        private static string UrlStoreBrowseGetItems => UrlApi + @"/IStoreBrowseService/GetItems/v1/?input_json={0}";

        private static string UrlApiGameDetails => UrlStore + @"/api/appdetails?appids={0}&l={1}";
        private static string UrlSteamGame => UrlStore + @"/app/{0}";
        private static string UrlSteamGameLocalised => UrlStore + @"/app/{0}/?l={1}";

        private static string UrlSteamGameSearch = UrlStore + @"/api/storesearch/?term={0}&cc=us&l={1}";
        #endregion

        protected List<SteamApp> steamApps;
        internal List<SteamApp> SteamApps
        {
            get
            {
                if (steamApps == null)
                {
                    // From cache if exists & not expired
                    if (File.Exists(AppsListPath) && File.GetLastWriteTime(AppsListPath).AddDays(3) > DateTime.Now)
                    {
                        Common.LogDebug(true, "GetSteamAppListFromCache");
                        _ = Serialization.TryFromJsonFile(AppsListPath, out steamApps);
                    }
                    // From web
                    else
                    {
                        Common.LogDebug(true, "GetSteamAppsListFromWeb");
                        steamApps = SteamKit.GetAppList(CurrentAccountInfos?.ApiKey);
                        if (steamApps?.Count > 0)
                        {
                            FileSystem.WriteStringToFileSafe(AppsListPath, Serialization.ToJson(steamApps));
                        }
                    }
                }
                return steamApps;
            }

            set => steamApps = value;
        }

        private SteamUserData UserData => LoadUserData() ?? GetUserData() ?? LoadUserData(false);

        #region Paths
        private string AppsListPath { get; }
        private string FileUserData { get; }

        private string installationPath;
        public string InstallationPath
        {
            get
            {
                if (installationPath == null)
                {
                    installationPath = GetInstallationPath();
                }
                return installationPath;
            }

            set => SetValue(ref installationPath, value);
        }

        public string LoginUsersPath { get; }
        #endregion


        public SteamApi(string pluginName, ExternalPlugin pluginLibrary) : base(pluginName, pluginLibrary, "Steam")
        {
            AppsListPath = Path.Combine(PathStoresData, "Steam_AppsList.json");
            FileUserData = Path.Combine(PathStoresData, "Steam_UserData.json");

            LoginUsersPath = Path.Combine(InstallationPath, "config", "loginusers.vdf");

            CookiesDomains = new List<string>
            {
                "steamcommunity.com", ".steamcommunity.com",
                "steampowered.com",  ".steampowered.com",
                "store.steampowered.com", ".store.steampowered.com",
                "checkout.steampowered.com", ".checkout.steampowered.com",
                "help.steampowered.com", ".help.steampowered.com",
                "login.steampowered.com", ".login.steampowered.com",
            };
        }


        #region Configuration
        protected override bool GetIsUserLoggedIn()
        {
            if (CurrentAccountInfos == null)
            {
                return false;
            }

            if (StoreSettings.UseAuth)
            {
                SteamUserData userData = GetUserData();
                bool isLogged = userData?.RgOwnedApps?.Count > 0;
                if (!isLogged && !string.IsNullOrEmpty(CurrentAccountInfos.Link))
                {
                    string url = string.Format(UrlRefreshToken, CurrentAccountInfos.Link);
                    List<HttpCookie> cookies = GetNewWebCookies(new List<string> { url, "https://steamcommunity.com/my", UrlStore }, false);
                    _ = SetStoredCookies(cookies);
                    userData = GetUserData();
                    isLogged = userData?.RgOwnedApps?.Count > 0;
                }
                return isLogged;
            }

            Task<bool> withId = IsProfilePublic(string.Format(UrlProfileById, CurrentAccountInfos.UserId), GetStoredCookies());
            Task<bool> withPersona = IsProfilePublic(string.Format(UrlProfileByName, CurrentAccountInfos.Pseudo), GetStoredCookies());
            Task.WaitAll(withId, withPersona);

            return withId.Result || withPersona.Result;
        }

        public override void Login()
        {
            ResetIsUserLoggedIn();
            string steamId = string.Empty;
            using (IWebView webView = API.Instance.WebViews.CreateView(675, 440, Colors.Black))
            {
                webView.LoadingChanged += async (s, e) =>
                {
                    string address = webView.GetCurrentAddress();
                    if (address.Contains(@"steamcommunity.com"))
                    {
                        string source = await webView.GetPageSourceAsync();
                        Match idMatch = Regex.Match(source, @"g_steamID = ""(\d+)""");
                        if (idMatch.Success)
                        {
                            steamId = idMatch.Groups[1].Value;
                        }
                        else
                        {
                            idMatch = Regex.Match(source, @"steamid"":""(\d+)""");
                            if (idMatch.Success)
                            {
                                steamId = idMatch.Groups[1].Value;
                            }
                        }

                        if (idMatch.Success)
                        {
                            _ = SetStoredCookies(GetWebCookies(true));
                            string jsonDataString = Tools.GetJsonInString(source, @"(?<=g_rgProfileData[ ]=[ ])");
                            _ = Serialization.TryFromJson(jsonDataString, out RgProfileData rgProfileData);

                            if (rgProfileData == null)
                            {
                                Logger.Warn($"{PluginName} Login: g_rgProfileData konnte nicht geparst werden");
                                return;
                            }

                            AccountInfos accountInfos = new AccountInfos
                            {
                                ApiKey = CurrentAccountInfos?.ApiKey,
                                UserId = rgProfileData.SteamId.ToString(),
                                Avatar = string.Format(UrlAvatarFul, steamId),
                                Pseudo = rgProfileData.PersonaName,
                                Link = rgProfileData.Url,
                                IsPrivate = true,
                                IsCurrent = true
                            };
                            CurrentAccountInfos = accountInfos;
                            SaveCurrentUser();
                            _ = GetCurrentAccountInfos();

                            Logger.Info($"{PluginName} logged");

                            webView.Close();
                        }
                    }
                };

                CookiesDomains.ForEach(x => { webView.DeleteDomainCookies(x); });
                webView.Navigate(UrlProfileLogin);
                _ = webView.OpenDialog();
            }
        }

        public bool IsConfigured()
        {
            if (CurrentAccountInfos == null)
            {
                return false;
            }

            string steamId = CurrentAccountInfos.UserId;
            string steamUser = CurrentAccountInfos.Pseudo;

            return !steamId.IsNullOrEmpty() && !steamUser.IsNullOrEmpty();
        }
        #endregion


        #region Current user
        protected override AccountInfos GetCurrentAccountInfos()
        {
            AccountInfos accountInfos = LoadCurrentUser();
            if (accountInfos != null)
            {
                _ = Task.Run(() =>
                {
                    Thread.Sleep(1000);

                    if (CurrentAccountInfos.ApiKey.IsNullOrEmpty())
                    {
                        string response = Web.DownloadStringData(string.Format(UrlProfileById, accountInfos.UserId), GetStoredCookies()).GetAwaiter().GetResult();
                        string jsonDataString = Tools.GetJsonInString(response, @"(?<=g_rgProfileData[ ]=[ ])");
                        if (jsonDataString.Length < 5)
                        {
                            response = Web.DownloadStringData(string.Format(UrlProfileByName, accountInfos.Pseudo), GetStoredCookies()).GetAwaiter().GetResult();
                            jsonDataString = Tools.GetJsonInString(response, @"g_rgProfileData[ ]?=[ ]?");
                        }
                        _ = Serialization.TryFromJson(jsonDataString, out RgProfileData rgProfileData);

                        Match matches = Regex.Match(response, @"<link\srel=""image_src""\shref=""([^""]+)"">");
                        string avatar = matches.Success ? matches.Groups[1].Value : string.Format(UrlAvatarFul, accountInfos.UserId);

                        CurrentAccountInfos.Avatar = avatar;
                        CurrentAccountInfos.Pseudo = rgProfileData?.PersonaName ?? CurrentAccountInfos.Pseudo;
                        CurrentAccountInfos.Link = rgProfileData?.Url ?? CurrentAccountInfos.Link;
                    }
                    else if (ulong.TryParse(accountInfos.UserId, out ulong steamId))
                    {
                        ObservableCollection<AccountInfos> playerSummaries = GetPlayerSummaries(new List<ulong> { steamId });
                        CurrentAccountInfos.Avatar = playerSummaries?.FirstOrDefault().Avatar ?? CurrentAccountInfos.Avatar;
                        CurrentAccountInfos.Pseudo = playerSummaries?.FirstOrDefault().Pseudo ?? CurrentAccountInfos.Pseudo;
                        CurrentAccountInfos.Link = playerSummaries?.FirstOrDefault().Link ?? CurrentAccountInfos.Link;
                    }

                    CurrentAccountInfos.IsPrivate = !CheckIsPublic(accountInfos).GetAwaiter().GetResult();
                    CurrentAccountInfos.AccountStatus = CurrentAccountInfos.IsPrivate ? AccountStatus.Private : AccountStatus.Public;
                });
                return accountInfos;
            }
            return new AccountInfos { IsCurrent = true };
        }

        protected override ObservableCollection<AccountInfos> GetCurrentFriendsInfos()
        {
            try
            {
                ObservableCollection<AccountInfos> accountInfos = null;
                if (CurrentAccountInfos != null && CurrentAccountInfos.IsCurrent)
                {
                    accountInfos = StoreSettings.UseAuth || CurrentAccountInfos.IsPrivate || !StoreSettings.UseApi || CurrentAccountInfos.ApiKey.IsNullOrEmpty()
                        ? GetCurrentFriendsInfosByWeb()
                        : GetCurrentFriendsInfosByApi();
                }
                return accountInfos;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, true, PluginName);
            }

            return null;
        }
        #endregion

        #region User details
        // TODO
        public override ObservableCollection<AccountGameInfos> GetAccountGamesInfos(AccountInfos accountInfos)
        {
            try
            {
                if (CurrentAccountInfos != null && CurrentAccountInfos.IsCurrent)
                {
                    ObservableCollection<AccountGameInfos> accountGameInfos = StoreSettings.UseAuth || CurrentAccountInfos.IsPrivate || !StoreSettings.UseApi || CurrentAccountInfos.ApiKey.IsNullOrEmpty()
                        ? GetAccountGamesInfosByWeb(accountInfos)
                        : GetAccountGamesInfosByApi(accountInfos);
                    return accountGameInfos;
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, true, PluginName);
            }

            return null;
        }

        public override ObservableCollection<GameAchievement> GetAchievements(string id, AccountInfos accountInfos)
        {
            try
            {
                if (!uint.TryParse(id, out uint appId))
                {
                    return new ObservableCollection<GameAchievement>();
                }

                ObservableCollection<GameAchievement> gameAchievements = new ObservableCollection<GameAchievement>();
                Tuple<string, ObservableCollection<GameAchievement>> data = GetAchievementsSchema(id);

                if (data?.Item2?.Count == 0)
                {
                    return gameAchievements;
                }

                gameAchievements = data.Item2;

                gameAchievements = StoreSettings.UseAuth || accountInfos.IsPrivate || !StoreSettings.UseApi || accountInfos.ApiKey.IsNullOrEmpty()
                    ? GetAchievementsByWeb(appId, accountInfos, gameAchievements)
                    : GetAchievementsByApi(appId, accountInfos, gameAchievements);

                //gameAchievements = SetExtensionsAchievementsFromSteamDb(appId, gameAchievements);

                return gameAchievements;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, true, PluginName);
            }

            return null;
        }


        public override ObservableCollection<AccountWishlist> GetWishlist(AccountInfos accountInfos)
        {
            ObservableCollection<AccountWishlist> accountWishlists = new ObservableCollection<AccountWishlist>();
            if (accountInfos != null)
            {
                accountWishlists = StoreSettings.UseAuth || accountInfos.IsPrivate || !StoreSettings.UseApi || accountInfos.ApiKey.IsNullOrEmpty()
                    ? GetWishlistByWeb(accountInfos)
                    : GetWishlistByApi(accountInfos);
            }

            return accountWishlists;
        }

        public override bool RemoveWishlist(string id)
        {
            if (IsUserLoggedIn)
            {
                try
                {
                    List<HttpCookie> cookies = GetStoredCookies();
                    string sessionid = cookies?.FirstOrDefault(x => x.Name.IsEqual("sessionid"))?.Value;
                    if (sessionid.IsNullOrEmpty())
                    {
                        Logger.Warn($"Steam is not authenticate");
                        API.Instance.Notifications.Add(new NotificationMessage(
                            $"{PluginName}-steam-notlogged",
                            $"{PluginName}" + Environment.NewLine + ResourceProvider.GetString("LOCSteamNotLoggedIn"),
                            NotificationType.Error
                        ));
                        return false;
                    }

                    string url = UrlWishlistRemove;

                    Dictionary<string, string> data = new Dictionary<string, string>
                    {
                        { "sessionid", sessionid },
                        { "appid", id }
                    };
                    FormUrlEncodedContent formContent = new FormUrlEncodedContent(data);

                    string response = Web.PostStringDataCookies(url, formContent, cookies).GetAwaiter().GetResult();
                    return response.IndexOf("{\"success\":true") > -1;
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error remove {id} in {ClientName} wishlist", true, PluginName);
                }
            }

            return false;
        }
        #endregion


        #region Game
        /// <summary>
        /// Get game informations.
        /// </summary>
        /// <param name="id">appId</param>
        /// <param name="accountInfos"></param>
        /// <returns></returns>
        public override GameInfos GetGameInfos(string id, AccountInfos accountInfos)
        {
            return GetGameInfos(id, accountInfos, false);
        }

        private GameInfos GetGameInfos(string id, AccountInfos accountInfos, bool minimalInfos = false)
        {
            try
            {
                if (!uint.TryParse(id, out uint appId))
                {
                    Logger.Warn($"GetGameInfos: ungültige AppId '{id}'");
                    return null;
                }

                StoreAppDetailsResult storeAppDetailsResult = GetAppDetails(appId, 1);
                if (storeAppDetailsResult?.data == null)
                {
                    return null;
                }

                string format = "d MMM, yyyy";
                CultureInfo culture = CultureInfo.InvariantCulture;
                string dateString = storeAppDetailsResult.data?.release_date?.date;
                DateTime? released = null;
                if (DateTime.TryParseExact(dateString, format, culture, DateTimeStyles.None, out DateTime releasedDate))
                {
                    released = releasedDate;
                }

                GameInfos gameInfos = new GameInfos
                {
                    Id = storeAppDetailsResult.data.steam_appid.ToString(),
                    Name = storeAppDetailsResult.data.name,
                    Link = string.Format(UrlSteamGameLocalised, id, CodeLang.GetSteamLang(Local)),
                    Image = storeAppDetailsResult.data.header_image,
                    Description = ParseDescription(storeAppDetailsResult.data.about_the_game),
                    Languages = storeAppDetailsResult.data.supported_languages,
                    Released = released
                };

                // DLC
                List<uint> dlcsId = (storeAppDetailsResult.data.dlc ?? new List<uint>()).Distinct().OrderBy(x => x).ToList();

                if (dlcsId.Count > 0 && !minimalInfos)
                {
                    ObservableCollection<DlcInfos> Dlcs = GetDlcInfos(dlcsId, accountInfos);
                    gameInfos.Dlcs = Dlcs;
                }
                else if (dlcsId.Count > 0)
                {
                    gameInfos.Dlcs = dlcsId.Select(x => new DlcInfos { Id = x.ToString() }).ToObservable();
                }

                return gameInfos;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, true, PluginName);
            }

            return null;
        }

        public override Tuple<string, ObservableCollection<GameAchievement>> GetAchievementsSchema(string id)
        {
            string cachePath = Path.Combine(PathAchievementsData, id + ".json");
            Tuple<string, ObservableCollection<GameAchievement>> data = LoadData<Tuple<string, ObservableCollection<GameAchievement>>>(cachePath, 1440);

            if (data?.Item2 == null)
            {
                if (!uint.TryParse(id, out uint appIdParsed))
                {
                    Logger.Warn($"GetAchievementsSchema: ungültige AppId '{id}'");
                    return new Tuple<string, ObservableCollection<GameAchievement>>(id, new ObservableCollection<GameAchievement>());
                }

                ObservableCollection<GameAchievement> gameAchievements = GetAchievementsSchema(appIdParsed);

                data = new Tuple<string, ObservableCollection<GameAchievement>>(id, gameAchievements);
                data?.Item2?.ForEach(x =>
                {
                    x.GamerScore = CalcGamerScore(x.Percent);
                });

                FileSystem.WriteStringToFile(cachePath, Serialization.ToJson(data));
            }

            return data;
        }

        public override ObservableCollection<DlcInfos> GetDlcInfos(string id, AccountInfos accountInfos)
        {
            if (uint.TryParse(id, out uint appId))
            {
                List<uint> dlcIds = GetGameDlcIdsFast(appId);
                if (dlcIds != null)
                {
                    return dlcIds.Count > 0
                        ? GetDlcInfos(dlcIds, accountInfos)
                        : new ObservableCollection<DlcInfos>();
                }
            }

            GameInfos gameInfos = GetGameInfos(id, accountInfos);
            return gameInfos?.Dlcs ?? new ObservableCollection<DlcInfos>();
        }

        private List<uint> GetGameDlcIdsFast(uint appId)
        {
            try
            {
                string cachePath = Path.Combine(PathAppsData, appId + ".json");
                StoreAppDetailsResult cached = LoadData<StoreAppDetailsResult>(cachePath, 10080);
                if (cached?.data != null)
                {
                    return (cached.data.dlc ?? new List<uint>()).Distinct().OrderBy(x => x).ToList();
                }

                // Fast lightweight endpoint (~150ms pacing) returns all DLC IDs for a game without hitting appdetails rate limits
                Thread.Sleep(150);
                string url = string.Format(UrlApiDlcForApp, appId, CodeLang.GetSteamLang(Local));
                string response = Web.DownloadStringData(url).GetAwaiter().GetResult();

                if (!string.IsNullOrEmpty(response) && Serialization.TryFromJson(response, out SteamDlcForAppResponse dlcResp) && dlcResp != null && dlcResp.status == 1)
                {
                    List<uint> dlcIds = (dlcResp.dlc ?? new List<SteamDlcForAppItem>())
                        .Where(x => x != null && x.id > 0)
                        .Select(x => x.id)
                        .Distinct()
                        .OrderBy(x => x)
                        .ToList();

                    // Cache empty DLC list for 7 days so games with 0 DLCs never re-hit Steam on repeat scans
                    if (dlcIds.Count == 0)
                    {
                        StoreAppDetailsResult stub = new StoreAppDetailsResult
                        {
                            success = true,
                            data = new StoreAppDetailsResult.AppDetails
                            {
                                steam_appid = appId,
                                name = dlcResp.name,
                                dlc = new List<uint>()
                            }
                        };
                        FileSystem.WriteStringToFile(cachePath, Serialization.ToJson(stub));
                    }

                    return dlcIds;
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, false, PluginName);
            }

            return null;
        }

        public ObservableCollection<DlcInfos> GetDlcInfos(List<uint> ids, AccountInfos accountInfos)
        {
            try
            {
                ObservableCollection<DlcInfos> dlcs = new ObservableCollection<DlcInfos>();
                if (ids == null || ids.Count == 0)
                {
                    return dlcs;
                }

                Dictionary<uint, StoreAppDetailsResult> resolved = new Dictionary<uint, StoreAppDetailsResult>();
                List<uint> uncachedIds = new List<uint>();

                // 1. Load already-cached DLCs from 7-day disk cache (0ms)
                foreach (uint dlcId in ids)
                {
                    string cachePath = Path.Combine(PathAppsData, dlcId + ".json");
                    StoreAppDetailsResult cached = LoadData<StoreAppDetailsResult>(cachePath, 10080);
                    if (cached?.data != null)
                    {
                        resolved[dlcId] = cached;
                    }
                    else
                    {
                        uncachedIds.Add(dlcId);
                    }
                }

                // 2. Batch-fetch up to 50 uncached DLCs per single HTTP request via Steam IStoreBrowseService/GetItems/v1
                if (uncachedIds.Count > 0)
                {
                    Dictionary<uint, StoreAppDetailsResult> batchFetched = FetchStoreBrowseBatch(uncachedIds);
                    foreach (KeyValuePair<uint, StoreAppDetailsResult> kv in batchFetched)
                    {
                        resolved[kv.Key] = kv.Value;
                    }
                }

                // 3. Build DlcInfos in order; fall back to legacy GetAppDetails only for any IDs missing from batch
                // Check ownership whenever user is logged in OR cached owned apps/DLCs exist on disk (prevents expired cookies from wiping ownership)
                bool checkOwned = (accountInfos != null && accountInfos.IsCurrent) || (CurrentGamesDlcsOwned != null && CurrentGamesDlcsOwned.Count > 0);
                string steamLang = CodeLang.GetSteamLang(Local);

                foreach (uint x in ids)
                {
                    if (!resolved.TryGetValue(x, out StoreAppDetailsResult storeAppDetailsResult) || storeAppDetailsResult?.data == null)
                    {
                        storeAppDetailsResult = GetAppDetails(x, 1);
                    }

                    if (storeAppDetailsResult?.data != null)
                    {
                        string appIdStr = storeAppDetailsResult.data.steam_appid.ToString();
                        bool isOwned = checkOwned && IsDlcOwned(appIdStr);

                        DlcInfos dlc = new DlcInfos
                        {
                            Id = appIdStr,
                            Name = storeAppDetailsResult.data.name,
                            Description = ParseDescription(storeAppDetailsResult.data.about_the_game),
                            Image = storeAppDetailsResult.data.header_image,
                            Link = string.Format(UrlSteamGameLocalised, appIdStr, steamLang),
                            IsOwned = isOwned,
                            Price = storeAppDetailsResult.data.is_free ? "0" : storeAppDetailsResult.data.price_overview?.final_formatted,
                            PriceBase = storeAppDetailsResult.data.is_free ? "0" : storeAppDetailsResult.data.price_overview?.initial_formatted
                        };

                        dlcs.Add(dlc);
                    }
                }

                return dlcs;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, true, PluginName);
            }

            return null;
        }

        private Dictionary<uint, StoreAppDetailsResult> FetchStoreBrowseBatch(List<uint> appIds)
        {
            Dictionary<uint, StoreAppDetailsResult> results = new Dictionary<uint, StoreAppDetailsResult>();
            if (appIds == null || appIds.Count == 0)
            {
                return results;
            }

            string steamLang = CodeLang.GetSteamLang(Local);
            string countryCode = "US";
            try
            {
                countryCode = RegionInfo.CurrentRegion.TwoLetterISORegionName;
            }
            catch
            {
                // Keep default US
            }

            const int batchSize = 50;
            for (int offset = 0; offset < appIds.Count; offset += batchSize)
            {
                List<uint> chunk = appIds.Skip(offset).Take(batchSize).ToList();
                try
                {
                    if (offset > 0)
                    {
                        Thread.Sleep(200);
                    }

                    string idsJson = string.Join(",", chunk.Select(id => $"{{\"appid\":{id}}}"));
                    string inputJson = $"{{\"ids\":[{idsJson}],\"context\":{{\"language\":\"{steamLang}\",\"country_code\":\"{countryCode}\"}},\"data_request\":{{\"include_assets\":true,\"include_basic_info\":true}}}}";
                    string url = string.Format(UrlStoreBrowseGetItems, Uri.EscapeDataString(inputJson));
                    string response = Web.DownloadStringData(url).GetAwaiter().GetResult();

                    if (string.IsNullOrEmpty(response) || !Serialization.TryFromJson(response, out StoreBrowseGetItemsResponse parsed) || parsed?.response?.store_items == null)
                    {
                        continue;
                    }

                    foreach (StoreBrowseItem item in parsed.response.store_items)
                    {
                        if (item == null || item.appid == 0 || string.IsNullOrEmpty(item.name))
                        {
                            continue;
                        }

                        string headerUrl = string.Empty;
                        if (item.assets != null && !string.IsNullOrEmpty(item.assets.asset_url_format) && !string.IsNullOrEmpty(item.assets.header))
                        {
                            headerUrl = "https://shared.akamai.steamstatic.com/store_item_assets/" +
                                item.assets.asset_url_format.Replace("${FILENAME}", item.assets.header);
                        }

                        bool isFree = item.is_free || (item.best_purchase_option != null && item.best_purchase_option.final_price_in_cents == "0");
                        StoreAppDetailsResult.AppDetails.PriceOverview priceOverview = null;
                        if (!isFree && item.best_purchase_option != null && !string.IsNullOrEmpty(item.best_purchase_option.formatted_final_price))
                        {
                            priceOverview = new StoreAppDetailsResult.AppDetails.PriceOverview
                            {
                                final_formatted = item.best_purchase_option.formatted_final_price,
                                initial_formatted = !string.IsNullOrEmpty(item.best_purchase_option.formatted_original_price)
                                    ? item.best_purchase_option.formatted_original_price
                                    : item.best_purchase_option.formatted_final_price
                            };
                        }

                        StoreAppDetailsResult details = new StoreAppDetailsResult
                        {
                            success = true,
                            data = new StoreAppDetailsResult.AppDetails
                            {
                                steam_appid = item.appid,
                                name = item.name,
                                about_the_game = item.basic_info?.short_description ?? string.Empty,
                                header_image = headerUrl,
                                is_free = isFree,
                                price_overview = priceOverview
                            }
                        };

                        results[item.appid] = details;
                        string cachePath = Path.Combine(PathAppsData, item.appid + ".json");
                        FileSystem.WriteStringToFile(cachePath, Serialization.ToJson(details));
                    }
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, false, PluginName);
                }
            }

            return results;
        }

        private class SteamDlcForAppResponse
        {
            public int status { get; set; }
            public string name { get; set; }
            public List<SteamDlcForAppItem> dlc { get; set; }
        }

        private class SteamDlcForAppItem
        {
            public uint id { get; set; }
        }

        private class StoreBrowseGetItemsResponse
        {
            public StoreBrowseResponseBody response { get; set; }
        }

        private class StoreBrowseResponseBody
        {
            public List<StoreBrowseItem> store_items { get; set; }
        }

        private class StoreBrowseItem
        {
            public uint appid { get; set; }
            public string name { get; set; }
            public bool is_free { get; set; }
            public StoreBrowseBasicInfo basic_info { get; set; }
            public StoreBrowseAssets assets { get; set; }
            public StoreBrowsePurchaseOption best_purchase_option { get; set; }
        }

        private class StoreBrowseBasicInfo
        {
            public string short_description { get; set; }
        }

        private class StoreBrowseAssets
        {
            public string asset_url_format { get; set; }
            public string header { get; set; }
        }

        private class StoreBrowsePurchaseOption
        {
            public string final_price_in_cents { get; set; }
            public string formatted_final_price { get; set; }
            public string formatted_original_price { get; set; }
        }
        #endregion

        #region Games owned
        internal override ObservableCollection<GameDlcOwned> GetGamesDlcsOwned()
        {
            if (!IsUserLoggedIn)
            {
                return null;
            }

            try
            {
                // Merge BOTH cookie-based UserData.RgOwnedApps (includes ALL owned DLCs!) and Steam Web API GetOwnedGames (base games only)
                HashSet<string> ownedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (UserData?.RgOwnedApps != null)
                {
                    foreach (uint appId in UserData.RgOwnedApps)
                    {
                        ownedIds.Add(appId.ToString());
                    }
                }

                if (!CurrentAccountInfos.ApiKey.IsNullOrEmpty() && ulong.TryParse(CurrentAccountInfos.UserId, out ulong steamId))
                {
                    List<SteamOwnedGame> ownedGames = SteamKit.GetOwnedGames(CurrentAccountInfos.ApiKey, steamId);
                    if (ownedGames != null)
                    {
                        foreach (SteamOwnedGame game in ownedGames)
                        {
                            ownedIds.Add(game.Appid.ToString());
                        }
                    }
                }

                if (ownedIds.Count == 0)
                {
                    return null;
                }

                ObservableCollection<GameDlcOwned> result = new ObservableCollection<GameDlcOwned>();
                foreach (string id in ownedIds)
                {
                    result.Add(new GameDlcOwned { Id = id });
                }
                return result;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, true, PluginName);
                return null;
            }
        }
        #endregion


        #region Steam
        /// <summary>
        /// Get AppId from Steam store with a game.
        /// </summary>
        /// <param name="game"></param>
        /// <returns></returns>
        public uint GetAppId(Game game)
        {
            uint appIdFromLinks = GetAppIdFromLinks(game);
            if (appIdFromLinks != 0)
            {
                return appIdFromLinks;
            }

            if (SteamApps == null)
            {
                Logger.Warn("SteamApps is empty");
                return 0;
            }

            SteamApps.Sort((x, y) => x.AppId.CompareTo(y.AppId));
            List<uint> found = SteamApps.FindAll(x => x.Name.IsEqual(game.Name, true)).Select(x => x.AppId).Distinct().ToList();

            if (found != null && found.Count > 0)
            {
                if (found.Count > 1)
                {
                    Logger.Warn($"Found {found.Count} SteamAppId data for {game.Name}: " + string.Join(", ", found));
                    return 0;
                }

                Common.LogDebug(true, $"Found SteamAppId data for {game.Name} - {Serialization.ToJson(found)}");
                return found.First();
            }

            // FuzzySharp fallback: best match with Ratio >= 90
            string normalizedGameName = game.Name.NormalizeGameName().ToLower();
            var fuzzyMatch = SteamApps
                .Select(x => new { App = x, Score = Fuzz.Ratio(normalizedGameName, x.Name.NormalizeGameName().ToLower()) })
                .OrderByDescending(x => x.Score)
                .FirstOrDefault();

            if (fuzzyMatch?.Score >= 90)
            {
                Common.LogDebug(true, $"FuzzySharp match for '{game.Name}' → '{fuzzyMatch.App.Name}' (Score: {fuzzyMatch.Score}) - AppId: {fuzzyMatch.App.AppId}");
                return fuzzyMatch.App.AppId;
            }

            return 0;
        }

        private uint GetAppIdFromLinks(Game game)
        {
            Link steamLink = game.Links?.FirstOrDefault(link => link.Name.ToLower() == "steam");
            if (steamLink == null)
            {
                return 0;
            }

            string[] linkSplit = steamLink.Url.Split(new[] { "/app/" }, StringSplitOptions.None);
            string steamIdString = linkSplit?.ElementAtOrDefault(1)?.Split('/').FirstOrDefault();
            if (steamIdString == null)
            {
                return 0;
            }

            bool success = uint.TryParse(steamIdString, out uint steamId);
            return !success ? 0 : steamId;
        }

        /// <summary>
        /// Get name from Steam store with an appId.
        /// </summary>
        /// <param name="appId"></param>
        /// <returns></returns>
        public string GetGameName(uint appId)
        {
            SteamApp found = SteamApps?.Find(x => x.AppId == appId);
            if (found != null)
            {
                Common.LogDebug(true, $"Found {ClientName} data for {appId} - {Serialization.ToJson(found)}");
                return found.Name;
            }
            else
            {
                Logger.Warn($"Not found {ClientName} data for {appId}");
            }
            return string.Empty;
        }

        // Only have achievements
        public string GetGameNameByWeb(uint appId)
        {
            string url = UrlSteamCommunity + $"/stats/{appId}/achievements";
            string response = Web.DownloadStringData(url).GetAwaiter().GetResult();

            IHtmlDocument htmlDoc = new HtmlParser().Parse(response);
            string title = htmlDoc.QuerySelector("div.profile_small_header_texture h1")?.InnerHtml;
            return title;
        }


        /// <summary>
        /// Get AccountID for a SteamId
        /// </summary>
        /// <returns></returns>
        public static uint GetAccountId(ulong SteamId)
        {
            try
            {
                SteamID steamID = new SteamID();
                steamID.SetFromUInt64(SteamId);
                return steamID.AccountID;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false);
            }
            return 0;
        }


        /// <summary>
        /// Get the Steam installation path.
        /// </summary>
        /// <returns></returns>
        public string GetInstallationPath()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key?.GetValueNames().Contains("SteamPath") == true)
                    {
                        return key.GetValue("SteamPath")?.ToString().Replace('/', '\\') ?? string.Empty;
                    }
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, true, PluginName);
            }

            Logger.Warn($"No {ClientName} installation found");
            return string.Empty;
        }

        /// <summary>
        /// Get the Steam screanshots folder.
        /// </summary>
        /// <returns></returns>
        public string GetScreeshotsPath()
        {
            if (CurrentAccountInfos != null)
            {
                if (!ulong.TryParse(CurrentAccountInfos.UserId, out ulong steamUserId))
                {
                    Logger.Warn($"GetScreeshotsPath: ungültige UserId '{CurrentAccountInfos.UserId}'");
                    return string.Empty;
                }

                string PathScreeshotsFolder = Path.Combine(InstallationPath, "userdata", GetAccountId(steamUserId).ToString(), "760", "remote");
                if (Directory.Exists(PathScreeshotsFolder))
                {
                    return PathScreeshotsFolder;
                }
            }

            Logger.Warn($"No {ClientName} screenshots folder found");
            return string.Empty;
        }


        /// <summary>
        /// Get the list of all users defined in local.
        /// </summary>
        /// <returns></returns>
        public List<Models.SteamUser> GetSteamUsers()
        {
            List<Models.SteamUser> users = new List<Models.SteamUser>();
            if (File.Exists(LoginUsersPath))
            {
                KeyValue config = new KeyValue();
                try
                {
                    Stream sFile = FileSystem.OpenReadFileStreamSafe(LoginUsersPath);
                    _ = config.ReadAsText(sFile);
                    foreach (KeyValue user in config.Children)
                    {
                        if (!ulong.TryParse(user.Name, out ulong steamId))
                        {
                            Logger.Warn($"GetSteamUsers: ungültige SteamId '{user.Name}' übersprungen");
                            continue;
                        }
                        users.Add(new Models.SteamUser()
                        {
                            SteamId = steamId,
                            AccountName = user["AccountName"].Value,
                            PersonaName = user["PersonaName"].Value,
                        });
                    }
                    return users;
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, true, PluginName);
                }
            }

            return null;
        }

        public List<SteamStats> GetUsersStats(uint appId, AccountInfos accountInfos)
        {
            if (StoreSettings.UseAuth || accountInfos.IsPrivate || !StoreSettings.UseApi || accountInfos.ApiKey.IsNullOrEmpty())
            {
                return new List<SteamStats>();
            }

            return ulong.TryParse(accountInfos.UserId, out ulong steamId)
                ? SteamKit.GetUserStatsForGame(accountInfos.ApiKey, appId, steamId)
                : new List<SteamStats>();
        }

        public async Task<bool> CheckIsPublic(Models.SteamUser steamUser)
        {
            bool withId = await IsProfilePublic(string.Format(UrlProfileById, steamUser.SteamId));
            bool withPersona = await IsProfilePublic(string.Format(UrlProfileByName, steamUser.PersonaName));

            return withId || withPersona;
        }

        public async Task<bool> CheckIsPublic(AccountInfos accountInfos)
        {
            if (accountInfos == null || accountInfos.UserId.IsNullOrEmpty() || accountInfos.UserId == "0" || accountInfos.Pseudo.IsNullOrEmpty())
            {
                return false;
            }

            if (!ulong.TryParse(accountInfos.UserId, out ulong steamId))
            {
                Logger.Warn($"CheckIsPublic: ungültige UserId '{accountInfos.UserId}'");
                return false;
            }

            return await CheckIsPublic(new Models.SteamUser { SteamId = steamId, PersonaName = accountInfos.Pseudo });
        }

        private async Task<bool> IsProfilePublic(string profilePageUrl)
        {
            return await IsProfilePublic(profilePageUrl, null);
        }

        private async Task<bool> IsProfilePublic(string profilePageUrl, List<HttpCookie> httpCookies)
        {
            try
            {
                string response = await Web.DownloadStringData(profilePageUrl, httpCookies);
                IHtmlDocument HtmlDoc = new HtmlParser().Parse(response);
                IElement profile_private_info = HtmlDoc.QuerySelector("div.profile_private_info");
                IElement error_ctn = HtmlDoc.QuerySelector("div.error_ctn");

                return profile_private_info == null && error_ctn == null;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false);
            }

            return false;
        }


        private SteamUserData LoadUserData(bool onlyNow = true)
        {
            if (File.Exists(FileUserData))
            {
                try
                {
                    DateTime dateLastWrite = File.GetLastWriteTime(FileUserData);
                    if (onlyNow && dateLastWrite.AddMinutes(10) <= DateTime.Now)
                    {
                        return null;
                    }

                    if (!onlyNow)
                    {
                        ShowNotificationOldData(dateLastWrite);
                    }

                    return Serialization.FromJsonFile<SteamUserData>(FileUserData);
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, true, PluginName);
                }
            }

            return null;
        }

        private SteamUserData GetUserData()
        {
            try
            {
                List<HttpCookie> cookies = GetStoredCookies();
                string result = Web.DownloadStringData(UrlUserData, cookies, Web.UserAgent, true).GetAwaiter().GetResult();
                if (Serialization.TryFromJson(result, out SteamUserData userData, out Exception ex) && userData?.RgOwnedApps?.Count > 0)
                {
                    SaveUserData(userData);
                }
                else
                {
                    if (ex != null)
                    {
                        Common.LogError(ex, false, false, PluginName);
                    }
                }
                return userData;
            }
            catch (WebException ex)
            {
                Common.LogError(ex, false, true, PluginName);
                return null;
            }
        }

        private void SaveUserData(SteamUserData userData)
        {
            if (userData?.RgOwnedApps?.Count == 0)
            {
                return;
            }

            FileSystem.PrepareSaveFile(FileUserData);
            File.WriteAllText(FileUserData, Serialization.ToJson(userData));
        }


        internal string ParseDescription(string description)
        {
            return description?.Replace("%CDN_HOST_MEDIA_SSL%", "steamcdn-a.akamaihd.net") ?? string.Empty;
        }



        public bool CheckGameIsPrivate(uint appId, AccountInfos accountInfos)
        {
            if (StoreSettings.UseAuth || accountInfos.IsPrivate || !StoreSettings.UseApi || accountInfos.ApiKey.IsNullOrEmpty())
            {
                return CheckGameIsPrivateByWeb(appId, accountInfos);
            }

            return ulong.TryParse(accountInfos.UserId, out ulong steamId)
                ? SteamKit.CheckGameIsPrivate(accountInfos.ApiKey, appId, steamId)
                : CheckGameIsPrivateByWeb(appId, accountInfos);
        }
        #endregion

        #region Steam Api
        public StoreAppDetailsResult GetAppDetails(uint appId, int retryCount)
        {
            string cachePath = Path.Combine(PathAppsData, appId + ".json");
            // Cache app/DLC details for 7 days (10080 min) to dramatically speed up repeat scans
            StoreAppDetailsResult storeAppDetailsResult = LoadData<StoreAppDetailsResult>(cachePath, 10080);

            if (storeAppDetailsResult == null)
            {
                string url = string.Format(UrlApiGameDetails, appId, CodeLang.GetSteamLang(Local));
                int attempt = 0;
                const int maxAttempts = 3;

                while (attempt < maxAttempts)
                {
                    // Polite pacing (1200ms) on network calls; adaptive 15s -> 30s backoff when Steam returns 429
                    Thread.Sleep(attempt == 0 ? 1200 : 15000 * attempt);
                    string response = Web.DownloadStringData(url).GetAwaiter().GetResult();

                    if (!string.IsNullOrEmpty(response) && Serialization.TryFromJson(response, out Dictionary<string, StoreAppDetailsResult> parsedData))
                    {
                        if (parsedData != null && parsedData.TryGetValue(appId.ToString(), out storeAppDetailsResult))
                        {
                            FileSystem.WriteStringToFile(cachePath, Serialization.ToJson(storeAppDetailsResult));
                            break;
                        }
                    }

                    if (response == null || response.Length < 25)
                    {
                        attempt++;
                        Logger.Warn($"Api limit for Steam with {appId} - attempt {attempt}/{maxAttempts}");
                    }
                    else
                    {
                        Logger.Warn($"Api limit exceeded for Steam with {appId}");
                        return null;
                    }
                }

                if (storeAppDetailsResult == null)
                {
                    Logger.Warn($"Api limit exceeded for Steam with {appId} after {maxAttempts} attempts");
                    return null;
                }
            }

            return storeAppDetailsResult;
        }


        /// <summary>
        /// Get game achievements schema with hidden description & percent & without stats
        /// </summary>
        /// <param name="appId"></param>
        /// <returns></returns>
        private ObservableCollection<GameAchievement> GetAchievementsSchema(uint appId)
        {
            ObservableCollection<GameAchievement> gameAchievements = null;
            if (appId > 0)
            {
                List<Models.SteamKit.SteamAchievements> steamAchievements = SteamKit.GetGameAchievements(appId, CodeLang.GetSteamLang(Local));
                gameAchievements = steamAchievements?.Select(x => new GameAchievement
                {
                    Id = x.InternalName,
                    Name = x.LocalizedName,
                    Description = x.LocalizedDesc,
                    UrlUnlocked = x.Icon,
                    UrlLocked = x.IconGray,
                    DateUnlocked = default,
                    Percent = x.PlayerPercentUnlocked,
                    IsHidden = x.Hidden
                }).ToObservable();
            }

            return gameAchievements ?? new ObservableCollection<GameAchievement>();
        }

        public List<GenericItemOption> GetSearchGame(string searchTerm)
        {
            List<GenericItemOption> results = new List<GenericItemOption>();

            try
            {
                string url = string.Format(UrlSteamGameSearch, searchTerm.NormalizeGameName(), "en");
                string response = Web.DownloadStringData(url).GetAwaiter().GetResult();
                _ = Serialization.TryFromJson(response, out SteamSearch steamSearch, out Exception ex);
                if (ex != null)
                {
                    throw ex;
                }

                results = steamSearch?.Items
                    ?.Select(x => new GenericItemOption { Name = x.Name, Description = x.Id.ToString() + $" - {GetGameInfos(x.Id.ToString(), null, true)?.Dlcs?.Count() ?? 0} DLC" })
                    ?.ToList() ?? new List<GenericItemOption>();
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, false, PluginName);
            }

            return results;
        }
        #endregion

        #region Steam Api with api key
        private ObservableCollection<AccountInfos> GetPlayerSummaries(List<ulong> steamIds)
        {
            ObservableCollection<AccountInfos> playerSummaries = null;
            if (steamIds?.Count > 0 && !CurrentAccountInfos.ApiKey.IsNullOrEmpty())
            {
                List<Models.SteamKit.SteamPlayerSummaries> steamPlayerSummaries = SteamKit.GetPlayerSummaries(CurrentAccountInfos.ApiKey, steamIds);
                playerSummaries = steamPlayerSummaries?.Select(x => new AccountInfos
                {
                    UserId = x.SteamId,
                    Avatar = x.AvatarFull,
                    Pseudo = x.PersonaName,
                    Link = x.ProfileUrl
                }).ToObservable();
            }
            return playerSummaries;
        }

        private ObservableCollection<AccountGameInfos> GetAccountGamesInfosByApi(AccountInfos accountInfos)
        {
            ObservableCollection<AccountGameInfos> accountGameInfos = null;
            if (!CurrentAccountInfos.ApiKey.IsNullOrEmpty() && ulong.TryParse(accountInfos.UserId, out ulong steamId))
            {
                accountGameInfos = new ObservableCollection<AccountGameInfos>();
                List<SteamOwnedGame> steamOwnedGame = SteamKit.GetOwnedGames(CurrentAccountInfos.ApiKey, steamId);
                steamOwnedGame?.ForEach(x =>
                {
                    ObservableCollection<GameAchievement> gameAchievements = new ObservableCollection<GameAchievement>();
                    if (x.PlaytimeForever > 0)
                    {
                        // TODO "error": "Profile is not public"
                        gameAchievements = GetAchievements(x.Appid.ToString(), accountInfos);
                    }

                    AccountGameInfos gameInfos = new AccountGameInfos
                    {
                        Id = x.Appid.ToString(),
                        Name = x.Name,
                        Link = string.Format(UrlSteamGame, x.Appid),
                        IsCommun = !accountInfos.IsCurrent && CurrentGamesInfos.FirstOrDefault(y => y.Id == x.Appid.ToString()) != null,
                        Achievements = gameAchievements,
                        Playtime = x.PlaytimeForever
                    };

                    accountGameInfos.Add(gameInfos);
                });
            }
            return accountGameInfos;
        }

        private ObservableCollection<AccountInfos> GetCurrentFriendsInfosByApi()
        {
            ObservableCollection<AccountInfos> currentFriendsInfos = null;
            if (!CurrentAccountInfos.ApiKey.IsNullOrEmpty() && ulong.TryParse(CurrentAccountInfos.UserId, out ulong steamId))
            {
                List<SteamFriend> friendList = SteamKit.GetFriendList(CurrentAccountInfos.ApiKey, steamId);
                List<ulong> steamIds = friendList?.Select(x => x.SteamId)?.ToList() ?? new List<ulong>();
                currentFriendsInfos = GetPlayerSummaries(steamIds);

                friendList?.ForEach(x =>
                {
                    AccountInfos userInfos = currentFriendsInfos?.FirstOrDefault(y => y.UserId.IsEqual(x.SteamId.ToString()));
                    if (userInfos != null)
                    {
                        userInfos.DateAdded = x.FriendSince;
                    }
                });
            }
            return currentFriendsInfos;
        }

        private ObservableCollection<GameAchievement> GetAchievementsByApi(uint appId, AccountInfos accountInfos, ObservableCollection<GameAchievement> gameAchievements)
        {
            Logger.Info($"GetAchievementsByApi()");
            if (appId > 0 && ulong.TryParse(accountInfos.UserId, out ulong steamId) && !CurrentAccountInfos.ApiKey.IsNullOrEmpty())
            {
                List<SteamPlayerAchievement> steamPlayerAchievements = SteamKit.GetPlayerAchievements(CurrentAccountInfos.ApiKey, appId, steamId, CodeLang.GetSteamLang(Local));
                steamPlayerAchievements?.ForEach(x =>
                {
                    // Some achievements don't have a valid unlock time, use fallback date instead
                    DateTime unlockTime = x.UnlockTime.Year == 1 && x.Achieved == 1 ? new DateTime(year: 2007, month: 10, day: 10) : x.UnlockTime;
                    gameAchievements.FirstOrDefault(y => y.Id.IsEqual(x.ApiName)).DateUnlocked = unlockTime;
                });
            }
            return gameAchievements;
        }

        private ObservableCollection<AccountWishlist> GetWishlistByApi(AccountInfos accountInfos)
        {
            try
            {
                Logger.Info($"GetWishlistByApi()");
                ObservableCollection<AccountWishlist> accountWishlists = new ObservableCollection<AccountWishlist>();
                if (ulong.TryParse(accountInfos.UserId, out ulong steamId) && !CurrentAccountInfos.ApiKey.IsNullOrEmpty())
                {
                    string json = Web.DownloadStringData(string.Format(UrlWishlistApi, steamId, CurrentAccountInfos.ApiKey)).GetAwaiter().GetResult();
                    _ = Serialization.TryFromJson(json, out SteamWishlistApi steamWishlistApi, out Exception ex);
                    if (ex != null)
                    {
                        Logger.Error(ex, $"Failed to deserialize Steam wishlist for {steamId}");
                        return null;
                    }

                    steamWishlistApi?.Response?.Items?.ForEach(x =>
                    {
                        SteamApp steamApp = SteamApps.FirstOrDefault(y => y.AppId == x.Appid);
                        //GameInfos gameInfos = steamApp != null ? null : GetGameInfos(x.Appid.ToString(), null);

                        accountWishlists.Add(new AccountWishlist
                        {
                            Id = x.Appid.ToString(),
                            Name = steamApp?.Name ?? $"SteamApp? - {x.Appid}",
                            Link = string.Format(UrlSteamGame, x.Appid),
                            Released = null,
                            Added = new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc).AddSeconds(x.DateAdded),
                            Image = string.Format("https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/{0}/header_292x136.jpg", x.Appid)
                        });
                    });
                }
                return accountWishlists;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, true, PluginName);
                return null;
            }
        }
        #endregion

        #region Steam Web        
        private bool CheckGameIsPrivateByWeb(uint appId, AccountInfos accountInfos)
        {
            Logger.Info($"CheckGameIsPrivateByWeb({appId})");
            string urlById = string.Format(UrlProfileById, accountInfos.UserId) + $"/stats/{appId}/achievements";
            string urlByPersona = string.Format(UrlProfileByName, accountInfos.Pseudo) + $"/stats/{appId}";
            List<HttpCookie> cookies = GetStoredCookies();

            string resultWeb = Web.DownloadStringData(urlById, cookies, string.Empty, true).GetAwaiter().GetResult();
            if (resultWeb.IndexOf("profile_fatalerror") > -1)
            {
                return true;
            }
            else
            {
                resultWeb = Web.DownloadStringData(urlByPersona, cookies, string.Empty, true).GetAwaiter().GetResult();
                if (resultWeb.IndexOf("profile_fatalerror") > -1)
                {
                    return true;
                }
            }
            return false;
        }

        private ObservableCollection<AccountGameInfos> GetAccountGamesInfosByWeb(AccountInfos accountInfos)
        {
            try
            {
                ObservableCollection<AccountGameInfos> accountGameInfos = new ObservableCollection<AccountGameInfos>();
                List<HttpCookie> cookies = GetStoredCookies();
                string url = string.Format(UrlProfileGamesById, accountInfos.UserId);
                string response = Web.DownloadStringData(url, cookies).GetAwaiter().GetResult();

                IHtmlDocument htmlDocument = new HtmlParser().Parse(response);
                IElement gamesListTemplate = htmlDocument.QuerySelector($"template#gameslist_config[data-profile-gameslist]");
                if (gamesListTemplate == null)
                {
                    Logger.Warn($"GetAccountGamesInfosByWeb: gameslist_config nicht gefunden für {accountInfos.UserId}");
                    return accountGameInfos;
                }

                string json = gamesListTemplate.GetAttribute("data-profile-gameslist")?.HtmlDecode();
                SteamProfileGames steamProfileGames = Serialization.FromJson<SteamProfileGames>(json);
                steamProfileGames?.RgGames?.ForEach(x =>
                {
                    ObservableCollection<GameAchievement> gameAchievements = new ObservableCollection<GameAchievement>();
                    if (x.PlaytimeForever > 0)
                    {
                        gameAchievements = GetAchievements(x.Appid.ToString(), accountInfos);
                    }

                    AccountGameInfos gameInfos = new AccountGameInfos
                    {
                        Id = x.Appid.ToString(),
                        Name = x.Name,
                        Link = string.Format(UrlSteamGame, x.Appid),
                        IsCommun = !accountInfos.IsCurrent && CurrentGamesInfos.FirstOrDefault(y => y.Id == x.Appid.ToString()) != null,
                        Achievements = gameAchievements,
                        Playtime = x.PlaytimeForever
                    };

                    accountGameInfos.Add(gameInfos);
                });

                return accountGameInfos;
            }
            catch (WebException ex)
            {
                Common.LogError(ex, false, true, PluginName);
                return null;
            }
        }

        private ObservableCollection<GameAchievement> GetAchievementsByWeb(uint appId, AccountInfos accountInfos, ObservableCollection<GameAchievement> gameAchievements)
        {
            Logger.Info($"GetAchievementsByWeb()");
            string lang = "english";
            bool needLocalized = false;
            DateTime[] unlockedDates = null;

            try
            {
                do
                {
                    string urlById = string.Format(UrlProfileById, accountInfos.UserId) + $"/stats/{appId}/achievements?l={lang}";
                    string urlByPersona = string.Format(UrlProfileByName, accountInfos.Pseudo) + $"/stats/{appId}?l={lang}";
                    needLocalized = false;

                    List<HttpCookie> cookies = GetStoredCookies();
                    string url = urlById;
                    string response = Web.DownloadStringData(url, cookies, string.Empty, true).GetAwaiter().GetResult();
                    if (response.IndexOf("achieveRow") == -1)
                    {
                        url = urlByPersona;
                        response = Web.DownloadStringData(urlByPersona, cookies, string.Empty, true).GetAwaiter().GetResult();
                    }

                    if (response.IndexOf("achieveRow") > -1)
                    {
                        IHtmlDocument htmlDocument = new HtmlParser().Parse(response);
                        int i = 0;
                        IHtmlCollection<IElement> elements = htmlDocument.QuerySelectorAll(".achieveRow");
                        foreach (IElement el in elements)
                        {
                            string urlUnlocked = el.QuerySelector(".achieveImgHolder img")?.GetAttribute("src") ?? string.Empty;
                            string name = el.QuerySelector(".achieveTxtHolder h3")?.InnerHtml ?? string.Empty;
                            string description = el.QuerySelector(".achieveTxtHolder h5")?.InnerHtml ?? string.Empty;

                            DateTime dateUnlocked = default;

                            if (lang.Equals("english"))
                            {
                                bool isUnlocked = (el.GetAttribute("data-panel") ?? string.Empty).Contains("autoFocus");
                                string stringDateUnlocked = el.QuerySelector(".achieveUnlockTime")?.InnerHtml ?? string.Empty;

                                if (!stringDateUnlocked.IsNullOrEmpty())
                                {
                                    stringDateUnlocked = stringDateUnlocked.Replace("Unlocked", string.Empty).Replace("<br>", string.Empty).Trim();
                                    _ = DateTime.TryParseExact(stringDateUnlocked, new[] { "d MMM, yyyy @ h:mmtt", "d MMM @ h:mmtt", "MMM d, yyyy @ h:mmtt", "MMM d @ h:mmtt" }, new CultureInfo("en-US"), DateTimeStyles.AssumeLocal, out dateUnlocked);
                                }
                                else if (isUnlocked)
                                {
                                    dateUnlocked = i > 0 ? unlockedDates[i - 1] : DateTime.Today;
                                    Logger.Warn($"No valid date found for unlocked achievement \"{name}\"");
                                }

                                if (unlockedDates == null)
                                {
                                    unlockedDates = new DateTime[elements.Length];
                                }
                                unlockedDates[i] = dateUnlocked;
                            }
                            else if (i < unlockedDates?.Length)
                            {
                                dateUnlocked = unlockedDates[i];
                            }

                            if (dateUnlocked != default)
                            {
                                List<GameAchievement> achievements = gameAchievements.Where(x => x.UrlUnlocked.Split('/').Last().IsEqual(urlUnlocked.Split('/').Last())).ToList();

                                if (achievements.Count == 1)
                                {
                                    achievements[0].DateUnlocked = dateUnlocked;
                                }
                                else
                                {
                                    GameAchievement achievement = achievements.Find(x => x.Name.IsEqual(name));
                                    if (achievement != null)
                                    {
                                        achievement.DateUnlocked = dateUnlocked;
                                    }
                                    else
                                    {
                                        if (!CodeLang.GetSteamLang(Local).IsEqual(lang))
                                        {
                                            needLocalized = true;
                                        }
                                    }
                                }
                            }
                            i++;
                        }

                        if (needLocalized)
                        {
                            lang = CodeLang.GetSteamLang(Local);
                        }
                    }
                    else if (response.IndexOf("The specified profile could not be found") > -1)
                    {

                    }
                } while (needLocalized);
            }
            catch (WebException ex)
            {
                Common.LogError(ex, false, true, PluginName);
            }

            return gameAchievements;
        }

        private ObservableCollection<AccountInfos> GetCurrentFriendsInfosByWeb()
        {
            try
            {
                ObservableCollection<AccountInfos> currentFriendsInfos = new ObservableCollection<AccountInfos>();
                List<HttpCookie> cookies = GetStoredCookies();
                string url = string.Format(UrlFriends, CurrentAccountInfos.UserId);
                string reponse = Web.DownloadStringData(url, cookies).GetAwaiter().GetResult();

                IHtmlDocument htmlDocument = new HtmlParser().Parse(reponse);
                IHtmlCollection<IElement> elements = htmlDocument.QuerySelectorAll(".friend_block_v2");
                foreach (IElement el in elements)
                {
                    string steamId = el.GetAttribute("data-steamid");
                    string urlProfil = el.QuerySelector("a.selectable_overlay")?.GetAttribute("href") ?? string.Empty;
                    string avatar = (el.QuerySelector("img")?.GetAttribute("src") ?? string.Empty).Replace("_medium", "_full");
                    string pseudo = el.QuerySelector("div.friend_block_content")?.InnerHtml?.Split(new string[] { "<br>" }, StringSplitOptions.None)[0] ?? string.Empty;

                    currentFriendsInfos.Add(new AccountInfos
                    {
                        UserId = steamId,
                        Avatar = avatar,
                        Pseudo = pseudo,
                        Link = urlProfil
                    });
                }
                return currentFriendsInfos;
            }
            catch (WebException ex)
            {
                Common.LogError(ex, false, true, PluginName);
                return null;
            }
        }

        private ObservableCollection<AccountWishlist> GetWishlistByWeb(AccountInfos accountInfos)
        {
            try
            {
                Logger.Info($"GetWishlistByWeb()");

                ObservableCollection<AccountWishlist> accountWishlists = new ObservableCollection<AccountWishlist>();
                UserData?.RgWishlist?.ForEach(x =>
                {
                    SteamApp steamApp = SteamApps.FirstOrDefault(y => y.AppId == x);
                    accountWishlists.Add(new AccountWishlist
                    {
                        Id = x.ToString(),
                        Name = steamApp?.Name ?? $"SteamApp? - {x}",
                        Link = string.Format(UrlSteamGame, x),
                        Released = null,
                        Added = null,
                        Image = string.Format("https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/{0}/header_292x136.jpg", x.ToString())
                    });
                });

                return accountWishlists;
            }
            catch (WebException ex)
            {
                Common.LogError(ex, false, true, PluginName);
                return null;
            }
        }
        #endregion


        private List<uint> GetDlcFromSteamDb(uint appId) => new List<uint>(); // Entfernt: nur in auskommentiertem Code genutzt

    }
}
