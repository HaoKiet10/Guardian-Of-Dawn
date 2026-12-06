using System.Linq;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // What the level builders know about each structure and wax: which art draws it, how its build
    // button explains it, and the shared effect sheets. Add a structure here to make it buildable on maps.
    internal static class TowerCatalog
    {
        internal const string TowerArt = "Assets/Art/Towers";

        internal struct Tower
        {
            // The code map layouts use in towersAllowed.
            public string code;
            public string prefab;
            public string label;
            public string artFolder;
            public string artPrefix;
            public bool hasHead;
            public Vector2 headOffset;
            public bool tracer;
            public Color tracerColor;
            public Vector2 muzzle;
            // Size on the map; 0 = the usual tower scale (LevelArtBuilder.TowerScale).
            public float scale;
            // 0 = the head's fire sheet loops while firing; above 0 = each shot plays that many frames once
            // (TowerVisual.headFireShotFrames).
            public int headFireShotFrames;
            // How to use it (GDD 4.6), shown on the build button.
            public string description;
        }

        // Every structure a map can offer. Head offsets come from each tower's README under Assets/Art/Towers.
        // Maps pick from this list with towersAllowed in their layout.json; codes not listed here are skipped.
        internal static readonly Tower[] Towers =
        {
            new Tower { code = "mg", prefab = "Machine Gun", label = "Súng máy", artFolder = "MachineGun", artPrefix = "tower_machine_gun", hasHead = true, headOffset = new Vector2(0f, 0.171f), tracer = true, tracerColor = new Color(1f, 0.9f, 0.5f), muzzle = new Vector2(0f, 0.3f),
                description = "Bắn nhanh một con, không bao giờ trượt. Rẻ, dùng làm xương sống phòng tuyến. Mạnh với Sáp tiêu chuẩn và Sáp hổ. Yếu với Sáp vỏ cua: mai trước chặn phần lớn đạn bắn thẳng mặt, nên đặt ở khúc cua để bắn vào hông." },
            new Tower { code = "flame", prefab = "Flame Thrower", label = "Súng phun lửa", artFolder = "Flamethrower", artPrefix = "tower_flamethrower", hasHead = true, headOffset = new Vector2(0f, 0.128f), tracer = false, tracerColor = new Color(1f, 0.45f, 0.15f), muzzle = new Vector2(0f, 0.25f),
                description = "Phun lửa hình nón tầm ngắn trúng cả nhóm và làm chúng cháy: mất máu dần và không hồi máu được. Đặt sát đường, ở khúc cua nơi quái dồn lại. Yếu với Sáp hổ vì chúng chạy qua vùng lửa quá nhanh." },
            new Tower { code = "mortar", prefab = "Mortar", label = "Súng cối", artFolder = "Mortar", artPrefix = "tower_mortar", tracer = false, tracerColor = new Color(0.9f, 0.6f, 0.3f), muzzle = new Vector2(0.073f, 0.362f),
                description = "Bắn tầm xa, đạn nổ lan trúng mọi con quanh điểm rơi. Bắn từ trên xuống nên không bị mai Sáp vỏ cua chặn. Đặt lùi xa đường để phủ được nhiều đoạn. Yếu với Sáp hổ vì chúng di chuyển nhanh." },
            new Tower { code = "reinf", prefab = "Fortifier", label = "Tháp gia cố", artFolder = "Fortifier", artPrefix = "tower_fortifier",
                description = "Không bắn. Ban ngày hồi máu tường thành và làm tường nhận ít sát thương hơn; xây nhiều tháp thì cộng dồn. Tác dụng lên cả bức tường nên đặt ở nền móng nào cũng được, nên chọn nền xa đường đi." },
            new Tower { code = "tesla", prefab = "Chain Tesla", label = "Tháp điện chuỗi", artFolder = "ChainTesla", artPrefix = "tower_chain_tesla", scale = 2f, tracer = false, tracerColor = new Color(0.77f, 0.55f, 1f), muzzle = new Vector2(0f, 0.463f),
                description = "Tia điện nảy qua tối đa 4 con đứng gần nhau, yếu dần sau mỗi lần nảy. Nâng cấp 1: tia lan rộng hơn, nảy tới 6 con. Nâng cấp 2: tia xanh, nảy tới 8 con và đẩy lùi quái. Mạnh với bầy đông đi sát nhau. Yếu khi quái đi lẻ từng con." },
            new Tower { code = "net", prefab = "Net Launcher", label = "Tháp phóng lưới", artFolder = "NetLauncher", artPrefix = "tower_net_launcher", hasHead = true, headOffset = new Vector2(0f, 0.146f), tracer = true, tracerColor = new Color(0.73f, 0.87f, 0.23f), muzzle = new Vector2(0f, 0.28f),
                description = "Không gây sát thương. Bắn lưới trói một con đứng yên 2 giây; trùm chỉ bị chậm lại. Đặt trước các tháp gây sát thương để giữ Sáp hổ lại trong vùng hỏa lực." },
            // Unlocked from map 3 on (GDD 4.9 research). The cryo tower and heat decoy do not turn, so they have no head.
            new Tower { code = "cryo", prefab = "Cryo Aura", label = "Tháp làm lạnh", artFolder = "CryoTower", artPrefix = "tower_cryo_tower",
                description = "Không gây sát thương. Thổi khí lạnh làm chậm một nửa mọi Dị Thể Sáp trong vùng, còn lạnh thêm một lúc sau khi ra khỏi vùng; nâng cấp làm chậm mạnh và lâu hơn. Đặt ở khúc cua hoặc trước vùng hỏa lực để quái đứng lâu hơn dưới làn đạn. Mạnh với Sáp hổ." },
            new Tower { code = "solvent", prefab = "Solvent Sprayer", label = "Tháp phun dung môi", artFolder = "SolventSprayer", artPrefix = "tower_solvent_sprayer", hasHead = true, headOffset = new Vector2(0f, 0.146f), tracer = true, tracerColor = new Color(0.65f, 1f, 0.3f), muzzle = new Vector2(0f, 0.27f),
                description = "Phun vũng dung môi lên lối đi: quái đi qua mất máu dần, không hồi máu được và bị làm tan giáp. Khắc chế Dị Thể Sáp hồi phục và Sáp bào tử. Yếu với Sáp hổ vì chúng đi qua vũng quá nhanh." },
            new Tower { code = "decoy", prefab = "Heat Decoy", label = "Mồi nhiệt", artFolder = "HeatDecoy", artPrefix = "tower_heat_decoy",
                description = "Không gây sát thương. Tỏa hơi ấm giả kéo quái trong vùng rời đường đi về phía mồi vài giây, rồi phải nguội lại. Đặt cạnh các tháp mạnh để kéo quái vào vùng hỏa lực và giữ chúng xa tường." },
            // Map 4 on (GDD 4.4, R07): the answer to storms and convergence. No head, no shot.
            new Tower { code = "sunrod", prefab = "Sun Rod", label = "Cột thu sáng", artFolder = "SunRod", artPrefix = "tower_sun_rod",
                description = "Không gây sát thương. Tia bão mặt trời hoặc tia hội tụ của Sáp thấu kính nhắm vào công trình trong bán kính của cột sẽ bị hút vào cột: chỉ cột bị phá. Rẻ, đặt cạnh công trình đắt tiền hoặc đã nâng cấp." },
            // The sniper nest replaces the piercing cannon (design/quick-specs/new-towers-oil-sniper-2026-12-02.md);
            // it keeps the cannon's prefab and shot for now. Art: Tools/TowerMockups/towers/sniper_nest.js (the
            // gunners' head cell sits 48 px above the base pivot for every tier: headOffset 48/128).
            new Tower { code = "pierce", prefab = "Piercing Cannon", label = "Pháo xuyên giáp", artFolder = "SniperNest", artPrefix = "tower_sniper_nest", hasHead = true, headOffset = new Vector2(0f, 0.375f), tracer = false, tracerColor = new Color(1f, 0.85f, 0.55f), muzzle = new Vector2(0f, 0.375f), headFireShotFrames = 8,
                description = "Xạ thủ trên chòi canh bắn rất xa và chậm, viên đạn xuyên thẳng hàng trúng mọi con trên đường bay, gây thêm sát thương theo % máu tối đa. Khắc chế quái máu trâu, Sáp vỏ cua và trùm. Yếu với bầy quái nhỏ." },
        };

        // Wax data asset -> art folder and file prefix under Assets/Art/Wax.
        // "claw" picks the claw slash over the weapon swing; "fx" sizes the shared effects (Assets/Art/VFX/README.md).
        internal static readonly (string data, string folder, string prefix, bool claw, float fx)[] WaxSheets =
        {
            ("Standard Wax", "Standard", "wax_standard", false, 1f),
            ("Shard Wax", "Shard", "wax_shard", false, 0.6f),
            ("Tiger Wax", "Tiger", "wax_tiger", true, 1f),
            ("Shell Wax", "Crab", "wax_crab", true, 1f),
            ("Healer Wax", "Healer", "wax_healer", false, 1f),
            ("Spore Wax", "Spore", "wax_spore", false, 1f),
            ("Lens Wax", "Lens", "wax_lens", false, 1f),
            ("Mirror Wax", "Mirror", "wax_mirror", false, 1f),
            ("Ultimate Wax", "Ultimate", "wax_ultimate", false, 1.4f),
            ("Rally Wax", "Frenzy", "wax_frenzy", true, 1f),
            ("Primordial Wax", "Primordial", "wax_primordial", false, 1.8f),
            ("Alpha Tiger Wax", "AlphaTiger", "wax_alpha_tiger", true, 1.8f),
            ("Mother Tree Wax", "MotherTree", "wax_mother_tree", false, 1.8f),
            ("Prism Wax", "Prism", "wax_prism", false, 1.8f),
            ("Myriad Wax", "Myriad", "wax_myriad", false, 1.8f),
        };

        // Library field -> effect sheet under Assets/Art/VFX and its frame rate (vfx_manifest.json).
        internal static readonly (string field, string sheet, float fps)[] WaxEffects =
        {
            ("stepDust", "Shared/vfx_step_dust", 14f),
            ("stepSplash", "Shared/vfx_step_splash", 14f),
            ("stepSalt", "Shared/vfx_step_salt", 14f),
            ("stepSnow", "Shared/vfx_step_snow", 14f),
            ("hitSplash", "Shared/vfx_hit_splash", 20f),
            ("hitFlash", "Shared/vfx_hit_flash", 30f),
            ("attackSwipe", "Shared/vfx_attack_swipe", 20f),
            ("attackSlash", "Shared/vfx_attack_slash", 20f),
            ("attackImpact", "Shared/vfx_attack_impact", 20f),
            ("deathMelt", "Shared/vfx_death_melt", 20f),
            ("dropResource", "Shared/vfx_drop_resource", 16f),
            ("burning", "Status/vfx_status_burning", 12f),
            ("frozen", "Status/vfx_status_frozen", 8f),
            ("solvent", "Status/vfx_status_solvent", 10f),
            ("netted", "Status/vfx_status_netted", 6f),
            ("slowed", "Status/vfx_status_slowed", 10f),
        };

        internal static Tower? ForCode(string code)
        {
            foreach (Tower tower in Towers)
            {
                if (tower.code == code) return tower;
            }
            return null;
        }

        internal static Tower? ForPrefab(string prefabName)
        {
            foreach (Tower tower in Towers)
            {
                if (tower.prefab == prefabName) return tower;
            }
            return null;
        }
    }
}
