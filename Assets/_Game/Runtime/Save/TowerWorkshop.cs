using System;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The workshop outside the maps: "linh kiện" earned after every campaign map played to its end (won or
    // lost), spent in the menu's collection to open a tower's level 2 and level 3 for good. In a campaign map a
    // tower can only be upgraded (with that map's resources, as before) up to the level opened here.
    //
    // Squads are ranked here too: a squad type's rank 2 and 3 are bought with linh kiện, and every squad of that
    // type trained in a campaign map starts at the rank opened here (squads earn no experience in those maps).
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
        public const int LossReward = 30;
        public const int WinReward = 60;

        // Price to open each tier, by tier: [1] is cấp 2, [2] is cấp 3. The same for every tower.
        private static readonly int[] TierPrices = { 0, 30, 50 };

        public static int PriceOf(int tier) => tier >= 1 && tier < TierPrices.Length ? TierPrices[tier] : 0;

        // Price to open a squad rank: [2] is cấp 2, [3] is cấp 3 (rank 1 is where every squad starts).
        private static readonly int[] SquadRankPrices = { 0, 0, 30, 50 };
        public const int MaxSquadRank = 3;

        public static int SquadPriceOf(int rank) => rank >= 2 && rank < SquadRankPrices.Length ? SquadRankPrices[rank] : 0;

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
            // Squad types by their SquadDefinition asset's name; `tier` holds the rank opened (1 to 3).
            public List<Opened> squads = new List<Opened>();

            // The rank every squad of this type starts at in a campaign map: 1 until one is bought.
            public int SquadRankOf(string squad)
            {
                if (this.squads == null) return 1;
                foreach (Opened opened in this.squads)
                {
                    if (opened.structure == squad) return Mathf.Clamp(opened.tier, 1, MaxSquadRank);
                }
                return 1;
            }

            // Only the next rank up, with enough parts.
            public Refusal CheckSquad(string squad, int rank)
            {
                if (rank < 2 || rank > MaxSquadRank) return Refusal.NoSuchTier;
                int open = this.SquadRankOf(squad);
                if (rank <= open) return Refusal.AlreadyOpen;
                if (rank > open + 1) return Refusal.NeedsLowerTier;
                if (this.parts < SquadPriceOf(rank)) return Refusal.NotEnoughParts;
                return Refusal.Ok;
            }

            public bool BuySquad(string squad, int rank)
            {
                if (this.CheckSquad(squad, rank) != Refusal.Ok) return false;
                this.parts -= SquadPriceOf(rank);
                if (this.squads == null) this.squads = new List<Opened>();
                foreach (Opened opened in this.squads)
                {
                    if (opened.structure != squad) continue;
                    opened.tier = rank;
                    return true;
                }
                this.squads.Add(new Opened { structure = squad, tier = rank });
                return true;
            }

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

        // A demo's own workshop, kept while the game runs: enough linh kiện to try every button, never saved.
        private const int DemoParts = 500;
        private static State demo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDemo() => demo = null;

        public static State Load()
        {
            if (DemoMode.NoSaves) return demo ?? (demo = new State { parts = DemoParts });
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return new State();
            try
            {
                State state = JsonUtility.FromJson<State>(json);
                if (state == null || state.version > Version) return new State();
                if (state.towers == null) state.towers = new List<Opened>();
                if (state.squads == null) state.squads = new List<Opened>();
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
            if (DemoMode.NoSaves) demo = state;
            else
            {
                PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(state));
                PlayerPrefs.Save();
            }
            Changed?.Invoke();
        }

        // The demo switch changed which workshop is shown.
        public static void Refresh() => Changed?.Invoke();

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
