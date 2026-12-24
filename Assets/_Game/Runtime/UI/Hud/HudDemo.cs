using System.Collections.Generic;
using GuardianOfDawn.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Demo mode's part of the HUD: the "DEMO" button beside the speed button (or the ` key) opens a short list of
    // shortcuts for the presenter, and a caption names each kind of wax the first time it walks in.
    // LevelHud adds it on a demo only, and it builds its own widgets like HudWaxIntro (the buttons are copies of
    // the pause menu's), so the HUD prefab is unchanged.
    public class HudDemo : HudPart
    {
        private static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color Plate = new Color32(0x07, 0x07, 0x0d, 0xd8);

        private const float CaptionSeconds = 5.5f;
        private const float ButtonWidth = 340f, ButtonHeight = 52f, Gap = 6f, Pad = 10f;
        private const int ResourceGift = 1000;

        private GameObject panel;
        private TMP_Text wallText;
        private Button breakButton;
        private Button cardsButton;
        private Button floodButton;
        private CanvasGroup caption;
        private TMP_Text captionName;
        private TMP_Text captionTrait;
        private float captionLeft;
        private LevelRun listening;
        private readonly HashSet<WaxDefinition> named = new HashSet<WaxDefinition>();

        public bool IsOpen => this.panel != null && this.panel.activeSelf;
        public string CaptionText => this.captionLeft > 0f ? this.captionName.text : "";

        private void Awake()
        {
            Build();
            this.listening = this.Run;
            this.listening.WaxSpawned += OnWaxSpawned;
            this.listening.PhaseChanged += OnPhaseChanged;
        }

        private void OnDestroy()
        {
            if (this.listening == null) return;
            this.listening.WaxSpawned -= OnWaxSpawned;
            this.listening.PhaseChanged -= OnPhaseChanged;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.backquoteKey.wasPressedThisFrame) Toggle();

            LevelRun run = this.Run;
            if (this.IsOpen)
            {
                SetText(this.wallText, run.Wall.Invincible ? "TƯỜNG BẤT TỬ: BẬT" : "TƯỜNG BẤT TỬ: TẮT");
                SetUsable(this.cardsButton, this.cardsButton.GetComponent<CanvasGroup>(), this.Night);
                SetUsable(this.floodButton, this.floodButton.GetComponent<CanvasGroup>(), run.IsIntroducing);
                SetUsable(this.breakButton, this.breakButton.GetComponent<CanvasGroup>(), this.Day);
            }

            if (this.captionLeft > 0f && !run.IsPaused) this.captionLeft -= Time.unscaledDeltaTime;
            UpdateBosses();
            this.caption.alpha = Mathf.Clamp01(this.captionLeft / 0.4f);
        }

        public void Toggle()
        {
            if (this.Run.IsOver || this.Hud.IsLeaving) return;
            SetActive(this.panel, !this.IsOpen);
        }

        private void ShowCards()
        {
            SetActive(this.panel, false);
            HudWaxIntro cards = this.Hud.GetComponentInChildren<HudWaxIntro>(true);
            if (cards != null) cards.ShowAll();
        }

        // Each kind is named once, as it is introduced.
        private void OnWaxSpawned(Wax wax)
        {
            if (wax.Definition.IsBoss)
            {
                wax.SkillShown += OnSkillShown;
                AddBossRow(wax);
            }
            // In the flood everything comes at once, so only the bosses are news.
            if ((!wax.Definition.IsBoss && !this.Run.IsIntroducing) || !this.named.Add(wax.Definition)) return;
            this.captionName.text = (wax.Definition.IsBoss ? "TRÙM · " : "") + wax.Definition.DisplayName.ToUpperInvariant();
            this.captionTrait.text = wax.Definition.IntroTrait;
            this.captionLeft = CaptionSeconds;
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            this.named.Clear();
            this.captionLeft = 0f;
            this.dimLeft = 0f;
            if (this.Run.IsOver) SetActive(this.panel, false);
        }

        // ---------- bosses ----------

        private const float CalloutSeconds = 2.2f;
        private const float RowHeight = 44f;
        // The rest wait for a free row, so the list never covers the map.
        private const int MaxRows = 5;

        private class BossRow
        {
            public Wax boss;
            public GameObject root;
            public RectTransform fill;
        }

        private class Callout
        {
            public Wax boss;
            public WaxSkill skill;
            public RectTransform root;
            public CanvasGroup group;
            public float left;
        }

        private readonly List<BossRow> rows = new List<BossRow>();
        private readonly List<Callout> callouts = new List<Callout>();
        private Image dim;
        private float dimLeft;
        private Camera view;

        // The skills the bosses have used on this map so far.
        public HashSet<WaxSkill> SkillsSeen { get; } = new HashSet<WaxSkill>();

        private void AddBossRow(Wax boss)
        {
            var row = new BossRow { boss = boss };
            Image plate = NewImage("Boss", this.transform, Plate);
            row.root = plate.gameObject;
            var corner = new Vector2(0f, 1f);
            TMP_Text name = NewText("Name", plate.transform, FindFont("BarlowCondensed-SemiBold"), 22f, TextLight);
            name.alignment = TextAlignmentOptions.Left;
            name.text = boss.Definition.DisplayName.ToUpperInvariant();
            Place(name.rectTransform, corner, new Vector2(10f, -2f), new Vector2(260f, 26f));
            Image back = NewImage("Back", plate.transform, new Color(0.25f, 0.2f, 0.28f, 1f));
            Place(back.rectTransform, corner, new Vector2(10f, -29f), new Vector2(260f, 8f));
            Image fill = NewImage("Fill", back.transform, new Color32(0xd9, 0x55, 0xe6, 0xff));
            row.fill = fill.rectTransform;
            row.fill.anchorMin = Vector2.zero;
            row.fill.offsetMin = row.fill.offsetMax = Vector2.zero;
            this.rows.Add(row);
        }

        private void UpdateBosses()
        {
            for (int i = this.rows.Count - 1; i >= 0; i--)
            {
                BossRow row = this.rows[i];
                if (row.boss != null && row.boss.State != WaxState.Dead) continue;
                Destroy(row.root);
                this.rows.RemoveAt(i);
            }
            for (int i = 0; i < this.rows.Count; i++)
            {
                BossRow row = this.rows[i];
                SetActive(row.root, i < MaxRows);
                Place((RectTransform)row.root.transform, new Vector2(0f, 1f), new Vector2(190f, -150f - i * (RowHeight + 4f)), new Vector2(280f, RowHeight));
                // Not started yet: full.
                float health = row.boss.State == WaxState.Walking && row.boss.Hp <= 0f ? 1f : row.boss.Hp / row.boss.MaxHp;
                row.fill.anchorMax = new Vector2(Mathf.Clamp01(health), 1f);
            }

            for (int i = this.callouts.Count - 1; i >= 0; i--)
            {
                Callout callout = this.callouts[i];
                callout.left -= Time.deltaTime;
                if (callout.left <= 0f || callout.boss == null || !Follow(callout))
                {
                    Destroy(callout.root.gameObject);
                    this.callouts.RemoveAt(i);
                }
            }

            if (this.dimLeft > 0f) this.dimLeft -= Time.deltaTime;
            float dark = 0.5f * Mathf.Clamp01(this.dimLeft / 0.6f);
            if (this.dim.color.a != dark) this.dim.color = new Color(0f, 0f, 0.03f, dark);
        }

        // Keeps the skill's name over the boss's head, the newest one lowest.
        private bool Follow(Callout callout)
        {
            if (this.view == null) this.view = Camera.main;
            if (this.view == null) return false;
            int above = 0;
            for (int i = this.callouts.IndexOf(callout) + 1; i < this.callouts.Count; i++)
            {
                if (this.callouts[i].boss == callout.boss) above++;
            }
            WaxVisual visual = callout.boss.GetComponent<WaxVisual>();
            float height = visual != null ? visual.BodyHeight : 1f;
            Vector3 screen = this.view.WorldToViewportPoint(callout.boss.transform.position + Vector3.up * (height + 0.35f + above * 0.45f));
            Rect area = ((RectTransform)this.transform).rect;
            // Kept on the screen, below the top bar and right of the boss list.
            float half = callout.root.sizeDelta.x * 0.5f;
            callout.root.anchoredPosition = new Vector2(
                Mathf.Clamp(screen.x * area.width, 350f + half, area.width - half - 10f),
                Mathf.Clamp(screen.y * area.height, 170f, area.height - 220f));
            callout.group.alpha = Mathf.Clamp01(callout.left / 0.4f);
            float pop = 1f + 0.5f * Mathf.Clamp01((callout.left - (CalloutSeconds - 0.18f)) / 0.18f);
            callout.root.localScale = new Vector3(pop, pop, 1f);
            return true;
        }

        private void OnSkillShown(Wax boss, WaxSkill skill)
        {
            this.SkillsSeen.Add(skill);
            string name = WaxSkills.NameOf(skill);
            if (name.Length == 0) return;
            if (skill == WaxSkill.LastHeart) this.dimLeft = 3f;
            Callout same = this.callouts.Find(c => c.boss == boss && c.skill == skill);
            if (same != null)
            {
                same.left = Mathf.Max(same.left, CalloutSeconds * 0.8f);
                return;
            }
            Image plate = NewImage("Skill", this.transform, new Color32(0x0c, 0x05, 0x0c, 0xe6));
            TMP_Text label = NewText("Name", plate.transform, FindFont("BigShoulders"), 40f, new Color32(0xff, 0xd2, 0x5a, 0xff));
            label.text = name.ToUpperInvariant();
            // Under the buttons and the panel.
            plate.transform.SetSiblingIndex(1);
            RectTransform rect = plate.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(label.GetPreferredValues(label.text).x + 32f, 46f);
            Place(label.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, rect.sizeDelta);
            this.callouts.Add(new Callout { boss = boss, skill = skill, root = rect, group = plate.gameObject.AddComponent<CanvasGroup>(), left = CalloutSeconds });
        }

        // ---------- widgets ----------

        private void Build()
        {
            var root = (RectTransform)this.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            // Under the pause menu, the end screen and the fade.
            HudPauseMenu pause = this.Hud.GetComponentInChildren<HudPauseMenu>(true);
            if (pause != null && pause.transform.parent == this.transform.parent) this.transform.SetSiblingIndex(pause.transform.GetSiblingIndex());
            Transform resume = pause != null ? pause.transform.Find("Panel/Box/ResumeButton") : null;
            Button template = resume != null ? resume.GetComponent<Button>() : null;

            // The sky darkens while Khối Sáp Vạn Người's last heart opens.
            this.dim = NewImage("Dim", this.transform, Color.clear);
            this.dim.rectTransform.anchorMin = Vector2.zero;
            this.dim.rectTransform.anchorMax = Vector2.one;
            this.dim.rectTransform.offsetMin = this.dim.rectTransform.offsetMax = Vector2.zero;

            var topRight = new Vector2(1f, 1f);
            Place((RectTransform)MakeButton(template, this.transform, "DemoButton", "DEMO", Toggle).transform, topRight, new Vector2(-252f, -28f), new Vector2(150f, 56f));

            Image plate = NewImage("Panel", this.transform, Plate);
            plate.raycastTarget = true;
            this.panel = plate.gameObject;
            this.breakButton = MakeButton(template, plate.transform, "BreakButton", "LÀM VỠ 1 THÁP", () => this.Run.BreakTower());
            this.cardsButton = MakeButton(template, plate.transform, "CardsButton", "THẺ GIỚI THIỆU QUÁI", ShowCards);
            this.floodButton = MakeButton(template, plate.transform, "FloodButton", "CHO TRÀN RA NGAY", () => this.Run.FloodNow());
            var buttons = new List<Button>
            {
                this.cardsButton,
                this.floodButton,
                MakeButton(template, plate.transform, "RestartButton", "CHẠY LẠI TỪ ĐẦU", () => this.Hud.Restart()),
                MakeButton(template, plate.transform, "WinButton", "THẮNG NGAY", () => this.Run.WinNow()),
                MakeButton(template, plate.transform, "ResourcesButton", "+" + ResourceGift + " TÀI NGUYÊN", () => this.Run.AddResources(ResourceGift)),
            };
            Button wall = MakeButton(template, plate.transform, "WallButton", "TƯỜNG BẤT TỬ: BẬT", () => this.Run.Wall.Invincible = !this.Run.Wall.Invincible);
            this.wallText = wall.GetComponentInChildren<TMP_Text>(true);
            buttons.Add(wall);
            buttons.Add(this.breakButton);
            Place(plate.rectTransform, topRight, new Vector2(-190f, -96f), new Vector2(ButtonWidth + 2f * Pad, buttons.Count * (ButtonHeight + Gap) - Gap + 2f * Pad));
            for (int i = 0; i < buttons.Count; i++)
            {
                Place((RectTransform)buttons[i].transform, topRight, new Vector2(-Pad, -Pad - i * (ButtonHeight + Gap)), new Vector2(ButtonWidth, ButtonHeight));
            }
            this.panel.SetActive(false);

            // The caption: bottom centre, between the squad cards and the ability tiles, off the fight.
            var top = new Vector2(0.5f, 1f);
            Image strip = NewImage("Caption", this.transform, Plate);
            Place(strip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(900f, 112f));
            this.caption = strip.gameObject.AddComponent<CanvasGroup>();
            this.caption.alpha = 0f;
            this.caption.blocksRaycasts = false;
            this.captionName = NewText("Name", strip.transform, FindFont("BigShoulders"), 42f, Amber);
            Place(this.captionName.rectTransform, top, new Vector2(0f, -6f), new Vector2(860f, 50f));
            this.captionTrait = NewText("Trait", strip.transform, FindFont("BarlowCondensed-Medium"), 24f, TextLight);
            this.captionTrait.enableAutoSizing = true;
            this.captionTrait.fontSizeMin = 16f;
            this.captionTrait.fontSizeMax = 24f;
            this.captionTrait.textWrappingMode = TextWrappingModes.Normal;
            Place(this.captionTrait.rectTransform, top, new Vector2(0f, -56f), new Vector2(860f, 52f));
        }

        // A copy of the pause menu's button, or a plain one if the HUD has no pause menu.
        private Button MakeButton(Button template, Transform parent, string name, string label, UnityEngine.Events.UnityAction action)
        {
            Button button;
            if (template != null)
            {
                button = Instantiate(template, parent);
                button.gameObject.SetActive(true);
            }
            else
            {
                Image back = NewImage(name, parent, new Color(0.2f, 0.2f, 0.26f, 0.95f));
                back.raycastTarget = true;
                button = back.gameObject.AddComponent<Button>();
                TMP_Text text = NewText("Label", back.transform, FindFont("BarlowCondensed-SemiBold"), 26f, TextLight);
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.sizeDelta = Vector2.zero;
            }
            button.name = name;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
            if (button.GetComponent<ButtonSound>() == null) button.gameObject.AddComponent<ButtonSound>();
            if (button.GetComponent<CanvasGroup>() == null) button.gameObject.AddComponent<CanvasGroup>();
            TMP_Text shown = button.GetComponentInChildren<TMP_Text>(true);
            if (shown != null)
            {
                shown.text = label;
                shown.enableAutoSizing = true;
                shown.fontSizeMin = 16f;
                shown.fontSizeMax = 26f;
                shown.textWrappingMode = TextWrappingModes.NoWrap;
            }
            return button;
        }

        private TMP_FontAsset FindFont(string part)
        {
            TMP_FontAsset any = null;
            foreach (TMP_Text text in this.Hud.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font == null) continue;
                if (any == null) any = text.font;
                if (text.font.name.Contains(part)) return text.font;
            }
            return any;
        }

        // Anchored and pivoted on the same point.
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var label = go.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }
    }
}
