using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // Turns the sprite frames in each squad's SoldierPoses into Animation Clips and one Animator
    // Controller per soldier, and assigns it to the squad definition. Run it again after cutting new
    // frames: clips are rewritten in place, so their GUIDs stay.
    //
    // The shared controller (Soldier.controller) holds the states and placeholder clips:
    //   Idle, Walk, Fire, Skill: a 1D blend tree on "Facing" (0 = S, 1 = E, 2 = N; W plays E, flipped
    //   by SoldierAnimator), and Death (side view). Parameters: Facing, Moving, Fire, Skill, Die, Phase.
    // Each soldier gets an Animator Override Controller that swaps in his own clips.
    //
    // Run from the menu: Guardian Of Dawn > Art > Build Squad Animations
    // or in batch mode: -executeMethod GuardianOfDawn.Editor.SquadAnimationBuilder.BuildAll
    public static class SquadAnimationBuilder
    {
        private const string SquadFolder = "Assets/_Game/Data/Squads";
        private const string OutFolder = "Assets/_Game/Animation/Squads";
        private const string BaseController = OutFolder + "/Soldier.controller";

        // Frames per second. A walk loop of 8 frames = one stride per second.
        public const float WalkFps = 8f;
        public const float FireFps = 12f;
        public const float DeathFps = 8f;
        // A shot opens on the aim frame while the muzzle flash shows, then plays kick, recover, aim and
        // holds the aim until the shot is over.
        public const float FlashTime = 0.06f;
        public const float FireLength = 0.35f;
        // Looping one-frame clips (idle and skill) are written at 1 fps and last HoldLength: nothing in
        // them moves, and they are left on a parameter, never on exit time.
        private const float HoldFps = 1f;
        private const float HoldLength = 15f;
        // One-shot one-frame clips (the fallback death still).
        private const float StillLength = 0.25f;

        private static readonly string[] Dirs = { "S", "E", "N" };
        private static readonly string[] Facings = { "Idle", "Walk", "Fire", "Skill" };

        [MenuItem("Guardian Of Dawn/Art/Build Squad Animations")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(OutFolder);
            AnimatorController controller = BuildBaseController(out Dictionary<string, AnimationClip> placeholders);

            foreach (string guid in AssetDatabase.FindAssets("t:SquadDefinition", new[] { SquadFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var def = AssetDatabase.LoadAssetAtPath<SquadDefinition>(path);
                BuildSoldier(def, controller, placeholders);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Squad animations built into {OutFolder}");
        }

        // ---- the shared state machine ----

        private static AnimatorController BuildBaseController(out Dictionary<string, AnimationClip> placeholders)
        {
            AssetDatabase.DeleteAsset(BaseController);
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(BaseController);
            ctrl.AddParameter("Facing", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Skill", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Phase", AnimatorControllerParameterType.Float);

            // Empty clips the override controllers replace; kept inside the controller asset.
            placeholders = new Dictionary<string, AnimationClip>();
            foreach (string state in Facings)
                foreach (string d in Dirs)
                    placeholders[state + "_" + d] = Placeholder(ctrl, state + "_" + d);
            placeholders["Death"] = Placeholder(ctrl, "Death");

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = DirectionalState(ctrl, "Idle", placeholders);
            AnimatorState walk = DirectionalState(ctrl, "Walk", placeholders);
            AnimatorState fire = DirectionalState(ctrl, "Fire", placeholders);
            AnimatorState skill = DirectionalState(ctrl, "Skill", placeholders);
            AnimatorState death = sm.AddState("Death");
            death.motion = placeholders["Death"];
            death.tag = "Death";
            sm.defaultState = idle;

            // Soldiers in a squad walk out of step.
            walk.cycleOffsetParameter = "Phase";
            walk.cycleOffsetParameterActive = true;

            Instant(idle.AddTransition(walk)).AddCondition(AnimatorConditionMode.If, 0f, "Moving");
            Instant(walk.AddTransition(idle)).AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");

            // Death first: it wins over everything and never leaves.
            AnimatorStateTransition die = Instant(sm.AddAnyStateTransition(death));
            die.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            die.canTransitionToSelf = false;

            // Every shot restarts the Fire state, from idle, walk or an earlier shot; not during the skill.
            AnimatorStateTransition shoot = Instant(sm.AddAnyStateTransition(fire));
            shoot.AddCondition(AnimatorConditionMode.If, 0f, "Fire");
            shoot.AddCondition(AnimatorConditionMode.IfNot, 0f, "Skill");
            shoot.canTransitionToSelf = true;
            AnimatorStateTransition shotDone = Instant(fire.AddTransition(idle));
            shotDone.hasExitTime = true;
            shotDone.exitTime = 1f;

            AnimatorStateTransition useSkill = Instant(sm.AddAnyStateTransition(skill));
            useSkill.AddCondition(AnimatorConditionMode.If, 0f, "Skill");
            useSkill.canTransitionToSelf = false;
            Instant(skill.AddTransition(idle)).AddCondition(AnimatorConditionMode.IfNot, 0f, "Skill");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static AnimationClip Placeholder(AnimatorController ctrl, string name)
        {
            var clip = new AnimationClip { name = name };
            AssetDatabase.AddObjectToAsset(clip, ctrl);
            return clip;
        }

        private static AnimatorState DirectionalState(AnimatorController ctrl, string name, Dictionary<string, AnimationClip> clips)
        {
            AnimatorState state = ctrl.CreateBlendTreeInController(name, out BlendTree tree, 0);
            state.tag = name;
            tree.name = name;
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Facing";
            tree.useAutomaticThresholds = false;
            for (int i = 0; i < Dirs.Length; i++)
                tree.AddChild(clips[name + "_" + Dirs[i]], i);
            return state;
        }

        private static AnimatorStateTransition Instant(AnimatorStateTransition t)
        {
            t.hasExitTime = false;
            t.duration = 0f;
            t.offset = 0f;
            t.hasFixedDuration = true;
            return t;
        }

        // ---- one soldier ----

        private static void BuildSoldier(SquadDefinition def, AnimatorController ctrl, Dictionary<string, AnimationClip> placeholders)
        {
            string soldier = def.name;
            string folder = OutFolder + "/" + soldier;
            Directory.CreateDirectory(folder);
            var so = new SerializedObject(def);
            Sprite[] Frames(string field) => ReadSprites(so.FindProperty("poses." + field));

            Sprite[] idle = Frames("idle"), fireStill = Frames("fire"), skill = Frames("skill");
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            for (int i = 0; i < Dirs.Length; i++)
            {
                string d = Dirs[i];
                Sprite still = At(idle, i);
                Sprite[] walk = Frames("walk" + d);
                Sprite[] fire = Frames("fire" + d);

                overrides.Add(Pair(placeholders["Idle_" + d], Hold(folder, soldier, "Idle_" + d, still)));
                overrides.Add(Pair(placeholders["Walk_" + d], walk.Length > 0
                    ? Sequence(folder, soldier, "Walk_" + d, walk, WalkFps, loop: true)
                    : Hold(folder, soldier, "Walk_" + d, still)));
                overrides.Add(Pair(placeholders["Fire_" + d], fire.Length > 0
                    ? Shot(folder, soldier, "Fire_" + d, fire)
                    : Still(folder, soldier, "Fire_" + d, At(fireStill, i) ?? still, FireLength, loop: false)));
                overrides.Add(Pair(placeholders["Skill_" + d], Hold(folder, soldier, "Skill_" + d, At(skill, i) ?? still)));
            }
            Sprite[] death = Frames("death");
            overrides.Add(Pair(placeholders["Death"], death.Length > 0
                ? Sequence(folder, soldier, "Death", death, DeathFps, loop: false)
                : Still(folder, soldier, "Death", At(idle, 1), StillLength, loop: false)));

            string overridePath = $"{folder}/{soldier}.overrideController";
            var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
            if (oc == null)
            {
                oc = new AnimatorOverrideController(ctrl);
                AssetDatabase.CreateAsset(oc, overridePath);
            }
            oc.runtimeAnimatorController = ctrl;
            oc.ApplyOverrides(overrides);
            EditorUtility.SetDirty(oc);

            SerializedProperty prop = so.FindProperty("animator");
            prop.objectReferenceValue = oc;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static KeyValuePair<AnimationClip, AnimationClip> Pair(AnimationClip a, AnimationClip b) =>
            new KeyValuePair<AnimationClip, AnimationClip>(a, b);

        private static Sprite At(Sprite[] sprites, int i) => i < sprites.Length ? sprites[i] : null;

        private static Sprite[] ReadSprites(SerializedProperty array)
        {
            if (array == null || !array.isArray) return new Sprite[0];
            var list = new List<Sprite>();
            for (int i = 0; i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue is Sprite s) list.Add(s);
            return list.ToArray();
        }

        // Unity makes a sprite clip one frame (1 / frameRate) longer than its last key, so the last
        // frame gets its full time: n frames at `fps` last exactly n / fps.
        private const float KeyRate = 60f;

        // Frames at a steady rate; a one-shot holds its last frame once it ends.
        private static AnimationClip Sequence(string folder, string soldier, string name, Sprite[] frames, float fps, bool loop)
        {
            var keys = new List<ObjectReferenceKeyframe>();
            for (int i = 0; i < frames.Length; i++) keys.Add(Key(i / fps, frames[i]));
            return Write(folder, soldier, name, keys, fps, loop);
        }

        // The aim while the flash shows, then kick, recover, aim, held until the shot is over
        // (FireLength in all).
        private static AnimationClip Shot(string folder, string soldier, string name, Sprite[] frames)
        {
            Sprite aim = frames[frames.Length - 1];
            var keys = new List<ObjectReferenceKeyframe> { Key(0f, aim) };
            // Snapped to whole frames of the clip's rate, so the Animation window shows them on its grid.
            for (int i = 0; i < frames.Length; i++) keys.Add(Key(Snap(FlashTime + i / FireFps), frames[i]));
            keys.Add(Key(Mathf.Max(FireLength, FlashTime + frames.Length / FireFps) - 1f / KeyRate, aim));
            return Write(folder, soldier, name, keys, KeyRate, loop: false);
        }

        private static float Snap(float time) => Mathf.Round(time * KeyRate) / KeyRate;

        // One sprite held in a loop.
        private static AnimationClip Hold(string folder, string soldier, string name, Sprite sprite)
        {
            var keys = new List<ObjectReferenceKeyframe> { Key(0f, sprite), Key(HoldLength - 1f / HoldFps, sprite) };
            return Write(folder, soldier, name, keys, HoldFps, loop: true);
        }

        private static AnimationClip Still(string folder, string soldier, string name, Sprite sprite,
                                           float length = StillLength, bool loop = true)
        {
            var keys = new List<ObjectReferenceKeyframe> { Key(0f, sprite), Key(length - 1f / KeyRate, sprite) };
            return Write(folder, soldier, name, keys, KeyRate, loop);
        }

        private static ObjectReferenceKeyframe Key(float time, Sprite sprite) =>
            new ObjectReferenceKeyframe { time = time, value = sprite };

        private static AnimationClip Write(string folder, string soldier, string name,
                                           List<ObjectReferenceKeyframe> keys, float frameRate, bool loop)
        {
            string path = $"{folder}/{soldier}_{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.frameRate = frameRate;
            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.ToArray());
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
