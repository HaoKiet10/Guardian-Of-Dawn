# Trùm 1 – Sáp Nguyên Thủy (Primordial)

Xuất hiện: Bản đồ 1, ngày 8

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_primordial.png`: gã khổng lồ thân sáp xám đen, mặt nạ sáp hổ phách có hai sừng cong và cành cây trên đỉnh, mắt vàng phát sáng, áo choàng kẻ caro đỏ rách trên vai, cầm gậy gỗ treo đèn lồng sắt sáng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Primordial/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_primordial_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi dậm nặng nề: chân bước luân phiên, vai lắc, đèn lồng đung đưa |
| `wax_primordial_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | vác gậy đèn lồng ra sau, giơ cao bằng hai tay, nện xuống (frame 3 = lúc trúng, sáp bắn), nhấc lên về thế |
| `wax_primordial_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật ngửa, sáp hổ phách văng khỏi mặt nạ, lùi chân, gầm lại |
| `wax_primordial_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy 7 giai đoạn thành vũng sáp còn mặt nạ sừng và đèn lồng tắt |
| `wax_primordial_shed.png` | 3 hàng × 8 frame | 8 | không | 4 | Bong tróc: frame 0-3 vết nứt sáng lan dần (lặp 2-3 cho đủ 3 giây cảnh báo), frame 4 mảng sáp văng ra (code thả Sáp vụn), frame 5-7 hồi lại |
| `wax_primordial_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở nặng, quay đầu nhìn quanh, sáp nhỏ giọt, đèn lồng chập chờn; lặp (lúc bị lưới, đóng băng) |
| `wax_primordial_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp đen và hổ phách lúc xuất hiện |

## Thông số Unity
- Ô sprite 256×256, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 32 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.4 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.4 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Primordial`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
