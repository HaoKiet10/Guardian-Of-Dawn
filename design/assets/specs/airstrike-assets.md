# Asset Specs — System: airstrike (Kỹ năng không kích, T45)

> **Source**: yêu cầu người dùng 2026-12-16 (task T45 trên tracker). **Chưa có trong GDD**: cần thêm
> mục kỹ năng không kích vào GDD (§4.6 hoặc mục kỹ năng người chơi) và mục HUD §9.1 trước khi chốt.
> **Art Bible**: design/art/art-bible.md (gồm "Điều chỉnh art direction" ở §1)
> **Generated**: 2026-12-16 (solo mode: art-director và technical-artist không được gọi; spec rút từ art
> bible, ràng buộc kỹ thuật theo §8 nhưng chưa qua technical-artist)
> **Engine**: Unity URP 2D (theo art bible §8)
> **Mockup**: artifact "Pattern máy bay không kích", artboard "Cá Voi 16 hướng" (khối dựng 3D thô để chốt
> góc nhìn, không phải art cuối)
> **Status**: 4 assets specced / 4 approved / 0 in production / 0 done

## Vai trò

Người chơi gọi máy bay ném bom xuống vùng tháp không bắn tới (vd. quái đứng đập cổng thành).
Pattern đã chọn: **C — kéo chọn hướng**: nhấn giữ ở điểm cần bom, kéo để chọn hướng bay, thả tay để gọi.
Máy bay bay theo góc kéo bất kỳ, nên sprite phải có đủ hướng.

Bốn mẫu máy bay là bốn cấp của kỹ năng (Hải Âu, Đại Bàng Sáng, Ong Bắp Cày, Cá Voi). Spec này chỉ phủ
**Cá Voi** (ném bom hạng nặng, 4 động cơ, dải 4 bom lớn). Ba mẫu còn lại spec sau, dùng chung bố cục và
quy tắc ở đây.

## Quyết định đã chốt (2026-12-16)

| Quyết định | Chọn | Lý do / hệ quả |
|---|---|---|
| Số hướng | **16 hướng**, cách nhau 22.5° | Máy bay bay theo góc kéo tự do; 8 hướng thấy giật khi xoay |
| Hướng phía tây | **Vẽ đủ 16 hàng, không flipX** | Lật làm ánh sáng đổi sang phải, sai §1 (sáng từ trên-trái) |
| Vụ nổ | **Vẽ riêng** (`vfx_airstrike_blast`) | Không dùng lại `vfx_mortar_blast` (ASSET-014) |
| Bóng đổ | Engine tạo từ sprite, không có file | Tô đen, alpha ~0.2, ép dẹt theo góc camera, lệch xuống dưới |

### Ngoại lệ art bible cần ghi vào §8 (chưa sửa art bible)

1. **Bố cục hướng:** §8 quy định 5 hàng S, SE, E, NE, N + 3 hướng flipX. Máy bay không kích dùng 16 hàng
   vẽ đủ, tách 2 file (đông / tây) vì 16 × 224 = 3584 px vượt trần 2048 px.
2. **Một anim hai file:** §8 quy định 1 file = 1 (cấp, lớp, anim). `fly` của máy bay tách `_e` và `_w`.
3. **Tiền tố đặt tên mới:** `air_<name>_<anim>[_e|_w].png` cho vật bay trên sân. Bảng đặt tên §8 chưa có.
4. **Sorting:** máy bay nằm trên sorting layer riêng `Air`, trên tháp và Dị Thể. §8 bắt tháp / lính /
   Dị Thể chung một layer để Y-sort; máy bay luôn ở trên nên layer riêng không phá Y-sort.

## Quy ước hướng và góc nhìn

- Góc hướng đo trên mặt đất: 0° = E, 90° = N (đi xa camera), −90° = S (đi về phía camera).
- Engine chọn hàng: `idx = round(góc / 22.5) mod 16`. Không xoay sprite phần lẻ.
- Góc camera của bản dựng thô: **38°** so với mặt đất (mặt đất ép dẹt ~0.62). Phải đối chiếu với góc
  của tháp và map thật trước khi vẽ; nếu lệch, chỉnh trong Tweaks của artboard rồi vẽ theo góc đó.
- **Test silhouette (§3):** S và N gần giống nhau vì máy bay đối xứng. Hướng đọc ra nhờ **mũi kính** và
  **đuôi đứng có chóp hổ phách**; hai chi tiết này phải giữ rõ ở cỡ hiển thị thật.

---

## ASSET-309 — air_ca_voi_fly_e

| Field | Value |
|-------|-------|
| Category | Sprite |
| Dimensions | Ô 224×224, 9 hàng × 4 frame → sheet 896×2016 px |
| Format | PNG 32-bit RGBA, sRGB, alpha thẳng |
| Naming | `air_ca_voi_fly_e.png` |
| Texture Res | PPU 128 (sải cánh ~200 px ở hàng S/N); BC7 HQ, giữ Compression None nếu viền 2.5 px vỡ khối |

**Hàng (trên → dưới):** S, SSE, SE, ESE, E, ENE, NE, NNE, N. 4 frame cánh quạt quay, 24 fps, loop.
Pivot (0.5, 0.5); code cộng độ cao bay (bản demo: 60 px trên điểm mặt đất). Mỗi ô chừa ≥ 2 px trong suốt sát
mép.

**Visual Description:**
Máy bay ném bom hạng nặng bốn động cơ cánh quạt. Thân bát giác mập thon về mũi và đuôi, cánh thẳng có đầu
cánh vát 45°, đuôi ngang ngắn và một đuôi đứng. Thân sơn ô liu 3 tông, bốn ống động cơ thép nhô ra trước mép
cánh, mũi kính có vệt sáng chéo. Trên mỗi cánh có phù hiệu Dawnhold: vòng tím than, lõi hổ phách đèn (ánh
đèn của người là hy vọng; **không dùng mặt trời** vì nắng là kẻ thù). Một đai hổ phách quanh đuôi và chóp
đuôi đứng màu hổ phách. Cánh quạt là đĩa mờ sáng kèm 2 lá quay qua 4 frame, đầu trục hổ phách. Không nghiêng
cánh khi bay, không có khói xả.

**Art Bible Anchors:**
- §1 Điều chỉnh art direction: cartoon vẽ tay, tỉ lệ cường điệu (thân mập, động cơ to); viền ngoài
  `#2c2240` ~2.5 px, nét trong ~1.5 px; sáng ấm từ trên-trái, bóng ngả tím; kính có vệt sáng chéo.
- §3 Shape Language: đồ người làm dùng đường thẳng và góc 90°/45° (thân bát giác, đầu cánh vát), không có
  đường cong võng.
- §4 Color System: 3 tông mỗi màu. Thân ô liu `#a6b16c` / `#7d8b58` / `#545e38`; động cơ thép
  `#7d8596` / `#4a505e` / `#323845`; kính `#d8f0ff` / `#9fd3ff` / `#5f97c4`; hổ phách đèn
  `#ffd27a` / `#ff9f1c` / `#c26a0a`. Không dùng `#e2412f` (nguy hiểm), magenta `#ff3d7f` (bão),
  `#fff4d6` (nắng thù địch). Ô liu khác tông với ô liu họ Bắn tỉa (`#9aab4f` / `#7d8f3a` / `#5a682a`),
  và máy bay không bao giờ nằm cạnh tháp cùng độ cao nên không lẫn.

**Generation Prompt:**
`original stylized hand-painted cartoon heavy four-engine propeller bomber, game sprite sheet, 3/4
top-down view at 38 degree camera elevation, 9 rows of headings S SSE SE ESE E ENE NE NNE N, 4 frames per
row of spinning propeller discs, chunky octagonal fuselage, straight wings with 45 degree cut tips, olive
painted steel three tones #a6b16c #7d8b58 #545e38, steel engine nacelles #7d8596 #4a505e #323845, glass
nose #9fd3ff with diagonal glint, dark indigo ring roundel with amber #ff9f1c core on each wing, amber
band near the tail, amber tail fin tip, thick dark indigo outline #2c2240, thin inner lines, warm yellow
light from top-left, cool purple shadows, light painted scratches, transparent background, identical
scale and altitude across rows`

**Negative:** `realistic, photo, 3d render, glossy, bloom, gradient glow, real aircraft model, national
insignia, star roundel, sun emblem, text, watermark, motion blur, ground, cast shadow, banking, smoke trail,
perspective change between rows`

**Status:** Needed

---

## ASSET-310 — air_ca_voi_fly_w

| Field | Value |
|-------|-------|
| Category | Sprite |
| Dimensions | Ô 224×224, 7 hàng × 4 frame → sheet 896×1568 px |
| Format | PNG 32-bit RGBA, sRGB, alpha thẳng |
| Naming | `air_ca_voi_fly_w.png` |
| Texture Res | Như ASSET-309 |

**Hàng (trên → dưới):** SSW, SW, WSW, W, WNW, NW, NNW. Cùng anim, fps, pivot, độ cao với ASSET-309.

**Visual Description:**
Cùng một máy bay như ASSET-309, vẽ lại ở 7 hướng phía tây, **không lật** từ hàng phía đông. Ánh sáng vẫn từ
trên-trái màn hình, nên mặt sáng của thân và cánh nằm ở phía ngược với hàng đối xứng bên đông. Phù hiệu,
đai và chóp đuôi giữ đúng vị trí trên máy bay (không đổi bên như khi flipX).

**Art Bible Anchors:** như ASSET-309. Đây là lý do có file này: §1 bắt một hướng sáng trên-trái, mà flipX
đảo hướng sáng.

**Generation Prompt:** như ASSET-309, thay `9 rows of headings S SSE SE ESE E ENE NE NNE N` bằng
`7 rows of headings SSW SW WSW W WNW NW NNW`, thêm `lighting stays from top-left of the screen, not
mirrored`. Sinh cùng phiên / cùng seed với ASSET-309 để khớp tỉ lệ và màu.

**Negative:** như ASSET-309, thêm `mirrored lighting`.

**Status:** Needed

---

## ASSET-311 — vfx_airstrike_bomb_heavy_fall

| Field | Value |
|-------|-------|
| Category | VFX |
| Dimensions | Ô 32×64, 1 hàng × 4 frame → sheet 128×64 px |
| Format | PNG 32-bit RGBA, sRGB, alpha thẳng |
| Naming | `vfx_airstrike_bomb_heavy_fall.png` |
| Texture Res | PPU 128; dùng chung atlas với các VFX không kích |

**Visual Description:**
Quả bom lớn rơi dựng đứng, mũi chúc xuống, nhìn theo góc 3/4. Thân thép 3 tông, một đai hổ phách gần mũi,
bốn cánh đuôi vuông vát 45°. Bom lắc nhẹ qua 4 frame (24 fps, loop). Một hướng cho mọi góc bay. Code thu nhỏ
bom từ 1.0 xuống 0.7 khi rơi xa camera, kéo từ độ cao máy bay xuống điểm mặt đất trong 0.55 s, và phóng to bóng
dưới đất.

**Art Bible Anchors:**
- §1: viền `#2c2240`, sáng từ trên-trái.
- §4: thép `#7d8596` / `#4a505e` / `#323845`, hổ phách `#ff9f1c`.

**Generation Prompt:** `cartoon heavy aerial bomb falling nose down, 3/4 view, steel three tones #7d8596
#4a505e #323845, amber band #ff9f1c near the nose, four square tail fins cut at 45 degrees, thick dark
indigo outline #2c2240, 4 frames slight wobble, transparent background, 32x64 cells`

**Negative:** `realistic, flames, smoke trail, text, motion lines`

**Status:** Needed

---

## ASSET-312 — vfx_airstrike_blast

| Field | Value |
|-------|-------|
| Category | VFX |
| Dimensions | Ô 192×192, 1 hàng × 8 frame → sheet 1536×192 px |
| Format | PNG 32-bit RGBA, sRGB, alpha thẳng |
| Naming | `vfx_airstrike_blast.png` |
| Texture Res | PPU 128; 24 fps, không loop |

**Visual Description:**
Vụ nổ riêng của không kích, to hơn và khác hẳn `vfx_mortar_blast`:
- Frame 0: chớp lõi hổ phách-trắng `#ffe3a8` với 2 vòng quầng cạnh cứng, không bloom.
- Frame 1–3: cầu lửa hổ phách `#ffd27a` / `#ff9f1c` / `#c26a0a`.
- Frame 3–7: vòng xung kích dẹt trên mặt đất (tỉ lệ ~1.6 : 1 theo góc camera 38°), tan thành khói thép ấm.

Kèm vài mảnh đá / băng nhỏ có viền `#2c2240` văng ra. **Vòng xung kích ở frame 3 bằng đúng bán kính sát
thương** khi scale = 1, để người chơi đọc được vùng nổ; code chỉnh scale theo bán kính bom của từng cấp. Chớp,
lửa và khói không có viền ngoài. 7 quả nổ nối nhau theo dải bom, mỗi quả là một chớp cục bộ, không phải chớp
toàn màn hình (giới hạn ≤ 3 chớp toàn màn hình / giây ở §8 không áp).

**Art Bible Anchors:**
- §1: khói, chớp lửa, quầng sáng không có viền ngoài; năng lượng / lửa có quầng cạnh cứng, không bloom.
- §4 Quy tắc VFX: ánh sáng lõi bằng 1–2 vòng hào quang cạnh cứng, không gradient / bloom. Hổ phách là ánh
  sáng của người. Tránh `#e2412f`, magenta và `#fff4d6`.
- §8: ô VFX là bội số 32.

**Generation Prompt:** `cartoon game explosion sprite sheet, 8 frames left to right, 3/4 top-down view,
frame 0 hard-edged amber white flash #ffe3a8 with two hard halo rings, amber fireball #ffd27a #ff9f1c
#c26a0a, flat elliptical ground shockwave ring with 1.6 to 1 ratio, warm grey smoke dispersing, small rock
and ice debris with dark indigo outline #2c2240, no outline on fire and smoke, transparent background,
192x192 cells`

**Negative:** `bloom, soft glow, gradient, red #e2412f, magenta, white sunlight, realistic, photo, text,
mushroom cloud`

**Status:** Needed

---

## Chưa spec (để lần sau)

- Máy bay Hải Âu, Đại Bàng Sáng, Ong Bắp Cày (cùng bố cục 16 hàng, 2 file mỗi mẫu).
- `vfx_airstrike_scorch` (vết cháy trên đất), `vfx_airstrike_fire_strip` (vệt lửa của Ong Bắp Cày).
- `ui_icon_airstrike_64` (nút HUD), `ui_airstrike_target` (dải báo trước + mũi tên hướng khi kéo, theo
  mẫu Into the Breach ở §9).
- Audio (chỉ mô tả): tiếng máy bay bay qua, tiếng bom rít khi rơi, tiếng nổ.
