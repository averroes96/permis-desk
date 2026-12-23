"""
Junction situations seen from above, for the "who goes first?" questions of the Priorities series.

Each situation is data, not a drawing: the junction (crossroads, T-junction or roundabout), what regulates each arm
(a sign or a light) and who is there, from which arm, doing what. The drawing is made from that data, and so is the
catalogue entry the app reads: the app works out the passing order with its own rules (JunctionRules in
src/AutoEcole.Application/Junctions.cs), marks as right the answer that gives that order, and the tests check that the
order written here agrees with the rules.

Traffic keeps to the right. North is up and A always comes from the bottom (the south). Each car carries its letter,
and an arrow of its colour shows where it is going. Small signs and lights stand on the right-hand verge of their arm.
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
COLOURS = {"A": "#0B4EA2", "B": "#C8102E", "C": "#15803D", "D": "#B45309"}
LETTER = 'font-family="Overpass,Arial,sans-serif" font-weight="900" text-anchor="middle"'
SIGNS = {slug: body for _key, _title, _ar, _hint, items in FIRST for slug, _fr, _ar2, body in items}

ARMS = ("north", "east", "south", "west")
CONTROLS = ("stop", "cedez", "prioritaire", "feu-vert", "feu-rouge")
KINDS = ("car", "emergency", "pedestrian")
MOVES = ("straight", "left", "right", "cross", "enter", "ring")
# Everything is drawn for an arrival from the south, then turned: a car from the west drives east, a quarter turn clockwise.
TURN = {"south": 0, "west": 90, "north": 180, "east": 270}


class User:
    def __init__(self, id, start, move, kind="car"):
        assert start in ARMS and move in MOVES and kind in KINDS, (id, start, move, kind)
        self.id, self.start, self.move, self.kind = id, start, move, kind

    def entry(self):
        return {"id": self.id, "kind": self.kind, "from": self.start, "move": self.move}


def car(id, start, move):
    return User(id, start, move)


def ambulance(id, start, move):
    return User(id, start, move, "emergency")


def walker(id, arm):
    """A pedestrian crossing `arm`, on its zebra crossing."""
    return User(id, arm, "cross", "pedestrian")


class Situation:
    def __init__(self, slug, fr, ar, users, order, question, answers, why, controls=None, arms=ARMS, roundabout=False, qid=None):
        """`order` is who goes first, as the app writes it: "C>B>A" (C, then B, then A), "A+C>B" (A and C together, then B).
        `answers` are (French, Arabic, order) with order None for a wrong idea that is no order at all."""
        self.slug, self.fr, self.ar, self.users, self.order = slug, fr, ar, users, order
        self.question, self.answers, self.why = question, answers, why
        self.controls, self.arms, self.roundabout = controls or {}, arms, roundabout
        self.qid = qid or "q." + slug
        self.check()

    def check(self):
        ids = [user.id for user in self.users]
        assert len(set(ids)) == len(ids), self.slug
        assert all(arm in ARMS for arm in self.arms) and all(arm in self.arms and c in CONTROLS for arm, c in self.controls.items()), self.slug
        drivers = [user.start for user in self.users if user.kind != "pedestrian" and user.move != "ring"]
        assert len(set(drivers)) == len(drivers), self.slug + ": one car per arm"
        assert all(user.start in self.arms for user in self.users), self.slug
        assert sorted(self.order.replace(">", "+").split("+")) == sorted(ids), self.slug + ": the order names every user once"
        orders = [order for _fr, _ar, order in self.answers]
        assert orders.count(self.order) == 1, self.slug + ": exactly one answer gives the order"

    def entry(self):
        return {"slug": self.slug, "fr": self.fr, "ar": self.ar, "junction": "roundabout" if self.roundabout else "crossroads",
                "arms": list(self.arms), "controls": self.controls, "users": [user.entry() for user in self.users], "order": self.order,
                "question": {"id": self.qid, "fr": self.question[0], "ar": self.question[1],
                             "answers": [dict({"fr": fr, "ar": ar}, **({"order": order} if order else {})) for fr, ar, order in self.answers],
                             "whyFr": self.why[0], "whyAr": self.why[1]}}

    def drawing(self):
        return draw_roundabout(self) if self.roundabout else draw_crossroads(self)


# ---- Drawing --------------------------------------------------------------------------------------------------------

def turned(points, angle, centre=(50, 50)):
    """Points turned clockwise (on screen) by `angle` degrees about `centre`."""
    t = math.radians(angle)
    c, s = math.cos(t), math.sin(t)
    return [(centre[0] + (x - centre[0]) * c - (y - centre[1]) * s, centre[1] + (x - centre[0]) * s + (y - centre[1]) * c) for x, y in points]


def at_arm(point, arm):
    return turned([point], TURN[arm])[0]


def poly(points):
    return "M" + "L".join(f"{f(x)} {f(y)}" for x, y in points) + "Z"


def car_shape(centre, heading, color, letter, siren=False):
    """A car from above, 12 wide and 20 long, nose towards `heading` (degrees clockwise from north); its letter on the roof."""
    def body(points):
        return turned([(centre[0] + x, centre[1] + y) for x, y in points], heading, centre)
    out = (f'<path d="{poly(body([(-6, -10), (6, -10), (6, 10), (-6, 10)]))}" fill="{color}" stroke="#fff" stroke-width="0.8" stroke-linejoin="round"/>'
           f'<path d="{poly(body([(-4.5, -6.5), (4.5, -6.5), (4.5, -3), (-4.5, -3)]))}" fill="#DCE7F5"/>')
    if siren:
        cross = [(-1, -3.5), (1, -3.5), (1, -1), (3.5, -1), (3.5, 1), (1, 1), (1, 3.5), (-1, 3.5), (-1, 1), (-3.5, 1), (-3.5, -1), (-1, -1)]
        out += (f'<path d="{poly(body([(-3, -2), (3, -2), (3, 0), (-3, 0)]))}" fill="#2563EB"/>'
                f'<path d="{poly(body([(x, y + 5) for x, y in cross]))}" fill="{RED}"/>')
        # The letter beside the car, on its left (towards the middle of the road), in ink.
        (lx, ly), = body([(-11, 2)])
        return out + f'<text x="{f(lx)}" y="{f(ly + 3)}" {LETTER} font-size="8" fill="{INK}">{letter}</text>'
    (lx, ly), = body([(0, 3)])
    return out + f'<text x="{f(lx)}" y="{f(ly + 3)}" {LETTER} font-size="8.5" fill="#fff">{letter}</text>'


def route(segments, end, direction, color, angle=0):
    """A dashed route through `segments` (("M", p), ("L", p) or ("Q", control, p)) with a head at `end`, all turned by `angle`."""
    d = ""
    for segment in segments:
        points = turned(segment[1:], angle)
        d += segment[0] + " ".join(f"{f(x)} {f(y)}" for x, y in points)
    (ex, ey), = turned([end], angle)
    (ox, oy), (tx, ty) = turned([(0, 0), direction], angle, (0, 0))
    return (f'<path d="{d}" stroke="{color}" stroke-width="2.6" fill="none" stroke-linecap="round" stroke-dasharray="5 3"/>'
            + head(ex, ey, tx - ox, ty - oy, color, 6, 4))


# Routes from the south arm; the others are the same, turned.
ROUTES = {
    "straight": ([("M", (59, 72)), ("L", (59, 30))], (59, 22), (0, -1)),
    "left": ([("M", (59, 72)), ("L", (59, 60)), ("Q", (59, 41), (40, 41)), ("L", (30, 41))], (22, 41), (-1, 0)),
    "right": ([("M", (59, 72)), ("L", (59, 66)), ("Q", (59, 59), (66, 59)), ("L", (84, 59))], (91, 59), (1, 0)),
}


def mini(slug, at, scale=0.19):
    return fit(SIGNS[slug], 50, 50, scale, at)


def mini_light(at, lit):
    """A small traffic light on a post, its red or green lamp lit."""
    x, y = at
    lamps = {"feu-rouge": ("#E5132B", "#4B5563", "#4B5563"), "feu-vert": ("#4B5563", "#4B5563", "#16A34A")}[lit]
    return (f'<rect x="{f(x - 4)}" y="{f(y - 10)}" width="8" height="20" rx="2" fill="#1F2937"/>'
            + "".join(f'<circle cx="{f(x)}" cy="{f(y - 6 + 6 * k)}" r="2.3" fill="{colour}"/>' for k, colour in enumerate(lamps)))


def control_marks(arm, control):
    """The sign or light on the arm's right-hand verge, and the line across its way in."""
    verge = at_arm((80, 80), arm)
    (x1, y1), (x2, y2) = turned([(50, 70), (68, 70)], TURN[arm])
    line = f'<path d="M{f(x1)} {f(y1)}L{f(x2)} {f(y2)}" stroke="#fff" stroke-width="2.4"/>'
    if control == "stop":
        return line + mini("stop", verge)
    if control == "cedez":
        return line.replace('stroke-width="2.4"', 'stroke-width="2.2" stroke-dasharray="3 2"') + mini("cedez", verge)
    if control == "prioritaire":
        return mini("route-prioritaire", verge)
    return line + mini_light(verge, control)


def zebra(arm):
    """A zebra crossing across the arm, just before the junction."""
    stripes = [turned([(x, 74), (x + 3, 74), (x + 3, 88), (x, 88)], TURN[arm]) for x in range(34, 66, 6)]
    return f'<path d="{poly(turned([(32, 72), (68, 72), (68, 90), (32, 90)], TURN[arm]))}" fill="{ROAD}"/>' + "".join(
        f'<path d="{poly(points)}" fill="#fff"/>' for points in stripes)


def draw_crossroads(situation):
    out = [f'<rect x="0" y="0" width="100" height="100" fill="{GRASS}"/>', f'<rect x="32" y="32" width="36" height="36" fill="{ROAD}"/>']
    lines = []
    for arm in situation.arms:
        out.append(f'<path d="{poly(turned([(32, 68), (68, 68), (68, 100), (32, 100)], TURN[arm]))}" fill="{ROAD}"/>')
        (x1, y1), (x2, y2) = turned([(50, 70), (50, 100)], TURN[arm])
        lines.append(f"M{f(x1)} {f(y1)}L{f(x2)} {f(y2)}")
    out.append(f'<path d="{"".join(lines)}" stroke="#fff" stroke-width="1.6" stroke-dasharray="5 4" fill="none"/>')
    for user in situation.users:
        if user.kind == "pedestrian":
            out.append(zebra(user.start))
    for arm, control in situation.controls.items():
        out.append(control_marks(arm, control))
    for user in situation.users:
        if user.kind != "pedestrian":
            segments, end, direction = ROUTES[user.move]
            out.append(route(segments, end, direction, COLOURS.get(user.id, INK), TURN[user.start]))
    for user in situation.users:
        if user.kind == "pedestrian":
            x, y = at_arm((50, 81), user.start)
            out.append(pedestrian(x - 50, y - 60, 0.55, YELLOW))
        else:
            centre = at_arm((59, 84), user.start)
            emergency = user.kind == "emergency"
            out.append(car_shape(centre, TURN[user.start], "#fff" if emergency else COLOURS[user.id], user.id, siren=emergency))
    return "".join(out)


RING = 22.5
ENTRY_ANGLE = {"south": 90, "east": 0, "north": 270, "west": 180}  # on screen, 0 = east, 90 = south


def draw_roundabout(situation):
    """A roundabout: entering cars wait behind a give-way sign; a car on the ring drives anticlockwise (traffic keeps
    right) and passes in front of the entry its `start` names."""
    out = [f'<rect x="0" y="0" width="100" height="100" fill="{GRASS}"/>'
           f'<rect x="38" y="0" width="24" height="100" fill="{ROAD}"/><rect x="0" y="38" width="100" height="24" fill="{ROAD}"/>'
           f'<circle cx="50" cy="50" r="32" fill="{ROAD}"/><circle cx="50" cy="50" r="13" fill="{GRASS}" stroke="#fff" stroke-width="1.4"/>']

    def at(t):
        return 50 + RING * math.cos(math.radians(t)), 50 + RING * math.sin(math.radians(t))

    for user in situation.users:
        colour = COLOURS[user.id]
        if user.move == "ring":
            entry = ENTRY_ANGLE[user.start]
            (sx, sy), (ex, ey) = at(entry + 80), at(entry - 62)
            t = math.radians(entry - 62)
            tangent = (math.sin(t), -math.cos(t))
            out.append(f'<path d="M{f(sx)} {f(sy)}A{RING} {RING} 0 0 0 {f(ex)} {f(ey)}" stroke="{colour}" stroke-width="2.6" fill="none" '
                       f'stroke-linecap="round" stroke-dasharray="5 3"/>' + head(ex + tangent[0] * 6, ey + tangent[1] * 6, tangent[0], tangent[1], colour, 6, 4))
            out.append(car_shape(at(entry + 110), entry + 110, colour, user.id))
        else:
            angle = TURN[user.start]
            (x1, y1), (x2, y2) = turned([(50, 82), (62, 82)], angle)
            out.append(f'<path d="M{f(x1)} {f(y1)}L{f(x2)} {f(y2)}" stroke="#fff" stroke-width="2" stroke-dasharray="3 2"/>')
            out.append(mini("cedez", at_arm((75, 88), user.start), 0.17))
            out.append(route([("M", (56, 79)), ("L", (56, 76))], (56, 72), (0, -1), colour, angle))
            out.append(car_shape(at_arm((56, 90), user.start), angle, colour, user.id))
    return "".join(out)


# ---- The situations -------------------------------------------------------------------------------------------------

S = Situation
SITUATION_DATA = [
    S("sit-priorite-droite", "Carrefour sans panneau : deux voitures", "تقاطع بدون إشارة: سيارتان",
      [car("A", "south", "straight"), car("B", "east", "straight")], "B>A",
      ("Je suis la voiture A. Aucun panneau à ce carrefour. Qui passe en premier ?", "أنا السيارة A. لا توجد أي إشارة في هذا التقاطع. من يمر أولا؟"),
      [("B, qui arrive à ma droite", "B، القادمة من يميني", "B>A"), ("Moi, A, car je vais tout droit", "أنا A، لأنني أسير مباشرة", "A>B"),
       ("Le premier arrivé au carrefour", "من يصل أولا إلى التقاطع", None)],
      ("Sans panneau ni feu, la priorité est à droite : je laisse passer B, qui vient de ma droite.",
       "في غياب الإشارات والأضواء، الأولوية لليمين: أترك المرور لـ B القادمة من يميني."), qid="q.sit-right"),
    S("sit-stop", "Carrefour : STOP pour B", "تقاطع: إشارة قف لـ B",
      [car("A", "south", "straight"), car("B", "east", "straight")], "A>B",
      ("Je suis la voiture A. B a un panneau STOP. Qui passe en premier ?", "أنا السيارة A. لدى B إشارة قف. من يمر أولا؟"),
      [("B, car elle vient de ma droite", "B، لأنها قادمة من يميني", "B>A"),
       ("Moi, A : B doit s’arrêter et me laisser passer", "أنا A: يجب على B التوقف وترك المرور لي", "A>B"),
       ("Celui qui klaxonne le premier", "من يستعمل المنبه أولا", None)],
      ("Le STOP impose à B de s’arrêter et de céder le passage : il annule la priorité à droite. Je passe, en restant attentif.",
       "إشارة قف تفرض على B التوقف وترك المرور، فهي تلغي الأولوية لليمين. أمر مع البقاء منتبها."),
      controls={"east": "stop"}, qid="q.sit-stop"),
    S("sit-cedez-gauche", "Carrefour : « Cédez le passage » pour A, B à sa gauche", "تقاطع: «ترك الأولوية» لـ A، وB على يساره",
      [car("A", "south", "straight"), car("B", "west", "straight")], "B>A",
      ("Je suis la voiture A, devant un panneau « Cédez le passage ». B arrive à ma gauche. Je dois :",
       "أنا السيارة A أمام إشارة «ترك الأولوية». تأتي B من يساري. يجب علي:"),
      [("Passer, car B vient de ma gauche", "المرور، لأن B قادمة من يساري", "A>B"), ("Laisser passer B", "ترك المرور لـ B", "B>A"),
       ("M’arrêter même si personne ne vient", "التوقف حتى لو لم يأت أحد", None)],
      ("Avec « Cédez le passage », je laisse passer les véhicules de la route que je traverse, qu’ils viennent de droite ou de gauche. Je ne m’arrête que si c’est nécessaire.",
       "مع «ترك الأولوية» أترك المرور لمركبات الطريق الذي أقطعه، سواء جاءت من اليمين أو من اليسار، ولا أتوقف إلا عند الضرورة."),
      controls={"south": "cedez"}, qid="q.sit-yield-left"),
    S("sit-trois-voitures", "Carrefour sans panneau : trois voitures", "تقاطع بدون إشارة: ثلاث سيارات",
      [car("A", "south", "straight"), car("B", "east", "straight"), car("C", "north", "straight")], "C>B>A",
      ("Trois voitures, aucun panneau. Dans quel ordre passent-elles ?", "ثلاث سيارات ولا توجد أي إشارة. بأي ترتيب تمر؟"),
      [("C, puis B, puis A", "C ثم B ثم A", "C>B>A"), ("A, puis B, puis C", "A ثم B ثم C", "A>B>C"), ("B, puis A, puis C", "B ثم A ثم C", "B>A>C")],
      ("Priorité à droite : C n’a personne à sa droite, elle passe la première. B laisse passer C, puis passe avant A, qui l’a à sa droite.",
       "الأولوية لليمين: لا أحد على يمين C فتمر أولا. B تترك المرور لـ C ثم تمر قبل A، لأن B على يمين A."), qid="q.sit-three-cars"),
    S("sit-tourner-gauche", "Carrefour : A tourne à gauche, B arrive en face", "تقاطع: A تنعطف يسارا وB تأتي من الأمام",
      [car("A", "south", "left"), car("B", "north", "straight")], "B>A",
      ("Je suis la voiture A et je tourne à gauche. B arrive en face et va tout droit. Qui passe en premier ?",
       "أنا السيارة A وأنعطف يسارا. تأتي B من الأمام وتسير مباشرة. من يمر أولا؟"),
      [("Moi, A, car j’ai mis mon clignotant", "أنا A، لأنني شغلت الإشارة الضوئية", "A>B"), ("B, qui va tout droit", "B التي تسير مباشرة", "B>A"),
       ("Le plus rapide des deux", "الأسرع بينهما", None)],
      ("Pour tourner à gauche, je coupe la route des véhicules d’en face : je les laisse passer, puis je tourne.",
       "عند الانعطاف يسارا أقطع طريق المركبات المقابلة: أتركها تمر ثم أنعطف."), qid="q.sit-left-turn"),
    S("sit-giratoire", "Giratoire : A entre, B circule sur l’anneau", "ملتقى دوراني: A تدخل وB تسير في الحلقة",
      [car("A", "south", "enter"), car("B", "south", "ring")], "B>A",
      ("Je suis la voiture A et j’entre dans le giratoire. B y circule déjà. Qui passe en premier ?",
       "أنا السيارة A وأدخل الملتقى الدوراني. B تسير فيه من قبل. من يمر أولا؟"),
      [("Moi, A, car B est à ma gauche", "أنا A، لأن B على يساري", "A>B"), ("B, qui est déjà sur l’anneau", "B الموجودة في الحلقة", "B>A"),
       ("Celui qui va le plus loin", "من يذهب أبعد", None)],
      ("Le panneau « Cédez le passage » à l’entrée donne la priorité à ceux qui tournent déjà dans le giratoire. J’attends que B soit passée.",
       "إشارة «ترك الأولوية» عند المدخل تعطي الأولوية لمن يدور في الملتقى. أنتظر حتى تمر B."),
      controls={"south": "cedez"}, roundabout=True, qid="q.sit-roundabout"),
    S("sit-urgence", "Carrefour : B est une ambulance en intervention", "تقاطع: B سيارة إسعاف في مهمة",
      [car("A", "south", "straight"), ambulance("B", "west", "straight")], "B>A",
      ("Je suis la voiture A. B est une ambulance, sirène et gyrophare allumés, qui arrive à ma gauche. Je dois :",
       "أنا السيارة A. B سيارة إسعاف بصفارتها وأضوائها الدوارة، تأتي من يساري. يجب علي:"),
      [("Passer, car elle vient de ma gauche", "المرور، لأنها قادمة من يساري", "A>B"), ("La laisser passer", "تركها تمر", "B>A"),
       ("Accélérer pour dégager le carrefour avant elle", "زيادة السرعة لإخلاء التقاطع قبلها", None)],
      ("Un véhicule prioritaire en intervention passe avant tout le monde, d’où qu’il vienne. Je le laisse passer sans créer de danger.",
       "المركبة ذات الأولوية في مهمة تمر قبل الجميع من أي جهة جاءت. أتركها تمر دون إحداث خطر."), qid="q.sit-emergency"),
    S("sit-pieton", "Carrefour : A tourne à droite, un piéton traverse", "تقاطع: A تنعطف يمينا وراجل يعبر",
      [car("A", "south", "right"), walker("P", "east")], "P>A",
      ("Je suis la voiture A et je tourne à droite. Un piéton traverse la rue où je m’engage. Je dois :",
       "أنا السيارة A وأنعطف يمينا. راجل يعبر الشارع الذي أدخله. يجب علي:"),
      [("Passer avant lui, car j’ai mis mon clignotant", "المرور قبله، لأنني شغلت الإشارة الضوئية", "A>P"),
       ("Klaxonner pour qu’il se presse", "استعمال المنبه ليسرع", None), ("M’arrêter et le laisser traverser", "التوقف وتركه يعبر", "P>A")],
      ("En tournant, je cède le passage au piéton qui traverse la chaussée où je m’engage, a fortiori sur un passage pour piétons.",
       "عند الانعطاف أترك المرور للراجل الذي يعبر الطريق الذي أدخله، خاصة في ممر الراجلين."), qid="q.sit-pedestrian"),
    # Lot 2 of the situations
    S("sit-te-sans-panneau", "Intersection en T sans panneau", "تقاطع على شكل T بدون إشارة",
      [car("A", "south", "straight"), car("B", "east", "left")], "B>A",
      ("Je suis la voiture A et je continue tout droit. B sort de la route de droite. Aucun panneau. Qui passe en premier ?",
       "أنا السيارة A وأواصل مباشرة. تخرج B من الطريق الذي على يميني. لا توجد أي إشارة. من يمر أولا؟"),
      [("B, qui vient de ma droite", "B، القادمة من يميني", "B>A"), ("Moi, A, car la route continue tout droit", "أنا A، لأن الطريق يستمر مباشرة", "A>B"),
       ("Celui qui roule le plus vite", "من يسير أسرع", None)],
      ("Sans panneau, la priorité à droite vaut aussi en T : la route qui continue n’est pas prioritaire pour autant.",
       "في غياب الإشارات تطبق الأولوية لليمين في التقاطع على شكل T أيضا: الطريق المستمر ليس ذا أولوية لهذا السبب."),
      arms=("north", "east", "south")),
    S("sit-route-prioritaire", "Route prioritaire : « Cédez le passage » pour B", "طريق ذو أولوية: «ترك الأولوية» لـ B",
      [car("A", "south", "straight"), car("B", "east", "straight")], "A>B",
      ("Je suis la voiture A, sur une route prioritaire. B arrive à ma droite, devant un « Cédez le passage ». Qui passe en premier ?",
       "أنا السيارة A على طريق ذي أولوية. تأتي B من يميني أمام إشارة «ترك الأولوية». من يمر أولا؟"),
      [("B, qui vient de ma droite", "B، القادمة من يميني", "B>A"), ("Moi, A, car je suis sur la route prioritaire", "أنا A، لأنني على الطريق ذي الأولوية", "A>B"),
       ("Nous passons en même temps", "نمر في نفس الوقت", "A+B")],
      ("Sur la route prioritaire, la priorité à droite ne joue pas : B me cède le passage. Je reste prêt à freiner s’il ne le fait pas.",
       "على الطريق ذي الأولوية لا تطبق الأولوية لليمين: تترك لي B المرور. وأبقى مستعدا للفرملة إن لم تفعل."),
      controls={"south": "prioritaire", "east": "cedez"}),
    S("sit-feu-vert-gauche", "Feux verts : A tourne à gauche, B arrive en face", "أضواء خضراء: A تنعطف يسارا وB تأتي من الأمام",
      [car("A", "south", "left"), car("B", "north", "straight")], "B>A",
      ("Le feu est vert pour A et pour B. A tourne à gauche, B va tout droit en face. Qui passe en premier ?",
       "الضوء أخضر لـ A ولـ B. تنعطف A يسارا وتسير B مباشرة من الأمام. من يمر أولا؟"),
      [("A, puisque son feu est vert", "A، لأن ضوءها أخضر", "A>B"), ("B, qui va tout droit", "B التي تسير مباشرة", "B>A"),
       ("Les deux en même temps", "الاثنتان في نفس الوقت", "A+B")],
      ("Même au feu vert, celui qui tourne à gauche laisse passer les véhicules d’en face.",
       "حتى عند الضوء الأخضر، من ينعطف يسارا يترك المرور للمركبات المقابلة."),
      controls={"south": "feu-vert", "north": "feu-vert"}),
    S("sit-feu-rouge-droite", "Feux : vert pour A, rouge pour B", "أضواء: أخضر لـ A وأحمر لـ B",
      [car("A", "south", "straight"), car("B", "east", "straight")], "A>B",
      ("Mon feu est vert. B, à ma droite, a le feu rouge. Qui passe en premier ?", "ضوئي أخضر. B على يميني وضوءها أحمر. من يمر أولا؟"),
      [("B, car elle vient de ma droite", "B، لأنها قادمة من يميني", "B>A"), ("Moi, A : le feu rouge arrête B", "أنا A: الضوء الأحمر يوقف B", "A>B"),
       ("Celui qui est arrivé le premier", "من وصل أولا", None)],
      ("Les feux passent avant la priorité à droite : B s’arrête au rouge, je passe au vert.",
       "الأضواء مقدمة على الأولوية لليمين: تتوقف B عند الأحمر وأمر أنا عند الأخضر."),
      controls={"south": "feu-vert", "east": "feu-rouge"}),
    S("sit-pieton-gauche", "Feu vert : A tourne à gauche, un piéton traverse", "ضوء أخضر: A تنعطف يسارا وراجل يعبر",
      [car("A", "south", "left"), walker("P", "west")], "P>A",
      ("Mon feu est vert et je tourne à gauche. Un piéton traverse la rue où je vais. Je dois :",
       "ضوئي أخضر وأنعطف يسارا. راجل يعبر الشارع الذي أتجه إليه. يجب علي:"),
      [("Passer, puisque mon feu est vert", "المرور، لأن ضوئي أخضر", "A>P"), ("Le laisser finir de traverser", "تركه يكمل العبور", "P>A"),
       ("Klaxonner pour qu’il se dépêche", "استعمال المنبه ليسرع", None)],
      ("Quand mon feu est vert, les piétons de la rue où je tourne peuvent avoir le leur aussi : je les laisse traverser avant de m’engager.",
       "عندما يكون ضوئي أخضر قد يكون ضوء الراجلين في الشارع الذي أنعطف إليه أخضر أيضا: أتركهم يعبرون قبل أن أدخل."),
      controls={"south": "feu-vert"}),
    S("sit-droite-gauche", "A tourne à droite, B tourne à gauche vers la même rue", "A تنعطف يمينا وB تنعطف يسارا إلى نفس الشارع",
      [car("A", "south", "right"), car("B", "north", "left")], "A>B",
      ("Je tourne à droite. B, en face, tourne à gauche dans la même rue. Qui passe en premier ?",
       "أنعطف يمينا. B من الأمام تنعطف يسارا إلى نفس الشارع. من يمر أولا؟"),
      [("Moi, A, qui tourne à droite", "أنا A التي تنعطف يمينا", "A>B"), ("B, qui était là avant moi", "B التي وصلت قبلي", "B>A"),
       ("Les deux en même temps", "الاثنتان في نفس الوقت", "A+B")],
      ("Celui qui tourne à gauche laisse passer les véhicules d’en face, même ceux qui tournent à droite.",
       "من ينعطف يسارا يترك المرور للمركبات المقابلة، حتى تلك التي تنعطف يمينا.")),
    S("sit-stop-deux", "STOP pour A, une voiture de chaque côté", "قف لـ A وسيارة من كل جهة",
      [car("A", "south", "straight"), car("B", "west", "straight"), car("C", "east", "straight")], "B+C>A",
      ("Je suis A, au STOP. B arrive de gauche, C de droite, toutes deux tout droit. Dans quel ordre passe-t-on ?",
       "أنا A عند إشارة قف. تأتي B من اليسار وC من اليمين، وكلتاهما تسير مباشرة. بأي ترتيب نمر؟"),
      [("B et C ensemble, puis moi", "B وC معا ثم أنا", "B+C>A"), ("C, puis moi, puis B", "C ثم أنا ثم B", "C>A>B"),
       ("Moi, puis B et C", "أنا ثم B وC", "A>B+C")],
      ("Au STOP, je laisse passer tous ceux de la route que je coupe, de droite comme de gauche. B et C ne se gênent pas.",
       "عند إشارة قف أترك المرور لكل من على الطريق الذي أقطعه، من اليمين ومن اليسار. وB وC لا تعيق إحداهما الأخرى."),
      controls={"south": "stop"}),
    S("sit-urgence-feu-rouge", "Ambulance au feu rouge", "سيارة إسعاف عند الضوء الأحمر",
      [car("A", "south", "straight"), ambulance("B", "east", "straight")], "B>A",
      ("Mon feu est vert. B, une ambulance en intervention, arrive à droite, à son feu rouge. Je dois :",
       "ضوئي أخضر. B سيارة إسعاف في مهمة تأتي من اليمين وضوءها أحمر. يجب علي:"),
      [("Passer, puisque mon feu est vert", "المرور، لأن ضوئي أخضر", "A>B"), ("La laisser passer", "تركها تمر", "B>A"),
       ("Klaxonner pour la prévenir", "استعمال المنبه لتنبيهها", None)],
      ("Un véhicule prioritaire en intervention peut franchir un feu rouge : même au vert, je le laisse passer.",
       "يمكن للمركبة ذات الأولوية في مهمة تجاوز الضوء الأحمر: حتى عند الأخضر أتركها تمر."),
      controls={"south": "feu-vert", "east": "feu-rouge"}),
]

# What build.py draws: (slug, French, Arabic, drawing), like the signs.
SITUATIONS = [(s.slug, s.fr, s.ar, s.drawing()) for s in SITUATION_DATA]

if __name__ == "__main__":
    write_sheet(sys.argv[1], "Situations.dc.html", [("situation", "PRIORITÉS AUX CARREFOURS", "الأولوية في التقاطعات",
                "Vus de dessus : A vient toujours du bas. Qui passe en premier ?", SITUATIONS)],
                "Situations · priorités", "PRIORITÉS AUX CARREFOURS", "الأولوية في التقاطعات",
                "situations vues de dessus, chacune avec sa question « qui passe en premier ? ».", 1900)
