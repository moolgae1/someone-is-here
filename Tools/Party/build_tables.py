"""Convert the observation workbook and AfterPartySprites archive to Unity JSON."""
import argparse
import csv
import io
import json
from pathlib import Path
import re
import zipfile

import openpyxl

ROOT = Path(__file__).resolve().parents[2]
# Stable bindings to the existing PartyMap. A change in the worksheet order is harmless.
PLACES = {
    "Here": "J10 J14 J30 J51 J62 J63 J64 J65 J71 D10 D51 D60 D61 D72 S03 S11 S30 S50 N11 N14 N16 N17 N18 N19 N41 N44 N45 N46 M01 M10 M12 M32 M21",
    "Hall": "J01 J61", "Kitchen": "J11 J12 J13 J52 J60", "Pong": "J20 D20 S40 N20 M02 M03",
    "Neon": "J40 S31 S32 M13", "Hoodie": "J41", "Sofa": "J42 N01 N02 N10 N12 N30 N47",
    "Stairs": "J50 S60 N40 M20 D31", "Closet": "J53 J54 D50 S63 N42 N43 M22 M23",
    "Rest": "J70", "Guard": "D01 D02 D36", "PhotoEdge": "D40", "Phone": "D30",
    "Outside": "D34 D35", "Hallway": "D70 D71", "Nightstand": "D32", "UpstairsLanding": "D33",
    "Hanger": "N13", "Window": "N15", "DJ": "S01 S02 S10 S61", "Switch": "S20",
    "Bedroom": "S62", "Fridge": "M11 M14", "TableSide": "M30", "Board": "M31",
}
PLACE = {code: key for key, group in PLACES.items() for code in group.split()}
# Includes indirect reactions and state inspections. O13 does not trigger D10 for the ghost.
BINDINGS = {
    "O01": ("Fan", "N10 N11 N12 N17 N18 N19 N40 N41 N44 N45 N46 D70"),
    "O02": ("Speaker", "S01 M10 J14 S11"),
    "O03": ("Speaker", "S10 S60 D50"),
    "O04": ("Bottle", "J13"),
    "O05": ("NeonSwitch", "S20 S30 S31 S32 D40 N30 M13 J40 J41 J42 J50 J51 J52"),
    "O06": ("Chalkboard", "M12 M02 M03 J20 D20 S40 N20"),
    "O07": ("PingPongBallAnchor", "M01 M02 M03 J20 D20 S40 N20 M11 M14 M20 M21 M22 M23 D71 D72"),
    "O08": ("Phone", "N01 J64 D30 D31 D32 D33 D34 D35 D36"),
    "O09": ("RecordDrawer_2F", "D50 D51 S60 S61 S62"),
    "O10": ("Closet_2F", "S62 S63 D50 D51 J54 M23 N43"),
    "O11": ("Hoodie", "N10 N12 N13 N14 N44 N46 J41 J42 J50 J70"),
    "O12": ("KitchenCounter", "J10 J11 J12 J13"),
    "O13": ("Stairs_1F", "D01 D10 D20 D30 D31 D32 D33 D34 D35 D36 D40 D50 D51 D70 D71 D72 J50 J53 M20 M21 M22 S60 S62 N40 N42"),
    "O15": ("FrontDoor", "D34 D35 D36"),
    "O16": ("Hanger", "N12 N13 N14 N44 N46 M11 M14 M20 M21 D71 D72"),
    "O17": ("Fridge", "M11 M14 M20"),
    "O18": ("Window", "N15 N16 N17 N18 N19 N40 N44 N46 N47"),
    "O19": ("Blanket", "N40 N41 N42 N43 N45 N46 N47 D70 D51"),
}
# Ordered by the tie-break rule. Approach, room, open, blocked.
ROUTES = {
    "E1": ("Jamie", "J50", "J53", "J54", "J51", ["흰 티", "얼룩과 사진", "후드티 없는 소파에서 소집"]),
    "E2": ("Max", "M20", "M22", "M23", "M21", ["냉장고 밑의 공", "후드집업이 걸린 옷걸이", "딜런이 외출한 사이 공 굴리기"]),
    "E3": ("Jess", "S60", "S62", "S63", "S61", ["위층 음악", "조용한 거실", "빈 침대 앞에서 덜컹"]),
    "E4": ("Noah", "N40", "N42", "N43", "N41", ["선풍기 다음에 창문", "누적 10분 뒤에도 창문 열어 두기", "담요를 받기 전 딜런의 경기나 외출 이용"]),
}
NEXT = {"J11": "J12", "J12": "J13", "J41": "J42", "J51": "J52", "D30": "D31", "D31": "D32",
        "D32": "D33", "D33": "D34", "D34": "D35", "D35": "D36", "M02": "M03"}
# New actions reuse available poses in the supplied actor atlases.
CLIP_OVERRIDE = {
    "J65": ["talk"], "D32": ["hide_phone"], "D33": ["walk"], "D34": ["walk"],
    "D35": ["idle"], "D36": ["walk"], "D71": ["carry", "give"], "D72": ["give"],
    "M31": ["board"], "M32": ["call"], "M22": ["walk"], "M21": ["blocked", "idle"],
    "M11": ["idle", "walk"], "M14": ["pickup", "walk", "reach"],
    "N13": ["reach"], "N14": ["reach"], "N15": ["listen"], "N16": ["reach"],
    "N17": ["shiver"], "N18": ["reach"], "N19": ["shiver"], "N44": ["reach"],
    "N45": ["blanket_sit"], "N46": ["reach"], "N47": ["blanket_walk"],
}
ACTORS = ("Jamie", "Dylan", "Jess", "Noah", "Max", "Me")
MATCH = {"Jamie": "J20", "Dylan": "D20", "Jess": "S40", "Noah": "N20", "Max": "M01"}


def require(test, message):
    if not test:
        raise ValueError(message)


def number(text, pattern):
    match = re.search(pattern, str(text))
    require(match, f"Cannot extract {pattern} from {text!r}")
    return int(match[1])


def clock(text):
    match = re.search(r"(\d\d):(\d\d)", str(text))
    require(match, f"Expected a clock time, got {text!r}")
    return int(match[1]) * 60 + int(match[2])


def duration(code, value):
    if isinstance(value, int) and value >= 0:
        return ("Fixed" if value else "Instant", value, 0)
    if value in (None, "하위 합계", "자정까지", "자리 비울 때까지", "길이 빌 때까지"):
        return ({None: "Disabled", "하위 합계": "Sequence", "자정까지": "UntilMidnight"}.get(value, "UntilReleased"), 0, 0)
    if code == "N14" and value == "즉시 또는 반납 대기":
        return "WaitForHanger", 0, 0
    if code == "J70":
        return "TravelSleep", number(value, r"이동 (\d+)분"), 0
    if code == "N47":
        first, second = re.findall(r"(\d+)분", value)
        return "ReturnFromFloor", int(first), int(second)
    modes = {"S31": "WaitRange", "S62": "TravelListen", "N41": "StairsOrCloset",
             "M01": "Round", "M21": "StairsOrCloset"}
    pattern = r"(\d+)분" if code in ("N41", "M21") else r"\d+"
    nums = [int(n) for n in re.findall(pattern, str(value))]
    require(code in modes and len(nums) == (1 if code == "M01" else 2), f"{code}: duration {value}")
    if code == "S31":
        nums.reverse()  # Maximum first, minimum second.
    return modes[code], nums[0], nums[1] if len(nums) > 1 else 0


def dialogue(code, text):
    if not text:
        return "", ""
    quoted = re.findall("“([^”]+)”", text)
    if code in ("D10", "D51", "S61", "N12", "N15") and len(quoted) == 2:
        return tuple(quoted)
    if code in ("N01", "N40", "N44") and quoted:
        return quoted[0], ""
    return text, ""


def rows(sheet, columns, first=2, last=None):
    keys = columns.split()
    result = []
    for i, row in enumerate(sheet[first-1:last], first):
        if not any(v is not None for v in row):
            continue
        require(row[0] is not None and len(row) == len(keys), f"Check row {i}: {row}")
        result.append(dict(zip(keys, row)))
    return result


def unique(records, expected):
    ids = [entry["Id"] for entry in records]
    require(len(set(ids)) == len(ids) and set(ids) == set(expected),
            f"Duplicate ID or unexpected IDs: {set(ids) ^ set(expected)}")
    return {r["Id"]: r for r in records}


def convert(source, archive):
    wb = openpyxl.load_workbook(source, read_only=True, data_only=False)
    sheets = {s.title: list(s.values) for s in wb}
    wb.close()
    for name, sheet in sheets.items():
        for i, row in enumerate(sheet, 1):
            require(not any(isinstance(v, str) and v.startswith("=") for v in row),
                    f"{name}!{i}: supply literal values instead of formulas")
    party, actions = [], []
    with zipfile.ZipFile(archive) as z:
        data = z.read("AfterPartySprites/ActionMap.csv").decode("utf-8-sig")
        mapping = list(csv.reader(io.StringIO(data)))[1:]
        clips = {r[0]: (r[3], r[4].split(" | ")) for r in mapping}
        require(len(clips) == len(mapping), "Duplicate action in ActionMap.csv")
        for actor in ACTORS:
            sprite = "ghost" if actor == "Me" else actor.lower()
            atlas = json.loads(z.read(f"AfterPartySprites/Atlas/{sprite}.json"))
            name = atlas["name"]
            party.append(dict(Id=actor, Name=name, Role=atlas["role"], SpriteId=sprite,
                              MatchAction=MATCH.get(actor, "")))
            if actor == "Me":
                ghost = {code: r["clip"] for r in atlas["rows"] for code in r["actionCodes"]}
                continue
            sheet = sheets[name]
            require(sheet[0][:4] == ("ID", "행동명", "부모행동", "구분"), f"Columns changed: {name}")
            available = {r["clip"] for r in atlas["rows"]}
            for i, row in enumerate(sheet[1:], 2):
                if all(v is None for v in row):
                    continue
                code, title, parent, kind, weight, condition, location, time, links, raw_line = row
                require(code in PLACE and (code in CLIP_OVERRIDE or code in clips and clips[code][0] == sprite), f"{name}!A{i}: {code}")
                clip_ids = CLIP_OVERRIDE[code] if code in CLIP_OVERRIDE else clips[code][1]
                require(set(clip_ids) <= available, f"{code}: unknown sprite clip")
                mode, minutes, other = duration(code, time)
                line, alternate = dialogue(code, raw_line)
                enabled = condition != "관찰판에서는 실행하지 않음"
                require(enabled == (mode != "Disabled"), f"{code}: inconsistent disabled action")
                require(kind in ("선호", "약속", "반응", "하위"), f"{code}: invalid category")
                require(weight is None or isinstance(weight, int), f"{code}: invalid preference")
                actions.append(dict(Id=code, Actor=actor, Title=re.sub(r" \(O\d+.*\)$", "", title),
                    Parent=(parent or "").split(",")[0], Parents=(parent or "").split(", ") if parent else [], Category=kind, Preference=weight if weight is not None else -1,
                    Enabled=enabled, Condition=str(condition), Location=location or "", Destination=PLACE[code],
                    Timing=mode, Minutes=minutes, OtherMinutes=other, DurationText=str(time) if time is not None else "",
                    LinkText=links or "", NextId=NEXT.get(code, ""), Line=line, AlternateLine=alternate,
                    DialogueText=raw_line or "", SpriteId=sprite, Clips=clip_ids))
    by_id = unique(actions, PLACE)
    for a in actions:
        for target in a["Parents"] + [a["NextId"]]:
            if target:
                require(target in by_id and by_id[target]["Actor"] == a["Actor"], f"{a['Id']}: {target}")
    objects = rows(sheets["오브젝트"], "Id Title Location Command Condition Effect Stimulus Response Undo Limit")
    obj = unique(objects, BINDINGS)
    for code, r in obj.items():
        anchor, reacts = BINDINGS[code]
        refs = reacts.split()
        require(all(by_id[k]["Enabled"] for k in refs), f"{code}: disabled reaction")
        r.update(Anchor=anchor, Floor=0 if code == "O13" else 1 if code == "O19" else int(r["Location"][0]),
                 GhostClip=ghost.get(code, "touch" if code == "O18" else "idle"), ActionIds=refs)
        if code == "O05":
            r["TargetAnchor"] = "NeonSign"
    forks = rows(sheets["기로"], "Id Title Condition Result Severity Signal Recovery")
    unique(forks, [f"F{i:02d}" for i in range(1, 18)])
    sheet = sheets["엔딩"]
    endings = rows(sheet, "Id Name Reason Condition Opportunity RouteText Recovery Discovery", 2, 5)
    ending = unique(endings, ROUTES)
    for code, (actor, approach, room, opened, blocked, hints) in ROUTES.items():
        require(ending[code]["Name"] == party[ACTORS.index(actor)]["Name"], f"{code}: wrong discoverer")
        ending[code].update(Actor=actor, Approach=approach, Upstairs=room, Open=opened, Blocked=blocked, Hints=hints)
    common = sheets["공통 규칙"]
    c = lambda code: by_id[code]["Condition"]
    link = lambda code: by_id[code]["LinkText"]
    drink_hours = [int(h)*60 for h in re.findall(r"(\d+)시", c("J10"))]
    require(len(drink_hours) == 2, "J10: two cocktail times required")
    def dylan_ids(text):
        return [f"D{i:02d}" for first, last in re.findall(r"D(\d{2})(?:~D(\d{2}))?", text)
                for i in range(int(first), int(last or first) + 1)]
    rules = dict(Start=clock(c("J01")), Midnight=1440, PhotoTime=clock(c("S30")),
        CocktailTimes=drink_hours, FirstRound=clock(c("M01")), RoundInterval=number(c("M01"), r"(\d+)분 간격"),
        StairsFreeDuring=dylan_ids(c("D10")), ClosetGuard="D50", ClosetGuards=by_id["D51"]["Parents"],
        Board=["Jamie","Noah","Max","Dylan","Me","Jess"],
        FastSongLimit=number(obj["O02"]["Limit"], r"(\d+)곡"), FastSongMinutes=number(obj["O02"]["Effect"], r"(\d+)분"),
        BuzzMinutes=number(obj["O08"]["Effect"], r"(\d+)분"), BounceDelay=number(obj["O07"]["Effect"], r"(\d+)분"),
        PhotoCooldown=number(obj["O05"]["Limit"], r"(\d+)분"),
        SearchCooldown=number(c("S60"), r"(\d+)분"), ColdAfter=number(c("N18"), r"누적 (\d+)분"),
        WarmAfter=number(c("N12"), r"(\d+)분"), SpillAt=number(c("J30"), r"전 취기 (\d+)"), SleepAt=number(c("J70"), r"취기 (\d+)"),
        WarningAt=number(c("J71"), r"취기 (\d+)"), StrongDrink=number(link("J13"), r"독하면 \+(\d+)"),
        KitchenAfter=clock(c("J60")), BoardAt=clock(c("M31")), AnnounceAt=clock(c("S03")),
        RemindAt=clock(c("M32")), LastHintAt=clock(c("S50")))
    require(set(rules["StairsFreeDuring"]) == {"D20", "D30", "D31", "D32", "D33", "D34", "D35", "D36", "D50", "D70", "D71"}, "Check D10 guard conditions")
    runtime = dict(Version=2, Rules=rules, Actors=party, Actions=actions, Objects=sorted(objects,key=lambda r:r["Id"]),
                   Forks=sorted(forks,key=lambda r:r["Id"]), Endings=[ending[k] for k in ROUTES])
    # Reference material stays outside Assets so it does not increase the player build.
    reference = dict(Common=rows(common, "Title Rule Exception", 2, 11),
        Signals=rows(common, "Title Trigger Lifetime", 15, 28), Judgments=rows(common, "Title Rule Exception", 30, 54),
        SuccessRoutes=rows(sheet, "Id Name State Preparation Departure Stairs Closet Timing", 9, 12),
        RecoveryCases=rows(sheet, "Id Subject Start Event Criteria Expected Retry Check", 16, 27),
        Examples=rows(sheet, "Id Name Setup Input Stairs Room DiscoveryTime Notes", 31, 36),
        NoahCases=rows(sheet, "Id Subject Start Input Reaction Window Clothing Check", 40, 45),
        Art=rows(sheets["아트"], "Id Category Asset Frames Size Priority Usage Status"),
        Options=[list(dict.fromkeys(v for v in col if v is not None)) for col in zip(*sheets["드롭다운 옵션"])])
    return runtime, reference


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("workbook", type=Path)
    parser.add_argument("sprites", type=Path)
    parser.add_argument("--check", action="store_true", help="Check JSON against source without writing")
    args = parser.parse_args()
    data, reference = convert(args.workbook, args.sprites)
    for path, obj in [(ROOT / "Assets/Resources/Party/Observation.json", data),
                      (ROOT / "Tools/Party/Reference.json", reference)]:
        text = json.dumps(obj, ensure_ascii=False, indent=2, default=str, allow_nan=False) + "\n"
        if args.check:
            require(path.read_text(encoding="utf-8") == text, f"Out of date: {path}")
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text, encoding="utf-8")
    print("OK", {k: len(v) for k, v in data.items() if isinstance(v, list)})


if __name__ == "__main__":
    main()
