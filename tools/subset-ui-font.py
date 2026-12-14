from pathlib import Path
import sys
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

# Rebuild only when the shipped Chinese UI copy changes.
app = Path(__file__).resolve().parents[1] / "src" / "Touchpad2Tablet.App"
chars = {ord(c) for folder in (app, app.parent / "Touchpad2Tablet.Core")
         for pattern in ("*.xaml", "*.cs") for path in folder.rglob(pattern)
         if not {"bin", "obj"}.intersection(path.parts)
         for c in path.read_text(encoding="utf-8-sig") if 0x3000 <= ord(c) <= 0x9fff or 0xff01 <= ord(c) <= 0xff60}
font = TTFont(sys.argv[1], recalcTimestamp=False)
options = subset.Options()
options.layout_features = []
options.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
sub = subset.Subsetter(options=options)
sub.populate(unicodes=chars | set(range(32, 127)))
sub.subset(font)
instantiateVariableFont(font, {"wght": 550}, inplace=True)
for record in font["name"].names:
    value = {1:"T2T Song",2:"Regular",3:"T2T Song UI 1.0",4:"T2T Song",6:"T2TSong-Regular"}.get(record.nameID)
    if value:
        record.string = value.encode(record.getEncoding())
font["OS/2"].usWeightClass = 400
font.save(app / "Assets" / "T2TSong.ttf")
print(len(chars), "requested,", len(font.getBestCmap()), "available")
