# Quick Design Spec: Chốt các quyết định mở của màn 4

**Loại:** Tweak
**Hệ thống:** Đặt công trình (MEC-04), Bão mặt trời (MEC-03), Trùm 4 Lăng Kính Sống, data bản đồ WhitePlains
**Tham chiếu GDD:** `Docs/Final Project/Guardian of Dawn - Game Design Document v2.0.md`, mục 4.5, 4.11, 5.3 (Trùm 4)
**Plan liên quan:** `production/plans/map-4-white-plains.md`, mục 3
**Ngày:** 2026-11-29

## Tóm tắt

Chốt 6 câu hỏi mở của plan màn 4 để bắt đầu code giai đoạn 1. Ba thay đổi luật: màn 4 chỉ xây trên nền móng, không có bão vào ngày nút thắt, và quy tắc chọn mục tiêu của Hội tụ đa điểm. Thêm một sửa lỗi data và hai quyết định về cách làm.

## Lý do

Art và `layout.json` của màn 4 đã vẽ sẵn 11 nền móng, trong khi GDD vẫn ghi đặt tự do. GDD không nói bão có được trùng ngày trùm không, cũng không nói Hội tụ đa điểm nhắm vào đâu. Nếu không chốt, người code sẽ tự đoán. Trùm 4 đã phá 3 công trình trong một đòn, nên thêm bão vào cùng ngày sẽ biến nút thắt thành may rủi, trong khi nút thắt phải kiểm tra kỹ năng (Level Flow, mục 2).

## Các thay đổi

### Q1. Thêm Cột thu sáng vào màn 4 (sửa data)

`Assets/Art/Maps/WhitePlains/map_white_plains_layout.json`: thêm `"sunrod"` vào `towersAllowed`. Mã `sunrod` ứng với `Assets/_Game/Data/Structure/Sun Rod.asset`. GDD không có danh sách tháp theo từng bản đồ nên không phải sửa GDD.

### Q2. Màn 4 chỉ xây trên nền móng

GDD 4.5 hiện ghi:

> **Đặt tự do:** công trình xây được trên mọi ô đất trống phía trước tường thành, ở mọi cấp tường; không có ô xây cố định.

Spec này đổi thành, cho màn 4:

1. Công trình chỉ xây được trên các nền móng trong `towerPlots` của bản đồ. Màn 4 có 11 nền.
2. Mỗi nền chứa đúng một công trình, đặt pivot Base tại `towerPivot` của nền đó.
3. Đống đổ nát chiếm nền cho tới khi được xây lại hoặc dọn đi, như luật hiện có.
4. Mọi luật khác của 4.5 giữ nguyên: chỉ xây ban đêm, dỡ hoàn 50%, không di chuyển công trình.
5. Không giới hạn số công trình theo cấp tường. Mức 3/5/7/9 của bản mẫu chỉ là một tham số, mặc định tắt.

Code: `MapDefinition.placementMode` nhận `Plots` hoặc `Free`; màn 4 dùng `Plots`. Các bản đồ khác chưa đổi.

### Q3. Thứ tự làm (quyết định về cách làm)

Làm khung chung trước (giai đoạn 1 đến 4 của plan), rồi mới tới nội dung màn 4. Không sửa GDD.

### Q4. Không có bão vào ngày nút thắt

GDD 4.11 hiện ghi:

> **Giới hạn ngẫu nhiên để giữ công bằng:** tối đa 1 cơn bão mỗi ngày; 2 ngày hồi sau mỗi cơn; mục tiêu luôn được báo trước 10 giây; R05 và R18 cho người chơi thông tin trước để chủ động.

Spec này thêm:

1. Mỗi bản đồ có danh sách ngày cấm bão (`MapDefinition.stormBlockedDays`). Màn 4 cấm ngày 6 và ngày 12.
2. Vào ngày cấm, không tung xác suất bão.
3. Ngày cấm không tính vào 2 ngày hồi; chỉ một cơn bão đã xảy ra mới bắt đầu thời gian hồi.
4. Ở đêm trước ngày cấm, R05 hiển thị xác suất bão ngày mai là 0%.

### Q5. Hội tụ đa điểm chọn mục tiêu thế nào

GDD 5.3, Trùm 4 hiện ghi:

> **Hội tụ đa điểm (một lần, 50% máu):** đánh dấu 3 công trình và phá hủy chúng như tia bão. Cảnh báo: 3 tia nạp trong 5 giây.

Spec này bổ sung:

1. Phạm vi chọn là toàn bản đồ, không giới hạn tầm.
2. Ứng viên là mọi công trình đang hoạt động. Nếu chưa đủ 3, lấy thêm công trình đang quá nhiệt (bị đánh lần hai thì vỡ, theo GDD 4.4).
3. Xếp theo cấp nâng cấp từ cao xuống thấp. Hòa cấp thì chọn công trình gần trùm hơn; vẫn hòa thì chọn công trình xây trước.
4. Có ít hơn 3 ứng viên thì đánh hết số đang có. Không có ứng viên nào thì kỹ năng vẫn chạy hiệu ứng nhưng không gây ảnh hưởng.
5. Mỗi tia đi qua Cột thu sáng như tia bão. Nếu hai tia rơi vào vùng của cùng một cột, cột hút tia đầu và vỡ, tia thứ hai đánh mục tiêu gốc (trường hợp biên của GDD 4.4).
6. Trúng tia thì công trình vỡ; có R14 thì quá nhiệt.
7. Đóng băng trùm trong 5 giây nạp sẽ ngắt cả 3 tia. Ngưỡng 50% đã dùng xong, nên kỹ năng không chạy lại.

Mục tiêu dễ đoán là cố ý: người chơi biết công trình mạnh nhất sẽ bị nhắm, nên đặt Cột thu sáng hoặc giữ Tháp làm lạnh cạnh nó.

### Q6. Nghiên cứu dùng cờ tạm (quyết định về cách làm)

`Assets/_Game/Data/Research/ResearchFlags.asset` (ScriptableObject) giữ các cờ R07, R08, R10, R14, R17, R20, R24. Mạng nghiên cứu đầy đủ là việc riêng. Không sửa GDD.

## Hệ thống bị ảnh hưởng

| Hệ thống | Ảnh hưởng | Việc cần làm |
|---|---|---|
| Data WhitePlains | Thêm `sunrod` | Sửa `map_white_plains_layout.json` |
| Data Harbor, OldTown, Observatory | Cũng thiếu `sunrod` dù R07 mở từ màn 2 | Ngoài phạm vi; chốt sau |
| Đặt công trình | Thêm chế độ `Plots` | `MapDefinition.placementMode`, `BuildPlot` (giai đoạn 1 và 2) |
| Bão mặt trời | Thêm ngày cấm | `MapDefinition.stormBlockedDays`, `StormScheduler` (giai đoạn 4) |
| Trùm 4 | Quy tắc chọn mục tiêu | Trait `PrismMultiFocus` (giai đoạn 6) |
| Nghiên cứu | Cờ tạm | `ResearchFlags` (giai đoạn 7) |
| GDD v2.0 | 4.5, 4.11, Trùm 4 | Sửa khi được duyệt riêng |

## Tiêu chí chấp nhận

- [ ] `towersAllowed` của WhitePlains có `sunrod`, và Cột thu sáng hiện trong danh sách xây của màn 4 khi cờ R07 bật.
- [ ] Ở màn 4, chỉ bấm xây được trên 11 nền móng; ô trống ngoài nền không xây được.
- [ ] Mỗi nền chỉ chứa một công trình; công trình đặt đúng `towerPivot`.
- [ ] Qua 1000 lần tung với seed cố định, không có bão vào ngày 6 hay 12; các ngày khác vẫn có bão ở khoảng 15% và vẫn đúng 2 ngày hồi.
- [ ] R05 báo 0% ở đêm trước ngày 6 và ngày 12.
- [ ] Với 5 công trình cấp 3, 2, 2, 1, 0, Hội tụ đa điểm đánh dấu đúng cấp 3 và hai cấp 2; hai cấp 2 hòa thì chọn cái gần trùm hơn.
- [ ] Với 2 công trình, Hội tụ đa điểm đánh cả 2 và không lỗi.
- [ ] Đóng băng trùm trong lúc nạp thì không công trình nào bị ảnh hưởng.
- [ ] Không hồi quy: `SampleScene` và các PlayMode test hiện có vẫn pass; `Convergence` của Sáp thấu kính thường vẫn chạy như cũ.

## Có cần sửa GDD không?

Có, trong `Docs/Final Project/Guardian of Dawn - Game Design Document v2.0.md`: mục 4.5 (màn 4 dùng nền móng dựng sẵn), mục 4.11 (ngày cấm bão), Trùm 4 (quy tắc chọn mục tiêu của Hội tụ đa điểm).
