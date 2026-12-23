"""Batch 10 of the road signs: farm machines, stations and ports, pedestrian zones, tunnel safety, more markings and plates."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *  # noqa: E402,F401,F403
from batch2 import NUM, WHITE, bus, fit  # noqa: E402
from batch3 import service  # noqa: E402
from batch4 import tractor  # noqa: E402
from batch5 import BAR, wheelchair  # noqa: E402
from batch6 import plate  # noqa: E402
from batch7 import dashes, my_car, road, solid  # noqa: E402


def tilted(points, angle, pivot, at):
    """Points turned by `angle` degrees (clockwise on screen) about `pivot`, then moved so that the pivot lands on `at`."""
    t = math.radians(angle)
    c, s = math.cos(t), math.sin(t)
    out = []
    for x, y in points:
        dx, dy = x - pivot[0], y - pivot[1]
        out.append((at[0] + dx * c - dy * s, at[1] + dx * s + dy * c))
    return out


def poly(points):
    return "M" + "L".join(f"{f(x)} {f(y)}" for x, y in points) + "Z"


def tow_truck():
    """A tow truck lifting the front of a car: the vehicle is taken to the pound."""
    car = [(0, -2), (0, -6), (5, -7), (9, -12), (18, -12), (22, -7), (26, -6), (26, -2)]
    body = tilted(car, 12, (21, 0), (80, 64))
    (fx, fy), (rx, ry) = tilted([(5, 0), (21, 0)], 12, (21, 0), (80, 64))
    nose = tilted([(0, -5)], 12, (21, 0), (80, 64))[0]
    return (f'<rect x="16" y="42" width="13" height="16" rx="2" fill="{INK}"/><rect x="19" y="45" width="7" height="6" rx="1" fill="#fff"/>'
            f'<rect x="16" y="54" width="38" height="6" fill="{INK}"/>'
            f'<circle cx="23" cy="62" r="4.5" fill="{INK}" stroke="#fff" stroke-width="1.2"/><circle cx="46" cy="62" r="4.5" fill="{INK}" stroke="#fff" stroke-width="1.2"/>'
            f'<path d="M44 55L57 43" stroke="{INK}" stroke-width="3" stroke-linecap="round"/>'
            f'<path d="M57 43L{f(nose[0])} {f(nose[1])}" stroke="{INK}" stroke-width="1.6"/>'
            f'<path d="{poly(body)}" fill="{INK}"/>'
            f'<circle cx="{f(fx)}" cy="{f(fy)}" r="3.4" fill="{INK}" stroke="#fff" stroke-width="1.2"/>'
            f'<circle cx="{f(rx)}" cy="{f(ry)}" r="3.4" fill="{INK}" stroke="#fff" stroke-width="1.2"/>')


def ship():
    """A ferry on the waves."""
    return (f'<path d="M24 54H77L69 66H31Z" fill="{INK}"/>'
            f'<rect x="36" y="42" width="30" height="12" rx="1.5" fill="{INK}"/>'
            + "".join(f'<circle cx="{x}" cy="48" r="2" fill="#fff"/>' for x in (42, 50, 58))
            + f'<rect x="56" y="31" width="7" height="11" fill="{INK}"/><rect x="56" y="31" width="7" height="3" fill="{RED}"/>'
            + f'<path d="M24 72Q30 69 36 72T48 72T60 72T72 72" stroke="{BLUE}" stroke-width="2.4" fill="none"/>')


def extinguisher():
    return (f'<rect x="42" y="33" width="16" height="38" rx="6" fill="{RED}"/>'
            f'<rect x="46" y="27" width="8" height="7" rx="1" fill="{INK}"/>'
            f'<path d="M46 28H38" stroke="{INK}" stroke-width="2.6" stroke-linecap="round"/>'
            f'<path d="M54 30Q67 31 65 46L62 56" stroke="{INK}" stroke-width="2.6" fill="none" stroke-linecap="round"/>'
            f'<rect x="45" y="45" width="10" height="12" rx="1" fill="#fff"/>')


def emergency_exit():
    """A person running to a door, white on green, as in tunnels."""
    return (f'<rect x="4" y="4" width="92" height="92" rx="8" fill="{GREEN}"/>'
            f'<rect x="62" y="20" width="22" height="60" fill="none" stroke="#fff" stroke-width="3.5"/>'
            f'<rect x="66" y="24" width="14" height="52" fill="#fff"/>'
            f'<circle cx="45" cy="28" r="5.5" fill="#fff"/>'
            f'<path d="M44 35L39 53M42 39L53 45M42 39L32 44M39 53L50 61L48 74M39 53L31 63H22" '
            f'stroke="#fff" stroke-width="5.5" fill="none" stroke-linecap="round" stroke-linejoin="round"/>')


def pedestrians():
    """An adult and a child walking: the pedestrian zone."""
    return pedestrian(-10, -2, 1.0, WHITE) + pedestrian(13, 3, 0.7, WHITE)


def escape_lane():
    """The road goes on downhill; an escape lane leaves it to the right and climbs into a gravel bed."""
    gravel = "".join(f'<circle cx="{f(64.5 + 4.5 * i + (2.2 if j % 2 else 0))}" cy="{f(20 + 4 * j)}" r="1.4" fill="{BLUE}"/>'
                     for i in range(4) for j in range(4) if 64.5 + 4.5 * i + (2.2 if j % 2 else 0) < 82)
    return information(f'<path d="M22 86L32 16H42L38 86Z" fill="#fff"/>'
                       f'<path d="M39 70Q48 52 62 40H76Q60 54 51 86H38Z" fill="#fff"/>'
                       f'<rect x="61" y="16" width="23" height="24" rx="1" fill="#fff"/>' + gravel)


SECTIONS = [
    ("danger", "DANGER", "إشارات الخطر", "triangle rouge", [
        ("engins-agricoles", "Débouché d’engins agricoles", "خروج الآلات الفلاحية", warning(fit(tractor(INK), 52, 55, 0.86, (50, 61)))),
    ]),
    ("indication", "INDICATIONS ET SERVICES", "الإرشادات والخدمات", "carré bleu ou vert", [
        ("gare-routiere", "Gare routière", "المحطة البرية", service(fit(bus(INK, "#fff"), 50, 50, 0.88, (50, 46)))),
        ("port", "Port", "ميناء", service(ship())),
        ("zone-pietonne", "Zone piétonne", "منطقة الراجلين", information(pedestrians())),
        ("fin-zone-pietonne", "Fin de zone piétonne", "نهاية منطقة الراجلين", information(pedestrians() + BAR)),
        ("voie-detresse", "Voie de détresse (lit d’arrêt)", "مسلك الطوارئ للتوقف", escape_lane()),
        ("extincteur", "Extincteur", "مطفأة الحريق", service(extinguisher())),
        ("issue-secours", "Issue de secours", "مخرج الطوارئ", emergency_exit()),
    ]),
    ("marquage", "MARQUAGES", "العلامات الأرضية", "vus de dessus", [
        ("ligne-rive", "Ligne de rive", "خط حافة الطريق", road(dashes(50, 14, 8) + solid(86) + my_car(61, 62))),
        ("cases-stationnement", "Cases de stationnement", "خانات الوقوف",
         road(dashes(36, 14, 8) + solid(70, 2.5) + "".join(f'<path d="M70 {y}H92" stroke="#fff" stroke-width="2.5"/>' for y in (12, 40, 68))
              + my_car(74, 42) + my_car(44, 66))),
        ("voie-bus-sol", "Voie réservée aux autobus (marquage)", "رواق الحافلات (علامة أرضية)",
         road(dashes(32, 14, 8) + solid(62, 6) + f'<text x="79" y="55" {NUM} font-size="13" fill="#fff">BUS</text>' + my_car(40, 64))),
    ]),
    ("panonceau", "PANONCEAUX", "اللوحات الإضافية", "plaque blanche", [
        ("panonceau-enlevement", "Panonceau : enlèvement (fourrière)", "لوحة: الرفع إلى المحشر", plate(tow_truck())),
        ("panonceau-handicapes", "Panonceau : réservé aux personnes handicapées", "لوحة: مخصص للأشخاص ذوي الإعاقة",
         plate(fit(wheelchair(INK), 64, 45, 0.78, (50, 50)))),
    ]),
]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs10.dc.html", SECTIONS, "Lot 10", "LOT 10", "الدفعة العاشرة",
                "engins agricoles, gare routière, port, zone piétonne, voie de détresse, tunnel, marquages et panonceaux.", 1400)
