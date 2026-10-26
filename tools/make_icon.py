import math, sys
from PIL import Image, ImageDraw, ImageFilter

S = 1024  # rita stort, skala ner

def lerp(a, b, t): return tuple(int(a[i] + (b[i]-a[i])*t) for i in range(3))

def star(d, cx, cy, r, color):
    # fyruddig gnista
    w = r * 0.28
    pts = []
    for i in range(8):
        ang = math.pi/2 * (i//2) + (0 if i % 2 == 0 else math.pi/4)
        rad = r if i % 2 == 0 else w
        pts.append((cx + rad*math.cos(ang - math.pi/2), cy + rad*math.sin(ang - math.pi/2)))
    d.polygon(pts, fill=color)

def render(simple=False):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    # bakgrund: rundad kvadrat med diagonal gradient
    grad = Image.new("RGBA", (S, S))
    gp = grad.load()
    top, bot = (59, 130, 246), (29, 64, 175)
    for y in range(S):
        for x in range(0, S):
            t = (x*0.35 + y*0.65) / S
            gp[x, y] = lerp(top, bot, min(1, t)) + (255,)
    mask = Image.new("L", (S, S), 0)
    pad = 40
    ImageDraw.Draw(mask).rounded_rectangle([pad, pad, S-pad, S-pad], radius=220, fill=255)
    img.paste(grad, (0, 0), mask)

    d = ImageDraw.Draw(img)
    white = (255, 255, 255, 255)
    # kvast: skaft
    hx1, hy1, hx2, hy2 = 735, 215, 500, 520
    d.line([(hx1, hy1), (hx2, hy2)], fill=white, width=70)
    d.ellipse([hx1-35, hy1-35, hx1+35, hy1+35], fill=white)
    # kvast: bindning + borst (roterad trapets)
    ang = math.atan2(hy2-hy1, hx2-hx1)
    ux, uy = math.cos(ang), math.sin(ang)        # längs skaftet
    px, py = -uy, ux                              # tvärs
    def P(a, b, ox=hx2, oy=hy2): return (ox + ux*a + px*b, oy + uy*a + py*b)
    d.polygon([P(-20, -75), P(-20, 75), P(40, 85), P(40, -85)], fill=white)            # bindning
    d.polygon([P(55, -95), P(55, 95), P(300, 175), P(300, -175)], fill=white)          # borst
    if not simple:
        # borststrån
        for k in (-100, -33, 33, 100):
            d.line([P(120, k*0.75), P(300, k*1.35)], fill=lerp((59,130,246),(29,64,175),0.6)+(255,), width=16)
        star(d, 300, 330, 95, white)
        star(d, 215, 535, 52, white)
    else:
        star(d, 290, 320, 120, white)
    return img

big = render()
small = render(simple=True)
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
frames = [(small if s <= 32 else big).resize((s, s), Image.LANCZOS) for s in sizes]
out = sys.argv[1]
frames[-1].save(out, format="ICO", sizes=[(s, s) for s in sizes], append_images=frames[:-1])
big.resize((256, 256), Image.LANCZOS).save(sys.argv[2])
# förhandsvisning av små storlekar
prev = Image.new("RGBA", (420, 140), (244, 246, 249, 255))
x = 10
for f in frames:
    prev.paste(f, (x, 140 - f.size[1] - 10 if f.size[0] < 128 else 10), f) if f.size[0] <= 128 else None
    x += f.size[0] + 10 if f.size[0] <= 128 else 0
prev.save(sys.argv[3])
