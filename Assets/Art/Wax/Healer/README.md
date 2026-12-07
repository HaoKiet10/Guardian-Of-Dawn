# Bậc 3 – Dị Thể Sáp hồi phục (Healer)

Xuất hiện: Bản đồ 3 (từ ngày 3), còn ở bản đồ 4–5

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_healer.png`: áo choàng đỏ thẫm viền vàng, mắt hồng phát sáng, gạc hươu cắm nến và hoa hồng, gậy chuông vàng và đèn lồng đồng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Healer/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_healer_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi: chân bước luân phiên dưới áo, gậy chuông chống đất, đèn lồng đung đưa |
| `wax_healer_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | vung gậy chuông ra sau, đập xuống (chuông vang), thu về |
| `wax_healer_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật đầu, mất thăng bằng, loạng choạng, gượng lại |
| `wax_healer_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy thành vũng sáp còn chuông vàng và một bông hoa |
| `wax_healer_heal.png` | 3 hàng × 6 frame | 8 | có | – | Đứng yên hồi máu: rung chuông, hoa trên gạc sáng lên, nến bùng cao; lặp trong lúc hồi |
| `wax_healer_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, nhìn quanh; dùng khi bị lưới hoặc đóng băng |
| `wax_healer_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp đỏ thẫm lúc xuất hiện |

## Thông số Unity
- Ô sprite 128×128, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 16 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.6 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.6 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Healer`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
