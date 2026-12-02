"""Writes narration .txt and .srt for both promo videos, timed to the scenes in src/Promo.tsx (beats of the song).

Usage: python scripts/make-narration.py youtube
"""
import json
import os
import sys

out = sys.argv[1] if len(sys.argv) > 1 else 'youtube'
beat = json.load(open(os.path.join(out, '..', 'src', 'beat.json')))
spb = 60 / beat['bpm']


def t(n):
    return round(beat['firstBeat'] + n * spb, 3)


LANDSCAPE = [
    (0, 4, "Image Lightbox."),
    (4, 8, "Thousands of photos. One afternoon."),
    (8, 12, "Look. Decide. Next."),
    (12, 20, "Point it at a folder. Every photo under it shows up, subfolders too."),
    (20, 28, "Forty thumbnails at a glance, or four up close."),
    (28, 36, "Click a photo for its camera, exposure, date and GPS."),
    (36, 44, "Star a folder to keep it. Control D lists your favorites."),
    (44, 54, "Photos in iCloud or OneDrive stay in the cloud. Nothing downloads until you press G."),
    (54, 64, "Every file is checked for duplicates, wrong extensions and dates that don't match."),
    (64, 74, "Same photo twice? K keeps this one and sends its twin to the Recycle Bin."),
    (74, 84, "Blurred. Too dark. Seen it. Delete is one key per photo."),
    (84, 92, "X fixes a wrong extension. T sets the file date to the date taken."),
    (92, 100, "M moves the keepers to their own folder. C copies them."),
    (100, 108, "F2 renames. Right-click for every action and its key."),
    (108, 118, "Enter for full screen. The arrow keys step through, and every key still works."),
    (118, 128, "L shows where it was taken, and the map follows you to the next photo."),
    (128, 134, "Movies show a frame. Enter plays them."),
    (134, 144, "One key for every decision."),
    (144, 150, "Free and open source, under the MIT license."),
    (150, 156, "Image Lightbox. Look. Decide. Next."),
    (156, 166, "Download it free from GitHub. The link is in the description."),
]

SHORT = [
    (0, 5, "Image Lightbox. Thousands of photos. One afternoon."),
    (5, 9, "Look. Decide. Next."),
    (9, 17, "Point it at a folder, and every photo under it shows up."),
    (17, 25, "It finds duplicates, wrong extensions and dates that don't match."),
    (25, 33, "Same photo twice? K keeps one and bins the other."),
    (33, 41, "Blurred. Too dark. Delete is one key per photo."),
    (41, 49, "X fixes the extension. T fixes the date."),
    (49, 57, "Enter for full screen, and the arrow keys step through."),
    (57, 64, "iCloud and OneDrive photos stay in the cloud."),
    (64, 74, "Free and open source. The link is in the description."),
]


def stamp(s, srt):
    h, rem = divmod(s, 3600)
    m, sec = divmod(rem, 60)
    if srt:
        return f"{int(h):02}:{int(m):02}:{int(sec):02},{int(round((sec % 1) * 1000)):03}"
    return f"{int(m):02}:{int(sec):02}"


def write(name, scenes):
    txt, srt = [], []
    for i, (a, b, text) in enumerate(scenes, 1):
        start = (0.3 if a == 0 else t(a) + 0.3)
        words = len(text.split())
        end = min(t(b) - 0.25, start + words / 2.5 + 0.8)
        assert words / 2.6 < t(b) - start, f"too long for its scene: {text}"
        txt.append(f"{i:02}\t{stamp(start, False)}\t{text}")
        srt.append(f"{i}\n{stamp(start, True)} --> {stamp(end, True)}\n{text}\n")
    open(os.path.join(out, name + '.txt'), 'w', encoding='utf-8').write('\n'.join(txt) + '\n')
    open(os.path.join(out, name + '.srt'), 'w', encoding='utf-8').write('\n'.join(srt))


write('narration', LANDSCAPE)
write('narration-short', SHORT)
print('ok')
