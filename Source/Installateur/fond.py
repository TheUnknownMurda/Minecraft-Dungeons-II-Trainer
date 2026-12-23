"""Dessine le fond de l'installateur avec la police et la lampe du trainer, aux tailles d'écran prévues par Inno Setup."""
import os, random, re
from PIL import Image, ImageDraw

ici = os.path.dirname(os.path.abspath(__file__))
source = lambda f: open(os.path.join(ici, "..", "Interface", f), encoding="utf-8-sig").read()
glyphes = {l.split()[0]: l.split()[1:] for l in re.search(r'Lettres = """(.*?)"""', source("Dessins.cs"), re.S).group(1).strip().splitlines()}
lampe = re.findall(r'"([.0-5]{14})"', source("Controles.cs"))[:14]
allumee = ["#0E1014", "#E09A6E", "#A9674A", "#FFC24D", "#FF9E2C", "#FFF3CF"]
BANDE = 190  # largeur de la bande de gauche, sur 596


def ardoise(d, x0, x1, h, pas, clair, sombre, graine):
    """Tuile de 16 cases semée de traits, répétée comme le fond du trainer."""
    r = random.Random(graine); traits = []
    for i in range(34): n = r.randint(1, 3); traits.append((r.randrange(16 - n), r.randrange(16), n, clair if i % 2 == 0 else sombre))
    for oy in range(0, h, 16 * pas):
        for ox in range(x0, x1, 16 * pas):
            for x, y, n, c in traits:
                g, e = ox + x * pas, min(ox + (x + n) * pas, x1) - 1
                if g <= e: d.rectangle([g, oy + y * pas, e, oy + (y + 1) * pas - 1], fill=c)


def avance(c): return 4 if c == " " else len(glyphes[c][0]) + 1


def texte(d, mot, cx, y, p, couleur):
    larg = sum(avance(c) for c in mot) - 1
    x = cx - larg * p // 2
    for c in mot:
        for j, ligne in enumerate(glyphes.get(c, [])):
            for i, b in enumerate(ligne):
                if b == "1": d.rectangle([x + i * p, y + j * p, x + (i + 1) * p - 1, y + (j + 1) * p - 1], fill=couleur)
        x += avance(c) * p


for l, h in [(596, 432), (796, 576), (994, 720), (1193, 864), (1272, 922), (1471, 1066), (1630, 1148)]:
    s = l / 596; b = round(BANDE * s); im = Image.new("RGB", (l, h), "#15171C"); d = ImageDraw.Draw(im)
    ardoise(d, b, l, h, round(12 * s), "#181A1F", "#131519", 21)
    d.rectangle([0, 0, b, h], fill="#101216"); ardoise(d, 0, b, h, round(8 * s), "#181A1E", "#0D0F12", 7)
    d.rectangle([b - max(2, round(2 * s)), 0, b - 1, h], fill="#0A0B0E")
    p = round(8 * s); cote = 14 * p; x0 = (b - cote) // 2; y0 = round(76 * s); cx, cy = x0 + cote // 2, y0 + cote // 2
    halo = Image.new("L", (l, h), 0); g = ImageDraw.Draw(halo); rayon = round(118 * s)
    for i in range(rayon, 0, -1): g.ellipse([cx - i, cy - i, cx + i, cy + i], fill=int(120 * (1 - i / rayon) ** 1.6))
    halo.paste(0, (b, 0, l, h)); im.paste(Image.new("RGB", (l, h), "#FFB03C"), (0, 0), halo); d = ImageDraw.Draw(im)
    for j, ligne in enumerate(lampe):
        for i, c in enumerate(ligne):
            if c != ".": d.rectangle([x0 + i * p, y0 + j * p, x0 + (i + 1) * p - 1, y0 + (j + 1) * p - 1], fill=allumee[int(c)])
    q = round(2.2 * s); y = y0 + cote + round(34 * s)
    for i, (mot, teinte) in enumerate([("MINECRAFT", "#ECE9E2"), ("DUNGEONS II", "#ECE9E2"), ("TRAINER", "#FFC35C")]): texte(d, mot, b // 2, y + 10 * q * i, q, teinte)
    im.quantize(200, dither=Image.Dither.NONE).save(os.path.join(ici, f"fond-{l}.png"), optimize=True)
