"""Batch 9 of the road signs: moving bridge, dip, riders, trailers, alternate parking, ends of duties, lanes and services."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import WHITE, bus, fit  # noqa: E402
from batch3 import plane, service  # noqa: E402
from batch4 import snow_chain_wheel  # noqa: E402
from batch6 import plate  # noqa: E402

BAR = f'<path d="M24.5 24.5L75.5 75.5" stroke="{RED}" stroke-width="7"/>'


def moving_bridge():
    """A bascule bridge over water, both leaves raised."""
    waves = "".join(f'<path d="M30 {y}Q35 {y - 3} 40 {y}T50 {y}T60 {y}T70 {y}" stroke="{INK}" stroke-width="2" fill="none"/>' for y in (71, 76))
    return (f'<path d="M23 62H41M59 62H77" stroke="{INK}" stroke-width="4.5"/>'
            f'<path d="M41 62L46 44M59 62L54 44" stroke="{INK}" stroke-width="4.5" stroke-linecap="round"/>'
            f'<rect x="38" y="62" width="4" height="7" fill="{INK}"/><rect x="58" y="62" width="4" height="7" fill="{INK}"/>' + waves)


def rider(color):
    """A rider on a horse walking to the left."""
    return (f'<path d="M34 50Q36 47 42 48H52Q57 48 57 53Q57 58 52 59H38Q34 58 34 54Z" fill="{color}"/>'
            f'<path d="M41 48.5L32.5 39Q30 37.5 27 39.5L21.5 43.5Q20.5 46.8 23.5 46.6L29 45.5L35 55Z" fill="{color}"/>'
            f'<path d="M29 39L30.5 35.4L32.4 39.6Z" fill="{color}"/>'
            f'<path d="M37 58L35 70M40 58L40.5 70M50 58L48.5 70M54 57L55.5 70" stroke="{color}" stroke-width="2.6" fill="none" stroke-linecap="round"/>'
            f'<path d="M57 51Q61 53 60 62" stroke="{color}" stroke-width="2.2" fill="none" stroke-linecap="round"/>'
            f'<circle cx="44" cy="33" r="3.2" fill="{color}"/>'
            f'<path d="M44.5 37L45.5 48M45 40.5L36 45M45.5 48L43 55" stroke="{color}" stroke-width="3" fill="none" stroke-linecap="round" stroke-linejoin="round"/>')


def car_and_trailer(color):
    """A car seen from the side, to the left, towing a one-axle trailer."""
    return (f'<path d="M21 59V53L25 51.5L30 45H42L47 51.5H50V59Z" fill="{color}" stroke="{color}" stroke-width="1" stroke-linejoin="round"/>'
            f'<path d="M31.5 47H36V51.5H28.5ZM38 47H41L44.5 51.5H38Z" fill="#fff"/>'
            f'<circle cx="28" cy="60" r="4" fill="{color}" stroke="#fff" stroke-width="1.2"/><circle cx="43" cy="60" r="4" fill="{color}" stroke="#fff" stroke-width="1.2"/>'
            f'<path d="M50 56H56" stroke="{color}" stroke-width="2"/>'
            f'<rect x="56" y="47" width="22" height="12" rx="1" fill="{color}"/>'
            f'<circle cx="67" cy="60" r="4" fill="{color}" stroke="#fff" stroke-width="1.2"/>')


def alternate_parking(strokes):
    """No parking on one half of the month: one white stroke for the 1st to the 15th, two for the 16th to the end."""
    xs = {1: (47,), 2: (39.5, 54.5)}[strokes]
    marks = "".join(f'<rect x="{f(x)}" y="31" width="6" height="38" fill="#fff"/>' for x in xs)
    return (f'<circle cx="50" cy="50" r="46" fill="{RED}"/><circle cx="50" cy="50" r="37" fill="{BLUE}"/>' + marks
            + f'<path d="M22 22L78 78" stroke="{RED}" stroke-width="9"/>')


def lane_merge():
    """Three lanes become two: the right-hand lane bends into the middle one."""
    return information(arrow(32, 84, 32, 20, "#fff", 6, 13, 7) + arrow(50, 84, 50, 20, "#fff", 6, 13, 7)
                       + f'<path d="M68 84V62Q68 52 60.5 44" stroke="#fff" stroke-width="6" fill="none"/>'
                       + head(55, 37.5, -0.62, -0.78, "#fff", 11, 7))


def lane_choice():
    """Three lanes, each with its direction: left, straight on, right."""
    lines = "".join(f'<path d="M{x} 20V84" stroke="#fff" stroke-width="2" stroke-dasharray="6 4"/>' for x in (37, 63))
    left = f'<path d="M24 82V50Q24 40 19 34" stroke="#fff" stroke-width="5" fill="none"/>' + head(15, 28.5, -0.55, -0.83, "#fff", 9, 6)
    right = f'<path d="M76 82V50Q76 40 81 34" stroke="#fff" stroke-width="5" fill="none"/>' + head(85, 28.5, 0.55, -0.83, "#fff", 9, 6)
    return information(lines + left + arrow(50, 82, 50, 22, "#fff", 5, 11, 6) + right)


def station():
    """A train seen from the front, on its rails."""
    return (f'<rect x="36" y="25" width="28" height="38" rx="6" fill="{INK}"/>'
            f'<rect x="40" y="30" width="20" height="12" rx="2" fill="#fff"/>'
            f'<circle cx="43" cy="54" r="2.6" fill="#fff"/><circle cx="57" cy="54" r="2.6" fill="#fff"/>'
            f'<path d="M41 63L35 72M59 63L65 72M30 72H70" stroke="{INK}" stroke-width="3" fill="none" stroke-linecap="round"/>')


def both_ways():
    """A double arrow on a sub-plate: the rule applies on both sides of the sign."""
    return plate(f'<path d="M30 50H70" stroke="{INK}" stroke-width="4"/>' + head(16, 50, -1, 0, INK, 14, 8) + head(84, 50, 1, 0, INK, 14, 8)
                 + f'<path d="M50 38V62" stroke="{INK}" stroke-width="3"/>')


SECTIONS = [
    ("danger", "DANGER", "إشارات الخطر", "triangle rouge", [
        ("pont-mobile", "Pont mobile", "جسر متحرك", warning(moving_bridge())),
        ("cassis", "Cassis (creux de la chaussée)", "منخفض في الطريق",
         warning(f'<path d="M27 58H38Q50 78 62 58H73" stroke="{INK}" stroke-width="5" fill="none" stroke-linejoin="round"/>')),
        ("cavaliers", "Débouché de cavaliers", "خروج الفرسان", warning(fit(rider(INK), 41, 50, 0.86, (50, 58)))),
    ]),
    ("interdiction", "INTERDICTION", "إشارات المنع", "cercle rouge", [
        ("remorque-interdit", "Accès interdit aux véhicules tractant une remorque", "ممنوع على المركبات التي تجر مقطورة",
         prohibition(car_and_trailer(INK))),
        ("stationnement-alterne-1", "Stationnement interdit du 1er au 15 du mois", "الوقوف ممنوع من 1 إلى 15 من الشهر", alternate_parking(1)),
        ("stationnement-alterne-2", "Stationnement interdit du 16 à la fin du mois", "الوقوف ممنوع من 16 إلى آخر الشهر", alternate_parking(2)),
    ]),
    ("obligation", "OBLIGATION", "إشارات الإجبار", "disque bleu", [
        ("chemin-cavaliers", "Chemin obligatoire pour cavaliers", "طريق إجباري للفرسان", mandatory(fit(rider(WHITE), 41, 50, 1.25, (50, 50)))),
        ("fin-chaines-neige", "Fin des chaînes à neige obligatoires", "نهاية إجبارية سلاسل الثلج", mandatory(snow_chain_wheel()) + BAR),
        ("fin-voie-bus", "Fin de voie réservée aux autobus", "نهاية الرواق المخصص للحافلات",
         mandatory(fit(bus(WHITE, BLUE), 50, 52, 0.95, (50, 50))) + BAR),
    ]),
    ("indication", "INDICATION", "إشارات الإرشاد", "carré bleu", [
        ("reduction-voies", "Réduction du nombre de voies", "تقليص عدد المسالك", lane_merge()),
        ("affectation-voies", "Affectation des voies", "تخصيص المسالك حسب الاتجاه", lane_choice()),
        ("aeroport", "Aéroport", "مطار", service(fit(plane(INK), 50, 55, 1.15, (50, 47)))),
        ("gare", "Gare ferroviaire", "محطة القطار", service(fit(station(), 50, 48, 1.0, (50, 46)))),
    ]),
    ("panonceau", "PANONCEAU", "اللوحات الإضافية", "plaque blanche", [
        ("panonceau-deux-sens", "Panonceau : de part et d’autre du panneau", "لوحة: على جانبي الإشارة", both_ways()),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs9.dc.html", SECTIONS, "Lot 9", "LOT 9", "الدفعة التاسعة",
                "pont mobile, cassis, cavaliers, remorques, stationnement alterné, fins d’obligation, voies et services.", 1500)
