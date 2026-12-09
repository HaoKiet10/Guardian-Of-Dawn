# Trùm 5 – Khối Sáp Vạn Người (Myriad)

Xuất hiện: Bản đồ 5, ngày 15

## Hình
- Vẽ bằng AI (ChatGPT) theo hình đã chốt `Assets/Art/_ArtDirection/options/gothic_v5/ingame_sprites/src_myriad.png`: khối sáp khổng lồ gồm đúng 5 người trùm mũ sáp chảy (cam, cam sẫm, tím, hồng, xanh ngọc) mắt cam phát sáng, mũ vòm đài thiên văn xám sau lưng, 3 cây nến trên đỉnh, mặt trời nhật thực đen viền sáng lơ lửng trên đầu, một nắm đấm lớn bên trái, ống kính thiên văn đồng bên phải
- Mỗi animation có 3 bảng vẽ riêng trong `Tools/ArtGen/source/wax_frames/Myriad/` (`<animation>_S.png`, `_E.png`, `_N.png`), nền xanh lá
- Quy tắc: **mọi khung là một hình vẽ riêng**. Không hàng nào lật hay chép từ hàng khác, không khung nào giữ hay lặp lại. `Tools/ArtGen/build_wax_directional.py` chỉ tách nền, khử ám xanh, đưa mọi bảng về cùng cỡ và cùng màu, rồi đặt chân lên đường chân
- Hàng S = đi về phía camera (quay xuống trái), hàng E = nhìn ngang (quay phải), hàng N = đi ra xa (quay lưng). Hướng W = hàng E lật ngang trong game

## File

| File | Bố cục | fps | Lặp | Frame trúng | Ghi chú |
|---|---|---|---|---|---|
| `wax_myriad_walk.png` | 3 hàng (S, E, N) × 8 frame | 10 | có | – | lê bước nặng nề: 8 tư thế vẽ riêng cho mỗi hướng, khối sáp nhún co giãn, 5 cái mũ nhấp nhô lệch nhịp, nắm đấm kéo lê, ống kính lắc |
| `wax_myriad_attack.png` | 3 hàng × 7 frame | 12 | không | 3 | ngả ra sau rút nắm đấm, giơ cao quá đầu (giữ), nện xuống đất (frame 3 = lúc trúng, sáp bắn tung, đất nứt), nhấc lên, về tư thế |
| `wax_myriad_hit.png` | 3 hàng × 4 frame | 14 | không | 0 | giật bật ra sau, các mặt nhắm tịt, giọt sáp văng, rung như thạch rồi trừng mắt gượng lại |
| `wax_myriad_die.png` | 3 hàng × 7 frame | 16 | không | – | nứt, các mũ sụp và chảy, mũ vòm lún, nhật thực nhỏ dần rồi mất, tan thành vũng sáp nhiều màu còn ống kính đồng và một cây nến |
| `wax_myriad_absorb.png` | 3 hàng × 6 frame | 8 | có | – | Hấp thụ: úp nắm đấm xuống đất, dòng sáp nhiều màu và 2 xác sáp nhỏ bị kéo trượt vào thân, thân phình to rồi lắng; lặp |
| `wax_myriad_scream.png` | 3 hàng × 6 frame | 8 | có | – | Vạn người (66% và 33% máu): cả 5 mặt há miệng gào sáng rực, thân rung lắc trái phải và vươn cao, nét gào bung ra; lặp, code sinh bầy |
| `wax_myriad_last_heart.png` | 3 hàng × 6 frame | 8 | có | – | Trái tim cuối cùng (10% máu): vỏ sáp hóa đá nứt, nhật thực chìm vào thân thành tim nhật thực rực vàng qua vết nứt, đập sáng tối; lặp |
| `wax_myriad_charge.png` | 3 hàng × 6 frame | 8 | có | – | Lao về phía tường sau Trái tim cuối cùng: dáng vỏ đá tim rực, chúi người như búa phá thành, nắm đấm và ống kính dẫn đầu, đá sỏi và vệt tốc độ phía sau; lặp |
| `wax_myriad_idle.png` | 3 hàng × 6 frame | 8 | có | – | đứng thở phồng xẹp, các mũ đung đưa liếc mắt, giọt sáp nhỏ, nắm đấm co duỗi, nến lập lòe; lặp |

## Thông số Unity
- Ô sprite 256×256, Pixels Per Unit = 128 (1 ô xây = 1 unit)
- Pivot Custom (0.5, 0.125): chân nằm cách mép dưới ô 32 px
- `Assets/Editor/UnitSpriteImporter.cs` tự cắt ô và đặt pivot khi import lần đầu
- Wax Art Library đánh dấu con này `directional`, nên `WaxVisual` chọn hàng theo hướng đi
- Bước dài (`stride` trong manifest) = 0.4 ô: mỗi vòng đi 8 frame ứng với quãng đường 0.4 ô hình, nên chân không trượt trên đất
- Số frame, fps, frame trúng: `Assets/Art/Wax/anim_manifest.json`

Dựng lại: `python3 Tools/ArtGen/build_wax_directional.py --only Myriad`, rồi nạp lại thư viện quái (`-executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary`)
