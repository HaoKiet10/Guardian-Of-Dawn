# Không kích (Airstrike, T45)

Spec: `design/assets/specs/airstrike-assets.md` (ASSET-309 → 312). Code: `Assets/_Game/Runtime/Airstrike/`.

**Trạng thái: placeholder.** Các file trong `Resources/Airstrike/` do
`Tools/ArtGen/gen_airstrike_placeholder.py` vẽ bằng code (khối dựng thô chiếu theo góc 3/4, 38°).
Thay bằng art vẽ tay thì giữ đúng tên file và bố cục ô dưới đây; game cắt frame theo số hàng / cột,
không theo pixel, nên chỉ cần giữ bố cục.

| File | Asset | Bố cục | Ô | fps | Loop |
|---|---|---|---|---|---|
| `air_ca_voi_fly_e.png` | ASSET-309 | 9 hàng S, SSE, SE, ESE, E, ENE, NE, NNE, N × 4 frame | 224×224 | 24 | có |
| `air_ca_voi_fly_w.png` | ASSET-310 | 7 hàng SSW, SW, WSW, W, WNW, NW, NNW × 4 frame | 224×224 | 24 | có |
| `vfx_airstrike_bomb_heavy_fall.png` | ASSET-311 | 1 hàng × 4 frame, mũi bom ở 10% từ đáy | 32×64 | 24 | có |
| `vfx_airstrike_blast.png` | ASSET-312 | 1 hàng × 8 frame, điểm mặt đất ở 42% từ đáy | 192×192 | 24 | không |

- Cả 16 hướng đều vẽ, **không flipX**, để ánh sáng luôn từ trên-trái (art bible §1).
- Hàng trên cùng là hàng đầu tiên trong bảng. Pivot máy bay ở giữa ô; code cộng độ cao bay.
- Vòng xung kích ở frame 3 của vụ nổ có bán kính 77 px (0.6 unit) = bán kính sát thương khi scale 1.
- Bóng máy bay và bóng bom do code vẽ (tô màu tím than, ép dẹt), không có file riêng.
- Nằm trong `Resources/` vì kỹ năng tự gắn vào màn chơi lúc chạy, không qua scene hay prefab.
