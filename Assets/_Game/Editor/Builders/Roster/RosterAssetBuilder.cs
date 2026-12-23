using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // Creates the data assets and placeholder prefabs for the full roster (GDD 4.6): 11 structures,
    // 10 wax types, 5 bosses and the 7 wax traits. It only creates what is missing, so assets you
    // already made or tuned by hand are never touched. Numbers are starting values for balancing.
    // A structure whose upgrade list is empty also gets starting values for tier 1 and tier 2.
    // Squads: the Warden and Hunter definitions and a squad prefab for each.
    //
    // Run from the menu: Guardian Of Dawn > Create Missing Roster Assets
    // or in batch mode: -executeMethod GuardianOfDawn.Editor.RosterAssetBuilder.CreateMissing
    public static class RosterAssetBuilder
    {
        private const string StructureFolder = "Assets/_Game/Data/Structures";
        private const string WaxFolder = "Assets/_Game/Data/Wax";
        private const string TraitFolder = "Assets/_Game/Data/WaxTraits";
        private const string SquadFolder = "Assets/_Game/Data/Squads";
        private const string PrefabFolder = "Assets/_Game/Prefabs/Structures";
        private const string SquadPrefabFolder = "Assets/_Game/Prefabs/Squads";
        // Stand-in art for a new structure until LevelArtBuilder gives it its tower sprites.
        private const string PlaceholderSpritePath = "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Triangle.png";

        [MenuItem("Guardian Of Dawn/Create Missing Roster Assets")]
        public static void CreateMissing()
        {
            EnsureFolder(StructureFolder);
            EnsureFolder(WaxFolder);
            EnsureFolder(TraitFolder);
            EnsureFolder(SquadFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(SquadPrefabFolder);

            CreateStructures();
            CreateWax();
            CreateSquads();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("RosterAssetBuilder: done");
        }

        // ── Structures ──

        private static void CreateStructures()
        {
            // name, range, TBA, damage, damage type, action, prefab color
            Structure("Machine Gun", 5f, 0.2f, 2.4f, DamageType.Bullet, typeof(SingleShot), new Color(0.3f, 0.5f, 1f));
            Structure("Flame Thrower", 2.5f, 4f, 2.4f, DamageType.Fire, typeof(ConeSpray), new Color(1f, 0.5f, 0f));
            Structure("Mortar", 6f, 2f, 4.8f, DamageType.Explosive, typeof(SplashShell), new Color(0.45f, 0.45f, 0.45f));
            Structure("Fortifier", 2f, 1f, 0f, DamageType.Bullet, typeof(WallFortify), new Color(0.9f, 0.8f, 0.5f));
            Structure("Chain Tesla", 4f, 1.5f, 4.8f, DamageType.Electric, typeof(ChainLightning), new Color(0.6f, 0.8f, 1f));
            Structure("Sun Rod", 2.5f, 1f, 0f, DamageType.Bullet, typeof(LightningRod), new Color(1f, 0.95f, 0.4f));
            Structure("Net Launcher", 4f, 3f, 0f, DamageType.Bullet, typeof(NetLauncher), new Color(0.2f, 0.9f, 0.9f));
            Structure("Cryo Aura", 3f, 0.25f, 0f, DamageType.Bullet, typeof(CryoAura), new Color(0.7f, 0.95f, 1f));
            Structure("Solvent Sprayer", 4.5f, 3f, 0.6f, DamageType.Solvent, typeof(SolventSprayer), new Color(0.6f, 1f, 0.3f));
            Structure("Heat Decoy", 3f, 7f, 0f, DamageType.Bullet, typeof(HeatLure), new Color(1f, 0.3f, 0.2f));
            Structure("Piercing Cannon", 6f, 4f, 1.2f, DamageType.Piercing, typeof(PiercingShot), new Color(0.75f, 0.75f, 0.85f));
        }

        private static void Structure(string name, float range, float tba, float damage, DamageType type,
                                      System.Type action, Color color)
        {
            string assetPath = $"{StructureFolder}/{name}.asset";
            StructureDefinition definition = AssetDatabase.LoadAssetAtPath<StructureDefinition>(assetPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<StructureDefinition>();
                var so = new SerializedObject(definition);
                so.FindProperty("displayName").stringValue = name;
                so.FindProperty("range").floatValue = range;
                so.FindProperty("tba").floatValue = tba;
                so.FindProperty("damage").floatValue = damage;
                so.FindProperty("damageType").enumValueIndex = (int)type;
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(definition, assetPath);
                Debug.Log($"RosterAssetBuilder: created {assetPath}");
            }
            FillUpgradesIfEmpty(definition, assetPath);

            string prefabPath = $"{PrefabFolder}/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return;

            var root = new GameObject(name);
            var art = new GameObject("Sprite");
            art.transform.SetParent(root.transform, false);
            var sprite = art.AddComponent<SpriteRenderer>();
            sprite.sprite = PlaceholderSprite();
            sprite.color = color;

            var structure = root.AddComponent<Structure>();
            root.AddComponent(action);
            var structureSo = new SerializedObject(structure);
            structureSo.FindProperty("definition").objectReferenceValue = definition;
            structureSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"RosterAssetBuilder: created {prefabPath}");
        }

        // Starting values only: tune them in the Inspector after playtesting.
        // Tier 1: damage x1.5, range +0.5, 10% faster.  Tier 2: damage x2.2, range +1, 20% faster.
        // Cost: 75% then 125% of the build cost.
        private static readonly (float damage, float range, float tba, float cost)[] UpgradeSteps =
        {
            (1.5f, 0.5f, 0.9f, 0.75f),
            (2.2f, 1f, 0.8f, 1.25f),
        };

        private static void FillUpgradesIfEmpty(StructureDefinition definition, string assetPath)
        {
            var so = new SerializedObject(definition);
            SerializedProperty upgrades = so.FindProperty("upgrades");
            if (upgrades.arraySize > 0) return;

            upgrades.arraySize = UpgradeSteps.Length;
            for (int i = 0; i < UpgradeSteps.Length; i++)
            {
                var step = UpgradeSteps[i];
                SerializedProperty tier = upgrades.GetArrayElementAtIndex(i);
                tier.FindPropertyRelative("cost").intValue = Mathf.RoundToInt(definition.BuildCost * step.cost);
                tier.FindPropertyRelative("range").floatValue = definition.Range + step.range;
                tier.FindPropertyRelative("tba").floatValue = definition.TBA * step.tba;
                tier.FindPropertyRelative("damage").floatValue = definition.Damage * step.damage;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            Debug.Log($"RosterAssetBuilder: added tier 1 and tier 2 to {assetPath}");
        }

        private static Sprite PlaceholderSprite()
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(PlaceholderSpritePath);
        }

        // ── Wax and traits ──

        private static void CreateWax()
        {
            WaxDefinition shard = Wax("Shard Wax", "Sáp vụn", 3f, 2.2f, 0.3f, 5, false);

            WaxTrait frontShell = Trait<FrontShell>("Front Shell");
            WaxTrait mirror = Trait<Mirror>("Mirror");
            WaxTrait healAura = Trait<HealAura>("Heal Aura");
            WaxTrait selfRegen = Trait<SelfRegen>("Self Regen");
            WaxTrait rally = Trait<Rally>("Rally");
            WaxTrait convergence = Trait<Convergence>("Convergence");
            WaxTrait splitOnDeath = Trait<SplitOnDeath>("Split On Death", so =>
            {
                so.FindProperty("spawnDefinition").objectReferenceValue = shard;
            });

            // Evolution tiers (map N introduces tier N)
            Wax("Standard Wax", "Dị Thể Sáp tiêu chuẩn", 30f, 2f, 1f, 10, false);
            Wax("Tiger Wax", "Dị Thể Sáp hổ", 18f, 4f, 1f, 8, false);
            Wax("Healer Wax", "Dị Thể Sáp hồi phục", 45f, 1.6f, 1.5f, 13, false, healAura);
            Wax("Lens Wax", "Dị Thể Sáp thấu kính", 53f, 1.8f, 1.5f, 14, false, convergence);
            Wax("Ultimate Wax", "Dị Thể Sáp tối thượng", 225f, 0.8f, 4f, 15, true, selfRegen);

            // Variants (one per map)
            Wax("Shell Wax", "Sáp vỏ cua", 38f, 1.2f, 1f, 11, false, frontShell);
            Wax("Spore Wax", "Sáp bào tử", 30f, 1.6f, 1f, 10, false, splitOnDeath);
            Wax("Mirror Wax", "Sáp gương", 45f, 1.8f, 1.5f, 13, false, mirror);
            Wax("Rally Wax", "Sáp kích động", 23f, 3.5f, 1f, 9, false, rally);

            // Bosses: Dị Thể Sáp nguồn, a large version of each map's new tier. The map 3 boss never stops
            // moving (GDD: "Trùm luôn di chuyển, không đứng yên"), so it regenerates instead of using the healing aura.
            Wax("Primordial Wax", "Sáp Nguyên Thủy", 900f, 0.9f, 5f, 60, true);
            Wax("Alpha Tiger Wax", "Hổ Sáp Đầu Đàn", 560f, 2.5f, 5f, 50, true);
            Wax("Mother Tree Wax", "Cây Sáp Mẹ", 1120f, 0.9f, 6f, 70, true, selfRegen);
            Wax("Prism Wax", "Lăng Kính Sống", 825f, 1f, 6f, 80, true, convergence);
            Wax("Myriad Wax", "Khối Sáp Vạn Người", 1800f, 0.6f, 8f, 100, true, selfRegen);
        }

        private static WaxDefinition Wax(string fileName, string displayName, float maxHp, float speed, float wallDps,
                                         int drop, bool isLarge, params WaxTrait[] traits)
        {
            string path = $"{WaxFolder}/{fileName}.asset";
            WaxDefinition existing = AssetDatabase.LoadAssetAtPath<WaxDefinition>(path);
            if (existing != null) return existing;

            WaxDefinition definition = ScriptableObject.CreateInstance<WaxDefinition>();
            var so = new SerializedObject(definition);
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("maxHp").floatValue = maxHp;
            so.FindProperty("speed").floatValue = speed;
            so.FindProperty("wallDamagePerSecond").floatValue = wallDps;
            so.FindProperty("resourceDrop").intValue = drop;
            so.FindProperty("isLarge").boolValue = isLarge;
            SerializedProperty traitList = so.FindProperty("traits");
            traitList.arraySize = traits.Length;
            for (int i = 0; i < traits.Length; i++)
            {
                traitList.GetArrayElementAtIndex(i).objectReferenceValue = traits[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(definition, path);
            Debug.Log($"RosterAssetBuilder: created {path}");
            return definition;
        }

        private static WaxTrait Trait<T>(string fileName, System.Action<SerializedObject> setup = null) where T : WaxTrait
        {
            string path = $"{TraitFolder}/{fileName}.asset";
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            T trait = ScriptableObject.CreateInstance<T>();
            if (setup != null)
            {
                var so = new SerializedObject(trait);
                setup(so);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.CreateAsset(trait, path);
            Debug.Log($"RosterAssetBuilder: created {path}");
            return trait;
        }

        // ── Squads ──

        private static void CreateSquads()
        {
            // name, members, squad HP (shared; a soldier falls per third lost), range, TBA, damage,
            // pose sheet prefix, skill sheet
            // Warden holds the wall: tougher, weaker shots. Hunter: highest single-target damage (GDD 4.6).
            Squad("Warden", "Lính trấn thủ", 3, 120f, 3f, 0.6f, 3f, "Assets/Art/Squads/Warden/squad_warden_", "skill_hold");
            Squad("Hunter", "Thợ săn", 3, 90f, 3.5f, 0.8f, 8f, "Assets/Art/Squads/Hunter/squad_hunter_", "skill_execute");
            // Engineer is support: repairs and rebuilds; her pistol is only a weak sidearm (GDD 4.6).
            Squad("Engineer", "Công binh", 3, 75f, 2.5f, 1f, 2f, "Assets/Art/Squads/Engineer/squad_engineer_", "skill_build");

            // No squads at the campaign's start: each type is unlocked by research (GDD 4.6).
            SquadResearch("Warden", ResearchState.LightSurvival);
            SquadResearch("Hunter", ResearchState.HunterTraining);
            SquadResearch("Engineer", ResearchState.EngineerTraining);

            // Rank XP by role (GDD 4.9): XP for rank 2 and 3, XP per kill, per wave survived, bonus if nobody fell.
            // A Hunter reaches rank 2 after ~15 kills; a Warden after 2 waves (sooner if nobody falls).
            SquadRank("Warden", new[] { 10, 30 }, 0, 5, 3);
            SquadRank("Hunter", new[] { 15, 40 }, 1, 0, 0);
            // Engineer earns from repairs, which are not in yet.
            SquadRank("Engineer", new[] { 10, 30 }, 0, 0, 0);
        }

        private static void SquadResearch(string fileName, string research)
        {
            var definition = AssetDatabase.LoadAssetAtPath<SquadDefinition>($"{SquadFolder}/{fileName}.asset");
            if (definition == null) return;
            var so = new SerializedObject(definition);
            so.FindProperty("research").stringValue = research;
            if (so.ApplyModifiedPropertiesWithoutUndo()) EditorUtility.SetDirty(definition);
        }

        private static void SquadRank(string fileName, int[] rankXp, int perKill, int perWave, int flawless)
        {
            var definition = AssetDatabase.LoadAssetAtPath<SquadDefinition>($"{SquadFolder}/{fileName}.asset");
            if (definition == null) return;
            var so = new SerializedObject(definition);
            SerializedProperty xp = so.FindProperty("rankXp");
            xp.arraySize = rankXp.Length;
            for (int i = 0; i < rankXp.Length; i++) xp.GetArrayElementAtIndex(i).intValue = rankXp[i];
            so.FindProperty("xpPerKill").intValue = perKill;
            so.FindProperty("xpPerWave").intValue = perWave;
            so.FindProperty("xpFlawlessWave").intValue = flawless;
            if (so.ApplyModifiedPropertiesWithoutUndo()) EditorUtility.SetDirty(definition);
        }

        private const string MuzzleFlashSheet = "Assets/Art/VFX/Shared/vfx_hit_flash.png";

        // The S, E and N sprites of one pose sheet (rows 0, 1, 2).
        private static Sprite[] PoseRow(string sheet)
        {
            Sprite[] all = AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().ToArray();
            return Enumerable.Range(0, 3).Select(r => all.FirstOrDefault(s => s.name.EndsWith($"_r{r}_c0"))).ToArray();
        }

        // The frames of one walk loop sheet (a single row, _r0_c0 .. _r0_cN), in order; empty if missing.
        public static Sprite[] WalkLoop(string sheet)
        {
            return AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>()
                .Where(s => s.name.Contains("_r0_c"))
                .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf("_c") + 2)))
                .ToArray();
        }

        private static void SetPoseRow(SerializedObject so, string field, Sprite[] sprites)
        {
            SerializedProperty prop = so.FindProperty("poses." + field);
            prop.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static void Squad(string fileName, string displayName, int members, float hp, float range, float tba,
                                  float damage, string sheetPrefix, string skillSheet)
        {
            string spriteSheet = sheetPrefix + "idle.png";
            string assetPath = $"{SquadFolder}/{fileName}.asset";
            SquadDefinition definition = AssetDatabase.LoadAssetAtPath<SquadDefinition>(assetPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<SquadDefinition>();
                var so = new SerializedObject(definition);
                so.FindProperty("displayName").stringValue = displayName;
                so.FindProperty("memberCount").intValue = members;
                so.FindProperty("maxHp").floatValue = hp;
                so.FindProperty("range").floatValue = range;
                so.FindProperty("tba").floatValue = tba;
                so.FindProperty("damage").floatValue = damage;
                // First frame of the idle sheet, facing the camera (row 0 = S).
                so.FindProperty("sprite").objectReferenceValue = AssetDatabase.LoadAllAssetsAtPath(spriteSheet)
                    .OfType<Sprite>()
                    .FirstOrDefault(s => s.name.EndsWith("_r0_c0"));
                SetPoseRow(so, "idle", PoseRow(spriteSheet));
                SetPoseRow(so, "fire", PoseRow(sheetPrefix + "fire.png"));
                SetPoseRow(so, "skill", PoseRow(sheetPrefix + skillSheet + ".png"));
                SetPoseRow(so, "walkS", WalkLoop(sheetPrefix + "walk_s.png"));
                SetPoseRow(so, "walkE", WalkLoop(sheetPrefix + "walk_e.png"));
                SetPoseRow(so, "walkN", WalkLoop(sheetPrefix + "walk_n.png"));
                so.FindProperty("muzzleFlash").objectReferenceValue = AssetDatabase.LoadAllAssetsAtPath(MuzzleFlashSheet)
                    .OfType<Sprite>().FirstOrDefault(s => s.name.EndsWith("_c0"));
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(definition, assetPath);
                Debug.Log($"RosterAssetBuilder: created {assetPath}");
            }

            string prefabPath = $"{SquadPrefabFolder}/{fileName} Squad.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                var root = new GameObject($"{fileName} Squad");
                var squad = root.AddComponent<Squad>();
                var squadSo = new SerializedObject(squad);
                squadSo.FindProperty("definition").objectReferenceValue = definition;
                squadSo.ApplyModifiedPropertiesWithoutUndo();

                prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
                Debug.Log($"RosterAssetBuilder: created {prefabPath}");
            }

            // Squads spawn their soldiers from the shared Soldier prefab.
            var existing = new SerializedObject(prefab.GetComponent<Squad>());
            SerializedProperty soldier = existing.FindProperty("soldierPrefab");
            if (soldier.objectReferenceValue == null)
            {
                soldier.objectReferenceValue = SoldierPrefab();
                existing.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(prefab);
            }
            AddSoldiers(prefabPath, definition);
            AddPlate(prefabPath);
            AddSkill(prefabPath, fileName);
        }

        // Each squad's active skill (GDD 4.6): its name, cooldown and effect sheet.
        // Leaves a prefab that already has its skill alone (it may have been tuned).
        public static void AddSkill(string prefabPath, string fileName)
        {
            System.Type type;
            string name, effect;
            float cooldown;
            switch (fileName)
            {
                case "Warden": type = typeof(HoldSkill); name = "Giữ vững"; cooldown = 30f; effect = "Assets/Art/Squads/Warden/vfx_warden_hold.png"; break;
                case "Hunter": type = typeof(ExecuteSkill); name = "Hạ sát"; cooldown = 20f; effect = "Assets/Art/Squads/Hunter/vfx_hunter_execute.png"; break;
                case "Engineer": type = typeof(EmergencyBuildSkill); name = "Dựng khẩn cấp"; cooldown = 45f; effect = "Assets/Art/Squads/Engineer/vfx_engineer_build.png"; break;
                default: return;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (root.GetComponent<SquadSkill>() != null) return;
                var skill = (SquadSkill)root.AddComponent(type);
                var so = new SerializedObject(skill);
                so.FindProperty("displayName").stringValue = name;
                so.FindProperty("cooldown").floatValue = cooldown;
                Sprite[] frames = WalkLoop(effect);
                SerializedProperty array = so.FindProperty("effectFrames");
                array.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                SetSkillLook(so, fileName);
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"RosterAssetBuilder: put the {name} skill ({frames.Length} effect frames) into {prefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // How big each skill's effect plays, its beam from the soldiers, and the card hint when it has
        // nothing to act on.
        internal static void SetSkillLook(SerializedObject so, string fileName)
        {
            switch (fileName)
            {
                case "Warden":
                    // One shield stands on each road where the wax reach the wall.
                    so.FindProperty("effectScale").floatValue = 2.2f;
                    break;
                case "Hunter":
                    so.FindProperty("effectScale").floatValue = 2f;
                    so.FindProperty("beamColor").colorValue = new Color(0.65f, 1f, 0.3f, 1f);
                    so.FindProperty("beamWidth").floatValue = 0.18f;
                    so.FindProperty("beamSeconds").floatValue = 0.35f;
                    so.FindProperty("noTargetHint").stringValue = "KHÔNG CÓ SÁP TRONG TẦM";
                    break;
                case "Engineer":
                    so.FindProperty("effectScale").floatValue = 2.2f;
                    so.FindProperty("beamColor").colorValue = new Color(0.45f, 0.95f, 1f, 1f);
                    so.FindProperty("beamWidth").floatValue = 0.12f;
                    so.FindProperty("beamSeconds").floatValue = 0.6f;
                    so.FindProperty("noTargetHint").stringValue = "CHƯA CÓ ĐỔ NÁT";
                    break;
            }
        }

        private const string PlateFont = "Assets/_Game/UI/Fonts/BarlowCondensed-SemiBold SDF.asset";
        private const string RankStarPath = "Assets/_Game/UI/Squads/squad_rank_star.png";
        private const string BarSquarePath = "Assets/_Game/UI/Squads/squad_bar_square.png";

        // The rank stars and health bar over the squad, as children of the prefab so they show in the editor.
        // Leaves a prefab that already has its plate alone (it may have been moved).
        public static void AddPlate(string prefabPath)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                SquadPlate plate = root.GetComponent<SquadPlate>();
                if (plate == null) plate = root.AddComponent<SquadPlate>();
                var so = new SerializedObject(plate);
                SerializedProperty font = so.FindProperty("font");
                if (font.objectReferenceValue == null)
                {
                    font.objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(PlateFont);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                if (so.FindProperty("plate").objectReferenceValue == null)
                {
                    int soldiers = Mathf.Max(1, root.GetComponentsInChildren<Soldier>(true).Length);
                    Sprite star = SpriteAsset(RankStarPath, SquadPlate.Star.texture, new Vector2(0.5f, 0.5f), 72f);
                    // Pivot at the left edge, so a fill grows rightward (as FxShapes.Square).
                    Sprite square = SpriteAsset(BarSquarePath, FxShapes.Square.texture, new Vector2(0f, 0.5f), 4f);
                    plate.BuildParts(soldiers, star, square);
                    Debug.Log($"RosterAssetBuilder: put the rank plate into {prefabPath}");
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Puts the squad's soldiers into its prefab, as instances of the Soldier prefab standing in
        // formation and showing the squad's idle sprite, so the squad shows in the editor. The Squad takes
        // them over at runtime. Leaves a prefab that already has soldiers alone (they may have been moved).
        public static void AddSoldiers(string prefabPath, SquadDefinition definition)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (root.GetComponentsInChildren<Soldier>(true).Length > 0) return;

                Soldier soldierPrefab = SoldierPrefab();
                int count = definition.MemberCount;
                for (int i = 0; i < count; i++)
                {
                    var soldier = (GameObject)PrefabUtility.InstantiatePrefab(soldierPrefab.gameObject, root.transform);
                    soldier.name = $"{definition.DisplayName} {i + 1}";
                    soldier.transform.localPosition = GuardianOfDawn.Squad.FormationOffset(i, count, definition);
                    var body = soldier.GetComponentInChildren<SpriteRenderer>();
                    body.sprite = definition.Sprite;
                    // Soldiers standing lower in the row draw in front.
                    body.sortingOrder = i % 2;
                    var animator = body.GetComponent<Animator>();
                    if (animator != null) animator.runtimeAnimatorController = definition.Animator;
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"RosterAssetBuilder: put {count} soldiers into {prefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private const string SoldierPrefabPath = SquadPrefabFolder + "/Soldier.prefab";
        // Soldiers are drawn 1.8x the art's size (playtest: they read too small next to the towers).
        private const float SoldierScale = 1.8f;

        // One soldier: the root (Soldier, SoldierAnimator) and a "Body" child with the SpriteRenderer and
        // the Animator, so the sprite can bob, flip and play its clips without moving the soldier.
        // The squad's definition brings the sprites and the Animator controller at runtime.
        public static Soldier SoldierPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Soldier>(SoldierPrefabPath);
            if (existing != null) return existing;

            var root = new GameObject("Soldier");
            root.transform.localScale = Vector3.one * SoldierScale;
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            body.AddComponent<SpriteRenderer>();
            body.AddComponent<Animator>();
            root.AddComponent<SoldierAnimator>();
            root.AddComponent<Soldier>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, SoldierPrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"RosterAssetBuilder: created {SoldierPrefabPath}");
            return prefab.GetComponent<Soldier>();
        }

        // A sprite saved from a texture drawn in code, so prefabs can reference it. Written only when the
        // file is missing, so a redrawn image is kept.
        private static Sprite SpriteAsset(string path, Texture2D source, Vector2 pivot, float pixelsPerUnit)
        {
            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, source.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
