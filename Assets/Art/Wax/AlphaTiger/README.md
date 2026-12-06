# Trùm 2 – Hổ Sáp Đầu Đàn (AlphaTiger)

Xuất hiện: Bản đồ 2, ngày 10

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_alpha_tiger.png`, thân kéo dài hơn cho ra dáng hổ
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/AlphaTiger/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng, lên phải). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_alpha_tiger_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi: 8 tư thế riêng cho mỗi hướng |
| `wax_alpha_tiger_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | lấy đà, giơ vuốt, cào xuống, thu về |
| `wax_alpha_tiger_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật đầu, lùi lại, lắc mình, gầm lại |
| `wax_alpha_tiger_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy thành vũng sáp còn mỏ neo và giáo gãy |
| `wax_alpha_tiger_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, nhìn quanh; dùng khi bị lưới hoặc đóng băng |
| `wax_alpha_tiger_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp lúc xuất hiện |
| `wax_alpha_tiger_crouch.png` | 3 hàng × 6 frame | 10 | có | – | Vồ – cảnh báo: hạ ngực, nhún mông, quất đuôi |
| `wax_alpha_tiger_pounce.png` | 3 hàng × 6 frame | 10 | không | 4 | Vồ – bật nhảy qua không trung, frame 4 = chạm đất |
| `wax_alpha_tiger_headbutt.png` | 3 hàng × 6 frame | 10 | không | 3 | Húc tường: cúi đầu, lao tới, frame 3 = lúc trúng |
| `wax_alpha_tiger_roar.png` | 3 hàng × 6 frame | 8 | không | 2 | Gọi bầy: hít hơi, chồm lên, gầm (frame 2 = triệu hồi hổ con) |

## Thông số Unity
- Ô sprite 256×256, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 32 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi (có độ trễ để không quay qua quay lại trên đường zigzag)
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only AlphaTiger`, rồi trong Unity chạy lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
