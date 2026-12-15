# AudioGen: âm thanh tổng hợp của Guardian of Dawn

Toàn bộ nhạc và hiệu ứng âm thanh được **tổng hợp bằng code** (numpy: sóng sin, nhiễu, envelope, reverb tích chập), không dùng sample nào. Seed cố định nên chạy lại luôn ra đúng từng byte.

## Tạo lại

```sh
python3 Tools/AudioGen/gen_audio.py              # tất cả (~15 s)
python3 Tools/AudioGen/gen_audio.py sfx_gun ui_  # chỉ các clip có tên chứa chuỗi này
```

Cần python3 + numpy. File `.wav` (44.1 kHz, 16-bit; nhạc stereo, SFX mono) được ghi thẳng vào `Assets/_Game/Audio/Resources/Audio/`. Quay lại Unity, nó tự import (tạo `.meta`). Cuối lần chạy script in bảng: thời lượng, dung lượng, peak và RMS của từng clip, và độ "nhảy" ở chỗ nối vòng lặp.

Nhạc lặp được render vào một bộ đệm vòng dài đúng một vòng: nốt và đuôi reverb chạy quá cuối sẽ quấn về đầu, mọi bộ lọc/reverb là FFT vòng, nên chỗ nối liền mạch. Mỗi SFX/stinger có fade 5 ms ở hai đầu.

## Các clip và khi nào phát

| Clip | Khi nào |
|---|---|
| `music_menu` | Menu chính; màn hình kết thúc sau stinger thắng/thua |
| `music_night` | Ban đêm (xây dựng): drone trầm, đồng hồ tích tắc, nhịp tim, chuông thưa |
| `music_day` | Ban ngày: trống 126 bpm, bass ostinato Rê thứ, kèn đồng |
| `music_boss` | Ngày cuối (ngày boss, `LevelRun.IsBossDay`): 140 bpm, nặng hơn, có hợp xướng |
| `stinger_dawn` | Bấm "Đón bình minh": cuộn timpani + tù và; nhạc ngày vào sau ~3.6 s |
| `stinger_night` | Ngày kết thúc, màn đêm buông xuống |
| `stinger_boss` | Một Dị Thể Sáp boss xuất hiện trên bản đồ |
| `stinger_victory` / `stinger_defeat` | Thắng bản đồ / tường thành sụp |
| `sfx_gun` | Súng máy bắn (SingleShot) |
| `sfx_mortar` / `sfx_explosion` | Cối bắn đạn / đạn rơi nổ (SplashShell Fired/Landed) |
| `sfx_flame` | Súng phun lửa (ConeSpray) |
| `sfx_tesla` | Tháp Tesla (ChainLightning) |
| `sfx_cryo` | Tháp băng (CryoAura), chỉ khi có quái trong tầm |
| `sfx_net` | Tháp lưới (NetLauncher) |
| `sfx_sniper` | Pháo xuyên (PiercingShot) |
| `sfx_solvent` | Tháp phun dung môi (SolventSprayer) |
| `sfx_shot` | Tháp khác chưa có âm riêng |
| `sfx_wax_death` / `sfx_wax_death_big` | Quái chết / boss chết |
| `sfx_wall_hit` | Quái đánh tường (tối đa 1 lần mỗi 0.6 s); cả đội lính bị xóa sổ |
| `sfx_wall_destroyed` | Tường sụp |
| `sfx_build` / `sfx_upgrade` | Công trình xây (hoặc dựng lại) xong / bấm nâng cấp |
| `sfx_shatter` / `sfx_overheat` | Công trình bị phá thành đống đổ nát / quá nhiệt |
| `sfx_research` | Nghiên cứu xong |
| `sfx_storm_warning` / `sfx_storm_strike` | Bão mặt trời đánh dấu mục tiêu / sét đánh |
| `sfx_soldier_shot` / `sfx_soldier_death` / `sfx_squad_skill` | Lính bắn / lính ngã / dùng kỹ năng đội |
| `ui_click` / `ui_hover` / `ui_denied` | Bấm nút / rê chuột lên nút / bấm nút đang bị khóa |

## Code (Assets/_Game/Runtime/Audio/)

- `AudioDirector.cs`: tự tạo khi game chạy (`RuntimeInitializeOnLoadMethod`, `DontDestroyOnLoad`), không cần sửa scene hay prefab. Theo dõi scene, `LevelRun.PhaseChanged` và các sự kiện gameplay, crossfade nhạc giữa hai AudioSource.
- `SfxPool.cs`: 16 voice 2D, mỗi âm có khoảng cách tối thiểu giữa hai lần phát và số bản phát cùng lúc tối đa (20 tháp bắn cùng lúc không thành tiếng ồn), cao độ ±7% và âm lượng dao động nhẹ mỗi lần.
- `UiSounds.cs`: âm UI cho mọi nút uGUI qua raycast của EventSystem, kể cả nút sinh ra lúc chạy.

## Chỉnh âm lượng

- **Tổng**: `AudioListener.volume`, thanh trượt trong Cài đặt của menu chính (lưu ở PlayerPrefs `GuardianOfDawn.MasterVolume`).
- **Nhạc / SFX**: `AudioDirector.MusicVolume` (mặc định 0.6) và `AudioDirector.SfxVolume` (0.9), biến static, màn Cài đặt có thể gắn slider vào.
- **Từng âm**: bảng `specs` đầu `SfxPool.cs` (âm lượng, khoảng cách tối thiểu, số voice, độ lệch cao độ). Mức từng bản nhạc: `TrackGain` trong `AudioDirector.cs`.
- Muốn đổi chất âm: sửa hàm cùng tên trong `gen_audio.py` rồi chạy lại.

Khuyến nghị import trong Unity: nhạc `music_*` chọn Load Type = Streaming, Compression = Vorbis (giảm RAM và dung lượng build); SFX để Decompress On Load.
