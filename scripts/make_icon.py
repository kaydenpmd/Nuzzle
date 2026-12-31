"""App icon: a solid shape in the lower-left corner with three ripples spreading from it toward the upper right. The owner drew the idea on Dec 11, 2026, and picked this version of it. White on a pink gradient, and pink on the system's own dark background for dark mode.

    python scripts/make_icon.py ios/App/AppIcon.icon nuzzle-icon.png

writes the document that Xcode makes the iPhone app's icon from, and the light icon as a picture for Kayden's Source. app_icon.py says more about both. The other platforms' icon scripts draw with this one's functions. The other versions the owner saw, and the scripts that drew them, are in the design library, apple/ios-app-icons/nuzzle-icon-2026-12-11/."""
import math
import sys
from PIL import Image, ImageDraw
from app_icon import S, gradient, save_picture, shape, write_document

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
# Ammy's and Albums' white. The dark icon's pink is a middle gray in Clear and Tinted, where Apple asks for a white main part.
MONO_FIGURE = (250, 250, 252)


def point(k, th, step=STEP):
    """Where curve k is at the angle th, measured from the arcs' center in the icon's units, right and up. Curve 0 is the solid shape's edge, 1 the first ripple and so on. Angles run from straight up (0) to straight right (90)."""
    r = RADIUS + k * step
    tilt = TILT * KEEP_TILT ** k
    dip = DIP * KEEP_DIP ** k
    rr = r + tilt * (th - 45) / 45 - dip * math.exp(-((th - DIP_AT) / DIP_WIDTH) ** 2)
    a = math.radians(th)
    return rr * math.sin(a), rr * math.cos(a)


def figure(w=W, ripples=RIPPLES, width=RIPPLE_WIDTH, step=STEP, ends=(-30, 120)):
    """The shape and its ripples, as one mask w px wide. The curves run between two angles outside the icon, where the mask cuts them."""
    scale = w / S
    first, last = ends

    def curve(k):
        points = (point(k, first + (last - first) * i / 900, step) for i in range(901))
        return [((CX + x) * scale, (CY - y) * scale) for x, y in points]

    mask = Image.new("L", (w, w), 0)
    d = ImageDraw.Draw(mask)
    d.polygon([(CX * scale, CY * scale)] + curve(0), fill=255)
    r = width * scale / 2
    for k in range(1, ripples + 1):
        pts = curve(k)
        d.line(pts, fill=255, width=round(2 * r))
        # A round dot at every point, because Pillow's joins leave slivers between the short segments of a long curve.
        for x, y in pts:
            d.ellipse([x - r, y - r, x + r, y + r], fill=255)
    return mask


def picture(background, color, mask):
    """The figure in color on a (top, bottom) gradient, as big as the mask."""
    img = gradient(background, mask.width)
    img.paste(color, mask=mask)
    return img


def outline(k, offset=0.0):
    """Curve k in the icon's units, moved outward by offset."""
    points = (point(k, -30 + 150 * i / 300) for i in range(301))
    return [(CX + x * (1 + offset / math.hypot(x, y)), CY - y * (1 + offset / math.hypot(x, y))) for x, y in points]


def drawn(name, points):
    # The curves run on past the icon's edge, so each picture is 200 units wider on every side.
    return shape(name, points, LIGHT_FIGURE, DARK_FIGURE, MONO_FIGURE, side=S + 400)


if __name__ == "__main__":
    half = RIPPLE_WIDTH / 2
    ripples = [drawn(f"ripple-{k}", outline(k, half) + outline(k, -half)[::-1]) for k in range(1, RIPPLES + 1)]
    write_document(sys.argv[1], LIGHT_BACKGROUND, [("Shape", [drawn("shape", [(CX, CY)] + outline(0))]), ("Ripples", ripples)])
    save_picture(picture(LIGHT_BACKGROUND, LIGHT_FIGURE, figure()), sys.argv[2])
