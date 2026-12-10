# Đài thiên văn (Observatory)

Chương 5 trong GDD v2 (mục 5.3) · 15 ngày · Đất xây: Hẹp

> “Vạn người.”

Đài thiên văn cuối cùng của thế giới, nơi Dị Thể Mặt Trời lần đầu được ghi nhận. Giờ đây nó là tiền đồn cuối cùng của loài người.

Bản mẫu chạy được: `Docs/Final Project/Guardian of Dawn - Map Prototype.html` (mở bằng trình duyệt, thêm `#map-5` vào cuối đường dẫn để vào thẳng bản đồ này).

## Bố cục
- 3 hướng tấn công. Quái xuất hiện ở mép bản đồ, đi theo `routes` trong layout.json tới cổng tiền đồn ở đầu cầu đá. Độ dài từng lối (ô lưới): 30, 48, 50
- Bậc quái: 1 – Sáp tiêu chuẩn, 2 – Sáp hổ, 3 – Sáp hồi phục, 4 – Sáp thấu kính, 5 – Sáp tối thượng. Bậc mới: Bậc 5 – Sáp tối thượng, biến thể: Sáp kích động
- Trùm ngày cuối: Khối Sáp Vạn Người. Bão mặt trời: 20% mỗi ngày
- Tháp dùng được: Súng máy, Súng phun lửa, Súng cối, Tháp gia cố, Tháp điện chuỗi, Tháp phóng lưới, Tháp làm lạnh, Tháp phun dung môi, Mồi nhiệt, Pháo xuyên giáp
- Nền móng dựng sẵn: 9 nền (`towerPlots`), vẽ sẵn trong ảnh nền. Chỉ xây tháp trên nền móng (đề xuất, khác đặt tự do ở GDD 4.5). `order` là độ ưu tiên: bản mẫu đặt 3/5/7/9 tháp lên các nền đầu tiên theo cấp tường

Ý đồ bố cục:
- Đài thiên văn đứng trên gờ đá phía tây vực, tường đá có lỗ châu mai bao quanh, chỉ một cổng nhìn thẳng ra cây cầu đá duy nhất. Tường chạy ra khỏi mép trái bản đồ.
- Ba hướng tấn công: lối bắc từ đỉnh đèo, lối hầm mỏ từ vách núi phía đông, lối nam vòng qua thung lũng. Cả ba dồn về cây cầu đá rồi vào cổng.
- Hố bão mặt trời cháy đen giữa thung lũng, cầu treo cũ phía nam đã đứt.

## File

Bản đồ này dựng từ ảnh vẽ tay thay vì lưới ô: ảnh gốc nằm trong `Source/`, tòa thành vẽ bằng code trong bản mẫu (`FORT_LV`, `drawCompound`). Xuất lại bằng `python Tools/MapExport/export_map.py 5 Observatory observatory`.

| File | Nội dung | Kích thước |
|---|---|---|
| `map_observatory_background.png` | Ảnh nền vẽ tay (vực tuyết, đường, nền móng, hầm mỏ), không có tòa thành | 2560×1536 |
| `map_observatory_wall_lv0.png` | Tiền đồn cấp 0: Rào gỗ, chòi mái ngói, kèm đài thiên văn | 2560×1536, nền trong suốt |
| `map_observatory_wall_lv1.png` | Tiền đồn cấp 1: Tường đá | 2560×1536, nền trong suốt |
| `map_observatory_wall_lv2.png` | Tiền đồn cấp 2: Tường đá, cờ xanh | 2560×1536, nền trong suốt |
| `map_observatory_wall_lv3.png` | Tiền đồn cấp 3: Tường đá đai thép, cờ đỏ, cửa sắt | 2560×1536, nền trong suốt |
| `map_observatory_plots.png` | Để trống: nền móng đã vẽ sẵn trong ảnh nền | 2560×1536, nền trong suốt |
| `map_observatory_layout.json` | Lưới ô, đường đi, nền móng, đạo cụ, đèn, điểm hoạt ảnh nền | |
| `Source/observatory_painted_background.png` | Ảnh nền gốc | 1344×756 |
| `Source/observatory_building.png` | Ảnh đài thiên văn gốc | 1344×756 |
| `Source/observatory_wall_reference.png` | Ảnh tham khảo kiểu tường | 1344×756 |

## Thông số Unity
- Sprite Single, Pixels Per Unit = 128, pivot Bottom Left, đặt mọi lớp ở (0, 0). Bản đồ rộng 20×12 unit
- Chỉ bật một lớp tường, đúng cấp tường hiện tại. Lớp tường gồm cả đài thiên văn
- Đặt tháp tại `towerPlots[i].towerPivot` (pivot Base của tháp)
- `grid` đánh dấu `#` ở 4 ô quanh cổng để scene đặt `Wall` đúng chỗ các đường đi kết thúc

## Hiệu ứng động (code làm, không có trong PNG)
- Tuyết rơi phủ toàn màn hình, sương mây trôi chậm trên vực (vùng ký tự `v` trong `grid`)
- Cờ trên tháp bay phấp phới (PNG giữ cờ đứng yên), lính gác đi tuần trên tường
- Đèn ban đêm: 11 nguồn sáng (`lights`), đuốc hai bên cổng (`fires`), đèn hầm mỏ
- Đèn nháy trên đài thiên văn: 1 (`beacons`)
- Quạ đậu: 3 chỗ (`ambient.crowPerches`)

## Đạo cụ
Hiện tên khi rê chuột. `blocksBuilding` = ô đó không xây được.

| Đạo cụ | Ghi chú |
|---|---|
| Cửa hầm mỏ | Hầm mỏ bỏ hoang trong vách núi, khung gỗ chống còn treo đèn, đường ray cũ chạy ra thung lũng. Dị Thể Sáp bò ra từ trong lòng núi. |
| Hố bão mặt trời | Tia bão đánh xuống giữa thung lũng, tuyết quanh hố tan thành bùn tro. |
| Hố bão mặt trời | Hố bão còn bốc khói. |
| Hố bão mặt trời | Mép hố còn âm ỉ nóng. |
| Cầu treo đứt | Cây cầu treo cũ bắc qua vực đã đứt ở giữa, hai nửa cầu rủ xuống. |
