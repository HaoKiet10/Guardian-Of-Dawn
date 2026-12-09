# Bậc 1 – Dị Thể Sáp tiêu chuẩn (Standard)

Xuất hiện: Bản đồ 1 (từ ngày 1), còn ở mọi bản đồ sau

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_standard.png`: hình người trùm mũ bằng sáp cam vàng đang chảy, mặt tối với hai mắt cam phát sáng, áo nâu thắt lưng, cầm cào vườn gỉ và khiên nắp sắt tròn
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Standard/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_standard_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi: ủng bước luân phiên, cào và khiên đung đưa, mũ sáp rung rinh |
| `wax_standard_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | vác cào ra sau vai, giơ cao, bổ xuống (frame 3 = lúc trúng), thu về sau khiên |
| `wax_standard_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật ngửa, sáp cam văng, loạng choạng, gượng lại |
| `wax_standard_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy 7 giai đoạn thành vũng sáp cam còn cào và khiên nắp sắt |
| `wax_standard_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, mắt liếc quanh, sáp nhỏ giọt từ mũ; lặp (lúc bị lưới, đóng băng) |
| `wax_standard_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp cam lúc xuất hiện |

## Thông số Unity
- Ô sprite 160×160, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 20 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.6 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.6 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Standard`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
