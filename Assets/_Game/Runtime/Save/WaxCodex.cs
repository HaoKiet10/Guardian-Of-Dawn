using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The wax types the player has been shown (HudWaxIntro): each one gets its card once in the whole campaign,
    // the night before it first comes. Kept in PlayerPrefs as JSON like CampaignSave, by asset name, so replaying
    // a map or losing it does not show the cards again. A new campaign (CampaignSave.StartNew) forgets them.
    public static class WaxCodex
    {
        public const string SaveKey = "GuardianOfDawn.SeenWax";

        [System.Serializable]
        private class Saved
        {
            public List<string> seen = new List<string>();
        }

        private static Saved Load()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return new Saved();
            try
            {
                return JsonUtility.FromJson<Saved>(json) ?? new Saved();
            }
            catch (System.ArgumentException)
            {
                return new Saved();
            }
        }

        public static bool HasSeen(WaxDefinition wax) => wax != null && Load().seen.Contains(wax.name);

        public static void MarkSeen(WaxDefinition wax)
        {
            if (wax == null) return;
            Saved saved = Load();
            if (saved.seen.Contains(wax.name)) return;
            saved.seen.Add(wax.name);
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(saved));
            PlayerPrefs.Save();
        }

        public static void Clear() => PlayerPrefs.DeleteKey(SaveKey);

        // The wax types of `day` (1-based) that have not been shown yet, in the order the day lists them.
        public static List<WaxDefinition> NewOn(LevelDefinition level, int day)
        {
            var result = new List<WaxDefinition>();
            if (level == null || day < 1 || day > level.Days.Length) return result;
            Saved saved = Load();
            foreach (LevelDefinition.WaveEntry entry in level.Days[day - 1].entries)
            {
                WaxDefinition wax = entry.wax;
                if (wax == null || result.Contains(wax) || saved.seen.Contains(wax.name)) continue;
                result.Add(wax);
            }
            return result;
        }
    }
}
