# Trùm 3 – Cây Sáp Mẹ (MotherTree)

Xuất hiện: Bản đồ 3, ngày 12

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_mother_tree.png`: thân cây sáp nâu biết đi, mặt khắc giận dữ mắt hồng đỏ phát sáng, tán hoa anh đào hồng cắm nến sáp, tháp chuông gỗ chuông vàng trên đỉnh, đèn lồng treo, tay rễ bọc đai vàng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/MotherTree/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_mother_tree_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | đi nặng nề: 8 tư thế vẽ riêng cho mỗi hướng, chân rễ bước luân phiên, thân lắc, chuông và đèn lồng đung đưa |
| `wax_mother_tree_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | ngả ra sau giơ hai tay rễ, đập mạnh xuống đất (frame 3 = lúc trúng, vụn gỗ và cánh hoa bay), thu về |
| `wax_mother_tree_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | bật ngửa, cánh hoa rơi, chuông kêu, loạng choạng, gượng lại trừng mắt |
| `wax_mother_tree_die.png` | 3 hàng × 7 frame | 16 | không | – | vỏ nứt, khuỵu xuống, tan chảy 7 giai đoạn thành vũng sáp nâu còn chuông vàng, đèn lồng và cánh hoa |
| `wax_mother_tree_seed.png` | 3 hàng × 6 frame | 8 | không | 3 | Gieo hạt: frame 0-2 rung cành mạnh (cảnh báo), frame 3 thả hạt, code đặt 4–6 quả hạt |
| `wax_mother_tree_roots.png` | 3 hàng × 6 frame | 6 | có | – | Rễ nuôi: rễ trồi lên quanh gốc, lá hoa rung, nến bùng; lặp (vòng hồi máu do VFX vẽ) |
| `wax_mother_tree_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, liếc mắt, nến lập lòe, chuông và đèn lồng đung đưa; lặp (lúc bị lưới, đóng băng) |
| `wax_mother_tree_spawn.png` | 3 hàng × 6 frame | 10 | không | – | trồi lên từ vũng sáp nâu: gốc rễ, tán hoa và tháp chuông nhô lên trước, lúc xuất hiện |
| `wax_mother_tree_bark.png` | 3 hàng × 6 frame (bản cũ) | 6 | có | – | **Chưa vẽ lại** (vẫn là bảng tư thế cũ: hàng E lật, hàng N chép S). Vỏ cây: tấm vỏ che phía trước (giảm sát thương trực diện), lặp |

## Thông số Unity
- Ô sprite 256×256, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 32 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.4 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.4 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only MotherTree`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
