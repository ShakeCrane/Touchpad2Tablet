"""Build the Latin text face from the Google Fonts Source Serif 4 variable TTF."""
from pathlib import Path
import sys
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

font = TTFont(sys.argv[1], recalcTimestamp=False)
instantiateVariableFont(font, {"wght": 475, "opsz": 15}, inplace=True)
options = subset.Options()
options.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
sub = subset.Subsetter(options=options)
sub.populate(unicodes=set(range(32, 384)) | set(range(0x2000, 0x2070)) | {0x2192, 0x2212})
sub.subset(font)
for record in font["name"].names:
    value = {1: "T2T Text", 2: "Regular", 3: "T2T Text 1.0", 4: "T2T Text", 6: "T2TText-Regular"}.get(record.nameID)
    if value:
        record.string = value.encode(record.getEncoding())
font["OS/2"].usWeightClass = 400
font.save(Path(__file__).resolve().parents[1] / "src/Touchpad2Tablet.App/Assets/T2TText.ttf")
