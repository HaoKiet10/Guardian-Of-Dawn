# Sáp bào tử (biến thể bậc 3) (Spore)

Xuất hiện: Bản đồ 3 (từ giữa bản đồ)

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_spore.png`: người lùn sáp đội mũ sắt, mắt hồng tím phát sáng, giáp da nâu đai vàng, lưng cõng thùng gỗ đầy nấm tím có ba cây nến cháy, một cây nấm trên vai, tay cầm gậy gỗ đầu nấm tím
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Spore/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_spore_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | bước nặng nề hai chân luân phiên, người nhún dưới sức nặng thùng gỗ, gậy chống và vung, nấm rung, nến lập lòe |
| `wax_spore_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | giơ gậy nấm lên cao, nện xuống phía trước tung bụi bào tử tím (frame 3 = lúc trúng), bào tử bay, rút gậy, về thế đứng |
| `wax_spore_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | nhắm mắt co người, bật lùi nghiêng thùng văng vụn sáp và bào tử, loạng choạng, đứng lại |
| `wax_spore_die.png` | 3 hàng × 7 frame | 16 | không | – | quỵ gối rồi tan chảy, thùng gỗ đổ nghiêng; frame cuối vũng sáp còn thùng và gậy nấm, bên cạnh có 3 Sáp vụn nhỏ (vỡ thành 3 Sáp vụn) |
| `wax_spore_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, xốc lại thùng, tựa gậy, nhìn quanh, nấm phun chút bào tử, nến lập lòe; lặp |

## Thông số Unity
- Ô sprite 128×128, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 16 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.6 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.6 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Spore`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
