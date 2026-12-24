"""
Builds everything the road-sign drawings feed, from the batch files:

  src/AutoEcole.Desktop/Themes/RoadSigns.xaml      one vector DataTemplate per sign ("Sign.<slug>"), drawn by the app
  src/AutoEcole.Application/Code/road-signs.json   the catalogue: slug, family, names, what to do and, for some, what the shape means
  tools/road-signs/svg/<slug>.svg                  the same drawings as SVG, to review or print

Run from anywhere: python3 tools/road-signs/build.py
Junction situations (situations.py) are drawn the same way but are not signs: they go in the catalogue's "situations"
list with their junction (arms, signs and lights, road users) and their "who goes first?" question; the app works out
the right answer from the junction.
Add a batch: write batchN.py like the others, import it below, put its Arabic names in algerian_names.py and what
each sign asks of the driver in descriptions.py (and in SHAPES there, what its shape means if its family's does not fit).
"""
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOT = os.path.dirname(os.path.dirname(HERE))

import batch1  # noqa: E402
import batch2  # noqa: E402
import batch3  # noqa: E402
import batch4  # noqa: E402
import batch5  # noqa: E402
import batch6  # noqa: E402
import batch7  # noqa: E402
import batch8  # noqa: E402
import batch9  # noqa: E402
import batch10  # noqa: E402
import batch11  # noqa: E402
import batch12  # noqa: E402
import batch13  # noqa: E402
import batch14  # noqa: E402
import batch15  # noqa: E402
from situations import SITUATION_DATA, SITUATIONS  # noqa: E402
from algerian_names import NAMES  # noqa: E402
from descriptions import DESCRIPTIONS, SHAPES  # noqa: E402

BATCHES = [batch1, batch2, batch3, batch4, batch5, batch6, batch7, batch8, batch9, batch10, batch11, batch12, batch13, batch14, batch15]
CATALOGUE_VERSION = "2027.15"

# Where the text sits: a TextBlock's top is its baseline minus the font's ascent (hhea ascender / units per em).
LATIN_ASCENT = 1766 / 2000   # Overpass
ARABIC_ASCENT = 1282 / 1000  # Noto Kufi Arabic
SVG = "{http://www.w3.org/2000/svg}"


def num(value):
    return ("%.2f" % float(value)).rstrip("0").rstrip(".")


def esc(text):
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")


def paint(element, inherited_fill="#000"):
    """The fill and stroke attributes of a shape, as WPF writes them."""
    out = []
    fill = element.get("fill", inherited_fill)
    if fill != "none":
        out.append(f'Fill="{fill}"')
    stroke = element.get("stroke")
    if stroke and stroke != "none":
        out.append(f'Stroke="{stroke}" StrokeThickness="{num(element.get("stroke-width", "1"))}"')
        join = element.get("stroke-linejoin")
        if join:
            out.append(f'StrokeLineJoin="{join.capitalize()}"')
        cap = element.get("stroke-linecap")
        if cap:
            wpf = {"round": "Round", "square": "Square", "butt": "Flat"}[cap]
            out.append(f'StrokeStartLineCap="{wpf}" StrokeEndLineCap="{wpf}"' + (f' StrokeDashCap="{wpf}"' if element.get("stroke-dasharray") else ""))
        dashes = element.get("stroke-dasharray")
        if dashes:
            # WPF counts dashes in stroke widths, SVG in user units.
            width = float(element.get("stroke-width", "1"))
            out.append('StrokeDashArray="' + " ".join(num(float(v) / width) for v in re.split(r"[ ,]+", dashes.strip())) + '"')
    return " ".join(out)


def transforms(text):
    """SVG applies the last transform of the list first; a WPF TransformGroup applies its first child first."""
    items = re.findall(r"(translate|scale)\(([^)]*)\)", text)
    xaml = []
    for kind, args in reversed(items):
        values = [float(v) for v in re.split(r"[ ,]+", args.strip())]
        if kind == "translate":
            xaml.append(f'<TranslateTransform X="{num(values[0])}" Y="{num(values[1] if len(values) > 1 else 0)}" />')
        else:
            sy = values[1] if len(values) > 1 else values[0]
            xaml.append(f'<ScaleTransform ScaleX="{num(values[0])}" ScaleY="{num(sy)}" />')
    return "".join(xaml)


def element_xaml(element):
    tag = element.tag.replace(SVG, "")
    if element.get("transform") and tag != "g":
        raise ValueError(f"Only a <g> may carry a transform, not a <{tag}>: wrap it in a group.")
    if tag == "path":
        # F1: non-zero filling, as in SVG (WPF's path markup defaults to even-odd).
        return f'<Path Data="F1 {element.get("d")}" {paint(element)} />'
    if tag == "circle":
        cx, cy, r = (float(element.get(k)) for k in ("cx", "cy", "r"))
        return (f'<Path {paint(element)}><Path.Data><EllipseGeometry Center="{num(cx)},{num(cy)}" RadiusX="{num(r)}" RadiusY="{num(r)}" />'
                '</Path.Data></Path>')
    if tag == "ellipse":
        cx, cy, rx, ry = (float(element.get(k)) for k in ("cx", "cy", "rx", "ry"))
        return (f'<Path {paint(element)}><Path.Data><EllipseGeometry Center="{num(cx)},{num(cy)}" RadiusX="{num(rx)}" RadiusY="{num(ry)}" />'
                '</Path.Data></Path>')
    if tag == "rect":
        x, y, w, h = (float(element.get(k)) for k in ("x", "y", "width", "height"))
        rx = float(element.get("rx", "0"))
        return (f'<Path {paint(element)}><Path.Data><RectangleGeometry Rect="{num(x)},{num(y)},{num(w)},{num(h)}" RadiusX="{num(rx)}" RadiusY="{num(rx)}" />'
                '</Path.Data></Path>')
    if tag == "text":
        size = float(element.get("font-size"))
        arabic = "Kufi" in element.get("font-family", "")
        ascent = ARABIC_ASCENT if arabic else LATIN_ASCENT
        weight = {"900": "Black", "800": "ExtraBold", "700": "Bold"}.get(element.get("font-weight", "400"), "Normal")
        x, y = float(element.get("x")), float(element.get("y"))
        family = "Arabic" if arabic else "Latin"
        return (f'<TextBlock Canvas.Left="{num(x - 100)}" Canvas.Top="{num(y - ascent * size)}" Width="200" TextAlignment="Center" '
                f'FontFamily="{{x:Static local:SignFonts.{family}}}" FontSize="{num(size)}" FontWeight="{weight}" '
                f'Foreground="{element.get("fill", "#000")}" Text="{esc(element.text or "")}" />')
    if tag == "g":
        inner = "".join(element_xaml(child) for child in element)
        return f'<Canvas><Canvas.RenderTransform><TransformGroup>{transforms(element.get("transform", ""))}</TransformGroup></Canvas.RenderTransform>{inner}</Canvas>'
    raise ValueError("Unknown SVG element: " + tag)


def sign_xaml(slug, body):
    root = ET.fromstring(f'<svg xmlns="http://www.w3.org/2000/svg">{body}</svg>')
    shapes = "".join(element_xaml(child) for child in root)
    return (f'    <DataTemplate x:Key="Sign.{slug}">\n'
            f'        <Viewbox Stretch="Uniform" FlowDirection="LeftToRight"><Canvas Width="100" Height="100">{shapes}</Canvas></Viewbox>\n'
            f'    </DataTemplate>\n')


def main():
    signs = []
    for batch in BATCHES:
        for family, _title, _title_ar, _hint, items in batch.SECTIONS:
            for slug, fr, _ar, body in items:
                signs.append((slug, family, fr, NAMES[slug], body))

    slugs = [s[0] for s in signs]
    drawings = [(slug, body) for slug, _f, _fr, _ar, body in signs] + [(slug, body) for slug, _fr, _ar, body in SITUATIONS]
    every = [slug for slug, _body in drawings]
    duplicates = {s for s in every if every.count(s) > 1}
    if duplicates:
        raise SystemExit("Same slug twice (signs and situations share the drawings): " + ", ".join(sorted(duplicates)))
    duplicates = {s for s in slugs if slugs.count(s) > 1}
    if duplicates:
        raise SystemExit("Same slug twice: " + ", ".join(sorted(duplicates)))
    missing = [slug for slug in slugs if slug not in DESCRIPTIONS]
    if missing:
        raise SystemExit("No description in descriptions.py for: " + ", ".join(missing))
    unknown = sorted(set(DESCRIPTIONS) - set(slugs))
    if unknown:
        raise SystemExit("Description of a sign no batch draws: " + ", ".join(unknown))
    unknown = sorted(set(SHAPES) - set(slugs))
    if unknown:
        raise SystemExit("Shape text of a sign no batch draws: " + ", ".join(unknown))

    svg_dir = os.path.join(HERE, "svg")
    os.makedirs(svg_dir, exist_ok=True)
    for name in os.listdir(svg_dir):
        if name.endswith(".svg") and name[:-4] not in every:
            os.remove(os.path.join(svg_dir, name))
    for slug, body in drawings:
        with open(os.path.join(svg_dir, slug + ".svg"), "w", encoding="utf-8") as handle:
            handle.write(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">{body}</svg>\n')

    xaml = ('<!-- Generated by tools/road-signs/build.py from the batch files: do not edit by hand. -->\n'
            '<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"\n'
            '                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"\n'
            '                    xmlns:local="clr-namespace:AutoEcole.Desktop">\n'
            + "".join(sign_xaml(slug, body) for slug, body in drawings)
            + '</ResourceDictionary>\n')
    with open(os.path.join(ROOT, "src", "AutoEcole.Desktop", "Themes", "RoadSigns.xaml"), "w", encoding="utf-8") as handle:
        handle.write(xaml)

    catalogue = {
        "version": CATALOGUE_VERSION,
        "signs": [dict({"slug": slug, "family": family, "fr": fr, "ar": ar, "doFr": DESCRIPTIONS[slug][0], "doAr": DESCRIPTIONS[slug][1]},
                       **({"shapeFr": SHAPES[slug][0], "shapeAr": SHAPES[slug][1]} if slug in SHAPES else {}))
                  for slug, family, fr, ar, _body in signs],
        "situations": [situation.entry() for situation in SITUATION_DATA],
    }
    code_dir = os.path.join(ROOT, "src", "AutoEcole.Application", "Code")
    os.makedirs(code_dir, exist_ok=True)
    with open(os.path.join(code_dir, "road-signs.json"), "w", encoding="utf-8") as handle:
        json.dump(catalogue, handle, ensure_ascii=False, indent=2)
        handle.write("\n")

    print(f"{len(signs)} signs and {len(SITUATIONS)} situations: RoadSigns.xaml, road-signs.json, svg/")


if __name__ == "__main__":
    main()
