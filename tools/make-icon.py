"""
Usage: python3 tools/make-icon.py <output folder>   then copy app.ico to src/AutoEcole.Desktop/Assets/.

Draws the AutoEcoleManager mark at any size (4x4 supersampling, transparent corners) and writes PNG and ICO files."""
import struct, sys, zlib, os

BLUE = (0x0B, 0x4E, 0xA2, 255)
WHITE = (255, 255, 255, 255)

def in_rrect(x, y, x0, y0, x1, y1, r):
    if x < x0 or x > x1 or y < y0 or y > y1:
        return False
    cx = min(max(x, x0 + r), x1 - r)
    cy = min(max(y, y0 + r), y1 - r)
    return (x - cx) ** 2 + (y - cy) ** 2 <= r * r

def in_poly(x, y, pts):
    inside = False
    j = len(pts) - 1
    for i in range(len(pts)):
        xi, yi = pts[i]; xj, yj = pts[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            inside = not inside
        j = i
    return inside

def shapes(small):
    """The mark in a 256 unit square: a blue sign, its white inner border, a white road narrowing to the horizon, blue lane dashes."""
    if small:
        return [
            (BLUE, lambda x, y: in_rrect(x, y, 0, 0, 256, 256, 44)),
            (WHITE, lambda x, y: in_rrect(x, y, 11, 11, 245, 245, 39) and not in_rrect(x, y, 29, 29, 227, 227, 21)),
            (WHITE, lambda x, y: in_poly(x, y, [(56, 212), (200, 212), (144, 58), (112, 58)])),
            (BLUE, lambda x, y: in_poly(x, y, [(120, 212), (136, 212), (134, 168), (122, 168)])),
        ]
    dashes = [[(123, 206), (133, 206), (132, 180), (124, 180)], [(124.5, 164), (131.5, 164), (130.8, 142), (125.2, 142)],
              [(125.6, 128), (130.4, 128), (129.9, 112), (126.1, 112)], [(126.4, 100), (129.6, 100), (129.3, 88), (126.7, 88)]]
    out = [
        (BLUE, lambda x, y: in_rrect(x, y, 6, 6, 250, 250, 48)),
        (WHITE, lambda x, y: in_rrect(x, y, 19, 19, 237, 237, 39) and not in_rrect(x, y, 29, 29, 227, 227, 29)),
        (WHITE, lambda x, y: in_poly(x, y, [(58, 206), (198, 206), (141, 62), (115, 62)])),
    ]
    for d in dashes:
        out.append((BLUE, (lambda pts: lambda x, y: in_poly(x, y, pts))(d)))
    return out

def render(size, small):
    layers = shapes(small)
    n = 4
    scale = 256.0 / size
    pixels = []
    for py in range(size):
        row = []
        for px in range(size):
            r = g = b = a = 0.0
            for sy in range(n):
                for sx in range(n):
                    x = (px + (sx + 0.5) / n) * scale
                    y = (py + (sy + 0.5) / n) * scale
                    colour = None
                    for fill, test in layers:
                        if test(x, y):
                            colour = fill
                    if colour:
                        r += colour[0]; g += colour[1]; b += colour[2]; a += 255
            count = n * n
            if a == 0:
                row.append((0, 0, 0, 0))
            else:
                # Colours averaged over the covered samples only (straight alpha).
                covered = a / 255
                row.append((round(r / covered), round(g / covered), round(b / covered), round(a / count)))
        pixels.append(row)
    return pixels

def png(pixels):
    size = len(pixels)
    raw = b"".join(b"\x00" + bytes(c for p in row for c in p) for row in pixels)
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))

def dib(pixels):
    """A 32-bit icon image: BITMAPINFOHEADER with doubled height, bottom-up BGRA rows, then an all-zero AND mask."""
    size = len(pixels)
    header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    body = b"".join(bytes((p[2], p[1], p[0], p[3])) for row in reversed(pixels) for p in row)
    mask_row = ((size + 31) // 32) * 4
    return header + body + b"\x00" * (mask_row * size)

def ico(images):
    entries = b""
    data = b""
    offset = 6 + 16 * len(images)
    for size, blob in images:
        entries += struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(blob), offset)
        data += blob
        offset += len(blob)
    return struct.pack("<HHH", 0, 1, len(images)) + entries + data

if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    images = []
    for size in (16, 20, 24, 32, 40, 48, 64, 256):
        pixels = render(size, size <= 24)
        open(os.path.join(out, "icon-%d.png" % size), "wb").write(png(pixels))
        # Small sizes as bitmaps (what every Windows version reads), the large one as PNG.
        images.append((size, png(pixels) if size == 256 else dib(pixels)))
    open(os.path.join(out, "app.ico"), "wb").write(ico(images))
    print("written to", out)
