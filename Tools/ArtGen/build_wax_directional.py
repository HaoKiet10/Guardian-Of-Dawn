#!/usr/bin/env python3
"""Build wax sprite sheets where EVERY frame of EVERY direction is its own drawing.

Rules (team review, Dec 2026): no row is a flipped or copied row, no frame is a
held or repeated drawing, every animation visibly changes pose frame to frame.

Input: Tools/ArtGen/source/wax_frames/<Folder>/<anim>_<S|E|N>.png
    One drawing per frame, laid out as a grid (see ANIMS: columns x rows, read
    left-to-right then top-to-bottom) on a flat green background.
      S = walking toward the camera, facing down-left
      E = side view, facing right (W = E with flipX in the engine)
      N = back view, walking away up the screen
Output (same contract as build_wax_from_poses.py / UnitSpriteImporter.cs):
    Assets/Art/Wax/<Folder>/wax_<prefix>_<anim>.png   3 rows (S, E, N) x frames
    and the creature's entry in Assets/Art/Wax/anim_manifest.json.

Only the background is removed and each drawing is placed on the feet line;
nothing is moved, held, flashed or duplicated.

Usage (repo root):
    python3 Tools/ArtGen/build_wax_directional.py --only AlphaTiger [--preview DIR] [--dry]
"""
import argparse
import json
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi

from build_wax_from_poses import ART, FEET, HERE, MARGIN, ROWS, UNITS, chroma_key, premult_resize

SOURCE = os.path.join(HERE, "source", "wax_frames")
SS = 3

# anim: (columns, rows, frames used, fps, loop, impact frame or None, note)
ANIMS = {
    "Crab": {
        "walk": (4, 2, 8, 10, True, None, "đi: 8 tư thế vẽ riêng cho mỗi hướng, luôn đủ 2 càng và 8 chân"),
        "attack": (4, 2, 7, 12, False, 3, "lùi lại, chồm lên giơ 2 càng, đập xuống kẹp (frame 3 = lúc trúng), hạ xuống"),
        "hit": (4, 1, 4, 14, False, 0, "bật ngửa, chổng lên, đập xuống, giơ càng tức giận"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp còn hà và mũi càng"),
        "idle": (3, 2, 6, 8, True, None, "đứng gác, nhấp nhô, hai càng lần lượt kẹp; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp đỏ lúc xuất hiện"),
    },
    "AlphaTiger": {
        "walk": (4, 2, 8, 10, True, None, "đi: 8 tư thế vẽ riêng cho mỗi hướng"),
        "attack": (4, 2, 7, 12, False, 3, "lấy đà, giơ vuốt, cào xuống (frame 3 = lúc trúng), thu về"),
        "hit": (4, 1, 4, 14, False, 0, "giật đầu, lùi lại, lắc mình, gầm lại"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp còn mỏ neo và giáo gãy"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, nhìn quanh, đuôi ve vẩy; lặp (lúc bị lưới, đóng băng, chờ)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp lúc xuất hiện"),
        "crouch": (3, 2, 6, 10, True, None, "Vồ – cảnh báo: hạ ngực, nhún mông, quất đuôi; lặp trong 2 giây"),
        "pounce": (3, 2, 6, 10, False, 4, "Vồ – bật nhảy qua không trung; code dời vị trí theo cung, frame 4 = chạm đất"),
        "headbutt": (3, 2, 6, 10, False, 3, "Húc tường: cúi đầu, lao tới, frame 3 = lúc trúng, bật lại"),
        "roar": (3, 2, 6, 8, False, 2, "Gọi bầy: hít hơi, chồm lên, gầm (frame 2 code triệu hồi hổ con), hạ xuống"),
    },
    "Frenzy": {
        "walk": (4, 2, 8, 10, True, None, "đi rình: 8 tư thế vẽ riêng cho mỗi hướng, cờ đung đưa theo bước"),
        "attack": (4, 2, 7, 12, False, 3, "thu mình, chồm lên giơ vuốt, cào và cắn xuống (frame 3 = lúc trúng), lùi lại"),
        "hit": (4, 1, 4, 14, False, 0, "giật đầu, bật ngồi xuống, lắc bờm, gầm lại"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp còn mũi răng nanh và mảnh cờ"),
        "howl": (4, 2, 8, 10, False, 4, "Gào: hít hơi, ngửa cổ gào (frame 4 = tiếng gào, code tăng tốc đồng loại xung quanh), hạ xuống"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, nhìn quanh, quất đuôi; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp đỏ lúc xuất hiện"),
    },
    "Healer": {
        "walk": (4, 2, 8, 10, True, None, "đi: chân bước luân phiên dưới áo, gậy chuông chống đất, đèn lồng đung đưa"),
        "attack": (4, 2, 7, 12, False, 3, "vung gậy chuông ra sau, đập xuống (frame 3 = lúc trúng, chuông vang), thu về"),
        "hit": (4, 1, 4, 14, False, 0, "giật đầu, mất thăng bằng, loạng choạng, gượng lại"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp còn chuông vàng và một bông hoa"),
        "heal": (3, 2, 6, 8, True, None, "Đứng yên hồi máu: rung chuông, hoa trên gạc sáng lên, nến bùng cao; lặp trong lúc hồi"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, nhìn quanh; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp đỏ thẫm lúc xuất hiện"),
    },
    "Lens": {
        "walk": (4, 2, 8, 10, True, None, "đi: chân bước luân phiên dưới áo choàng, gậy và thấu kính đung đưa"),
        "attack": (4, 2, 7, 12, False, 3, "kéo gậy ra sau, giơ cao, đập xuống (frame 3 = lúc trúng), thu về"),
        "hit": (4, 1, 4, 14, False, 0, "giật ngửa, sáp văng, loạng choạng, gượng lại"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp còn thấu kính nứt và mề đay mỏ neo"),
        "focus": (4, 2, 8, 8, False, 4, "Hội tụ: tháo thấu kính khỏi lưng, đưa ra trước, sáng dần, lóe sáng bắn tia (frame 4), hạ xuống, đeo lại"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, mắt liếc quanh, sáp nhỏ giọt; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp xám lúc xuất hiện"),
    },
    "Mirror": {
        "walk": (4, 2, 8, 10, True, None, "đi: chân bước luân phiên, khiên và kiếm đung đưa theo bước"),
        "attack": (4, 2, 7, 12, False, 3, "giơ kiếm sau khiên, vung cao, chém xuống (frame 3 = lúc trúng), thu về thế thủ"),
        "hit": (4, 1, 4, 14, False, 0, "giật ngửa, mảnh pha lê văng, loạng choạng, về thế thủ"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp tối còn khiên gương, kiếm và mảnh pha lê"),
        "reflect": (3, 2, 6, 10, False, 2, "Phản đạn: giơ khiên, trụ chân, mặt gương lóe sáng (frame 2 = lúc phản), hạ khiên về thế thủ"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, mắt liếc quanh, pha lê lấp lánh; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp tối lúc xuất hiện"),
    },
    "Standard": {
        "walk": (4, 2, 8, 10, True, None, "đi: ủng bước luân phiên, cào và khiên đung đưa, mũ sáp rung rinh"),
        "attack": (4, 2, 7, 12, False, 3, "vác cào ra sau vai, giơ cao, bổ xuống (frame 3 = lúc trúng), thu về sau khiên"),
        "hit": (4, 1, 4, 14, False, 0, "giật ngửa, sáp cam văng, loạng choạng, gượng lại"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp cam còn cào và khiên nắp sắt"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, mắt liếc quanh, sáp nhỏ giọt từ mũ; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp cam lúc xuất hiện"),
    },
    "Primordial": {
        "walk": (4, 2, 8, 10, True, None, "đi dậm nặng nề: chân bước luân phiên, vai lắc, đèn lồng đung đưa"),
        "attack": (4, 2, 7, 12, False, 3, "vác gậy đèn lồng ra sau, giơ cao bằng hai tay, nện xuống (frame 3 = lúc trúng, sáp bắn), nhấc lên về thế"),
        "hit": (4, 1, 4, 14, False, 0, "giật ngửa, sáp hổ phách văng khỏi mặt nạ, lùi chân, gầm lại"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp còn mặt nạ sừng và đèn lồng tắt"),
        "shed": (4, 2, 8, 8, False, 4, "Bong tróc: frame 0-3 vết nứt sáng lan dần (lặp 2-3 cho đủ 3 giây cảnh báo), frame 4 mảng sáp văng ra (code thả Sáp vụn), frame 5-7 hồi lại"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở nặng, quay đầu nhìn quanh, sáp nhỏ giọt, đèn lồng chập chờn; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp đen và hổ phách lúc xuất hiện"),
    },
    "Prism": {
        "walk": (4, 2, 8, 10, True, None, "đi: 8 tư thế vẽ riêng cho mỗi hướng, ủng bước luân phiên, tinh thể và sáp đung đưa, trượng vung theo bước"),
        "attack": (4, 2, 7, 12, False, 3, "giơ trượng ra sau lấy đà, đập mạnh xuống (frame 3 = lúc trúng, tinh thể vỡ tung), thu về"),
        "hit": (4, 1, 4, 14, False, 0, "bật ngửa, tinh thể rung, loạng choạng, chống trượng gượng lại"),
        "die": (4, 2, 7, 16, False, None, "tinh thể nứt, khuỵu xuống, tan chảy 7 giai đoạn thành vũng sáp xanh còn trượng vàng và mảnh tinh thể"),
        "focus": (3, 2, 6, 8, True, None, "Hội tụ: giơ trượng, đầu tinh thể gom ánh sáng cầu vồng, rung người; lặp trong 5 giây nạp tia"),
        "multi_focus": (3, 2, 6, 8, True, None, "Hội tụ đa điểm (50% máu): mọi tinh thể trên người và trượng cùng sáng rực; lặp 5 giây"),
        "open_core": (3, 2, 6, 8, True, None, "Mở lõi: sáp ngực tách ra lộ lõi cầu vồng phát sáng = đang nhận gấp đôi sát thương; lặp"),
        "mirror_skin": (3, 2, 6, 10, False, 2, "Da gương: toàn thân hóa gương bạc, frame 2 lóe sáng khi phản đạn, rồi dịu lại"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, tinh thể lóe sáng, nhìn quanh, gõ trượng; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp xanh ngọc, đầu tinh thể nhô ra trước, lúc xuất hiện"),
    },
    "MotherTree": {
        "walk": (4, 2, 8, 10, True, None, "đi nặng nề: 8 tư thế vẽ riêng cho mỗi hướng, chân rễ bước luân phiên, thân lắc, chuông và đèn lồng đung đưa"),
        "attack": (4, 2, 7, 12, False, 3, "ngả ra sau giơ hai tay rễ, đập mạnh xuống đất (frame 3 = lúc trúng, vụn gỗ và cánh hoa bay), thu về"),
        "hit": (4, 1, 4, 14, False, 0, "bật ngửa, cánh hoa rơi, chuông kêu, loạng choạng, gượng lại trừng mắt"),
        "die": (4, 2, 7, 16, False, None, "vỏ nứt, khuỵu xuống, tan chảy 7 giai đoạn thành vũng sáp nâu còn chuông vàng, đèn lồng và cánh hoa"),
        "seed": (3, 2, 6, 8, False, 3, "Gieo hạt: frame 0-2 rung cành mạnh (cảnh báo), frame 3 thả hạt, code đặt 4–6 quả hạt"),
        "roots": (3, 2, 6, 6, True, None, "Rễ nuôi: rễ trồi lên quanh gốc, lá hoa rung, nến bùng; lặp (vòng hồi máu do VFX vẽ)"),
        "bark": (3, 2, 6, 8, True, None, "Vỏ cây giáp: mảng vỏ dày mọc phủ phía trước thân, cứng lại, ánh vàng chạy dọc vết nứt rồi giữ yên; lặp"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, liếc mắt, nến lập lòe, chuông và đèn lồng đung đưa; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp nâu: gốc rễ, tán hoa và tháp chuông nhô lên trước, lúc xuất hiện"),
    },
    "Tiger": {
        "walk": (4, 2, 8, 10, True, None, "chạy phi nước đại: chân trước vươn xa, gom chân, đạp sau; xích và mỏ neo văng theo nhịp"),
        "attack": (4, 2, 7, 12, False, 3, "lùi lấy đà, chồm lên giơ vuốt, cào và cắn xuống (frame 3 = lúc trúng), nảy lại, về thế đứng"),
        "hit": (4, 1, 4, 14, False, 0, "giật đầu, bật lùi, lắc mình, gầm lại"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp còn mỏ neo vàng và vài mẩu nến"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở bằng bốn chân, nhìn quanh, xích đung đưa, gầm gừ; lặp (lúc bị lưới, đóng băng)"),
        "spawn": (3, 2, 6, 10, False, None, "trồi lên từ vũng sáp lúc xuất hiện"),
    },
    "Myriad": {
        "walk": (4, 2, 8, 10, True, None, "lê bước nặng nề: 8 tư thế vẽ riêng cho mỗi hướng, khối sáp nhún co giãn, 5 cái mũ nhấp nhô lệch nhịp, nắm đấm kéo lê, ống kính lắc"),
        "attack": (4, 2, 7, 12, False, 3, "ngả ra sau rút nắm đấm, giơ cao quá đầu (giữ), nện xuống đất (frame 3 = lúc trúng, sáp bắn tung, đất nứt), nhấc lên, về tư thế"),
        "hit": (4, 1, 4, 14, False, 0, "giật bật ra sau, các mặt nhắm tịt, giọt sáp văng, rung như thạch rồi trừng mắt gượng lại"),
        "die": (4, 2, 7, 16, False, None, "nứt, các mũ sụp và chảy, mũ vòm lún, nhật thực nhỏ dần rồi mất, tan thành vũng sáp nhiều màu còn ống kính đồng và một cây nến"),
        "absorb": (3, 2, 6, 8, True, None, "Hấp thụ: úp nắm đấm xuống đất, dòng sáp nhiều màu và 2 xác sáp nhỏ bị kéo trượt vào thân, thân phình to rồi lắng; lặp"),
        "scream": (3, 2, 6, 8, True, None, "Vạn người (66% và 33% máu): cả 5 mặt há miệng gào sáng rực, thân rung lắc trái phải và vươn cao, nét gào bung ra; lặp, code sinh bầy"),
        "last_heart": (3, 2, 6, 8, True, None, "Trái tim cuối cùng (10% máu): vỏ sáp hóa đá nứt, nhật thực chìm vào thân thành tim nhật thực rực vàng qua vết nứt, đập sáng tối; lặp"),
        "charge": (3, 2, 6, 8, True, None, "Lao về phía tường sau Trái tim cuối cùng: dáng vỏ đá tim rực, chúi người như búa phá thành, nắm đấm và ống kính dẫn đầu, đá sỏi và vệt tốc độ phía sau; lặp"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở phồng xẹp, các mũ đung đưa liếc mắt, giọt sáp nhỏ, nắm đấm co duỗi, nến lập lòe; lặp"),
    },
    "TigerCub": {
        "walk": (4, 2, 8, 10, True, None, "chạy nảy: chân trước vươn, gom chân, đạp sau, bay người; mặt neo đung đưa"),
        "attack": (4, 2, 7, 12, False, 3, "nhún lấy đà, lùi người, phóng tới giơ vuốt, vồ cắn (frame 3 = lúc trúng), đáp xuống, lắc đầu, về thế đứng"),
        "hit": (4, 1, 4, 14, False, 0, "nhắm mắt co người, bật ngửa văng vụn sáp, loạng choạng, gầm lại"),
        "die": (4, 2, 7, 16, False, None, "tan chảy 7 giai đoạn thành vũng sáp còn mũ giáp và mặt neo vàng"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, vẫy tai, quẫy đuôi, ngáp, chớp mắt; lặp"),
    },
    "Shard": {
        "walk": (4, 2, 8, 10, True, None, "bò ngang như cua: bốn chân bước từng cặp, thân nhún và nghiêng, bấc lắc lư"),
        "attack": (4, 2, 7, 12, False, 3, "ngồi thụp, ngả ra sau, nhảy tới giơ móng, húc cả thân và móng trước (frame 3 = lúc trúng), nảy lùi, lắc lư, về thế đứng"),
        "hit": (4, 1, 4, 14, False, 0, "khối sáp bẹp lại, mắt nheo, bật nghiêng văng vụn sáp, lắc lư, đứng lại"),
        "die": (4, 2, 7, 16, False, None, "nứt rồi tan chảy 7 giai đoạn thành vũng sáp còn sợi bấc cong"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở trên bốn móng, gõ móng, bấc đung đưa, sáp rung, chớp mắt; lặp"),
    },
    "Spore": {
        "walk": (4, 2, 8, 10, True, None, "bước nặng nề hai chân luân phiên, người nhún dưới sức nặng thùng gỗ, gậy chống và vung, nấm rung, nến lập lòe"),
        "attack": (4, 2, 7, 12, False, 3, "giơ gậy nấm lên cao, nện xuống phía trước tung bụi bào tử tím (frame 3 = lúc trúng), bào tử bay, rút gậy, về thế đứng"),
        "hit": (4, 1, 4, 14, False, 0, "nhắm mắt co người, bật lùi nghiêng thùng văng vụn sáp và bào tử, loạng choạng, đứng lại"),
        "die": (4, 2, 7, 16, False, None, "quỵ gối rồi tan chảy, thùng gỗ đổ nghiêng; frame cuối vũng sáp còn thùng và gậy nấm, bên cạnh có 3 Sáp vụn nhỏ (vỡ thành 3 Sáp vụn)"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, xốc lại thùng, tựa gậy, nhìn quanh, nấm phun chút bào tử, nến lập lòe; lặp"),
    },
    "Ultimate": {
        "walk": (4, 2, 8, 10, True, None, "lê bước: 8 tư thế vẽ riêng cho mỗi hướng, chân bước luân phiên dưới áo sáp, thân nhún lắc, hai đầu nhấp nhô lệch nhịp, gậy kính chống và nhấc"),
        "attack": (4, 2, 7, 12, False, 3, "vác gậy kính ra sau vai, giơ cao, nện mạnh xuống (frame 3 = lúc trúng, bụi đồng và sáp bắn), cúi theo đà, kéo gậy về, về thế đứng"),
        "hit": (4, 1, 4, 14, False, 0, "hai đầu bật ngửa nhắm mắt, sáp văng, lửa nến bạt ngang, lùi loạng choạng mũ vòm lệch, chao đảo, đứng lại trừng mắt"),
        "die": (4, 2, 7, 16, False, None, "khựng lại, sụp xuống, hai đầu gục vào nhau, gậy đổ, tan chảy 7 giai đoạn thành vũng sáp nâu còn mũ vòm sắt, kính viễn vọng và thẻ đồng, nến tắt bốc khói"),
        "selfheal": (3, 2, 6, 8, True, None, "Tự hồi phục: vết nứt sáng lên, sáp bừng vàng rực, nến bùng cao, dòng sáp chảy ngược lên vá kín vết nứt rồi dịu lại; lặp"),
        "idle": (3, 2, 6, 8, True, None, "đứng thở, hai đầu liếc nhau và nhìn quanh, giơ kính viễn vọng lên nhòm rồi hạ xuống, sáp nhỏ giọt, nến lập lòe; lặp (lúc bị lưới, đóng băng)"),
    },
}


# Animations whose frames shrink on purpose (melting): size them by their first frame.
MEASURE_FIRST = {"die"}
# ...and those that grow on purpose (rising out of a puddle): by their last frame.
MEASURE_LAST = {"spawn"}


def whole_body(anim, frames):
    if anim in MEASURE_FIRST:
        return frames[:1]
    if anim in MEASURE_LAST:
        return frames[-1:]
    return frames


def frames_from_grid(path, cols, rows, count):
    """Key the green out and return `count` float RGBA crops, one per grid cell."""
    rgb = np.asarray(Image.open(path).convert("RGB"))
    rgba, _ = chroma_key(rgb)
    H, W = rgba.shape[:2]
    solid = rgba[..., 3] > 0.5
    lab, n = ndi.label(ndi.binary_dilation(solid, iterations=3))
    area = ndi.sum(solid, lab, range(1, n + 1))
    keep = 1 + np.nonzero(area > area.max() * 0.002)[0]
    cells = [[] for _ in range(cols * rows)]
    for k, sl in zip(range(1, n + 1), ndi.find_objects(lab)):
        if k not in keep:
            continue
        m = (lab[sl] == k) & solid[sl]
        ys, xs = np.nonzero(m)
        cy, cx = ys.mean() + sl[0].start, xs.mean() + sl[1].start
        c = min(cols - 1, int(cx / W * cols))
        r = min(rows - 1, int(cy / H * rows))
        cells[r * cols + c].append(k)
    out = []
    for i in range(count):
        if not cells[i]:
            raise ValueError(f"{os.path.basename(path)}: cell {i} is empty")
        mask = np.isin(lab, cells[i]) & (rgba[..., 3] > 0.02)
        mask = ndi.binary_dilation(mask, iterations=2)
        ys, xs = np.nonzero(mask)
        crop = rgba[ys.min():ys.max() + 1, xs.min():xs.max() + 1].copy()
        crop[..., 3] *= mask[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
        a = crop[..., 3] > 0.35
        ys, xs = np.nonzero(a)
        crop = crop[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
        out.append(crop)
    return out


def anchor_x(im):
    """Horizontal centre of the body (alpha-weighted), steadier than the bbox."""
    a = im[..., 3]
    return float((a.sum(axis=0) * np.arange(a.shape[1])).sum() / a.sum())


def render(im, cell, scale, ax):
    W = cell * SS
    s = scale * SS
    h, w = im.shape[:2]
    pil = Image.fromarray((np.clip(im, 0, 1) * 255).astype(np.uint8), "RGBA")
    pil = premult_resize(pil, (max(1, round(w * s)), max(1, round(h * s))))
    cx, fy = W / 2, W * FEET
    x = round(cx - ax * s)
    x = min(max(x, MARGIN * SS), W - MARGIN * SS - pil.width)
    y = round(fy - pil.height + 0.04 * pil.height)   # paws rest slightly below their lowest pixel line
    canvas = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    rx = min(w * s * 0.42, W * 0.42)
    sh = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([cx - rx, fy - rx * 0.16, cx + rx, fy + rx * 0.16], fill=(40, 30, 60, 78))
    canvas.alpha_composite(sh.filter(ImageFilter.GaussianBlur(SS * 1.6)))
    layer = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    layer.paste(pil, (x, y), pil)
    out = np.asarray(premult_resize(Image.alpha_composite(canvas, layer), (cell, cell))).copy()
    # Lanczos rings a little at faint edge pixels; once alpha is divided back out those can come
    # out vivid green. Same rule as despill(): nothing may be greener than both red and blue.
    out[..., 1] = np.minimum(out[..., 1], np.maximum(out[..., 0], out[..., 2]))
    return Image.fromarray(out, "RGBA")


def build(name, dry, preview):
    folder, prefix, _, cell, fit, size = UNITS[name]
    src = os.path.join(SOURCE, folder)
    loaded = {}
    for anim, (cols, rows, count, *_rest) in ANIMS[name].items():
        for d in ROWS:
            loaded[(anim, d)] = frames_from_grid(os.path.join(src, f"{anim}_{d}.png"), cols, rows, count)

    # One scale for the whole creature: the S walk sets the size, then shrink if any frame overflows.
    ref = loaded[("walk", "S")]
    ref_px = np.median([f.shape[1] if fit == "w" else f.shape[0] for f in ref])
    scale = size / ref_px
    # GPT drifts in colour over a long chat (browner, redder). Bring every sheet's palette back to
    # the S walk: match mean and spread of each RGB channel over solid pixels.
    def stats(frames):
        px = np.concatenate([f[..., :3][f[..., 3] > 0.9] for f in frames])
        return px.mean(axis=0), px.std(axis=0) + 1e-6
    ref_mu, ref_sd = stats(ref)
    for key, frames in loaded.items():
        if key == ("walk", "S"):
            continue
        mu, sd = stats(whole_body(key[0], frames))
        for f in frames:
            f[..., :3] = np.clip((f[..., :3] - mu) / sd * ref_sd + ref_mu, 0, 1)
    # despill: glows drawn over the green (heal halos, sparkles) keep a green cast after keying. Green is
    # the key colour, so nothing on a wax is meant to be greener than both red and blue: pull
    # green down to the larger of the two everywhere (cyan or teal details keep their blue).
    for frames in loaded.values():
        for f in frames:
            f[..., 1] = np.minimum(f[..., 1], np.maximum(f[..., 0], f[..., 2]))
            # A see-through halo mixed with the green reads olive (green close to red): there,
            # hold green to the mean of red and blue. Solid gold and amber parts are untouched.
            soft = f[..., 3] < 0.95
            f[..., 1] = np.where(soft, np.minimum(f[..., 1], (f[..., 0] + f[..., 2]) / 2), f[..., 1])

    # GPT draws every sheet at its own zoom, so each sheet is first brought to the size of
    # the walk in the same direction (by body area; a melt is measured on its first frame).
    def body(f):
        return float(np.sqrt((f[..., 3] > 0.5).sum()))
    norm = {}
    for (anim, d), frames in loaded.items():
        walk = np.median([body(f) for f in loaded[("walk", d)]])
        own = np.median([body(f) for f in whole_body(anim, frames)])
        norm[(anim, d)] = walk / own
    room_w, room_up = cell - 2 * MARGIN, cell * FEET - MARGIN
    for key, frames in loaded.items():
        for f in frames:
            # A frame only has to fit the cell; one that leans far to a side (a claw flung out) is
            # nudged back inside by render() rather than shrinking the whole creature.
            scale = min(scale, room_w / (f.shape[1] * norm[key]), room_up / (f.shape[0] * norm[key] * 0.96))

    out_dir = os.path.join(ART, folder)
    entry_anims = {}
    for anim, (cols, rows, count, fps, loop, impact, note) in ANIMS[name].items():
        strip_rows = [[render(f, cell, scale * norm[(anim, d)], anchor_x(f)) for f in loaded[(anim, d)]] for d in ROWS]
        sheet = Image.new("RGBA", (cell * count, cell * len(ROWS)), (0, 0, 0, 0))
        for r, strip in enumerate(strip_rows):
            for i, fr in enumerate(strip):
                sheet.alpha_composite(fr, (i * cell, r * cell))
        fname = f"{prefix}_{anim}.png"
        if not dry:
            sheet.save(os.path.join(out_dir, fname), optimize=True)
        if preview:
            os.makedirs(preview, exist_ok=True)
            bg = Image.new("RGBA", sheet.size, (38, 34, 52, 255))
            bg.alpha_composite(sheet)
            bg.save(os.path.join(preview, f"{name}_{anim}.png"))
            for r, d in enumerate(ROWS):
                gif = []
                for fr in strip_rows[r]:
                    b = Image.new("RGBA", fr.size, (38, 34, 52, 255))
                    b.alpha_composite(fr)
                    gif.append(b.convert("RGB").resize((cell * 2, cell * 2), Image.NEAREST))
                gif[0].save(os.path.join(preview, f"{name}_{anim}_{d}.gif"), save_all=True,
                            append_images=gif[1:], duration=int(1000 / fps), loop=0)
        entry_anims[anim] = dict(file=f"{folder}/{fname}", frames=count, fps=fps, loop=loop,
                                 impact_frame=impact, duration_s=round(count / fps, 3), note=note)
    print(f"{name}: scale {scale:.3f}, anims {', '.join(entry_anims)}")
    return entry_anims


# How far the creature travels in one full walk cycle, as a fraction of its sprite cell.
# The game plays the walk by distance walked, not by clock, so the feet stay planted:
# a slow creature with long legs takes slow steps instead of paddling on the spot.
STRIDE = {"AlphaTiger": 0.6, "Crab": 0.6, "Frenzy": 1.0, "Healer": 0.6, "Lens": 0.6, "Mirror": 0.6, "Standard": 0.6, "Primordial": 0.4, "Prism": 0.4, "MotherTree": 0.4, "Tiger": 1.0, "Myriad": 0.4, "TigerCub": 1.0, "Shard": 0.6, "Spore": 0.6, "Ultimate": 0.4}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default=",".join(ANIMS))
    ap.add_argument("--dry", action="store_true")
    ap.add_argument("--preview")
    args = ap.parse_args()
    mpath = os.path.join(ART, "anim_manifest.json")
    manifest = json.load(open(mpath, encoding="utf-8"))
    for name in [n.strip() for n in args.only.split(",") if n.strip()]:
        anims = build(name, args.dry, args.preview)
        entry = manifest["creatures"][name]
        entry["anims"].update(anims)
        entry["frames_source"] = f"Tools/ArtGen/source/wax_frames/{UNITS[name][0]}/"
        # keep "stride" right after "cell": LevelArtBuilder finds it before the nested anim blocks
        items = [(k, v) for k, v in entry.items() if k != "stride"]
        entry.clear()
        for k, v in items:
            entry[k] = v
            if k == "cell":
                entry["stride"] = STRIDE[name]
    if not args.dry:
        with open(mpath, "w", encoding="utf-8") as f:
            json.dump(manifest, f, ensure_ascii=False, indent=2)


if __name__ == "__main__":
    main()
