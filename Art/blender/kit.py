"""Builds every Hexpunk model and exports them as one FBX.

    blender -b --factory-startup --python-exit-code 1 --python kit.py -- --fbx ../../Assets/Game/Models/kit.fbx --sheet /path/sheet.png

Object names are <Type>_<level>_<variant>, Landmark_<name> or Prop_<name>. Material names tell the
game's shader what a surface is (window wall, neon, leaf, hologram...). UVs are in metres.
"""
import argparse, math, os, random, sys
import bpy
from mathutils import Matrix, Vector

ap = argparse.ArgumentParser()
ap.add_argument("--fbx")
ap.add_argument("--sheet")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

bpy.ops.wm.read_factory_settings(use_empty=True)

#           name       preview colour          glow
MATS = {
    "body":  ((0.30, 0.32, 0.42), 0), "dark":  ((0.07, 0.07, 0.11), 0), "metal": ((0.35, 0.37, 0.42), 0),
    "paint": ((0.45, 0.20, 0.35), 0), "win":   ((0.10, 0.14, 0.25), 0.5), "glass": ((0.05, 0.16, 0.25), 0.3),
    "neon":  ((0.05, 0.9, 1.0), 4),   "neon2": ((1.0, 0.1, 0.6), 4),    "leaf":  ((0.10, 0.65, 0.35), 0.6),
    "bloom": ((1.0, 0.35, 0.7), 1.5), "bark":  ((0.16, 0.10, 0.14), 0), "ad":    ((1.0, 0.5, 0.1), 2),
    "warn":  ((1.0, 0.1, 0.05), 5),   "lamp":  ((1.0, 0.85, 0.6), 4),   "holo":  ((0.2, 0.8, 1.0), 1.5),
    "water": ((0.03, 0.2, 0.35), 0.4), "grow": ((0.7, 0.15, 1.0), 3),
}
mats = {}
for name, (col, glow) in MATS.items():
    m = bpy.data.materials.new(name)
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*col, 1)
    b.inputs["Roughness"].default_value = 0.45
    b.inputs["Emission Color"].default_value = (*col, 1)
    b.inputs["Emission Strength"].default_value = glow
    m.diffuse_color = (*col, 1)
    mats[name] = m


class Kit:
    """Collects faces for one object."""
    def __init__(self, name, seed=0):
        self.name, self.v, self.f, self.uv, self.m = name, [], [], [], []
        self.r = random.Random(f"{name}{seed}")
        self.xf = Matrix.Identity(4)

    def face(self, pts, mat, uvs=None):
        i = len(self.v)
        self.v += [tuple(self.xf @ Vector(p)) for p in pts]
        self.f.append(tuple(range(i, i + len(pts))))
        if uvs is None:
            a, b, c = Vector(pts[0]), Vector(pts[1]), Vector(pts[2])
            n = (b - a).cross(c - a)
            n = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
            u = Vector((0, 0, 1)).cross(n)
            u = u.normalized() if u.length > 0.05 else Vector((1, 0, 0))
            w = n.cross(u)
            uvs = [(Vector(p).dot(u), Vector(p).dot(w)) for p in pts]
        self.uv.append(uvs)
        self.m.append(mat)

    # ------------------------------------------------------------ solids
    def prism(self, base, z0, h, side, top=None, scale=1.0, shift=(0, 0), bottom=False):
        """Extrudes a counter-clockwise outline; `scale` tapers the top."""
        n = len(base)
        cx, cy = sum(p[0] for p in base) / n, sum(p[1] for p in base) / n
        up = [(cx + (x - cx) * scale + shift[0], cy + (y - cy) * scale + shift[1]) for x, y in base]
        run = 0
        for i in range(n):
            a, b, ua, ub = base[i], base[(i + 1) % n], up[i], up[(i + 1) % n]
            w = math.dist(a, b)
            self.face([(*a, z0), (*b, z0), (*ub, z0 + h), (*ua, z0 + h)], side,
                      [(run, z0), (run + w, z0), (run + w, z0 + h), (run, z0 + h)])
            run += w
        self.face([(x, y, z0 + h) for x, y in up], top or side)
        if bottom:
            self.face([(x, y, z0) for x, y in reversed(base)], top or side)

    def box(self, x, y, z, w, d, h, side, top=None, rot=0.0, scale=1.0, bottom=False):
        c, s = math.cos(rot), math.sin(rot)
        pts = [(x + px * c - py * s, y + px * s + py * c)
               for px, py in ((-w/2, -d/2), (w/2, -d/2), (w/2, d/2), (-w/2, d/2))]
        self.prism(pts, z, h, side, top or side, scale, bottom=bottom)

    def cyl(self, x, y, z, r, h, side, top=None, n=12, scale=1.0, bottom=False, turn=0.0):
        pts = [(x + math.cos(turn + i * math.tau / n) * r, y + math.sin(turn + i * math.tau / n) * r) for i in range(n)]
        self.prism(pts, z, h, side, top or side, scale, bottom=bottom)

    def dome(self, x, y, z, r, mat, n=12, rings=4, squash=1.0, full=False):
        lo = -rings if full else 0
        for j in range(lo, rings):
            a0, a1 = j / rings * math.pi / 2, (j + 1) / rings * math.pi / 2
            r0, r1, z0, z1 = math.cos(a0) * r, math.cos(a1) * r, z + math.sin(a0) * r * squash, z + math.sin(a1) * r * squash
            for i in range(n):
                t0, t1 = i * math.tau / n, (i + 1) * math.tau / n
                p = [(x + math.cos(t0) * r0, y + math.sin(t0) * r0, z0), (x + math.cos(t1) * r0, y + math.sin(t1) * r0, z0),
                     (x + math.cos(t1) * r1, y + math.sin(t1) * r1, z1), (x + math.cos(t0) * r1, y + math.sin(t0) * r1, z1)]
                if r1 < 1e-5: p = p[:3]
                if r0 < 1e-5: p = [p[0], p[2], p[3]]
                self.face(p, mat)

    def ring(self, x, y, z, r, thick, h, mat, n=24, upright=False, gap=0):
        """Flat band around a circle; upright turns it into a wheel in the XZ plane."""
        for i in range(n):
            if gap and i % gap == gap - 1: continue
            t0, t1 = i * math.tau / n, (i + 1) * math.tau / n
            def p(t, rr, zz):
                a, b = math.cos(t) * rr, math.sin(t) * rr
                return (x + a, y + zz, z + b) if upright else (x + a, y + b, z + zz)
            ri, ro = r - thick / 2, r + thick / 2
            quads = [(p(t0, ro, 0), p(t1, ro, 0), p(t1, ro, h), p(t0, ro, h)), (p(t1, ri, 0), p(t0, ri, 0), p(t0, ri, h), p(t1, ri, h)),
                     (p(t0, ro, h), p(t1, ro, h), p(t1, ri, h), p(t0, ri, h)), (p(t0, ri, 0), p(t1, ri, 0), p(t1, ro, 0), p(t0, ro, 0))]
            for q in quads:
                self.face(list(reversed(q)) if upright else list(q), mat)

    def beam(self, a, b, w, mat):
        a, b = Vector(a), Vector(b)
        d = b - a
        side = d.cross(Vector((0, 0, 1)))
        side = (side.normalized() if side.length > 1e-4 else Vector((1, 0, 0))) * w / 2
        up = side.cross(d).normalized() * w / 2
        c = [(-side - up), (side - up), (side + up), (-side + up)]
        for i in range(4):
            j = (i + 1) % 4
            self.face([a + c[j], a + c[i], b + c[i], b + c[j]], mat)
        self.face([a + q for q in c], mat)
        self.face([b + q for q in reversed(c)], mat)

    # ------------------------------------------------------------ street furniture
    def trim(self, x, y, z, w, d, mat="neon", t=0.07):
        self.box(x, y - d/2, z, w + t, t, t, mat); self.box(x, y + d/2, z, w + t, t, t, mat)
        self.box(x - w/2, y, z, t, d, t, mat); self.box(x + w/2, y, z, t, d, t, mat)

    def roof(self, x, y, z, w, d, mast=True):
        r = self.r
        for _ in range(r.randint(2, 4)):
            s = r.uniform(0.16, 0.36)
            self.box(x + r.uniform(-.32, .32) * w, y + r.uniform(-.32, .32) * d, z, s, s * r.uniform(.7, 1.5), s * .6, "metal")
        if mast:
            mx, my, h = x + r.uniform(-.3, .3) * w, y + r.uniform(-.3, .3) * d, r.uniform(.5, 1.2)
            self.box(mx, my, z, .04, .04, h, "metal")
            self.box(mx, my, z + h, .09, .09, .09, "warn")

    def sign(self, x, y, z, h, rot=0.0, mat="ad", w=.42):
        """Blade sign standing out from a wall."""
        self.box(x, y, z, .08, w, h, mat, "dark", rot, bottom=True)

    def balconies(self, x, y, z, w, d, h, step=.5):
        k = z + step
        while k < z + h - .2:
            for s in (-1, 1):
                if self.r.random() < .8:
                    self.box(x + self.r.uniform(-.1, .1), y + s * (d/2 + .1), k, w * self.r.uniform(.45, .85), .2, .1, "dark", bottom=True)
                    if self.r.random() < .35:
                        self.box(x + self.r.uniform(-.3, .3) * w, y + s * (d/2 + .12), k + .1, .3, .12, .12, "leaf")
            k += step

    def tree(self, x, y, s=1.0, mat="leaf"):
        self.cyl(x, y, 0, .07 * s, .55 * s, "bark", n=5, scale=.7)
        for k in range(3):
            a = self.r.uniform(0, 6.28)
            self.dome(x + math.cos(a) * .16 * s, y + math.sin(a) * .16 * s, (.62 + k * .17) * s, self.r.uniform(.26, .36) * s, mat, n=7, rings=2, full=True)


kits = []
def model(name):
    def wrap(fn):
        k = Kit(name); fn(k); kits.append(k)
        return fn
    return wrap

VAR = "abc"

# ==================================================================== homes
def habitat(k, level, v):
    r = k.r
    if level == 0:                                   # stacked container shacks
        z = 0
        for i in range(3 + v % 2):
            w, d, h = r.uniform(1.3, 1.9), r.uniform(1.1, 1.5), r.uniform(.5, .62)
            ox, oy = r.uniform(-.2, .2), r.uniform(-.2, .2)
            k.box(ox, oy, z, w, d, h, r.choice(["win", "win", "paint"]), "dark", r.uniform(-.07, .07))
            k.box(ox, oy - d/2 - .1, z + .06, w * .7, .2, .06, "metal", bottom=True)
            z += h
        k.trim(0, 0, z - .04, 1.2, 1.0, "neon2")
        k.roof(0, 0, z, 1.0, .9)
        k.sign(.95, -.4, .5, 1.0, 0)
        k.box(-1.05, .2, 0, .4, .5, .55, "paint", "dark"); k.box(-1.05, -.06, .15, .3, .02, .25, "lamp")
    elif level == 1:                                 # block with balconies
        h, w, d = 3.4 + v * .6, 1.75, 1.5
        k.box(0, 0, 0, w + .25, d + .25, .45, "dark"); k.box(0, -d/2 - .13, .08, w * .8, .03, .26, "lamp")
        k.box(0, 0, .45, w, d, h, "win", "dark")
        k.balconies(0, 0, .45, w, d, h)
        for s in (-1, 1): k.box(s * w/2, 0, .45, .12, .35, h + .2, "body")
        k.trim(0, 0, .45 + h, w, d, "neon")
        if v == 1: k.box(.3, .1, .45 + h, 1.0, .9, .9, "win", "dark"); k.trim(.3, .1, 1.35 + h, 1.0, .9, "neon2")
        k.roof(0, 0, .45 + h + (.9 if v == 1 else 0), .9, .8)
        for t in range(3): k.dome(-.55 + t * .5, .5, .5 + h, .2, "leaf", n=6, rings=2)
        k.sign(w/2 + .28, -.3, 1.0, 1.7)
    else:                                            # arcology with garden terraces
        z, w, turn = 0, 2.5, v * .3
        k.cyl(0, 0, 0, w * .62, .5, "dark", n=8); z = .5
        for i in range(5):
            h = 1.55 - i * .08
            k.cyl(0, 0, z, w * .5, h, "win", "dark", n=8, scale=.94, turn=turn + i * .12)
            k.ring(0, 0, z + h - .05, w * .5, .2, .09, "dark", n=16)
            for t in range(8):
                a = t * math.tau / 8 + i
                if r.random() < .7: k.dome(math.cos(a) * w * .47, math.sin(a) * w * .47, z + h, .17, "leaf", n=5, rings=2)
            k.ring(0, 0, z + h - .16, w * .5 + .04, .07, .06, "neon" if i % 2 else "neon2", n=16)
            z += h; w *= .83
        k.cyl(0, 0, z, .3, .7, "glass", "neon", n=8, scale=.6)
        k.box(0, 0, z + .7, .06, .06, 1.3, "metal"); k.box(0, 0, z + 2, .13, .13, .13, "warn")
        k.ring(0, 0, z - 1.0, 1.25, .04, .35, "holo", n=28, gap=7)
for L in range(3):
    for i in range(3 if L < 2 else 2):
        model(f"Habitat_{L}_{VAR[i]}")(lambda k, L=L, i=i: habitat(k, L, i))

# ==================================================================== industry
def industry(k, level, v):
    r = k.r
    def chimney(x, y, h, rad=.2):
        k.cyl(x, y, 0, rad, h, "body", "dark", n=10, scale=.72)
        k.ring(x, y, h * .82, rad * .82, .07, .07, "neon", n=10); k.ring(x, y, h * .6, rad * .9, .05, .05, "warn", n=10)
    def tank(x, y, rad, h):
        k.cyl(x, y, 0, rad, h, "metal", n=12); k.dome(x, y, h, rad, "metal", n=12, rings=2, squash=.4)
        k.ring(x, y, h * .55, rad + .02, .05, .08, "neon2", n=12)
    if level == 0:
        w, d = 2.2, 1.6
        k.box(0, 0, 0, w, d, .8, "body", "dark")
        for i in range(3):                            # sawtooth roof with lit glazing
            x = -w/2 + (i + .5) * w/3
            a, b, y0, y1 = x - w/6, x + w/6, -d/2, d/2
            k.face([(a, y0, .8), (b, y0, .8), (a, y0, 1.25)], "body"); k.face([(b, y1, .8), (a, y1, .8), (a, y1, 1.25)], "body")
            k.face([(b, y0, .8), (b, y1, .8), (a, y1, 1.25), (a, y0, 1.25)], "dark")
            k.face([(a, y1, .8), (a, y0, .8), (a, y0, 1.25), (a, y1, 1.25)], "grow" if v else "lamp")
        k.box(0, -d/2 - .02, .05, .7, .04, .5, "neon2")
        chimney(.85, .95, 2.2); tank(-.9, 1.05, .28, .7)
    elif level == 1:
        tank(-.75, .5, .55, 1.6); tank(.55, .75, .45, 2.1); k.box(.3, -.65, 0, 1.7, .9, 1.3, "win", "dark")
        k.trim(.3, -.65, 1.3, 1.7, .9, "neon2"); chimney(-.85, -.65, 3.6, .24); chimney(-.4, -.9, 3.0, .19)
        for z in (.6, 1.1, 1.5): k.beam((-.75, .5, z), (.55, .75, z), .1, "metal"); k.beam((.55, .75, z), (.5, -.4, z), .08, "neon")
        k.box(.3, -.65, 1.3, .6, .5, .4, "metal")
        if v: k.beam((1.1, .1, 0), (1.1, .1, 2.6), .12, "paint"); k.beam((1.1, .1, 2.5), (-.6, .1, 2.5), .1, "paint"); k.beam((-.3, .1, 2.5), (-.3, .1, 1.9), .03, "metal")
    else:                                            # reactor
        prof = [(1.3, 0), (1.0, .9), (.8, 1.9), (.78, 2.7), (.9, 3.5)]
        for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
            k.cyl(0, .2, z0, r0, z1 - z0, "body", "dark", n=16, scale=r1 / r0)
        k.cyl(0, .2, 3.42, .74, .12, "neon", n=16); k.cyl(0, .2, 3.5, .6, 1.5 + v * .5, "holo", n=12, scale=1.25)
        for z in (.85, 1.85, 3.3): k.ring(0, .2, z, {.85: 1.05, 1.85: .84, 3.3: .9}[z], .08, .08, "neon2" if z < 3 else "neon", n=16)
        chimney(-1.35, -.9, 4.4, .24); chimney(1.4, -.7, 3.8, .22)
        k.box(.1, -1.35, 0, 1.6, .7, 1.1, "win", "dark"); k.trim(.1, -1.35, 1.1, 1.6, .7)
        for a in range(6): k.beam((math.cos(a) * 1.25, .2 + math.sin(a) * 1.25, 0), (math.cos(a) * .86, .2 + math.sin(a) * .86, 1.9), .09, "metal")
        k.beam((-1.35, -.9, 2.6), (0, .2, 2.6), .1, "metal")
for L in range(3):
    for i in range(2): model(f"Industry_{L}_{VAR[i]}")(lambda k, L=L, i=i: industry(k, L, i))

# ==================================================================== commerce
def commerce(k, level, v):
    r = k.r
    if level == 0:
        for i in range(3):
            x, h = -.8 + i * .8, r.uniform(.7, 1.2)
            k.box(x, .1, 0, .72, 1.1, h, r.choice(["paint", "body", "win"]), "dark")
            k.box(x, -.47, .1, .56, .03, .34, "lamp"); k.box(x, -.62, .5, .7, .34, .05, r.choice(["neon", "neon2"]), bottom=True)
            k.box(x, -.48, .62, .6, .05, .22, "ad")
        k.sign(1.2, 0, .3, 1.9, 0, w=.5); k.box(.2, .3, 1.0, 1.3, .06, .6, "ad", "dark"); k.roof(0, .2, .95, 1.8, .6, False)
    elif level == 1:
        k.box(0, 0, 0, 2.3, 1.7, 1.1, "glass", "dark"); k.trim(0, 0, 1.05, 2.3, 1.7, "neon")
        k.box(0, .1, 1.1, 1.8, 1.25, 1.2, "win", "dark"); k.trim(0, .1, 2.3, 1.8, 1.25, "neon2")
        k.box(0, -.56, 1.2, 1.5, .08, .95, "ad"); k.box(0, -.9, .1, 1.2, .1, .6, "lamp")
        k.box(-.4 if v else .4, .2, 2.3, .8, .8, 1.5, "glass", "dark"); k.trim(-.4 if v else .4, .2, 3.8, .8, .8)
        k.sign(1.28, .1, .6, 2.6, w=.55); k.sign(-1.28, .1, .9, 1.6); k.roof(0, .2, 2.3, 1.5, .8)
    else:                                            # corporate tower
        z, w, turn = .6, 2.0, 0
        k.box(0, 0, 0, 2.6, 2.6, .6, "dark"); k.trim(0, 0, .55, 2.6, 2.6, "neon")
        for i in range(9):
            k.box(0, 0, z, w, w, .85, "glass" if i % 3 != 2 else "win", "dark", turn, .97)
            if i % 3 == 2: k.ring(0, 0, z + .8, w * .72, .05, .06, "neon2" if v else "neon", n=4)
            z += .85; w *= .95; turn += .11 if v else 0
        for s in (-1, 1): k.box(s * 1.02, 0, .6, .1, .3, 6.2, "neon2")
        k.box(0, 0, z, .8, .8, .5, "dark", "neon", turn, .6); k.box(0, 0, z + .5, .05, .05, 1.2, "metal"); k.box(0, 0, z + 1.7, .12, .12, .12, "warn")
        k.box(0, -1.35, 2.0, 1.5, .05, 2.2, "ad"); k.ring(0, 0, z + .5, 1.1, .03, .7, "holo", n=20, gap=5)
for L in range(3):
    for i in range(2): model(f"Commerce_{L}_{VAR[i]}")(lambda k, L=L, i=i: commerce(k, L, i))

# ==================================================================== food
def food(k, level, v):
    r = k.r
    if level == 0:                                   # greenhouse tunnels
        for s in (-1, 0, 1):
            x, n = s * .78, 6
            for i in range(n):
                a0, a1 = i * math.pi / n, (i + 1) * math.pi / n
                p = lambda a, y: (x + math.cos(a) * .34, y, .15 + math.sin(a) * .5)
                k.face([p(a0, -1), p(a0, 1), p(a1, 1), p(a1, -1)], "glass" if i % 2 else "grow")
            for y in (-1, 1): k.face([(x + math.cos(i * math.pi / n) * .34 * (-1 if y > 0 else 1), y, .15 + math.sin(i * math.pi / n) * .5) for i in range(n + 1)], "leaf")
            k.box(x, 0, 0, .72, 2.05, .15, "dark")
        k.cyl(1.35, -.7, 0, .24, 1.1 + v * .3, "metal", n=10); k.dome(1.35, -.7, 1.1 + v * .3, .24, "neon", n=10, rings=2)
    else:
        floors, rad = (5, 1.05) if level == 1 else (9, 1.35)
        k.cyl(0, 0, 0, rad + .2, .4, "dark", n=10); k.cyl(0, 0, .4, .32, floors * .72 + .3, "metal", n=8)
        for f in range(floors):
            z = .5 + f * .72
            rr = rad * (1 - .04 * f) * (1 if level == 1 else .8 + .25 * math.sin(f * .8 + v))
            k.cyl(0, 0, z, rr, .1, "dark", "dark", n=12, bottom=True); k.ring(0, 0, z + .42, rr * .9, .05, .05, "grow", n=12)
            for i in range(9 if level == 1 else 11):
                a = i * math.tau / (9 if level == 1 else 11) + f * .4
                k.dome(math.cos(a) * rr * .74, math.sin(a) * rr * .74, z + .1, r.uniform(.16, .25), "leaf" if r.random() < .85 else "bloom", n=5, rings=2)
            if v == 0 and level == 1 and f % 2 == 0: k.box(0, -rr, z + .1, rr, .03, .5, "glass")
        top = .5 + floors * .72
        k.cyl(0, 0, top, rad * .55, .35, "glass", "neon", n=10, scale=.5)
        if level == 2:
            for i in range(26):                       # helix ramp of light
                a, z = i * .5, .8 + i * .24
                k.beam((math.cos(a) * 1.62, math.sin(a) * 1.62, z), (math.cos(a + .5) * 1.62, math.sin(a + .5) * 1.62, z + .24), .07, "neon")
        k.sign(rad + .22, -.2, .4, 1.3, 0, "ad", .35)
for L in range(3):
    for i in range(2): model(f"Food_{L}_{VAR[i]}")(lambda k, L=L, i=i: food(k, L, i))

# ==================================================================== entertainment
def fun(k, level, v):
    r = k.r
    if level == 0:                                   # noodle bar and arcade
        k.box(-.5, .2, 0, 1.2, 1.2, .95, "paint", "dark"); k.box(-.5, -.42, .12, 1.0, .03, .5, "lamp"); k.box(-.5, -.65, .72, 1.25, .5, .05, "neon2", bottom=True)
        k.box(.75, .25, 0, 1.0, 1.1, 1.4, "body", "dark"); k.box(.75, -.32, .2, .8, .04, 1.0, "ad"); k.trim(.75, .25, 1.4, 1.0, 1.1, "neon2")
        for i in range(5): k.dome(-1.0 + i * .28, -.92, .78 + .06 * abs(i - 2), .07, "lamp" if i % 2 else "warn", n=6, rings=2, full=True)
        for i in range(3): k.cyl(-.9 + i * .4, -.95, 0, .08, .2, "neon", n=6)
        k.sign(-.5, .2, .95, 1.1, math.pi/2 if v else 0, "ad", .8)
    elif level == 1:                                 # holo club
        k.cyl(0, 0, 0, 1.3, .7, "dark", n=14); k.ring(0, 0, .62, 1.32, .08, .08, "neon2", n=28); k.ring(0, 0, .3, 1.32, .06, .06, "neon", n=28)
        k.dome(0, 0, .7, 1.15, "glass", n=14, rings=4, squash=.85); k.dome(0, 0, .72, .7, "neon2", n=10, rings=3)
        k.box(0, -1.35, 0, .9, .4, .85, "paint", "dark"); k.box(0, -1.57, .1, .5, .03, .5, "lamp"); k.box(0, -1.4, .85, 1.3, .08, .5, "ad")
        for i in range(4):
            a = i * math.tau / 4 + .6 + v
            k.beam((math.cos(a) * .9, math.sin(a) * .9, 1.0), (math.cos(a) * 2.0, math.sin(a) * 2.0, 4.2), .1, "holo")
    elif v == 0:                                     # ferris wheel
        k.box(0, 0, 0, 2.3, 1.2, .35, "dark"); k.trim(0, 0, .33, 2.3, 1.2, "neon")
        for y in (-.32, .32):
            k.beam((-.9, y, .3), (0, y, 2.75), .13, "metal"); k.beam((.9, y, .3), (0, y, 2.75), .13, "metal")
            k.ring(0, y - .03, 2.75, 2.1, .08, .06, "neon2", n=32, upright=True); k.ring(0, y - .03, 2.75, 1.35, .05, .05, "neon", n=24, upright=True)
        for i in range(12):
            a = i * math.tau / 12; x, z = math.cos(a) * 2.1, 2.75 + math.sin(a) * 2.1
            k.beam((0, 0, 2.75), (x, 0, z), .05, "neon" if i % 2 else "neon2"); k.box(x, 0, z - .34, .34, .44, .3, "glass", "paint", bottom=True); k.box(x, -.23, z - .3, .22, .02, .2, "lamp")
        k.cyl(0, 0, 2.6, .2, .3, "lamp", n=8)
    else:                                            # arena
        for i in range(5): k.ring(0, 0, i * .34, 1.0 + i * .13, .34, .34, "dark" if i % 2 else "body", n=20)
        k.ring(0, 0, 1.7, 1.55, .1, .1, "neon2", n=24); k.cyl(0, 0, 0, .95, .06, "neon", n=20)
        for i in range(8):
            a = i * math.tau / 8; x, y = math.cos(a), math.sin(a)
            k.beam((x * 1.6, y * 1.6, 0), (x * 1.9, y * 1.9, 2.9), .12, "metal"); k.beam((x * 1.9, y * 1.9, 2.9), (x * 1.1, y * 1.1, 3.3), .09, "neon")
        k.ring(0, 0, 3.3, 1.1, .1, .08, "neon2", n=24)
        for i in range(4): k.box(math.cos(i * math.pi/2) * .42, math.sin(i * math.pi/2) * .42, 2.3, .8, .05, .5, "ad", rot=i * math.pi/2 + math.pi/2, bottom=True)
        k.cyl(0, 0, .06, .5, 2.2, "holo", n=12, scale=1.5)
for L in range(3):
    for i in range(2): model(f"Fun_{L}_{VAR[i]}")(lambda k, L=L, i=i: fun(k, L, i))

# ==================================================================== parks
def park(k, level, v):
    r = k.r
    if level == 0:
        for i in range(5): k.tree(r.uniform(-1.1, 1.1), r.uniform(-1, 1), r.uniform(.8, 1.4), "bloom" if (i + v) % 4 == 0 else "leaf")
        k.box(.2, -1.1, .12, .6, .18, .05, "metal"); k.cyl(-.6, -1.0, 0, .03, .6, "metal", n=5); k.dome(-.6, -1.0, .6, .1, "lamp", n=6, rings=2, full=True)
    elif level == 1:
        k.cyl(.2, 0, .02, .95, .05, "water", n=14); k.ring(.2, 0, .02, 1.0, .12, .1, "body", n=14); k.ring(.2, 0, .1, 1.06, .04, .04, "neon", n=14)
        for i in range(6):
            a = i * math.tau / 6 + v
            k.tree(.1 + math.cos(a) * 1.4, math.sin(a) * 1.35, r.uniform(1.1, 1.7), "bloom" if i % 2 else "leaf")
        for s in (-1, 1): k.box(.2 + s * .45, -.9, 0, .12, .12, 1.3, "neon2")          # torii gate
        k.box(.2, -.9, 1.15, 1.2, .1, .08, "neon2", bottom=True); k.box(.2, -.9, 1.32, 1.45, .16, .1, "neon2", bottom=True)
        for i in range(4): k.cyl(r.uniform(-.4, .8), r.uniform(-.5, .6), .07, .13, .02, "leaf", "bloom", n=6)
    else:                                            # the great tree
        k.cyl(0, 0, 0, .55, 1.6, "bark", n=9, scale=.55); k.cyl(0, 0, 1.6, .3, 1.3, "bark", n=9, scale=.7)
        for i in range(6): a = i * math.tau / 6; k.beam((math.cos(a) * .9, math.sin(a) * .9, .02), (math.cos(a) * .3, math.sin(a) * .3, .6), .16, "bark")
        for i in range(8):
            a, z, d = i * 2.4, 2.2 + (i % 4) * .38, r.uniform(.8, 1.25)
            x, y = math.cos(a) * d, math.sin(a) * d
            k.beam((0, 0, z - .7), (x * .8, y * .8, z), .1, "bark"); k.dome(x, y, z, r.uniform(.6, .85), "bloom" if (i + v) % 3 == 0 else "leaf", n=8, rings=3, full=True, squash=.7)
        k.dome(0, 0, 3.7, 1.0, "leaf", n=9, rings=3, full=True, squash=.75)
        for i in range(14):                           # hanging lights
            a, d, z = r.uniform(0, 6.28), r.uniform(.5, 1.6), r.uniform(1.2, 2.2); k.box(math.cos(a) * d, math.sin(a) * d, z, .07, .07, .12, "lamp" if i % 2 else "neon", bottom=True)
        k.ring(0, 0, .02, 1.6, .06, .05, "neon", n=24)
for L in range(3):
    for i in range(2): model(f"Park_{L}_{VAR[i]}")(lambda k, L=L, i=i: park(k, L, i))

# ==================================================================== science
def science(k, level, v):
    r = k.r
    def dish(x, y, z, s):
        k.cyl(x, y, z, .05 * s, .4 * s, "metal", n=6); k.cyl(x, y, z + .4 * s, .1 * s, .22 * s, "body", "neon", n=12, scale=4.2); k.box(x, y, z + .55 * s, .03, .03, .4 * s, "warn")
    if level == 0:
        k.box(0, .1, 0, 1.9, 1.3, .75, "body", "body"); k.box(0, -.56, .22, 1.7, .03, .3, "neon"); k.box(-.45, .2, .75, .8, .8, .5, "win", "body"); k.trim(0, .1, .72, 1.9, 1.3, "neon")
        dish(.55, .2, .75, 1.1)
        if v: k.cyl(1.15, -.5, 0, .28, .9, "glass", "neon", n=10)
    elif level == 1:
        k.cyl(0, 0, 0, 1.15, 1.2, "body", "body", n=16); k.ring(0, 0, .6, 1.17, .05, .22, "neon", n=24, gap=4); k.ring(0, 0, 1.15, 1.17, .08, .08, "neon2", n=24)
        k.dome(0, 0, 1.2, 1.05, "body", n=16, rings=4); k.box(0, -.55, 1.3, .3, 1.1, .85, "dark"); k.beam((0, -.4, 1.7), (0, -1.5, 2.6), .22, "glass")
        k.box(1.3, .7, 0, .7, .7, 2.6 + v * .7, "win", "dark"); k.trim(1.3, .7, 2.6 + v * .7, .7, .7); dish(1.3, .7, 2.65 + v * .7, 1.0)
    else:                                            # collider core
        k.cyl(0, 0, 0, 1.5, .4, "dark", n=16); k.ring(0, 0, .4, 1.4, .1, .1, "neon", n=32)
        for i in range(3):
            a = i * math.tau / 3; x, y = math.cos(a), math.sin(a)
            k.beam((x * 1.45, y * 1.45, .3), (x * 1.0, y * 1.0, 5.2), .22, "body"); k.beam((x * 1.55, y * 1.55, .3), (x * 1.1, y * 1.1, 5.2), .06, "neon")
        for z, rr in ((1.5, 1.35), (3.0, 1.25), (4.5, 1.15)): k.ring(0, 0, z, rr, .16, .16, "metal", n=24); k.ring(0, 0, z + .05, rr + .1, .05, .06, "neon2" if v else "neon", n=24)
        k.dome(0, 0, 3.05, .6, "neon", n=12, rings=4, full=True); k.ring(0, 0, 3.0, .95, .03, .1, "holo", n=24, gap=6); k.cyl(0, 0, .4, .12, 6.4, "holo", n=8)
        k.cyl(0, 0, 5.2, 1.1, .2, "body", n=16); dish(0, 0, 5.4, 1.5)
for L in range(3):
    for i in range(2): model(f"Science_{L}_{VAR[i]}")(lambda k, L=L, i=i: science(k, L, i))

# ==================================================================== landmarks (fill a whole hex)
@model("Landmark_ZaibatsuSpire")
def _(k):
    k.cyl(0, 0, 0, 3.6, .5, "dark", n=6, turn=math.pi/6); k.ring(0, 0, .5, 3.3, .1, .08, "neon", n=36)
    z, w = .5, 3.4
    for i in range(12):
        k.box(0, 0, z, w, w * .72, 1.15, "glass" if i % 4 else "win", "dark", 0, .95)
        if i % 4 == 3: k.trim(0, 0, z + 1.12, w * .95, w * .7, "neon2")
        z += 1.15; w *= .93
    for s in (-1, 1):
        k.beam((s * 1.9, 0, .5), (s * .75, 0, z + .8), .28, "dark"); k.beam((s * 2.05, 0, .5), (s * .86, 0, z + .8), .09, "neon2")
        k.box(s * 2.6, 1.3, .5, 1.0, 1.0, 2.8, "win", "dark"); k.trim(s * 2.6, 1.3, 3.3, 1, 1); k.box(s * 2.5, -1.5, .5, 1.1, .9, 1.7, "glass", "dark"); k.trim(s * 2.5, -1.5, 2.2, 1.1, .9)
    k.box(0, 0, z, 1.0, .7, .9, "dark", "neon", 0, .5); k.box(0, 0, z + .9, .07, .07, 2.2, "metal"); k.box(0, 0, z + 3.1, .2, .2, .2, "warn")
    for y in (-1, 1): k.box(0, y * 1.28, 3.2, 1.7, .06, 3.6, "ad")
    k.ring(0, 0, 9.0, 2.3, .04, .9, "holo", n=36, gap=9); k.ring(0, 0, 11.5, 1.8, .04, .5, "holo", n=30, gap=6)

@model("Landmark_NightMarket")
def _(k):
    r = k.r
    k.cyl(0, 0, 0, 3.7, .15, "dark", n=6, turn=math.pi/6)
    for i in range(18):                              # rings of stalls
        ring = 0 if i < 6 else 1
        a = (i if ring == 0 else i - 6) * math.tau / (6 if ring == 0 else 12) + ring * .2; d = 1.5 if ring == 0 else 2.9
        x, y = math.cos(a) * d, math.sin(a) * d
        k.box(x, y, .15, .75, .6, .5, r.choice(["paint", "body", "win"]), "dark", a); k.box(x, y, .82, .95, .8, .06, r.choice(["neon", "neon2", "ad", "grow"]), rot=a, bottom=True)
        k.box(x, y, .65, .5, .5, .1, "lamp", rot=a)
        if i % 3 == 0: k.sign(x, y, .9, r.uniform(.9, 1.7), a, "ad", .5)
    z = .15                                           # pagoda
    for i in range(5):
        w = 1.7 - i * .24
        k.box(0, 0, z, w * .72, w * .72, .95, "win", "dark"); k.box(0, 0, z + .95, w * 1.25, w * 1.25, .22, "neon2" if i % 2 else "paint", "dark", 0, .62, bottom=True); k.trim(0, 0, z + .95, w * 1.25, w * 1.25, "neon2"); z += 1.1
    k.box(0, 0, z, .07, .07, 1.0, "metal"); k.dome(0, 0, z + 1.0, .14, "lamp", n=8, rings=2, full=True)
    for i in range(6):                                # lantern strings
        a = i * math.tau / 6
        for t in range(1, 8):
            f = t / 8; d, h = .4 + f * 3.0, 3.6 * (1 - f) ** 1.5 + 1.35 - .5 * math.sin(f * math.pi)
            k.dome(math.cos(a) * d, math.sin(a) * d, h, .09, "lamp" if t % 2 else "warn", n=6, rings=2, full=True)

@model("Landmark_Biodome")
def _(k):
    r = k.r
    k.cyl(0, 0, 0, 3.7, .35, "body", n=6, turn=math.pi/6); k.ring(0, 0, .35, 3.25, .16, .14, "neon", n=36); k.cyl(0, 0, .35, 3.1, .05, "leaf", n=24)
    for i in range(16): a, d = r.uniform(0, 6.28), r.uniform(1.0, 2.6); k.xf = Matrix.Translation((0, 0, .35)); k.tree(math.cos(a) * d, math.sin(a) * d, r.uniform(1.1, 1.8), "bloom" if i % 3 == 0 else "leaf"); k.xf = Matrix.Identity(4)
    k.cyl(0, 0, .3, .5, 2.4, "bark", n=9, scale=.5)
    for i in range(6): a = i * 1.05; k.dome(math.cos(a) * .8, math.sin(a) * .8, 2.8 + (i % 2) * .4, .8, "leaf" if i % 2 else "bloom", n=8, rings=3, full=True, squash=.7)
    n, R = 12, 3.2                                     # geodesic ribs with holographic skin
    for i in range(n):
        for j in range(6):
            a, e0, e1 = i * math.tau / n, j * math.pi / 12, (j + 1) * math.pi / 12
            p = lambda t, e: (math.cos(t) * math.cos(e) * R, math.sin(t) * math.cos(e) * R, .4 + math.sin(e) * R * 1.12)
            k.beam(p(a, e0), p(a, e1), .07, "metal")
            if j < 5: k.beam(p(a, e1), p(a + math.tau / n, e1), .05, "neon" if j % 2 else "metal")
    k.dome(0, 0, .4, 3.12, "holo", n=24, rings=6, squash=1.12)

@model("Landmark_OracleCore")
def _(k):
    k.cyl(0, 0, 0, 3.7, .4, "dark", n=6, turn=math.pi/6)
    for i in range(6):
        a = i * math.tau / 6; x, y = math.cos(a), math.sin(a)
        k.box(x * 2.7, y * 2.7, .4, .7, .9, 3.4 + (i % 2) * 1.6, "body", "dark", a, .7); k.box(x * 2.32, y * 2.32, .6, .05, .35, 3.0, "neon", rot=a)
        k.beam((x * 2.5, y * 2.5, .45), (x * .9, y * .9, .45), .12, "neon2"); k.beam((x * 2.6, y * 2.6, 3.6), (x * .9, y * .9, 6.2), .08, "metal")
    k.cyl(0, 0, .4, 1.0, 1.4, "glass", "neon", n=12, scale=.6)
    k.dome(0, 0, 6.2, 1.25, "neon", n=16, rings=5, full=True); k.dome(0, 0, 6.2, 1.5, "holo", n=16, rings=5, full=True)
    for z, rr in ((6.2, 2.1), (5.2, 1.8), (7.2, 1.8)): k.ring(0, 0, z, rr, .08, .12, "metal" if z == 6.2 else "neon2", n=36, gap=9)
    k.cyl(0, 0, 1.8, .25, 3.2, "holo", n=10); k.ring(0, 0, 6.1, 2.6, .03, .4, "holo", n=36, gap=6)

@model("Landmark_GrandTerminal")
def _(k):
    k.cyl(0, 0, 0, 3.7, .4, "dark", n=6, turn=math.pi/6)
    for i in range(7):
        y = -2.4 + i * .8; rr = 2.2 - .1 * abs(i - 3)
        for j in range(8): a0, a1 = j * math.pi / 8, (j + 1) * math.pi / 8; k.beam((math.cos(a0) * rr, y, .4 + math.sin(a0) * rr), (math.cos(a1) * rr, y, .4 + math.sin(a1) * rr), .12, "neon" if i % 2 else "metal")
    k.box(0, 0, .4, 1.2, 5.2, .5, "body", "lamp")
    k.box(2.6, 0, .4, 1.0, 1.0, 6.2, "win", "dark"); k.trim(2.6, 0, 6.6, 1.0, 1.0); k.box(2.6, 0, 6.65, 1.3, 1.3, 1.0, "dark"); k.box(2.6, -.67, 6.75, 1.0, .04, .8, "lamp"); k.box(2.6, .67, 6.75, 1.0, .04, .8, "lamp"); k.box(2.6, 0, 7.65, .06, .06, 1.2, "metal"); k.box(2.6, 0, 8.85, .14, .14, .14, "warn")

# ==================================================================== props (cars point along +Y)
@model("Prop_CarA")
def _(k): k.box(0, 0, .07, .34, .72, .14, "paint"); k.box(0, -.04, .21, .28, .38, .12, "glass", "dark", 0, .8); k.box(0, .365, .1, .3, .03, .07, "lamp"); k.box(0, -.365, .1, .34, .03, .07, "neon2"); k.box(0, 0, .025, .42, .8, .03, "neon"); k.beam((-.1, .4, .12), (-.16, 1.25, .05), .13, "holo"); k.beam((.1, .4, .12), (.16, 1.25, .05), .13, "holo")
@model("Prop_CarB")
def _(k): k.box(0, 0, .07, .36, .9, .34, "body"); k.box(0, .3, .2, .37, .2, .14, "glass"); k.box(0, .455, .1, .32, .03, .08, "lamp"); k.box(0, -.455, .1, .34, .03, .07, "neon2"); k.box(0, 0, .025, .44, .98, .03, "neon"); k.beam((-.1, .5, .12), (-.16, 1.35, .05), .13, "holo"); k.beam((.1, .5, .12), (.16, 1.35, .05), .13, "holo"); k.box(.185, -.1, .16, .01, .5, .18, "ad"); k.box(-.185, -.1, .16, .01, .5, .18, "ad")
@model("Prop_SkyCar")
def _(k): k.box(0, 0, 0, .4, .9, .16, "paint", bottom=True); k.box(0, .08, .16, .3, .45, .13, "glass", "dark", 0, .75); k.box(0, .455, .05, .34, .03, .08, "lamp"); k.box(0, -.455, .04, .38, .03, .1, "neon2"); k.box(0, 0, -.05, .46, .86, .05, "neon", bottom=True); k.beam((0, -.5, .06), (0, -1.5, .06), .14, "holo")
@model("Prop_Train")
def _(k): k.box(0, 0, 0, .56, 1.9, .5, "body", "dark"); k.box(0, 0, .2, .58, 1.7, .17, "lamp"); k.box(0, 0, .03, .6, 1.92, .05, "neon", bottom=True)
@model("Prop_Drone")
def _(k):
    k.box(0, 0, 0, .16, .2, .08, "dark", bottom=True); k.box(0, .1, .02, .08, .02, .04, "lamp")
    for x in (-1, 1):
        for y in (-1, 1): k.beam((0, 0, .05), (x * .16, y * .16, .08), .025, "metal"); k.cyl(x * .16, y * .16, .08, .08, .015, "holo", n=8, bottom=True)
@model("Prop_Police")
def _(k): k.box(0, 0, 0, .3, .5, .12, "dark", bottom=True); k.box(-.1, 0, .12, .09, .12, .05, "warn"); k.box(.1, 0, .12, .09, .12, .05, "neon"); k.cyl(0, .15, -2.6, .55, 2.6, "holo", n=10, scale=.1)
@model("Prop_Person")
def _(k): k.box(0, 0, 0, .07, .055, .15, "paint", 0, 0, .8); k.box(0, 0, .15, .05, .05, .055, "lamp")
@model("Prop_Lamp")
def _(k): k.box(0, 0, 0, .05, .05, 1.0, "metal"); k.box(0, .12, 1.0, .07, .3, .04, "lamp", bottom=True)
@model("Prop_Stall")
def _(k): k.box(0, 0, 0, .6, .4, .32, "paint", "dark"); k.box(0, -.06, .5, .75, .6, .05, "neon2", bottom=True); k.box(0, 0, .32, .45, .3, .06, "lamp"); [k.box(s * .3, .15, .3, .03, .03, .2, "metal") for s in (-1, 1)]
@model("Prop_Vending")
def _(k): k.box(0, 0, 0, .24, .18, .4, "dark"); k.box(0, -.095, .05, .2, .01, .3, "ad")
@model("Prop_Crates")
def _(k): k.box(0, 0, 0, .3, .3, .25, "paint", "dark"); k.box(.28, .05, 0, .22, .26, .2, "metal"); k.box(.05, .02, .25, .22, .2, .18, "body", rot=.4)
@model("Prop_TreeA")
def _(k): k.tree(0, 0, 1.0, "leaf")
@model("Prop_TreeB")
def _(k): k.tree(0, 0, .9, "bloom")
@model("Prop_Bush")
def _(k): [k.dome(x, y, .02, s, "leaf", n=6, rings=2) for x, y, s in ((0, 0, .2), (.2, .08, .15), (-.13, .13, .14))]
@model("Prop_Tank")
def _(k): k.cyl(0, 0, 0, .2, .45, "metal", n=10); k.dome(0, 0, .45, .2, "metal", n=10, rings=2, squash=.5); k.ring(0, 0, .25, .21, .03, .05, "neon2", n=10)
@model("Prop_Antenna")
def _(k): k.box(0, 0, 0, .05, .05, 1.2, "metal"); k.box(0, 0, 1.2, .09, .09, .09, "warn"); [k.box(0, 0, z, .3, .02, .02, "metal", bottom=True) for z in (.6, .8, 1.0)]
@model("Prop_Pylon")
def _(k): k.box(0, 0, 0, .3, .3, 1.75, "dark", scale=.7); k.box(0, 0, 1.0, .32, .32, .06, "neon")
@model("Prop_Station")
def _(k):                                             # stands on the roundabout, trains stop on top
    k.cyl(0, 0, 0, .3, .1, "dark", "neon2", n=12); k.cyl(0, 0, .1, .17, 1.45, "glass", n=10); k.cyl(0, 0, .1, .1, 1.45, "holo", n=8)
    k.cyl(0, 0, 1.5, .5, .16, "dark", "metal", n=14, scale=2.1, bottom=True); k.ring(0, 0, 1.63, 1.07, .07, .07, "neon", n=28); k.ring(0, 0, 1.5, .62, .05, .05, "neon2", n=20)
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2; x, y = math.cos(a), math.sin(a)
        k.beam((x * .98, y * .98, 1.66), (x * .98, y * .98, 2.75), .07, "metal"); k.box(x * .86, y * .86, 1.7, .3, .06, .28, "ad", rot=a + math.pi / 2)
    k.ring(0, 0, 2.72, .86, .5, .09, "dark", n=24); k.ring(0, 0, 2.82, 1.1, .06, .06, "neon", n=28); k.ring(0, 0, 2.82, .6, .05, .05, "neon2", n=20)
    k.ring(0, 0, 3.1, .8, .03, .34, "holo", n=24, gap=6)
@model("Prop_Bridge")
def _(k): k.box(0, 0, 0, .35, 1.0, .06, "dark", bottom=True); k.box(0, 0, .06, .3, 1.0, .28, "holo"); k.box(-.16, 0, .02, .03, 1.0, .05, "neon"); k.box(.16, 0, .02, .03, 1.0, .05, "neon")
@model("Prop_Balloon")
def _(k): k.dome(0, 0, 0, .5, "holo", n=12, rings=4, full=True); k.dome(0, 0, 0, .3, "neon2", n=10, rings=3, full=True)

# ==================================================================== to Blender objects
order = list(MATS)
objects = []
for k in kits:
    me = bpy.data.meshes.new(k.name)
    me.from_pydata(k.v, [], k.f)
    used = [m for m in order if m in k.m]
    for m in used: me.materials.append(mats[m])
    lay = me.uv_layers.new(name="UVMap")
    for poly, uvs, m in zip(me.polygons, k.uv, k.m):
        poly.material_index = used.index(m)
        for li, uv in zip(poly.loop_indices, uvs): lay.data[li].uv = uv
    ob = bpy.data.objects.new(k.name, me)
    bpy.context.scene.collection.objects.link(ob)
    objects.append(ob)
print("MODELS", len(objects), "TRIANGLES", sum(len(p.vertices) - 2 for o in objects for p in o.data.polygons))

if args.fbx:
    os.makedirs(os.path.dirname(os.path.abspath(args.fbx)), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.abspath(args.fbx), object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)

if args.sheet:
    cols, x, y, row = 12, 0, 0, 0
    for i, ob in enumerate(sorted(objects, key=lambda o: (o.name.startswith("Prop"), o.name.startswith("Landmark")))):
        land, prop = ob.name.startswith("Landmark"), ob.name.startswith("Prop")
        ob.location = ((i % cols) * 5.0, -(i // cols) * 8.5, 0)
        if land: ob.location.x *= 1.0; ob.scale = (.6,) * 3
        if prop: ob.scale = (2.4,) * 3
    rows = (len(objects) - 1) // cols
    sc = bpy.context.scene
    w = bpy.data.worlds.new("W"); sc.world = w
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs["Color"].default_value = (.12, .1, .2, 1); bg.inputs["Strength"].default_value = .8
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); sun.data.energy = 2.5; sun.rotation_euler = (.8, 0, .6); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); cam.data.type = "ORTHO"; cam.data.ortho_scale = cols * 5 + 1
    c = Vector(((cols - 1) * 2.5, -rows * 4.25 + 1, 2)); cam.rotation_euler = (math.radians(58), 0, 0); cam.location = c + Vector((0, -math.sin(math.radians(58)) * 90, math.cos(math.radians(58)) * 90)); sc.collection.objects.link(cam); sc.camera = cam
    sc.render.engine = "BLENDER_EEVEE"; sc.render.resolution_x, sc.render.resolution_y = 2000, 1300
    sc.render.filepath = os.path.abspath(args.sheet); sc.view_settings.view_transform = "Standard"
    bpy.ops.render.render(write_still=True)
print("DONE")
