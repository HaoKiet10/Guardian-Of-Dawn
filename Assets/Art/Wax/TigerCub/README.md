# Hổ con (TigerCub)

Xuất hiện: Bản đồ 2 – trùm Hổ Sáp Đầu Đàn gọi ra

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_tiger_cub.png`: hổ con mũm mĩm bằng sáp, lông kem sọc nâu, mắt vàng, đội mũ giáp sắt tán đinh đồng có một thanh sắt cong trên đỉnh, cổ đeo một mặt neo vàng
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/TigerCub/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_tiger_cub_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | chạy nảy: chân trước vươn, gom chân, đạp sau, bay người; mặt neo đung đưa |
| `wax_tiger_cub_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | nhún lấy đà, lùi người, phóng tới giơ vuốt, vồ cắn (frame 3 = lúc trúng), đáp xuống, lắc đầu, về thế đứng |
| `wax_tiger_cub_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | nhắm mắt co người, bật ngửa văng vụn sáp, loạng choạng, gầm lại |
| `wax_tiger_cub_die.png` | 3 hàng × 7 frame | 16 | không | – | tan chảy 7 giai đoạn thành vũng sáp còn mũ giáp và mặt neo vàng |
| `wax_tiger_cub_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở, vẫy tai, quẫy đuôi, ngáp, chớp mắt; lặp |

## Thông số Unity
- Ô sprite 64×64, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 8 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 1.0 ô: mỗi vòng đi 8 frame ứng với quãng đường 1.0 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only TigerCub`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
