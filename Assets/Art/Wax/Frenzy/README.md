# Sáp kích động (biến thể bậc 2) (Frenzy)

Xuất hiện: Bản đồ 5 (từ giữa bản đồ)

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_frenzy.png`: mèo răng kiếm bằng sáp đỏ, sọc đen, giáp đồng, cõng cờ xanh sao vàng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Frenzy/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_frenzy_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi rình: chân bước luân phiên, vai lắc, cờ đung đưa theo bước |
| `wax_frenzy_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | thu mình, chồm lên giơ vuốt, cào và cắn xuống, lùi lại |
| `wax_frenzy_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật đầu, bật ngồi xuống, lắc bờm, gầm lại |
| `wax_frenzy_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy thành vũng sáp còn mũi răng nanh và mảnh cờ |
| `wax_frenzy_howl.png` | 3 hàng × 8 frame | 10 | không | 4 | Gào: hít hơi, ngửa cổ gào (frame 4 = tiếng gào, code tăng tốc đồng loại xung quanh), hạ xuống |
| `wax_frenzy_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, nhìn quanh, quất đuôi; dùng khi bị lưới hoặc đóng băng |
| `wax_frenzy_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp đỏ lúc xuất hiện |

## Thông số Unity
- Ô sprite 128×128, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 16 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 1.0 ô: mỗi vòng đi 8 frame ứng với quãng đường 1 ô hình, nên chân không trượt trên đất. Con này chạy nhanh nên bước dài hơn cua và hổ trùm (0.6)
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Frenzy`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
