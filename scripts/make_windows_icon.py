"""The Windows app's icon: the iPhone icon's drawing, in a square with the corners that Apple Music's icon has on Windows.

    python scripts/make_windows_icon.py windows/src/Tuner/Assets/nuzzle.ico

Needs Pillow and numpy. The owner said yes to this drawing on Dec 22, 2026. The pictures they saw, and how the corner was fitted, are in the design library, cross-platform/app-icons-windows-android/. squircle_corner and the .ico writer are Issun's, from its tools/make_icon.py."""
import io
import math
import struct
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from make_icon import LIGHT_BACKGROUND, LIGHT_FIGURE, RIPPLE_WIDTH, S, STEP, figure, picture

# Issun's sizes: every one in Microsoft's table of what Windows 11 shows at each display scale, 42 for the taskbar at 175%, and 128.
SIZES = (16, 20, 24, 30, 32, 36, 40, 42, 48, 60, 64, 72, 80, 96, 128, 256)
FINE = 16  # supersample for smooth edges
# Apple Music for Windows 1.1795: the corner's radius as a part of the icon's width, and Figma's corner smoothing.
CORNER, SMOOTHING = 0.264, 0.6


def plan(px):
    """How many ripples a px wide icon has, how wide they are in px, and the step between them in the iPhone icon's units. A ripple narrower than a pixel comes out pink instead of white, so the small sizes have wider ripples, and fewer of them to leave room."""
    if px < 20:
        return 1, 1.15, 300
    if px < 30:
        return 2, 1.2, 262
    if px < 48:
        return 3, 1.2, STEP
    return 3, max(1.35, RIPPLE_WIDTH / S * px), STEP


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


def squircle(w):
    """The icon's outline, as a mask w px wide."""
    corner = squircle_corner(CORNER * w, SMOOTHING, w / 2)
    pts = [(w + x, y) for x, y in corner] + [(w - y, w + x) for x, y in corner]
    pts += [(-x, w - y) for x, y in corner] + [(y, -x) for x, y in corner]
    mask = Image.new("L", (w, w), 0)
    ImageDraw.Draw(mask).polygon(pts, fill=255)
    return mask


def frame(px):
    w = px * FINE
    ripples, width, step = plan(px)
    # The angles that the drawing the owner saw was made with. Other ends move the curves' points, which changes the smoothed edges by up to 17 of 255.
    img = picture(LIGHT_BACKGROUND, LIGHT_FIGURE, figure(w, ripples, width / px * S, step, ends=(-60, 150)))
    img.putalpha(squircle(w))
    # Scaled down with premultiplied alpha, so clear pixels don't darken the edge.
    fine = np.asarray(img) / 255
    fine[..., :3] *= fine[..., 3:]
    small = fine.reshape(px, FINE, px, FINE, 4).mean((1, 3))
    alpha = small[..., 3:]
    small[..., :3] /= np.where(alpha > 0, alpha, 1)
    return Image.fromarray((small * 255).round().astype(np.uint8))


def bmp(img):
    """32-bit BMP frame: header, bottom-up BGRA, then the AND mask (set where the pixel is fully transparent, for anything that ignores alpha)."""
    w, h = img.size
    a = np.asarray(img)
    bgra = a[::-1, :, [2, 1, 0, 3]].tobytes()
    stride = ((w + 31) // 32) * 4
    mask = b"".join(np.packbits(row[:, 3] == 0).tobytes().ljust(stride, b"\0") for row in a[::-1])
    return struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, len(bgra) + len(mask), 0, 0, 0, 0) + bgra + mask


def png(img):
    buf = io.BytesIO()
    img.save(buf, "PNG")
    return buf.getvalue()


def ico(frames):
    """An .ico of (px, image) pairs: PNG for 128 and 256 (a 256 px BMP would be 256 KB), BMP below, which everything that reads .ico files understands."""
    blobs = [(px, png(img) if px >= 128 else bmp(img)) for px, img in frames]
    offset = 6 + 16 * len(blobs)
    head = struct.pack("<HHH", 0, 1, len(blobs))
    for px, blob in blobs:
        head += struct.pack("<BBBBHHII", px % 256, px % 256, 0, 0, 1, 32, len(blob), offset)  # 0 means 256
        offset += len(blob)
    return head + b"".join(blob for _, blob in blobs)


Path(sys.argv[1]).write_bytes(ico([(px, frame(px)) for px in SIZES]))
