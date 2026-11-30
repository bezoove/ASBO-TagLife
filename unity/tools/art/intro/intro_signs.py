"""Signs and paper for the release-day intro: one 2048 x 1536 atlas, 2 x 6 cells of 1024 x 256 (Resources/Intro/intro_signs.png).
Run: python3 intro_signs.py <unity/Assets>"""
import sys, os
from PIL import Image, ImageDraw, ImageFont, ImageFilter
OUT = os.path.join(sys.argv[1], 'Resources', 'Intro'); os.makedirs(OUT, exist_ok=True)
F = '/usr/share/fonts/truetype/liberation/'
BOLD, REG, MONO, MONOB = F + 'LiberationSans-Bold.ttf', F + 'LiberationSans-Regular.ttf', F + 'LiberationMono-Regular.ttf', F + 'LiberationMono-Bold.ttf'
W, H = 1024, 256
img = Image.new('RGB', (W * 2, H * 6), (200, 200, 200)); d = ImageDraw.Draw(img)

def fit(t, font, size, maxw):
    while size > 10:
        f = ImageFont.truetype(font, size)
        if d.textlength(t, font=f) <= maxw: return f
        size -= 2
    return ImageFont.truetype(font, size)

def board(i, lines, bg, fg, border=None, fonts=None):
    x, y = (i % 2) * W, (i // 2) * H
    d.rectangle([x, y, x + W - 1, y + H - 1], fill=bg)
    if border: d.rectangle([x + 10, y + 10, x + W - 11, y + H - 11], outline=border, width=6)
    n = len(lines); fonts = fonts or [(BOLD, 96)] + [(REG, 46)] * (n - 1)
    hs = [fonts[k][1] for k in range(n)]; tot = sum(hs) + 18 * (n - 1); cy = y + (H - tot) / 2
    for k, t in enumerate(lines):
        f = fit(t, fonts[k][0], fonts[k][1], W - 90)
        d.text((x + W / 2, cy + hs[k] / 2), t, font=f, fill=fg, anchor='mm'); cy += hs[k] + 18

navy, white, red, yellow, black = (22, 40, 86), (244, 244, 238), (190, 24, 28), (250, 210, 20), (18, 18, 20)
board(0, ['HMP MARSHFIELD', 'SECURE UNIT'], navy, white, white)
board(1, ['ALL VISITORS', 'REPORT TO THE GATEHOUSE'], white, red, red, [(BOLD, 80), (BOLD, 60)])
board(2, ['Probation Service', 'Reducing reoffending.  Protecting the public.'], (0, 94, 130), white, None, [(BOLD, 84), (REG, 44)])
board(3, ['NO MOBILE PHONES', 'beyond this point'], white, black, black, [(BOLD, 86), (REG, 54)])
board(4, ['KNOW YOUR RIGHTS', 'Ask for help with housing, money and work'], yellow, black, None, [(BOLD, 86), (REG, 42)])
board(5, ['CHECK YOUR ITEMS BEFORE', 'YOU SIGN.  NO REFUNDS.'], white, black, None, [(MONOB, 64), (MONOB, 64)])
board(6, ['DANGER  DO NOT CLIMB', 'Razor wire'], yellow, black, black, [(BOLD, 86), (BOLD, 52)])
# bus destination blind: amber dot-matrix look on black
x, y = 1 * W, 3 * H
d.rectangle([x, y, x + W - 1, y + H - 1], fill=(12, 12, 12))
f1 = ImageFont.truetype(MONOB, 120); f2 = ImageFont.truetype(MONOB, 54)
d.text((x + 40, y + H / 2), '42', font=f1, fill=(255, 170, 30), anchor='lm')
d.text((x + 260, y + 90), 'ABBOTS WEND', font=fit('ABBOTS WEND', MONOB, 92, W - 300), fill=(255, 170, 30), anchor='lm')
d.text((x + 260, y + 180), 'via Town Centre', font=f2, fill=(255, 170, 30), anchor='lm')
board(8, ['BUS STOP', '42  Abbots Wend'], white, (200, 20, 20), (200, 20, 20), [(BOLD, 90), (BOLD, 56)])
board(9, ['Leave by the nearest exit', 'Do not stop for belongings'], (0, 120, 60), white, None, [(BOLD, 64), (REG, 50)])
# the property receipt: two cells tall (cells 10 and 11 side by side used as one wide sheet: 2048 x 256)
x, y = 0, 5 * H
d.rectangle([x, y, x + 2 * W - 1, y + H - 1], fill=(246, 244, 236))
fm, fmb = ImageFont.truetype(MONO, 30), ImageFont.truetype(MONOB, 36)
d.text((x + 40, y + 34), 'HMP MARSHFIELD  -  PROPERTY RETURNED ON RELEASE', font=fmb, fill=black, anchor='lm')
rows = ['1 x mobile phone (screen damaged)', '1 x set of keys on ring with fob', '1 x lighter', 'Cash returned in full:  £15.00']
for k, t in enumerate(rows): d.text((x + 60, y + 86 + k * 34), t, font=fm, fill=(30, 30, 40), anchor='lm')
d.text((x + 1100, y + 120), 'I confirm the above is all of my property.', font=fm, fill=black, anchor='lm')
d.line([x + 1100, y + 200, x + 1900, y + 200], fill=black, width=3)
d.text((x + 1100, y + 225), 'Signed', font=ImageFont.truetype(MONO, 24), fill=(80, 80, 80), anchor='lm')
d.rectangle([x + 4, y + 4, x + 2 * W - 5, y + H - 5], outline=(160, 160, 150), width=3)
img.save(os.path.join(OUT, 'intro_signs.png')); print('wrote intro_signs.png')
