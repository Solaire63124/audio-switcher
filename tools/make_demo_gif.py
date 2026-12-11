"""Build docs/demo.gif from the real screenshots (montage, no screen recording)."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"
W, H = 640, 420
BG = (15, 17, 22)
CARD = (28, 31, 38)
TEXT = (238, 241, 246)
MUTED = (150, 156, 168)
ACCENT = (96, 165, 250)
RED = (239, 68, 68)

try:
    title_font = ImageFont.truetype(r"C:\Windows\Fonts\msyhbd.ttc", 24)
    body_font = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 17)
    small_font = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 13)
except OSError:
    title_font = body_font = small_font = ImageFont.load_default()


def canvas():
    image = Image.new("RGB", (W, H), BG)
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((14, 14, W - 14, H - 14), radius=16, fill=CARD)
    draw.text((34, 28), "AudioSwitcher · 离线蓝牙一键切换", font=title_font, fill=TEXT)
    draw.line((34, 66, W - 34, 66), fill=(50, 55, 65), width=1)
    draw.text((W - 170, H - 32), "演示 · 截图合成", font=small_font, fill=MUTED)
    return image


def paste_fit(image, source, box):
    source = Image.open(source).convert("RGB")
    x, y, bw, bh = box
    scale = min(bw / source.width, bh / source.height)
    size = (max(1, int(source.width * scale)), max(1, int(source.height * scale)))
    source = source.resize(size, Image.LANCZOS)
    image.paste(source, (x + (bw - size[0]) // 2, y + (bh - size[1]) // 2))


def caption(draw, text):
    draw.text((34, 78), text, font=body_font, fill=ACCENT)


frames = []

# 1. Offline favorite in the picker, with a click marker.
frame = canvas()
draw = ImageDraw.Draw(frame)
caption(draw, "1. AirPods Max 未连接，点击收藏项")
paste_fit(frame, DOCS / "picker_bluetooth.png", (20, 110, 390, 270))
draw.ellipse((32, 124, 372, 176), outline=RED, width=3)
# small pointer
draw.polygon([(330, 178), (346, 196), (338, 198), (344, 212), (337, 215), (331, 201), (322, 208)], fill=TEXT)
draw.ellipse((322, 170, 362, 210), outline=RED, width=2)
frames.append(frame)

# 2. Connecting card.
frame = canvas()
draw = ImageDraw.Draw(frame)
caption(draw, "2. 自动连接蓝牙（A2DP / HFP + WinRT）")
paste_fit(frame, DOCS / "cycle_bluetooth.png", (40, 118, 560, 270))
draw.ellipse((W - 58, 28, W - 46, 40), fill=ACCENT)
frames.append(frame)

# 3. Connected card.
frame = canvas()
draw = ImageDraw.Draw(frame)
caption(draw, "3. 连接成功并切换默认输出")
paste_fit(frame, DOCS / "toast.png", (40, 118, 560, 270))
draw.ellipse((W - 58, 28, W - 46, 40), fill=(34, 197, 94))
draw.line((W - 55, 34, W - 52, 37, W - 47, 30), fill=(15, 17, 22), width=2)
frames.append(frame)

out = DOCS / "demo.gif"
frames[0].save(
    out,
    save_all=True,
    append_images=frames[1:],
    duration=[1800, 1600, 2200],
    loop=0,
    optimize=True,
    disposal=2,
)
print(out, out.stat().st_size)
