# MapExport

Xuất lại art của một bản đồ từ `Docs/Final Project/Guardian of Dawn - Map Prototype.html` sau khi sửa prototype.

```
python tools/MapExport/export_map.py <số map> <Folder> <prefix>
python tools/MapExport/export_map.py 1 Outskirts outskirts
```

Script mở prototype bằng Chrome headless ở tỉ lệ 4× (2560×1536), ghi đè `background`, `wall_lv0..3`, `plots` PNG trong `Assets/Art/Maps/<Folder>/`, và cập nhật `towerPlots`, `buildZone`, `previewTowersByWallLevel` trong `layout.json` (các trường khác giữ nguyên). Cần Google Chrome cài ở đường dẫn mặc định.

Bản đồ dựng từ ảnh vẽ tay (có `art` trong `MAPS`, hiện là map 5) xuất theo cách khác: ảnh nền là ảnh vẽ, mỗi lớp `wall_lv` là cả tiền đồn ở cấp đó (tường, tháp, cổng, công trình bên trong, cờ đứng yên), lớp `plots` để trống vì nền móng đã vẽ sẵn. Script ghi thêm `routes`, `grid` (ô `#` quanh cổng), `lights`, `fires`, `beacons`, `ambient.crowPerches` và `props` vào layout.json.

Sau khi xuất, dựng lại scene trong Unity: chọn `Assets/_Game/Data/Levels/<Map>.asset` → **Guardian Of Dawn > Levels > Build Selected Level Scene**.
