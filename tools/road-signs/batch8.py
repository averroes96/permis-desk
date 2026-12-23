"""Batch 8: traffic lights and the gestures of a police officer directing traffic."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403

HOUSING = "#1F2937"
OFF = "#4B5563"
LIT_RED = "#E5132B"
LIT_AMBER = "#F59E0B"
LIT_GREEN = "#16A34A"
UNIFORM = "#1E3A8A"
SKIN = "#E8B98F"
BACKDROP = "#E5E7EB"


def three_lights(lit, x=34, width=32, rays=False):
    """A traffic light: red, amber and green from the top; `lit` is the one switched on."""
    cx = x + width / 2
    out = [f'<rect x="{f(x)}" y="4" width="{f(width)}" height="92" rx="8" fill="{HOUSING}"/>']
    for color, cy in ((LIT_RED, 22), (LIT_AMBER, 50), (LIT_GREEN, 78)):
        out.append(f'<circle cx="{f(cx)}" cy="{cy}" r="10.5" fill="{color if color == lit else OFF}"/>')
    if rays:
        # Short strokes either side of the lit lamp: it is flashing.
        cy = {LIT_RED: 22, LIT_AMBER: 50, LIT_GREEN: 78}[lit]
        for side in (-1, 1):
            edge = cx + side * (width / 2 + 3)
            out.append(f'<path d="M{f(edge)} {cy}H{f(edge + side * 9)}M{f(edge)} {cy - 8}L{f(edge + side * 7)} {cy - 14}'
                       f'M{f(edge)} {cy + 8}L{f(edge + side * 7)} {cy + 14}" stroke="{lit}" stroke-width="3" stroke-linecap="round"/>')
    return "".join(out)


def standing_man(cx, top, color):
    return (f'<circle cx="{f(cx)}" cy="{f(top + 4)}" r="4" fill="{color}"/>'
            f'<rect x="{f(cx - 5)}" y="{f(top + 9)}" width="10" height="14" rx="2" fill="{color}"/>'
            f'<rect x="{f(cx - 4.5)}" y="{f(top + 22)}" width="3.6" height="12" fill="{color}"/><rect x="{f(cx + 0.9)}" y="{f(top + 22)}" width="3.6" height="12" fill="{color}"/>')


def pedestrian_lights(red_lit):
    red = LIT_RED if red_lit else OFF
    green = LIT_GREEN if not red_lit else OFF
    return (f'<rect x="28" y="4" width="44" height="92" rx="8" fill="{HOUSING}"/>'
            f'<rect x="33" y="9" width="34" height="38" rx="4" fill="#111"/><rect x="33" y="53" width="34" height="38" rx="4" fill="#111"/>'
            + standing_man(50, 10, red) + pedestrian(0, 12, 0.72, green))


def officer(arms):
    """A traffic police officer seen from the front, in uniform and white gloves."""
    body = (f'<rect x="4" y="4" width="92" height="92" rx="8" fill="{BACKDROP}"/>'
            f'<circle cx="50" cy="26" r="7" fill="{SKIN}"/>'
            f'<path d="M42 18H58V14.5Q50 9 42 14.5Z" fill="{UNIFORM}"/><rect x="41.5" y="17" width="17" height="2.6" fill="#fff"/>'
            f'<rect x="40" y="34" width="20" height="30" rx="3" fill="{UNIFORM}"/>'
            f'<rect x="41" y="63" width="8" height="27" rx="1.5" fill="{UNIFORM}"/><rect x="51" y="63" width="8" height="27" rx="1.5" fill="{UNIFORM}"/>'
            f'<rect x="39" y="88" width="10" height="4" rx="1.5" fill="{HOUSING}"/><rect x="51" y="88" width="10" height="4" rx="1.5" fill="{HOUSING}"/>')
    if arms == "raised":
        limbs = [((42, 37), (35, 9)), ((58, 37), (61, 62))]
    else:
        limbs = [((42, 38), (12, 38)), ((58, 38), (88, 38))]
    out = [body]
    for (x1, y1), (x2, y2) in limbs:
        out.append(f'<path d="M{x1} {y1}L{x2} {y2}" stroke="{UNIFORM}" stroke-width="7" stroke-linecap="round"/>')
        out.append(f'<circle cx="{x2}" cy="{y2}" r="4.2" fill="#fff" stroke="{HOUSING}" stroke-width="0.8"/>')
    return "".join(out)


SECTIONS = [
    ("signal", "FEUX", "الأضواء", "Feux tricolores, feux de piétons, de passage à niveau et d’affectation des voies.", [
        ("feu-rouge", "Feu rouge", "الضوء الأحمر", three_lights(LIT_RED)),
        ("feu-orange", "Feu orange fixe", "الضوء البرتقالي الثابت", three_lights(LIT_AMBER)),
        ("feu-vert", "Feu vert", "الضوء الأخضر", three_lights(LIT_GREEN)),
        ("feu-orange-clignotant", "Feu orange clignotant", "الضوء البرتقالي الوامض", three_lights(LIT_AMBER, rays=True)),
        ("feu-rouge-fleche-verte", "Feu rouge avec flèche verte à droite", "ضوء أحمر مع سهم أخضر إلى اليمين",
         three_lights(LIT_RED, x=18, width=30)
         + f'<rect x="52" y="62" width="30" height="32" rx="6" fill="{HOUSING}"/><circle cx="67" cy="78" r="11" fill="#111"/>'
         + arrow(59, 78, 76, 78, LIT_GREEN, 4, 8, 6)),
        ("feu-pietons-rouge", "Feu piétons rouge", "ضوء الراجلين الأحمر", pedestrian_lights(True)),
        ("feu-pietons-vert", "Feu piétons vert", "ضوء الراجلين الأخضر", pedestrian_lights(False)),
        ("feu-passage-niveau", "Feux rouges clignotants de passage à niveau", "أضواء حمراء وامضة عند الممر المستوي",
         f'<rect x="6" y="32" width="88" height="36" rx="18" fill="{HOUSING}"/>'
         f'<circle cx="28" cy="50" r="13" fill="{LIT_RED}"/><circle cx="72" cy="50" r="13" fill="{OFF}"/>'
         f'<path d="M28 24V29M12 30L16 34M44 30L40 34M28 76V71M12 70L16 66M44 70L40 66" stroke="{LIT_RED}" stroke-width="3" stroke-linecap="round"/>'),
        ("voie-fermee", "Voie fermée (croix rouge)", "مسلك مغلق (صليب أحمر)",
         f'<rect x="8" y="8" width="84" height="84" rx="8" fill="{HOUSING}"/>'
         f'<path d="M28 28L72 72M72 28L28 72" stroke="{LIT_RED}" stroke-width="11" stroke-linecap="round"/>'),
        ("voie-ouverte", "Voie ouverte (flèche verte)", "مسلك مفتوح (سهم أخضر)",
         f'<rect x="8" y="8" width="84" height="84" rx="8" fill="{HOUSING}"/>' + arrow(50, 20, 50, 80, LIT_GREEN, 10, 20, 15)),
    ]),
    ("signal", "AGENT DE CIRCULATION", "شرطي المرور", "Ses gestes passent avant les feux et les panneaux.", [
        ("agent-bras-leve", "Agent : bras levé", "الشرطي: الذراع مرفوعة", officer("raised")),
        ("agent-bras-tendus", "Agent : bras tendus, de face", "الشرطي: الذراعان ممدودتان، من الأمام", officer("spread")),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs8.dc.html", SECTIONS, "Feux et agents · lot 8", "FEUX ET AGENT · LOT 8", "الأضواء وشرطي المرور · الدفعة الثامنة",
                "signaux : feux tricolores, piétons, passage à niveau, affectation des voies, gestes de l’agent.", 1400)
