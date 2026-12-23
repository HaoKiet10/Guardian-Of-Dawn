using System;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The campaign's progress (GDD 3.1, 9.2): which maps are cleared and which map was played last. Kept in
    // PlayerPrefs as versioned JSON, like SquadRoster. The checkpoint is the map: a map cleared stays cleared,
    // and a map lost or left half way is played again from its first night. What carries over between maps
    // (the squads and their ranks) is SquadRoster's job, saved at the same moment a map is won.
    //
    // Written when a campaign map starts (so "Tiếp tục" shows as soon as a campaign has begun) and when one
    // is won. Read by the main menu for "Tiếp tục" and for which campaign map cards are open.
    public static class CampaignSave
    {
        // MainMenu.SaveKey points here: the menu shows "Tiếp tục" while this key exists.
        public const string SaveKey = "GuardianOfDawn.Save";
        // Raise when the format changes in a way old saves can't be read as; Load drops a save from a newer build.
        public const int Version = 1;

        // The campaign's maps in play order: the scene names, ordered by the "id" in each map's
        // Assets/Art/Maps/<Map>/*_layout.json (the order the menu builder pins the cards in). Runtime code
        // can't read the layouts, so the order is written out here; an EditMode test keeps the two in step.
        public static readonly string[] Campaign = { "Outskirts", "Harbor", "OldTown", "WhitePlains", "Observatory" };

        [Serializable]
        public class Progress
        {
            public int version = Version;
            // Scene names of the maps won at least once.
            public List<string> cleared = new List<string>();
            // Scene name of the map last started; empty before the first map.
            public string lastPlayed = "";

            public bool IsCleared(string scene) => !string.IsNullOrEmpty(scene) && this.cleared.Contains(scene);
        }

        public static bool HasSave => PlayerPrefs.HasKey(SaveKey);

        // The saved progress, or a fresh campaign when there is none or it can't be read.
        public static Progress Load()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return new Progress();
            try
            {
                Progress progress = JsonUtility.FromJson<Progress>(json);
                if (progress == null) return new Progress();
                if (progress.version > Version)
                {
                    Debug.LogWarning("CampaignSave: the save is from a newer version (" + progress.version + "); starting a new campaign");
                    return new Progress();
                }
                progress.version = Version;
                if (progress.cleared == null) progress.cleared = new List<string>();
                if (progress.lastPlayed == null) progress.lastPlayed = "";
                return progress;
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("CampaignSave: the saved campaign could not be read; starting a new campaign");
                return new Progress();
            }
        }

        public static bool IsCampaignMap(string scene) => !string.IsNullOrEmpty(scene) && Array.IndexOf(Campaign, scene) >= 0;

        // The campaign's last map: winning it ends the campaign with "Bình Minh Trở Lại" (GDD 3.4).
        public static bool IsFinalMap(string scene) => !string.IsNullOrEmpty(scene) && scene == Campaign[Campaign.Length - 1];

        public static bool IsCleared(string scene) => Load().IsCleared(scene);

        public static int ClearedCount => Load().cleared.Count;

        // A campaign map has started (or restarted). Maps outside the campaign (sandbox, test scenes) are ignored.
        public static void RecordStarted(string scene)
        {
            if (!IsCampaignMap(scene)) return;
            Progress progress = Load();
            progress.lastPlayed = scene;
            Write(progress);
        }

        // A campaign map was won: it stays cleared, and the next one opens on the campaign map.
        public static void RecordCleared(string scene)
        {
            if (!IsCampaignMap(scene)) return;
            Progress progress = Load();
            if (!progress.cleared.Contains(scene)) progress.cleared.Add(scene);
            progress.lastPlayed = scene;
            Write(progress);
        }

        // Where "Tiếp tục" goes: the last map played if it isn't cleared yet (the player lost or left it),
        // otherwise the first map in `order` not cleared yet; once all are cleared, the last map played.
        public static string ContinueScene(IReadOnlyList<string> order = null)
        {
            order = order ?? Campaign;
            Progress progress = Load();
            if (Contains(order, progress.lastPlayed) && !progress.IsCleared(progress.lastPlayed)) return progress.lastPlayed;
            foreach (string scene in order)
            {
                if (!string.IsNullOrEmpty(scene) && !progress.IsCleared(scene)) return scene;
            }
            if (!string.IsNullOrEmpty(progress.lastPlayed)) return progress.lastPlayed;
            return order.Count > 0 ? order[order.Count - 1] : "";
        }

        // The map after `scene` in `order`, or empty for the last map and for maps outside the order.
        public static string NextAfter(string scene, IReadOnlyList<string> order = null)
        {
            order = order ?? Campaign;
            for (int i = 0; i < order.Count - 1; i++)
            {
                if (order[i] == scene) return order[i + 1];
            }
            return "";
        }

        // Forgets the campaign's progress only (the squads are SquadRoster's).
        public static void Clear()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        // A new campaign: no maps cleared and no squads carried over (GDD 4.6: no squads at the campaign's start).
        public static void StartNew()
        {
            Clear();
            SquadRoster.Clear();
            // A new campaign introduces every wax again.
            WaxCodex.Clear();
            PlayerPrefs.Save();
        }

        private static void Write(Progress progress)
        {
            progress.version = Version;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(progress));
            PlayerPrefs.Save();
        }

        private static bool Contains(IReadOnlyList<string> order, string scene)
        {
            if (string.IsNullOrEmpty(scene)) return false;
            foreach (string item in order)
            {
                if (item == scene) return true;
            }
            return false;
        }
    }
}
