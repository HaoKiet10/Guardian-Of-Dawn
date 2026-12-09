# Bậc 5 – Dị Thể Sáp tối thượng (Ultimate)

Xuất hiện: Bản đồ 5 (từ ngày 3)

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_ultimate.png`: dị thể sáp hai đầu dính liền: hai mũ trùm sáp nâu, mỗi đầu một cây nến và hai mắt hổ phách, chung một mũ vòm thiên văn bằng sắt tán đinh, tay phải cầm gậy kính viễn vọng bằng đồng, tay trái là cục sáp trắng chảy, ngực đeo thẻ đồng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Ultimate/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_ultimate_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | lê bước: 8 tư thế vẽ riêng cho mỗi hướng, chân bước luân phiên dưới áo sáp, thân nhún lắc, hai đầu nhấp nhô lệch nhịp, gậy kính chống và nhấc |
| `wax_ultimate_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | vác gậy kính ra sau vai, giơ cao, nện mạnh xuống (frame 3 = lúc trúng, bụi đồng và sáp bắn), cúi theo đà, kéo gậy về, về thế đứng |
| `wax_ultimate_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | hai đầu bật ngửa nhắm mắt, sáp văng, lửa nến bạt ngang, lùi loạng choạng mũ vòm lệch, chao đảo, đứng lại trừng mắt |
| `wax_ultimate_die.png` | 3 hàng × 7 frame | 16 | không | – | khựng lại, sụp xuống, hai đầu gục vào nhau, gậy đổ, tan chảy 7 giai đoạn thành vũng sáp nâu còn mũ vòm sắt, kính viễn vọng và thẻ đồng, nến tắt bốc khói |
| `wax_ultimate_selfheal.png` | 3 hàng × 6 frame | 8 | có | – | Tự hồi phục: vết nứt sáng lên, sáp bừng vàng rực, nến bùng cao, dòng sáp chảy ngược lên vá kín vết nứt rồi dịu lại; lặp |
| `wax_ultimate_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, hai đầu liếc nhau và nhìn quanh, giơ kính viễn vọng lên nhòm rồi hạ xuống, sáp nhỏ giọt, nến lập lòe; lặp (lúc bị lưới, đóng băng) |

## Thông số Unity
- Ô sprite 192×192, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 24 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.4 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.4 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Ultimate`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
