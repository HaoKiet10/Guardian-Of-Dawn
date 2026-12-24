using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The five cure materials (GDD 4.10: NL1–NL5), one per campaign map, in campaign order. Combined after
    // map 5 they make the Dawn Serum (C5) and the ending, "Bình Minh Trở Lại". Each has a colour, used where
    // the material is drawn (the ending's orbs and the motes that fill the serum vial).
    public static class CureMaterials
    {
        public readonly struct Material
        {
            public readonly string Code;
            public readonly string Name;
            // The campaign map it comes from: its scene name (CampaignSave.Campaign) and its display name.
            public readonly string Scene;
            public readonly string MapName;
            public readonly Color Color;
            // What it is, in one line (GDD 4.10), under its picture on CureItemScreen.
            public readonly string About;

            public Material(string code, string name, string scene, string mapName, Color color, string about)
            {
                this.Code = code;
                this.Name = name;
                this.Scene = scene;
                this.MapName = mapName;
                this.Color = color;
                this.About = about;
            }

            public string Label => this.Code + " · " + this.Name;
        }

        public static readonly IReadOnlyList<Material> All = new[]
        {
            new Material("NL1", "Sáp nguyên sơ", "Outskirts", "Ngoại ô", new Color32(0xe9, 0xdf, 0xc4, 0xff),
                "Mẫu sáp từ người đầu tiên bị biến đổi, vẫn còn nguyên ADN người."),
            new Material("NL2", "Nước vực sâu", "Harbor", "Cầu cảng", new Color32(0x4f, 0x9c, 0xe8, 0xff),
                "Nước dưới đáy cảng, chưa từng bị ánh sáng dị biến chạm tới."),
            new Material("NL3", "Hạt giống kho lạnh", "OldTown", "Phố cổ đổ nát", new Color32(0x86, 0xcf, 0x6e, 0xff),
                "Hạt giống trong kho lưu trữ từ trước thảm họa: sự sống “sạch”."),
            new Material("NL4", "Lõi khúc xạ", "WhitePlains", "Đồng bằng trắng", new Color32(0xb8, 0x9c, 0xff, 0xff),
                "Lõi của Lăng Kính Sống, tách được ánh sáng dị biến khỏi sáp."),
            new Material("NL5", "Tim sáp", "Observatory", "Đài thiên văn", new Color32(0xff, 0x6b, 0x4a, 0xff),
                "Trái tim của Khối Sáp Vạn Người, hợp nhất từ hàng nghìn người."),
        };

        // The material a campaign map gives when it is won, or null outside the campaign.
        public static Material? ForScene(string scene)
        {
            foreach (Material material in All)
            {
                if (material.Scene == scene) return material;
            }
            return null;
        }
    }
}
