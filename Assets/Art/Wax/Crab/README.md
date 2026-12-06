# Sáp vỏ cua (biến thể bậc 1) (Crab)

Xuất hiện: Bản đồ 2 (từ giữa bản đồ)

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_crab.png`
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Crab/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**, luôn đủ 2 càng và 8 chân. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_crab_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi: chân bước luân phiên, mai nhấp nhô, càng đung đưa |
| `wax_crab_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | lùi lại, chồm lên giơ 2 càng, đập xuống kẹp, hạ xuống |
| `wax_crab_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | bật ngửa, chổng lên, đập xuống, giơ càng tức giận |
| `wax_crab_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy thành vũng sáp còn hà và mũi càng |
| `wax_crab_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng gác, hai càng lần lượt kẹp; dùng khi bị lưới hoặc đóng băng |
| `wax_crab_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp đỏ lúc xuất hiện |

## Thông số Unity
- Ô sprite 128×128, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 16 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Crab`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
