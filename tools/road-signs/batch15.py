"""Batch 15 of the road signs: zone 30, paid parking, pharmacy and mosque, separate paths for pedestrians and cycles,
three sub-plates, the directional and cyclists' lights and the bus-stop zigzag."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import NUM, WHITE, bicycle, fit  # noqa: E402
from batch3 import service  # noqa: E402
from batch4 import ARABIC  # noqa: E402
from batch6 import plate  # noqa: E402
from batch7 import dashes, my_car, road  # noqa: E402
from batch8 import HOUSING, LIT_AMBER, LIT_GREEN, LIT_RED, OFF  # noqa: E402

GREYED = "#9CA3AF"
KERB = "#9CA3AF"
KERB_YELLOW = "#FACC15"
LAMP = "#111"


def zone(ended):
    """A white zone panel: the 30 disc and the word ZONE. Greyed and barred where the zone ends."""
    ring, text = (GREYED, GREYED) if ended else (RED, INK)
    disc = (f'<circle cx="50" cy="38" r="25" fill="{ring}"/><circle cx="50" cy="38" r="19.5" fill="#fff"/>'
            f'<text x="50" y="49" {NUM} font-size="23" fill="{text}" letter-spacing="-0.5">30</text>')
    panel = f'<rect x="16" y="5" width="68" height="90" rx="4" fill="#fff" stroke="{INK}" stroke-width="2"/>'
    word = f'<text x="50" y="86" {NUM} font-size="17" fill="{text}">ZONE</text>'
    bar = f'<path d="M22 90L78 10" stroke="{INK}" stroke-width="5"/>' if ended else ""
    return panel + disc + word + bar


def paid_parking():
    """The parking P with a coin marked DA: parking is paid here."""
    return information(f'<text x="38" y="72" {NUM} font-size="56" fill="#fff">P</text>'
                       f'<circle cx="71" cy="60" r="14" fill="#fff"/>'
                       f'<text x="71" y="65" {NUM} font-size="12" fill="{BLUE}">DA</text>')


def pharmacy():
    return service(f'<path d="M43 26H57V39H70V53H57V66H43V53H30V39H43Z" fill="{GREEN}"/>')


def mosque():
    """A dome on a hall, a minaret beside it, a crescent on top."""
    hall = f'<rect x="28" y="51" width="36" height="19" fill="{INK}"/><path d="M31 52C31 39 46 38 46 28C46 38 61 39 61 52Z" fill="{INK}"/>'
    door = f'<path d="M42 70V62Q46 57 50 62V70Z" fill="#fff"/>'
    minaret = (f'<rect x="66" y="32" width="7" height="38" fill="{INK}"/><path d="M64.5 32H74.5L69.5 22Z" fill="{INK}"/>'
               f'<rect x="64.5" y="40" width="10" height="2.5" fill="{INK}"/>')
    crescent = f'<path d="M48.5 17.5A5 5 0 1 0 48.5 26.5A4.6 4.6 0 0 1 48.5 17.5Z" fill="{INK}"/>'
    return service(hall + door + minaret + crescent)


def separate_paths():
    """A white line splits the disc: pedestrians on the left half, cycles on the right."""
    return mandatory(f'<path d="M50 5V95" stroke="#fff" stroke-width="3"/>'
                     + pedestrian(-21, -6, 0.8, WHITE) + fit(bicycle(WHITE, 3.6), 50, 60, 0.7, (72, 52)))


def arrow_plate():
    return plate(arrow(22, 50, 80, 50, INK, 6, head=13, spread=9))


def except_bus_plate():
    return plate(f'<text x="50" y="47" {NUM} font-size="16" fill="{INK}">SAUF BUS</text>'
                 f'<text x="50" y="63" {ARABIC} font-size="10" fill="{INK}">ما عدا الحافلات</text>')


def rain_plate():
    """A cloud with rain under it: the sign above applies when it rains."""
    cloud = (f'<path d="M34 51A8 8 0 0 1 38 36A11 11 0 0 1 59 33A9 9 0 0 1 68 51Z" fill="{INK}"/>')
    drops = f'<path d="M40 56L37 64M50 56L47 64M60 56L57 64" stroke="{INK}" stroke-width="2.6" stroke-linecap="round"/>'
    return plate(cloud + drops)


def arrow_light():
    """A traffic light whose bottom lamp shows a green arrow to the left: that way only, I may go."""
    out = [f'<rect x="34" y="4" width="32" height="92" rx="8" fill="{HOUSING}"/>']
    for cy in (22, 50):
        out.append(f'<circle cx="50" cy="{cy}" r="10.5" fill="{OFF}"/>')
    out.append(f'<circle cx="50" cy="78" r="10.5" fill="{LAMP}"/>')
    out.append(arrow(58.5, 78, 41, 78, LIT_GREEN, 4.5, head=8, spread=6.5))
    return "".join(out)


def cyclist_light():
    """The cyclists' own light: a bicycle in each lamp, here the green one lit."""
    out = [f'<rect x="34" y="4" width="32" height="92" rx="8" fill="{HOUSING}"/>']
    for colour, cy in ((LIT_RED, 22), (LIT_AMBER, 50), (LIT_GREEN, 78)):
        lit = colour == LIT_GREEN
        out.append(f'<circle cx="50" cy="{cy}" r="10.5" fill="{LAMP}"/>')
        out.append(fit(bicycle(colour if lit else OFF, 3.8), 50, 60, 0.4, (50, cy)))
    return "".join(out)


def bus_stop_zigzag():
    """A yellow zigzag along the kerb at a bus stop: no stopping and no parking there except for buses."""
    pavement = f'<path d="M78 4H88A8 8 0 0 1 96 12V88A8 8 0 0 1 88 96H78Z" fill="{KERB}"/>'
    points = "".join(f'{"M" if i == 0 else "L"}{66 if i % 2 else 76} {10 + i * 8}' for i in range(11))
    zigzag = (f'<path d="{points}" stroke="{KERB_YELLOW}" stroke-width="3" fill="none" stroke-linejoin="miter"/>'
              f'<path d="M78 8V92" stroke="{KERB_YELLOW}" stroke-width="3"/>')
    word = f'<text x="54" y="54" {NUM} font-size="9" fill="{KERB_YELLOW}">BUS</text>'
    return road(pavement + zigzag + dashes(36, 14, 8) + word + my_car(15, 60))


SECTIONS = [
    ("interdiction", "ZONE 30", "منطقة 30", "panneau de zone", [
        ("zone-30", "Zone 30", "منطقة 30", zone(False)),
        ("fin-zone-30", "Sortie de zone 30", "نهاية منطقة 30", zone(True)),
    ]),
    ("obligation", "OBLIGATIONS", "الإجبار", "disque bleu", [
        ("pietons-cycles-separes", "Chemin obligatoire pour piétons et cycles, séparés", "طريق إجباري للراجلين والدراجات، منفصل",
         separate_paths()),
    ]),
    ("indication", "SERVICES", "الخدمات", "carré bleu", [
        ("parking-payant", "Parking payant", "موقف سيارات بمقابل", paid_parking()),
        ("pharmacie", "Pharmacie", "صيدلية", pharmacy()),
        ("mosquee", "Mosquée", "مسجد", mosque()),
    ]),
    ("panonceau", "PANONCEAUX", "اللوحات الإضافية", "sous le panneau", [
        ("panonceau-fleche", "Panonceau de direction", "لوحة الاتجاه", arrow_plate()),
        ("panonceau-sauf-bus", "Panonceau : sauf bus", "لوحة: ما عدا الحافلات", except_bus_plate()),
        ("panonceau-pluie", "Panonceau : par temps de pluie", "لوحة: عند تساقط المطر", rain_plate()),
    ]),
    ("signal", "FEUX", "الأضواء", "feux particuliers", [
        ("feu-fleche-gauche", "Feu directionnel : flèche verte à gauche", "ضوء الاتجاه: سهم أخضر إلى اليسار", arrow_light()),
        ("feu-cyclistes", "Feu pour cyclistes", "ضوء خاص بالدراجات", cyclist_light()),
    ]),
    ("marquage", "MARQUAGES", "العلامات الأرضية", "vus de dessus", [
        ("zigzag-arret-bus", "Zigzag jaune d’arrêt de bus", "خط أصفر متعرج لموقف الحافلات", bus_stop_zigzag()),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs15.dc.html", SECTIONS, "Lot 15", "LOT 15", "الدفعة الخامسة عشرة",
                "zone 30, parking payant, pharmacie, mosquée, chemins séparés, panonceaux, feux particuliers, zigzag de bus.", 1300)
