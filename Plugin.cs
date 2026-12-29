using BepInEx;
using BepInEx.Configuration;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GtDatabaseChecker
{
    /// <summary>
    /// Public, menu-free database checker. Downloads playerlist.json from
    /// GitHub, checks the players in the current room against it and shows a
    /// notification card for every flagged player. An optional halo can float
    /// above flagged players.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin, IInRoomCallbacks, IMatchmakingCallbacks
    {
        public const string PluginGuid = "yorha.databasechecker";
        public const string PluginName = "GTAG Database Checker";
        public const string PluginVersion = "1.0.0";

        public static Plugin instance = null!;

        internal ConfigEntry<bool> NotificationsEnabled = null!;
        internal ConfigEntry<float> NotificationDurationSeconds = null!;
        internal ConfigEntry<bool> NotifyOnRoomJoin = null!;
        internal ConfigEntry<bool> NotifyOnPlayerJoin = null!;
        internal ConfigEntry<string> NotificationsSide = null!;
        internal ConfigEntry<bool> HaloEnabled = null!;
        internal ConfigEntry<string> DatabaseUrl = null!;
        internal ConfigEntry<int> RefreshMinutes = null!;

        // How often the room is re-scanned. Covers players who were already in
        // the room before the database finished downloading, and new entries
        // added by a periodic refresh.
        const float scanIntervalSeconds = 2f;
        // Short retry delay when a download failed.
        const float failedDownloadRetrySeconds = 60f;

        readonly HashSet<int> alertedActors = new HashSet<int>();
        bool notificationsReady;
        bool shownReadyToast;
        float nextScanTime;
        string currentRoomName = "";

        void Awake()
        {
            instance = this;

            NotificationsEnabled = Config.Bind("Notifications", "Enabled", true,
                "Show on-screen notifications for flagged players.");
            NotificationDurationSeconds = Config.Bind("Notifications", "DurationSeconds", 8f,
                "How long a flagged-player notification stays on screen, in seconds.");
            NotifyOnRoomJoin = Config.Bind("Notifications", "NotifyOnRoomJoin", true,
                "Notify about flagged players already in the room when you join.");
            NotifyOnPlayerJoin = Config.Bind("Notifications", "NotifyOnPlayerJoin", true,
                "Notify when a flagged player joins the room after you.");
            NotificationsSide = Config.Bind("Notifications", "Side", "Right",
                "Screen corner for the notification cards: Right or Left.");
            HaloEnabled = Config.Bind("Halo", "Enabled", true,
                "Show a colored halo above flagged players.");
            DatabaseUrl = Config.Bind("Database", "Url", FlaggedDatabase.DefaultUrl,
                "URL of the playerlist.json file.");
            RefreshMinutes = Config.Bind("Database", "RefreshMinutes", 5,
                "How often the list is downloaded again, in minutes (minimum 1).");

            FlaggedHalo.Enabled = HaloEnabled.Value;

            PhotonNetwork.AddCallbackTarget(this);
            GorillaTagger.OnPlayerSpawned(InitializeNotifications);
            StartCoroutine(DatabaseLoop());
        }

        void Update()
        {
            FlaggedHalo.Update();
            NotificationUi.UseLeftSide = string.Equals(NotificationsSide.Value?.Trim(), "Left",
                System.StringComparison.OrdinalIgnoreCase);

            if (!notificationsReady && NotificationUi.Instance != null)
            {
                notificationsReady = true;
            }

            // One-time confirmation toast once the first download succeeded.
            if (notificationsReady && !shownReadyToast && NotificationsEnabled.Value && FlaggedDatabase.IsLoaded)
            {
                shownReadyToast = true;
                NotificationUi.Instance?.ShowInfo("Database ready",
                    FlaggedDatabase.Count + " flagged players", 4.5f);
            }

            if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
            {
                if (alertedActors.Count > 0)
                    alertedActors.Clear();
                currentRoomName = "";
                return;
            }

            // Fallback: if OnJoinedRoom was missed, detect the room change here.
            var roomName = PhotonNetwork.CurrentRoom.Name ?? "";
            if (roomName != currentRoomName)
            {
                HandleRoomJoined();
                return;
            }

            if (Time.time >= nextScanTime)
            {
                nextScanTime = Time.time + scanIntervalSeconds;
                ScanRoom();
            }
        }

        // ======================== PHOTON CALLBACKS ========================

        void IMatchmakingCallbacks.OnJoinedRoom()
        {
            PlayerListCache.Invalidate();
            HandleRoomJoined();
        }

        void IMatchmakingCallbacks.OnLeftRoom()
        {
            PlayerListCache.Invalidate();
            alertedActors.Clear();
            currentRoomName = "";
        }

        void IMatchmakingCallbacks.OnCreatedRoom() { }
        void IMatchmakingCallbacks.OnCreateRoomFailed(short returnCode, string message) { }
        void IMatchmakingCallbacks.OnJoinRoomFailed(short returnCode, string message) { }
        void IMatchmakingCallbacks.OnJoinRandomFailed(short returnCode, string message) { }
        void IMatchmakingCallbacks.OnFriendListUpdate(List<FriendInfo> friendList) { }
        void IMatchmakingCallbacks.OnPreLeavingRoom() { }

        void IInRoomCallbacks.OnPlayerEnteredRoom(Player newPlayer)
        {
            PlayerListCache.Invalidate();
            if (newPlayer == null || newPlayer.IsLocal)
                return;

            if (NotifyOnPlayerJoin.Value)
            {
                AlertIfFlagged(newPlayer);
            }
            else if (FlaggedDatabase.TryGetEntry(newPlayer, out _))
            {
                alertedActors.Add(newPlayer.ActorNumber);
            }
        }

        void IInRoomCallbacks.OnPlayerLeftRoom(Player otherPlayer)
        {
            PlayerListCache.Invalidate();
            if (otherPlayer != null)
            {
                alertedActors.Remove(otherPlayer.ActorNumber);
            }
        }

        void IInRoomCallbacks.OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged) { }
        void IInRoomCallbacks.OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable propertiesThatChanged) { }
        void IInRoomCallbacks.OnMasterClientSwitched(Player newMasterClient) { }

        // ======================== ROOM SCANNING ========================

        void HandleRoomJoined()
        {
            currentRoomName = PhotonNetwork.CurrentRoom?.Name ?? "";
            alertedActors.Clear();

            if (NotifyOnRoomJoin.Value)
            {
                ScanRoom();
            }
            else
            {
                var players = PlayerListCache.GetPlayers();
                for (var i = 0; i < players.Length; i++)
                {
                    var player = players[i];
                    if (player != null && !player.IsLocal && FlaggedDatabase.TryGetEntry(player, out _))
                    {
                        alertedActors.Add(player.ActorNumber);
                    }
                }
            }

            nextScanTime = Time.time + scanIntervalSeconds;
        }

        void ScanRoom()
        {
            if (!PhotonNetwork.InRoom)
                return;

            var players = PlayerListCache.GetPlayers();
            for (var i = 0; i < players.Length; i++)
            {
                AlertIfFlagged(players[i]);
            }
        }

        void AlertIfFlagged(Player player)
        {
            if (player == null || player.IsLocal)
                return;

            if (!FlaggedDatabase.TryGetEntry(player, out var entry))
                return;

            if (!alertedActors.Add(player.ActorNumber))
                return;

            if (!NotificationsEnabled.Value)
                return;

            // Do not mark the player as alerted yet if the HUD is not ready,
            // so the next scan retries.
            if (!notificationsReady || NotificationUi.Instance == null)
            {
                alertedActors.Remove(player.ActorNumber);
                return;
            }

            var name = string.IsNullOrWhiteSpace(player.NickName)
                ? "Player " + player.ActorNumber
                : CleanText(player.NickName.Trim());
            var label = string.IsNullOrWhiteSpace(entry.Label)
                ? "Flagged player"
                : CleanText(entry.Label.Trim());

            NotificationUi.Instance.ShowAlert(name, label, entry.Color,
                Mathf.Max(1f, NotificationDurationSeconds.Value));
        }

        // ======================== DATABASE ========================

        IEnumerator DatabaseLoop()
        {
            while (true)
            {
                yield return FlaggedDatabase.ReloadFromUrlAsync(DatabaseUrl.Value);

                var waitSeconds = FlaggedDatabase.LastDownloadSucceeded
                    ? Mathf.Max(1, RefreshMinutes.Value) * 60f
                    : failedDownloadRetrySeconds;
                yield return new WaitForSecondsRealtime(waitSeconds);

                // Pick up config changes made while the game is running.
                FlaggedHalo.Enabled = HaloEnabled.Value;
            }
        }

        // ======================== NOTIFICATIONS ========================

        void InitializeNotifications()
        {
            if (NotificationUi.Instance == null)
            {
                gameObject.AddComponent<NotificationUi>();
            }

            notificationsReady = NotificationUi.Instance != null;
        }

        static string CleanText(string text)
        {
            return text.Replace("<", "").Replace(">", "");
        }

        void OnDestroy()
        {
            PhotonNetwork.RemoveCallbackTarget(this);
            FlaggedHalo.DestroyAll();
        }
    }
}
