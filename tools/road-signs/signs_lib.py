"""Draws batch 1 of the road signs (viewBox 0 0 100 100) and writes the canvas sheet plus one SVG per sign."""
import math, os, sys

RED, BLUE, INK, YELLOW, GREEN, AMBER = "#C8102E", "#0B4EA2", "#111827", "#F2B705", "#15803D", "#F2B705"

def f(v):
    return ("%.1f" % v).rstrip("0").rstrip(".")

def arrow(x1, y1, x2, y2, color, width, head=13, spread=10):
    """A straight shaft from (x1,y1) ending in a filled head whose tip is (x2,y2)."""
    dx, dy = x2 - x1, y2 - y1
    length = math.hypot(dx, dy)
    ux, uy = dx / length, dy / length
    nx, ny = -uy, ux
    bx, by = x2 - ux * head, y2 - uy * head
    shaft = f'<path d="M{f(x1)} {f(y1)} L{f(bx + ux)} {f(by + uy)}" stroke="{color}" stroke-width="{width}" fill="none"/>'
    tip = f'<path d="M{f(x2)} {f(y2)} L{f(bx + nx * spread)} {f(by + ny * spread)} L{f(bx - nx * spread)} {f(by - ny * spread)}Z" fill="{color}"/>'
    return shaft + tip

def head(tipx, tipy, ux, uy, color, size=6, spread=5):
    bx, by = tipx - ux * size, tipy - uy * size
    nx, ny = -uy, ux
    return f'<path d="M{f(tipx)} {f(tipy)} L{f(bx + nx * spread)} {f(by + ny * spread)} L{f(bx - nx * spread)} {f(by - ny * spread)}Z" fill="{color}"/>'

def roundabout(cx, cy, r, color, width, size, spread):
    """Three curved arrows turning anticlockwise (traffic keeps right), each ending in a head on the circle."""
    out = []
    for k in range(3):
        a0 = math.radians(-60 + 120 * k)
        a1 = a0 - math.radians(78)
        x0, y0 = cx + r * math.cos(a0), cy + r * math.sin(a0)
        x1, y1 = cx + r * math.cos(a1), cy + r * math.sin(a1)
        out.append(f'<path d="M{f(x0)} {f(y0)} A{f(r)} {f(r)} 0 0 0 {f(x1)} {f(y1)}" fill="none" stroke="{color}" stroke-width="{width}"/>')
        ux, uy = math.sin(a1), -math.cos(a1)
        out.append(head(x1 + ux * size * 0.8, y1 + uy * size * 0.8, ux, uy, color, size, spread))
    return "".join(out)

# Sign plates
def warning(inner):
    return (f'<path d="M50 7L95 87H5Z" fill="{RED}" stroke="{RED}" stroke-width="6" stroke-linejoin="round"/>'
            f'<path d="M50 22L82 79H18Z" fill="#fff"/>' + inner)

def prohibition(inner, bar=False):
    s = f'<circle cx="50" cy="50" r="46" fill="{RED}"/><circle cx="50" cy="50" r="36" fill="#fff"/>' + inner
    if bar:
        s += f'<path d="M24.5 24.5L75.5 75.5" stroke="{RED}" stroke-width="8"/>'
    return s

def mandatory(inner):
    return f'<circle cx="50" cy="50" r="46" fill="{BLUE}"/>' + inner

def information(inner):
    return (f'<rect x="4" y="4" width="92" height="92" rx="8" fill="{BLUE}"/>'
            f'<rect x="9" y="9" width="82" height="82" rx="5" fill="none" stroke="#fff" stroke-width="2"/>' + inner)

def pedestrian(dx=0, dy=0, scale=1.0, color=INK):
    def p(x, y):
        return f(50 + (x - 50) * scale + dx) + " " + f(58 + (y - 58) * scale + dy)
    w = f(5 * scale)
    hx, hy = p(53, 42).split()
    return (f'<circle cx="{hx}" cy="{hy}" r="{f(4.5 * scale)}" fill="{color}"/>'
            f'<path d="M{p(52, 49)} L{p(48, 62)} M{p(48, 62)} L{p(42, 75)} M{p(48, 62)} L{p(55, 75)} M{p(51, 52)} L{p(43, 58)} M{p(51, 52)} L{p(58, 58)}" '
            f'stroke="{color}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round" fill="none"/>')

def car(x, color):
    return (f'<path d="M{f(x + 3)} 50L{f(x + 6)} 41H{f(x + 14)}L{f(x + 17)} 50Z" fill="{color}"/>'
            f'<rect x="{f(x)}" y="49" width="20" height="14" rx="3" fill="{color}"/>'
            f'<rect x="{f(x + 2)}" y="62" width="4" height="6" rx="1" fill="{color}"/><rect x="{f(x + 14)}" y="62" width="4" height="6" rx="1" fill="{color}"/>'
            f'<rect x="{f(x + 3)}" y="53" width="4" height="3" rx="1" fill="#fff"/><rect x="{f(x + 13)}" y="53" width="4" height="3" rx="1" fill="#fff"/>')

def end_of_restrictions():
    out = [f'<circle cx="50" cy="50" r="46" fill="#fff" stroke="{INK}" stroke-width="1.5"/>']
    for d in (-9, -4.5, 0, 4.5, 9):
        L = math.sqrt(43 ** 2 - d ** 2)
        nx, ny = d / math.sqrt(2), d / math.sqrt(2)
        tx, ty = -1 / math.sqrt(2), 1 / math.sqrt(2)
        out.append(f'<path d="M{f(50 + nx - tx * L)} {f(50 + ny - ty * L)}L{f(50 + nx + tx * L)} {f(50 + ny + ty * L)}" stroke="{INK}" stroke-width="1.6"/>')
    return "".join(out)

TXT = 'font-family="Overpass,Arial,sans-serif" font-weight="900" text-anchor="middle"'

def svg(body, size, label):
    return f'<svg role="img" aria-label="{label}" width="{size}" height="{size}" viewBox="0 0 100 100">{body}</svg>'

def write_sheet(out_dir, file_name, SECTIONS, page_title, title_upper, sheet_title_ar, subtitle, height):
    os.makedirs(os.path.join(out_dir, "svg"), exist_ok=True)
    count = 0
    sections_html = []
    from algerian_names import NAMES, SECTION_NAMES
    for key, title, title_ar, hint, signs in SECTIONS:
        title_ar = SECTION_NAMES.get(key, title_ar)
        cards = []
        for slug, fr, ar, body in signs:
            ar = NAMES.get(slug, ar)
            count += 1
            with open(os.path.join(out_dir, "svg", slug + ".svg"), "w", encoding="utf-8") as handle:
                handle.write(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">{body}</svg>\n')
            cards.append(
                '<figure style="margin: 0; background: #fff; border: 1px solid #E2E8F0; border-radius: 12px; padding: 16px 12px 14px; display: flex; flex-direction: column; align-items: center; gap: 10px">'
                f'{svg(body, 128, fr)}'
                '<figcaption style="text-align: center; display: flex; flex-direction: column; gap: 3px">'
                f'<span style="font-size: 14px; font-weight: 800; line-height: 1.25">{fr}</span>'
                f'<span class="ar" dir="rtl" lang="ar" style="font-size: 13px; line-height: 1.5; color: #374151">{ar}</span>'
                '</figcaption></figure>')
        sections_html.append(
            f'<section aria-label="{title}" style="display: flex; flex-direction: column; gap: 14px">'
            '<div style="display: flex; flex-wrap: wrap; align-items: baseline; gap: 6px 14px; border-bottom: 3px solid #111827; padding-bottom: 8px">'
            f'<h2 style="margin: 0; font-size: 18px; font-weight: 900; letter-spacing: .08em">{title}</h2>'
            f'<span class="ar" lang="ar" style="font-size: 16px; font-weight: 700; color: #374151">{title_ar}</span>'
            f'<span style="margin-left: auto; font-size: 13px; color: #4B5563">{hint} · {len(signs)} panneaux</span></div>'
            '<div style="display: grid; grid-template-columns: repeat(6, 1fr); gap: 16px">' + "".join(cards) + '</div></section>')

    page = f'''<!doctype html>
    <html lang="fr">
    <head>
    <meta charset="utf-8">
    <title>{page_title}</title>
    <script src="./support.js"></script>
    </head>
    <body>
    <x-dc>
    <helmet>
    <link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Overpass:wght@400;600;700;800;900&amp;family=Noto+Kufi+Arabic:wght@500;700&amp;display=swap">
    <style>
    body{{margin:0;font-family:Overpass,"Segoe UI",system-ui,sans-serif;color:#111827;background:#F4F6F9}}
    .ar{{font-family:"Noto Kufi Arabic",Overpass,sans-serif}}
    </style>
    </helmet>
    <div style="width: 1440px; min-height: {height}px; box-sizing: border-box; padding: 40px; display: flex; flex-direction: column; gap: 32px; background: #F4F6F9">
    <section aria-label="{page_title}" style="background: #0B4EA2; border-radius: 12px; padding: 5px">
    <div style="border: 3px solid #fff; border-radius: 8px; padding: 16px 22px; display: flex; flex-wrap: wrap; align-items: center; gap: 12px 24px; color: #fff">
    <div style="flex: 1 1 520px">
    <div class="ar" style="font-size: 15px; font-weight: 700; color: #DCE7F5">{sheet_title_ar}</div>
    <h1 style="margin: 2px 0 0; font-size: 32px; font-weight: 900; letter-spacing: .01em">{title_upper}</h1>
    <div style="font-size: 14px; color: #DCE7F5; margin-top: 4px">{count} {subtitle}</div>
    </div>
    <div style="flex: 0 1 440px; background: #fff; color: #111827; border-radius: 8px; padding: 12px 14px; font-size: 13px; line-height: 1.45"><b>À faire vérifier par un moniteur</b> : formes, couleurs, sens des flèches et noms arabes, d’après le code de la route en vigueur (loi 26-09 de 2026) et l’arrêté sur la signalisation.</div>
    </div>
    </section>
    {"".join(sections_html)}
    </div>
    </x-dc>
    <script type="text/x-dc" data-dc-script data-props='{{"$preview":{{"width":1440,"height":{height}}}}}'>
    class Component extends DCLogic {{
      renderVals() {{
        return {{}};
      }}
    }}
    </script>
    </body>
    </html>
    '''
    page = "\n".join(line[4:] if line.startswith("    ") else line for line in page.split("\n"))
    with open(os.path.join(out_dir, file_name), "w", encoding="utf-8") as handle:
        handle.write(page)
    print(count, "signs")


