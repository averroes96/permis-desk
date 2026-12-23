"""Batch 11 of the road signs: toll, end of the horn ban, dangerous loads, LPG and water points, plates and the officer seen from above."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import NUM, WHITE, bus, fit, fuel_pump, truck  # noqa: E402
from batch3 import end_of, service, snowflake  # noqa: E402
from batch4 import ORANGE  # noqa: E402
from batch5 import checkpoint  # noqa: E402
from batch6 import plate  # noqa: E402
from batch8 import LIT_GREEN, UNIFORM  # noqa: E402
from batch9 import rider  # noqa: E402

GREY = "#6B7280"
BAR = f'<path d="M24.5 24.5L75.5 75.5" stroke="{RED}" stroke-width="7"/>'
ORANGE_PLATE = (f'<rect x="44" y="44" width="18" height="12" rx="0.8" fill="{ORANGE}" stroke="#fff" stroke-width="1.2"/>'
                f'<path d="M44.6 50H61.4" stroke="{INK}" stroke-width="1.2"/>')


def horn(color):
    return f'<rect x="31" y="45" width="8" height="10" rx="1" fill="{color}"/><path d="M38 46L62 36V64L38 54Z" fill="{color}"/>'


def loaded_truck(mark):
    """The dangerous-goods truck with its orange plate, plus what makes this load dangerous."""
    return prohibition(fit(truck(INK) + ORANGE_PLATE, 47.5, 52, 1.0, (50, 44)) + mark)


EXPLOSION = (f'<path d="M50 60L53 66L59 63L57 69L64 71L57 74L60 80H40L43 74L36 71L43 69L41 63L47 66Z" fill="{INK}"/>')
WATER = (f'<path d="M50 60Q45 67 45 70A5 5 0 0 0 55 70Q55 67 50 60Z" fill="{BLUE}"/>'
         f'<path d="M34 78Q38 75 42 78T50 78T58 78T66 78" stroke="{BLUE}" stroke-width="2.4" fill="none"/>')


def cul_de_sac_footpath():
    """A dead end that pedestrians can still get through: a small walker stands on the red bar."""
    return information(f'<rect x="43" y="40" width="14" height="46" fill="#fff"/><rect x="27" y="30" width="46" height="11" fill="{RED}"/>'
                       + pedestrian(0, -36.5, 0.48, WHITE))


def raised_crossing():
    """A raised section of road: a flat-topped hump on the road line."""
    return information(f'<path d="M14 66H30L40 50H60L70 66H86V72H14Z" fill="#fff"/>'
                       f'<path d="M18 80H82" stroke="#fff" stroke-width="3" stroke-dasharray="7 5"/>')


def lpg():
    """The fuel pump with the letters GPL beside it."""
    pump = fuel_pump().split("/>", 1)[1]  # without its white panel
    return information(f'<rect x="20" y="16" width="60" height="68" rx="3" fill="#fff"/>' + fit(pump, 49, 51.5, 0.78, (50, 43))
                       + f'<text x="50" y="81" {NUM} font-size="12" fill="{GREEN}">GPL</text>')


def water_tap():
    return (f'<path d="M30 34H54Q60 34 60 40V46" stroke="{INK}" stroke-width="6" fill="none"/>'
            f'<rect x="38" y="26" width="4" height="8" fill="{INK}"/><rect x="33" y="24" width="14" height="3.5" rx="1.5" fill="{INK}"/>'
            f'<path d="M60 52Q54 61 54 65A6 6 0 0 0 66 65Q66 61 60 52Z" fill="{BLUE}"/>')


def officer_from_above():
    """A junction seen from above; the officer in its middle holds both arms out east and west.
    Drivers coming from the north and south face his chest or back and stop; those from the east and west see him in profile and go."""
    officer = (f'<path d="M37 50H63" stroke="{UNIFORM}" stroke-width="4.5" stroke-linecap="round"/>'
               f'<circle cx="36" cy="50" r="2.8" fill="#fff" stroke="{INK}" stroke-width="0.6"/><circle cx="64" cy="50" r="2.8" fill="#fff" stroke="{INK}" stroke-width="0.6"/>'
               f'<ellipse cx="50" cy="50" rx="7.5" ry="4.5" fill="{UNIFORM}"/>'
               f'<circle cx="50" cy="50" r="3.8" fill="{UNIFORM}" stroke="#fff" stroke-width="1.3"/>'
               f'<path d="M46.8 53.2Q50 57.4 53.2 53.2Z" fill="{INK}"/>')  # the cap's visor: he faces south
    return (f'<rect x="4" y="4" width="92" height="92" rx="8" fill="#CFE3C4"/>'
            f'<path d="M32 4H68V32H96V68H68V96H32V68H4V32H32Z" fill="#3F4652"/>'
            f'<path d="M50 4V28M50 72V96M4 50H28M72 50H96" stroke="#fff" stroke-width="1.4" stroke-dasharray="5 4"/>'
            + arrow(8, 59, 28, 59, LIT_GREEN, 4.5, 9, 6) + arrow(92, 41, 72, 41, LIT_GREEN, 4.5, 9, 6)
            + f'<path d="M33 29H49M51 71H67" stroke="{RED}" stroke-width="5"/>'
            + fit(officer, 50, 50, 1.3, (50, 50)))


SECTIONS = [
    ("interdiction", "INTERDICTIONS", "إشارات المنع", "cercle rouge", [
        ("peage", "Arrêt au poste de péage", "التوقف عند محطة الدفع", checkpoint("PÉAGE", "الدفع")),
        ("fin-klaxon-interdit", "Fin d’interdiction des signaux sonores", "نهاية منع استعمال المنبه", end_of(horn(GREY))),
        ("explosifs", "Accès interdit aux véhicules transportant des explosifs", "ممنوع على المركبات الناقلة للمتفجرات",
         loaded_truck(EXPLOSION)),
        ("pollution-eaux", "Accès interdit aux véhicules transportant des produits qui polluent les eaux", "ممنوع على المركبات الناقلة لمواد ملوثة للمياه",
         loaded_truck(WATER)),
    ]),
    ("obligation", "OBLIGATIONS", "إشارات الإجبار", "disque bleu", [
        ("fin-chemin-cavaliers", "Fin de chemin obligatoire pour cavaliers", "نهاية الطريق الإجباري للفرسان",
         mandatory(fit(rider(WHITE), 41, 50, 1.25, (50, 50))) + BAR),
    ]),
    ("indication", "INDICATIONS ET SERVICES", "الإرشادات والخدمات", "carré bleu", [
        ("impasse-issue-pietons", "Impasse avec issue pour piétons", "طريق مسدود مع منفذ للراجلين", cul_de_sac_footpath()),
        ("chaussee-surelevee", "Surélévation de chaussée (plateau)", "هضبة مرتفعة على الطريق", raised_crossing()),
        ("station-gpl", "Station GPL", "محطة غاز البترول المميع (سيرغاز)", lpg()),
        ("point-eau", "Point d’eau potable", "نقطة ماء صالح للشرب", service(water_tap())),
    ]),
    ("panonceau", "PANONCEAUX", "اللوحات الإضافية", "plaque blanche", [
        ("panonceau-verglas", "Panonceau : risque de verglas", "لوحة: خطر الجليد", plate(snowflake(50, 50, 17, INK))),
        ("categorie-autobus", "Panonceau de catégorie : autobus et autocars", "لوحة الصنف: الحافلات", plate(fit(bus(INK, "#fff"), 50, 50, 0.72, (50, 50)))),
    ]),
    ("signal", "AGENT DE CIRCULATION", "شرطي المرور", "vu du dessus", [
        ("agent-vu-dessus", "Agent bras tendus, vu du dessus", "الشرطي بذراعين ممدودتين، من الأعلى", officer_from_above()),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs11.dc.html", SECTIONS, "Lot 11", "LOT 11", "الدفعة الحادية عشرة",
                "péage, fin de klaxon interdit, chargements dangereux, impasse, plateau, GPL, eau potable, panonceaux, agent vu du dessus.", 1500)
