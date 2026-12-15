using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // The game's sound: music that follows the level's phase (GDD 3.1, 3.2), stingers on the turns of the
    // day, and one-shots for structures, wax, the wall, storms, research, squads and the UI.
    //
    // It creates itself when the game starts and lives across scenes, so no scene or prefab has to carry
    // it. Everything it reacts to is reached through events (the level's PhaseChanged, the registries'
    // Registered, each structure's Acted...), never by scanning the scene every frame.
    //
    // Volumes: AudioListener.volume is the master (the main menu's slider sets and saves it). MusicVolume
    // and SfxVolume are a gain layer every source multiplies in, until the project has an AudioMixer with
    // MusicVol/SFXVol groups; a settings screen can bind sliders to them as they are.
    public class AudioDirector : MonoBehaviour
    {
        public static float MusicVolume = 0.6f;
        public static float SfxVolume = 0.9f;

        // Under Resources/: Assets/_Game/Audio/Resources/Audio/<name>.wav
        private const string ClipFolder = "Audio/";
        private const float MusicFade = 1.25f;
        private const int VoiceCount = 16;
        // Music sits this low while a stinger plays over it, and this low while the game is paused.
        private const float StingerDuck = 0.35f;
        private const float PauseDuck = 0.5f;
        // Wax at the wall hurt it every frame; one thud per this many seconds is enough to hear the siege.
        private const float WallThudGap = 0.6f;

        private static AudioDirector instance;
        public static AudioDirector Instance => instance;

        private readonly AudioSource[] music = new AudioSource[2];
        private readonly float[] musicLevel = new float[2];
        private readonly float[] musicTarget = new float[2];
        private readonly float[] musicRate = { 1f, 1f };
        private readonly float[] musicGain = { 1f, 1f };
        private int current;
        private string currentTrack;
        private AudioSource stinger;
        private float stingerGain = 1f;
        private float duck = 1f;
        private float duckUntil;

        private SfxPool sfx;
        private readonly UiSounds ui = new UiSounds();
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly HashSet<string> missing = new HashSet<string>();
        private readonly Dictionary<Structure, Sfx?> families = new Dictionary<Structure, Sfx?>();
        // Wax are announced from OnEnable, before LevelRun gives them their definition, so a boss is
        // only recognised a frame later.
        private readonly List<Wax> newWaxes = new List<Wax>();
        private float lastBossStinger = -100f;

        private LevelRun run;
        private Wall wall;
        private float wallHp;
        private float lastWallThud = -100f;
        private Coroutine sequence;
        // The scene already set up (sceneLoaded and the manual first call can both arrive for the first one).
        private Scene handledScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("Audio Director");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioDirector>();
        }

        // ---------- public hooks (other code may call these) ----------

        public static void Play(Sfx sound, Vector3? at = null, float volumeScale = 1f)
        {
            if (instance != null) instance.sfx.Play(sound, at, volumeScale);
        }

        // ---------- lifetime ----------

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                enabled = false;
                Destroy(this.gameObject);
                return;
            }
            instance = this;

            for (int i = 0; i < this.music.Length; i++)
            {
                this.music[i] = CreateSource(true);
            }
            this.stinger = CreateSource(false);
            this.sfx = new SfxPool(this.transform, VoiceCount, this.Load);

            ApplySavedMasterVolume();
            SceneManager.sceneLoaded += this.OnSceneLoaded;
            StructureRegistry.Registered += this.Watch;
            WaxRegistry.Registered += this.Watch;
            SoldierRegistry.Registered += this.Watch;
            Soldier.Shot += this.OnSoldierShot;

            // Created after the first scene loaded, so its sceneLoaded has already gone by.
            this.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            SceneManager.sceneLoaded -= this.OnSceneLoaded;
            StructureRegistry.Registered -= this.Watch;
            WaxRegistry.Registered -= this.Watch;
            SoldierRegistry.Registered -= this.Watch;
            Soldier.Shot -= this.OnSoldierShot;
        }

        private AudioSource CreateSource(bool loop)
        {
            AudioSource source = this.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.priority = loop ? 0 : 32;
            source.volume = 0f;
            return source;
        }

        // The menu's slider saves the master volume; a level started straight from the editor still uses it.
        private static void ApplySavedMasterVolume()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(GuardianOfDawn.UI.MainMenu.VolumeKey, 0.8f));
        }

        private AudioClip Load(string name)
        {
            if (this.clips.TryGetValue(name, out AudioClip clip)) return clip;
            clip = Resources.Load<AudioClip>(ClipFolder + name);
            if (clip == null && this.missing.Add(name))
            {
                Debug.LogWarning($"Audio clip '{name}' is missing; run Tools/AudioGen/gen_audio.py", this);
            }
            this.clips[name] = clip;
            return clip;
        }

        // ---------- scenes ----------

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene == this.handledScene) return;
            LevelRun level = FindAnyObjectByType<LevelRun>();
            // An additive scene (a UI overlay, say) only matters if it brings a level.
            if (mode == LoadSceneMode.Additive && (level == null || level == this.run)) return;
            this.handledScene = scene;

            StopSequence();
            this.sfx.StopAll();
            this.families.Clear();
            this.newWaxes.Clear();
            this.run = null;
            this.wall = null;
            ApplySavedMasterVolume();

            if (level != null) EnterLevel(level);
            else if (FindAnyObjectByType<GuardianOfDawn.UI.MainMenu>() != null) PlayMusic("music_menu");
            else PlayMusic("music_night");

            // Anything placed in the scene by hand registered before we were listening.
            foreach (Structure structure in StructureRegistry.Structures) Watch(structure);
            foreach (Soldier soldier in SoldierRegistry.Soldiers) Watch(soldier);
            foreach (Wax wax in WaxRegistry.Waxes) Watch(wax);
        }

        private void EnterLevel(LevelRun level)
        {
            this.run = level;
            level.PhaseChanged -= this.OnPhaseChanged;
            level.PhaseChanged += this.OnPhaseChanged;
            level.SquadJoined -= this.Watch;
            level.SquadJoined += this.Watch;
            foreach (Squad squad in level.Squads) Watch(squad);
            if (level.Research != null)
            {
                level.Research.Completed -= this.OnResearchCompleted;
                level.Research.Completed += this.OnResearchCompleted;
            }
            if (level.Storm != null)
            {
                level.Storm.Marked -= this.OnStormMarked;
                level.Storm.Marked += this.OnStormMarked;
                level.Storm.Struck -= this.OnStormStruck;
                level.Storm.Struck += this.OnStormStruck;
            }
            this.wall = level.Wall;
            if (this.wall != null)
            {
                this.wallHp = this.wall.Hp;
                this.wall.Destroyed -= this.OnWallDestroyed;
                this.wall.Destroyed += this.OnWallDestroyed;
            }

            switch (level.Phase)
            {
                case LevelPhase.Day:
                    PlayMusic(level.IsBossDay ? "music_boss" : "music_day");
                    break;
                case LevelPhase.Night:
                    PlayMusic("music_night");
                    break;
                default:
                    StopMusic(MusicFade);
                    break;
            }
        }

        // ---------- the level's phases ----------

        private void OnPhaseChanged(LevelPhase phase)
        {
            StopSequence();
            switch (phase)
            {
                case LevelPhase.Day:
                    this.sequence = StartCoroutine(Dawn(this.run != null && this.run.IsBossDay));
                    break;
                case LevelPhase.Night:
                    // The day is survived: the battle fades out under a calm chord and the clock starts ticking.
                    PlayStinger("stinger_night", 0.9f);
                    PlayMusic("music_night", 2.5f);
                    break;
                case LevelPhase.Won:
                    this.sequence = StartCoroutine(Ending("stinger_victory"));
                    break;
                case LevelPhase.Lost:
                    this.sequence = StartCoroutine(Ending("stinger_defeat"));
                    break;
            }
        }

        // "Đón bình minh": the night music drops, a timpani roll climbs into the war horn, and the battle
        // music comes in under the horn's last note. The last day gets the heavier boss track.
        private IEnumerator Dawn(bool bossDay)
        {
            StopMusic(0.8f);
            PlayStinger("stinger_dawn", 1f, false);
            yield return new WaitForSecondsRealtime(3.6f);
            PlayMusic(bossDay ? "music_boss" : "music_day", 1.5f);
            this.sequence = null;
        }

        // Victory or defeat: the music cuts to the stinger, then the menu's theme carries the end screen.
        private IEnumerator Ending(string stingerName)
        {
            StopMusic(0.5f);
            AudioClip clip = PlayStinger(stingerName, 1f, false);
            yield return new WaitForSecondsRealtime(clip != null ? clip.length * 0.8f : 1f);
            PlayMusic("music_menu", 3f);
            this.sequence = null;
        }

        private void StopSequence()
        {
            if (this.sequence != null) StopCoroutine(this.sequence);
            this.sequence = null;
        }

        // ---------- music ----------

        private static float TrackGain(string track)
        {
            switch (track)
            {
                case "music_menu": return 0.85f;
                case "music_night": return 0.8f;
                case "music_day": return 0.7f;
                case "music_boss": return 0.75f;
                default: return 0.8f;
            }
        }

        // Crossfades to a looping track on the other music source. Asking for the track already playing
        // does nothing, so callers need not check.
        private void PlayMusic(string track, float fade = MusicFade)
        {
            if (track == this.currentTrack && this.music[this.current].isPlaying && this.musicTarget[this.current] > 0f) return;

            AudioClip clip = this.Load(track);
            if (clip == null)
            {
                StopMusic(fade);
                return;
            }

            float rate = 1f / Mathf.Max(0.05f, fade);
            this.musicTarget[this.current] = 0f;
            this.musicRate[this.current] = rate;

            int next = 1 - this.current;
            AudioSource source = this.music[next];
            source.Stop();
            source.clip = clip;
            source.time = 0f;
            source.Play();
            this.musicLevel[next] = 0f;
            this.musicTarget[next] = 1f;
            this.musicRate[next] = rate;
            this.musicGain[next] = TrackGain(track);
            this.current = next;
            this.currentTrack = track;
        }

        private void StopMusic(float fade)
        {
            float rate = 1f / Mathf.Max(0.05f, fade);
            for (int i = 0; i < this.music.Length; i++)
            {
                this.musicTarget[i] = 0f;
                this.musicRate[i] = rate;
            }
            this.currentTrack = null;
        }

        private AudioClip PlayStinger(string name, float gain, bool duckMusic = true)
        {
            AudioClip clip = this.Load(name);
            if (clip == null) return null;
            this.stinger.Stop();
            this.stinger.clip = clip;
            this.stingerGain = gain;
            this.stinger.volume = StingerVolume();
            this.stinger.Play();
            if (duckMusic) this.duckUntil = Time.unscaledTime + Mathf.Min(clip.length, 4f);
            return clip;
        }

        // Stingers belong to the score, so they follow the music volume, a little above the loops.
        private float StingerVolume() => Mathf.Clamp01(MusicVolume * 1.35f * this.stingerGain);

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            float duckTarget = now < this.duckUntil ? StingerDuck : 1f;
            this.duck = Mathf.MoveTowards(this.duck, duckTarget, dt * 1.5f);
            float pause = this.run != null && Time.timeScale == 0f ? PauseDuck : 1f;

            for (int i = 0; i < this.music.Length; i++)
            {
                this.musicLevel[i] = Mathf.MoveTowards(this.musicLevel[i], this.musicTarget[i], dt * this.musicRate[i]);
                AudioSource source = this.music[i];
                if (this.musicLevel[i] <= 0f && this.musicTarget[i] <= 0f)
                {
                    if (source.isPlaying) source.Stop();
                    continue;
                }
                // Equal-power curve: the crossfade doesn't dip in the middle.
                float curve = Mathf.Sin(this.musicLevel[i] * Mathf.PI * 0.5f);
                source.volume = curve * this.musicGain[i] * MusicVolume * this.duck * pause;
            }
            if (this.stinger.isPlaying) this.stinger.volume = StingerVolume();

            this.ui.Tick(this.sfx);
            PollWall(now);
            CheckNewWaxes(now);
        }

        // ---------- the wall ----------

        // Wall damage is a trickle every frame (Wax.AttackWall), so it is watched here rather than evented.
        private void PollWall(float now)
        {
            if (this.wall == null || this.wall.IsDestroyed) return;
            float hp = this.wall.Hp;
            if (hp < this.wallHp - 0.001f && now - this.lastWallThud >= WallThudGap)
            {
                this.sfx.Play(Sfx.WallHit, this.wall.transform.position);
                this.lastWallThud = now;
            }
            this.wallHp = hp;
        }

        private void OnWallDestroyed(Wall destroyed)
        {
            this.sfx.Play(Sfx.WallDestroyed, destroyed.transform.position);
        }

        // ---------- structures ----------

        private void Watch(Structure structure)
        {
            if (structure == null) return;
            // -= first: a structure re-enabled (or met again on scene load) is hooked only once.
            structure.Built -= this.OnBuilt;
            structure.Built += this.OnBuilt;
            structure.Upgraded -= this.OnUpgraded;
            structure.Upgraded += this.OnUpgraded;
            structure.Shattered -= this.OnShattered;
            structure.Shattered += this.OnShattered;
            structure.Overheated -= this.OnOverheated;
            structure.Overheated += this.OnOverheated;
            structure.Acted -= this.OnActed;
            structure.Acted += this.OnActed;

            // The mortar has a sound for the launch and one for the landing, a flight time apart.
            SplashShell shell = structure.GetComponent<SplashShell>();
            if (shell != null)
            {
                shell.Fired -= this.OnShellFired;
                shell.Fired += this.OnShellFired;
                shell.Landed -= this.OnShellLanded;
                shell.Landed += this.OnShellLanded;
            }
        }

        // Built is raised when construction ends: a new or rebuilt structure is at tier 0, an upgrade above it
        // (the upgrade already had its own sound when it was bought).
        private void OnBuilt(Structure structure)
        {
            if (structure.Tier == 0) this.sfx.Play(Sfx.Build, structure.transform.position);
        }

        private void OnUpgraded(Structure structure) => this.sfx.Play(Sfx.Upgrade, structure.transform.position);

        private void OnShattered(Structure structure) => this.sfx.Play(Sfx.Shatter, structure.transform.position);

        private void OnOverheated(Structure structure) => this.sfx.Play(Sfx.Overheat, structure.transform.position);

        private void OnActed(Structure structure, Wax target)
        {
            if (!this.families.TryGetValue(structure, out Sfx? family))
            {
                family = FamilyOf(structure);
                this.families[structure] = family;
            }
            if (!family.HasValue) return;
            // Auras act on every beat even with nothing near; they only make a sound when wax are in reach.
            if (target == null && TargetSelector.ClosestToWall(structure.transform.position, structure.Range) == null) return;
            this.sfx.Play(family.Value, structure.transform.position);
        }

        // Which sound a structure makes when it acts, from what its action is. Null = silent here: the mortar
        // is heard through its shell events, and the decoy, fortifier and sun rod are passive.
        private static Sfx? FamilyOf(Structure structure)
        {
            switch (structure.GetComponent<StructureAction>())
            {
                case SingleShot _: return Sfx.Gun;
                case ConeSpray _: return Sfx.Flame;
                case ChainLightning _: return Sfx.Tesla;
                case CryoAura _: return Sfx.Cryo;
                case NetLauncher _: return Sfx.Net;
                case PiercingShot _: return Sfx.Sniper;
                case SolventSprayer _: return Sfx.Solvent;
                case SplashShell _:
                case HeatLure _:
                case WallFortify _:
                case LightningRod _:
                case null:
                    return null;
                default: return Sfx.Shot;
            }
        }

        private void OnShellFired(SplashShell shell, Vector2 impact) => this.sfx.Play(Sfx.Mortar, shell.transform.position);

        private void OnShellLanded(SplashShell shell, Vector2 impact) => this.sfx.Play(Sfx.Explosion, impact);

        // ---------- wax ----------

        private void Watch(Wax wax)
        {
            if (wax == null) return;
            wax.Died -= this.OnWaxDied;
            wax.Died += this.OnWaxDied;
            this.newWaxes.Add(wax);
        }

        private void OnWaxDied(Wax wax)
        {
            bool boss = wax.Definition != null && wax.Definition.IsBoss;
            this.sfx.Play(boss ? Sfx.WaxDeathBig : Sfx.WaxDeath, wax.transform.position);
        }

        // A boss walking onto the map gets its own stinger (once, even if a pair of bosses come together).
        private void CheckNewWaxes(float now)
        {
            if (this.newWaxes.Count == 0) return;
            foreach (Wax wax in this.newWaxes)
            {
                if (wax == null || wax.Definition == null || !wax.Definition.IsBoss) continue;
                if (this.run == null || this.run.Phase != LevelPhase.Day) continue;
                if (now - this.lastBossStinger < 8f) continue;
                PlayStinger("stinger_boss", 1f);
                this.lastBossStinger = now;
            }
            this.newWaxes.Clear();
        }

        // ---------- storms and research ----------

        private void OnStormMarked(IReadOnlyList<Structure> targets) => this.sfx.Play(Sfx.StormWarning);

        private void OnStormStruck(IReadOnlyList<Structure> hit) => this.sfx.Play(Sfx.StormStrike);

        private void OnResearchCompleted(string id) => this.sfx.Play(Sfx.Research);

        // ---------- squads ----------

        private void Watch(Squad squad)
        {
            if (squad == null) return;
            squad.Wiped -= this.OnSquadWiped;
            squad.Wiped += this.OnSquadWiped;
            SquadSkill skill = squad.GetComponent<SquadSkill>();
            if (skill != null)
            {
                skill.Used -= this.OnSkillUsed;
                skill.Used += this.OnSkillUsed;
            }
        }

        private void Watch(Soldier soldier)
        {
            if (soldier == null) return;
            soldier.Died -= this.OnSoldierDied;
            soldier.Died += this.OnSoldierDied;
        }

        private void OnSoldierShot(Soldier soldier) => this.sfx.Play(Sfx.SoldierShot, soldier.transform.position);

        private void OnSoldierDied(Soldier soldier) => this.sfx.Play(Sfx.SoldierDeath, soldier.transform.position);

        // The last soldier's own death sound plays too; a heavy thud on top marks the whole squad gone.
        private void OnSquadWiped(Squad squad) => this.sfx.Play(Sfx.WallHit, squad.transform.position, 1.2f);

        private void OnSkillUsed(SquadSkill skill) => this.sfx.Play(Sfx.SquadSkill, skill.transform.position);
    }
}
