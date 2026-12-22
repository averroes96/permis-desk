import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from signs_lib import *

SECTIONS = [
    ("danger", "DANGER", "خطر", "Triangle à bord rouge : un danger à l’approche.", [
        ("virage-droite", "Virage à droite", "منعطف إلى اليمين", warning(f'<path d="M45 76V61Q45 49 59 47" stroke="{INK}" stroke-width="6" fill="none"/>')),
        ("virage-gauche", "Virage à gauche", "منعطف إلى اليسار", warning(f'<path d="M55 76V61Q55 49 41 47" stroke="{INK}" stroke-width="6" fill="none"/>')),
        ("virages", "Succession de virages, le premier à droite", "منعطفات متتالية، الأول إلى اليمين", warning(f'<path d="M45 77C45 66 57 66 56 56C55 47 44 49 46 40" stroke="{INK}" stroke-width="5.5" fill="none"/>')),
        ("ralentisseur", "Ralentisseur (dos-d’âne)", "مخفض السرعة", warning(f'<path d="M27 72H38Q50 52 62 72H73" stroke="{INK}" stroke-width="5" fill="none" stroke-linejoin="round"/>')),
        ("chaussee-retrecie", "Chaussée rétrécie", "ضيق الطريق", warning(f'<path d="M37 77V63L44 52V42M63 77V63L56 52V42" stroke="{INK}" stroke-width="5" fill="none"/>')),
        ("feux", "Feux tricolores", "إشارات ضوئية", warning(f'<rect x="43.5" y="40" width="13" height="37" rx="3" fill="{INK}"/><circle cx="50" cy="47" r="4" fill="{RED}"/><circle cx="50" cy="58.5" r="4" fill="{AMBER}"/><circle cx="50" cy="70" r="4" fill="{GREEN}"/>')),
        ("pietons-danger", "Passage pour piétons", "ممر الراجلين", warning(pedestrian(0, 2, 0.95))),
        ("autres-dangers", "Autres dangers", "أخطار أخرى", warning(f'<path d="M50 42V62" stroke="{INK}" stroke-width="7" stroke-linecap="round"/><circle cx="50" cy="71" r="4" fill="{INK}"/>')),
    ]),
    ("priorite", "INTERSECTIONS ET PRIORITÉS", "التقاطعات والأولوية", "Qui passe en premier au prochain carrefour.", [
        ("priorite-droite", "Intersection : priorité à droite", "تقاطع مع الأولوية لليمين", warning(f'<path d="M39 51L61 73M61 51L39 73" stroke="{INK}" stroke-width="6"/>')),
        ("route-non-prioritaire", "Intersection avec une route non prioritaire", "تقاطع مع طريق غير ذي أولوية", warning(f'<path d="M50 40V77" stroke="{INK}" stroke-width="8"/><path d="M38 59H62" stroke="{INK}" stroke-width="4"/>')),
        ("giratoire-danger", "Carrefour à sens giratoire", "ملتقى دوراني", warning(roundabout(50, 61, 12, INK, 4, 7, 5))),
        ("cedez", "Cédez le passage", "ترك الأولوية", f'<path d="M6 12H94L50 90Z" fill="{RED}" stroke="{RED}" stroke-width="4" stroke-linejoin="round"/><path d="M22 21H78L50 70Z" fill="#fff"/>'),
        ("stop", "Arrêt obligatoire (STOP)", "قف", f'<path d="M30 4H70L96 30V70L70 96H30L4 70V30Z" fill="{RED}"/><path d="M32 9H68L91 32V68L68 91H32L9 68V32Z" fill="none" stroke="#fff" stroke-width="3"/><text x="50" y="49" {TXT} font-size="24" fill="#fff">STOP</text><text x="50" y="72" text-anchor="middle" font-family="Noto Kufi Arabic,Arial,sans-serif" font-weight="700" font-size="17" fill="#fff">قف</text>'),
        ("route-prioritaire", "Route prioritaire", "طريق ذو أولوية", f'<path d="M50 4L96 50L50 96L4 50Z" fill="#fff" stroke="{INK}" stroke-width="1.5" stroke-linejoin="round"/><path d="M50 18L82 50L50 82L18 50Z" fill="{YELLOW}"/>'),
        ("fin-route-prioritaire", "Fin de route prioritaire", "نهاية الطريق ذي الأولوية", f'<path d="M50 4L96 50L50 96L4 50Z" fill="#fff" stroke="{INK}" stroke-width="1.5" stroke-linejoin="round"/><path d="M50 18L82 50L50 82L18 50Z" fill="{YELLOW}"/><path d="M27 27L73 73" stroke="{INK}" stroke-width="7"/>'),
    ]),
    ("interdiction", "INTERDICTIONS", "الممنوعات", "Disque à bord rouge : ce qui est interdit à partir du panneau.", [
        ("circulation-interdite", "Circulation interdite", "المرور ممنوع", prohibition("")),
        ("sens-interdit", "Sens interdit", "ممنوع الدخول", f'<circle cx="50" cy="50" r="46" fill="{RED}"/><circle cx="50" cy="50" r="43" fill="none" stroke="#fff" stroke-width="2"/><rect x="20" y="42" width="60" height="16" rx="2" fill="#fff"/>'),
        ("tourner-gauche-interdit", "Interdiction de tourner à gauche", "ممنوع الانعطاف إلى اليسار", prohibition(f'<path d="M58 74V52Q58 43 49 43H42" stroke="{INK}" stroke-width="7" fill="none"/><path d="M29 43L42 33V53Z" fill="{INK}"/>', bar=True)),
        ("tourner-droite-interdit", "Interdiction de tourner à droite", "ممنوع الانعطاف إلى اليمين", prohibition(f'<path d="M42 74V52Q42 43 51 43H58" stroke="{INK}" stroke-width="7" fill="none"/><path d="M71 43L58 33V53Z" fill="{INK}"/>', bar=True)),
        ("demi-tour-interdit", "Demi-tour interdit", "ممنوع الدوران إلى الخلف", prohibition(f'<path d="M60 75V47Q60 35 50 35Q40 35 40 47V54" stroke="{INK}" stroke-width="7" fill="none"/><path d="M31 53H49L40 66Z" fill="{INK}"/>', bar=True)),
        ("depassement-interdit", "Interdiction de dépasser", "ممنوع التجاوز", prohibition(car(26, RED) + car(54, INK))),
        ("vitesse-60", "Vitesse limitée à 60 km/h", "السرعة محدودة بـ 60 كلم/سا", prohibition(f'<text x="50" y="64" {TXT} font-size="40" fill="{INK}" letter-spacing="-1">60</text>')),
        ("klaxon-interdit", "Signaux sonores interdits", "ممنوع استعمال المنبه", prohibition(f'<rect x="31" y="45" width="8" height="10" rx="1" fill="{INK}"/><path d="M38 46L62 36V64L38 54Z" fill="{INK}"/>', bar=True)),
        ("stationnement-interdit", "Stationnement interdit", "الوقوف ممنوع", f'<circle cx="50" cy="50" r="46" fill="{RED}"/><circle cx="50" cy="50" r="37" fill="{BLUE}"/><path d="M22 22L78 78" stroke="{RED}" stroke-width="9"/>'),
        ("arret-stationnement-interdits", "Arrêt et stationnement interdits", "التوقف والوقوف ممنوعان", f'<circle cx="50" cy="50" r="46" fill="{RED}"/><circle cx="50" cy="50" r="37" fill="{BLUE}"/><path d="M22 22L78 78M78 22L22 78" stroke="{RED}" stroke-width="9"/>'),
        ("fin-interdictions", "Fin de toutes les interdictions", "نهاية جميع الممنوعات", end_of_restrictions()),
    ]),
    ("obligation", "OBLIGATIONS", "الإجبارية", "Disque bleu : ce que le conducteur doit faire.", [
        ("obligation-droite", "Obligation de tourner à droite", "إجبارية الانعطاف إلى اليمين", mandatory(f'<path d="M40 76V54Q40 44 50 44H58" stroke="#fff" stroke-width="9" fill="none"/><path d="M73 44L57 31V57Z" fill="#fff"/>')),
        ("obligation-gauche", "Obligation de tourner à gauche", "إجبارية الانعطاف إلى اليسار", mandatory(f'<path d="M60 76V54Q60 44 50 44H42" stroke="#fff" stroke-width="9" fill="none"/><path d="M27 44L43 31V57Z" fill="#fff"/>')),
        ("contournement-droite", "Contournement obligatoire par la droite", "المرور إجباريًا من اليمين", mandatory(arrow(30, 30, 72, 72, "#fff", 9, 17, 12))),
        ("tout-droit", "Direction obligatoire tout droit", "إجبارية السير إلى الأمام", mandatory(arrow(50, 80, 50, 18, "#fff", 9, 18, 14))),
        ("giratoire-obligatoire", "Sens giratoire obligatoire", "الاتجاه الدوراني إجباري", mandatory(roundabout(50, 50, 23, "#fff", 8, 13, 9.5))),
    ]),
    ("indication", "INDICATIONS", "الإرشادات", "Carré bleu : une information utile.", [
        ("sens-unique", "Sens unique", "اتجاه واحد", information(arrow(50, 82, 50, 18, "#fff", 12, 20, 17))),
        ("parking", "Parking", "موقف السيارات", information(f'<text x="50" y="73" {TXT} font-size="64" fill="#fff">P</text>')),
        ("impasse", "Impasse", "طريق مسدود", information(f'<rect x="43" y="34" width="14" height="50" fill="#fff"/><rect x="27" y="22" width="46" height="13" fill="{RED}"/>')),
        ("passage-pietons", "Passage pour piétons", "ممر الراجلين", information(f'<path d="M50 16L86 82H14Z" fill="#fff" stroke="#fff" stroke-width="3" stroke-linejoin="round"/>' + pedestrian(0, 6, 0.9))),
    ]),
]


if __name__ == "__main__":
    write_sheet(sys.argv[1], "Signs1.dc.html", SECTIONS, "Panneaux · lot 1", "PANNEAUX · LOT 1", "إشارات المرور · الدفعة الأولى", "panneaux courants, dessinés pour l’application : nets au projecteur comme à l’impression.", 2840)
