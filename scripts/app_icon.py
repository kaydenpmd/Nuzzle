"""What the icon scripts of Ammy, Albums and Nuzzle share. The three apps have the same file, so change it in all of them. Needs Pillow.

An app's icon is an Icon Composer document, a folder with icon.json and one SVG for each shape. iOS 26 and later draw the shapes as Liquid Glass, and Xcode draws the pictures for older versions from the same document. The research behind it is in the design library, apple/ios-app-icons/NOTES.md."""
import json
import math
from pathlib import Path
from PIL import Image, ImageCms, ImageDraw

S = 1024


def bezier(p0, p1, p2, p3, n=48):
    pts = []
    for i in range(n + 1):
        t = i / n
        mt = 1 - t
        pts.append(tuple(mt**3 * p0[k] + 3 * mt**2 * t * p1[k] + 3 * mt * t**2 * p2[k] + t**3 * p3[k] for k in range(2)))
    return pts


def squircle_corner(R, smoothing, budget):
    """Figma's corner smoothing, as figma-squircle implements it (after Figma's "Desperately seeking squircles"): one corner, from the top edge to the right edge, in coordinates relative to the corner point (x left is negative)."""
    p = (1 + smoothing) * R
    if p > budget:
        smoothing = min(smoothing, budget / R - 1)
        p = min(p, budget)
    arc_measure = 90 * (1 - smoothing)
    arc_len = math.sin(math.radians(arc_measure / 2)) * R * math.sqrt(2)
    alpha = (90 - arc_measure) / 2
    p3p4 = R * math.tan(math.radians(alpha / 2))
    beta = 45 * smoothing
    c = p3p4 * math.cos(math.radians(beta))
    d = c * math.tan(math.radians(beta))
    b = (p - arc_len - c - d) / 3
    a = 2 * b
    pts = bezier((-p, 0), (-p + a, 0), (-p + a + b, 0), (-p + a + b + c, d))
    cx, cy = -R, R
    t0, t1 = -45 - arc_measure / 2, -45 + arc_measure / 2
    for i in range(1, 48):
        t = math.radians(t0 + (t1 - t0) * i / 48)
        pts.append((cx + R * math.cos(t), cy + R * math.sin(t)))
    q0 = (-p + a + b + c + arc_len, d + arc_len)
    pts += bezier(q0, (q0[0] + d, q0[1] + c), (q0[0] + d, q0[1] + b + c), (q0[0] + d, q0[1] + a + b + c))
    return pts


def squircle(x0, y0, x1, y1, R, smoothing=0.6):
    """The outline of a tile, clockwise from the top edge's right end."""
    corner = squircle_corner(R, smoothing, min(x1 - x0, y1 - y0) / 2)
    pts = [(x1 + u, y0 + v) for u, v in corner]          # top right
    pts += [(x1 - v, y1 + u) for u, v in corner]         # bottom right
    pts += [(x0 - u, y1 - v) for u, v in corner]         # bottom left
    pts += [(x0 + v, y0 - u) for u, v in corner]         # top left
    return pts


def color(rgb):
    return "srgb:" + ",".join(f"{c / 255:.5f}" for c in rgb) + ",1.00000"


def shape(name, points, light, dark, mono=None, side=S):
    """One closed outline in the icon's 1024 units, with its color in the light and the dark icon. mono is its color in Clear and Tinted, where Apple asks for a white main part, and the dark icon's color without it. side is the width of its picture, for a shape that goes on past the icon's edge."""
    corner = (S - side) / 2
    path = "M" + "L".join(f"{x:.2f} {y:.2f}" for x, y in points) + "Z"
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{side}" height="{side}" viewBox="{corner:g} {corner:g} {side} {side}"><path d="{path}" fill="#000000"/></svg>\n'
    fills = [{"value": {"solid": color(light)}}, {"appearance": "dark", "value": {"solid": color(dark)}}, {"appearance": "tinted", "value": {"solid": color(mono or dark)}}]
    return svg, {"fill-specializations": fills, "image-name": name + ".svg", "name": name}


def write_document(folder, background, groups):
    """background is one of Icon Composer's own, or a (top, bottom) gradient. The dark icon has the system's dark background. groups has a name and its shapes for each part of the icon that casts one shadow.

    The translucency is off, because at Icon Composer's usual 0.5 a black shape fades to gray and a white one takes the background's color. iOS still adds the light edge and the shadow."""
    assets = Path(folder) / "Assets"
    assets.mkdir(parents=True, exist_ok=True)
    for old in assets.glob("*.svg"):
        old.unlink()
    parts = []
    for name, shapes in groups:
        for svg, layer in shapes:
            (assets / layer["image-name"]).write_text(svg, encoding="utf-8", newline="\n")
        parts.append({"layers": [layer for _, layer in shapes], "name": name, "shadow": {"kind": "neutral", "opacity": 0.5}, "translucency": {"enabled": False, "value": 0.5}})
    if not isinstance(background, str):
        background = {"linear-gradient": [color(end) for end in background]}
    document = {"fill-specializations": [{"value": background}, {"appearance": "dark", "value": "system-dark"}], "groups": parts, "supported-platforms": {"squares": "shared"}}
    (assets.parent / "icon.json").write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8", newline="\n")


def gradient(background, w):
    """A square w px wide, from the first color of background at the top to the second at the bottom."""
    top, bottom = background
    img = Image.new("RGB", (w, w))
    d = ImageDraw.Draw(img)
    for y in range(w):
        d.line([(0, y), (w, y)], fill=tuple(round(a + (b - a) * y / (w - 1)) for a, b in zip(top, bottom)))
    return img


def save_picture(img, out):
    """The light icon as one flat picture, for Kayden's Source. The profile says that its colors are sRGB, which is how iOS reads them."""
    img.resize((S, S), Image.LANCZOS).save(out, icc_profile=ImageCms.ImageCmsProfile(ImageCms.createProfile("sRGB")).tobytes())
