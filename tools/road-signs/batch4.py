"""Batch 4 of the road signs: left-hand variants, level-crossing crosses, more vehicle bans and limits, motorway and services."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import NUM, WHITE, bicycle, bus, fit, small_car, truck  # noqa: E402
from batch3 import service  # noqa: E402

ORANGE = "#F08C00"
ARABIC = 'font-family="Noto Kufi Arabic,Arial,sans-serif" font-weight="700" text-anchor="middle"'


def turned(points, angle, origin, at):
    """`points` turned by `angle` degrees (clockwise on screen) about `origin`, then moved so that `origin` lands on `at`."""
    t = math.radians(angle)
    c, s = math.cos(t), math.sin(t)
    out = []
    for x, y in points:
        dx, dy = x - origin[0], y - origin[1]
        out.append((at[0] + dx * c - dy * s, at[1] + dx * s + dy * c))
    return out


def poly(points):
    return "M" + "L".join(f"{f(x)} {f(y)}" for x, y in points) + "Z"


def quay():
    """A car tipping nose first off the edge of a quay into the water."""
    angle, at = 45, (44, 52)
    body = [(0, 10), (0, 5), (5, 4), (8.5, 0), (16, 0), (19.5, 4), (25, 5.5), (25, 10)]
    window = [(9.5, 1.5), (15, 1.5), (17.5, 4.2), (7, 4.2)]
    wheels = [turned([(w, 10.5)], angle, (0, 10), at)[0] for w in (5.5, 19.5)]
    return (f'<path d="M33 52H44V79H19Z" fill="{INK}"/>'
            f'<path d="{poly(turned(body, angle, (0, 10), at))}" fill="{INK}"/>'
            f'<path d="{poly(turned(window, angle, (0, 10), at))}" fill="#fff"/>'
            + "".join(f'<circle cx="{f(x)}" cy="{f(y)}" r="3.2" fill="{INK}" stroke="#fff" stroke-width="1"/>' for x, y in wheels)
            + f'<path d="M48 73Q51.5 70 55 73T62 73T69 73T76 73M48 78Q51.5 75 55 78T62 78T69 78T76 78T81 78" stroke="{INK}" stroke-width="2.2" fill="none"/>')


def deer(color):
    """A deer leaping to the right."""
    return (f'<path d="M35 60Q37 54 45 54L57 51.5Q61 50.5 62.5 53.5L62 58Q55 62 46 63Q38 64.5 35 60Z" fill="{color}"/>'
            f'<path d="M56.5 53L61.5 43.5L65.5 41.5L71.5 43.5L70.5 46L66.5 46L63.5 55Z" fill="{color}"/>'
            f'<path d="M64 42.5L61.5 35.5M62.6 38.5L58.5 36.5M66 42L68 35M67.2 38L71 36" stroke="{color}" stroke-width="1.8" fill="none" stroke-linecap="round"/>'
            f'<path d="M60.5 56L67.5 61.5L72.5 60.5M58 57.5L63.5 65.5M38 61L30.5 66L27.5 70.5M41.5 62L35.5 69.5M35.5 58L32 55.5" '
            f'stroke="{color}" stroke-width="2.6" fill="none" stroke-linecap="round" stroke-linejoin="round"/>')


def saint_andrew(boards):
    """Red-bordered white crossed boards. Each board is a polyline drawn red and wide, then white and narrower, the white
    shortened at both ends so the red border closes them."""
    red, white = [], []
    for points in boards:
        (x1, y1), (x2, y2) = points[0], points[1]
        (x3, y3), (x4, y4) = points[-2], points[-1]
        a = math.hypot(x2 - x1, y2 - y1)
        b = math.hypot(x4 - x3, y4 - y3)
        start = (x1 + (x2 - x1) / a * 3.5, y1 + (y2 - y1) / a * 3.5)
        end = (x4 - (x4 - x3) / b * 3.5, y4 - (y4 - y3) / b * 3.5)
        red.append("M" + "L".join(f"{f(x)} {f(y)}" for x, y in points))
        white.append("M" + "L".join(f"{f(x)} {f(y)}" for x, y in [start] + points[1:-1] + [end]))
    return (f'<path d="{"".join(red)}" stroke="{RED}" stroke-width="17" fill="none"/>'
            f'<path d="{"".join(white)}" stroke="#fff" stroke-width="10" fill="none"/>')


def tractor(color):
    return (f'<rect x="36" y="38" width="13" height="15" rx="1.5" fill="none" stroke="{color}" stroke-width="2.6"/>'
            f'<path d="M34 54H68Q70 54 70 56V62H34Z" fill="{color}"/><rect x="60" y="45" width="2.6" height="9" fill="{color}"/>'
            f'<circle cx="41" cy="63" r="10" fill="{color}"/><circle cx="41" cy="63" r="3.6" fill="#fff"/>'
            f'<circle cx="65" cy="66" r="6" fill="{color}"/><circle cx="65" cy="66" r="2.2" fill="#fff"/>')


def horse_cart(color):
    """A horse pulling a two-wheeled cart, to the left."""
    return (f'<path d="M30 52L27 47L29.5 45.5L33.5 47L38 52Q46 50.5 52 52.5V60H38Q34 60 33 56Z" fill="{color}"/>'
            f'<path d="M36 59L34.5 70M40 60L40.5 70M47 60L45.5 70M51 59.5L52.5 70M52 53.5Q55 55 54.5 61" '
            f'stroke="{color}" stroke-width="2.2" fill="none" stroke-linecap="round"/>'
            f'<path d="M50 55H58" stroke="{color}" stroke-width="2"/>'
            f'<rect x="57" y="47" width="17" height="12" rx="1" fill="{color}"/>'
            f'<circle cx="65.5" cy="64" r="6.5" fill="none" stroke="{color}" stroke-width="2.4"/><circle cx="65.5" cy="64" r="1.6" fill="{color}"/>')


def front_car(x, y, body, lights):
    """A car seen from the front, 20 wide and 27 high, top at y."""
    return (f'<path d="M{f(x + 3)} {f(y + 9)}L{f(x + 6)} {f(y)}H{f(x + 14)}L{f(x + 17)} {f(y + 9)}Z" fill="{body}"/>'
            f'<rect x="{f(x)}" y="{f(y + 8)}" width="20" height="14" rx="3" fill="{body}"/>'
            f'<rect x="{f(x + 2)}" y="{f(y + 21)}" width="4" height="6" rx="1" fill="{body}"/><rect x="{f(x + 14)}" y="{f(y + 21)}" width="4" height="6" rx="1" fill="{body}"/>'
            f'<rect x="{f(x + 3)}" y="{f(y + 12)}" width="4" height="3" rx="1" fill="{lights}"/><rect x="{f(x + 13)}" y="{f(y + 12)}" width="4" height="3" rx="1" fill="{lights}"/>')


def motorway():
    """Two carriageways running under a bridge, in perspective."""
    return (f'<path d="M17 88L44 47H48.5L41 88Z M59 88L51.5 47H56L83 88Z" fill="#fff"/>'
            f'<rect x="16" y="32" width="68" height="9" fill="#fff"/><rect x="22" y="41" width="5" height="8" fill="#fff"/><rect x="73" y="41" width="5" height="8" fill="#fff"/>')


def footbridge():
    """A pedestrian climbing the steps of a footbridge."""
    steps = "M14 80H26V73H34V66H42V59H50V52H86V58H56V80Z"
    return information(f'<path d="{steps}" fill="#fff"/>' + pedestrian(1, -21, 0.82, WHITE))


def snow_chain_wheel():
    """A tyre seen three-quarter on, its tread wrapped in a zigzag chain."""
    def edge(cx, y, inset):
        return cx + 14 * math.sqrt(max(0.0, 1 - ((y - 50) / 27) ** 2)) + inset
    ys = [28 + k * 5.5 for k in range(9)]
    zig = [(edge(42, y, 1.6) if k % 2 == 0 else edge(59, y, -1.6), y) for k, y in enumerate(ys)]
    chain = "M" + "L".join(f"{f(x)} {f(y)}" for x, y in zig)
    middle = "M" + "L".join(f"{f((edge(42, y, 0) + edge(59, y, 0)) / 2)} {f(y)}" for y in range(27, 74, 3))
    return (f'<path d="M42 23H59A14 27 0 0 1 59 77H42Z" fill="#fff"/>'
            f'<path d="{chain}" stroke="{BLUE}" stroke-width="2.6" fill="none" stroke-linejoin="round"/>'
            f'<path d="{middle}" stroke="{BLUE}" stroke-width="2" fill="none"/>'
            f'<ellipse cx="42" cy="50" rx="14" ry="27" fill="#fff" stroke="{BLUE}" stroke-width="2.4"/>'
            f'<ellipse cx="42" cy="50" rx="8" ry="15.5" fill="{BLUE}"/><ellipse cx="42" cy="50" rx="3" ry="6" fill="#fff"/>')


def rest_area():
    """A tree beside a picnic table with its benches."""
    return (f'<rect x="28" y="42" width="4.5" height="30" fill="{INK}"/><circle cx="30" cy="34" r="10.5" fill="{INK}"/>'
            f'<path d="M41 48H79" stroke="{INK}" stroke-width="5" stroke-linecap="round"/>'
            f'<path d="M51 50L45 72M69 50L75 72M40 61H80" stroke="{INK}" stroke-width="3.6" stroke-linecap="round" fill="none"/>'
            f'<path d="M21 73H80" stroke="{INK}" stroke-width="2" stroke-linecap="round"/>')


SECTIONS = [
    ("danger", "DANGER", "خطر", "Rétrécissement et virages à gauche, quai, animaux sauvages, croix de passage à niveau.", [
        ("retreci-gauche", "Chaussée rétrécie par la gauche", "طريق ضيق من اليسار",
         warning(f'<path d="M62 77V42M37 77V63L44 52V42" stroke="{INK}" stroke-width="5" fill="none"/>')),
        ("virages-gauche", "Succession de virages, le premier à gauche", "منعرجات خطيرة متتالية، الأول على اليسار",
         warning(f'<path d="M55 77C55 66 43 66 44 56C45 47 56 49 54 40" stroke="{INK}" stroke-width="5.5" fill="none"/>')),
        ("quai", "Débouché sur un quai ou une berge", "نهاية الطريق على رصيف أو ضفة", warning(quay())),
        ("animaux-sauvages", "Passage d’animaux sauvages", "مرور الحيوانات البرية", warning(fit(deer(INK), 50, 53, 1.0, (50, 61)))),
        ("croix-saint-andre", "Passage à niveau à une voie ferrée", "ممر مستو بسكة حديدية واحدة",
         saint_andrew([[(8, 25), (92, 75)], [(92, 25), (8, 75)]])),
        ("croix-saint-andre-double", "Passage à niveau à plusieurs voies ferrées", "ممر مستو بعدة سكك حديدية",
         saint_andrew([[(10, 10), (90, 54)], [(90, 10), (10, 54)], [(20, 92), (50, 75.5), (80, 92)]])),
    ]),
    ("interdiction", "INTERDICTIONS ET LIMITES", "الممنوعات والحدود", "Vitesse en ville, longueur, essieu, distance, matières dangereuses, douane.", [
        ("vitesse-50", "Vitesse limitée à 50 km/h", "السرعة القصوى 50 كلم/سا",
         prohibition(f'<text x="50" y="64" {NUM} font-size="40" fill="{INK}" letter-spacing="-1">50</text>')),
        ("longueur", "Longueur limitée à 10 m", "الطول الأقصى 10 م",
         prohibition(fit(truck(INK), 47.5, 52, 0.72, (50, 38)) + arrow(36, 54, 20, 54, INK, 2.4, 6, 4) + arrow(64, 54, 80, 54, INK, 2.4, 6, 4)
                     + f'<text x="50" y="74" {NUM} font-size="15" fill="{INK}">10 m</text>')),
        ("poids-essieu", "Poids par essieu limité à 6,5 t", "الوزن الأقصى على المحور 6,5 طن",
         prohibition(f'<rect x="33" y="25" width="7" height="16" rx="2" fill="{INK}"/><rect x="60" y="25" width="7" height="16" rx="2" fill="{INK}"/>'
                     f'<path d="M40 33H60" stroke="{INK}" stroke-width="3.2"/>'
                     f'<text x="50" y="67" {NUM} font-size="21" fill="{INK}">6,5 t</text>')),
        ("distance-minimale", "Distance minimale entre véhicules : 70 m", "مسافة الأمان الدنيا بين المركبات 70 م",
         prohibition(fit(small_car(41, 0, INK), 50, 8.5, 0.8, (50, 27)) + fit(small_car(41, 0, INK), 50, 8.5, 1.05, (50, 70))
                     + f'<text x="50" y="55" {NUM} font-size="15" fill="{INK}">70 m</text>')),
        ("matieres-dangereuses", "Accès interdit aux véhicules transportant des marchandises dangereuses", "ممنوع مرور المركبات الناقلة للمواد الخطرة",
         prohibition(fit(truck(INK) + f'<rect x="44" y="44" width="18" height="12" rx="0.8" fill="{ORANGE}" stroke="#fff" stroke-width="1.2"/>'
                         f'<path d="M44.6 50H61.4" stroke="{INK}" stroke-width="1.2"/>', 47.5, 52, 1.15, (50, 51)))),
        ("tracteurs-interdit", "Accès interdit aux tracteurs agricoles", "ممنوع مرور الجرارات الفلاحية",
         prohibition(fit(tractor(INK), 52, 56, 1.0, (50, 51)))),
        ("charrettes-interdit", "Accès interdit aux véhicules à traction animale", "ممنوع مرور العربات المجرورة بالحيوانات",
         prohibition(fit(horse_cart(INK), 50.5, 57.5, 1.05, (50, 51)))),
        ("douane", "Douane : arrêt obligatoire", "الجمارك: التوقف إجباري",
         prohibition(f'<text x="50" y="45" {NUM} font-size="12.5" fill="{INK}">DOUANE</text>'
                     f'<rect x="16" y="49" width="68" height="6" fill="{RED}"/>'
                     f'<text x="50" y="72" {ARABIC} font-size="13" fill="{INK}">جمارك</text>')),
    ]),
    ("obligation", "OBLIGATIONS", "الإجبارية", "Chaînes à neige, autobus, piétons et cycles, contournement des deux côtés.", [
        ("chaines-neige", "Chaînes à neige obligatoires", "سلاسل الثلج إجبارية", mandatory(snow_chain_wheel())),
        ("voie-bus", "Voie réservée aux autobus", "رواق مخصص للحافلات", mandatory(fit(bus(WHITE, BLUE), 50, 52, 0.95, (50, 50)))),
        ("pietons-cycles", "Chemin obligatoire pour piétons et cycles", "طريق إجباري للراجلين والدراجات",
         mandatory(pedestrian(0, -27, 0.8, WHITE) + fit(bicycle(WHITE, 3.6), 50, 60, 0.72, (50, 68)))),
        ("fin-piste-cyclable", "Fin de piste cyclable obligatoire", "نهاية الطريق الإجباري للدراجات",
         mandatory(fit(bicycle(WHITE, 3.6), 50, 60, 1.0, (50, 50)) + f'<path d="M24.5 24.5L75.5 75.5" stroke="{RED}" stroke-width="7"/>')),
        ("contournement-deux-cotes", "Contournement obligatoire par la droite ou par la gauche", "المرور إجباري على اليمين أو على اليسار",
         mandatory(f'<path d="M50 28V40" stroke="#fff" stroke-width="8"/>' + arrow(50, 38, 27, 74, "#fff", 8, 15, 10) + arrow(50, 38, 73, 74, "#fff", 8, 15, 10))),
    ]),
    ("indication", "INDICATIONS ET SERVICES", "الإرشادات والخدمات", "Autoroute, route express, tunnel, passerelle, aire de repos, toilettes.", [
        ("autoroute", "Autoroute", "طريق سيار", information(motorway())),
        ("fin-autoroute", "Fin d’autoroute", "نهاية الطريق السيار",
         information(motorway() + f'<path d="M14 86L86 14" stroke="{RED}" stroke-width="7"/>')),
        ("route-express", "Route pour automobiles (voie express)", "طريق سريع مخصص للسيارات",
         information(fit(front_car(40, 41, "#fff", BLUE), 50, 54.5, 1.9, (50, 51)))),
        ("tunnel", "Tunnel", "نفق",
         information(f'<path d="M16 82V54Q16 22 50 22Q84 22 84 54V82H70V56Q70 37 50 37Q30 37 30 56V82Z" fill="#fff"/>'
                     f'<path d="M44 82L47.5 50H52.5L56 82Z" fill="#fff"/>')),
        ("passerelle-pietons", "Passerelle ou passage souterrain pour piétons", "جسر أو نفق للراجلين", footbridge()),
        ("aire-repos", "Aire de repos", "منطقة استراحة", service(fit(rest_area(), 50.5, 47.5, 0.86, (50, 46)))),
        ("toilettes", "Toilettes", "دورات المياه", information(f'<text x="50" y="64" {NUM} font-size="38" fill="#fff">WC</text>')),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs4.dc.html", SECTIONS, "Panneaux · lot 4", "PANNEAUX · LOT 4", "إشارات المرور · الدفعة الرابعة",
                "panneaux : dangers, interdictions et limites, obligations, autoroute et services.", 2300)
