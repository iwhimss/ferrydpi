"""python tools/lucide2xaml.py <svg-dir> <out.xaml> name=key ...  (spec list: tools/icons.txt)
Converts Lucide SVG files (path/circle/rect/line/polyline/polygon/ellipse) into one WPF
ResourceDictionary of Geometry resources (stroke-only icons on a 24x24 grid)."""
import pathlib, re, sys
import xml.etree.ElementTree as ET

def f(v): return float(v)
def n(x): return ("%.3f" % x).rstrip("0").rstrip(".")

def rect(a):
    x, y, w, h = f(a.get("x", 0)), f(a.get("y", 0)), f(a["width"]), f(a["height"])
    r = f(a.get("rx", a.get("ry", 0)))
    if r == 0:
        return f"M{n(x)},{n(y)} H{n(x+w)} V{n(y+h)} H{n(x)} Z"
    return (f"M{n(x+r)},{n(y)} H{n(x+w-r)} A{n(r)},{n(r)} 0 0 1 {n(x+w)},{n(y+r)} V{n(y+h-r)} "
            f"A{n(r)},{n(r)} 0 0 1 {n(x+w-r)},{n(y+h)} H{n(x+r)} A{n(r)},{n(r)} 0 0 1 {n(x)},{n(y+h-r)} "
            f"V{n(y+r)} A{n(r)},{n(r)} 0 0 1 {n(x+r)},{n(y)} Z")

def ellipse(cx, cy, rx, ry):
    return (f"M{n(cx-rx)},{n(cy)} A{n(rx)},{n(ry)} 0 1 0 {n(cx+rx)},{n(cy)} "
            f"A{n(rx)},{n(ry)} 0 1 0 {n(cx-rx)},{n(cy)} Z")

NUM = r"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?"

def absolute_start(d):
    """A leading 'm' is absolute in its own SVG element but would become relative once
    concatenated. Rewrite 'm x y rest' as 'M x y l rest' (implicit pairs stay relative)."""
    d = d.strip()
    m = re.match(rf"m\s*({NUM})[\s,]*({NUM})(.*)", d, re.S)
    if not m:
        return d
    rest = m.group(3).strip()
    if rest and (rest[0].isdigit() or rest[0] in "-+.,"):
        rest = "l" + rest.lstrip(",")
    return f"M{m.group(1)} {m.group(2)} {rest}".strip()

def convert(svg):
    parts = []
    for el in ET.parse(svg).getroot().iter():
        tag = el.tag.split("}")[-1]
        a = el.attrib
        if tag == "path":
            parts.append(absolute_start(a["d"]))
        elif tag == "circle":
            parts.append(ellipse(f(a["cx"]), f(a["cy"]), f(a["r"]), f(a["r"])))
        elif tag == "ellipse":
            parts.append(ellipse(f(a["cx"]), f(a["cy"]), f(a["rx"]), f(a["ry"])))
        elif tag == "rect":
            parts.append(rect(a))
        elif tag == "line":
            parts.append(f"M{a['x1']},{a['y1']} L{a['x2']},{a['y2']}")
        elif tag in ("polyline", "polygon"):
            pts = re.split(r"[\s,]+", a["points"].strip())
            pairs = [f"{pts[i]},{pts[i+1]}" for i in range(0, len(pts), 2)]
            parts.append("M" + " L".join(pairs) + (" Z" if tag == "polygon" else ""))
    # WPF path mini-language needs F0 first only when fill rule matters; icons are stroked.
    return " ".join(p.strip() for p in parts)

src, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
lines = ['<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"',
         '                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">',
         '  <!-- Lucide icons (ISC, https://lucide.dev), 24x24 stroke geometry. Generated; do not edit by hand. -->']
for spec in sys.argv[3:]:
    name, key = spec.split("=")
    lines.append(f'  <Geometry x:Key="Icon.{key}">{convert(src / (name + ".svg"))}</Geometry>')
lines.append("</ResourceDictionary>")
out.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")
print(len(sys.argv) - 3, "icons")
