r"""Build localized Yandex Games store covers (800x470 PNG x3) and icon (512x512 PNG) using game fonts.

Requires:
    pip install pillow

Usage (PowerShell from project root):
    & "C:\Users\selyutinrv\AppData\Local\Python\pythoncore-3.14-64\python.exe" "Blender\scripts\build_store_graphics.py" `
        --cover-src "Blender\Previews\splash_base_16x9.png" `
        --icon-src  "Blender\Previews\icon_heavy_rocket_1024.png"

Optional flags:
    --accent cyan|white|amber   Accent color for numeral "2" (default: cyan, matches rail beam & crystals)
    --top-y 18                  Top offset in pixels on 800x470 cover (default: 18)

Outputs (in Blender/Previews/YandexStore/):
    - cover_ru.png              (800x470 PNG — ТАНКИ: ВЫЖИВАНИЕ 2)
    - cover_en.png              (800x470 PNG — TANK SURVIVORS 2)
    - cover_tr.png              (800x470 PNG — TANKLAR: HAYATTA KALMA 2)
    - icon_512.png              (512x512 PNG — no text, universal for RU/EN/TR)
    - store_preview_sheet.png   (quick contact sheet to inspect all 4 assets at once)
"""

import argparse
import os
from PIL import Image, ImageDraw, ImageFont

# ==============================================================================
# DEFAULT PATHS (exact project font paths)
# ==============================================================================
DEFAULT_BULATOV_FONT = r"H:\UnityProjects\Tank Survivors 2\Tank Survivors 2\Assets\UI\Fonts\BulatovSPDemo.otf"
DEFAULT_ATARI_FONT = r"H:\UnityProjects\Tank Survivors 2\Tank Survivors 2\Assets\UI\Fonts\AtariFontFullVersion.ttf"

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT_DIR = os.path.join(os.path.dirname(SCRIPT_DIR), "Previews", "YandexStore")

COVER_W, COVER_H = 800, 470
ICON_SIZE = 512

# Exact titles matching LocalizationService.cs (game_title) & Yandex Games Console
COVERS = [
    ("ru", "ТАНКИ: ВЫЖИВАНИЕ 2"),
    ("en", "TANK SURVIVORS 2"),
    ("tr", "TANKLAR: HAYATTA KALMA 2"),
]

# Clean cool-white main lettering + selectable accent for numeral "2"
LETTER_GRAD = ((250, 252, 255), (216, 226, 240))
ACCENT_GRADS = {
    "cyan":  ((140, 240, 255), (36, 178, 232)),   # Matches railgun beam & alien crystals
    "white": ((250, 252, 255), (216, 226, 240)),  # Pure minimalist monochrome
    "amber": ((255, 224, 128), (242, 154, 31)),   # Matches UITheme.AccentAmber
}


def crop_to_aspect(img: Image.Image, target_w: int, target_h: int, anchor_y: float = 0.5) -> Image.Image:
    """Center-crop horizontally and anchor vertically (0.0=top, 0.5=center, 1.0=bottom), then LANCZOS resize."""
    src_w, src_h = img.size
    target_aspect = target_w / target_h
    src_aspect = src_w / src_h

    if src_aspect > target_aspect:
        crop_w = int(round(src_h * target_aspect))
        x0 = max(0, (src_w - crop_w) // 2)
        box = (x0, 0, x0 + crop_w, src_h)
    else:
        crop_h = int(round(src_w / target_aspect))
        y0 = int(round((src_h - crop_h) * max(0.0, min(1.0, anchor_y))))
        box = (0, y0, src_w, y0 + crop_h)

    return img.crop(box).resize((target_w, target_h), Image.Resampling.LANCZOS)


def apply_top_scrim(base_rgba: Image.Image, height_ratio: float = 0.24, max_alpha: int = 88) -> Image.Image:
    """Very light top vignette for contrast without darkening the sky into a muddy band."""
    w, h = base_rgba.size
    band_h = int(round(h * height_ratio))
    scrim = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(scrim)
    for y in range(band_h):
        t = 1.0 - (y / max(1, band_h - 1))
        a = int(round(max_alpha * (t ** 1.8)))
        draw.line([(0, y), (w, y)], fill=(12, 14, 24, a))
    return Image.alpha_composite(base_rgba, scrim)


def _split_runs(text: str):
    """Split text into (segment, is_digit) runs so digits use AtariFont just like in-game UI."""
    runs = []
    buf = []
    cur_digit = None
    for ch in text:
        is_d = ch.isdigit()
        if cur_digit is None:
            cur_digit = is_d
            buf.append(ch)
        elif is_d == cur_digit:
            buf.append(ch)
        else:
            runs.append(("".join(buf), cur_digit))
            buf = [ch]
            cur_digit = is_d
    if buf:
        runs.append(("".join(buf), cur_digit))
    return runs


def _layout_runs(draw: ImageDraw.ImageDraw, runs, bulatov_path: str, atari_path: str, size: int, stroke_w: int):
    """Match numeral optical height & vertical alignment strictly to the capital letters."""
    f_text = ImageFont.truetype(bulatov_path, size)
    ref_bbox = draw.textbbox((0, 0), "H", font=f_text, anchor="lt")
    ref_h = max(1, ref_bbox[3] - ref_bbox[1])

    digit_size = size
    for cand in range(int(size * 1.4), max(12, int(size * 0.6)), -1):
        f_try = ImageFont.truetype(atari_path, cand)
        db = draw.textbbox((0, 0), "2", font=f_try, anchor="lt")
        dh = db[3] - db[1]
        if dh <= ref_h * 1.06:
            digit_size = cand
            break
    f_digit = ImageFont.truetype(atari_path, digit_size)

    items = []
    cursor_x = 0.0
    max_h = ref_h

    for idx, (seg, is_d) in enumerate(runs):
        fnt = f_digit if is_d else f_text
        raw_bb = draw.textbbox((0, 0), seg, font=fnt, anchor="lt")
        seg_h = raw_bb[3] - raw_bb[1]
        adv = draw.textlength(seg, font=fnt)

        if is_d and idx > 0:
            cursor_x += max(2, int(round(size * 0.06)))

        y_offset = (ref_h - seg_h) * 0.5 - raw_bb[1]
        items.append({
            "seg": seg,
            "is_digit": is_d,
            "font": fnt,
            "x": cursor_x,
            "y_off": y_offset,
            "h": seg_h,
        })
        cursor_x += adv
        max_h = max(max_h, seg_h)

    return cursor_x, max_h, items


def _make_vertical_gradient(w: int, h: int, top_rgb, bot_rgb) -> Image.Image:
    grad = Image.new("RGBA", (w, h))
    px = grad.load()
    denom = max(1, h - 1)
    for y in range(h):
        t = y / denom
        r = int(round(top_rgb[0] + (bot_rgb[0] - top_rgb[0]) * t))
        g = int(round(top_rgb[1] + (bot_rgb[1] - top_rgb[1]) * t))
        b = int(round(top_rgb[2] + (bot_rgb[2] - top_rgb[2]) * t))
        for x in range(w):
            px[x, y] = (r, g, b, 255)
    return grad


def render_localized_cover(
    base_800x470: Image.Image,
    title: str,
    bulatov_path: str,
    atari_path: str,
    accent: str = "cyan",
    top_y_px: int = 18,
    max_width_ratio: float = 0.88,
) -> Image.Image:
    """Overlay crisp flat-shaded sci-fi title (no underline, no muddy blur shadow)."""
    canvas = apply_top_scrim(base_800x470.convert("RGBA"))
    w, h = canvas.size
    runs = _split_runs(title)
    tmp_draw = ImageDraw.Draw(canvas)

    max_text_w = w * max_width_ratio
    chosen_size = 52
    stroke_w = 3
    total_w = 0.0
    max_h = 40
    items = []

    for size in range(56, 26, -1):
        sw = max(2, min(3, int(round(size * 0.06))))
        tw, mh, it = _layout_runs(tmp_draw, runs, bulatov_path, atari_path, size, sw)
        if tw <= max_text_w:
            chosen_size = size
            stroke_w = sw
            total_w, max_h, items = tw, mh, it
            break

    start_x = (w - total_w) * 0.5
    top_y = float(top_y_px)

    # 1. Crisp geometric hard drop-extrusion (matches flat-shaded low-poly style, ZERO blur)
    extrude_layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    edraw = ImageDraw.Draw(extrude_layer)
    extrude_depth = max(3, int(round(chosen_size * 0.085)))
    for dy in range(extrude_depth, 0, -1):
        for it in items:
            edraw.text(
                (start_x + it["x"], top_y + it["y_off"] + dy),
                it["seg"],
                font=it["font"],
                fill=(14, 19, 32, 235),
                stroke_width=stroke_w,
                stroke_fill=(14, 19, 32, 235),
                anchor="lt",
            )
    canvas = Image.alpha_composite(canvas, extrude_layer)

    # 2. Thin crisp dark-steel outline
    outline_layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    odraw = ImageDraw.Draw(outline_layer)
    for it in items:
        odraw.text(
            (start_x + it["x"], top_y + it["y_off"]),
            it["seg"],
            font=it["font"],
            fill=(16, 22, 36, 255),
            stroke_width=stroke_w,
            stroke_fill=(16, 22, 36, 255),
            anchor="lt",
        )
    canvas = Image.alpha_composite(canvas, outline_layer)

    # 3. Clean metallic white fill on letters + selected accent on numeral "2"
    mask_letters = Image.new("L", (w, h), 0)
    mask_digits = Image.new("L", (w, h), 0)
    ml_draw = ImageDraw.Draw(mask_letters)
    md_draw = ImageDraw.Draw(mask_digits)

    for it in items:
        pos = (start_x + it["x"], top_y + it["y_off"])
        if it["is_digit"]:
            md_draw.text(pos, it["seg"], font=it["font"], fill=255, anchor="lt")
        else:
            ml_draw.text(pos, it["seg"], font=it["font"], fill=255, anchor="lt")

    grad_y0 = max(0, int(top_y))
    grad_h = max(8, int(max_h))

    grad_l_strip = _make_vertical_gradient(w, grad_h, LETTER_GRAD[0], LETTER_GRAD[1])
    grad_l_full = Image.new("RGBA", (w, h), (*LETTER_GRAD[0], 255))
    grad_l_full.paste(grad_l_strip, (0, grad_y0))
    grad_l_full.putalpha(mask_letters)
    canvas = Image.alpha_composite(canvas, grad_l_full)

    acc_top, acc_bot = ACCENT_GRADS.get(accent, ACCENT_GRADS["cyan"])
    grad_d_strip = _make_vertical_gradient(w, grad_h, acc_top, acc_bot)
    grad_d_full = Image.new("RGBA", (w, h), (*acc_top, 255))
    grad_d_full.paste(grad_d_strip, (0, grad_y0))
    grad_d_full.putalpha(mask_digits)
    canvas = Image.alpha_composite(canvas, grad_d_full)

    return canvas.convert("RGB")


def build_contact_sheet(icon_img, covers_dict, out_path: str):
    """Save a quick 2x2 preview sheet to inspect icon + RU/EN/TR covers together."""
    pad = 20
    cw, ch = 400, 235
    sheet_w = pad * 3 + cw * 2
    sheet_h = pad * 3 + ch * 2
    sheet = Image.new("RGB", (sheet_w, sheet_h), (16, 22, 34))

    slots = [
        (0, 0, covers_dict.get("ru")),
        (1, 0, covers_dict.get("en")),
        (0, 1, covers_dict.get("tr")),
    ]
    for gx, gy, im in slots:
        if im is not None:
            thumb = im.resize((cw, ch), Image.Resampling.LANCZOS)
            sheet.paste(thumb, (pad + gx * (cw + pad), pad + gy * (ch + pad)))

    if icon_img is not None:
        ic_thumb = icon_img.resize((ch, ch), Image.Resampling.LANCZOS)
        ix = pad + 1 * (cw + pad) + (cw - ch) // 2
        iy = pad + 1 * (ch + pad)
        sheet.paste(ic_thumb, (ix, iy))

    sheet.save(out_path, format="PNG")


def main():
    parser = argparse.ArgumentParser(description="Build Yandex Games covers (RU/EN/TR) and 512x512 icon.")
    parser.add_argument("--cover-src", required=True, help="Path to master splash art (16:9 PNG/JPG without text)")
    parser.add_argument("--icon-src", default="", help="Optional path to icon art (1024x1024 PNG/JPG without text)")
    parser.add_argument("--bulatov", default=DEFAULT_BULATOV_FONT, help="Path to BulatovSPDemo.otf")
    parser.add_argument("--atari", default=DEFAULT_ATARI_FONT, help="Path to AtariFontFullVersion.ttf")
    parser.add_argument("--out-dir", default=DEFAULT_OUT_DIR, help="Output folder")
    parser.add_argument("--top-y", type=int, default=18, help="Top margin in px for logo on 800x470 cover")
    parser.add_argument("--accent", choices=["cyan", "white", "amber"], default="cyan", help="Color accent for numeral 2")
    args = parser.parse_args()

    os.makedirs(args.out_dir, exist_ok=True)

    if not os.path.isfile(args.cover_src):
        raise FileNotFoundError(f"Cover source not found: {args.cover_src}")
    if not os.path.isfile(args.bulatov):
        raise FileNotFoundError(f"Bulatov font not found: {args.bulatov}")
    if not os.path.isfile(args.atari):
        raise FileNotFoundError(f"Atari font not found: {args.atari}")

    cover_raw = Image.open(args.cover_src).convert("RGB")
    cover_base = crop_to_aspect(cover_raw, COVER_W, COVER_H, anchor_y=0.5)

    built_covers = {}
    for code, title in COVERS:
        out_img = render_localized_cover(
            cover_base,
            title,
            args.bulatov,
            args.atari,
            accent=args.accent,
            top_y_px=args.top_y,
        )
        out_path = os.path.join(args.out_dir, f"cover_{code}.png")
        out_img.save(out_path, format="PNG", optimize=True)
        built_covers[code] = out_img
        print(f"[OK] {out_path} ({out_img.size[0]}x{out_img.size[1]}, {os.path.getsize(out_path)} bytes) -> '{title}'")

    built_icon = None
    if args.icon_src:
        if not os.path.isfile(args.icon_src):
            raise FileNotFoundError(f"Icon source not found: {args.icon_src}")
        icon_raw = Image.open(args.icon_src).convert("RGB")
        built_icon = crop_to_aspect(icon_raw, ICON_SIZE, ICON_SIZE, anchor_y=0.5)
        icon_out = os.path.join(args.out_dir, "icon_512.png")
        built_icon.save(icon_out, format="PNG", optimize=True)
        print(f"[OK] {icon_out} ({built_icon.size[0]}x{built_icon.size[1]}, {os.path.getsize(icon_out)} bytes)")

    sheet_path = os.path.join(args.out_dir, "store_preview_sheet.png")
    build_contact_sheet(built_icon, built_covers, sheet_path)
    print(f"[OK] Contact sheet -> {sheet_path}")


if __name__ == "__main__":
    main()