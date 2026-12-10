"""Draw the original modern-pack disk-sleeve artwork. Requires Pillow; no downloaded artwork or fonts."""
# SPDX-License-Identifier: GPL-3.0-or-later
from pathlib import Path
from PIL import Image, ImageDraw

S = 192, 144
im = Image.new("RGB", S, "#0e1a24")
d = ImageDraw.Draw(im)
# Printed dot grain only around the edges; the disk remains legible at icon size.
for x in range(1, S[0], 4):
    for y in range(1 + (x % 8 == 1) * 2, S[1], 4):
        if (x + 2 * y) % 13 < 5:
            d.point((x, y), fill="#1d3342")
# Offset hard-edged shadow, in a teal ink distinct from the legacy pack's sleeve.
d.polygon([(48,14),(137,14),(151,28),(151,113),(48,113)], fill="#071018")
disk = [(44,10),(134,10),(147,23),(147,107),(44,107)]
d.polygon(disk, fill="#2e6f6a", outline="#c9e8dc")
d.line([(45,105),(145,105),(145,24),(133,12)], fill="#14332f", width=2)
d.rectangle((64,11,120,40), fill="#10222c")
d.rectangle((67,11,118,38), fill="#d9e8e2")
d.line((67,38,118,38), fill="#2e6f6a")
for x in (71,74,77):
    d.line((x,14,x,31), fill="#10222c")
# Label: a pixel landscape plus a row of new-format colour chips.
d.rectangle((53,45,137,98), fill="#241a2e")
d.rectangle((55,46,135,97), fill="#e8e2c8")
d.rectangle((59,50,131,77), fill="#22303e")
d.rectangle((62,53,128,74), fill="#2e6f6a")
d.polygon([(62,70),(68,65),(72,67),(79,59),(87,66),(92,63),(103,74),(62,74)], fill="#7fb069")
d.polygon([(72,74),(82,65),(88,69),(100,59),(107,64),(117,71),(121,68),(128,74)], fill="#4f9da6")
d.polygon([(88,74),(96,68),(100,70),(109,64),(117,71),(121,68),(128,74)], fill="#8a5fa0")
for x in range(62,130,6):
    d.point((x,73-(x%3)), fill="#c9e8dc")
# Five chips for the headline formats, plus extension-style tags beneath the landscape.
for i,c in enumerate(("#e0a100","#2e86ab","#c0392b","#27ae60","#8a5fa0")):
    d.rectangle((60+i*11,80,68+i*11,89), fill=c)
d.rectangle((118,80,130,89), fill="#22303e")
d.line((120,84,128,84), fill="#e8e2c8")
# Ruled label and write-protect windows.
d.line((60,92,128,92), fill="#8a7a52")
d.line((60,95,112,95), fill="#8a7a52")
for x in (48,138):
    d.rectangle((x,99,x+5,103), fill="#0b141c")
# A custom 5x7 block alphabet, used only for the sleeve title.
font = {
 'M':(17,27,21,21,17,17,17), 'O':(14,17,17,17,17,17,14),
 'D':(30,17,17,17,17,17,30), 'E':(31,16,16,30,16,16,31),
 'R':(30,17,17,30,20,18,17), 'N':(17,25,21,19,17,17,17),
 'I':(14,4,4,4,4,4,14), 'A':(14,17,17,31,17,17,17),
 'G':(14,17,16,23,17,17,15), 'F':(31,16,16,30,16,16,16),
 'T':(31,4,4,4,4,4,4), 'S':(15,16,16,14,1,1,30),
 'L':(16,16,16,16,16,16,31), ' ': (0,)*7,
}
def center_label(label, y, scale, color):
    x=(S[0] - (len(label)*6-1)*scale)//2
    for c in label:
        for j,row in enumerate(font[c]):
            for i in range(5):
                if row & (16 >> i):
                    x0=x+i*scale; y0=y+j*scale
                    d.rectangle((x0,y0,x0+scale-1,y0+scale-1), fill=color)
        x+=6*scale

center_label("MODERN", 114, 2, "#a8d8c8")
center_label("IMAGE FORMATS", 134, 1, "#7fb3a8")
out = Path(__file__).with_name("thumbnail.png")
im.resize((384,288), Image.Resampling.NEAREST).save(out, optimize=True)
print(f"wrote {out}")
