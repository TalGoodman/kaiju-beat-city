"""Draws every building, street and roof texture with numbers only. No photos, so nothing to licence.

A facade sheet holds 8 windows across and 16 floors up. It repeats without a seam.
"""
import numpy as np

BAYS, FLOORS, CELL = 8, 16, 128
SHOPS = 8

# Name: (kind, wall colour, trim colour, share of lit windows)
FACADES = {
    "Brick": ("brick", "8C4A42", "B9AAA6", 0.42),
    "BrickDark": ("brick", "5E4350", "9C8F9C", 0.36),
    "Stone": ("deco", "A0939B", "C4B8BA", 0.40),
    "Concrete": ("ribbon", "7D8096", "9A9DB2", 0.38),
    "Plaster": ("flats", "957C92", "C2B4C4", 0.44),
    "Glass": ("glass", "22385C", "8E9CB8", 0.40),
    "GlassWarm": ("glass", "3A3358", "A99FB8", 0.46),
    "HouseBlue": ("house", "5F7698", "E2E0EA", 0.62),
    "HouseRose": ("house", "94687A", "E8DDE2", 0.62),
    "HouseCream": ("house", "A89C8E", "ECE6E0", 0.62),
}
# Name: (kind, colour, size of one repeat)
TILES = {
    "Asphalt": ("asphalt", "2B2C3A", (4.5, 13 / 3)),
    "Paving": ("paving", "77758C", 3.0),
    "Tar": ("gravel", "3A3A4C", 3.0),
    "Shingle": ("shingle", "4A4560", 2.0),
    "ShingleRed": ("shingle", "6E3D40", 2.0),
    "Cement": ("cement", "8A8A9C", 4.0),
    "Siding": ("siding", "8E8A98", 2.0),
    "Lawn": ("lawn", "2C5648", 3.0),
}
LAMPS = [("FFB25A", 0.44), ("FFCB82", 0.26), ("FFE6C2", 0.16), ("DCE9FF", 0.09), ("6F8DFF", 0.05)]


def rgb(code):
    return np.array([int(code[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


def noise(rng, h, w, across, down=None, octaves=4):
    """Soft random cloud between 0 and 1 that repeats without a seam."""
    down = down or max(1, across * h // w)
    total, weight, size = np.zeros((h, w), np.float32), 0.0, 1.0
    for _ in range(octaves):
        if across > w or down > h:
            break
        grid = rng.random((down, across)).astype(np.float32)
        y, x = np.arange(h) * down / h, np.arange(w) * across / w
        y0, x0 = y.astype(int), x.astype(int)
        fy, fx = (y - y0)[:, None], (x - x0)[None, :]
        fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
        y1, x1 = (y0 + 1) % down, (x0 + 1) % across
        total += size * ((grid[y0][:, x0] * (1 - fx) + grid[y0][:, x1] * fx) * (1 - fy)
                         + (grid[y1][:, x0] * (1 - fx) + grid[y1][:, x1] * fx) * fy)
        weight, size, across, down = weight + size, size * 0.5, across * 2, down * 2
    return total / weight


class Sheet:
    def __init__(self, h, w, wall, seed):
        self.rng = np.random.default_rng(seed)
        self.h, self.w = h, w
        self.color = np.ones((h, w, 3), np.float32) * rgb(wall)
        self.glow = np.zeros((h, w, 3), np.float32)
        self.height = np.zeros((h, w), np.float32)
        self.rough = np.full((h, w), 0.86, np.float32)

    def rect(self, x0, y0, x1, y1, color=None, height=None, rough=None, dark=True):
        area = (slice(max(0, y0), y1), slice(max(0, x0), x1))
        if color is not None:
            self.color[area] = color
        if height is not None:
            self.height[area] = height
        if rough is not None:
            self.rough[area] = rough
        if dark:
            self.glow[area] = 0

    def weather(self, amount=0.3):
        """Large stains, fine grit and streaks that run down the wall."""
        cloud = noise(self.rng, self.h, self.w, 4)
        grit = noise(self.rng, self.h, self.w, 128, octaves=2)
        streak = noise(self.rng, self.h, self.w, 128, max(2, self.h // 256), octaves=2)
        shade = 1 - amount * (0.9 * cloud + 0.55 * np.clip(streak - 0.45, 0, 1) * 2) + (grit - 0.5) * 0.16
        wall = (self.rough > 0.5)[..., None]
        self.color = np.where(wall, self.color * np.clip(shade, 0.3, 1.2)[..., None], self.color)

    def window(self, x0, y0, x1, y1, lit, frame, split=1, transom=0.0, office=False):
        rng = self.rng
        h, w = y1 - y0, x1 - x0
        yy, xx = np.linspace(0, 1, h)[:, None], np.linspace(0, 1, w)[None, :]
        area = (slice(y0, y1), slice(x0, x1))
        self.height[area], self.rough[area] = -1.0, 0.1
        # The night sky, mirrored in the glass.
        self.color[area] = rgb("0D1226") + rgb("2A3868") * (yy * 0.55 + 0.1)[..., None]
        if rng.random() < lit:
            tint = rgb(LAMPS[rng.choice(len(LAMPS), p=[p for _, p in LAMPS])][0])
            if office:
                tint = tint * 0.5 + rgb("F4EEE2") * 0.5
            level = rng.uniform(0.35, 1.0)
            room = 0.4 + 0.6 * yy ** 1.4 * np.ones_like(xx)
            for _ in range(2 if office else 1):
                cx, cy = rng.uniform(0.15, 0.85), rng.uniform(0.72, 0.92)
                room = room + 0.7 * np.exp(-((xx - cx) ** 2 / (0.03 if office else 0.012) + (yy - cy) ** 2 / 0.006))
            # Furniture and people in front of the light.
            for _ in range(rng.integers(1, 4)):
                a, b, t = rng.uniform(0, 0.8), rng.uniform(0.08, 0.35), rng.uniform(0.12, 0.42)
                room = np.where((xx > a) & (xx < a + b) & (yy < t), room * 0.32, room)
            covering = rng.random()
            if covering < 0.22:
                edge = rng.uniform(0.14, 0.32)
                folds = 0.5 + 0.12 * np.sin(xx * 70)
                room = np.where((xx < edge) | (xx > 1 - edge), room * 0.2 + folds * 0.42, room)
            elif covering < 0.42:
                low = rng.uniform(0.0, 0.65)
                room = np.where(yy > low, (0.35 + 0.35 * ((np.arange(h)[:, None] % 5) < 3)) * np.ones_like(xx), room)
            elif covering < 0.55:
                room = (0.52 + 0.1 * np.sin(xx * 55)) * (0.85 + 0.15 * yy)
            self.glow[area] = np.clip(room, 0, 1.6)[..., None] * tint * level
            self.color[area] *= 0.5
        t = 4 if not office else 3
        for box in ((x0, y0, x1, y0 + t), (x0, y1 - t, x1, y1), (x0, y0, x0 + t, y1), (x1 - t, y0, x1, y1)):
            self.rect(*box, frame, -0.35, 0.5)
        for i in range(1, split):
            x = x0 + w * i // split
            self.rect(x - 1, y0, x + 2, y1, frame, -0.45, 0.5)
        if transom:
            y = y0 + int(h * transom)
            self.rect(x0, y - 1, x1, y + 2, frame, -0.45, 0.5)

    def normal(self, strength=2.2):
        dx = (np.roll(self.height, -1, 1) - np.roll(self.height, 1, 1)) * strength
        dy = (np.roll(self.height, -1, 0) - np.roll(self.height, 1, 0)) * strength
        length = np.sqrt(dx * dx + dy * dy + 1)
        return np.stack([-dx / length, -dy / length, 1 / length], -1) * 0.5 + 0.5


def bricks(sheet, tall=8, wide=16, depth=0.16):
    y, x = np.mgrid[0:sheet.h, 0:sheet.w]
    row = y // tall
    shift = (row % 2) * (wide // 2)
    column = ((x + shift) % sheet.w) // wide
    tone = sheet.rng.random((sheet.h // tall + 1, sheet.w // wide + 1))[row, column]
    warm = sheet.rng.random((sheet.h // tall + 1, sheet.w // wide + 1))[row, column]
    mortar = (y % tall == 0) | ((x + shift) % wide == 0)
    sheet.color *= (0.72 + 0.46 * tone)[..., None]
    sheet.color[..., 0] *= 0.94 + 0.12 * warm
    sheet.color = np.where(mortar[..., None], sheet.color * 0.55 + 0.05, sheet.color)
    sheet.height = np.where(mortar, sheet.height - depth, sheet.height + tone * 0.05)


def facade(name):
    kind, wall, trim, lit = FACADES[name]
    sheet = Sheet(FLOORS * CELL, BAYS * CELL, wall, sum(map(ord, name)))
    rng, trim, wall = sheet.rng, rgb(trim), rgb(wall)
    if kind == "brick":
        bricks(sheet)
    elif kind == "house":
        y = np.arange(sheet.h)[:, None] % 9
        sheet.color *= np.where(y == 0, 0.5, 0.9 + y * 0.012)[..., None]
        sheet.height += y * 0.03
    else:
        sheet.color *= (0.9 + 0.2 * noise(rng, sheet.h, sheet.w, 16))[..., None]
    if kind != "glass":
        sheet.weather(0.34 if kind != "house" else 0.18)

    for floor in range(FLOORS):
        busy = np.clip(lit * rng.uniform(0.45, 1.6), 0, 0.92)
        y = floor * CELL
        if kind == "ribbon":
            sheet.rect(0, y, sheet.w, y + 3, wall * 0.45, -0.3)
            sheet.rect(0, y + 40, sheet.w, y + 46, trim * 0.9, 0.5)
            sheet.rect(0, y + 108, sheet.w, y + 113, trim * 0.7, 0.4)
        for bay in range(BAYS):
            x = bay * CELL
            if kind == "brick":
                sheet.rect(x + 28, y + 22, x + 100, y + 30, trim * rng.uniform(0.78, 0.95), 0.7)
                sheet.rect(x + 30, y + 104, x + 98, y + 114, trim * rng.uniform(0.7, 0.9), 0.4)
                sheet.window(x + 35, y + 30, x + 93, y + 104, busy, trim * 0.55, 1, 0.5)
            elif kind == "deco":
                sheet.rect(x, y, x + 20, y + CELL, trim * 0.92, 1.0)
                sheet.rect(x + 108, y, x + CELL, y + CELL, trim * 0.92, 1.0)
                sheet.rect(x + 7, y, x + 11, y + CELL, trim * 0.6, 0.5)
                sheet.rect(x + 117, y, x + 121, y + CELL, trim * 0.6, 0.5)
                for i in range(4):
                    sheet.rect(x + 30 + i * 9, y + 6 + i * 5, x + 98 - i * 9, y + 10 + i * 5, trim * 0.72, 0.4)
                sheet.window(x + 28, y + 34, x + 100, y + 118, busy, rgb("3A3340"), 2, 0.62)
            elif kind == "ribbon":
                sheet.window(x, y + 46, x + 64, y + 108, busy, rgb("4A4E62"), 1, 0, True)
                sheet.window(x + 64, y + 46, x + CELL, y + 108, busy, rgb("4A4E62"), 1, 0, True)
                sheet.rect(x, y, x + 2, y + 40, wall * 0.5, -0.3)
            elif kind == "flats":
                sheet.window(x + 12, y + 12, x + 72, y + 104, busy, trim * 0.8, 2, 0.78)
                sheet.rect(x + 82, y + 44, x + 118, y + 50, trim * 0.85, 0.6)
                sheet.window(x + 85, y + 50, x + 115, y + 102, busy, trim * 0.8, 1, 0.6)
                sheet.rect(x, y, x + CELL, y + 5, trim * 0.6, 0.35)
            elif kind == "glass":
                sheet.rect(x, y, x + CELL, y + 24, wall * 0.8, -0.1, 0.22)
                for i in range(2):
                    sheet.window(x + i * 64, y + 24, x + (i + 1) * 64, y + 126, busy, rgb("2A3450"), 1, 0, True)
                sheet.rect(x, y, x + 4, y + CELL, trim * 0.7, 0.8, 0.35)
                sheet.rect(x, y + 22, x + CELL, y + 26, trim * 0.5, 0.4, 0.35)
            elif kind == "house":
                for a, b in ((30, 42), (86, 98)):
                    sheet.rect(x + a, y + 36, x + b, y + 98, wall * 0.45, 0.6)
                    for i in range(8):
                        sheet.rect(x + a + 2, y + 40 + i * 7, x + b - 2, y + 42 + i * 7, wall * 0.3, 0.3)
                sheet.rect(x + 40, y + 30, x + 88, y + 104, trim, 0.7)
                sheet.window(x + 45, y + 36, x + 83, y + 98, busy, trim, 2, 0.5)
    return sheet


def shops():
    """One storey of lit shops, each two windows wide."""
    sheet = Sheet(256, SHOPS * 256, "3A3446", 77)
    rng = sheet.rng
    sheet.weather(0.3)
    goods = [rgb(c) for c in ("C4473A", "E0A33E", "2E9A8A", "5C6FC0", "D8D0C4", "B04A86")]
    for i in range(SHOPS):
        x = i * 256
        tint = [rgb("FFD49A"), rgb("FFF0DC"), rgb("FFB868"), rgb("D4ECFF"), rgb("FFC2D4")][rng.integers(5)]
        sheet.rect(x, 0, x + 256, 34, rgb("241F2E"), 0.4)
        sheet.rect(x, 0, x + 12, 256, rgb("6A6478"), 1.0)
        door = 182 if i % 2 else 22
        glass = (22, 172) if i % 2 else (84, 240)
        for x0, x1, y0, y1 in ((glass[0], glass[1], 34, 214), (door, door + 52, 8, 200)):
            h, w = y1 - y0, x1 - x0
            yy, xx = np.linspace(0, 1, h)[:, None], np.linspace(0, 1, w)[None, :]
            area = (slice(y0, y1), slice(x + x0, x + x1))
            room = 0.55 + 0.45 * yy + 0.5 * np.exp(-((yy - 0.92) ** 2) / 0.004) * (np.sin(xx * 25) > 0)
            self_glow = room[..., None] * tint
            for shelf in range(3):
                base = int(h * (0.08 + shelf * 0.22))
                for k in range(w // 11):
                    if rng.random() < 0.72:
                        a, tall = k * 11 + 2, int(rng.uniform(10, 30))
                        self_glow[base:base + tall, a:a + 8] = goods[rng.integers(len(goods))] * rng.uniform(0.25, 0.75)
                self_glow[base - 3:base] = 0.12
            sheet.glow[area], sheet.color[area] = self_glow, rgb("141726")
            sheet.height[area], sheet.rough[area] = -1.0, 0.1
            for bar in (x0, x1 - 4, (x0 + x1) // 2 if w > 60 else x0):
                sheet.rect(x + bar, y0, x + bar + 4, y1, rgb("4A4658"), -0.2, 0.4)
            sheet.rect(x + x0, y1 - 4, x + x1, y1, rgb("4A4658"), -0.2, 0.4)
        sheet.rect(x + door + 40, 88, x + door + 44, 116, rgb("D8C08A"), 0.2, 0.3)
    return sheet


def tile(name):
    kind, base, _ = TILES[name]
    sheet = Sheet(1024, 1024, base, sum(map(ord, name)))
    rng, h, w = sheet.rng, 1024, 1024
    y, x = np.mgrid[0:h, 0:w]
    grit = rng.random((h, w)).astype(np.float32)
    cloud = noise(rng, h, w, 4, octaves=5)
    if kind == "asphalt":
        sheet.color *= (0.72 + 0.35 * grit + 0.45 * cloud)[..., None]
        sheet.height = grit * 0.12
        crack = np.abs(noise(rng, h, w, 5, octaves=5) - 0.5) < 0.004
        sheet.color[crack] *= 0.35
        sheet.height[crack] -= 0.5
        # Rain left puddles that mirror the lights.
        sheet.rough = np.clip(0.16 + (cloud - 0.42) * 2.6, 0.06, 0.62)
        sheet.height *= np.clip((sheet.rough - 0.1) * 4, 0, 1)
    elif kind == "paving":
        slab = 128
        tone = rng.random((8, 8))[y // slab, x // slab]
        sheet.color *= (0.72 + 0.24 * tone + 0.22 * cloud + 0.12 * grit)[..., None]
        joint = (y % slab < 4) | (x % slab < 4)
        sheet.color[joint] *= 0.45
        sheet.height = np.where(joint, -0.6, grit * 0.06)
        sheet.rough = np.clip(0.34 + (cloud - 0.45) * 1.8, 0.16, 0.75)
    elif kind == "gravel":
        sheet.color *= (0.55 + 0.6 * grit + 0.35 * cloud)[..., None]
        sheet.height = grit * 0.3
        seam = x % 256 < 5
        sheet.color[seam] *= 0.5
    elif kind == "shingle":
        row = y // 64
        shift = (row % 2) * 32
        tone = rng.random((16, 17))[row, ((x + shift) % w) // 64]
        sheet.color *= (0.6 + 0.5 * tone + 0.12 * grit)[..., None]
        sheet.color *= (0.55 + 0.45 * np.clip((y % 64) / 20, 0, 1))[..., None]
        gap = (x + shift) % 64 < 4
        sheet.color[gap] *= 0.5
        sheet.height = (1 - (y % 64) / 64) * 0.9 - gap * 0.4
    elif kind == "siding":
        step = y % 32
        sheet.color *= np.where(step < 3, 0.45, 0.88 + step * 0.004)[..., None]
        sheet.height = step * 0.03
    elif kind == "lawn":
        sheet.color *= (0.5 + 0.7 * grit + 0.5 * cloud)[..., None]
        sheet.height = grit * 0.4
    else:
        sheet.color *= (0.7 + 0.32 * cloud + 0.14 * grit)[..., None]
        sheet.height = grit * 0.05
        sheet.weather(0.25)
    return sheet
