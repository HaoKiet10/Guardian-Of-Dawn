# Sáp vụn (biến thể bậc 1) (Shard)

Xuất hiện: Bản đồ 1 (từ ngày 3–4), đi theo bầy 10–20 con

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_shard.png`: khối sáp nến màu kem nhỏ, sáp chảy quanh mép trên, một sợi bấc cong cắm trên đỉnh, một mắt cam phát sáng trong hốc nứt, bốn chân móng ngắn như cua
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Shard/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_shard_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | bò ngang như cua: bốn chân bước từng cặp, thân nhún và nghiêng, bấc lắc lư |
| `wax_shard_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | ngồi thụp, ngả ra sau, nhảy tới giơ móng, húc cả thân và móng trước (frame 3 = lúc trúng), nảy lùi, lắc lư, về thế đứng |
| `wax_shard_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | khối sáp bẹp lại, mắt nheo, bật nghiêng văng vụn sáp, lắc lư, đứng lại |
| `wax_shard_die.png` | 3 hàng × 7 frame | 16 | không | – | nứt rồi tan chảy 7 giai đoạn thành vũng sáp còn sợi bấc cong |
| `wax_shard_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở trên bốn móng, gõ móng, bấc đung đưa, sáp rung, chớp mắt; lặp |

## Thông số Unity
- Ô sprite 64×64, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 8 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.6 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.6 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Shard`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
