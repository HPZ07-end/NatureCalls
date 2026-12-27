#!/usr/bin/env python3
"""Regenerate the HUD pictograms: SVG in ArtSource/Hud, 256 px PNG in Assets/Resources/Hud.

Every glyph is drawn twice, dark and wide first, then cream, so it reads on any background.
Rasterising uses AppKit through `swift`, so run this on macOS. Item icons are not drawn here:
ItemIcons renders those from the item's own model at runtime.
"""
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
SVG, PNG = ROOT / "ArtSource/Hud", ROOT / "Assets/Resources/Hud"
INK, PAPER = "#2a1626", "#fff3d9"


def line(d, width=20):
    return ("line", d, width)


def fill(d, width=10):
    return ("fill", d, width)


GLYPHS = {
    # Back of the right hand, thumb on the left. The HUD mirrors it for the left hand.
    "hand": [line("M98 128 L84 58", 30), line("M126 120 L126 38", 30), line("M154 124 L166 52", 30),
             line("M178 142 L202 88", 27), line("M92 188 L46 138", 30),
             fill("M84 130 Q130 108 192 136 Q198 188 168 222 Q128 238 98 218 Q76 186 84 130 Z", 14)],
    "check": [line("M44 136 L104 196 L212 68", 30)],
    "grab": [line("M128 168 L128 48"), line("M80 94 L128 44 L176 94"), line("M48 160 L48 212 L208 212 L208 160")],
    "drop": [line("M128 36 L128 160"), line("M80 112 L128 162 L176 112"), line("M44 212 L212 212")],
    "throw": [line("M36 204 Q88 40 196 112"), line("M200 50 L204 118 L138 124"), line("M36 204 L36 204", 40)],
    "use": [line("M116 214 L116 104", 34), line("M116 150 L172 164 L168 214", 34), fill("M98 150 L188 160 L180 222 L104 222 Z"),
            line("M116 62 L116 30", 16), line("M66 82 L42 58", 16), line("M166 82 L190 58", 16)],
    "sweep": [fill("M92 84 Q92 60 128 60 Q164 60 164 84 L164 172 Q164 196 128 196 Q92 196 92 172 Z"),
              line("M58 104 L30 128 L58 152", 18), line("M198 104 L226 128 L198 152", 18),
              line("M104 34 L128 12 L152 34", 18), line("M104 222 L128 244 L152 222", 18)],
    # A flat blade lifting a dried crust.
    "scrape": [line("M206 40 L142 126", 30), fill("M108 100 L172 148 L104 206 L64 176 Z", 14), line("M32 222 L224 222", 18),
               line("M36 190 L52 160", 16)],
    "swap": [line("M48 92 L204 92"), line("M162 48 L208 92 L162 134"), line("M208 170 L52 170"), line("M94 128 L48 170 L94 214")],
    "wait": [line("M64 36 L192 36"), line("M64 220 L192 220"), line("M80 40 Q80 96 128 128 Q176 96 176 40", 16),
             line("M80 216 Q80 160 128 128 Q176 160 176 216", 16), fill("M96 206 Q128 162 160 206 Z")],
    # What a task step asks the hands to do.
    "wipe": [fill("M84 40 L172 40 L186 122 L70 122 Z", 16), line("M36 188 L220 188"),
             line("M72 152 L34 188 L72 224"), line("M184 152 L222 188 L184 224")],
    # Into its place, as opposed to "drop", which only puts the thing down.
    "fit": [line("M128 32 L128 140"), line("M84 98 L128 142 L172 98"), line("M44 116 L44 212 L212 212 L212 116")],
    "turn": [line("M186 74 A78 78 0 1 0 206 132", 24), line("M194 22 L192 80 L134 78", 24)],
    "pour": [fill("M40 84 L118 34 L166 108 L88 158 Z", 14), line("M150 62 L186 86", 24), line("M202 130 L202 142", 24),
             line("M202 184 L202 196", 24), line("M160 176 L160 188", 24)],
    "look": [line("M28 128 Q128 28 228 128 Q128 228 28 128 Z"), fill("M100 128 A28 28 0 1 0 156 128 A28 28 0 1 0 100 128 Z")],
    "open": [line("M128 48 L128 208", 14), line("M96 128 L34 128"), line("M68 92 L32 128 L68 164"),
             line("M160 128 L222 128"), line("M188 92 L224 128 L188 164")],
    "close": [line("M128 48 L128 208", 14), line("M30 128 L92 128"), line("M60 92 L96 128 L60 164"),
              line("M226 128 L164 128"), line("M196 92 L160 128 L196 164")],
    "align": [line("M128 36 L128 220"), line("M36 128 L220 128"), line("M100 62 L128 34 L156 62", 18), line("M100 194 L128 222 L156 194", 18),
              line("M62 100 L34 128 L62 156", 18), line("M194 100 L222 128 L194 156", 18)],
    # The summons to the tasks, and the seal coming down.
    "bell": [fill("M128 44 Q72 48 70 118 Q70 160 44 184 L212 184 Q186 160 186 118 Q184 48 128 44 Z", 14), line("M128 26 L128 44", 22),
             line("M108 216 Q128 236 148 216", 22)],
    "stamp": [fill("M104 40 L152 40 L146 112 L190 128 L190 160 L66 160 L66 128 L110 112 Z", 14), line("M44 214 L212 214", 24)],
    "cancel": [line("M64 64 L192 192", 28), line("M192 64 L64 192", 28)],
    "lock": [line("M84 116 L84 84 Q84 38 128 38 Q172 38 172 84 L172 116", 22), fill("M58 116 L198 116 L198 214 L58 214 Z", 18)],
    "unlock": [line("M84 116 L84 76 Q84 30 128 30 Q168 30 172 64", 22), fill("M58 116 L198 116 L198 214 L58 214 Z", 18)],
}


def draw(parts, color, extra):
    out = []
    for kind, d, width in parts:
        body = color if kind == "fill" else "none"
        out.append(f'<path d="{d}" fill="{body}" stroke="{color}" stroke-width="{width + extra}" '
                   'stroke-linecap="round" stroke-linejoin="round"/>')
    return "\n".join(out)


def svg(body):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">\n{body}\n</svg>\n'


def main():
    SVG.mkdir(parents=True, exist_ok=True)
    PNG.mkdir(parents=True, exist_ok=True)
    images = {name: draw(parts, INK, 16) + "\n" + draw(parts, PAPER, 0) for name, parts in GLYPHS.items()}
    # White, so the HUD can tint them.
    images["ring"] = '<circle cx="128" cy="128" r="106" fill="none" stroke="#fff" stroke-width="22"/>'
    images["rays"] = "".join(f'<path d="M128 128 L{116} 4 L{140} 4 Z" fill="#fff" fill-opacity="{.9 if i % 2 else .5}" '
                             f'transform="rotate({i * 30} 128 128)"/>' for i in range(12))
    images["disc"] = '<circle cx="128" cy="128" r="122" fill="#fff"/>'
    images["key"] = (f'<rect x="10" y="10" width="236" height="236" rx="52" fill="{INK}"/>'
                     '<rect x="24" y="24" width="208" height="208" rx="40" fill="#cdb98f"/>'
                     f'<rect x="24" y="24" width="208" height="180" rx="40" fill="{PAPER}"/>')
    for name, body in images.items():
        (SVG / f"{name}.svg").write_text(svg(body))
    script = '''import AppKit
for name in CommandLine.arguments.dropFirst(3) {
  let image = NSImage(contentsOfFile: CommandLine.arguments[1] + "/" + name + ".svg")!
  let bits = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: 256, pixelsHigh: 256, bitsPerSample: 8, samplesPerPixel: 4,
    hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
  NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: bits)
  image.draw(in: NSRect(x: 0, y: 0, width: 256, height: 256))
  try! bits.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: CommandLine.arguments[2] + "/" + name + ".png"))
}
'''
    with tempfile.TemporaryDirectory() as folder:
        code = Path(folder) / "raster.swift"
        code.write_text(script)
        subprocess.run(["swift", str(code), str(SVG), str(PNG), *images], check=True)
    print(f"{len(images)} glyphs written to {PNG.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
