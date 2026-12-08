# Guardian of Dawn

*Hằng tinh đã phản bội. Bóng tối là tuyến phòng thủ cuối cùng.*

Game thủ thành 2D theo chiến dịch, làm bằng Unity. Ban đêm xây và nâng cấp công trình trên các nền móng; bình minh tới, Dị Thể Sáp tràn vào theo các lối đi; giữ tường thành qua hết số ngày của bản đồ để thắng.

## Chạy game

1. Cài **Unity 6000.6.3f1** qua Unity Hub (đúng bản trong `ProjectSettings/ProjectVersion.txt`).
2. Unity Hub → **Add → Add project from disk** → chọn thư mục gốc của repo (thư mục chứa `Assets/`, `Packages/`, `ProjectSettings/`).
3. Mở project, vào `Assets/Scenes/Menus/`, double-click **MainMenu**, bấm **▶ Play** → **Chiến dịch mới**.

Muốn vào thẳng màn chơi: mở `Assets/Scenes/Harbor/Harbor.unity` rồi bấm Play. Ở tab **Game**, chọn độ phân giải **Full HD (1920x1080)** để thấy đúng bố cục.

Điều khiển (GDD 9.3): chuột trái chọn nền móng và bấm nút; chuột phải bỏ chọn; **Enter** đón bình minh; **Esc** hoặc **Space** tạm dừng.

## Cấu trúc thư mục

```
Assets/
├── _Game/                         mọi thứ của game
│   ├── Runtime/                   code chạy trong game (GuardianOfDawn.asmdef)
│   │   ├── Combat/                sát thương, hiệu ứng trạng thái
│   │   ├── Common/                tiện ích dùng chung (Ease, SortOrder)
│   │   ├── Wax/        Traits/    Dị Thể Sáp và đặc tính
│   │   ├── Structures/            công trình (tháp)
│   │   ├── Squads/                đội lính
│   │   ├── Wall/                  tường thành
│   │   ├── Level/                 vòng chơi: LevelRun, LevelDefinition, nền móng, camera
│   │   ├── Presentation/          hình ảnh: sprite tháp và quái, hiệu ứng
│   │   └── UI/
│   │       ├── Menu/              menu chính
│   │       └── Hud/               giao diện trong trận
│   ├── Editor/                    công cụ chỉ chạy trong Unity Editor (GuardianOfDawn.Editor.asmdef)
│   │   └── Builders/
│   │       ├── Shared/            UiKit (font, nút, màu dùng chung), MiniJson
│   │       ├── Menu/              dựng scene menu chính
│   │       ├── Levels/            dựng màn chơi từ thư mục map
│   │       └── Roster/            tạo dữ liệu tháp, quái, đội lính
│   ├── Data/                      dữ liệu (.asset), chỉnh trong Inspector
│   │   ├── Structures/  Wax/  WaxTraits/  Squads/
│   │   ├── Levels/                một file cho mỗi bản đồ: ngày, đợt quái, tháp, tường
│   │   └── Presentation/          Wax Art Library (sprite và hiệu ứng của quái)
│   ├── Prefabs/
│   │   ├── Structures/  Wax/  Squads/    prefab gốc, làm tay
│   │   └── Generated/             prefab có art do công cụ sinh ra, đừng sửa tay
│   ├── UI/                        Fonts/, Sprites/, Backgrounds/
│   └── Tests/
│       ├── EditMode/              kiểm tra dữ liệu bản đồ, chạy không cần Play
│       └── PlayMode/              kiểm tra lối chơi
├── Scenes/
│   ├── Menus/MainMenu.unity       scene mở đầu
│   ├── Outskirts/Outskirts.unity  bản đồ 1, Ngoại ô
│   ├── Harbor/Harbor.unity        bản đồ 2, Cầu cảng
│   └── Sandbox/SampleScene.unity  bãi thử
├── Art/                           hình vẽ: Maps/, Towers/, Wax/, Squads/, VFX/ (mỗi thư mục có README riêng)
└── Editor/                        tự cắt sprite khi import (Map/Tower/UnitSpriteImporter)
```

Ngoài `Assets/`:

- `Docs/`: GDD, art bible (`Docs/Art/art-bible.md`), danh mục asset, bản mẫu bản đồ chạy trên trình duyệt (`Docs/Final Project/Guardian of Dawn - Map Prototype.html`)
- `Tools/`: script dựng art (`Tools/ArtGen/`, `Tools/TowerMockups/`), mỗi thư mục có README

## Quy ước

- **Di chuyển hoặc đổi tên file trong cửa sổ Project của Unity**, không dùng Finder hay Explorer. Unity giữ file `.meta` (mã GUID) đi cùng, nên các liên kết trong scene và prefab không bị gãy.
- **Code chia theo hệ thống của game**, không theo map. Thứ dùng chung cho mọi bản đồ (tháp, quái, HUD) nằm một chỗ; chỉ dữ liệu, scene và art là tách theo bản đồ.
- **Số liệu cân bằng để trong `Assets/_Game/Data/`**, chỉnh trong Inspector, không ghi cứng trong code.
- **Không sửa tay phần hình** của prefab tháp và quái trong `Assets/_Game/Prefabs/Structures/` và `Wax/` (các component `…Visual`, con `Head`, `Art`, thanh máu), và scene trong `Assets/Scenes/<Bản đồ>/`: công cụ dựng sẽ ghi đè. Muốn đổi bố cục thì sửa dữ liệu hoặc công cụ rồi dựng lại.
- Scene mới chỉ vào được trong game khi có trong danh sách build: **File → Build Profiles → Scene List**. Công cụ dựng màn chơi tự thêm.

## Thêm một bản đồ mới

Mỗi bản đồ cần 3 thứ: thư mục art, file dữ liệu và scene. Hai thứ sau được tạo tự động.

1. **Art**: tạo `Assets/Art/Maps/<TênMap>/` gồm ảnh nền, lớp nền móng, 4 lớp tường và `map_<tên>_layout.json`, theo quy cách trong `Assets/Art/Maps/README.md`. Cả 5 bản đồ của GDD đã có sẵn art.
2. **Tạo màn chơi**: trong cửa sổ Project, chuột phải vào thư mục map → **Guardian Of Dawn → New Level From This Map**. Công cụ sẽ:
   - tạo `Assets/_Game/Data/Levels/<TênMap>.asset` từ layout: tên, số ngày, tháp được dùng, cấp tường, và đợt quái khởi đầu theo lịch GDD 4.6 (bậc mới từ ngày 3, biến thể từ giữa bản đồ, trùm ngày cuối);
   - dựng `Assets/Scenes/<TênMap>/<TênMap>.unity` và thêm vào danh sách build.
3. **Cân bằng**: chọn file `.asset` ở bước 2, chỉnh trong Inspector (số quái, khoảng cách, máu theo ngày, tài nguyên, giá nâng tường).
4. **Kiểm tra**: **Window → General → Test Runner → EditMode → Run All**. Bộ test kiểm tra mọi bản đồ: đọc được layout, đủ lớp art, nền móng nằm trong bản đồ, lối đi kết thúc ở tường.

Dựng lại scene sau khi đổi art hoặc layout: chọn file `.asset` của bản đồ → chuột phải → **Guardian Of Dawn → Build Level Scene**, hoặc menu **Guardian Of Dawn → Levels → Build All Level Scenes**.

### Thêm một công trình vào thanh xây

Danh sách công trình mà bản đồ có thể dùng nằm trong `Assets/_Game/Editor/Builders/Levels/TowerCatalog.cs`: mã trong layout (`mg`, `flame`…), prefab, thư mục art, vị trí đầu súng, mô tả hiện khi rê chuột. Hiện có 11 công trình: Súng máy, Súng phun lửa, Súng cối, Tháp gia cố, Tháp điện chuỗi, Tháp phóng lưới, từ bản đồ 3 thêm Tháp làm lạnh, Tháp phun dung môi, Mồi nhiệt, Pháo xuyên giáp, và từ bản đồ 4 thêm Cột thu sáng. Bản đồ có nhiều công trình thì thanh xây chia trang, bấm ‹ › để chuyển.

## Công cụ trong menu Guardian Of Dawn

| Menu | Làm gì |
|---|---|
| Build Main Menu Scene | Dựng lại `Assets/Scenes/Menus/MainMenu.unity` |
| Levels → Build Selected Level Scene | Dựng lại scene của bản đồ đang chọn |
| Levels → Build All Level Scenes | Dựng lại scene của mọi bản đồ trong `Assets/_Game/Data/Levels/` |
| Levels → New Level From Selected Map Folder | Tạo dữ liệu và scene cho thư mục map đang chọn |
| Create Missing Roster Assets | Tạo dữ liệu và prefab tháp, quái, đội lính còn thiếu |

Tạo bản đồ mới mà không cần mở Editor (batch mode):

```
Unity.exe -batchmode -quit -projectPath . -executeMethod GuardianOfDawn.Editor.LevelSceneBuilder.NewFromMapFolderArg -mapFolder Assets/Art/Maps/Observatory -logFile -
```

## Test

**Window → General → Test Runner**:

- **EditMode**: dữ liệu bản đồ và công cụ dựng, chạy trong vài giây.
- **PlayMode**: lối chơi (tháp, quái, nâng cấp, đội lính).

## Tài liệu

- GDD: `Docs/Final Project/Guardian of Dawn - Game Design Document v2.0.docx`
- Art bible: `Docs/Art/art-bible.md`
- Quy cách art: README trong từng thư mục `Assets/Art/*/`
