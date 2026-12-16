using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    public class AirstrikeTests : GameplayTestBase
    {
        // Three bombs 1 unit apart, 0.4 blast radius, 10 damage, a fast plane: bombs at -1, 0 and +1 along the line.
        private Airstrike MakeStrike()
        {
            var go = Track(new GameObject("Airstrike"));
            Airstrike strike = go.AddComponent<Airstrike>();
            SetField(strike, "bombCount", 3);
            SetField(strike, "bombSpacing", 1f);
            SetField(strike, "bombRadius", 0.4f);
            SetField(strike, "bombDamage", 10f);
            SetField(strike, "fallSeconds", 0.3f);
            SetField(strike, "planeSpeed", 100f);
            SetField(strike, "approachDistance", 2f);
            SetField(strike, "cooldown", 60f);
            return strike;
        }

        [UnityTest]
        public IEnumerator Airstrike_BombsTheStripAlongTheFlightLine()
        {
            WaxDefinition def = WaxDef(maxHp: 100f);
            Wax onEnd = Park(def, new Vector2(1f, 0f));
            Wax nearStart = Park(def, new Vector2(-1f, 0.3f));
            Wax between = Park(def, new Vector2(0.5f, 0f));
            Wax offLine = Park(def, new Vector2(0f, 1f));
            yield return null;

            Airstrike strike = MakeStrike();
            Assert.IsTrue(strike.Call(Vector2.zero, Vector2.right));

            // The plane passes in a few frames, but the bombs are still falling.
            yield return Seconds(0.1f);
            Assert.AreEqual(100f, onEnd.Hp, 0.001f, "bombs hurt nobody before they land");

            yield return Until(() => !strike.InFlight, 3f);
            Assert.AreEqual(90f, onEnd.Hp, 0.001f);
            Assert.AreEqual(90f, nearStart.Hp, 0.001f);
            Assert.AreEqual(100f, between.Hp, 0.001f, "between two blasts");
            Assert.AreEqual(100f, offLine.Hp, 0.001f, "beside the strip");
        }

        [UnityTest]
        public IEnumerator Airstrike_FliesTheDraggedDirection()
        {
            WaxDefinition def = WaxDef(maxHp: 100f);
            Wax up = Park(def, new Vector2(3f, 1f));
            Wax right = Park(def, new Vector2(4f, 0f));
            yield return null;

            Airstrike strike = MakeStrike();
            Assert.IsTrue(strike.Call(new Vector2(3f, 0f), Vector2.up));
            yield return Until(() => !strike.InFlight, 3f);

            Assert.AreEqual(90f, up.Hp, 0.001f, "on the strip, which runs up the map");
            Assert.AreEqual(100f, right.Hp, 0.001f);
        }

        [UnityTest]
        public IEnumerator Airstrike_WaitsForItsCooldown()
        {
            Airstrike strike = MakeStrike();
            yield return null;

            Assert.IsTrue(strike.IsReady);
            Assert.IsTrue(strike.Call(Vector2.zero, Vector2.right));
            Assert.IsFalse(strike.Call(Vector2.zero, Vector2.right), "a second plane while the first is out");
            yield return Until(() => !strike.InFlight, 3f);

            Assert.IsFalse(strike.IsReady);
            Assert.IsFalse(strike.Call(Vector2.zero, Vector2.right), "still recharging");
            Assert.Greater(strike.CooldownLeft, 50f);
        }
    }
}
