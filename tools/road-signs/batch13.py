"""Batch 13 of the road signs: bend chevrons and roadside markers, sand on the road, 70 and 90, the speed camera,
the slow-vehicle lane, yellow kerb lines and the safety-distance chevrons."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import NUM, WHITE, fit, truck  # noqa: E402
from batch7 import PAINT, dashes, my_car, road  # noqa: E402

KERB = "#9CA3AF"
KERB_YELLOW = "#FACC15"
REFLECTOR = "#F59E0B"


def chevron_board():
    """One white chevron on a blue board, pointing the way the road bends: here, to the left."""
    return (f'<rect x="12" y="12" width="76" height="76" rx="3" fill="{BLUE}"/>'
            f'<rect x="15.5" y="15.5" width="69" height="69" rx="1.5" fill="none" stroke="#fff" stroke-width="1.5"/>'
            '<path d="M58 22L30 50L58 78H72L44 50L72 22Z" fill="#fff"/>')


def chevrons_board():
    """Three white chevrons on a long blue board: a dangerous bend, here to the right."""
    marks = "".join(f'<path d="M{x} 35L{x + 13} 50L{x} 65H{x + 9}L{x + 22} 50L{x + 9} 35Z" fill="#fff"/>' for x in (17, 39, 61))
    return (f'<rect x="4" y="28" width="92" height="44" rx="3" fill="{BLUE}"/>'
            f'<rect x="7.5" y="31.5" width="85" height="37" rx="1.5" fill="none" stroke="#fff" stroke-width="1.5"/>' + marks)


def delineator():
    """The white post along the right-hand edge: a black band near the top carrying an amber reflector."""
    return (f'<path d="M37 96V12L63 4V96Z" fill="#fff" stroke="{INK}" stroke-width="1.2" stroke-linejoin="round"/>'
            f'<path d="M37.6 22L62.4 14.5V34L37.6 41.5Z" fill="{INK}"/>'
            f'<path d="M45 23.5L55 20.5V31.5L45 34.5Z" fill="{REFLECTOR}"/>')


def kilometre_stone():
    """A kilometre stone of a national road: red head with the road's number, white body with the distance."""
    return (f'<path d="M28 96V38A22 22 0 0 1 72 38V96Z" fill="#fff" stroke="{INK}" stroke-width="1.5"/>'
            f'<path d="M28.75 46V38A21.25 21.25 0 0 1 71.25 38V46Z" fill="{RED}"/>'
            f'<text x="50" y="39" {NUM} font-size="12" fill="#fff">RN 5</text>'
            f'<text x="50" y="75" {NUM} font-size="24" fill="{INK}">42</text>'
            f'<path d="M28 88H72" stroke="{INK}" stroke-width="1.2"/>')


def sand():
    """Dunes drifting onto the road, wind streaks blowing more sand in from the left."""
    road_line = f'<path d="M21 77H79" stroke="{INK}" stroke-width="2.5"/>'
    dunes = f'<path d="M24 76Q33 64 42 72Q55 46 76 76Z" fill="{INK}"/>'
    grains = "".join(f'<circle cx="{x}" cy="{y}" r="1.3" fill="{INK}"/>' for x, y in ((46, 52), (51, 49), (41, 57)))
    wind = (f'<path d="M33 50H42M30 57H38M36 43H44" stroke="{INK}" stroke-width="2.2" stroke-linecap="round" fill="none"/>')
    return warning(road_line + dunes + grains + wind)


def speed(number):
    return prohibition(f'<text x="50" y="64" {NUM} font-size="40" fill="{INK}" letter-spacing="-1">{number}</text>')


def speed_camera():
    """A box camera on a pole with its lens and flash: the speed is checked by an automatic radar."""
    camera = (f'<rect x="47" y="58" width="6" height="26" fill="#fff"/>'
              f'<rect x="24" y="32" width="52" height="28" rx="4" fill="#fff"/>'
              f'<rect x="56" y="26" width="14" height="7" rx="1.5" fill="#fff"/>'
              f'<circle cx="42" cy="46" r="9" fill="{BLUE}"/><circle cx="42" cy="46" r="4.5" fill="#fff"/>'
              f'<rect x="58" y="40" width="12" height="9" rx="1.5" fill="{BLUE}"/>')
    flash = f'<path d="M76 24L84 18M78 32H87M76 40L84 46" stroke="#fff" stroke-width="2.5" stroke-linecap="round"/>'
    return information(camera + flash)


def slow_lane():
    """Two lanes going up: the left one for overtaking, the right one for the lorry."""
    lanes = f'<path d="M50 14V86" stroke="#fff" stroke-width="2.5" stroke-dasharray="7 6"/>'
    up = arrow(31, 82, 31, 20, "#fff", 6, head=14, spread=9)
    lorry = fit(truck(WHITE), 47.5, 52, 0.62, (69, 46)) + arrow(69, 82, 69, 62, "#fff", 4, head=9, spread=6)
    return information(lanes + up + lorry)


def kerb(dashed):
    """The pavement on the right, its kerb painted yellow: continuous, no stopping; dashed, no parking."""
    pavement = f'<path d="M78 4H88A8 8 0 0 1 96 12V88A8 8 0 0 1 88 96H78Z" fill="{KERB}"/>'
    line = (f'<path d="M79.5 4V96" stroke="{KERB_YELLOW}" stroke-width="4"'
            + (' stroke-dasharray="10 7"' if dashed else '') + '/>')
    return road(pavement + line + dashes(40, 14, 8) + my_car(52, 64))


def distance_chevrons():
    """Chevrons painted in the lane, pointing forward: I keep at least two of them to the vehicle ahead."""
    marks = "".join(f'M58 {y + 10}L71 {y}L84 {y + 10}' for y in (24, 42, 60))
    ahead = (f'<rect x="64" y="4" width="14" height="14" rx="3" fill="{RED}"/>')
    return road(dashes(50, 14, 8) + f'<path d="{marks}" stroke="{PAINT}" stroke-width="4" fill="none"/>'
                + ahead + my_car(64, 74))


SECTIONS = [
    ("danger", "BALISES ET DANGERS", "العلامات والأخطار", "balises de virage et bornes", [
        ("balise-virage-chevron", "Balise de virage : un chevron", "علامة المنعطف: سهم واحد", chevron_board()),
        ("balise-multichevrons", "Balise de virage : plusieurs chevrons", "علامة المنعطف: عدة أسهم", chevrons_board()),
        ("borne-delineation", "Borne de délinéation (bord de la route)", "عمود تحديد حافة الطريق", delineator()),
        ("borne-kilometrique", "Borne kilométrique (route nationale)", "علامة كيلومترية (طريق وطني)", kilometre_stone()),
        ("chaussee-ensablee", "Chaussée ensablée", "خطر زحف الرمال على الطريق", sand()),
    ]),
    ("interdiction", "LIMITATIONS DE VITESSE", "تحديد السرعة", "cercle rouge", [
        ("vitesse-70", "Vitesse limitée à 70 km/h", "السرعة القصوى 70 كلم/سا", speed(70)),
        ("vitesse-90", "Vitesse limitée à 90 km/h", "السرعة القصوى 90 كلم/سا", speed(90)),
    ]),
    ("indication", "INDICATIONS", "الإرشادات", "carré bleu", [
        ("controle-radar", "Contrôle automatique de vitesse (radar)", "مراقبة آلية للسرعة (رادار)", speed_camera()),
        ("voie-vehicules-lents", "Voie pour véhicules lents", "مسلك المركبات البطيئة", slow_lane()),
    ]),
    ("marquage", "MARQUAGES", "العلامات الأرضية", "vus de dessus", [
        ("ligne-jaune-continue", "Ligne jaune continue le long du trottoir", "خط أصفر متصل على حافة الرصيف", kerb(False)),
        ("ligne-jaune-discontinue", "Ligne jaune discontinue le long du trottoir", "خط أصفر متقطع على حافة الرصيف", kerb(True)),
        ("chevrons-distance", "Chevrons de distance de sécurité", "علامات مسافة الأمان", distance_chevrons()),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs13.dc.html", SECTIONS, "Lot 13", "LOT 13", "الدفعة الثالثة عشرة",
                "balises de virage, bornes, sable, 70 et 90, radar, véhicules lents, lignes jaunes, chevrons de distance.", 1100)
