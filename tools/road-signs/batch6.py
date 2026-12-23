"""Batch 6 of the road signs: the sub-plates (panonceaux) placed under a sign to say where, how far, when or for whom."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import NUM, fit, truck  # noqa: E402


def plate(inner):
    """A white rectangular sub-plate with a black border."""
    return f'<rect x="5" y="27" width="90" height="46" rx="3" fill="#fff" stroke="{INK}" stroke-width="2.4"/>' + inner


def square_plate(inner):
    return f'<rect x="14" y="14" width="72" height="72" rx="3" fill="#fff" stroke="{INK}" stroke-width="2.4"/>' + inner


def vertical(x, top, bottom, up, down):
    """A vertical shaft with a head at the top, the bottom or both."""
    shaft = f'<path d="M{f(x)} {f(top + (8 if up else 0))}V{f(bottom - (8 if down else 0))}" stroke="{INK}" stroke-width="4"/>'
    heads = ""
    if up:
        heads += f'<path d="M{f(x)} {f(top)}L{f(x - 6.5)} {f(top + 10)}H{f(x + 6.5)}Z" fill="{INK}"/>'
    if down:
        heads += f'<path d="M{f(x)} {f(bottom)}L{f(x - 6.5)} {f(bottom - 10)}H{f(x + 6.5)}Z" fill="{INK}"/>'
    return shaft + heads


def stop_octagon(cx, cy, r):
    k = r * 0.414
    points = [(cx - k, cy - r), (cx + k, cy - r), (cx + r, cy - k), (cx + r, cy + k), (cx + k, cy + r), (cx - k, cy + r), (cx - r, cy + k), (cx - r, cy - k)]
    return (f'<path d="M{"L".join(f"{f(x)} {f(y)}" for x, y in points)}Z" fill="{RED}"/>'
            f'<text x="{f(cx)}" y="{f(cy + 3.4)}" {NUM} font-size="8.5" fill="#fff">STOP</text>')


SECTIONS = [
    ("panonceau", "PANONCEAUX", "اللوحات الإضافية", "Placés sous un panneau : où, sur quelle longueur, quand, pour qui.", [
        ("distance-150", "Panonceau de distance : à 150 m", "لوحة المسافة: على بعد 150 م",
         plate(f'<text x="50" y="59.5" {NUM} font-size="26" fill="{INK}">150 m</text>')),
        ("etendue-2km", "Panonceau d’étendue : sur 2 km", "لوحة الامتداد: على مسافة 2 كلم",
         plate(vertical(15, 32, 68, True, True) + vertical(85, 32, 68, True, True)
               + f'<text x="50" y="58.5" {NUM} font-size="20" fill="{INK}">2 km</text>')),
        ("debut-prescription", "Panonceau : début de la prescription", "لوحة: بداية سريان الإشارة", plate(vertical(50, 32, 68, True, False))),
        ("rappel-prescription", "Panonceau : rappel de la prescription", "لوحة: تذكير بسريان الإشارة", plate(vertical(50, 32, 68, True, True))),
        ("fin-prescription", "Panonceau : fin de la prescription", "لوحة: نهاية سريان الإشارة", plate(vertical(50, 32, 68, False, True))),
        ("horaire", "Panonceau d’horaire : de 8 h à 18 h", "لوحة التوقيت: من 8 سا إلى 18 سا",
         plate(f'<text x="50" y="57.5" {NUM} font-size="16" fill="{INK}">8 h – 18 h</text>')),
        ("categorie-poids-lourds", "Panonceau de catégorie : poids lourds", "لوحة الصنف: الوزن الثقيل",
         plate(fit(truck(INK), 47.5, 52, 1.2, (50, 49)))),
        ("stop-150", "Panonceau : STOP à 150 m", "لوحة: قف على بعد 150 م",
         plate(stop_octagon(22, 50, 13) + f'<text x="64" y="57" {NUM} font-size="17" fill="{INK}">150 m</text>')),
        ("trace-priorite", "Panonceau : tracé de la route prioritaire", "لوحة: مسار الطريق ذي الأولوية",
         square_plate(f'<path d="M50 20V80M20 50H80" stroke="{INK}" stroke-width="3"/>'
                      f'<path d="M50 80V50H20" stroke="{INK}" stroke-width="10" fill="none" stroke-linejoin="miter"/>')),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs6.dc.html", SECTIONS, "Panneaux · lot 6", "PANNEAUX · LOT 6", "إشارات المرور · الدفعة السادسة",
                "panonceaux : distance, étendue, début, rappel et fin, horaire, catégorie, STOP à 150 m, tracé de la route prioritaire.", 1100)
