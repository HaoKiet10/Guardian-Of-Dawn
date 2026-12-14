using System;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The squads the player brings from map to map (GDD 3.4, 4.9, 5.1): which types, and the XP that sets
    // their rank. Written when a map is won, read when a map starts, so it is also the map-start checkpoint:
    // losing a map and playing it again starts with the same squads. Kept in PlayerPrefs.
    public static class SquadRoster
    {
        public const string SaveKey = "GuardianOfDawn.Squads";

        [Serializable]
        public struct Entry
        {
            // SquadDefinition asset name, e.g. "Warden".
            public string type;
            public int xp;
        }

        [Serializable]
        private class Saved
        {
            public List<Entry> squads = new List<Entry>();
        }

        public static List<Entry> Load()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return new List<Entry>();
            try
            {
                return JsonUtility.FromJson<Saved>(json)?.squads ?? new List<Entry>();
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("SquadRoster: the saved squads could not be read; starting without them");
                return new List<Entry>();
            }
        }

        public static void Save(IEnumerable<Squad> squads)
        {
            var saved = new Saved();
            foreach (Squad squad in squads)
            {
                if (squad == null || squad.IsWiped || squad.Definition == null) continue;
                saved.squads.Add(new Entry { type = squad.Definition.name, xp = squad.Xp });
            }
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(saved));
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(SaveKey);
        }
    }
}
