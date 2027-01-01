"""Rebuild the multi-resolution Windows icon with uv run --with resvg-py build_icon.py."""
from pathlib import Path
import struct
import xml.etree.ElementTree as ET
import resvg_py

here = Path(__file__).resolve().parent
assets = here.parents[1] / "mac/Pulse.icon/Assets"


def shape(name):
    return ET.parse(assets / f"{name}.svg").getroot()[0].attrib["d"]


def render(size):
    radius = 220 if size > 24 else 180
    weight = 24 if size <= 24 else 0
    svg = f"""<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 1024 1024">
      <defs>
        <clipPath id="tile"><rect x="32" y="32" width="960" height="960" rx="{radius}"/></clipPath>
        <linearGradient id="blue" x2="25%" y2="100%">
          <stop stop-color="#507BFF"/><stop offset="1" stop-color="#0A208A"/>
        </linearGradient>
        <linearGradient id="green" x2="0%" y2="100%">
          <stop stop-color="#00D4B2"/><stop offset="1" stop-color="#007BA7"/>
        </linearGradient>
      </defs>
      <g clip-path="url(#tile)">
        <rect width="1024" height="1024" fill="url(#blue)"/>
        <path d="{shape('Tide')}" fill="#008BCB"/>
        <path d="{shape('Crest')}" fill="url(#green)"/>
        <path d="{shape('Pulse')}" transform="translate(0 18)" fill="#002655" opacity=".2"/>
        <path d="{shape('Pulse')}" fill="white" stroke="white" stroke-width="{weight}" stroke-linejoin="round"/>
      </g>
    </svg>"""
    return resvg_py.svg_to_bytes(svg_string=svg)


sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
directory = bytearray(struct.pack("<HHH", 0, 1, len(sizes)))
images = bytearray()
for size in sizes:
    png = render(size)
    offset = 6 + len(sizes) * 16 + len(images)
    directory.extend(struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(png), offset))
    images.extend(png)
(here / "Pulse.ico").write_bytes(directory + images)
