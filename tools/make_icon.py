"""Generate the tray/exe icon for AudioSwitcher.

Draws a speaker plus a two-way arrow on a blue rounded square, rendered at
8x per target size so small tray sizes stay crisp.
"""

from PIL import Image, ImageDraw
import os

OUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets")
BLUE_TOP = (59, 130, 246, 255)
BLUE_BOTTOM = (29, 78, 216, 255)
WHITE = (255, 255, 255, 255)


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(4))


def draw_icon(size, variant="arrows"):
    scale = 8
    s = size * scale
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Background: vertical gradient inside a rounded square.
    margin = s * 0.03
    radius = s * 0.23
    grad = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    for y in range(s):
        gd.line([(0, y), (s, y)], fill=lerp(BLUE_TOP, BLUE_BOTTOM, y / max(1, s - 1)))
    mask = Image.new("L", (s, s), 0)
    ImageDraw.Draw(mask).rounded_rectangle(
        [margin, margin, s - margin, s - margin], radius=radius, fill=255
    )
    img.paste(grad, (0, 0), mask)
    d = ImageDraw.Draw(img)

    # Speaker body + cone (white).
    body = [s * 0.135, s * 0.405, s * 0.275, s * 0.595]
    d.rectangle(body, fill=WHITE)
    cone = [
        (s * 0.275, s * 0.405),
        (s * 0.445, s * 0.265),
        (s * 0.445, s * 0.735),
        (s * 0.275, s * 0.595),
    ]
    d.polygon(cone, fill=WHITE)

    if variant == "arrows":
        # ⇄ to the right of the speaker.
        shaft = s * 0.055
        x0, x1 = s * 0.565, s * 0.845
        for cy, direction in ((s * 0.395, 1), (s * 0.625, -1)):
            d.rounded_rectangle(
                [x0, cy - shaft / 2, x1, cy + shaft / 2], radius=shaft / 2, fill=WHITE
            )
            head = s * 0.10
            tipx = x1 if direction > 0 else x0
            backx = tipx - head * direction
            d.polygon(
                [
                    (tipx, cy),
                    (backx, cy - head * 0.62),
                    (backx, cy + head * 0.62),
                ],
                fill=WHITE,
            )
    elif variant == "waves":
        # Speaker with two sound arcs.
        width = max(2, int(s * 0.045))
        for r in (s * 0.11, s * 0.20):
            d.arc(
                [s * 0.47 - r, s * 0.5 - r, s * 0.47 + r, s * 0.5 + r],
                start=-55,
                end=55,
                fill=WHITE,
                width=width,
            )

    return img.resize((size, size), Image.LANCZOS)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]

    # Contact sheet for visual inspection (each icon enlarged 4x).
    sheet = Image.new("RGBA", (1100, 620), (32, 32, 32, 255))
    y = 16
    for variant in ("arrows", "waves"):
        x = 16
        for size in (16, 20, 24, 32, 48, 64):
            icon = draw_icon(size, variant)
            prev = icon.resize((size * 4, size * 4), Image.NEAREST)
            sheet.paste(prev, (x, y), prev)
            x += size * 4 + 14
        y += 64 * 4 + 12
    sheet.save(os.path.join(OUT_DIR, "icon_sheet.png"))

    for variant in ("arrows", "waves"):
        icon = draw_icon(256, variant)
        icon.save(os.path.join(OUT_DIR, "app_%s.ico" % variant), sizes=[(z, z) for z in sizes])
        icon.save(os.path.join(OUT_DIR, "app_%s_256.png" % variant))


if __name__ == "__main__":
    main()
