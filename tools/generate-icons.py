#!/usr/bin/env python3
"""Generate the FishGo icon set as MAUI-ready SVG files.

Why this script exists
----------------------
MAUI's SVG rasteriser (via .NET resizetizer) does not understand the CSS
`currentColor` keyword. Icon packs exported from Lucide/Feather ship with
`stroke="currentColor"`, so they compile to fully transparent PNGs - the
icon "loads" but nothing is visible. This script rewrites every icon with an
explicit stroke colour and emits the tone variants the UI needs, because a
MAUI Image cannot be tinted at runtime without CommunityToolkit.

Usage:  python3 tools/generate-icons.py
Output: CSharp-Mobile-Development/MobileApp/Resources/Images/FishGoIcons/*.svg

Every file name is lowercase with underscores only, which is what Android
resource names and MAUI's generated resource dictionary expect.
"""

import os
import pathlib

REPO = pathlib.Path(__file__).resolve().parent.parent
OUT = (
    REPO
    / "CSharp-Mobile-Development"
    / "MobileApp"
    / "Resources"
    / "Images"
    / "FishGoIcons"
)

# ---------------------------------------------------------------------------
# Palette - keep in sync with Resources/Styles/Colors.xaml
# ---------------------------------------------------------------------------
TONES = {
    "navy": "#0B3B54",
    "teal": "#0E7C86",
    "muted": "#93A6AF",
    "white": "#FFFFFF",
    "danger": "#C2453D",
    "sand": "#B07B3D",
}

# ---------------------------------------------------------------------------
# Shapes: 24x24 viewBox, stroke based (Lucide geometry)
# ---------------------------------------------------------------------------
PATHS = {
    "home": '<path d="M15 21v-8a1 1 0 0 0-1-1h-4a1 1 0 0 0-1 1v8"/>'
    '<path d="M3 10a2 2 0 0 1 .709-1.528l7-6a2 2 0 0 1 2.582 0l7 6A2 2 0 0 1 21 10v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',
    "fish": '<path d="M6.5 12c.94-3.46 4.94-6 8.5-6s6.06 2.54 7 6c-.94 3.47-3.44 6-7 6s-7.56-2.53-8.5-6"/>'
    '<path d="M18 12v.5"/>'
    '<path d="M16 17.93a9.77 9.77 0 0 1 0-11.86"/>'
    '<path d="M7 10.67C7 8 5.58 5.97 2.73 5.5c-1 1.5-1 5 .23 6.5-1.24 1.5-1.24 5-.23 6.5C5.58 18.03 7 16 7 13.33"/>'
    '<path d="M10.46 7.26C10.2 5.88 9.17 4.24 8 3h5.8a2 2 0 0 1 1.98 1.67l.23 1.4"/>'
    '<path d="m16.01 17.93-.23 1.4A2 2 0 0 1 13.8 21H9.5a5.96 5.96 0 0 0 1.49-3.98"/>',
    "basket": '<path d="m15 11-1 9"/><path d="m19 11-4-7"/><path d="M2 11h20"/>'
    '<path d="m3.5 11 1.6 7.4a2 2 0 0 0 2 1.6h9.8a2 2 0 0 0 2-1.6l1.7-7.4"/>'
    '<path d="M4.5 15.5h15"/><path d="m5 11 4-7"/><path d="m9 11 1 9"/>',
    "orders": '<path d="M4 2v20l2-1 2 1 2-1 2 1 2-1 2 1 2-1 2 1V2l-2 1-2-1-2 1-2-1-2 1-2-1-2 1Z"/>'
    '<path d="M14 8H8"/><path d="M16 12H8"/><path d="M13 16H8"/>',
    "user": '<path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/>',
    "heart": '<path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z"/>',
    "chart": '<path d="M12 16v5"/><path d="M16 14.639V21"/><path d="M20 10.656V21"/>'
    '<path d="m22 3-8.646 8.646a.5.5 0 0 1-.708 0L9.354 8.354a.5.5 0 0 0-.707 0L2 15"/>'
    '<path d="M4 18.463V21"/><path d="M8 14.656V21"/>',
    "search": '<circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/>',
    "cart": '<circle cx="8" cy="21" r="1"/><circle cx="19" cy="21" r="1"/>'
    '<path d="M2.05 2.05h2l2.66 12.42a2 2 0 0 0 2 1.58h9.78a2 2 0 0 0 1.95-1.57l1.65-7.43H5.12"/>',
    "camera": '<path d="M14.5 4h-5L7 7H4a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V9a2 2 0 0 0-2-2h-3l-2.5-3z"/>'
    '<circle cx="12" cy="13" r="3"/>',
    "image": '<rect width="18" height="18" x="3" y="3" rx="2" ry="2"/>'
    '<circle cx="9" cy="9" r="2"/>'
    '<path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21"/>',
    "mail": '<rect width="20" height="16" x="2" y="4" rx="2"/>'
    '<path d="m22 7-8.97 5.7a1.94 1.94 0 0 1-2.06 0L2 7"/>',
    "lock": '<rect width="18" height="11" x="3" y="11" rx="2" ry="2"/>'
    '<path d="M7 11V7a5 5 0 0 1 10 0v4"/>',
    "eye": '<path d="M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0"/>'
    '<circle cx="12" cy="12" r="3"/>',
    "eye-off": '<path d="M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49"/>'
    '<path d="M14.084 14.158a3 3 0 0 1-4.242-4.242"/>'
    '<path d="M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143"/>'
    '<path d="m2 2 20 20"/>',
    "pin": '<path d="M20 10c0 6-8 12-8 12s-8-6-8-12a8 8 0 0 1 16 0Z"/><circle cx="12" cy="10" r="3"/>',
    "bell": '<path d="M10.268 21a2 2 0 0 0 3.464 0"/>'
    '<path d="M3.262 15.326A1 1 0 0 0 4 17h16a1 1 0 0 0 .74-1.673C19.41 13.956 18 12.499 18 8A6 6 0 0 0 6 8c0 4.499-1.411 5.956-2.738 7.326"/>',
    "chevron-right": '<path d="m9 18 6-6-6-6"/>',
    "chevron-left": '<path d="m15 18-6-6 6-6"/>',
    "chevron-down": '<path d="m6 9 6 6 6-6"/>',
    "arrow-right": '<path d="M5 12h14"/><path d="m12 5 7 7-7 7"/>',
    "plus": '<path d="M5 12h14"/><path d="M12 5v14"/>',
    "minus": '<path d="M5 12h14"/>',
    "check": '<path d="M20 6 9 17l-5-5"/>',
    "x": '<path d="M18 6 6 18"/><path d="m6 6 12 12"/>',
    "refresh": '<path d="M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8"/><path d="M3 3v5h5"/>',
    "truck": '<path d="M14 18V6a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2v11a1 1 0 0 0 1 1h2"/>'
    '<path d="M15 18H9"/>'
    '<path d="M19 18h2a1 1 0 0 0 1-1v-3.65a1 1 0 0 0-.22-.624l-3.48-4.35A1 1 0 0 0 17.52 8H14"/>'
    '<circle cx="17" cy="18" r="2"/><circle cx="7" cy="18" r="2"/>',
    "clock": '<circle cx="12" cy="12" r="10"/><path d="M12 6v6l4 2"/>',
    "package": '<path d="m7.5 4.27 9 5.15"/>'
    '<path d="M21 8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16Z"/>'
    '<path d="m3.3 7 8.7 5 8.7-5"/><path d="M12 22V12"/>',
    "pencil": '<path d="M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497z"/>'
    '<path d="m15 5 4 4"/>',
    "trash": '<path d="M3 6h18"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6"/>'
    '<path d="M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"/>',
    "star": '<path d="M11.525 2.295a.53.53 0 0 1 .95 0l2.31 4.679a2.123 2.123 0 0 0 1.595 1.16l5.166.756a.53.53 0 0 1 .294.904l-3.736 3.638a2.123 2.123 0 0 0-.611 1.878l.882 5.14a.53.53 0 0 1-.771.56l-4.618-2.428a2.122 2.122 0 0 0-1.973 0L6.396 21.01a.53.53 0 0 1-.77-.56l.881-5.139a2.122 2.122 0 0 0-.611-1.879L2.16 9.795a.53.53 0 0 1 .294-.906l5.165-.755a2.122 2.122 0 0 0 1.597-1.16z"/>',
    "logout": '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><path d="m16 17 5-5-5-5"/><path d="M21 12H9"/>',
    "store": '<path d="M4 12v8a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-8"/>'
    '<path d="M15 22v-4a2 2 0 0 0-2-2h-2a2 2 0 0 0-2 2v4"/>'
    '<path d="M2 7h20"/>'
    '<path d="m2 7 4.41-4.41A2 2 0 0 1 7.83 2h8.34a2 2 0 0 1 1.42.59L22 7"/>'
    '<path d="M22 7v3a2 2 0 0 1-2 2 2.7 2.7 0 0 1-1.59-.63.7.7 0 0 0-.82 0A2.7 2.7 0 0 1 16 12a2.7 2.7 0 0 1-1.59-.63.7.7 0 0 0-.82 0A2.7 2.7 0 0 1 12 12a2.7 2.7 0 0 1-1.59-.63.7.7 0 0 0-.82 0A2.7 2.7 0 0 1 8 12a2.7 2.7 0 0 1-1.59-.63.7.7 0 0 0-.82 0A2.7 2.7 0 0 1 4 12a2 2 0 0 1-2-2V7"/>',
    "calendar": '<path d="M8 2v4"/><path d="M16 2v4"/><rect width="18" height="18" x="3" y="4" rx="2"/><path d="M3 10h18"/>',
    "filter": '<line x1="21" x2="14" y1="4" y2="4"/><line x1="10" x2="3" y1="4" y2="4"/>'
    '<line x1="21" x2="12" y1="12" y2="12"/><line x1="8" x2="3" y1="12" y2="12"/>'
    '<line x1="21" x2="16" y1="20" y2="20"/><line x1="12" x2="3" y1="20" y2="20"/>'
    '<line x1="14" x2="14" y1="2" y2="6"/><line x1="8" x2="8" y1="10" y2="14"/><line x1="16" x2="16" y1="18" y2="22"/>',
    "wallet": '<path d="M19 7V4a1 1 0 0 0-1-1H5a2 2 0 0 0 0 4h15a1 1 0 0 1 1 1v4h-3a2 2 0 0 0 0 4h3a1 1 0 0 0 1-1v-2a1 1 0 0 0-1-1"/>'
    '<path d="M3 5v14a2 2 0 0 0 2 2h15a1 1 0 0 0 1-1v-4"/>',
}

# Which tones each icon needs. Nav icons get all three states; hero icons get
# a white copy; everything else ships in navy only.
TONES_BY_ICON = {
    "home": ["navy", "teal", "muted", "white"],
    "orders": ["navy", "teal", "muted", "white"],
    "fish": ["navy", "teal", "muted", "white"],
    "user": ["navy", "teal", "muted", "white"],
    "heart": ["navy", "teal", "muted", "white"],
    "chart": ["navy", "teal", "muted", "white"],
    "cart": ["navy", "teal", "muted", "white"],
    "search": ["navy", "muted", "white"],
    "basket": ["navy", "teal", "muted", "white"],
    "camera": ["navy", "muted"],
    "image": ["navy", "muted"],
    "mail": ["muted", "navy"],
    "lock": ["muted", "navy"],
    "eye": ["muted", "navy"],
    "eye-off": ["muted", "navy"],
    "pin": ["navy", "muted", "white"],
    "bell": ["navy", "muted", "white"],
    "chevron-right": ["navy", "muted", "white"],
    "chevron-left": ["navy", "white"],
    "chevron-down": ["navy", "muted"],
    "arrow-right": ["navy", "teal", "white"],
    "check": ["navy", "teal", "white"],
    "truck": ["navy", "teal", "white"],
    "clock": ["navy", "sand", "white"],
    "package": ["navy", "teal"],
    "pencil": ["navy", "teal"],
    "trash": ["navy", "danger"],
    "star": ["navy", "sand"],
    "logout": ["navy", "danger"],
    "store": ["navy", "teal", "muted", "white"],
    "refresh": ["navy", "teal", "white"],
    "calendar": ["navy", "muted"],
    "filter": ["navy", "teal", "muted"],
    "wallet": ["navy", "teal"],
    "plus": ["navy", "teal", "white"],
    "minus": ["navy", "muted"],
    "x": ["navy", "muted", "white"],
}

TEMPLATE = (
    '<svg xmlns="http://www.w3.org/2000/svg" width="24" height="24" '
    'viewBox="0 0 24 24" fill="none" stroke="{color}" stroke-width="1.8" '
    'stroke-linecap="round" stroke-linejoin="round">{body}</svg>\n'
)


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)

    # Remove the old currentColor files (and anything we regenerated before).
    for stale in OUT.glob("*.svg"):
        stale.unlink()

    written = 0
    for name, body in PATHS.items():
        for tone in TONES_BY_ICON[name]:
            suffix = "" if tone == "navy" else f"_{tone}"
            filename = f"ic_{name.replace('-', '_')}{suffix}.svg"
            (OUT / filename).write_text(
                TEMPLATE.format(color=TONES[tone], body=body), encoding="utf-8"
            )
            written += 1

    print(f"Wrote {written} icon files to {OUT.relative_to(REPO)}")


if __name__ == "__main__":
    main()
