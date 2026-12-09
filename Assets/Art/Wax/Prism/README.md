# Trùm 4 – Lăng Kính Sống (Prism)

Xuất hiện: Bản đồ 4, ngày 12

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_prism.png`: khổng lồ sáp xanh ngọc chảy nhỏ giọt, cắm đầy tinh thể lăng kính cầu vồng, mũ trùm tối, ủng nâu, cầm trượng vàng đầu tinh thể lớn
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Prism/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_prism_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi: 8 tư thế vẽ riêng cho mỗi hướng, ủng bước luân phiên, tinh thể và sáp đung đưa, trượng vung theo bước |
| `wax_prism_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | giơ trượng ra sau lấy đà, đập mạnh xuống (frame 3 = lúc trúng, tinh thể vỡ tung), thu về |
| `wax_prism_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | bật ngửa, tinh thể rung, loạng choạng, chống trượng gượng lại |
| `wax_prism_die.png` | 3 hàng × 7 frame | 16 | không | – | tinh thể nứt, khuỵu xuống, tan chảy 7 giai đoạn thành vũng sáp xanh còn trượng vàng và mảnh tinh thể |
| `wax_prism_focus.png` | 3 hàng × 6 frame | 8 | có | – | Hội tụ: giơ trượng, đầu tinh thể gom ánh sáng cầu vồng, rung người; lặp trong 5 giây nạp tia |
| `wax_prism_multi_focus.png` | 3 hàng × 6 frame | 8 | có | – | Hội tụ đa điểm (50% máu): mọi tinh thể trên người và trượng cùng sáng rực; lặp 5 giây |
| `wax_prism_open_core.png` | 3 hàng × 6 frame | 8 | có | – | Mở lõi: sáp ngực tách ra lộ lõi cầu vồng phát sáng = đang nhận gấp đôi sát thương; lặp |
| `wax_prism_mirror_skin.png` | 3 hàng × 6 frame | 10 | không | 2 | Da gương: toàn thân hóa gương bạc, frame 2 lóe sáng khi phản đạn, rồi dịu lại |
| `wax_prism_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, tinh thể lóe sáng, nhìn quanh, gõ trượng; lặp (lúc bị lưới, đóng băng) |
| `wax_prism_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp xanh ngọc, đầu tinh thể nhô ra trước, lúc xuất hiện |

## Thông số Unity
- Ô sprite 256×256, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 32 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.4 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.4 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Prism`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
