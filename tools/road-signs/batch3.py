"""Batch 3 of the road signs: more dangers, priority on narrow sections, vehicle bans, direction choices and services."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import GREY, NUM, WHITE, fit, small_car, truck  # noqa: E402


def end_of(inner):
    """A white disc with five thin black diagonals over a grey pictogram: the end of a ban."""
    out = [f'<circle cx="50" cy="50" r="46" fill="#fff" stroke="{INK}" stroke-width="1.5"/>', inner]
    for d in (-6, -3, 0, 3, 6):
        L = math.sqrt(43 ** 2 - d ** 2)
        nx = ny = d / math.sqrt(2)
        tx, ty = -1 / math.sqrt(2), 1 / math.sqrt(2)
        out.append(f'<path d="M{f(50 + nx - tx * L)} {f(50 + ny - ty * L)}L{f(50 + nx + tx * L)} {f(50 + ny + ty * L)}" stroke="{INK}" stroke-width="1.4"/>')
    return "".join(out)


def service(inner):
    """A blue information square holding a white panel with a black pictogram (restaurant, hotel, telephone...)."""
    return information(f'<rect x="18" y="16" width="64" height="60" rx="3" fill="#fff"/>' + inner)


def motorcycle(color):
    """A motorcycle seen from the side, about 44 wide, wheels on y=66."""
    return (f'<circle cx="34" cy="66" r="7.5" fill="none" stroke="{color}" stroke-width="3.2"/>'
            f'<circle cx="66" cy="66" r="7.5" fill="none" stroke="{color}" stroke-width="3.2"/>'
            f'<path d="M37 52H49L52 48H60L61 52L57 56H45Q40 56 37 52Z" fill="{color}"/>'
            f'<rect x="44" y="56" width="11" height="8" rx="1.5" fill="{color}"/>'
            f'<path d="M34 66L45 60 M59 51L66 66 M58 50L56 44H62" stroke="{color}" stroke-width="3" fill="none" stroke-linecap="round" stroke-linejoin="round"/>')


def tram(color):
    return (f'<rect x="39" y="47" width="22" height="27" rx="4" fill="{color}"/>'
            f'<rect x="42" y="51" width="16" height="9" rx="1.5" fill="#fff"/>'
            f'<circle cx="43.5" cy="68" r="1.8" fill="#fff"/><circle cx="56.5" cy="68" r="1.8" fill="#fff"/>'
            f'<path d="M50 47V42 M44 39L50 42L56 39 M42 39H58" stroke="{color}" stroke-width="2" fill="none" stroke-linecap="round"/>'
            f'<path d="M33 77H67" stroke="{color}" stroke-width="2.4"/>')


def snowflake(cx, cy, r, color):
    out = []
    for a in (90, 30, 150):
        t = math.radians(a)
        dx, dy = r * math.cos(t), r * math.sin(t)
        out.append(f'M{f(cx - dx)} {f(cy - dy)}L{f(cx + dx)} {f(cy + dy)}')
        for sign in (1, -1):
            # A small V on each arm, two thirds out.
            px, py = cx + sign * dx * 0.62, cy + sign * dy * 0.62
            for turn in (35, -35):
                u = t + math.radians(turn) + (0 if sign == 1 else math.pi)
                out.append(f'M{f(px)} {f(py)}L{f(px + 5 * math.cos(u))} {f(py + 5 * math.sin(u))}')
    return f'<path d="{" ".join(out)}" stroke="{color}" stroke-width="2.8" fill="none" stroke-linecap="round"/>'


def plane(color):
    return (f'<path d="M48 41Q50 35 52 41V72H48Z" fill="{color}"/>'
            f'<path d="M50 51L71 61V65L50 59L29 65V61Z" fill="{color}"/>'
            f'<path d="M50 68L58 73V75.5L50 73.5L42 75.5V73Z" fill="{color}"/>')


def gravel():
    stones = [(30.5, 66, 2), (31.5, 58.5, 1.6), (37.5, 47, 1.3), (69.5, 66, 2), (68.5, 58.5, 1.6), (62.5, 47, 1.3)]
    return (fit(small_car(41, 0, INK), 50, 8.5, 1.5, (50, 64))
            + "".join(f'<circle cx="{x}" cy="{y}" r="{r}" fill="{INK}"/>' for x, y, r in stones))


def straight_or(side):
    """Straight on, or turn to `side` (1 right, -1 left), at the next junction."""
    x = 50 - 8 * side

    def X(v):
        return f(50 + (v - 50) * side)
    stem = f'<path d="M{f(x)} 82V30" stroke="#fff" stroke-width="9" fill="none"/>'
    up = f'<path d="M{f(x)} 15L{f(x - 13)} 32H{f(x + 13)}Z" fill="#fff"/>'
    branch = f'<path d="M{f(x)} 68Q{f(x)} 51 {X(57)} 51H{X(63)}" stroke="#fff" stroke-width="9" fill="none"/>'
    tip = f'<path d="M{X(79)} 51L{X(62)} 38V64Z" fill="#fff"/>'
    return mandatory(stem + up + branch + tip)


SECTIONS = [
    ("danger", "DANGER", "خطر", "Relief, revêtement, tramway, neige et avions.", [
        ("montee", "Montée dangereuse", "صعود خطير", warning(f'<path d="M66 54L34 77H66Z" fill="{INK}"/><text x="43" y="62" {NUM} font-size="10" fill="{INK}">10%</text>')),
        ("gravillons", "Projection de gravillons", "تطاير الحصى", warning(gravel())),
        ("tramway", "Traversée de tramway", "مرور الترامواي", warning(tram(INK))),
        ("neige", "Neige ou verglas", "خطر الثلج أو الجليد", warning(snowflake(50, 60, 15, INK))),
        ("avions", "Passage d’avions à basse altitude", "مرور الطائرات على علو منخفض", warning(plane(INK))),
    ]),
    ("priorite", "PRIORITÉ SUR LES PASSAGES ÉTROITS", "الأولوية في الممرات الضيقة", "Les deux panneaux se font face, un de chaque côté du passage.", [
        ("sens-inverse-cedez", "Cédez le passage à la circulation venant en sens inverse", "الأولوية للمرور القادم من الاتجاه المعاكس",
         prohibition(arrow(39, 24, 39, 77, INK, 6, 14, 7.5) + arrow(61, 76, 61, 23, RED, 6, 14, 7.5))),
        ("sens-inverse-priorite", "Priorité par rapport à la circulation venant en sens inverse", "لك الأولوية على المرور القادم من الاتجاه المعاكس",
         information(arrow(37, 20, 37, 74, RED, 5.5, 12, 6.5) + arrow(61, 80, 61, 18, "#fff", 9, 17, 11))),
    ]),
    ("interdiction", "INTERDICTIONS", "الممنوعات", "Fin d’interdiction de dépasser, poids lourds, largeur, véhicules à moteur.", [
        ("fin-depassement-interdit", "Fin d’interdiction de dépasser", "نهاية منع التجاوز", end_of(car(26, GREY) + car(54, GREY))),
        ("depassement-interdit-poids-lourds", "Dépassement interdit aux poids lourds", "ممنوع التجاوز على الوزن الثقيل",
         prohibition(fit(truck(RED), 47.5, 52, 0.75, (34, 57)) + car(54, INK))),
        ("largeur", "Largeur limitée à 2,5 m", "العرض الأقصى 2,5 م",
         prohibition(f'<path d="M16 43V57L24 50Z M84 43V57L76 50Z" fill="{INK}"/><text x="50" y="56.5" {NUM} font-size="17" fill="{INK}">2,5 m</text>')),
        ("vehicules-moteur-interdit", "Accès interdit aux véhicules à moteur", "ممنوع دخول المركبات ذات المحرك",
         prohibition(fit(car(40, INK), 50, 55, 0.8, (50, 36)) + fit(motorcycle(INK), 50, 59, 0.7, (50, 65)))),
        ("motos-interdit", "Accès interdit aux motocyclettes", "ممنوع مرور الدراجات النارية", prohibition(fit(motorcycle(INK), 50, 59, 1.0, (50, 52)))),
    ]),
    ("obligation", "OBLIGATIONS", "الإجبارية", "Contournement à gauche, directions au choix, fin de vitesse minimale.", [
        ("contournement-gauche", "Contournement obligatoire par la gauche", "المرور إجباري على اليسار", mandatory(arrow(70, 30, 28, 72, "#fff", 9, 17, 12))),
        ("tout-droit-ou-droite", "Directions obligatoires : tout droit ou à droite", "اتجاه إجباري إلى الأمام أو إلى اليمين", straight_or(1)),
        ("tout-droit-ou-gauche", "Directions obligatoires : tout droit ou à gauche", "اتجاه إجباري إلى الأمام أو إلى اليسار", straight_or(-1)),
        ("droite-ou-gauche", "Directions obligatoires : à droite ou à gauche", "اتجاه إجباري إلى اليمين أو إلى اليسار",
         mandatory('<path d="M50 82V58" stroke="#fff" stroke-width="9" fill="none"/>'
                   '<path d="M50 64Q50 46 64 46H66M50 64Q50 46 36 46H34" stroke="#fff" stroke-width="9" fill="none"/>'
                   '<path d="M81 46L64 33V59Z M19 46L36 33V59Z" fill="#fff"/>')),
        ("fin-vitesse-minimale", "Fin de vitesse minimale obligatoire", "نهاية السرعة الدنيا الإجبارية",
         mandatory(f'<text x="50" y="64" {NUM} font-size="40" fill="#fff" letter-spacing="-1">30</text><path d="M24.5 24.5L75.5 75.5" stroke="{RED}" stroke-width="7"/>')),
    ]),
    ("indication", "SERVICES", "الخدمات", "Secours, téléphone, repas, hébergement, dépannage, taxis.", [
        ("secours", "Poste de premiers secours", "مركز الإسعافات الأولية",
         service(f'<circle cx="46" cy="46" r="20" fill="{RED}"/><circle cx="53.5" cy="46" r="16.5" fill="#fff"/>')),
        ("telephone", "Téléphone", "هاتف",
         service(f'<path d="M35 40Q50 28 65 40" stroke="{INK}" stroke-width="6" fill="none" stroke-linecap="round"/>'
                 f'<rect x="27" y="37" width="15" height="8" rx="3" fill="{INK}"/><rect x="58" y="37" width="15" height="8" rx="3" fill="{INK}"/>'
                 f'<path d="M37 50H63L68 70H32Z" fill="{INK}"/><circle cx="50" cy="60" r="5" fill="#fff"/>')),
        ("restaurant", "Restaurant", "مطعم",
         service(f'<path d="M38 24V36M42 24V36M46 24V36" stroke="{INK}" stroke-width="2.4" stroke-linecap="round" fill="none"/>'
                 f'<path d="M37 34V37Q37 43 42 43Q47 43 47 37V34Z" fill="{INK}"/>'
                 f'<path d="M42 42V70M60.5 46V70" stroke="{INK}" stroke-width="4.5" stroke-linecap="round" fill="none"/>'
                 f'<path d="M58 24Q65 31 63.5 47H58Z" fill="{INK}"/>')),
        ("hotel", "Hôtel", "فندق",
         service(f'<rect x="25" y="40" width="5" height="30" rx="1" fill="{INK}"/><rect x="25" y="57" width="50" height="8" fill="{INK}"/>'
                 f'<rect x="70" y="62" width="5" height="8" fill="{INK}"/><circle cx="37" cy="51" r="4.5" fill="{INK}"/>'
                 f'<rect x="43" y="48" width="31" height="7" rx="2" fill="{INK}"/>')),
        ("cafe", "Café, buvette", "مقهى",
         service(f'<path d="M44 26Q41 30 44 34Q47 38 44 41M53 26Q50 30 53 34Q56 38 53 41" stroke="{INK}" stroke-width="2" fill="none" stroke-linecap="round"/>'
                 f'<path d="M35 45H62V56Q62 66 48.5 66Q35 66 35 56Z" fill="{INK}"/>'
                 f'<path d="M62 48Q70 48 70 53Q70 58 62 58" stroke="{INK}" stroke-width="3" fill="none"/>'
                 f'<path d="M29 70H68" stroke="{INK}" stroke-width="3" stroke-linecap="round"/>')),
        ("mecanique", "Atelier de réparation", "ورشة إصلاح السيارات",
         service(f'<path d="M37 64L59 42" stroke="{INK}" stroke-width="7" stroke-linecap="round"/>'
                 f'<circle cx="62" cy="38" r="9" fill="{INK}"/><path d="M62 38L72 25L78 32Z" fill="#fff"/>'
                 f'<circle cx="34" cy="67" r="7.5" fill="{INK}"/><circle cx="34" cy="67" r="3" fill="#fff"/>')),
        ("taxi", "Station de taxis", "موقف سيارات الأجرة", information(f'<text x="50" y="60" {NUM} font-size="27" fill="#fff">TAXI</text>')),
        ("camping", "Terrain de camping", "مخيم",
         service(f'<path d="M50 26L75 70H25Z" fill="{INK}"/><path d="M50 44L58.5 70H41.5Z" fill="#fff"/><path d="M50 26L46 20M50 26L54 20" stroke="{INK}" stroke-width="2"/>')),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs3.dc.html", SECTIONS, "Panneaux · lot 3", "PANNEAUX · LOT 3", "إشارات المرور · الدفعة الثالثة",
                "panneaux : dangers, priorité sur passage étroit, interdictions, directions au choix, services.", 2300)
