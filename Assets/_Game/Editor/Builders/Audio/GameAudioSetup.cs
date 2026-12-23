using GuardianOfDawn.Audio;
using UnityEditor;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // Wires the game's sounds in: import settings for every clip, the shared AudioLibrary
    // (Resources/AudioLibrary.asset) and each structure's attack sound. Safe to run again; it only
    // overwrites the sound fields. The clips themselves are made by the scripts in Tools/Audio.
    //
    // Run from the menu: Guardian Of Dawn > Audio > Set Up Game Audio
    // or in batch mode: -executeMethod GuardianOfDawn.Editor.GameAudioSetup.Run
    public static class GameAudioSetup
    {
        private const string AudioRoot = "Assets/_Game/Audio";
        private const string LibraryPath = AudioRoot + "/Resources/" + AudioLibrary.ResourcePath + ".asset";
        private const string StructureSounds = AudioRoot + "/Structures/";
        private const string UiSounds = AudioRoot + "/UI/";
        private const string StructureData = "Assets/_Game/Data/Structures/";

        // Structure asset name -> attack clip and how loud it plays. Fortifier and Sun Rod never attack, so they
        // have none. The volumes level the clips so no tower drowns the others: each shot peaks near -20 LUFS
        // (loudest 400 ms, K-weighted) once its volume is applied. Machine Gun, which fires five times a second,
        // sits about 4 dB lower; Mortar's launch sits 2 dB under its impact. Re-measure after remaking a clip.
        private static readonly (string structure, string clip, float volume)[] Attacks =
        {
            ("Machine Gun", "machine_gun", 0.6f),
            ("Flame Thrower", "flame_thrower", 0.43f),
            ("Mortar", "mortar", 0.3f),
            ("Chain Tesla", "chain_tesla", 0.95f),
            ("Net Launcher", "net_launcher", 0.9f),
            ("Cryo Aura", "cryo_aura", 0.55f),
            ("Solvent Sprayer", "solvent_sprayer", 0.39f),
            ("Heat Decoy", "heat_decoy", 0.39f),
            ("Piercing Cannon", "piercing_cannon", 0.95f),
        };

        // Structure asset name -> the sound where its shot lands.
        private static readonly (string structure, string clip, float volume)[] Impacts =
        {
            ("Mortar", "mortar_impact", 0.4f),
        };

        [MenuItem("Guardian Of Dawn/Audio/Set Up Game Audio")]
        public static void Run()
        {
            var library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (library == null)
            {
                EnsureFolder(AudioRoot + "/Resources");
                library = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            var so = new SerializedObject(library);
            so.FindProperty("mixer").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(AudioRoot + "/Game Mixer.mixer");
            so.FindProperty("click").objectReferenceValue = Clip(UiSounds + "ui_click.wav");
            so.FindProperty("selectLevel").objectReferenceValue = Clip(UiSounds + "level_select.wav");
            so.FindProperty("victory").objectReferenceValue = Clip(UiSounds + "victory.wav");
            so.FindProperty("defeat").objectReferenceValue = Clip(UiSounds + "defeat.wav");
            so.FindProperty("dawn").objectReferenceValue = Clip(UiSounds + "dawn.wav");
            so.FindProperty("stormWarning").objectReferenceValue = Clip(UiSounds + "storm_warning.wav");
            so.FindProperty("dayCleared").objectReferenceValue = Clip(UiSounds + "day_cleared.wav");
            so.FindProperty("buildStart").objectReferenceValue = Clip(StructureSounds + "build_start.wav");
            so.FindProperty("buildDone").objectReferenceValue = Clip(StructureSounds + "build_done.wav");
            so.FindProperty("destroyed").objectReferenceValue = Clip(StructureSounds + "destroyed.wav");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);

            foreach ((string structure, string clip, float volume) in Attacks) SetSound(structure, "attackSound", "attackVolume", clip, volume);
            foreach ((string structure, string clip, float volume) in Impacts) SetSound(structure, "impactSound", "impactVolume", clip, volume);

            AssetDatabase.SaveAssets();
            Debug.Log("GameAudioSetup: done");
        }

        private static void SetSound(string structure, string clipField, string volumeField, string clip, float volume)
        {
            var definition = AssetDatabase.LoadAssetAtPath<StructureDefinition>(StructureData + structure + ".asset");
            if (definition == null)
            {
                Debug.LogWarning("GameAudioSetup: no structure definition " + structure);
                return;
            }
            var so = new SerializedObject(definition);
            so.FindProperty(clipField).objectReferenceValue = Clip(StructureSounds + clip + ".wav");
            so.FindProperty(volumeField).floatValue = volume;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
        }

        // Short sounds are decoded once when loaded, so they start with no delay.
        private static AudioClip Clip(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                Debug.LogWarning("GameAudioSetup: missing " + path + " (run the scripts in Tools/Audio)");
                return null;
            }
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.DecompressOnLoad || settings.compressionFormat != AudioCompressionFormat.ADPCM)
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.ADPCM;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
