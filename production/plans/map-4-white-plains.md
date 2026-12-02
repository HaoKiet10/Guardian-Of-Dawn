# Plan: Màn 4, Đồng bằng trắng (WhitePlains)

Bản nháp ngày 2026-11-29. Viết dựa trên GDD v2 (`Docs/Final Project/Guardian of Dawn - Game Design Document v2.0.md`, các mục 3.1 đến 3.5, 4.4 đến 4.12, 5.3, 5.4), tài liệu `Docs/Final Project/Level Flow - Map 1.md`, `Assets/Art/Maps/WhitePlains/README.md` và code trên `main` ở commit `9b95a33`.

Mọi con số đánh dấu "đề xuất" là điểm khởi đầu để cân bằng qua playtest, không phải số chốt.

## 1. Màn 4 cần cho người chơi trải nghiệm gì

Màn 4 dạy một điều: công trình cũng có thể chết, và người chơi phải bảo vệ chúng khỏi ánh sáng. Sáp thấu kính đứng cạnh công trình để hội tụ, bão mặt trời đánh 15% số ngày, và trùm Lăng Kính Sống hội tụ lên nhiều công trình cùng lúc. Ba hướng tấn công làm phòng tuyến mỏng đi, nên người chơi không thể phủ đều mọi lối mà phải chọn.

| Thông số | Giá trị | Nguồn |
|---|---|---|
| Số ngày | 12, ngày 12 là trùm | GDD 5.3, `layout.json` |
| Hướng tấn công | 3: Hướng 1 (rìa trên), Hướng 2 (rìa trái), Hướng 3 (rìa phải, qua cầu gỗ) | GDD 5.4 |
| Độ dài lối (ô lưới) | 30, 25, 25 | README WhitePlains |
| Bậc quái | 1 đến 4; bậc mới là Sáp thấu kính, biến thể mới là Sáp gương | GDD 5.3 |
| Bão | 15% mỗi ngày, tối đa 1 cơn, 2 ngày hồi sau mỗi cơn | GDD 4.4, 4.11 |
| Đất xây | Vừa; 11 nền móng dựng sẵn | README WhitePlains |
| Trùm | Lăng Kính Sống | GDD 5.3 |
| Phần thưởng | NL4, Lõi khúc xạ | GDD 5.3 |
| Thời lượng dự kiến | 30 đến 40 phút | GDD 5.3 |

## 2. Hiện trạng

### Đã có, dùng lại được

Art của bản đồ đã đủ: ảnh nền, 4 lớp tường, lớp nền móng và `map_white_plains_layout.json` (3 route theo unit, 11 `towerPlots` có `towerPivot`, `buildZone`, đạo cụ, 22 đèn, điểm hoạt ảnh nền). Trùm cũng có đủ sprite trong `Assets/Art/Wax/Prism/` (walk, focus, multi_focus, open_core, mirror_skin, hit, die) và VFX trong `Assets/Art/VFX/` (`vfx_prism_charge_beam`, `vfx_prism_target_marker`, `vfx_prism_core_glow`, `vfx_prism_mirror_glint`, `vfx_lens_beam`, `vfx_lens_charge_bar`, `vfx_mirror_reflect`).

Về code và data:

- `Wax` có `Init(definition, path)`, sự kiện `Died`, `TakeHit`, `HoldPosition`, và hệ trait (`WaxTrait`, `WaxTraitInstance` với `OnUpdate` và `ModifyHit`).
- Trait `Convergence` (`Scripts/Wax/Traits/Convergence.cs`) đã làm đúng hội tụ của GDD 4.4: đứng cạnh công trình 5 giây thì gọi `LightningRod.Redirect(target).Shatter()`, và bị đóng băng thì reset.
- Trait `Mirror` giảm 50% sát thương loại `Bullet`, không đụng tới lửa, điện hay sát thương lan.
- `Structure` có `Shatter()` (về `Rubble`, mất cấp), `Rebuild()`, `Upgrade()`, `NextUpgradeCost`. `StructureState` hiện chỉ có `Active` và `Rubble`.
- `LightningRod.Redirect` đã xử lý Cột thu sáng hút tia.
- `Wall` có một thanh máu chung, `TakeDamage`, `Heal`, sự kiện `Destroyed`.
- `WaxPath` là danh sách waypoint kèm tham chiếu tới `Wall`.
- Data: `Lens Wax` (35 máu, trait Convergence), `Mirror Wax` (30 máu, trait Mirror), `Source Wax 4` (550 máu, hiện chỉ có trait Convergence). Theo GDD 3.1, "Dị Thể Sáp nguồn" chính là trùm, nên `Source Wax 4` là Lăng Kính Sống.
- 11 tháp có prefab và 3 đội lính. PlayMode tests nằm ở `Assets/_Game/Tests/PlayMode/` với `GameplayTestBase`.

### Chưa có

Những hệ thống dưới đây chưa có trong code, và mọi bản đồ đều cần chúng, không riêng màn 4:

1. Đọc `layout.json` và dựng màn. Hiện chỉ có `SampleScene`, đặt waypoint bằng tay.
2. Xây tháp trên nền móng, trừ tiền, dỡ, xây lại.
3. Kinh tế: tài nguyên, mẫu vật M1 đến M5, nguyên liệu NL.
4. Chu kỳ đêm, bình minh, ngày, cùng điều kiện thắng và thua của màn.
5. Wave spawner thật có bể quái và nhiều lối. `TestWaveSpawner` chỉ chạy một danh sách cố định trên một lối.
6. Bão mặt trời.
7. Nghiên cứu.
8. Khung trùm: kỹ năng theo ngưỡng máu, thanh máu trùm.
9. HUD.

Vì vậy, phần lớn công sức của màn 4 nằm ở khung chung (giai đoạn 1 đến 4). Phần riêng của màn 4 là bảng đợt quái, mini-boss và trùm (giai đoạn 5 và 6).

## 3. Quyết định cần chốt trước khi code

| # | Câu hỏi | Đề xuất | Ảnh hưởng tới |
|---|---|---|---|
| Q1 | `towersAllowed` trong `map_white_plains_layout.json` thiếu Cột thu sáng, trong khi GDD 4.4 và phần trùm 4 dùng nó làm lời giải cho hội tụ | Thêm `sunrod` vào danh sách. Nhiều khả năng đây là lỗi data | Giai đoạn 1, 5, 6 |
| Q2 | Chỉ xây trên 11 nền móng (README, ghi là đề xuất) hay đặt tự do (GDD 4.5) | Dùng nền móng cho bản đầu vì art và layout đã làm theo cách này, rồi cập nhật GDD 4.5 cho khớp | Giai đoạn 2 |
| Q3 | Làm khung chung rồi mới tới màn 4, hay làm một bản màn 4 chạy riêng để demo nhanh | Làm khung chung. Bản chạy riêng phải viết lại khi làm màn 1 đến 3 và màn 5 | Toàn bộ thứ tự |
| Q4 | Bão có được rơi vào ngày mini-boss (6) và ngày trùm (12) không | Không. GDD không cấm, nhưng trùm 4 đã có Hội tụ đa điểm phá 3 công trình, cộng thêm bão thì quá nặng | Giai đoạn 4 |
| Q5 | Hội tụ đa điểm chọn 3 công trình nào | 3 công trình đang hoạt động có cấp cao nhất; hòa thì chọn cái gần trùm hơn. Người chơi đoán được, nên chuẩn bị được | Giai đoạn 6 |
| Q6 | Nghiên cứu làm đầy đủ hay tạm dùng cờ | Tạm dùng cờ `ResearchFlags` (ScriptableObject) cho R07, R10, R14, R17, R24. Mạng nghiên cứu đầy đủ là việc riêng | Giai đoạn 7 |

## 4. Các giai đoạn

Mỗi giai đoạn có danh sách việc, test cần viết và điều kiện coi là xong. Cỡ việc: S là dưới 1 ngày, M là 1 đến 3 ngày, L là trên 3 ngày.

### Giai đoạn 1: Dựng màn từ `layout.json` (M)

Mục tiêu: mở scene `WhitePlains.unity` thấy đúng bản đồ, có 3 lối đi và tường; quái đi được trên cả 3 lối.

Việc cần làm:

1. Tạo `Scripts/Map/MapDefinition.cs` (ScriptableObject) chứa: tên, số ngày, số hướng, sprite nền, 4 sprite tường, sprite nền móng, danh sách route (mỗi route là tên và mảng `Vector2`), danh sách nền móng (`order`, `rectUnits`, `towerPivot`), danh sách tháp được phép, xác suất bão, đèn (vị trí, màu, bán kính, `blinkMs`).
2. Tạo `Editor/MapLayoutImporter.cs`: menu "Tools > Maps > Import Layout", đọc `map_<tên>_layout.json` rồi ghi ra `Data/Maps/<Tên>.asset`. `JsonUtility` không đọc được mảng lồng kiểu `[[7, 11.5], ...]`, nên có hai cách: thêm package `com.unity.nuget.newtonsoft-json`, hoặc viết một parser nhỏ cho đúng các trường cần. Mình nghiêng về Newtonsoft vì nó chỉ chạy trong Editor và đỡ phải tự viết parser. Game lúc chạy chỉ đọc file `.asset`.
3. Tạo `Scripts/Map/MapBuilder.cs`: nhận `MapDefinition` rồi dựng nền ở (0, 0), lớp nền móng, 4 lớp tường (chỉ bật lớp đúng cấp tường), một `Wall` dùng chung, và 3 `WaxPath` sinh từ route, cả 3 cùng trỏ vào `Wall` đó. Sorting theo thứ tự trong README Maps: nền, nền móng, tường, rồi tháp và quái sort theo trục Y.
4. `WaxPath` hiện lấy waypoint từ `Transform[]`. Cần thêm cách khởi tạo từ mảng `Vector2` (ví dụ `WaxPath.SetPoints(Vector2[])`) để không phải sinh hàng chục GameObject.
5. Tạo scene `Assets/Scenes/WhitePlains.unity` chứa camera vừa khung 20×12 unit và `MapBuilder`.
6. Sửa `towersAllowed` theo kết quả Q1.

Test (EditMode hoặc PlayMode):

- Import WhitePlains ra 3 route, 11 nền móng, 12 ngày.
- Điểm cuối của mỗi route nằm trong khoảng 1 unit quanh tường.
- `MapBuilder` sinh đúng 3 `WaxPath`, cả 3 trỏ vào cùng một `Wall`.
- Một con `Standard Wax` thả vào mỗi lối đều tới được tường.

Xong khi: test pass, và có screenshot scene với 3 lối được vẽ gizmo, lưu vào `production/qa/evidence/`.

### Giai đoạn 2: Xây trên nền móng và kinh tế tối thiểu (M)

Mục tiêu: ban đêm người chơi bấm vào nền móng, chọn tháp, trả tiền, và tháp xuất hiện đúng `towerPivot`.

Việc cần làm:

1. `Scripts/Economy/Wallet.cs`: tài nguyên (int), mẫu vật theo loại (M1 đến M5), sự kiện `Changed`. Không viết singleton; truyền qua tham chiếu để test được (theo coding standards của repo).
2. Khi quái chết, cộng `WaxDefinition.ResourceDrop` vào ví. Thêm trường `sampleType` vào `WaxDefinition` để quái rơi mẫu vật đúng loại (Sáp thấu kính và Sáp gương rơi M4).
3. `Scripts/Building/BuildPlot.cs`: một nền móng có trạng thái trống, có tháp hoặc có đống đổ nát. `BuildController` xử lý chọn nền, kiểm tra tiền và tháp có được phép không, đặt prefab tại `towerPivot`.
4. Giới hạn số tháp theo cấp tường. README ghi bản mẫu đặt 3/5/7/9 tháp theo cấp tường, còn GDD không có giới hạn này. Đề xuất: giữ 3/5/7/9 làm tham số trong `MapDefinition`; mặc định tắt giới hạn cho tới khi chốt.
5. Dỡ tháp hoàn 50% giá xây, không hoàn tiền nâng cấp. Xây lại đống đổ nát tốn 50% giá xây, còn 25% nếu có R17 (GDD 4.4, 4.5, 4.8).
6. Nối `Structure.Upgrade()` với ví: trừ `NextUpgradeCost`. Comment trong `Structure.cs` đã ghi chờ phần kinh tế.
7. Thêm `startingResources` vào `MapDefinition`. GDD chưa có số; cần game designer chốt.

Test:

- Đủ tiền thì xây được; thiếu tiền thì không xây và báo lý do.
- Không xây được trên nền đã có tháp hoặc có đống đổ nát.
- Xây lại tốn đúng 50%, và 25% khi bật cờ R17.
- Dỡ tháp hoàn đúng 50% giá xây.
- Quái chết thì ví tăng đúng `ResourceDrop` và đúng loại mẫu vật.

Xong khi: test pass, và có screenshot lúc xây tháp trên nền móng của WhitePlains.

### Giai đoạn 3: Chu kỳ ngày và wave spawner (L)

Mục tiêu: chơi được trọn 12 ngày theo vòng đêm, bình minh, ngày; thua khi tường vỡ.

Việc cần làm:

1. `Scripts/Flow/DayCycle.cs`: máy trạng thái `Night`, `Dawn`, `Day`, `Won`, `Lost`. Đêm không giới hạn thời gian và kết thúc khi bấm "Đón bình minh". Bình minh kéo dài vài giây, phát cảnh báo hướng tấn công, bão và trùm. Ngày kết thúc khi quái của đợt chết hết (GDD 3.4).
2. `Scripts/Waves/WaveDefinition.cs` (ScriptableObject, một asset cho mỗi ngày) gồm: tổng số quái, lối nào mở và tỉ lệ chia giữa các lối, bể quái (danh sách `WaxDefinition` kèm trọng số), danh sách quái cố định (mini-boss, trùm, hộ tống), khoảng cách giữa các lượt sinh, kích thước nhóm.
3. `Scripts/Waves/WaveSpawner.cs` thay `TestWaveSpawner`: dựng hàng đợi sinh quái từ `WaveDefinition`, chọn quái theo trọng số bằng `System.Random` được truyền vào (để test cố định seed), và báo `WaveCleared` khi quái cuối cùng chết. Đếm cả quái sinh ra giữa trận, ví dụ Sáp vụn tách ra từ `SplitOnDeath`, nếu không thì ngày sẽ kết thúc sớm.
4. `Scripts/Map/MapSession.cs`: giữ tiến độ ngày, ví và tham chiếu tường. Ngày cuối mà trùm chết và quái hết thì chuyển sang `Won` và trao NL4. Tường `Destroyed` thì chuyển sang `Lost` và chơi lại từ ngày 1 (GDD 4.7, không có checkpoint giữa màn).
5. `TestWaveSpawner` giữ lại cho scene test cũ, hoặc xóa sau khi các test chuyển sang `WaveSpawner`.

Test:

- Cùng seed thì cùng thành phần đợt.
- Lối không mở thì không có quái.
- `WaveCleared` chỉ bắn khi quái tách ra từ `SplitOnDeath` cũng đã chết.
- Tường về 0 thì vào trạng thái `Lost`.
- Ngày 12 diệt trùm thì vào `Won` và ví có NL4.

Xong khi: test pass và chơi được từ ngày 1 tới ngày 12 bằng data tạm.

### Giai đoạn 4: Bão mặt trời và trạng thái quá nhiệt (M)

Mục tiêu: bão chạy đúng GDD 4.4 và 4.11, và Giáp phản quang (R14) hoạt động với cả bão lẫn hội tụ.

Việc cần làm:

1. `Scripts/Storm/StormScheduler.cs`: đầu mỗi đêm tung bão cho ngày mai theo `MapDefinition.stormChance` (0.15 cho màn 4), có 2 ngày hồi, và tôn trọng danh sách ngày cấm bão (Q4). Kết quả được lưu lại để R05 và R18 dự báo đúng.
2. `Scripts/Storm/SolarStorm.cs`: giữa ngày chọn 1 công trình (60%) hoặc 2 công trình (40%), hiện vòng đánh dấu 10 giây, rồi gọi `LightningRod.Redirect(target)`. Nếu tiền đồn chưa có công trình nào thì tia đánh xuống ô đất trống, không gây ảnh hưởng.
3. Thêm `StructureState.Overheated`. Tách đường "bị ánh sáng đánh" ra thành `Structure.HitByLight()`: có R14 thì quá nhiệt tới đêm và giữ cấp, không có R14 thì `Shatter()`. Công trình đang quá nhiệt mà bị đánh lần nữa trong ngày thì vỡ (GDD 4.4). Sửa `Convergence` gọi `HitByLight()` thay vì `Shatter()`.
4. Đầu đêm, mọi công trình đang quá nhiệt trở lại `Active`.

Test:

- Cùng seed thì cùng lịch bão; không có 2 cơn trong vòng 2 ngày; không có bão vào ngày cấm.
- Cột thu sáng hút tia, và hai tia cùng nhắm vào vùng một cột thì chỉ tia đầu bị hút.
- Có R14 thì công trình quá nhiệt, giữ cấp và tự hồi lúc đêm; trúng lần hai thì vỡ.
- Sáp thấu kính hội tụ cũng đi qua `HitByLight()`.

Xong khi: test pass, và có screenshot vòng đánh dấu bão cùng một công trình đang quá nhiệt.

### Giai đoạn 5: Nội dung 12 ngày của màn 4 (M)

Mục tiêu: 12 asset `WaveDefinition` theo nhịp răng cưa của tài liệu Level Flow, cộng một mini-boss.

Nhịp đề xuất. GDD 4.6 cố định một điểm: bậc mới vào bể từ ngày 3 của bản đồ. Phần còn lại là đề xuất.

| Ngày | Phần | Lối mở | Nội dung | Dạy hoặc kiểm tra | Cường độ |
|---|---|---|---|---|---|
| 1 | Đoạn 1 | Hướng 1 | Bậc 1 đến 3 quen thuộc, số ít | Làm quen bản đồ và nền móng | Rất thấp |
| 2 | Đoạn 1 | Hướng 1, 2 | Bậc 1 đến 3, nhiều hơn | Hai mặt tường cùng bị đánh | Thấp |
| 3 | Đoạn 1 | Cả 3 | Sáp thấu kính đầu tiên (2 đến 3 con, chỉ ở Hướng 1) cùng bậc 1 đến 3 | Hội tụ: dùng Tháp làm lạnh và Cột thu sáng; dùng Thợ săn đuổi | Trung bình |
| 4 | Đoạn 1 | Cả 3 | Sáp thấu kính trên 2 lối | Phải chọn lối cần bảo vệ | Trung bình |
| 5 | Đoạn 1 | Cả 3 | Sáp thấu kính trên cả 3 lối, kèm Sáp hổ để kéo phòng tuyến | Đợt cuối trước nút thắt, khoảng 75% độ khó ngày 6 | Khá cao |
| **6** | **Nút thắt 1** | Cả 3 | **Sáp thấu kính cỡ lớn** cùng Sáp vụn hộ tống, đi Hướng 1 | Đã có cách bảo vệ công trình khỏi hội tụ chưa? | Cao |
| 7 | Nghỉ | Hướng 2, 3 | Đợt nhẹ; đủ M4 để nghiên cứu R14 hoặc R17 | Tiêu phần thưởng | Trung bình thấp |
| 8 | Đoạn 2 | Cả 3 | Sáp gương đầu tiên | Súng máy và Thợ săn yếu đi; chuyển sang lửa, Tháp điện chuỗi, Súng cối | Trung bình |
| 9 | Đoạn 2 | Cả 3 | Sáp gương và Sáp thấu kính trộn | Phối hợp | Khá cao |
| 10 | Đoạn 2 | Cả 3 | Sáp gương, thấu kính và hồi phục | Chống hồi máu cộng bảo vệ công trình | Cao |
| 11 | Đoạn 2 | Cả 3 | Đợt thường lớn nhất, khoảng 75 đến 80% độ khó trùm; cảnh báo trùm lúc bình minh | Kiểm tra toàn bộ phòng tuyến | Cao |
| **12** | **Nút thắt 2** | Cả 3 | **Lăng Kính Sống** đi Hướng 1, hộ tống bậc 1 đến 4 trên 2 lối còn lại | Bảo vệ công trình rồi dồn sát thương lúc lõi mở | Cao nhất |

Ghi chú về nhịp này:

- Ngày 7 nhẹ hơn ngày 6 là cố ý, theo quy tắc 3 của Level Flow.
- Cái mới chỉ xuất hiện sau nút thắt, theo quy tắc 4: Sáp gương ra ngày 8, ngay sau ngày nghỉ.
- Trùm kiểm tra cả hai đoạn, theo quy tắc 5: hội tụ (đoạn 1) và da gương (đoạn 2).
- Ngày 6 dùng một con Sáp thấu kính cỡ lớn, không dùng `Source Wax 4`, vì `Source Wax 4` là trùm.

Việc cần làm:

1. Tạo 12 asset `Data/Waves/WhitePlains/Day01.asset` đến `Day12.asset`.
2. Thêm `Lens Wax Large` vào `Editor/RosterAssetBuilder.cs` (mọi asset quái đều sinh từ đây bằng các lời gọi `Wax(...)`): `isLarge = true`, máu khoảng 8 lần Sáp thấu kính thường (đề xuất 280), `channelTime` của Convergence giữ 5 giây.
3. Viết `Docs/Final Project/Level Flow - Map 4.md` theo khuôn của Map 1, gồm bảng trên và lý do cho từng nút thắt.
4. Cập nhật GDD 5.3 nếu nhịp này được chốt.

Test: một test PlayMode cho mỗi nút thắt. Ngày 6 với Tháp làm lạnh đặt cạnh lối thì Sáp thấu kính cỡ lớn không phá được công trình nào. Ngày 6 không có Tháp làm lạnh hay Cột thu sáng thì có ít nhất một công trình vỡ. Hai test này chứng minh nút thắt thật sự kiểm tra đúng điều nó muốn dạy.

Xong khi: chơi hết 12 ngày được, và có bản playtest đầu tiên ghi lại ngày nào người chơi thua.

### Giai đoạn 6: Trùm Lăng Kính Sống (L)

Mục tiêu: trùm có đủ 4 kỹ năng của GDD 5.3, mọi kỹ năng nguy hiểm báo trước ít nhất 2 giây, và có thanh máu riêng trên HUD.

Khung trùm dùng chung (màn 1, 2, 3 và 5 cũng dùng):

1. Thêm hook `OnHpChanged(float oldHp, float newHp)` vào `WaxTraitInstance`, gọi trong `Wax.TakeHit`.
2. `Scripts/Wax/Traits/HpThresholdSkill.cs`: trait cơ sở có danh sách ngưỡng (ví dụ 0.5), mỗi ngưỡng kích hoạt đúng một lần khi máu giảm qua nó. Nếu một đòn đánh tụt qua nhiều ngưỡng cùng lúc, mọi ngưỡng đó đều kích hoạt theo thứ tự.
3. Thêm cờ `isBoss` vào `WaxDefinition` để HUD hiện thanh máu trùm và để Tháp phóng lưới chỉ làm chậm chứ không trói (GDD 5.3, quy tắc chung của trùm).

Các kỹ năng, mỗi cái là một trait trong `Scripts/Wax/Traits/Boss/`:

| Kỹ năng | Hoạt động | Cảnh báo | Lời giải theo GDD | Cách làm |
|---|---|---|---|---|
| Hội tụ | Khoảng 20 giây một lần: dừng cạnh công trình gần nhất trong tầm (đề xuất 3 unit, Sáp thấu kính thường là 1.2) rồi nạp 5 giây | Tia sáng nạp, `vfx_prism_charge_beam`, sprite `focus` | Tháp làm lạnh ngắt; Cột thu sáng và Giáp phản quang bảo vệ | Trait `PrismFocus`, dùng lại logic của `Convergence` và thêm thời gian hồi. Cho `Convergence` nhận `reach` và `cooldown` từ asset để khỏi viết lại |
| Hội tụ đa điểm | Một lần, ở 50% máu: đánh dấu 3 công trình (chọn theo Q5), nạp 5 giây rồi đánh như tia bão | 3 tia nạp, `vfx_prism_target_marker`, sprite `multi_focus` | Như Hội tụ, cộng Dựng khẩn cấp của Công binh | Trait `PrismMultiFocus` kế thừa `HpThresholdSkill`; mỗi mục tiêu đi qua `LightningRod.Redirect` rồi `HitByLight()` |
| Da gương | Luôn có: giảm sát thương `Bullet` | `vfx_prism_mirror_glint` | Lửa, Tháp điện chuỗi, Súng cối | Dùng lại trait `Mirror`. Tỉ lệ cho trùm là đề xuất, cần cân bằng; mặc định đang là 50% |
| Mở lõi | Trong lúc nạp Hội tụ hoặc Hội tụ đa điểm: nhận gấp đôi sát thương, kể cả `Bullet` | `vfx_prism_core_glow`, sprite `open_core` | Pháo xuyên giáp, Hạ sát của Thợ săn | `ModifyHit` nhân 2 khi đang nạp. Cần chốt thứ tự với Da gương; đề xuất là lõi mở thì bỏ qua Da gương, để có lý do đổi sang súng đạn đúng lúc đó |

Khi chết: chạy sprite `die`, trao NL4 qua `MapSession`, và kết thúc màn. Cảnh truyện tạm thời có thể chỉ là một màn hình chữ.

Việc khác:

1. Sửa dòng `Source Wax 4` trong `Editor/RosterAssetBuilder.cs` (không sửa tay file `.asset`, vì builder sẽ ghi đè): thay trait `convergence` bằng `PrismFocus`, `PrismMultiFocus`, `Mirror`, `OpenCore`; bật `isBoss` (`isLarge` đã bật sẵn). Đổi tên hiển thị "Dị Thể Sáp nguồn, bậc 4" thành "Lăng Kính Sống". Trùm 1 trong builder đã dùng tên riêng "Sáp Nguyên Thủy", nên đổi theo cùng cách.
2. Tháp làm lạnh ngắt được Hội tụ đơn. Với Hội tụ đa điểm, GDD ghi lời giải "như Hội tụ", nên đề xuất cho đóng băng ngắt luôn cả đòn này.

Test:

- Ngưỡng 50% kích hoạt đúng một lần, kể cả khi một đòn tụt từ 60% xuống 40%.
- Đóng băng trong lúc nạp thì không công trình nào vỡ, và lần Hội tụ kế tiếp chờ đủ thời gian hồi.
- Hội tụ đa điểm làm hỏng đúng 3 công trình; nếu có Cột thu sáng trong tầm thì cột hút thay.
- Trong lúc nạp, sát thương nhận vào gấp đôi; ngoài lúc nạp thì đạn bị Da gương giảm.
- Có R14 thì 3 công trình bị Hội tụ đa điểm quá nhiệt chứ không vỡ.

Xong khi: test pass, và có screenshot trùm đang nạp tia với lõi phát sáng và 3 vòng đánh dấu.

### Giai đoạn 7: Nghiên cứu liên quan tới màn 4 (S nếu dùng cờ)

Mục tiêu: các lời giải mà màn 4 cần đều bật được.

Màn 4 dựa vào các nút từ tầng trước: R07 Cột thu sáng (tầng 2), R08 Công binh (tầng 2), R10 Tháp làm lạnh (tầng 3), R20 Tháp điện chuỗi (tầng 1). M4 mở thêm R14 Giáp phản quang, R17 Xưởng dã chiến, R24 Pháo xuyên giáp (R24 còn cần cả M3). Theo nhịp ở giai đoạn 5, M4 bắt đầu rơi từ ngày 3, nên R14 hoặc R17 mua được quanh ngày 7.

Việc cần làm:

1. Tạo `Data/Research/ResearchFlags.asset` với các cờ R07, R08, R10, R14, R17, R20, R24.
2. `BuildController` ẩn tháp chưa mở. `Structure.HitByLight()` đọc R14. Giá xây lại đọc R17.
3. Khi vào màn 4 trong chế độ test, bật sẵn các cờ của tầng 1 đến 3, giống trạng thái của người chơi sau màn 3.

Test: tắt R10 thì không xây được Tháp làm lạnh; bật R14 thì công trình quá nhiệt thay vì vỡ (dùng chung test với giai đoạn 4).

### Giai đoạn 8: HUD tối thiểu (M)

Mục tiêu: người chơi đọc được tình hình mà không cần mở Inspector.

Cần có:

- Thanh máu tường.
- Bộ đếm ngày "Ngày 4/12", có dấu trùm ở ngày 12.
- Ví: tài nguyên và mẫu vật.
- Nút "Đón bình minh".
- Banner bình minh: hướng tấn công, cảnh báo bão, cảnh báo trùm hôm trước.
- Vòng đánh dấu bão có đếm ngược 10 giây.
- Thanh nạp hội tụ trên đầu Sáp thấu kính (`vfx_lens_charge_bar`).
- Thanh máu trùm.
- Màn hình thua với dòng chữ "Dawnhold đã thất thủ" và màn hình thắng có NL4.
- Tạm dừng và tốc độ ×2 ban ngày (GDD 3.4).

Xong khi: có screenshot từng màn hình trong `production/qa/evidence/` (bắt buộc với story UI theo coding standards).

### Giai đoạn 9: Hiệu ứng nền và ánh sáng (M, ưu tiên thấp)

Theo README WhitePlains:

- 22 đèn Light 2D ban đêm (`lights`, có `blinkMs`) và 1 đèn hiệu nhấp nháy đỏ.
- Đèn trên trụ tường cấp 3.
- 7 chỗ quạ đậu; quạ bay đi khi quái tới gần.
- 3 cối xay gió quay cánh tại (12.75, 11.09), (1.25, 6.59), (18.25, 6.59). Cối xay chỉ vẽ trong code, không có trong ảnh nền.
- Sóng và bọt biển, mặt biển lấp lánh, mây phản chiếu trên ô ruộng còn nước, vệt nắng quét ngang ruộng khoảng 11 giây một lần, bụi muối bay.
- Người đi lại trong tiền đồn và lính gác tuần trên tường.

Phần này không ảnh hưởng tới gameplay, nên làm sau cùng hoặc giao cho technical artist làm song song từ giai đoạn 3.

### Giai đoạn 10: Kiểm thử và playtest

1. Chạy toàn bộ PlayMode tests sau mỗi giai đoạn.
2. Playtest màn 4 với trạng thái giả lập "vừa xong màn 3". Ghi lại: ngày thua, công trình mất vì hội tụ và vì bão, lối nào bị bỏ trống, thời gian chơi (mục tiêu 30 đến 40 phút).
3. Dấu hiệu cần chỉnh. Thua ở ngày 6 hoặc 12 là đúng ý đồ. Thua giữa một đoạn (ngày 4, 9, 10) nghĩa là đoạn đó dốc quá (tài liệu Level Flow, mục "How to use it during production"). Nếu không ai dùng Tháp làm lạnh hay Cột thu sáng mà vẫn qua ngày 6, nút thắt chưa kiểm tra được gì.
4. Ghi kết quả bằng skill `/playtest-report`.

## 5. Thứ tự và phụ thuộc

```mermaid
flowchart LR
    Q["Chốt Q1 đến Q6"] --> G1["1 · Dựng màn"]
    G1 --> G2["2 · Xây + kinh tế"]
    G1 --> G3["3 · Chu kỳ ngày + spawner"]
    G2 --> G4["4 · Bão + quá nhiệt"]
    G3 --> G4
    G2 --> G7["7 · Cờ nghiên cứu"]
    G3 --> G5["5 · 12 đợt màn 4"]
    G4 --> G5
    G4 --> G6["6 · Trùm"]
    G3 --> G6
    G7 --> G5
    G5 --> G10["10 · Playtest"]
    G6 --> G10
    G3 --> G8["8 · HUD"]
    G8 --> G10
    G1 --> G9["9 · Hiệu ứng nền"]
```

Đường găng là 1, 3, 4, 6, 10. Giai đoạn 2 và 7 chạy song song với 3. Giai đoạn 9 tách hẳn, ai rảnh thì làm.

Nếu chỉ có 2 người: một người làm 1, 3, 5, người kia làm 2, 4, 7. Sau đó cả hai cùng làm 6, rồi 8.

## 6. Rủi ro

| Rủi ro | Hậu quả | Cách giảm |
|---|---|---|
| Ba lối cộng với hội tụ cộng với bão quá nặng | Người chơi mất công trình liên tục, thấy bất công | Cấm bão ngày 6 và 12 (Q4); Sáp thấu kính chỉ vào 1 lối ở ngày 3; có số liệu playtest trước khi tăng độ khó |
| Hội tụ đa điểm phá 3 công trình cấp cao cùng lúc | Cú phạt quá lớn, khó gỡ | R14 và R17 phải mua được trước ngày 12; Dựng khẩn cấp của Công binh; báo trước 5 giây |
| Bể quái ngẫu nhiên làm test không ổn định | Test lúc pass lúc fail | Truyền `System.Random` có seed vào `WaveSpawner` và `StormScheduler`; không gọi `UnityEngine.Random` trong logic |
| Khung chung kéo dài, màn 4 chậm có thứ chơi được | Không có gì để playtest sớm | Hết giai đoạn 3 thì chơi được 12 ngày bằng data tạm, chưa cần HUD đẹp |
| Data quái sinh bằng `RosterAssetBuilder` (đã kiểm tra: mọi asset quái, kể cả `Source Wax 4`, đều sinh từ đây) | Sửa tay file `.asset` sẽ bị ghi đè khi chạy lại builder | Mọi thay đổi data quái đều sửa trong builder rồi chạy lại builder |

## 7. Ngoài phạm vi của plan này

- Mạng nghiên cứu đầy đủ (UI, cây nút, chi phí). Plan này chỉ dùng cờ.
- Lưu và tải giữa màn (GDD 4.12).
- Bản đồ chiến dịch và cảnh truyện chương 4.
- Cấp bậc và XP của đội lính.
- Âm thanh.
- Màn 1, 2, 3 và 5. Khung ở giai đoạn 1 đến 4 dùng được cho các màn đó, nhưng nội dung của chúng là việc riêng.
