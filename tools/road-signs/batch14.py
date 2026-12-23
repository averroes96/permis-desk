"""Batch 14 of the road signs: roadworks. Yellow temporary danger signs, the cone, barrier and position board,
the flagman's paddle, the diversion plate and the yellow temporary markings."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import NUM, small_car, worker  # noqa: E402
from batch4 import ARABIC  # noqa: E402
from batch7 import dashes, my_car, road  # noqa: E402
from batch8 import LIT_GREEN, LIT_RED  # noqa: E402

CONE = "#EA580C"
MARK_YELLOW = "#FACC15"
BASE = "#1F2937"


def temporary(inner):
    """The danger triangle of a worksite: the same red border, a yellow field."""
    return (f'<path d="M50 7L95 87H5Z" fill="{RED}" stroke="{RED}" stroke-width="6" stroke-linejoin="round"/>'
            f'<path d="M50 22L82 79H18Z" fill="{YELLOW}"/>' + inner)


def clip(polygon, x0, y0, x1, y1):
    """Cuts a convex polygon to a rectangle (Sutherland-Hodgman), so diagonal stripes stop at the board's edge."""
    def cut(points, inside, cross):
        out = []
        for i, p in enumerate(points):
            q = points[i - 1]
            if inside(p):
                if not inside(q):
                    out.append(cross(q, p))
                out.append(p)
            elif inside(q):
                out.append(cross(q, p))
        return out

    def at_x(x):
        return lambda a, b: (x, a[1] + (b[1] - a[1]) * (x - a[0]) / (b[0] - a[0]))

    def at_y(y):
        return lambda a, b: (a[0] + (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]), y)

    points = polygon
    for inside, cross in ((lambda p: p[0] >= x0, at_x(x0)), (lambda p: p[0] <= x1, at_x(x1)),
                          (lambda p: p[1] >= y0, at_y(y0)), (lambda p: p[1] <= y1, at_y(y1))):
        points = cut(points, inside, cross) if points else points
    return points


def stripes(x0, y0, x1, y1, width, falling_right=True):
    """Red bands across a white rectangle, sloping at 45 degrees."""
    out = [f'<rect x="{f(x0)}" y="{f(y0)}" width="{f(x1 - x0)}" height="{f(y1 - y0)}" fill="#fff"/>']
    height = y1 - y0
    start = x0 - height - width
    k = 0
    while start < x1 + height:
        if k % 2 == 0:
            if falling_right:
                band = [(start, y0), (start + width, y0), (start + width + height, y1), (start + height, y1)]
            else:
                band = [(start + height, y0), (start + height + width, y0), (start + width, y1), (start, y1)]
            piece = clip(band, x0, y0, x1, y1)
            if len(piece) >= 3:
                out.append('<path d="M' + "L".join(f"{f(x)} {f(y)}" for x, y in piece) + f'Z" fill="{RED}"/>')
        start += width
        k += 1
    return "".join(out)


def cone():
    """A traffic cone: orange, two white bands, a dark base."""
    def half(y):
        return 5 + 15 * (y - 12) / 74

    bands = "".join(f'<path d="M{f(50 - half(a))} {a}H{f(50 + half(a))}L{f(50 + half(b))} {b}H{f(50 - half(b))}Z" fill="#fff"/>'
                    for a, b in ((32, 42), (56, 66)))
    return (f'<rect x="20" y="84" width="60" height="9" rx="2" fill="{BASE}"/>'
            f'<path d="M45 12H55L70 86H30Z" fill="{CONE}" stroke-linejoin="round"/>' + bands)


def barrier():
    """A worksite barrier: a red and white striped bar on two dark legs, a flashing lamp on top."""
    legs = f'<path d="M22 58V90M78 58V90M14 90H30M70 90H86" stroke="{BASE}" stroke-width="4" stroke-linecap="round"/>'
    lamp = (f'<rect x="20" y="22" width="12" height="10" rx="3" fill="{AMBER}" stroke="{BASE}" stroke-width="1.5"/>'
            f'<path d="M26 32V36" stroke="{BASE}" stroke-width="2"/>')
    bar = stripes(6, 36, 94, 58, 9) + f'<rect x="6" y="36" width="88" height="22" fill="none" stroke="{RED}" stroke-width="1.2"/>'
    return legs + lamp + bar


def position_board():
    """The board at the end of a worksite: the bands slope down towards the side where I pass, here the right."""
    return stripes(22, 6, 78, 94, 10) + f'<rect x="22" y="6" width="56" height="88" fill="none" stroke="{RED}" stroke-width="1.5"/>'


def paddle(colour):
    """The flagman's paddle: a red face to stop the traffic, a green face to let it through."""
    return (f'<rect x="45.5" y="66" width="9" height="30" rx="2" fill="{BASE}"/>'
            f'<circle cx="50" cy="38" r="33" fill="#fff" stroke="{BASE}" stroke-width="1.5"/>'
            f'<circle cx="50" cy="38" r="28" fill="{colour}"/>')


def diversion():
    """A yellow plate: the road is closed ahead, follow the diversion the arrow shows."""
    return (f'<rect x="4" y="16" width="92" height="68" rx="5" fill="{YELLOW}" stroke="{INK}" stroke-width="2"/>'
            f'<text x="50" y="37" {NUM} font-size="14" fill="{INK}">DÉVIATION</text>'
            f'<text x="50" y="52" {ARABIC} font-size="12" fill="{INK}">تحويلة</text>'
            + arrow(24, 72, 78, 72, INK, 5, head=11, spread=7))


def temporary_marking():
    """Yellow lines painted over the white ones: the works close the right side and push my lane to the left,
    across the old white line. During the works, I follow the yellow."""
    cones = "".join(f'<path d="M{x} {y}L{x + 4} {y + 9}H{x - 4}Z" fill="{CONE}"/>' for x, y in ((81, 8), (81, 24), (81, 40)))
    centre = (f'<path d="M50 96V72C50 58 32 58 32 44V4" stroke="{MARK_YELLOW}" stroke-width="3.5" fill="none" '
              f'stroke-dasharray="12 7"/>')
    edge = f'<path d="M90 96V72C90 60 68 60 68 48V4" stroke="{MARK_YELLOW}" stroke-width="3.5" fill="none"/>'
    return road(dashes(50, 14, 8, bottom=62) + cones + centre + edge + my_car(63, 70))


SECTIONS = [
    ("danger", "DANGERS TEMPORAIRES", "الأخطار المؤقتة", "triangle à fond jaune", [
        ("travaux-temporaire", "Travaux (signalisation temporaire)", "أشغال (إشارة مؤقتة)", temporary(worker(INK))),
        ("chaussee-retrecie-temporaire", "Chaussée rétrécie (temporaire)", "ضيق الطريق (مؤقت)",
         temporary(f'<path d="M37 77V63L44 52V42M63 77V63L56 52V42" stroke="{INK}" stroke-width="5" fill="none"/>')),
        ("chaussee-glissante-temporaire", "Chaussée glissante (temporaire)", "طريق زلق (مؤقت)",
         temporary(small_car(41, 40, INK)
                   + f'<path d="M45 60C41 64.5 48.5 67 43.5 73M55 60C59 64.5 51.5 67 56.5 73" stroke="{INK}" stroke-width="2.6" fill="none" stroke-linecap="round"/>')),
        ("feux-temporaires", "Feux de chantier (temporaires)", "أضواء الورشة (مؤقتة)",
         temporary(f'<rect x="43.5" y="40" width="13" height="37" rx="3" fill="{INK}"/><circle cx="50" cy="47" r="4" fill="{LIT_RED}"/>'
                   f'<circle cx="50" cy="58.5" r="4" fill="#FB923C"/><circle cx="50" cy="70" r="4" fill="{LIT_GREEN}"/>')),
    ]),
    ("danger", "BALISAGE DE CHANTIER", "تحديد الورشة", "cônes, barrières, balises", [
        ("cone-chantier", "Cône de chantier", "مخروط الورشة", cone()),
        ("barriere-chantier", "Barrière de chantier", "حاجز الورشة", barrier()),
        ("balise-chantier", "Balise de position de chantier", "علامة موقع الورشة", position_board()),
    ]),
    ("signal", "PIQUET DU SIGNALEUR", "لوحة عامل الإشارة", "tenu par le personnel du chantier", [
        ("piquet-rouge", "Piquet du signaleur : face rouge", "لوحة عامل الإشارة: الوجه الأحمر", paddle(LIT_RED)),
        ("piquet-vert", "Piquet du signaleur : face verte", "لوحة عامل الإشارة: الوجه الأخضر", paddle(LIT_GREEN)),
    ]),
    ("indication", "DÉVIATION", "التحويلة", "panneau jaune", [
        ("deviation", "Déviation", "تحويلة", diversion()),
    ]),
    ("marquage", "MARQUAGE TEMPORAIRE", "العلامات المؤقتة", "lignes jaunes", [
        ("marquage-jaune-temporaire", "Marquage jaune temporaire", "علامات أرضية صفراء مؤقتة", temporary_marking()),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs14.dc.html", SECTIONS, "Lot 14", "LOT 14", "الدفعة الرابعة عشرة",
                "panneaux de chantier : dangers temporaires, cônes, barrières, piquet du signaleur, déviation, marquage jaune.", 1300)
