using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.Networking;

namespace GtDatabaseChecker
{
    // ======================== JSON DATA MODEL ========================

    /// <summary>One row in playerlist.json. userId is the Photon PlayFab ID,
    /// label is what shows in the notification, color is a hex string.</summary>
    [Serializable]
    public class FlaggedPlayerData
    {
        public string userId = "";
        public string label = "";
        public string color = "";
    }

    [Serializable]
    public class FlaggedPlayerListData
    {
        public string version = "";
        public string description = "";
        public FlaggedPlayerData[] specialPlayers = Array.Empty<FlaggedPlayerData>();
    }

    public readonly struct FlaggedEntry
    {
        public readonly string UserId;
        public readonly string Label;
        public readonly Color Color;

        public FlaggedEntry(string userId, string label, Color color)
        {
            UserId = userId;
            Label = label;
            Color = color;
        }
    }

    // ======================== FLAGGED DATABASE ========================

    /// <summary>
    /// Downloads playerlist.json from GitHub and keeps the flagged-player map
    /// in memory. No embedded copy and no local file fallback: if the download
    /// fails, the map stays empty (or keeps the last good download) and no
    /// player is flagged until the next successful refresh.
    /// </summary>
    internal static class FlaggedDatabase
    {
        public const string DefaultUrl =
            "https://raw.githubusercontent.com/Twil1ght-L4D2/GorillaTag-ModChecker-List/refs/heads/main/playerlist.json";

        // DOS safety: refuse absurdly large payloads.
        const int MaxJsonChars = 100 * 1024 * 1024;

        static Dictionary<string, FlaggedEntry> entries =
            new Dictionary<string, FlaggedEntry>(StringComparer.OrdinalIgnoreCase);

        public static bool IsLoaded { get; private set; }
        public static bool LastDownloadSucceeded { get; private set; }
        public static string Version { get; private set; } = "";
        public static int Count => entries.Count;

        public static IEnumerator ReloadFromUrlAsync(string url)
        {
            LastDownloadSucceeded = false;

            if (string.IsNullOrWhiteSpace(url))
            {
                Debug.LogWarning("[DatabaseChecker] URL is empty, skipping download.");
                yield break;
            }

            Debug.Log("[DatabaseChecker] Downloading playerlist from: " + url);

            using var request = UnityWebRequest.Get(url);
            request.timeout = 15;
            request.SetRequestHeader("Cache-Control", "no-cache");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("[DatabaseChecker] Download failed: " + request.error +
                    " - keeping current flagged list.");
                yield break;
            }

            var json = request.downloadHandler.text;
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning("[DatabaseChecker] Downloaded file is empty, ignoring.");
                yield break;
            }

            if (json.Length > MaxJsonChars)
            {
                Debug.LogWarning("[DatabaseChecker] Downloaded JSON exceeds the " +
                    MaxJsonChars + " byte safety cap, ignoring.");
                yield break;
            }

            FlaggedPlayerListData? data;
            try
            {
                data = JsonConvert.DeserializeObject<FlaggedPlayerListData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogError("[DatabaseChecker] JSON failed to parse: " + ex.Message);
                yield break;
            }

            if (data == null)
            {
                Debug.LogError("[DatabaseChecker] JSON failed to parse, ignoring.");
                yield break;
            }

            var remote = data.specialPlayers ?? Array.Empty<FlaggedPlayerData>();
            var map = new Dictionary<string, FlaggedEntry>(remote.Length, StringComparer.OrdinalIgnoreCase);
            var dropped = 0;

            for (var i = 0; i < remote.Length; i++)
            {
                var row = remote[i];
                if (row == null || string.IsNullOrWhiteSpace(row.userId))
                {
                    dropped++;
                    continue;
                }

                var id = row.userId.Trim();
                map[id] = new FlaggedEntry(id, row.label ?? "", ParseColor(row.color));
            }

            // Atomic reference swap; all readers are on the Unity main thread.
            entries = map;
            IsLoaded = true;
            LastDownloadSucceeded = true;
            Version = data.version ?? "";

            Debug.Log("[DatabaseChecker] List updated to v" + (Version.Length > 0 ? Version : "?") +
                " | Flagged players: " + map.Count +
                (dropped > 0 ? " | Dropped invalid rows: " + dropped : ""));
        }

        public static bool TryGetEntry(Player? player, out FlaggedEntry entry)
        {
            if (player != null
                && !string.IsNullOrEmpty(player.UserId)
                && entries.TryGetValue(player.UserId, out entry))
            {
                return true;
            }

            entry = default;
            return false;
        }

        static Color ParseColor(string? hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
            {
                return Color.white;
            }

            var trimmed = hex.Trim();
            if (ColorUtility.TryParseHtmlString(trimmed, out var parsed))
            {
                return parsed;
            }

            Debug.LogWarning("[DatabaseChecker] Invalid color in JSON: '" + hex + "' - using white.");
            return Color.white;
        }
    }
}
