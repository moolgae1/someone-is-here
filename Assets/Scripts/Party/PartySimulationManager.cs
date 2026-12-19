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
        public bool Paused { get; set; }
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
            Begin(Dylan, "D02");
            Idle();
            UpdateProps();
        }

        void Update()
        {
            HandleControls();
            if (!Paused && !State.Ended)
                AdvanceFrame(Time.deltaTime);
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
                    if (Opening(this[route.Finder])) State.Forks |= ForkId.F04;
                Restart();
                Notice("아무도 옷장을 열지 못했다.  21:00 회귀");
                return;
            }
            if (Exposed) State.ColdMinutes++;
            if (State.Round && Now >= State.RoundEnd) EndRound();
            var d = this[Dylan];
            if (d.Until == Now && d.ActionId is "D36" or "D50" or "D70" or "D71")
            {
                if (d.ActionId == "D36" && !State.PhoneHelped) State.Forks |= ForkId.F02;
                if (d.ActionId == "D71")
                {
                    State.SpareHanger = true;
                    Speak(Dylan, d.Action.Line);
                }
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
                if (npc.Until == Now && !Travelling(npc) && npc.ActionId != "M11") Complete(npc);
            // Clothing changes on this minute precede the single hanger check.
            ReactToWeather();
            if (this[Max].ActionId == "M11" && this[Max].Until == Now) Complete(this[Max]);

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

        void Move(PartyNpc npc, Place place, int minutes = 1)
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
                "D50" => 3, "D70" or "D71" or "D32" => 2,
                "D31" or "D33" or "D34" or "D36" or "J70" or "N47" or "M21" => length, _ => 1
            };
            var destination = place ?? row.Place;
            if (who == Noah && destination == Place.Sofa && State.OnSofa) destination = Place.SofaSide;
            Move(npc, destination, travel);
            if (id == "M14") npc.Travel(TimeInMinutes, Now + .26);
            ActionStarted?.Invoke(npc, id);
            if (!row.Idle) Log(who, id + " " + row.Title);
            if (row.Idle || Opening(npc) || id is "S62" or "N41") return;
            Speak(who, line ?? row.Line, id is "S31" or "D70" or "J50" or "S60" or "N40" ? 3 : 1);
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

        void Complete(PartyNpc npc)
        {
            string id = npc.ActionId;
            if (id == "J70")
            {
                State.OnSofa = true;
                npc.Until = 0;
                if (State.Hoodie == HoodieState.Noah) State.Forks |= ForkId.F11;
                if (this[Noah].Free) Move(this[Noah], Place.SofaSide);
                return;
            }
            if (id == "D30") State.BuzzUntil = 0;
            if (id == "J52") State.Wet = false;
            if (id is "D40" or "N30" or "J40" or "J41" or "J52" or "M13")
            {
                if (State.Active(Signal.Photo) && State.Invited.Contains(npc.identity))
                {
                    State.Ready.Add(npc.identity);
                    npc.Until = 0;
                    return;
                }
            }
            if (id == "S31") return; // Photo() owns the 1..8 minute window.
            string next = npc.Action.NextId;
            npc.ClearAction();
            if (!string.IsNullOrEmpty(next))
            {
                Begin(npc.identity, next);
                return;
            }
            switch (id)
            {
                case "J13": case "J14":
                    int before = State.Drunkenness;
                    State.Drunkenness += id == "J13" && State.StrongPunch ? Rules.StrongDrink : 1;
                    if (id == "J13") State.StrongPunch = false;
                    if (State.Drunkenness >= Rules.SleepAt)
                    {
                        State.Forks |= ForkId.F01;
                        State.Invited.Remove(Jamie);
                        Begin(Jamie, "J70");
                        Notice("제이미가 소파에 누우러 간다.");
                    }
                    else if (before >= Rules.SpillAt) Begin(Jamie, "J30");
                    else if (State.Drunkenness == Rules.WarningAt) Begin(Jamie, "J71");
                    break;
                case "J30":
                    State.Stained = State.Wet = true;
                    Begin(Jamie, "J71");
                    break;
                case "J42": Hoodie(HoodieState.Sofa); break;
                case "N12":
                    var off = PartyActions.Get("N12");
                    Speak(Noah, State.OnSofa ? off.AlternateLine : off.Line);
                    if (State.OnSofa) HangHoodie();
                    else Hoodie(HoodieState.Sofa);
                    break;
                case "N13":
                    if (State.Hoodie == HoodieState.Held) HangHoodie();
                    break;
                case "N15":
                    if (State.WindowOpen)
                    {
                        Speak(Noah, PartyActions.Get("N15").AlternateLine, 3);
                        CloseWindow();
                    }
                    break;
                case "N19":
                    if (State.WindowOpen && !State.HasBlanket)
                    {
                        CoverJamie();
                        Begin(Noah, "N40", line: State.OnSofa ? "" : null);
                    }
                    break;
                case "S10": State.SpeakerOff = false; break;
                case "S20": State.NeonAt = -1; break;
                case "S32": FinishPhoto(); break;
                case "S61": State.JessRetryAt = Now + Rules.SearchCooldown; break;
                case "S62": ReturnJess(false); break;
                case "N41":
                    State.Forks |= ForkId.F10;
                    State.Blanket = BlanketState.Worn;
                    Speak(Noah, PartyActions.Get("N41").Line);
                    var back = PartyActions.Get("N47");
                    Begin(Noah, "N47", State.ReceivedUpstairs ? back.OtherMinutes : back.Minutes);
                    break;
                case "N47": ReturnToSofa(); break;
                case "M11":
                    if (State.Hoodie == HoodieState.Hanger && !State.SpareHanger) Begin(Max, "M20");
                    else
                    {
                        State.Forks |= ForkId.F08;
                        if (State.Hoodie == HoodieState.Cover) State.Forks |= ForkId.F16;
                        StartRetrieval();
                    }
                    break;
                case "M21": StartRetrieval(); break;
                case "M14": RestoreBall(); break;
            }
        }

        void FollowRoutes()
        {
            foreach (var npc in guests)
            {
                int left = npc.Until - Now;
                if (npc.ActionId == "J41" && left == npc.Action.Minutes - 1 && left > 0) Move(npc, Place.Neon, left);
                if (left != 1) continue;
                switch (npc.ActionId)
                {
                    case "J52": Move(npc, Place.Neon); break;
                    case "D50": case "D70": case "D71": Move(npc, Place.Guard); break;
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
                    Noah => !State.Wind && !State.WindowOpen && !State.OnSofa && !FirstPhase(elapsed, "N01", "N02") ? "N02" : "N01",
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
                Move(npc, who == Noah && State.OnSofa ? Place.SofaSide : npc.Action.Place);
                occupied = npc.Moving;
            }
        }
    }
}
