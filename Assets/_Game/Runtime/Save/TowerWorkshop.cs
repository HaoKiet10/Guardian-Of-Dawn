using System;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The workshop outside the maps: "linh kiện" earned after every campaign map played to its end (won or
    // lost), spent in the menu's collection to open a tower's level 2 and level 3 for good. In a campaign map a
    // tower can only be upgraded (with that map's resources, as before) up to the level opened here.
    //
    // Levels open in order: level 3 needs level 2 first, so nothing is bought past a level not yet owned.
    // In code a tower's tiers count from 0: tier 1 is "cấp 2", tier 2 is "cấp 3".
    //
    // Kept in PlayerPrefs as versioned JSON under its own key, so "Chiến dịch mới" (which wipes the campaign)
    // leaves what was bought here alone.
    public static class TowerWorkshop
    {
        public const string SaveKey = "GuardianOfDawn.Workshop";
        public const int Version = 1;

        // Earned at the end of a campaign map: a fixed amount for playing it out, more for winning it.
        public const int LossReward = 20;
        public const int WinReward = 40;

        // Price to open each tier, by tier: [1] is cấp 2, [2] is cấp 3. The same for every tower.
        private static readonly int[] TierPrices = { 0, 30, 50 };

        public static int PriceOf(int tier) => tier >= 1 && tier < TierPrices.Length ? TierPrices[tier] : 0;

        public static int Reward(bool won) => won ? WinReward : LossReward;

        // Why a tier can't be bought, or Ok.
        public enum Refusal { Ok, TowerLocked, AlreadyOpen, NeedsLowerTier, NoSuchTier, NotEnoughParts }

        [Serializable]
        public class Opened
        {
            // The StructureDefinition asset's name ("Machine Gun"), as TowerUnlocks names towers.
            public string structure = "";
            // Highest tier opened: 0 (only cấp 1), 1 (cấp 2) or 2 (cấp 3).
            public int tier;
        }

        [Serializable]
        public class State
        {
            public int version = Version;
            public int parts;
            public List<Opened> towers = new List<Opened>();

            // The highest tier opened for a tower; 0 for one never upgraded here.
            public int TierOf(string structure)
            {
                foreach (Opened opened in this.towers)
                {
                    if (opened.structure == structure) return opened.tier;
                }
                return 0;
            }

            public bool IsOpen(string structure, int tier) => tier <= this.TierOf(structure);

            // Only the next tier up can be bought, for a tower the campaign has given, with enough parts.
            public Refusal Check(string structure, int tier, int maxTier, bool owned)
            {
                if (tier < 1 || tier > maxTier || PriceOf(tier) <= 0) return Refusal.NoSuchTier;
                if (!owned) return Refusal.TowerLocked;
                int open = this.TierOf(structure);
                if (tier <= open) return Refusal.AlreadyOpen;
                if (tier > open + 1) return Refusal.NeedsLowerTier;
                if (this.parts < PriceOf(tier)) return Refusal.NotEnoughParts;
                return Refusal.Ok;
            }

            public bool Buy(string structure, int tier, int maxTier, bool owned)
            {
                if (this.Check(structure, tier, maxTier, owned) != Refusal.Ok) return false;
                this.parts -= PriceOf(tier);
                foreach (Opened opened in this.towers)
                {
                    if (opened.structure != structure) continue;
                    opened.tier = tier;
                    return true;
                }
                this.towers.Add(new Opened { structure = structure, tier = tier });
                return true;
            }
        }

        public static State Load()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return new State();
            try
            {
                State state = JsonUtility.FromJson<State>(json);
                if (state == null || state.version > Version) return new State();
                if (state.towers == null) state.towers = new List<Opened>();
                state.parts = Mathf.Max(0, state.parts);
                return state;
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("TowerWorkshop: the saved workshop could not be read; starting empty");
                return new State();
            }
        }

        // Raised after every save, for what shows the total (the menu's PartsBadge).
        public static event Action Changed;

        public static void Save(State state)
        {
            state.version = Version;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        // A campaign map was played to its end: pays its reward and returns how much it was.
        public static int Earn(bool won)
        {
            State state = Load();
            int reward = Reward(won);
            state.parts += reward;
            Save(state);
            return reward;
        }
    }
}
