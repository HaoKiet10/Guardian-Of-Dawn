# Bậc 2 – Dị Thể Sáp hổ (Tiger)

Xuất hiện: Bản đồ 2 (từ ngày 3), còn ở bản đồ 3–5

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_tiger.png`: hổ răng kiếm bằng sáp, sọc nâu đen trên nền kem, giáp lưng xanh đồng viền vàng cắm nến, đuôi là sợi xích kéo mỏ neo vàng, mắt vàng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Tiger/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_tiger_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | chạy phi nước đại: chân trước vươn xa, gom chân, đạp sau; xích và mỏ neo văng theo nhịp |
| `wax_tiger_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | lùi lấy đà, chồm lên giơ vuốt, cào và cắn xuống (frame 3 = lúc trúng), nảy lại, về thế đứng |
| `wax_tiger_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật đầu, bật lùi, lắc mình, gầm lại |
| `wax_tiger_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy 7 giai đoạn thành vũng sáp còn mỏ neo vàng và vài mẩu nến |
| `wax_tiger_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở bằng bốn chân, nhìn quanh, xích đung đưa, gầm gừ; lặp (lúc bị lưới, đóng băng) |
| `wax_tiger_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp lúc xuất hiện |

## Thông số Unity
- Ô sprite 128×128, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 16 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 1.0 ô: mỗi vòng đi 8 frame ứng với quãng đường 1.0 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Tiger`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
