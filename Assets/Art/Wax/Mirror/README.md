# Sáp gương (biến thể bậc 4) (Mirror)

Xuất hiện: Bản đồ 4 (từ giữa bản đồ)

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_mirror.png`: hiệp sĩ nhỏ phủ mảnh pha lê trắng tím trên lõi sáp tối, mắt tím phát sáng, khiên mặt gương viền vàng, kiếm thép chuôi vàng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Mirror/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_mirror_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi: chân bước luân phiên, khiên và kiếm đung đưa theo bước |
| `wax_mirror_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | giơ kiếm sau khiên, vung cao, chém xuống (frame 3 = lúc trúng), thu về thế thủ |
| `wax_mirror_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật ngửa, mảnh pha lê văng, loạng choạng, về thế thủ |
| `wax_mirror_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy 7 giai đoạn thành vũng sáp tối còn khiên gương, kiếm và mảnh pha lê |
| `wax_mirror_reflect.png` | 3 hàng × 6 frame | 10 | không | 2 | Phản đạn: giơ khiên, trụ chân, mặt gương lóe sáng (frame 2 = lúc phản), hạ khiên về thế thủ |
| `wax_mirror_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, mắt liếc quanh, pha lê lấp lánh; lặp (lúc bị lưới, đóng băng) |
| `wax_mirror_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp tối lúc xuất hiện |

## Thông số Unity
- Ô sprite 128×128, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 16 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.6 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.6 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Mirror`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
