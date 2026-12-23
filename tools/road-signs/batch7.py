"""Batch 7: road markings, seen from above. My car drives up the right-hand lane; the markings are white on the road."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import NUM  # noqa: E402

ROAD = "#3F4652"
PAINT = "#fff"
GLASS = "#DCE7F5"


def road(inner):
    """A square of road seen from above."""
    return f'<rect x="4" y="4" width="92" height="92" rx="8" fill="{ROAD}"/>' + inner


def my_car(x, y):
    """My car from above, 14 wide and 24 long, driving up; (x, y) is its top-left corner."""
    return (f'<rect x="{f(x)}" y="{f(y)}" width="14" height="24" rx="4" fill="{BLUE}"/>'
            f'<rect x="{f(x + 2)}" y="{f(y + 5)}" width="10" height="5" rx="1.5" fill="{GLASS}"/>'
            f'<rect x="{f(x + 2)}" y="{f(y + 17)}" width="10" height="3" rx="1" fill="{GLASS}"/>')


def dashes(x, length, gap, width=3, top=4, bottom=96, offset=0):
    """A broken line along the road at x: dashes of `length` separated by `gap`."""
    out = []
    y = top + offset
    while y < bottom:
        end = min(y + length, bottom)
        out.append(f'M{f(x)} {f(y)}V{f(end)}')
        y += length + gap
    return f'<path d="{"".join(out)}" stroke="{PAINT}" stroke-width="{width}" fill="none"/>'


def solid(x, width=3, top=4, bottom=96):
    return f'<path d="M{f(x)} {f(top)}V{f(bottom)}" stroke="{PAINT}" stroke-width="{width}"/>'


def lane_arrow_straight(x, tip, tail):
    return (f'<path d="M{f(x)} {f(tail)}V{f(tip + 12)}" stroke="{PAINT}" stroke-width="4"/>'
            f'<path d="M{f(x)} {f(tip)}L{f(x - 6)} {f(tip + 13)}H{f(x + 6)}Z" fill="{PAINT}"/>')


def lane_arrow_right(x, tail):
    return (f'<path d="M{f(x)} {f(tail)}V44Q{f(x)} 36 {f(x + 8)} 36H{f(x + 10)}" stroke="{PAINT}" stroke-width="4" fill="none"/>'
            f'<path d="M{f(x + 20)} 36L{f(x + 9)} 30V42Z" fill="{PAINT}"/>')


def chevrons():
    """A hatched island between two lanes that part: V stripes pointing at the traffic."""
    edges = f'<path d="M50 92L30 8M50 92L70 8" stroke="{PAINT}" stroke-width="3" fill="none"/>'
    stripes = []
    for y in (16, 32, 48, 64):
        # The island's half-width at y, from 0 at the bottom tip (y=92) to 20 at the top (y=8).
        half_top = (92 - y) / 84 * 20
        stripes.append(f'M{f(50 - half_top)} {f(y)}L50 {f(y + 14)}L{f(50 + half_top)} {f(y)}')
    return edges + f'<path d="{"".join(stripes)}" stroke="{PAINT}" stroke-width="3.2" fill="none" stroke-linejoin="miter"/>'


SECTIONS = [
    ("marquage", "MARQUAGES AU SOL", "العلامات الأرضية", "Vus de dessus : ma voiture monte dans la voie de droite.", [
        ("ligne-continue", "Ligne continue", "خط متصل", road(solid(50) + my_car(64, 62))),
        ("ligne-discontinue", "Ligne discontinue", "خط متقطع", road(dashes(50, 8, 16, offset=4) + my_car(64, 62))),
        ("ligne-mixte-franchissable", "Ligne mixte, discontinue de mon côté", "خط مختلط، متقطع من جهتي",
         road(solid(46) + dashes(54, 8, 10, offset=2) + my_car(66, 62))),
        ("ligne-mixte-infranchissable", "Ligne mixte, continue de mon côté", "خط مختلط، متصل من جهتي",
         road(dashes(46, 8, 10, offset=2) + solid(54) + my_car(66, 62))),
        ("ligne-annonce", "Ligne d’annonce (traits longs)", "خط التنبيه (خطوط طويلة)",
         road(solid(50, top=4, bottom=30) + dashes(50, 14, 5, top=36) + my_car(64, 62))),
        ("fleche-rabattement", "Flèche de rabattement", "سهم الرجوع إلى اليمين",
         road(dashes(50, 14, 5, offset=2) + arrow(25, 80, 41, 24, PAINT, 4.5, 13, 7) + my_car(64, 62))),
        ("ligne-stop", "Ligne d’arrêt (STOP)", "خط التوقف (قف)",
         road(solid(50, top=40) + f'<rect x="52" y="34" width="40" height="6" fill="{PAINT}"/>'
              f'<text x="72" y="58" {NUM} font-size="13" fill="{PAINT}">STOP</text>' + my_car(65, 68))),
        ("ligne-cedez", "Ligne « cédez le passage »", "خط ترك الأولوية",
         road(solid(50, top=40) + f'<path d="M53 37H91" stroke="{PAINT}" stroke-width="5" stroke-dasharray="6 3.5"/>'
              f'<path d="M62 45H82L72 64Z" fill="none" stroke="{PAINT}" stroke-width="3" stroke-linejoin="miter"/>' + my_car(65, 70))),
        ("passage-pietons-sol", "Passage pour piétons (marquage)", "ممر الراجلين (علامة أرضية)",
         road("".join(f'<rect x="{x}" y="32" width="6" height="30" fill="{PAINT}"/>' for x in range(11, 90, 11)) + my_car(64, 68))),
        ("zone-hachures", "Zone hachurée (zébras)", "منطقة مخططة", road(chevrons())),
        ("fleches-selection", "Flèches de sélection", "أسهم اختيار الاتجاه",
         road(dashes(50, 8, 10, offset=2) + lane_arrow_straight(28, 26, 84) + lane_arrow_right(68, 84))),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs7.dc.html", SECTIONS, "Marquages · lot 7", "MARQUAGES AU SOL · LOT 7", "العلامات الأرضية · الدفعة السابعة",
                "marquages : lignes continue, discontinue, mixtes et d’annonce, rabattement, STOP, cédez le passage, passage pour piétons, zébras, flèches.", 1100)
