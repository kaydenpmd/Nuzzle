"""App icon: a solid shape in the lower-left corner with three ripples spreading from it toward the upper right. The owner drew the idea on Dec 11, 2026, and picked this version of it. White on a pink gradient, and pink on the system's own dark background for dark mode.

    python scripts/make_icon.py ios/App/Assets.xcassets/AppIcon.appiconset

writes AppIcon.png, AppIcon-Dark.png and AppIcon-Tinted.png. Needs Pillow. The other versions the owner saw, and the scripts that drew them, are in the design library, apple/ios-app-icons/nuzzle-icon-2026-12-11/."""
import math
import sys
from pathlib import Path
from PIL import Image, ImageDraw

S = 1024
SS = 4  # supersample for smooth edges
W = S * SS

# Every curve is an arc around this point, just outside the lower-left corner.
CX, CY = -120.0, 1144.0
# The solid shape's radius, and how much shorter it is up the left side and longer along the bottom.
RADIUS, TILT = 600.0, 130.0
# The dip in the shape's edge: how deep, at what angle from straight up, and how wide.
DIP, DIP_AT, DIP_WIDTH = 60.0, 37.0, 17.0
# Each ripple is STEP further out than the curve inside it, and keeps this much of that curve's tilt and dip.
STEP, KEEP_TILT, KEEP_DIP = 205.0, 0.8, 0.45
RIPPLES, RIPPLE_WIDTH = 3, 20

LIGHT_BACKGROUND = ((255, 128, 176), (234, 62, 128))  # top, bottom
LIGHT_FIGURE = (255, 255, 255)
DARK_FIGURE = (255, 112, 164)
# Albums' tinted background: the system turns this icon's grays into the tint the person picked.
TINTED_BACKGROUND = ((40, 40, 44), (6, 6, 8))


def lerp(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def curve(k, n=900):
    """The points of curve k, in supersampled pixels: 0 is the solid shape's edge, 1 the first ripple and so on. Angles run from straight up (0) to straight right (90), and the ends reach outside the icon, where the mask cuts them."""
    r = RADIUS + k * STEP
    tilt = TILT * KEEP_TILT ** k
    dip = DIP * KEEP_DIP ** k
    pts = []
    for i in range(n + 1):
        th = -30 + 150 * i / n
        rr = r + tilt * (th - 45) / 45 - dip * math.exp(-((th - DIP_AT) / DIP_WIDTH) ** 2)
        a = math.radians(th)
        pts.append(((CX + rr * math.sin(a)) * SS, (CY - rr * math.cos(a)) * SS))
    return pts


def figure():
    """The shape and its ripples, as one mask."""
    mask = Image.new("L", (W, W), 0)
    d = ImageDraw.Draw(mask)
    d.polygon([(CX * SS, CY * SS)] + curve(0), fill=255)
    r = RIPPLE_WIDTH * SS / 2
    for k in range(1, RIPPLES + 1):
        pts = curve(k)
        d.line(pts, fill=255, width=RIPPLE_WIDTH * SS)
        # A round dot at every point, because Pillow's joins leave slivers between the short segments of a long curve.
        for x, y in pts:
            d.ellipse([x - r, y - r, x + r, y + r], fill=255)
    return mask


def icon(background, color, mask, out, grayscale=False):
    """background is a (top, bottom) gradient, or None for the dark icon, whose background Apple asks to be transparent so the system's own shows through (design library, apple/ios-app-icons/NOTES.md). No icon has a shadow, because Apple's icon guidance says not to bake one in."""
    # The dark icon starts transparent black, as Albums' and Ammy's do. Pillow scales an RGBA image with premultiplied alpha, so the black doesn't darken the figure's edges.
    img = Image.new("RGB" if background else "RGBA", (W, W))
    if background:
        d = ImageDraw.Draw(img)
        for y in range(W):
            d.line([(0, y), (W, y)], fill=lerp(*background, y / (W - 1)))
    img.paste(color, mask=mask)
    img = img.resize((S, S), Image.LANCZOS)
    if grayscale:
        img = img.convert("L").convert("RGB")
    img.save(out)


folder = Path(sys.argv[1])
mask = figure()
icon(LIGHT_BACKGROUND, LIGHT_FIGURE, mask, folder / "AppIcon.png")
icon(None, DARK_FIGURE, mask, folder / "AppIcon-Dark.png")
icon(TINTED_BACKGROUND, DARK_FIGURE, mask, folder / "AppIcon-Tinted.png", grayscale=True)
