# Bậc 4 – Dị Thể Sáp thấu kính (Lens)

Xuất hiện: Bản đồ 4 (từ ngày 3), còn ở bản đồ 5

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_lens.png`: tu sĩ sáp xám đội mũ trùm, một mắt xanh ngọc phát sáng chảy sáp, cõng thấu kính lớn khung đồng, cầm gậy, đeo mề đay mỏ neo vàng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Lens/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_lens_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi: chân bước luân phiên dưới áo choàng, gậy và thấu kính đung đưa |
| `wax_lens_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | kéo gậy ra sau, giơ cao, đập xuống (frame 3 = lúc trúng), thu về |
| `wax_lens_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật ngửa, sáp văng, loạng choạng, gượng lại |
| `wax_lens_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy 7 giai đoạn thành vũng sáp còn thấu kính nứt và mề đay mỏ neo |
| `wax_lens_focus.png` | 3 hàng × 8 frame | 8 | không | 4 | Hội tụ: tháo thấu kính khỏi lưng, đưa ra trước, sáng dần, lóe sáng bắn tia (frame 4), hạ xuống, đeo lại |
| `wax_lens_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, mắt liếc quanh, sáp nhỏ giọt; lặp (lúc bị lưới, đóng băng) |
| `wax_lens_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp xám lúc xuất hiện |

## Thông số Unity
- Ô sprite 128×128, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 16 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.6 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.6 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Lens`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
