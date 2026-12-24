using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    public class WaxTests : GameplayTestBase
    {
        // A tower can fire in the frame a wax appears, before its Start gives it health.
        [UnityTest]
        public IEnumerator Wax_HitInTheFrameItAppears_IsNotKilled()
        {
            WaxPath path = MakePath(MakeWall(new Vector2(50f, 0f)), Vector2.zero, new Vector2(50f, 0f));
            Wax wax = SpawnWax(MakeWaxDef(), path);
            wax.TakeHit(new Hit(1f, DamageType.Bullet, Vector2.right));
            yield return null;
            yield return null;

            Assert.IsFalse(IsGone(wax), "killed before it had any health");
            Assert.AreEqual(wax.MaxHp, wax.Hp, 0.001f);
        }

        [UnityTest]
        public IEnumerator Wax_WalksPath_AndDamagesWall()
        {
            Wall wall = MakeWall(new Vector2(1f, 2f));
            WaxPath path = MakePath(wall, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f));
            Wax wax = SpawnWax(MakeWaxDef(speed: 5f, wallDps: 20f), path);

            yield return null;
            Assert.AreEqual(WaxState.Walking, wax.State);

            yield return Until(() => wax.State == WaxState.AttackingTheWall, 3f);
            Assert.AreEqual(WaxState.AttackingTheWall, wax.State, "wax never reached the wall");
            Assert.That(Vector2.Distance(wax.transform.position, new Vector2(1f, 1f)), Is.LessThan(0.001f));
            Assert.AreEqual(2f, wax.DistanceTraveled, 0.01f);
            Assert.AreEqual(3, wax.NextWayPoint);

            float hpBefore = wall.Hp;
            yield return Seconds(0.5f);
            Assert.Less(wall.Hp, hpBefore, "wall took no damage");
            Assert.AreEqual(hpBefore - 10f, wall.Hp, 3f, "wall damage should be about wallDps * time");
        }

        [UnityTest]
        public IEnumerator NettedWax_DealsNoWallDamage_UntilNetExpires()
        {
            Wall wall = MakeWall(Vector2.zero);
            WaxPath path = MakePath(wall, Vector2.zero); // one point: attacks the wall at once
            Wax wax = SpawnWax(MakeWaxDef(wallDps: 20f), path);
            wax.AddEffect(new Netted(1f));

            yield return null;
            Assert.AreEqual(WaxState.AttackingTheWall, wax.State);
            yield return Seconds(0.5f);
            Assert.AreEqual(100f, wall.Hp, "netted wax damaged the wall");

            yield return Seconds(1f);
            Assert.IsFalse(wax.HasEffect<Netted>());
            Assert.Less(wall.Hp, 100f, "wax should attack again after the net expires");
        }

        [UnityTest]
        public IEnumerator FrozenWax_DealsNoWallDamage()
        {
            Wall wall = MakeWall(Vector2.zero);
            WaxPath path = MakePath(wall, Vector2.zero);
            Wax wax = SpawnWax(MakeWaxDef(wallDps: 20f), path);
            wax.AddEffect(new Frozen(1f));

            yield return Seconds(0.5f);
            Assert.AreEqual(100f, wall.Hp, "frozen wax damaged the wall");
        }

        [UnityTest]
        public IEnumerator SlowedWax_StillDamagesWall()
        {
            Wall wall = MakeWall(Vector2.zero);
            WaxPath path = MakePath(wall, Vector2.zero);
            Wax wax = SpawnWax(MakeWaxDef(wallDps: 20f), path);
            wax.AddEffect(new Slowed(0.5f, 2f));

            yield return Seconds(0.5f);
            Assert.Less(wall.Hp, 100f);
        }

        [UnityTest]
        public IEnumerator NettedWax_DoesNotMove()
        {
            WaxPath path = MakePath(null, Vector2.zero, new Vector2(20f, 0f));
            Wax wax = SpawnWax(MakeWaxDef(speed: 2f), path);
            wax.AddEffect(new Netted(1f));

            yield return null;
            Vector2 start = wax.transform.position;
            yield return Seconds(0.5f);
            Assert.AreEqual(start, (Vector2)wax.transform.position);
            Assert.AreEqual(0f, wax.SpeedMultiplier);
        }

        [UnityTest]
        public IEnumerator Burning_DamagesOverTime_AndBlocksHeal()
        {
            Wax wax = Park(MakeWaxDef(maxHp: 100f), Vector2.zero);
            yield return null;
            wax.TakeHit(new Hit(20f, DamageType.Bullet, Vector2.right));
            Assert.AreEqual(80f, wax.Hp, 0.001f);

            wax.AddEffect(new Burning(10f, 1f));
            Assert.IsTrue(wax.IsHealingBlocked);
            Assert.IsFalse(wax.Heal(5f), "Heal should be refused while burning");

            yield return Seconds(1.3f);
            Assert.IsFalse(wax.HasEffect<Burning>(), "burning should expire");
            Assert.AreEqual(70f, wax.Hp, 0.6f, "burning should deal dps * duration");

            Assert.IsTrue(wax.Heal(5f), "Heal should work after burning expires");
            Assert.AreEqual(75f, wax.Hp, 0.6f);
        }

        [UnityTest]
        public IEnumerator Burning_RefreshDoesNotStack()
        {
            Wax wax = Park(MakeWaxDef(maxHp: 100f), Vector2.zero);
            yield return null;

            wax.AddEffect(new Burning(10f, 1f));
            wax.AddEffect(new Burning(10f, 1f));
            wax.AddEffect(new Burning(5f, 0.5f)); // weaker: keeps the stronger dps and longer time

            yield return Seconds(1.3f);
            Assert.IsFalse(wax.HasEffect<Burning>());
            Assert.AreEqual(90f, wax.Hp, 0.6f, "two burns at once must not stack");
        }

        [UnityTest]
        public IEnumerator Solvent_DamagesOverTime_BlocksHeal_AndDoesNotStack()
        {
            Wax wax = Park(MakeWaxDef(maxHp: 100f), Vector2.zero);
            yield return null;
            wax.TakeHit(new Hit(20f, DamageType.Bullet, Vector2.right));

            wax.AddEffect(new Solvent(10f, 1f));
            wax.AddEffect(new Solvent(10f, 1f));
            Assert.IsFalse(wax.Heal(5f), "Heal should be refused under solvent");

            yield return Seconds(1.3f);
            Assert.IsFalse(wax.HasEffect<Solvent>());
            Assert.AreEqual(70f, wax.Hp, 0.6f);
            Assert.IsTrue(wax.Heal(5f));
        }

        [UnityTest]
        public IEnumerator Heal_IsCappedAtMaxHp()
        {
            Wax wax = Park(MakeWaxDef(maxHp: 50f), Vector2.zero);
            yield return null;
            wax.TakeHit(new Hit(10f, DamageType.Bullet, Vector2.right));
            Assert.IsTrue(wax.Heal(100f));
            Assert.AreEqual(50f, wax.Hp);
        }

        [UnityTest]
        public IEnumerator ScaledSpeed_WalksSlowerThanItsData()
        {
            WaxPath path = MakePath(null, Vector2.zero, new Vector2(20f, 0f));
            Wax wax = SpawnWax(MakeWaxDef(speed: 2f), path);
            wax.ScaleSpeed(0.5f);

            yield return null;
            float start = Time.time;
            float x = wax.transform.position.x;
            yield return Seconds(1f);

            float speed = (wax.transform.position.x - x) / (Time.time - start);
            Assert.AreEqual(1f, speed, 0.1f, "speed should be data speed * scale");
        }

        [UnityTest]
        public IEnumerator Lane_WalksBesideThePath_AndCountsDistanceAlongIt()
        {
            WaxPath path = MakePath(null, Vector2.zero, new Vector2(20f, 0f));
            Wax wax = SpawnWax(MakeWaxDef(speed: 2f), path);
            wax.SetLane(0.3f);

            yield return Seconds(1f);

            // Walking +x, the left side is +y.
            Assert.AreEqual(0.3f, wax.transform.position.y, 0.01f, "should stand off the centre line by the lane");
            Assert.AreEqual(wax.transform.position.x, wax.DistanceTraveled, 0.05f, "distance follows the centre line");
        }

        [UnityTest]
        public IEnumerator KnockBack_MovesBackAroundACorner_AndLowersDistance()
        {
            WaxPath path = MakePath(null, Vector2.zero, new Vector2(2f, 0f), new Vector2(2f, 5f));
            // One unit up the second leg: 3 units along the path.
            Wax wax = SpawnWaxAt(MakeWaxDef(speed: 0.01f), path, new Vector2(2f, 1f), 2, 3f);
            yield return null;

            wax.KnockBack(1.5f);
            yield return Seconds(0.5f);

            Assert.AreEqual(1.5f, wax.DistanceTraveled, 0.05f);
            Assert.That(Vector2.Distance(wax.transform.position, new Vector2(1.5f, 0f)), Is.LessThan(0.05f), "back round the corner");
            Assert.AreEqual(1, wax.NextWayPoint, "walking the first leg again");
            Assert.AreEqual(WaxState.Walking, wax.State);
        }

        [UnityTest]
        public IEnumerator LanedWax_QueueInRowsAtTheWall()
        {
            WaxPath path = MakePath(null, Vector2.zero, new Vector2(4f, 0f));
            for (int i = 0; i < 5; i++)
            {
                Wax first = SpawnWax(MakeWaxDef(speed: 4f), path);
                first.SetLane(0.2f);
            }
            yield return Seconds(1.5f);

            Wax late = SpawnWax(MakeWaxDef(speed: 4f), path);
            late.SetLane(0.2f);
            yield return Until(() => late.State == WaxState.AttackingTheWall, 3f);

            Assert.AreEqual(WaxState.AttackingTheWall, late.State);
            Assert.AreEqual(3.6f, late.transform.position.x, 0.1f, "the sixth stops one row (0.4) before the wall");
        }

        private WaxDefinition MakeWaxDef(float maxHp = 100f, float speed = 1f, float wallDps = 1f)
            => WaxDef(maxHp, speed, wallDps);
    }
}
