using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    public class DroneStrikeTests : GameplayTestBase
    {
        // A fast flight of 4 drones on up to 3 wax, a 2 s hold with a jolt every second taking 4% of max health,
        // no minimum, no blast.
        private DroneStrike MakeDrone(float latchSeconds = 2f, float blastDamage = 0f, int drones = 4, int targets = 3)
        {
            var go = Track(new GameObject("DroneStrike"));
            DroneStrike drone = go.AddComponent<DroneStrike>();
            SetField(drone, "droneCount", drones);
            SetField(drone, "targetCount", targets);
            SetField(drone, "flySpeed", 200f);
            SetField(drone, "latchSeconds", latchSeconds);
            SetField(drone, "tickSeconds", 1f);
            SetField(drone, "percentPerTick", 0.04f);
            SetField(drone, "minTickDamage", 0f);
            SetField(drone, "blastDamage", blastDamage);
            SetField(drone, "blastRadius", 0.3f);
            SetField(drone, "retargetRange", 2f);
            return drone;
        }

        private static bool AllLatched(DroneStrike drone) => drone.Drones.All(d => d.state == DroneStrike.Phase.Latched);

        [UnityTest]
        public IEnumerator Call_SendsFourDronesAtTheThreeStrongestStrongestGettingTwo()
        {
            Wax weakest = Park(WaxDef(maxHp: 50f), new Vector2(-0.6f, 0.3f));
            Wax third = Park(WaxDef(maxHp: 100f), new Vector2(-0.6f, 0f));
            Wax second = Park(WaxDef(maxHp: 500f), new Vector2(0f, 0f));
            Wax strongest = Park(WaxDef(maxHp: 1000f), new Vector2(0.6f, 0f));
            yield return null;
            DroneStrike drone = MakeDrone();

            Assert.IsTrue(drone.Call(Vector2.zero));
            Assert.AreEqual(4, drone.Drones.Count);
            Assert.AreEqual(2, drone.Drones.Count(d => d.target == strongest));
            Assert.AreEqual(1, drone.Drones.Count(d => d.target == second));
            Assert.AreEqual(1, drone.Drones.Count(d => d.target == third));
            yield return Until(() => AllLatched(drone), 2f);
            yield return Seconds(1.1f);

            Assert.AreEqual(920f, strongest.Hp, 0.01f, "two drones: 2 x 4% of 1000");
            Assert.AreEqual(480f, second.Hp, 0.01f);
            Assert.AreEqual(96f, third.Hp, 0.01f);
            Assert.AreEqual(50f, weakest.Hp, 0.001f, "fourth strongest: no drone");
            Assert.Less(strongest.SpeedMultiplier, 1f, "held wax walk slowed");
        }

        [UnityTest]
        public IEnumerator Call_WithOneWaxInTheZoneSendsTheWholeFlightAtIt()
        {
            Wax only = Park(WaxDef(maxHp: 1000f), Vector2.zero);
            yield return null;
            DroneStrike drone = MakeDrone();

            drone.Call(Vector2.zero);
            yield return Until(() => AllLatched(drone), 2f);
            yield return Seconds(1.1f);

            Assert.IsTrue(drone.Drones.All(d => d.target == only));
            Assert.AreEqual(840f, only.Hp, 0.01f, "four drones: 4 x 4% of 1000");
        }

        [UnityTest]
        public IEnumerator Call_WithNoWaxInTheZoneFailsAndCostsNothing()
        {
            Park(WaxDef(), new Vector2(10f, 10f));
            yield return null;
            DroneStrike drone = MakeDrone();

            bool called = drone.Call(Vector2.zero);

            Assert.IsFalse(called);
            Assert.IsFalse(drone.Active);
            Assert.IsTrue(drone.IsReady);
        }

        [UnityTest]
        public IEnumerator TargetDies_ItsDroneJumpsToTheStrongestWaxNearby()
        {
            Wax first = Park(WaxDef(maxHp: 500f), new Vector2(0f, 0f));
            Wax near = Park(WaxDef(maxHp: 200f), new Vector2(1f, 0f));
            Park(WaxDef(maxHp: 900f), new Vector2(8f, 0f));
            yield return null;
            DroneStrike drone = MakeDrone(latchSeconds: 10f, drones: 1, targets: 1);
            drone.Call(Vector2.zero);
            yield return Until(() => AllLatched(drone), 2f);

            first.TakeHit(new Hit(10000f, DamageType.Bullet, Vector2.down));
            yield return null;
            yield return null;

            Assert.AreSame(near, drone.Drones[0].target, "the strong wax far away is out of reach");
            Assert.IsTrue(drone.Active);
        }

        [UnityTest]
        public IEnumerator HoldEnds_EachDronesChargeBlastsTheWaxAround()
        {
            Wax target = Park(WaxDef(maxHp: 1000f), new Vector2(0f, 0f));
            Wax beside = Park(WaxDef(maxHp: 100f), new Vector2(3f, 0f));
            Wax away = Park(WaxDef(maxHp: 100f), new Vector2(3f, 2f));
            yield return null;
            DroneStrike drone = MakeDrone(latchSeconds: 0.5f, blastDamage: 10f, drones: 1, targets: 1);

            drone.Call(Vector2.zero);
            yield return Until(() => !drone.Active, 3f);

            Assert.AreEqual(990f, target.Hp, 0.01f, "no jolt in half a second, then the blast");
            Assert.AreEqual(100f, beside.Hp, 0.001f, "out of the blast");
            Assert.AreEqual(100f, away.Hp, 0.001f);
            Assert.IsNull(drone.Drones[0].target);
        }
    }
}
