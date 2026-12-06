# Phố cổ đổ nát (OldTown)

Chương 3 trong GDD v2 (mục 5.3) · 12 ngày · Đất xây: Hẹp

> “Hạt giống.”

Phố hẹp, nhà sụp, cây sáp mọc xuyên đường.

Bản mẫu chạy được: `Docs/Final Project/Guardian of Dawn - Map Prototype.html` (mở bằng trình duyệt, thêm `#map-3` vào cuối đường dẫn để vào thẳng bản đồ này).

## Bố cục
- 2 hướng tấn công: mép tây và mép bắc. Quái đi theo `routes` trong layout.json tới lâu đài. Độ dài từng lối (unit): 22, 26, 22, 26
- Bậc quái: 1 – Sáp tiêu chuẩn, 2 – Sáp hổ, 3 – Sáp hồi phục. Bậc mới: Bậc 3 – Sáp hồi phục, biến thể: Sáp bào tử
- Trùm ngày cuối: Cây Sáp Mẹ. Bão mặt trời: 12% mỗi ngày
- Tháp dùng được: Súng máy, Súng phun lửa, Súng cối, Tháp gia cố, Tháp điện chuỗi, Tháp phóng lưới, Tháp làm lạnh, Tháp phun dung môi, Mồi nhiệt
- Nền móng dựng sẵn: 9 nền (`towerPlots`), là các bãi đất vẽ sẵn trong ảnh nền. Chỉ xây tháp trên nền móng. `order` là độ ưu tiên: bản mẫu đặt 3/5/7/9 tháp lên các nền đầu tiên theo cấp tường

Ý đồ bố cục:
- Lối tây vào từ mép trái, uốn chữ S qua dải phố phía tây. Lối bắc vào từ mép trên (khe giữa ô ngày và nút tốc độ), chạy về tây rồi vòng xuống, ôm lấy hai nền giữa bản đồ. Hai lối gặp nhau phía tây nam rồi cùng lên cây cầu đá duy nhất vượt kênh chéo.
- Qua cầu, đường rẽ đôi vào lâu đài từ hai hướng: nhánh men bờ kênh vào mặt bắc, nhánh vòng xuống nam vào cổng tây.
- Đường và nền móng tránh chỗ HUD che ở màn 16:9 (tài nguyên, ô ngày, nút tốc độ, thẻ đội, thanh xây, nút đón bình minh). Thanh máu trùm chỉ hiện ngày có trùm, che một phần đoạn bắc của lối bắc.
- Nền móng không đối xứng: hai nền giữa bản đồ (lối bắc vòng quanh), hai nền quanh khúc chữ S lối tây (đài phun nước đổ nát nằm giữa khúc chữ S), hai nền phía nam đường chung, hai nền bên kia kênh phía đông bắc canh nhánh vào mặt bắc, một nền kẹp giữa hai nhánh trước lâu đài.
- Bối cảnh theo GDD 6.2: nhà sụp mái ngói đỏ nâu, cây sáp vàng mọc giữa phố, tông vàng sáp.

## File

| File | Nội dung | Kích thước |
|---|---|---|
| `map_old_town_background.png` | Ảnh nền vẽ sẵn cả lâu đài và bãi đất nền móng (Google Flow, Nano Banana) | 2560×1536 |
| `map_old_town_wall_lv0..3.png` | Trống (lâu đài đã vẽ trong ảnh nền) | 2560×1536, nền trong suốt |
| `map_old_town_plots.png` | Trống (bãi đất đã vẽ trong ảnh nền) | 2560×1536, nền trong suốt |
| `map_old_town_layout.json` | Lưới ô, đường đi, nền móng, đạo cụ | |

## Thông số Unity
- Sprite Single, Pixels Per Unit = 128, pivot Bottom Left, đặt mọi lớp ở (0, 0). Bản đồ rộng 20×12 unit
- Chỉ bật một lớp tường, đúng cấp tường hiện tại
- Lớp `plots` nằm trên ảnh nền và dưới tháp. Hố đào quanh nền đã có sẵn trong ảnh nền. Đặt tháp tại `towerPlots[i].towerPivot` (pivot Base của tháp)

## Hiệu ứng động (code làm, không có trong PNG)
- Đèn hiệu nhấp nháy trên lâu đài: 1 (`beacons`)
- Tia nắng xiên chậm trôi qua bản đồ vào ban ngày

## Đạo cụ
Hiện tên khi rê chuột. `blocksBuilding` = ô đó không xây được.

| Đạo cụ | Ghi chú |
|---|---|
| Đài phun nước đổ nát | Bức tượng giữa đài phun gãy ngang, thân tượng đổ chìm xuống bể. Ống nước vỡ vẫn phun. |
