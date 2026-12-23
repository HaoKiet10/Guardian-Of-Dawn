using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // Khiên cầu (I), opened after map 4 (AbilityUnlocks): every structure standing gets a sphere of light round it
    // for `seconds`, and while it lasts nothing hurts it: no storm bolt, beam or wax's throw (Structure.Shield).
    // It still fires as usual. Structures built after the call are not covered. Free; the limit is its cooldown,
    // which only runs in the day and carries over the night. A level gets one at load (Bootstrap) with its HUD
    // tile; each covered structure shows the sphere (ShieldBubble).
    public class TowerShield : PlayerAbility, IAbilityAim
    {
        public static readonly Color ShieldColor = new Color32(0x7c, 0xd4, 0xff, 0xff);

        [SerializeField, Min(0f)] private float cooldown = 180f;
        [SerializeField, Min(1f)] private float seconds = 60f;

        public static TowerShield Current { get; private set; }

        public override int Cost => 0;
        public override float Cooldown => this.cooldown;
        public override bool Busy => false;
        public override bool KeepsCooldownOverNight => true;
        public override string Unavailable => AbilityUnlocks.Locked(this.run, AbilityUnlocks.TowerShieldAfterMap);
        public override string NotNow => Covered().Count == 0 ? "Chưa có công trình nào để bọc khiên." : null;
        public float Seconds => this.seconds;

        public static event Action<TowerShield, IReadOnlyList<Structure>> Raised;

        public bool Aiming => false;
        public void Toggle() => Use();

        protected override void OnEnable()
        {
            Current = this;
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            if (Current == this) Current = null;
            base.OnDisable();
        }

        // Every structure that would get a sphere: all those not in ruins.
        public static List<Structure> Covered()
        {
            var covered = new List<Structure>();
            foreach (Structure structure in StructureRegistry.Structures)
            {
                if (structure != null && structure.isActiveAndEnabled && structure.State != StructureState.Rubble) covered.Add(structure);
            }
            return covered;
        }

        public bool Use()
        {
            List<Structure> covered = Covered();
            if (covered.Count == 0 || !Pay()) return false;
            foreach (Structure structure in covered)
            {
                structure.Shield(this.seconds);
                ShieldBubble.Show(structure);
            }
            Raised?.Invoke(this, covered);
            return true;
        }

        private void Update()
        {
            bool blocked = this.run != null && (this.run.IsPaused || this.run.IsOver);
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !blocked && keyboard.iKey.wasPressedThisFrame) Use();
        }

        // ---- one per level, added when a scene with a LevelRun loads ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AddToLevel();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddToLevel();

        private static void AddToLevel()
        {
            LevelRun level = FindAnyObjectByType<LevelRun>();
            if (level == null || FindAnyObjectByType<TowerShield>() != null) return;
            var go = new GameObject("TowerShield");
            go.SetActive(false);
            TowerShield shield = go.AddComponent<TowerShield>();
            shield.run = level;
            go.SetActive(true);

            UI.LevelHud hud = FindAnyObjectByType<UI.LevelHud>();
            if (hud != null && hud.GetComponentInChildren<UI.HudTowerShield>(true) == null)
            {
                var part = new GameObject("TowerShield", typeof(RectTransform));
                part.transform.SetParent(hud.transform, false);
                part.AddComponent<UI.HudTowerShield>();
            }
        }
    }
}
