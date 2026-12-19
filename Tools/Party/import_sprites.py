"""Usage: python3 Tools/Party/import_sprites.py <파티_도트_스프라이트.zip> [--check]"""
import argparse
import json
from pathlib import Path
import re
import struct
import uuid
import zipfile


ROOT = Path(__file__).resolve().parents[2]
SPRITES = ROOT / "Assets/Sprites"
TARGET = SPRITES / "Resources/PartySprites"


def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, f"houseparty/sprites/{name}").hex


def simple_meta(name, folder=False):
    importer = "folderAsset: yes\nDefaultImporter" if folder else "TextScriptImporter"
    return (f"fileFormatVersion: 2\nguid: {guid(name)}\n{importer}:\n"
            "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")


def atlas_meta(sheet, rows, height):
    # Retain this project's texture importer version and platform settings.
    sample = (SPRITES / "Temp/Ghost/Ghost_Back.png.meta").read_text()
    header = sample[sample.index("  externalObjects:"):sample.index("    - serializedVersion: 2\n      name:")]
    footer = sample[sample.index("\n    outline: []\n") + 1:sample.index("    nameFileIdTable:")]
    header = (header.replace("maxTextureSize: 2048", "maxTextureSize: 4096")
              .replace("textureCompression: 1", "textureCompression: 0")
              .replace("filterMode: 1", "filterMode: 0").replace("spriteMeshType: 1", "spriteMeshType: 0")
              .replace("spriteGenerateFallbackPhysicsShape: 1", "spriteGenerateFallbackPhysicsShape: 0")
              .replace("spritePixelsToUnits: 100", "spritePixelsToUnits: 32" if sheet == "ghost" else "spritePixelsToUnits: 40"))
    ids, slices, names = [], [], []
    for row in rows:
        for i in range(8):
            name = f"{row['clip']}_{row['direction']}_{i}"
            key = int(guid(f"{sheet}/{name}")[:16], 16) & ((1 << 63) - 1)
            ids.append(f"  - first:\n      213: {key}\n    second: {name}\n")
            names.append(f"      {name}: {key}\n")
            slices.append(f"""    - serializedVersion: 2
      name: {name}
      rect:
        serializedVersion: 2
        x: {i * 48}
        y: {height - (row['row'] + 1) * 48}
        width: 48
        height: 48
      alignment: 9
      pivot: {{x: 0.5, y: 0.083333336}}
      border: {{x: 0, y: 0, z: 0, w: 0}}
      customData: 
      outline: []
      physicsShape: []
      tessellationDetail: -1
      bones: []
      spriteID: {format(key, '016x')[::-1]}0800000000000000
      internalID: {key}
      vertices: []
      indices: 
      edges: []
      weights: []
""")
    return (f"fileFormatVersion: 2\nguid: {guid(sheet + '.png')}\nTextureImporter:\n  internalIDToNameTable:\n"
            + "".join(ids) + header + "".join(slices) + footer + "    nameFileIdTable:\n"
            + "".join(names) + sample[sample.index("  mipmapLimitGroupName:"):])


def convert(archive, sheet):
    path = "AfterPartySprites/Atlas/" + sheet
    png = archive.read(path + ".png")
    source = json.loads(archive.read(path + ".json"))
    width, height = struct.unpack(">II", png[16:24])
    rows = []
    seen = set()
    if (source["id"] != sheet or source["cellSize"] != [48, 48] or source["pivotFromTopLeft"] != [24, 44]
            or source["columns"] != 8 or (width, height) != (384, len(source["rows"]) * 48) or height > 4096):
        raise ValueError(f"{sheet}: unexpected atlas dimensions or pivot")
    for n, row in enumerate(source["rows"]):
        key = (row["clip"], row["direction"])
        if (key in seen or not re.fullmatch("[a-z_]+", key[0]) or key[1] not in {"up", "down", "left", "right"}
                or row["row"] != n or row["fps"] <= 0 or not isinstance(row["loop"], bool)
                or [frame["rect"] for frame in row["frames"]] != [[48*i, 48*n, 48, 48] for i in range(8)]):
            raise ValueError(f"{sheet}: invalid animation row {n}")
        seen.add(key)
        data = {field: row[field] for field in ("row", "clip", "direction", "fps", "loop")}
        if sheet == "ghost":
            data["actionCodes"] = row["actionCodes"]
        rows.append(data)
    if sheet == "ghost" and {code for row in rows for code in row["actionCodes"]} != {f"O{i:02}" for i in range(1, 15)}:
        raise ValueError("Expected ghost actions O01 through O14")
    clips = sheet + "_clips.json"
    index = '{"rows":[\n' + ",\n".join(json.dumps(r) for r in rows) + "\n]}\n"
    return {sheet + ".png": png, sheet + ".png.meta": atlas_meta(sheet, rows, height),
            clips: index, clips + ".meta": simple_meta(clips)}, len(rows)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("zip")
    parser.add_argument("--check", action="store_true", help="Compare existing assets without writing")
    args = parser.parse_args()
    outputs = {str(folder) + ".meta": simple_meta(folder.name, True) for folder in (TARGET.parent, TARGET)}
    count = 0
    with zipfile.ZipFile(args.zip) as archive:
        for sheet in ("dylan", "ghost", "jamie", "jess", "max", "noah"):
            files, length = convert(archive, sheet)
            outputs.update({str(TARGET / name): data for name, data in files.items()})
            count += length
    if not args.check:
        TARGET.mkdir(parents=True, exist_ok=True)
    for path, content in outputs.items():
        file = Path(path)
        data = content if isinstance(content, bytes) else content.encode("utf-8")
        if not args.check:
            file.write_bytes(data)
        if file.read_bytes() != data:
            raise ValueError(f"Asset mismatch: {file}")
    print(f"Verified 6 sheets, {count} directional clips, {count * 8} sprite frames")


if __name__ == "__main__":
    main()
