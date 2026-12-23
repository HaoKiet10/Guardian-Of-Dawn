using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // Hồi máu toàn quân (U), opened after map 3 (AbilityUnlocks): every squad on the field gets its full health
    // back at once, and a new soldier for each one that fell (Squad.Heal). A squad wiped out is past help. Free; the
    // limit is its cooldown, which only runs in the day and carries over the night. Nothing to heal = not used.
    // A level gets one at load (Bootstrap) with its visual and HUD tile, so no scene needs a rebuild.
    public class MassHeal : PlayerAbility, IAbilityAim
    {
        public static readonly Color HealColor = new Color32(0x6d, 0xf0, 0x8a, 0xff);

        [SerializeField, Min(0f)] private float cooldown = 180f;

        public static MassHeal Current { get; private set; }

        public override int Cost => 0;
        public override float Cooldown => this.cooldown;
        public override bool Busy => false;
        public override bool KeepsCooldownOverNight => true;
        public override string Unavailable => AbilityUnlocks.Locked(this.run, AbilityUnlocks.MassHealAfterMap);
        public override string NotNow => Hurt().Count == 0 ? "Chưa có đội lính nào mất máu." : null;

        // Healed squads, after their health is back.
        public static event Action<MassHeal, IReadOnlyList<Squad>> Healed;

        // It is used at once: there is nothing to aim.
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

        // The squads on the field that a heal would help.
        public static List<Squad> Hurt()
        {
            var hurt = new List<Squad>();
            foreach (Squad squad in Squad.All)
            {
                if (squad == null || !squad.isActiveAndEnabled || squad.IsWiped) continue;
                if (squad.Hp < squad.MaxHp - 0.01f) hurt.Add(squad);
            }
            return hurt;
        }

        public bool Use()
        {
            List<Squad> hurt = Hurt();
            if (hurt.Count == 0 || !Pay()) return false;
            foreach (Squad squad in hurt) squad.Heal();
            Healed?.Invoke(this, hurt);
            return true;
        }

        private void Update()
        {
            bool blocked = this.run != null && (this.run.IsPaused || this.run.IsOver);
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !blocked && keyboard.uKey.wasPressedThisFrame) Use();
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
            if (level == null || FindAnyObjectByType<MassHeal>() != null) return;
            var go = new GameObject("MassHeal");
            go.SetActive(false);
            MassHeal heal = go.AddComponent<MassHeal>();
            heal.run = level;
            go.SetActive(true);

            UI.LevelHud hud = FindAnyObjectByType<UI.LevelHud>();
            if (hud != null && hud.GetComponentInChildren<UI.HudMassHeal>(true) == null)
            {
                var part = new GameObject("MassHeal", typeof(RectTransform));
                part.transform.SetParent(hud.transform, false);
                part.AddComponent<UI.HudMassHeal>();
            }
        }
    }
}
