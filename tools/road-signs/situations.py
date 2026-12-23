"""
Junction situations seen from above, for the "who goes first?" questions of the Priorities series.

Traffic keeps to the right. North is up: A always comes from the bottom. Each car carries its letter, and an arrow of
its colour shows where it is going. Small signs stand on the right-hand verge of the road they apply to.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch1 import SECTIONS as FIRST  # noqa: E402
from batch2 import fit  # noqa: E402

GRASS = "#CFE3C4"
ROAD = "#3F4652"
CAR_A = "#0B4EA2"
CAR_B = "#C8102E"
CAR_C = "#15803D"
LETTER = 'font-family="Overpass,Arial,sans-serif" font-weight="900" text-anchor="middle"'
SIGNS = {slug: body for _key, _title, _ar, _hint, items in FIRST for slug, _fr, _ar2, body in items}

# Where each approach's car waits, its heading (degrees clockwise from north) and the verge on its right.
NORTHBOUND = dict(car=(59, 84), heading=0, verge=(80, 80))
WESTBOUND = dict(car=(84, 41), heading=270, verge=(84, 18))
SOUTHBOUND = dict(car=(41, 16), heading=180, verge=(20, 20))
EASTBOUND = dict(car=(16, 59), heading=90, verge=(16, 82))


def turned(points, angle, centre):
    t = math.radians(angle)
    c, s = math.cos(t), math.sin(t)
    return [(centre[0] + x * c - y * s, centre[1] + x * s + y * c) for x, y in points]


def poly(points):
    return "M" + "L".join(f"{f(x)} {f(y)}" for x, y in points) + "Z"


def car(centre, heading, color, letter, siren=False):
    """A car from above, 12 wide and 20 long, nose towards `heading`; its letter sits on the roof."""
    body = [(-6, -10), (6, -10), (6, 10), (-6, 10)]
    glass = [(-4.5, -6.5), (4.5, -6.5), (4.5, -3), (-4.5, -3)]
    out = (f'<path d="{poly(turned(body, heading, centre))}" fill="{color}" stroke="#fff" stroke-width="0.8" stroke-linejoin="round"/>'
           f'<path d="{poly(turned(glass, heading, centre))}" fill="#DCE7F5"/>')
    if siren:
        light = [(-3, -2), (3, -2), (3, 0), (-3, 0)]
        out += f'<path d="{poly(turned(light, heading, centre))}" fill="#2563EB"/>'
        cross = [(-1, -3.5), (1, -3.5), (1, -1), (3.5, -1), (3.5, 1), (1, 1), (1, 3.5), (-1, 3.5), (-1, 1), (-3.5, 1), (-3.5, -1), (-1, -1)]
        out += f'<path d="{poly(turned([(x, y + 5) for x, y in cross], heading, centre))}" fill="{RED}"/>'
        return out + f'<text x="{f(centre[0])}" y="{f(centre[1] - 9)}" {LETTER} font-size="8" fill="{INK}">{letter}</text>'
    # The letter sits on the back half of the roof, away from the windscreen.
    (lx, ly), = turned([(0, 3)], heading, centre)
    return out + f'<text x="{f(lx)}" y="{f(ly + 3)}" {LETTER} font-size="8.5" fill="#fff">{letter}</text>'


def path_arrow(d, end, direction, color):
    """A route drawn as a path `d`, finished by a head at `end` pointing along `direction` (a unit vector)."""
    return (f'<path d="{d}" stroke="{color}" stroke-width="2.6" fill="none" stroke-linecap="round" stroke-dasharray="5 3"/>'
            + head(end[0], end[1], direction[0], direction[1], color, 6, 4))


def crossroads(inner, arms=(True, True, True, True)):
    """Two roads crossing at right angles; `arms` keeps or drops the north, east, south and west arms."""
    north, east, south, west = arms
    road = [f'<rect x="0" y="0" width="100" height="100" fill="{GRASS}"/>', f'<rect x="32" y="32" width="36" height="36" fill="{ROAD}"/>']
    lines = []
    if north:
        road.append(f'<rect x="32" y="0" width="36" height="32" fill="{ROAD}"/>')
        lines.append("M50 0V30")
    if south:
        road.append(f'<rect x="32" y="68" width="36" height="32" fill="{ROAD}"/>')
        lines.append("M50 70V100")
    if east:
        road.append(f'<rect x="68" y="32" width="32" height="36" fill="{ROAD}"/>')
        lines.append("M70 50H100")
    if west:
        road.append(f'<rect x="0" y="32" width="32" height="36" fill="{ROAD}"/>')
        lines.append("M0 50H30")
    road.append(f'<path d="{"".join(lines)}" stroke="#fff" stroke-width="1.6" stroke-dasharray="5 4" fill="none"/>')
    return "".join(road) + inner


def mini(slug, at, scale=0.19):
    """A small copy of a sign of the catalogue, on a white post-plate so it reads on the grass."""
    return fit(SIGNS[slug], 50, 50, scale, at)


def stop_line(x1, y1, x2, y2):
    return f'<path d="M{f(x1)} {f(y1)}L{f(x2)} {f(y2)}" stroke="#fff" stroke-width="2.4"/>'


STRAIGHT_NORTH = path_arrow("M59 72V30", (59, 22), (0, -1), CAR_A)
STRAIGHT_WEST = path_arrow("M72 41H30", (22, 41), (-1, 0), CAR_B)
STRAIGHT_SOUTH_C = path_arrow("M41 28V70", (41, 78), (0, 1), CAR_C)


def roundabout():
    """A roundabout: A waits at the south entry, behind a give-way sign; B already drives round the ring."""
    base = (f'<rect x="0" y="0" width="100" height="100" fill="{GRASS}"/>'
            f'<rect x="38" y="0" width="24" height="100" fill="{ROAD}"/><rect x="0" y="38" width="100" height="24" fill="{ROAD}"/>'
            f'<circle cx="50" cy="50" r="32" fill="{ROAD}"/><circle cx="50" cy="50" r="13" fill="{GRASS}" stroke="#fff" stroke-width="1.4"/>'
            + stop_line(50, 82, 62, 82).replace('stroke-width="2.4"', 'stroke-width="2" stroke-dasharray="3 2"'))
    # Traffic keeps right, so the ring turns anticlockwise: B comes down the west side and passes in front of A's entry.
    # Angles are on screen (0 = east, 90 = south); a car going anticlockwise at angle t heads t degrees from north.
    ring = 22.5

    def at(t):
        return 50 + ring * math.cos(math.radians(t)), 50 + ring * math.sin(math.radians(t))

    (sx, sy), (ex, ey) = at(170), at(28)
    tangent = (math.sin(math.radians(28)), -math.cos(math.radians(28)))
    b_route = path_arrow(f"M{f(sx)} {f(sy)}A{ring} {ring} 0 0 0 {f(ex)} {f(ey)}", (ex + tangent[0] * 6, ey + tangent[1] * 6), tangent, CAR_B)
    return (base + mini("cedez", (75, 88), 0.17) + b_route
            + path_arrow("M56 79V76", (56, 72), (0, -1), CAR_A)
            + car((56, 90), 0, CAR_A, "A") + car(at(200), 200, CAR_B, "B"))


def pedestrian_top(x, y):
    return pedestrian(x - 50, y - 60, 0.55, YELLOW)


SITUATIONS = [
    ("sit-priorite-droite", "Carrefour sans panneau : deux voitures", "تقاطع بدون إشارة: سيارتان",
     crossroads(STRAIGHT_NORTH + STRAIGHT_WEST + car(NORTHBOUND["car"], 0, CAR_A, "A") + car(WESTBOUND["car"], 270, CAR_B, "B"))),
    ("sit-stop", "Carrefour : STOP pour B", "تقاطع: إشارة قف لـ B",
     crossroads(stop_line(70, 32, 70, 50) + mini("stop", WESTBOUND["verge"]) + STRAIGHT_NORTH + STRAIGHT_WEST
                + car(NORTHBOUND["car"], 0, CAR_A, "A") + car(WESTBOUND["car"], 270, CAR_B, "B"))),
    ("sit-cedez-gauche", "Carrefour : « Cédez le passage » pour A, B à sa gauche", "تقاطع: «ترك الأولوية» لـ A، وB على يساره",
     crossroads(stop_line(50, 70, 68, 70).replace('stroke-width="2.4"', 'stroke-width="2.2" stroke-dasharray="3 2"')
                + mini("cedez", NORTHBOUND["verge"]) + STRAIGHT_NORTH + path_arrow("M28 59H70", (78, 59), (1, 0), CAR_B)
                + car(NORTHBOUND["car"], 0, CAR_A, "A") + car(EASTBOUND["car"], 90, CAR_B, "B"))),
    ("sit-trois-voitures", "Carrefour sans panneau : trois voitures", "تقاطع بدون إشارة: ثلاث سيارات",
     crossroads(STRAIGHT_NORTH + STRAIGHT_WEST + STRAIGHT_SOUTH_C
                + car(NORTHBOUND["car"], 0, CAR_A, "A") + car(WESTBOUND["car"], 270, CAR_B, "B") + car(SOUTHBOUND["car"], 180, CAR_C, "C"))),
    ("sit-tourner-gauche", "Carrefour : A tourne à gauche, B arrive en face", "تقاطع: A تنعطف يسارا وB تأتي من الأمام",
     crossroads(path_arrow("M59 72V60Q59 41 40 41H30", (22, 41), (-1, 0), CAR_A) + path_arrow("M41 28V70", (41, 78), (0, 1), CAR_B)
                + car(NORTHBOUND["car"], 0, CAR_A, "A") + car(SOUTHBOUND["car"], 180, CAR_B, "B"))),
    ("sit-giratoire", "Giratoire : A entre, B circule sur l’anneau", "ملتقى دوراني: A تدخل وB تسير في الحلقة", roundabout()),
    ("sit-urgence", "Carrefour : B est une ambulance en intervention", "تقاطع: B سيارة إسعاف في مهمة",
     crossroads(STRAIGHT_NORTH + path_arrow("M28 59H70", (78, 59), (1, 0), CAR_B)
                + car(NORTHBOUND["car"], 0, CAR_A, "A") + car(EASTBOUND["car"], 90, "#fff", "B", siren=True))),
    ("sit-pieton", "Carrefour : A tourne à droite, un piéton traverse", "تقاطع: A تنعطف يمينا وراجل يعبر",
     crossroads(f'<rect x="72" y="32" width="16" height="36" fill="{ROAD}"/>'
                + "".join(f'<rect x="74" y="{y}" width="12" height="3" fill="#fff"/>' for y in range(34, 68, 6))
                + path_arrow("M59 72V66Q59 59 66 59H90", (96, 59), (1, 0), CAR_A)
                + pedestrian_top(80, 50) + car(NORTHBOUND["car"], 0, CAR_A, "A"))),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Situations.dc.html", [("situation", "PRIORITÉS AUX CARREFOURS", "الأولوية في التقاطعات",
                "Vus de dessus : A vient toujours du bas. Qui passe en premier ?", SITUATIONS)],
                "Situations · priorités", "PRIORITÉS AUX CARREFOURS", "الأولوية في التقاطعات",
                "situations vues de dessus, chacune avec sa question « qui passe en premier ? ».", 1200)
