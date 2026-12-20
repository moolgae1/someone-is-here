"""연계판 데이터(data_chars.py, data_rest.py) → Assets/Resources/Party/Observation.json

행동의 목적지·클립·다음 행동 같은 씬 연결 정보는 이 파일의 표에서 관리한다."""
import json, re, sys
from pathlib import Path
import data_chars as C
import data_rest as R

HERE = Path(__file__).resolve().parent
OLD = json.loads((HERE / "base.json").read_text(encoding="utf-8"))   # 배우, 기존 클립, 기본 규칙값
OUT = Path(sys.argv[1]) if len(sys.argv) > 1 and not sys.argv[1].startswith("--") else HERE.parents[1] / "Assets/Resources/Party/Observation.json"
old = {a["Id"]: a for a in OLD["Actions"]}
ACTOR = {"J": "Jamie", "D": "Dylan", "S": "Jess", "N": "Noah", "M": "Max"}
SPRITE = {a["Id"]: a["SpriteId"] for a in OLD["Actors"]}

PLACES = {
    "Tv": "N26 N27", "Bar": "N22", "Cup": "J73 M45",
    "Here": "J10 J14 J30 J51 J64 J65 J71 D10 D51 D61 D72 S03 S30 S50 S51 N11 N13 N16 N19 N21 N23 N24 N25 N41 M01 M10 M12 M21 M42 M44 S11",
    "Hall": "J01 J61", "Kitchen": "J11 J12 J13 J52 J60 D21", "Pong": "J20 S40 N20 M02 M03", "Guard": "D01 D02 D36 D20",
    "Neon": "J40 S31 S32 M13", "Hoodie": "J41", "Sofa": "N01 N02 N10 N30",
    "Stairs": "J50 S60 N40 M20", "Closet": "J53 J54 D50 S63 N42 N43 M22 M23",
    "Rest": "J70 J72", "PhotoEdge": "D40", "Phone": "D30",
    "Outside": "D34 D35", "Hallway": "D70", "Window": "N15 M40", "Fan": "S12",
    "DJ": "S01 S02 S13 S61", "Switch": "S20", "Bedroom": "S62", "Fridge": "M11 M14 M43",
    "TableSide": "M30", "Board": "M31",
}
PLACE = {c: k for k, g in PLACES.items() for c in g.split()}
NEXT = {"J11": "J12", "J12": "J13", "J51": "J52", "D30": "D34", "D34": "D35", "D35": "D36",
        "M02": "M03", "M11": "M14", "S11": "S12"}
CLIPS = {
    "M10": ["cheer"], "J41": ["hood_on", "hood_walk"], "J52": ["wipe", "idle"], "J72": ["sit", "stain_sit"],
    "D20": ["talk"], "D21": ["carry", "give"], "D34": ["walk"], "D35": ["idle"], "D36": ["walk"], "D70": ["carry", "give"], "D72": ["give"],
    "S12": ["switch"], "S13": ["switch", "dj"], "S51": ["talk"],
    "N13": ["idle"], "N15": ["reach"], "N16": ["shiver"], "N19": ["shiver", "hood_shiver"],
    "N21": ["reach"], "N22": ["reach"], "N26": ["reach"], "N27": ["reach"], "J73": ["wipe"], "M45": ["pickup"], "N23": ["walk"], "N24": ["listen"], "N25": ["listen"],
    "N41": ["blocked", "blanket_idle", "blanket_walk", "blanket_sit"],
    "M11": ["idle", "walk"], "M14": ["pickup", "walk", "reach"], "M20": ["walk"], "M21": ["blocked", "idle"],
    "M22": ["walk"], "M23": ["open", "shock"], "M40": ["walk", "reach"], "M42": ["idle"], "M43": ["toast"], "M44": ["idle"],
}
TWO_LINES = {"S61", "N15", "N16", "M02"}
ROUTES = {
    "E1": ("Jamie", "J50", "J53", "J54", "J51", ["흰 티와 사진", "얼룩은 23시 칵테일에서, 후드집업은 노아에게", "딜런이 계단을 비운 사이 네온 켜기"]),
    "E2": ("Max", "M20", "M22", "M23", "M21", ["공을 주울수록 더운 맥스", "노아가 창문을 닫게 두기", "열기 4가 될 때 딜런 비우기"]),
    "E3": ("Jess", "S60", "S62", "S63", "S61", ["위층 음악", "제이미가 잠들면 조용해지는 거실", "빈 침대 앞에서 덜컹"]),
    "E4": ("Noah", "N40", "N42", "N43", "N41", ["추운 노아와 담요", "헤드폰을 벗겨야 제스 말이 들린다", "바람을 지켜 줄 더운 사람 만들기"]),
}
BIND = {  # 오브젝트 → (PartyMap 기준점, TargetAnchor, 층, 관련 행동)
    "O01": ("Fan", "", 1, "S12 N15 N16"), "O02": ("Speaker", "", 1, "M10 J14 S11 S12"),
    "O03": ("Speaker", "", 1, "S13 S60 D50"), "O04": ("Bottle", "", 1, "J13"),
    "O05": ("NeonSwitch", "NeonSign", 1, "S20 S30 S31 S32 D40 N30 M13 J40 J50"),
    "O06": ("Chalkboard", "", 1, "M12 M02 M03 J20 D20 S40 N20"),
    "O07": ("PingPongBallAnchor", "", 1, "M11 M14 M40 M43 M20"), "O08": ("Phone", "", 1, "J64 D30 D34 D35 D36"),
    "O09": ("RecordDrawer_2F", "", 2, "D50 D51 S60 S62"), "O10": ("Closet_2F", "", 2, "S62 S63 J54 M23 N43"),
    "O11": ("Hoodie", "", 1, "N10 J41 J70"), "O12": ("KitchenCounter", "", 1, "J10 J11 J12 J13"),
    "O13": ("Stairs_1F", "", 0, "D01 D10 J50 M20 S60 N40"), "O15": ("FrontDoor", "", 1, "D34 D35 D36"),
    "O17": ("Fridge", "", 1, "M11 M14 M43"), "O18": ("Window", "", 1, "M40 M42 N15 N16"),
    "O19": ("HallCabinet", "", 2, "D70 D72 N41"), "O20": ("SpareHanger", "", 1, "N21 N22 N24 J73 M45"), "O23": ("Sofa", "", 1, "N26 N27 S13"),
    "O21": ("SpareHanger", "", 1, "N21 N22 N23 N24 N25"), "O22": ("HallCabinet", "", 2, "D70 D72 J52 M21"),
}

def timing(code, text):
    t = str(text)
    if t.isdigit():
        n = int(t); return ("Fixed" if n else "Instant", n, 0)
    if t == "하위 합계": return ("Sequence", 0, 0)
    if t == "비울 때까지": return ("UntilReleased", 0, 0)
    if code == "J70": return ("TravelSleep", 2, 0)
    if code == "S31": return ("WaitRange", 8, 1)
    if code == "S62": return ("TravelListen", 2, 3)
    if code in ("J51", "N41", "M21"): return ("StairsOrCloset", 3, 1)
    if code == "N15": return ("Fixed", 1, 0)
    raise ValueError((code, text))

actions = []
for rows in (C.JAMIE, C.DYLAN, C.JESS, C.NOAH, C.MAX):
    for (i, title, parent, cat, pref, cond, loc, dur, link, line) in rows:
        mode, minutes, other = timing(i, dur)
        if cat == "선호" and mode == "Fixed": pass
        l, alt = line, ""
        if i in TWO_LINES:
            q = re.findall("“([^”]+)”", line); l, alt = q[0], q[1]
        elif i == "N01":
            l = re.findall("“([^”]+)”", line)[0]
        parents = [p.strip() for p in parent.split(",")] if parent else []
        clips = CLIPS.get(i) or old[i]["Clips"]
        actions.append({
            "Id": i, "Actor": ACTOR[i[0]], "Title": title, "Parent": parents[0] if parents else "", "Parents": parents,
            "Category": cat, "Preference": pref if pref != "" else -1, "Enabled": True, "Condition": cond,
            "Location": loc, "Destination": PLACE[i], "Timing": mode, "Minutes": minutes, "OtherMinutes": other,
            "DurationText": str(dur), "LinkText": link, "NextId": NEXT.get(i, ""), "Line": l, "AlternateLine": alt,
            "DialogueText": line, "SpriteId": SPRITE[ACTOR[i[0]]], "Clips": clips})
ids = {a["Id"] for a in actions}
assert set(PLACE) == ids, set(PLACE) ^ ids

# 손으로 고친 카드 문구는 보존한다.
kept = {}
if OUT.exists() and "--reset-cards" not in sys.argv:
    for o in json.loads(OUT.read_text(encoding="utf-8")).get("Objects", []):
        if "Info" in o: kept[o["Id"]] = tuple(o.get(k, "") for k in ("Info", "Button", "AltButton", "Disabled"))
objects = []
ghost_clip = {o["Id"]: o["GhostClip"] for o in OLD["Objects"]}
for (i, title, loc, cmd, cond, effect, stim, resp, undo, limit) in R.OBJECTS:
    anchor, target, floor, acts = BIND[i]
    assert set(acts.split()) <= ids, (i, set(acts.split()) - ids)
    objects.append({"Id": i, "Title": title, "Location": loc, "Command": cmd, "Condition": cond, "Effect": effect,
                    "Stimulus": stim, "Response": resp, "Undo": undo, "Limit": limit, "Anchor": anchor,
                    "TargetAnchor": target, "Floor": floor, "GhostClip": ghost_clip.get(i, "touch"),
                    "ActionIds": acts.split(),
                    **dict(zip(("Info", "Button", "AltButton", "Disabled"), kept.get(i) or R.CARDS.get(i, ("", "", "", ""))))})
forks = [dict(zip("Id Title Condition Result Severity Signal Recovery".split(), f))
         for f in R.FORKS_SPLIT + R.FORKS_GATE + R.FORKS_END]
endings = []
for (i, who, reason, cond, gap, chain, fail, moment) in R.ENDINGS:
    actor, a, u, o, b, hints = ROUTES[i]
    endings.append({"Id": i, "Name": who, "Reason": reason, "Condition": cond, "Opportunity": gap, "RouteText": chain,
                    "Recovery": fail, "Discovery": moment, "Actor": actor, "Approach": a, "Upstairs": u, "Open": o,
                    "Blocked": b, "Hints": hints})
rules = dict(OLD["Rules"])
for k in ("ColdAfter", "WarmAfter", "RemindAt"): rules.pop(k, None)
rules.update(StairsFreeDuring=["D21", "D30", "D34", "D35", "D36", "D50"], ClosetGuard="D50", ClosetGuards=["D50"],
             HeatWindow=4, HeatToast=6, HeatMax=8, CoolMinutes=4, JessHotMinutes=8,
             ColdStep=6, ColdMax=3, ColdRetry=5, HintAfter=21 * 60 + 20, TvStaticMinutes=3)
air = {"Broadcast": R.BROADCAST, "BroadcastStatic": R.BROADCAST_STATIC}
if OUT.exists() and "--reset-cards" not in sys.argv:
    saved = json.loads(OUT.read_text(encoding="utf-8"))
    air = {k: saved.get(k) or v for k, v in air.items()}
actors = [dict(a, MatchAction="") if a["Id"] == "Dylan" else a for a in OLD["Actors"]]  # 딜런은 경기에 나오지 않는다
data = {**air, "Version": 3, "Rules": rules, "Actors": actors, "Actions": actions, "Objects": objects,
        "Forks": forks, "Endings": endings}
OUT.write_text(json.dumps(data, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
print(len(actions), "actions", len(objects), "objects", len(forks), "forks")
