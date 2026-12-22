"""Batch 2 of the road signs: the harder pictograms, more limits, and the town entry and exit signs."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403

WHITE = "#fff"
GREY = "#64748B"


def fit(inner, cx, cy, scale, at=(50, 60)):
    """Draws a pictogram designed around (cx, cy) scaled and centred on `at`."""
    return f'<g transform="translate({f(at[0])} {f(at[1])}) scale({f(scale)}) translate({f(-cx)} {f(-cy)})">{inner}</g>'


def small_car(x, y, color):
    """A car seen from behind, 18 wide, top at y."""
    return (f'<path d="M{f(x + 3)} {f(y + 6)}L{f(x + 5.5)} {f(y)}H{f(x + 12.5)}L{f(x + 15)} {f(y + 6)}Z" fill="{color}"/>'
            f'<rect x="{f(x)}" y="{f(y + 5)}" width="18" height="9" rx="2" fill="{color}"/>'
            f'<rect x="{f(x + 1.5)}" y="{f(y + 13)}" width="3.5" height="4" rx="1" fill="{color}"/><rect x="{f(x + 13)}" y="{f(y + 13)}" width="3.5" height="4" rx="1" fill="{color}"/>')


def bicycle(color, width=3):
    rear, front, bracket, seat, head_tube = (37, 67), (63, 67), (50, 67), (46, 54), (59, 54)
    def pt(p):
        return f"{f(p[0])} {f(p[1])}"
    return (f'<circle cx="{rear[0]}" cy="{rear[1]}" r="8" fill="none" stroke="{color}" stroke-width="{width}"/>'
            f'<circle cx="{front[0]}" cy="{front[1]}" r="8" fill="none" stroke="{color}" stroke-width="{width}"/>'
            f'<path d="M{pt(rear)}L{pt(bracket)}L{pt(seat)}Z M{pt(seat)}L{pt(head_tube)}L{pt(bracket)} M{pt(head_tube)}L{pt(front)} M42 52H50 M56 50.5H62" '
            f'stroke="{color}" stroke-width="{width * 0.8}" fill="none" stroke-linejoin="round" stroke-linecap="round"/>')


def cow(color):
    return (f'<path d="M38 52H62Q65 52 65 55V62Q65 64 63 64H40Q38 64 38 62Z" fill="{color}"/>'
            f'<rect x="40" y="62" width="3" height="11" fill="{color}"/><rect x="45" y="62" width="3" height="11" fill="{color}"/>'
            f'<rect x="56" y="62" width="3" height="11" fill="{color}"/><rect x="61" y="62" width="3" height="11" fill="{color}"/>'
            f'<path d="M39 53L33 51L29.5 55L30.5 59L34.5 60.5L39 58Z" fill="{color}"/>'
            f'<path d="M33.5 51.5L31.5 47.5M36 52L36.5 48M65 55Q68.5 58 67.5 65" stroke="{color}" stroke-width="1.6" fill="none" stroke-linecap="round"/>')


def camel(color):
    return (f'<path d="M41 58Q42 51 47 50Q51 42 56.5 49Q62 50 63.5 55Q64.5 60 62 61.5H45Q41 61.5 41 58Z" fill="{color}"/>'
            f'<path d="M45 53Q40 52 38 47L36.5 44.5Q33.5 43.5 30.5 45.5L30.5 48.5L34 49Q35 56 41 60Z" fill="{color}"/>'
            f'<rect x="44.5" y="60" width="2.4" height="14" rx="1" fill="{color}"/><rect x="48.3" y="60" width="2.4" height="14" rx="1" fill="{color}"/>'
            f'<rect x="56.5" y="60" width="2.4" height="14" rx="1" fill="{color}"/><rect x="60.2" y="60" width="2.4" height="14" rx="1" fill="{color}"/>'
            f'<path d="M63.5 56Q66 59.5 65 64" stroke="{color}" stroke-width="1.4" fill="none" stroke-linecap="round"/>')


def locomotive(color):
    return (f'<rect x="38" y="56" width="18" height="11" rx="1.5" fill="{color}"/>'
            f'<rect x="53" y="47" width="11" height="20" rx="1.5" fill="{color}"/><rect x="56" y="50" width="5" height="5" fill="#fff"/>'
            f'<rect x="40.5" y="48" width="4.5" height="9" fill="{color}"/><rect x="39.5" y="46.5" width="6.5" height="2.5" fill="{color}"/>'
            f'<path d="M38 61L32.5 68H38Z" fill="{color}"/>'
            f'<circle cx="42.5" cy="70" r="3.6" fill="{color}"/><circle cx="51" cy="70" r="3.6" fill="{color}"/><circle cx="59.5" cy="70" r="3.6" fill="{color}"/>')


def worker(color):
    return (f'<circle cx="45" cy="42.5" r="4" fill="{color}"/>'
            f'<path d="M46 48.5L52 60M52 60L46.5 74M52 60L58 73M47.5 52L57.5 57" stroke="{color}" stroke-width="4.2" stroke-linecap="round" stroke-linejoin="round" fill="none"/>'
            f'<path d="M53.5 49.5L63 66" stroke="{color}" stroke-width="2.2" stroke-linecap="round"/>'
            f'<path d="M61 64.5L67.5 70.5L64.5 74L59 68Z" fill="{color}"/>'
            f'<path d="M29.5 77Q35.5 66.5 42 77Z" fill="{color}"/>')


def windsock():
    def top(x):
        return 45.5 + 3.5 * (x - 39) / 24
    def bottom(x):
        return 58.5 - 3.5 * (x - 39) / 24
    out = [f'<path d="M38 77V43" stroke="{INK}" stroke-width="3" stroke-linecap="round"/>']
    edges = [39, 47, 55, 63]
    for i in range(3):
        a, b = edges[i], edges[i + 1]
        color = RED if i % 2 == 0 else "#fff"
        out.append(f'<path d="M{f(a)} {f(top(a))}L{f(b)} {f(top(b))}V{f(bottom(b))}L{f(a)} {f(bottom(a))}Z" fill="{color}" stroke="{INK}" stroke-width="1.2" stroke-linejoin="round"/>')
    return "".join(out)


def truck(color):
    return (f'<rect x="38" y="40" width="30" height="21" rx="1.5" fill="{color}"/>'
            f'<path d="M37 61V48H31Q29 48 28.5 50L27 55V61Z" fill="{color}"/><path d="M30.5 50.5H35.5V55H29.5Z" fill="#fff"/>'
            f'<circle cx="33" cy="63.5" r="4" fill="{color}"/><circle cx="53" cy="63.5" r="4" fill="{color}"/><circle cx="62" cy="63.5" r="4" fill="{color}"/>'
            f'<circle cx="33" cy="63.5" r="1.5" fill="#fff"/><circle cx="53" cy="63.5" r="1.5" fill="#fff"/><circle cx="62" cy="63.5" r="1.5" fill="#fff"/>')


def bus(color, window):
    return (f'<rect x="20" y="37" width="60" height="25" rx="4" fill="{color}"/>'
            + "".join(f'<rect x="{x}" y="41" width="10" height="9" rx="1.5" fill="{window}"/>' for x in (24, 37, 50))
            + f'<rect x="63" y="41" width="12" height="18" rx="1.5" fill="{window}"/>'
            f'<circle cx="32" cy="63" r="5" fill="{color}" stroke="{window}" stroke-width="2"/><circle cx="67" cy="63" r="5" fill="{color}" stroke="{window}" stroke-width="2"/>')


def fuel_pump():
    return (f'<rect x="20" y="16" width="60" height="68" rx="3" fill="#fff"/>'
            f'<rect x="35" y="28" width="20" height="44" rx="2" fill="{INK}"/><rect x="39" y="32" width="12" height="9" rx="1" fill="#fff"/>'
            f'<rect x="32" y="70" width="26" height="5" rx="1" fill="{INK}"/>'
            f'<path d="M55 38H61Q63.5 38 63.5 40.5V60Q63.5 64 60.5 63" stroke="{INK}" stroke-width="2.6" fill="none" stroke-linecap="round"/>'
            f'<path d="M60.5 30L66 36" stroke="{INK}" stroke-width="2.6" stroke-linecap="round"/>')


def rocks():
    return (f'<path d="M30 77L37.5 44H45L42 58L45 77Z" fill="{INK}"/>'
            f'<path d="M52 49L58 47.5L60 53L54 55.5Z" fill="{INK}"/>'
            f'<path d="M55 61L62.5 59.5L64.5 66L57 68Z" fill="{INK}"/>'
            f'<path d="M49 70.5L54.5 69.5L56 75H49.5Z" fill="{INK}"/>')


def end_of_limit(number):
    out = [f'<circle cx="50" cy="50" r="46" fill="#fff" stroke="{INK}" stroke-width="1.5"/>',
           f'<text x="50" y="64" font-family="Overpass,Arial,sans-serif" font-weight="900" text-anchor="middle" font-size="40" fill="{GREY}" letter-spacing="-1">{number}</text>']
    for d in (-6, -3, 0, 3, 6):
        L = math.sqrt(43 ** 2 - d ** 2)
        nx = ny = d / math.sqrt(2)
        tx, ty = -1 / math.sqrt(2), 1 / math.sqrt(2)
        out.append(f'<path d="M{f(50 + nx - tx * L)} {f(50 + ny - ty * L)}L{f(50 + nx + tx * L)} {f(50 + ny + ty * L)}" stroke="{INK}" stroke-width="1.4"/>')
    return "".join(out)


def town(ended):
    s = (f'<rect x="4" y="24" width="92" height="52" rx="3" fill="#fff" stroke="{RED}" stroke-width="4.5"/>'
         f'<text x="50" y="47" text-anchor="middle" font-family="Noto Kufi Arabic,Arial,sans-serif" font-weight="700" font-size="16" fill="{INK}">الشلف</text>'
         f'<text x="50" y="67" font-family="Overpass,Arial,sans-serif" font-weight="900" text-anchor="middle" font-size="15" fill="{INK}" letter-spacing="1">CHLEF</text>')
    if ended:
        s += f'<path d="M10 72L90 28" stroke="{RED}" stroke-width="5"/>'
    return s


NUM = 'font-family="Overpass,Arial,sans-serif" font-weight="900" text-anchor="middle"'

SECTIONS = [
    ("danger", "DANGER", "خطر", "Les pictogrammes plus détaillés.", [
        ("chaussee-glissante", "Chaussée glissante", "طريق زلق", warning(small_car(41, 40, INK)
            + f'<path d="M45 60C41 64.5 48.5 67 43.5 73M55 60C59 64.5 51.5 67 56.5 73" stroke="{INK}" stroke-width="2.6" fill="none" stroke-linecap="round"/>')),
        ("descente", "Descente dangereuse", "منحدر خطير", warning(f'<path d="M34 54L66 77H34Z" fill="{INK}"/><text x="59" y="61" {NUM} font-size="11" fill="{INK}">10%</text>')),
        ("enfants", "Endroit fréquenté par les enfants", "مكان يرتاده الأطفال", warning(pedestrian(-7, 1, 0.78) + pedestrian(9, 6, 0.6))),
        ("animaux", "Passage d’animaux domestiques", "مرور الحيوانات الأليفة", warning(fit(cow(INK), 48.5, 60, 1.0, (51, 63)))),
        ("dromadaires", "Passage de dromadaires", "مرور الإبل", warning(fit(camel(INK), 48, 58, 1.0, (51, 59.5)))),
        ("chute-pierres", "Chute de pierres", "تساقط الحجارة", warning(rocks())),
        ("passage-niveau-barrieres", "Passage à niveau avec barrières", "ممر مستوي بحواجز", warning(f'<path d="M36 50V75M50 50V75M64 50V75" stroke="{INK}" stroke-width="3.2"/><path d="M33 56H67M33 66H67" stroke="{INK}" stroke-width="3.2"/>')),
        ("passage-niveau", "Passage à niveau sans barrières", "ممر مستوي بدون حواجز", warning(locomotive(INK))),
        ("travaux", "Travaux", "أشغال", warning(worker(INK))),
        ("vent-lateral", "Vent latéral", "رياح جانبية", warning(windsock())),
        ("cyclistes", "Débouché de cyclistes", "خروج الدراجين", warning(fit(bicycle(INK, 3.2), 50, 60, 0.85, (50, 63)))),
        ("double-sens", "Circulation dans les deux sens", "مرور في الاتجاهين", warning(arrow(43.5, 42, 43.5, 77, INK, 4, 9, 5) + arrow(56.5, 77, 56.5, 42, INK, 4, 9, 5))),
        ("retreci-droite", "Chaussée rétrécie par la droite", "ضيق الطريق من اليمين", warning(f'<path d="M38 77V42M63 77V63L56 52V42" stroke="{INK}" stroke-width="5" fill="none"/>')),
        ("chaussee-deformee", "Chaussée déformée", "طريق غير مستو", warning(f'<path d="M27 72H33Q39 59 45 72Q51 59 57 72H73" stroke="{INK}" stroke-width="5" fill="none" stroke-linejoin="round"/>')),
    ]),
    ("interdiction", "INTERDICTIONS ET LIMITES", "الممنوعات والحدود", "Les autres limites de vitesse, et les accès réservés.", [
        ("vitesse-40", "Vitesse limitée à 40 km/h", "السرعة محدودة بـ 40 كلم/سا", prohibition(f'<text x="50" y="64" {NUM} font-size="40" fill="{INK}" letter-spacing="-1">40</text>')),
        ("vitesse-80", "Vitesse limitée à 80 km/h", "السرعة محدودة بـ 80 كلم/سا", prohibition(f'<text x="50" y="64" {NUM} font-size="40" fill="{INK}" letter-spacing="-1">80</text>')),
        ("vitesse-120", "Vitesse limitée à 120 km/h", "السرعة محدودة بـ 120 كلم/سا", prohibition(f'<text x="50" y="62" {NUM} font-size="31" fill="{INK}" letter-spacing="-1.5">120</text>')),
        ("fin-limitation", "Fin de limitation de vitesse", "نهاية تحديد السرعة", end_of_limit(60)),
        ("poids-lourds-interdit", "Accès interdit aux poids lourds", "ممنوع دخول الوزن الثقيل", prohibition(fit(truck(INK), 47.5, 52, 1.15, (50, 51)))),
        ("pietons-interdit", "Accès interdit aux piétons", "ممنوع مرور الراجلين", prohibition(pedestrian(0, -8, 0.95))),
        ("cycles-interdit", "Accès interdit aux cycles", "ممنوع مرور الدراجات", prohibition(fit(bicycle(INK, 3.2), 50, 60, 1.0, (50, 52)))),
        ("hauteur", "Hauteur limitée à 3,5 m", "العلو محدود بـ 3,5 م", prohibition(f'<path d="M42 21H58L50 30Z M42 79H58L50 70Z" fill="{INK}"/><text x="50" y="57" {NUM} font-size="19" fill="{INK}">3,5 m</text>')),
        ("poids", "Poids total limité à 3,5 t", "الوزن الإجمالي محدود بـ 3,5 ط", prohibition(f'<text x="50" y="58" {NUM} font-size="23" fill="{INK}">3,5 t</text>')),
    ]),
    ("obligation", "OBLIGATIONS", "الإجبارية", "Voies réservées et vitesse minimale.", [
        ("piste-cyclable", "Piste cyclable obligatoire", "مسلك إجباري للدراجات", mandatory(fit(bicycle(WHITE, 3.6), 50, 60, 1.0, (50, 50)))),
        ("chemin-pietons", "Chemin obligatoire pour piétons", "ممر إجباري للراجلين", mandatory(pedestrian(0, -8, 1.05, WHITE))),
        ("vitesse-minimale", "Vitesse minimale obligatoire (30)", "السرعة الدنيا الإجبارية", mandatory(f'<text x="50" y="64" {NUM} font-size="40" fill="#fff" letter-spacing="-1">30</text>')),
    ]),
    ("indication", "INDICATIONS ET SERVICES", "الإرشادات والخدمات", "Services, et l’entrée et la sortie d’une commune.", [
        ("hopital", "Hôpital", "مستشفى", information(f'<text x="50" y="73" {NUM} font-size="62" fill="#fff">H</text>')),
        ("station-service", "Station-service", "محطة الوقود", information(fuel_pump())),
        ("arret-bus", "Arrêt d’autobus", "موقف الحافلات", information(bus("#fff", BLUE))),
        ("entree-agglomeration", "Entrée d’agglomération", "مدخل التجمع السكاني", town(False)),
        ("sortie-agglomeration", "Sortie d’agglomération", "مخرج التجمع السكاني", town(True)),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs2.dc.html", SECTIONS, "Panneaux · lot 2", "PANNEAUX · LOT 2", "إشارات المرور · الدفعة الثانية",
                "panneaux : pictogrammes détaillés, autres limites, services, entrée et sortie de commune.", 2500)
