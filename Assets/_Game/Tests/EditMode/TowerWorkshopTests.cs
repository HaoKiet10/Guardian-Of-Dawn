using NUnit.Framework;

namespace GuardianOfDawn.Tests
{
    // The linh kiện workshop's rules (TowerWorkshop.State): levels open one at a time, in order, for towers the
    // campaign has given, and only with enough linh kiện. Works on a State in memory, never on PlayerPrefs.
    public class TowerWorkshopTests
    {
        private const string Gun = "Machine Gun";
        private const int MaxTier = 2;

        private static TowerWorkshop.State With(int parts) => new TowerWorkshop.State { parts = parts };

        [Test]
        public void NewWorkshop_OpensOnlyTheFirstLevel()
        {
            TowerWorkshop.State state = With(0);

            Assert.AreEqual(0, state.TierOf(Gun));
            Assert.IsTrue(state.IsOpen(Gun, 0));
            Assert.IsFalse(state.IsOpen(Gun, 1));
        }

        [Test]
        public void BuyLevelThree_BeforeLevelTwo_IsRefused()
        {
            TowerWorkshop.State state = With(1000);

            Assert.AreEqual(TowerWorkshop.Refusal.NeedsLowerTier, state.Check(Gun, 2, MaxTier, true));
            Assert.IsFalse(state.Buy(Gun, 2, MaxTier, true));
            Assert.AreEqual(1000, state.parts);
            Assert.AreEqual(0, state.TierOf(Gun));
        }

        [Test]
        public void BuyInOrder_OpensBothLevels_AndPaysEachPrice()
        {
            int price = TowerWorkshop.PriceOf(1) + TowerWorkshop.PriceOf(2);
            TowerWorkshop.State state = With(price);

            Assert.IsTrue(state.Buy(Gun, 1, MaxTier, true));
            Assert.IsTrue(state.Buy(Gun, 2, MaxTier, true));

            Assert.AreEqual(2, state.TierOf(Gun));
            Assert.AreEqual(0, state.parts);
            Assert.AreEqual(TowerWorkshop.Refusal.AlreadyOpen, state.Check(Gun, 2, MaxTier, true));
        }

        [Test]
        public void Buy_WithoutEnoughParts_IsRefused()
        {
            TowerWorkshop.State state = With(TowerWorkshop.PriceOf(1) - 1);

            Assert.AreEqual(TowerWorkshop.Refusal.NotEnoughParts, state.Check(Gun, 1, MaxTier, true));
            Assert.IsFalse(state.Buy(Gun, 1, MaxTier, true));
        }

        [Test]
        public void Buy_ForATowerNotGivenYet_IsRefused()
        {
            TowerWorkshop.State state = With(1000);

            Assert.AreEqual(TowerWorkshop.Refusal.TowerLocked, state.Check("Piercing Cannon", 1, MaxTier, false));
        }

        [Test]
        public void Buy_PastTheTowersLastLevel_IsRefused()
        {
            TowerWorkshop.State state = With(1000);

            Assert.AreEqual(TowerWorkshop.Refusal.NoSuchTier, state.Check(Gun, 3, MaxTier, true));
            Assert.AreEqual(TowerWorkshop.Refusal.NoSuchTier, state.Check(Gun, 0, MaxTier, true));
        }

        [Test]
        public void Levels_AreKeptPerTower()
        {
            TowerWorkshop.State state = With(1000);

            state.Buy(Gun, 1, MaxTier, true);

            Assert.AreEqual(1, state.TierOf(Gun));
            Assert.AreEqual(0, state.TierOf("Mortar"));
        }

        [Test]
        public void Reward_IsPaidWonOrLost_AndMoreForAWin()
        {
            Assert.That(TowerWorkshop.Reward(false), Is.GreaterThan(0));
            Assert.That(TowerWorkshop.Reward(true), Is.GreaterThan(TowerWorkshop.Reward(false)));
        }
    }
}
