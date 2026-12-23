"""Batch 5 of the road signs: level-crossing countdown posts, more bans and speeds, tram, accessibility and services."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import GREY, NUM, WHITE, bus, fit, truck  # noqa: E402
from batch3 import end_of  # noqa: E402
from batch4 import ARABIC, front_car  # noqa: E402


def countdown(bands):
    """A white post with `bands` red stripes rising to the right: three, two, then one as the level crossing nears."""
    places = {3: (32, 58, 84), 2: (42, 76), 1: (59,)}[bands]
    stripes = "".join(f'<path d="M34 {f(y)}L66 {f(y - 14)}V{f(y - 3)}L34 {f(y + 11)}Z" fill="{RED}"/>' for y in places)
    return f'<rect x="33" y="3" width="34" height="94" rx="1.5" fill="#fff" stroke="{INK}" stroke-width="1.2"/>' + stripes


def tram_front(body, detail):
    """A tram seen from the front, under its overhead line."""
    return (f'<rect x="39" y="47" width="22" height="27" rx="4" fill="{body}"/>'
            f'<rect x="42" y="51" width="16" height="9" rx="1.5" fill="{detail}"/>'
            f'<circle cx="43.5" cy="68" r="1.8" fill="{detail}"/><circle cx="56.5" cy="68" r="1.8" fill="{detail}"/>'
            f'<path d="M50 47V42 M44 39L50 42L56 39 M42 39H58" stroke="{body}" stroke-width="2" fill="none" stroke-linecap="round"/>'
            f'<path d="M33 77H67" stroke="{body}" stroke-width="2.4"/>')


def moped(color):
    """A moped (scooter) seen from the side, facing right."""
    return (f'<circle cx="35" cy="66" r="6" fill="none" stroke="{color}" stroke-width="3"/>'
            f'<circle cx="65" cy="66" r="6" fill="none" stroke="{color}" stroke-width="3"/>'
            f'<path d="M28 62Q28 51 39 51H49V58H57L60 62Z" fill="{color}"/>'
            f'<rect x="35" y="46" width="14" height="4" rx="2" fill="{color}"/>'
            f'<path d="M57 60L63 41M59 41H67M65 66L61 55" stroke="{color}" stroke-width="3" fill="none" stroke-linecap="round" stroke-linejoin="round"/>')


def handcart(color):
    """A person pushing a two-wheeled handcart."""
    return (pedestrian(-14, 0, 0.9, color)
            + f'<path d="M42 56L52 54" stroke="{color}" stroke-width="3" stroke-linecap="round"/>'
            + f'<path d="M51 50H72L70 61H53Z" fill="{color}"/>'
            + f'<circle cx="61" cy="67" r="6" fill="none" stroke="{color}" stroke-width="2.6"/><circle cx="61" cy="67" r="1.5" fill="{color}"/>')


def wheelchair(color):
    """The international symbol of access."""
    return (f'<circle cx="62" cy="27" r="4.5" fill="{color}"/>'
            f'<path d="M61 34V52H72L76 66" stroke="{color}" stroke-width="5" fill="none" stroke-linecap="round" stroke-linejoin="round"/>'
            f'<path d="M61 42H71" stroke="{color}" stroke-width="4" stroke-linecap="round"/>'
            f'<path d="M55 47A13 13 0 1 0 73 66" stroke="{color}" stroke-width="4" fill="none" stroke-linecap="round"/>')


def checkpoint(word, arabic):
    """Stopping is compulsory: the word on a red bar, as at the customs."""
    return prohibition(f'<text x="50" y="45" {NUM} font-size="13.5" fill="{INK}">{word}</text>'
                       f'<rect x="16" y="49" width="68" height="6" fill="{RED}"/>'
                       f'<text x="50" y="72" {ARABIC} font-size="13" fill="{INK}">{arabic}</text>')


EXPRESS = fit(front_car(40, 41, "#fff", BLUE), 50, 54.5, 1.9, (50, 51))
BAR = f'<path d="M14 86L86 14" stroke="{RED}" stroke-width="7"/>'

SECTIONS = [
    ("danger", "PASSAGE À NIVEAU", "الممر المستوي", "Trois balises avant le passage : trois bandes, puis deux, puis une.", [
        ("balise-pn-3", "Balise avant un passage à niveau : trois bandes", "علامة اقتراب من ممر مستو: ثلاثة خطوط", countdown(3)),
        ("balise-pn-2", "Balise avant un passage à niveau : deux bandes", "علامة اقتراب من ممر مستو: خطان", countdown(2)),
        ("balise-pn-1", "Balise avant un passage à niveau : une bande", "علامة اقتراب من ممر مستو: خط واحد", countdown(1)),
    ]),
    ("interdiction", "INTERDICTIONS ET LIMITES", "الممنوعات والحدود", "Vitesses, dépassement, autocars, cyclomoteurs, voitures à bras, contrôle de police.", [
        ("vitesse-30", "Vitesse limitée à 30 km/h", "السرعة القصوى 30 كلم/سا",
         prohibition(f'<text x="50" y="64" {NUM} font-size="40" fill="{INK}" letter-spacing="-1">30</text>')),
        ("vitesse-100", "Vitesse limitée à 100 km/h", "السرعة القصوى 100 كلم/سا",
         prohibition(f'<text x="50" y="62" {NUM} font-size="33" fill="{INK}" letter-spacing="-1.5">100</text>')),
        ("fin-depassement-interdit-poids-lourds", "Fin d’interdiction de dépasser pour les poids lourds", "نهاية منع التجاوز على الوزن الثقيل",
         end_of(fit(truck(GREY), 47.5, 52, 0.75, (34, 57)) + car(54, GREY))),
        ("autocars-interdit", "Accès interdit aux autocars", "ممنوع مرور الحافلات", prohibition(fit(bus(INK, "#fff"), 50, 52, 0.95, (50, 51)))),
        ("cyclomoteurs-interdit", "Accès interdit aux cyclomoteurs", "ممنوع مرور الدراجات بمحرك", prohibition(fit(moped(INK), 47, 58, 1.0, (50, 52)))),
        ("charrettes-bras-interdit", "Accès interdit aux voitures à bras", "ممنوع مرور العربات اليدوية", prohibition(fit(handcart(INK), 50, 58, 1.0, (50, 51)))),
        ("arret-police", "Arrêt obligatoire au contrôle de police", "التوقف إجباري: حاجز الشرطة", checkpoint("POLICE", "شرطة")),
    ]),
    ("obligation", "OBLIGATIONS", "الإجبارية", "Voie du tramway, fin du chemin pour piétons.", [
        ("voie-tramway", "Voie réservée aux tramways", "مسلك مخصص للترامواي", mandatory(fit(tram_front("#fff", BLUE), 50, 58, 1.25, (50, 52)))),
        ("fin-chemin-pietons", "Fin de chemin obligatoire pour piétons", "نهاية الطريق الإجباري للراجلين", mandatory(pedestrian(0, -8, 1.05, WHITE) + f'<path d="M24.5 24.5L75.5 75.5" stroke="{RED}" stroke-width="7"/>')),
    ]),
    ("indication", "INDICATIONS ET SERVICES", "الإرشادات والخدمات", "Handicap, tramway, information, appel d’urgence, vitesse conseillée.", [
        ("parking-handicapes", "Stationnement réservé aux personnes handicapées", "موقف مخصص للأشخاص ذوي الإعاقة",
         information(f'<text x="31" y="70" {NUM} font-size="50" fill="#fff">P</text>' + fit(wheelchair("#fff"), 64, 50, 1.0, (66, 50)))),
        ("arret-tramway", "Station de tramway", "محطة الترامواي", information(fit(tram_front("#fff", BLUE), 50, 58, 1.3, (50, 52)))),
        ("information", "Point d’information", "مكتب الاستعلامات",
         information(f'<circle cx="50" cy="27" r="7" fill="#fff"/><path d="M41 40H56V74H61V80H39V74H44V46H41Z" fill="#fff"/>')),
        ("appel-urgence", "Poste d’appel d’urgence", "هاتف النجدة",
         information(f'<path d="M34 38Q50 24 66 38" stroke="#fff" stroke-width="6" fill="none" stroke-linecap="round"/>'
                     f'<rect x="26" y="35" width="15" height="8" rx="3" fill="#fff"/><rect x="59" y="35" width="15" height="8" rx="3" fill="#fff"/>'
                     f'<text x="50" y="76" {NUM} font-size="25" fill="#fff">SOS</text>')),
        ("fin-route-express", "Fin de route pour automobiles", "نهاية الطريق السريع", information(EXPRESS + BAR)),
        ("vitesse-conseillee", "Vitesse conseillée : 70 km/h", "السرعة المنصوح بها 70 كلم/سا",
         information(f'<text x="50" y="68" {NUM} font-size="46" fill="#fff" letter-spacing="-1">70</text>')),
        ("fin-vitesse-conseillee", "Fin de vitesse conseillée", "نهاية السرعة المنصوح بها",
         information(f'<text x="50" y="68" {NUM} font-size="46" fill="#fff" letter-spacing="-1">70</text>' + BAR)),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs5.dc.html", SECTIONS, "Panneaux · lot 5", "PANNEAUX · LOT 5", "إشارات المرور · الدفعة الخامسة",
                "panneaux : balises de passage à niveau, interdictions et limites, tramway, handicap, services.", 2300)
