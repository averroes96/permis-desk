"""Batch 12 of the road signs: suggested cycle track, electric charging, the cyclists' crossing and the tram's own lights."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import WHITE, bicycle, fit, fuel_pump  # noqa: E402
from batch5 import BAR  # noqa: E402
from batch7 import dashes, my_car, road  # noqa: E402
from batch8 import HOUSING  # noqa: E402

TRAM_WHITE = "#F8FAFC"


def cycle_track():
    return information(fit(bicycle(WHITE, 3.6), 50, 60, 1.05, (50, 50)))


def charging_point():
    """The pump of the fuel sign, with a lightning bolt: electricity."""
    return information(fuel_pump() + f'<path d="M47 45L40 57H45.5L42 68L52 53H46.5L50 45Z" fill="{YELLOW}"/>')


def cyclists_crossing():
    """Two lines of small squares across the road, a bicycle between them: cyclists may cross here."""
    squares = "".join(f'<rect x="{x}" y="{y}" width="4" height="4" fill="#fff"/>' for y in (30, 52) for x in range(8, 92, 8))
    return road(dashes(50, 10, 8, top=60) + dashes(50, 10, 8, bottom=26) + squares
                + fit(bicycle(WHITE, 3), 50, 60, 0.42, (28, 43)) + my_car(61, 66))


def tram_light(bar):
    """The tram's own signal: a white bar on a black disc, across to stop, upright to go."""
    shape = '<rect x="30" y="45" width="40" height="10" rx="2"' if bar == "across" else '<rect x="45" y="30" width="10" height="40" rx="2"'
    return (f'<rect x="20" y="8" width="60" height="84" rx="8" fill="{HOUSING}"/>'
            f'<circle cx="50" cy="50" r="27" fill="#111"/>{shape} fill="{TRAM_WHITE}"/>')


SECTIONS = [
    ("indication", "INDICATIONS ET SERVICES", "الإرشادات والخدمات", "carré bleu", [
        ("piste-cyclable-conseillee", "Piste ou bande cyclable conseillée", "مسلك منصوح به للدراجات", cycle_track()),
        ("fin-piste-cyclable-conseillee", "Fin de piste ou bande cyclable conseillée", "نهاية المسلك المنصوح به للدراجات", cycle_track() + BAR),
        ("borne-recharge", "Borne de recharge électrique", "محطة شحن المركبات الكهربائية", charging_point()),
    ]),
    ("marquage", "MARQUAGES", "العلامات الأرضية", "vus de dessus", [
        ("passage-cyclistes-sol", "Passage pour cyclistes (marquage)", "ممر الدراجات (علامة أرضية)", cyclists_crossing()),
    ]),
    ("signal", "FEUX DU TRAMWAY", "أضواء الترامواي", "pour le tramway seulement", [
        ("feu-tram-arret", "Signal du tramway : barre horizontale", "إشارة الترامواي: خط أفقي", tram_light("across")),
        ("feu-tram-passage", "Signal du tramway : barre verticale", "إشارة الترامواي: خط عمودي", tram_light("upright")),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs12.dc.html", SECTIONS, "Lot 12", "LOT 12", "الدفعة الثانية عشرة",
                "piste cyclable conseillée, recharge électrique, passage pour cyclistes, signaux du tramway.", 1100)
