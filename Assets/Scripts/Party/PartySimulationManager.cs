using System;
using System.Collections.Generic;
using UnityEngine;
using static HouseParty.Guest;
using static HouseParty.PartyState;

namespace HouseParty
{
    [DisallowMultipleComponent]
    public sealed partial class PartySimulationManager : MonoBehaviour
    {
        [SerializeField] PartyNpc[] guests = new PartyNpc[5];
        [SerializeField] PartyMap map = new();
        [Min(.1f)] public float secondsPerMinute = 2f;
        [UnityEngine.Range(1f, 1.8f)] public float characterScale = 1.53f;
        [Min(.1f)] public float maxWalkSpeed = 2.6f;
        public PartyMap Map => map;
        public PartyState State { get; private set; }
        public PartyNpc this[Guest id] => guests[(int)id];
        public event Action<PartyNpc, string> ActionStarted;
        public event Action<PartyNpc, string> Dialogue;
        public event Action<PartyNpc> StairEntered;
        public event Action Ending;
        bool paused;
        // Reading an object's card (PartyControls) holds the clock like the pause menu does.
        public bool Paused { get => paused || held || popup != 0 || (InCinematic && !EndingClockRuns); set => paused = value; }
        // Clock controls beside the timer: hold, half speed, normal, one and a half.
        bool held;
        float speed = 1f;
        public float Speed => held ? 0 : speed;
        public int Loop { get; private set; }
        public readonly List<string> Journal = new();
        public readonly HashSet<EndingId> Discoveries = new();
        public ForkId Clues { get; private set; }
        public bool CanBlockStairs => Array.IndexOf(Rules.StairsFreeDuring, this[Dylan].ActionId) < 0;
        public bool ClosetGuarded => Array.IndexOf(Rules.ClosetGuards, this[Dylan].ActionId) >= 0;
        public bool CanStrengthen => !State.Ended && !State.Asleep && !State.BottleUsed &&
            (State.CocktailAt < Midnight || this[Jamie].RootId == "J10");
        public bool CanRoll => !State.Ended && !State.Round && State.Ball == BallState.Table;
        public bool CanShake => !State.Ended && State.ShakeAt != State.Now && !Array.Exists(guests, Opening);
        public bool CanBuzz => !State.Ended && State.PhonePresent && !State.Active(Signal.PhoneBuzz);
        public bool CanNeon => !State.Ended && State.NeonAt < 0 && State.Now >= State.PhotoAt;
        public bool CanSpill => !State.Ended && !State.CupSpilt;
        public bool SofaTaken => State.OnSofa || this[Jamie].ActionId == "J72";
        public bool CanSkip => !State.Ended && !State.SpeakerOff && State.FastSongsLeft > 0 && !State.Active(Signal.FastSong);

        static PartyEnding[] SearchOrder => PartyActions.Data.Endings;
        static readonly Guest[] IdleOrder = { Dylan, Noah, Jess, Max, Jamie };
        Vector3[] initialPositions;
        Vector3 ballOrigin, closetOrigin, phoneOrigin;
        double fraction, rollStart;
        int Now => State.Now;
        double TimeInMinutes => Now + fraction;
        // The call-up precedes play. Skipping time and pausing use this same clock.
        public float RoundProgress
        {
            get
            {
                if (State == null || !State.Round) return 0;
                int duration = Math.Max(1, PartyActions.Get("M03").Minutes);
                return (float)Math.Clamp(1 - (State.RoundEnd - TimeInMinutes) / duration, 0, 1);
            }
        }
        int lastLineAt, linePriority;
        public Guest Speaker { get; private set; }
        public string LastDialogue { get; private set; }

        void OnEnable()
        {
            if (State != null) return;
            if (guests == null || guests.Length != PartyActions.Data.Actors.Length - 1)
                throw new InvalidOperationException("NPC 수와 캐릭터 테이블이 일치하지 않습니다.");
            for (int i = 0; i < guests.Length; i++)
                if (guests[i] == null || (int)guests[i].identity != i)
                    throw new InvalidOperationException($"guests[{i}]에 {(Guest)i} 연결을 확인하세요.");
            initialPositions = Array.ConvertAll(guests, g => g.transform.position);
            ballOrigin = map.PingPongBall.position;
            closetOrigin = map.Closet_2F.position;
            phoneOrigin = map.Phone.position;
            map.Initialize(guests, characterScale);
            InitializeControls();
            Restart();
            BeginIntro();
        }

        public void Restart()
        {
            if (State != null) Clues |= State.Forks;
            State = new PartyState();
            Loop++;
            fraction = 0;
            lastLineAt = -1;
            Journal.Clear();
            ResetControls();
            map.PingPongBall.position = ballOrigin;
            map.PingPongBall.gameObject.SetActive(true);
            map.Closet_2F.position = closetOrigin;
            map.Phone.position = phoneOrigin;
            map.Phone.gameObject.SetActive(true);
            Hoodie(HoodieState.Sofa);
            for (int i = 0; i < guests.Length; i++)
            {
                guests[i].transform.position = initialPositions[i];
                guests[i].ResetActor();
            }
            Begin(Jamie, "J01");
            // 첫 회차에는 인트로 직전에 집주인 인사 말풍선이 뜨지 않도록 한다.
            Begin(Dylan, "D02", line: Loop == 1 ? string.Empty : null);
            Idle();
            UpdateProps();
        }

        void Update()
        {
            // 연출을 끝낸 Esc/Enter 입력을 같은 프레임에 다시 처리하지 않는다.
            bool wasInCinematic = InCinematic;
            UpdateCinematic();
            UpdateMusic();
            UpdateSound();
            SpeedKeys();
            if (!wasInCinematic) HandleControls();
            // On the first night the party clock waits for the ghost to come downstairs.
            if (!Paused && !State.Ended && ClockRunning)
                AdvanceFrame(Time.deltaTime * (EndingClockRuns ? 1 : speed));
            UpdateProps();
        }

        // Respect the story's minute deadlines even for input just before the next tick.
        // Split at each tick because it can assign new routes with a different speed limit.
        void AdvanceFrame(double seconds)
        {
            while (seconds > 0 && !State.Ended)
            {
                double secondsPerTick = Math.Max(.1, secondsPerMinute);
                foreach (var npc in guests)
                    secondsPerTick = Math.Max(secondsPerTick, npc.UnitsPerMinute / Math.Max(.1, maxWalkSpeed));
                if (State.Ball == BallState.Falling)
                    secondsPerTick = Math.Max(secondsPerTick, .72 / (landingTime - rollStart));
                if (State.Retrieval is RetrievalStep.Pull or RetrievalStep.Place)
                    secondsPerTick = Math.Max(secondsPerTick, .48 / (legEnd - legStart));
                double elapsed = Math.Min(seconds, NextStep * secondsPerTick);
                seconds -= elapsed;
                AdvanceTime(elapsed / secondsPerTick);
            }
        }

        // The inspector and real frames use the same boundary crossing and path sampling.
        public void Advance(int seconds) => AdvanceTime(seconds / 60d);
        public void AdvanceMinutes(int minutes) => AdvanceTime(minutes);

        void AdvanceTime(double minutes)
        {
            while (minutes > 0 && !State.Ended)
            {
                double step = Math.Min(NextStep, minutes);
                minutes -= step;
                fraction += step;
                if (fraction > 1 - 1e-9) fraction = 1;
                foreach (var npc in guests) npc.Walk(TimeInMinutes);
                UpdateBall();
                if (fraction < 1) continue;
                fraction = 0;
                State.Now++;
                Tick();
            }
        }

        void Tick()
        {
            if (Now >= Midnight)
            {
                foreach (var route in SearchOrder)
                    if (Opening(this[route.Finder])) State.Forks |= ForkId.F20;
                Restart();
                Notice("아무도 옷장을 열지 못했다.  21:00 회귀");
                return;
            }
            Chill();
            Cool();
            if (State.Round && Now >= State.RoundEnd) EndRound(true);
            var d = this[Dylan];
            if (d.Until == Now && d.ActionId is "D36" or "D50" or "D70" or "D21")
            {
                if (d.ActionId == "D36" && !State.PhoneHelped) State.Forks |= ForkId.F13;
                if (d.ActionId == "D70") Speak(Dylan, PartyActions.Get("D72").Line);
                Begin(Dylan, "D01");
            }
            foreach (var route in SearchOrder)
            {
                var person = route.Finder;
                var npc = this[person];
                if (!Opening(npc) || npc.Until != Now) continue;
                State.Ending = route.Ending;
                // A match can end on this same minute. Give released players a stable
                // status before UI listeners see the final frame, without another move.
                foreach (var actor in guests) actor.StopWalking();
                Idle();
                Discoveries.Add(State.Ending);
                Speak(person, npc.Action.Line, 10);
                Ending?.Invoke();
                return;
            }
            foreach (var npc in guests)
                if (npc.Until == Now && !Travelling(npc)) Complete(npc);

            if (Now >= State.CocktailAt && !State.Asleep && this[Jamie].Free)
            {
                State.CocktailIndex++;
                Pulse(Jamie, "J10");
                Begin(Jamie, "J11");
            }
            CheckPhone();
            Photo();
            Match();
            Music();
            Reactions();
            foreach (var route in SearchOrder)
            {
                var person = route.Finder;
                var npc = this[person];
                if (npc.Until == Now && Travelling(npc)) Arrive(npc);
            }
            FollowRoutes();
            Idle();
            Hints();
            Clues |= State.Forks;
        }

        static bool Opening(PartyNpc npc) => npc.Action != null &&
            npc.ActionId == PartyActions.Data.Route(npc.identity)?.Open;

        bool Travelling(PartyNpc npc)
        {
            var route = PartyActions.Data.Route(npc.identity);
            return route != null && (npc.ActionId == route.Approach ||
                (npc.ActionId == route.Upstairs && (npc.identity != Jess || State.ListenUntil == 0)));
        }

        static PartyAction ActionFor(Guest actor, string id)
        {
            var row = PartyActions.Get(id);
            if (row.Owner != actor || !row.Enabled)
                throw new InvalidOperationException($"{actor}에게 실행할 수 없는 행동입니다. {id}");
            return row;
        }

        void Move(PartyNpc npc, Place place, double minutes = 1)
        {
            npc.StopWalking();
            map.Route(npc, place, State);
            npc.Travel(TimeInMinutes, Now + minutes);
        }

        void Begin(Guest who, string id, int? duration = null, Place? place = null, string line = null)
        {
            var npc = this[who];
            var row = ActionFor(who, id);
            npc.Select(row);
            int length = duration ?? (row.Idle ? 0 : row.Minutes);
            npc.Until = length > 0 ? Now + length : 0;
            int travel = id switch
            {
                _ when Travelling(npc) => length,
                "D50" => 3, "D70" => 2,
                "D34" or "D36" or "J70" or "M40" => length, _ => 1
            };
            var destination = place ?? row.Place;
            if (who == Noah && destination == Place.Sofa && SofaTaken) destination = Place.SofaSide;
            if (id == "M14") StartRetrieval();
            else
            {
                Move(npc, destination, travel);
                // A one-minute chore used to end the moment the guest arrived, so its animation never
                // showed. For these the walk is added on top and the minute is spent at the place.
                // Walks that are the action itself, matches, photos and Dylan's gaps keep their length.
                if (npc.Moving && duration == null && id is "S12" or "S13" or "S20" or "N10" or "N15" or "N26" or "N27"
                        or "J41" or "J52" or "J73" or "M43" or "M45")
                    npc.Until += travel;
            }
            ActionStarted?.Invoke(npc, id);
            if (!row.Idle) Log(who, id + " " + row.Title);
            if (Opening(npc)) Sfx("wardrobe_open", 2);
            if (row.Idle || Opening(npc) || id is "S62" or "N41" or "J52" or "M21" or "M14") return;
            Speak(who, line ?? row.Line, id is "S31" or "D70" or "J50" or "S60" or "N40" or "M20" ? 3 : 1);
        }

        // Instant reactions never replace the active action, deadline or path.
        void Pulse(Guest who, string id, string line = null, int priority = 1)
        {
            var row = ActionFor(who, id);
            Log(who, id + " " + row.Title);
            ActionStarted?.Invoke(this[who], id);
            Speak(who, line ?? row.Line, priority);
        }

        void Log(Guest who, string message) => Journal.Add($"{State.Clock}  {NameOf((PongPlayer)who)}  {message}");

        void Speak(Guest who, string line, int priority = 1)
        {
            if (string.IsNullOrEmpty(line)) return;
            Log(who, line);
            this[who].LastLine = line;
            if (lastLineAt == Now && priority < linePriority) return;
            lastLineAt = Now;
            linePriority = priority;
            LastDialogue = line;
            Speaker = who;
            Dialogue?.Invoke(this[who], line);
        }

        void Drink(bool strong)
        {
            int before = State.Drunkenness;
            State.Drunkenness += strong ? Rules.StrongDrink : 1;
            if (State.Drunkenness >= Rules.SleepAt)
            {
                // L17
                State.Asleep = true;
                State.Forks |= ForkId.F04;
                State.Invited.Remove(Jamie);
                Begin(Jamie, "J70");
                Notice("제이미가 소파에 누우러 간다.");
            }
            else if (before >= Rules.SpillAt) Begin(Jamie, "J30"); // L14
            else if (State.Drunkenness == Rules.WarningAt) Stagger();
        }

        void Complete(PartyNpc npc)
        {
            string id = npc.ActionId;
            if (id == "J70")
            {
                State.OnSofa = true;
                State.Shush = true;
                State.TvOffPending = State.TvOn;
                npc.Until = 0;
                if (State.Hoodie == HoodieState.Sofa)
                {
                    State.Forks |= ForkId.F01;
                    Hoodie(HoodieState.Cover);
                }
                MakeRoom();
                return;
            }
            if (id is "D40" or "N30" or "J40" or "M13")
            {
                if (State.Active(Signal.Photo) && State.Invited.Contains(npc.identity))
                {
                    State.Ready.Add(npc.identity);
                    npc.Until = 0;
                    return;
                }
            }
            if (id == "S31") return; // Photo() owns the 1..8 minute window.
            if (id is "D36" or "D50" or "D70" or "D21") return; // Tick() sends Dylan back to the stairs.
            string next = npc.Action.NextId;
            npc.ClearAction();
            switch (id)
            {
                case "D30": State.BuzzUntil = 0; break;
                case "J13":
                    bool strong = State.StrongPunch;
                    State.StrongPunch = false;
                    Drink(strong);
                    return;
                case "J14": Drink(false); return;
                case "J30":
                    State.Stained = State.Wet = true;
                    Stagger();
                    return;
                case "J71":
                    if (this[Dylan].ActionId == "D21")
                    {
                        Begin(Jamie, "J72");
                        MakeRoom();
                    }
                    else AfterStain();
                    return;
                case "J72": AfterStain(); return;
                case "J51": Receive(Jamie); break;
                case "J52": State.Stained = State.Wet = false; break;
                case "M21":
                    Receive(Max);
                    Speak(Max, PartyActions.Get("M21").Line);
                    break;
                case "N41":
                    Receive(Noah);
                    Speak(Noah, PartyActions.Get("N41").Line);
                    break;
                case "M02":
                    // N21: the headphones sit beside the red cup for the length of the match.
                    if (State.InMatch(PongPlayer.Noah) && State.Headphones == HeadphoneState.Worn)
                    {
                        State.Headphones = HeadphoneState.Table;
                        Pulse(Noah, "N21");
                    }
                    break;
                case "M14":
                    RestoreBall();
                    AddHeat(); // L01
                    break;
                case "J11": Sfx("bottle_pour", 1, .5f); break;
                case "M40":
                    Sfx("window_open", 1);
                    State.WindowOpen = true;
                    State.CoolAt = Now + Rules.CoolMinutes;
                    break;
                case "S12":
                    Sfx("fan_start", 1);
                    State.Wind = true;
                    State.JessHotUntil = Now + Rules.JessHotMinutes;
                    break;
                case "S13":
                    State.SpeakerOff = true;
                    State.FastUntil = 0;
                    // If Noah has not got to the TV yet, Jess switches it off with the music.
                    if (State.TvOn && this[Noah].ActionId != "N27")
                    {
                        State.TvOn = State.TvOffPending = false;
                        Log(Jess, "TV도 껐다.");
                    }
                    break;
                case "N22": State.Headphones = HeadphoneState.Drying; break;
                case "N26": State.TvStaticUntil = 0; break;
                case "N27": State.TvOn = State.TvOffPending = false; break;
                case "J73": case "M45": State.CupSpilt = false; break;
                case "S20":
                    State.NeonAt = -1;
                    Sfx("neon_off", 1);
                    break;
                case "S32": FinishPhoto(); break;
                case "S61": State.JessRetryAt = Now + Rules.SearchCooldown; break;
                case "S62": ReturnJess(false); return;
                case "N15": FinishDraught(); return;
                case "N19":
                    if (State.Heard && !State.HasBlanket) Begin(Noah, PartyActions.Data.Route(Noah).Approach);
                    return;
            }
            if (!string.IsNullOrEmpty(next)) Begin(npc.identity, next);
        }

        // N13: Noah gives up the seat whenever Jamie comes to the sofa.
        void MakeRoom()
        {
            var noah = this[Noah];
            if (!noah.Free || noah.Floor != 1) return;
            Pulse(Noah, "N13");
            Move(noah, Place.SofaSide);
        }

        void FollowRoutes()
        {
            foreach (var npc in guests)
            {
                int left = npc.Until - Now;
                // Dylan fills a glass in the kitchen, then walks Jamie to the sofa.
                if (npc.ActionId == "D21" && left == npc.Action.Minutes - 1) Move(npc, Place.Hoodie, 2);
                if (left != 1) continue;
                switch (npc.ActionId)
                {
                    case "D21": case "D50": case "D70": Move(npc, Place.Guard); break;
                }
            }
        }

        static bool FirstPhase(int elapsed, string firstId, string secondId)
        {
            int first = PartyActions.Get(firstId).Minutes;
            return elapsed % (first + PartyActions.Get(secondId).Minutes) < first;
        }

        void Idle()
        {
            bool occupied = Array.Exists(guests, g => g.Free && g.Moving);
            foreach (var who in IdleOrder)
            {
                var npc = this[who];
                if (!npc.Free || npc.Moving || State.Ended && npc.Action != null) continue;
                int elapsed = Now - Start;
                string id = who switch
                {
                    Dylan => "D01",
                    Jess => !State.Round && !FirstPhase(elapsed, "S01", "S02") ? "S02" : "S01",
                    Noah => State.Draughts == 0 && !SofaTaken && !FirstPhase(elapsed, "N01", "N02") ? "N02" : "N01",
                    Max => Now == Rules.BoardAt && State.NextPlayer == 0 || npc.ActionId == "M31" && Now < State.RoundAt
                        ? "M31" : "M30",
                    _ => Now > Rules.KitchenAfter && !State.Stained &&
                        FirstPhase(Now - Rules.KitchenAfter - 1, "J60", "J61") &&
                        npc.ActionId is "J61" or "J60" ? "J60" : "J61"
                };
                if (npc.ActionId != id)
                {
                    npc.Select(ActionFor(who, id));
                    npc.NeedsSeat = true;
                    ActionStarted?.Invoke(npc, id);
                }
                if (State.Ended || occupied || !npc.NeedsSeat) continue;
                npc.NeedsSeat = false;
                Move(npc, who == Noah && SofaTaken ? Place.SofaSide : npc.Action.Place);
                occupied = npc.Moving;
            }
        }
    }
}
