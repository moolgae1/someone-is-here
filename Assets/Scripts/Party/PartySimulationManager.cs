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
        public bool CanBlockStairs => this[Dylan].ActionId is not ("D20" or "D30" or "D31" or "D50" or "D70");
        public bool ClosetGuarded => this[Dylan].ActionId == "D50";
        public bool CanStrengthen => !State.Ended && !State.Asleep && !State.BottleUsed &&
            (State.CocktailAt <= PhotoTime || this[Jamie].RootId == "J10");
        public bool CanRoll => !State.Ended && !State.Round && State.Ball == BallState.Table;
        public bool CanRecover => !State.Ended && this[Max].ActionId == "M21";
        public bool CanShake => !State.Ended && State.ShakeAt != State.Now;
        public bool CanBuzz => !State.Ended && State.PhonePresent && !State.Active(Signal.PhoneBuzz);
        public bool CanNeon => !State.Ended && State.NeonAt < 0 && State.Now >= State.PhotoAt;
        public bool CanSkip => !State.Ended && !State.SpeakerOff && State.FastSongsLeft > 0 && !State.Active(Signal.FastSong);

        static readonly Guest[] SearchOrder = { Jamie, Max, Jess, Noah };
        static readonly Guest[] IdleOrder = { Dylan, Noah, Jess, Max, Jamie };
        Vector3[] initialPositions;
        Vector3 ballOrigin, closetOrigin, phoneOrigin;
        double fraction, rollStart;
        int Now => State.Now;
        double TimeInMinutes => Now + fraction;
        int lastLineAt, linePriority;
        public Guest Speaker { get; private set; }
        public string LastDialogue { get; private set; }

        void OnEnable()
        {
            if (State != null) return;
            initialPositions = Array.ConvertAll(guests, g => g.transform.position);
            ballOrigin = map.PingPongBall.position;
            closetOrigin = map.Closet_2F.position;
            phoneOrigin = map.Phone.position;
            map.Initialize(guests);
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
            Hoodie(HoodieOwner.Sofa);
            for (int i = 0; i < guests.Length; i++)
            {
                guests[i].transform.position = initialPositions[i];
                guests[i].ResetActor();
            }
            Begin(Jamie, "J01");
            Begin(Dylan, "D02");
            Idle();
        }

        void Update()
        {
            HandleControls();
            if (!Paused && !State.Ended)
                AdvanceTime(Time.deltaTime / Mathf.Max(.1f, secondsPerMinute));
            UpdateProps();
        }

        // The inspector and real frames use the same boundary crossing and path sampling.
        public void Advance(int seconds) => AdvanceTime(seconds / 60d);
        public void AdvanceMinutes(int minutes) => AdvanceTime(minutes);

        void AdvanceTime(double minutes)
        {
            while (minutes > 0 && !State.Ended)
            {
                double step = Math.Min(1 - fraction, minutes);
                minutes -= step;
                fraction += step;
                if (fraction > 1 - 1e-9) fraction = 1;
                foreach (var npc in guests) npc.Walk(TimeInMinutes);
                UpdateBall();
                if (fraction < 1) break;
                fraction = 0;
                State.Now++;
                Tick();
            }
        }

        void Tick()
        {
            if (Now >= Midnight)
            {
                foreach (var person in SearchOrder)
                    if (Opening(this[person])) State.Forks |= ForkId.F04;
                Restart();
                Notice("아무도 옷장을 열지 못했다.  21:00 회귀");
                return;
            }
            if (State.Round && Now >= State.RoundEnd) EndRound();
            var d = this[Dylan];
            if (d.Until == Now && d.ActionId is "D31" or "D50" or "D70")
            {
                if (d.ActionId == "D31" && !State.PhoneHelped) State.Forks |= ForkId.F02;
                Begin(Dylan, "D01");
            }
            foreach (var person in SearchOrder)
            {
                var npc = this[person];
                if (!Opening(npc) || npc.Until != Now) continue;
                State.Ending = person switch
                {
                    Jamie => EndingId.E1, Max => EndingId.E2, Jess => EndingId.E3, _ => EndingId.E4
                };
                // A match can end on this same minute. Give released players a stable
                // status before UI listeners see the final frame, without another move.
                foreach (var actor in guests) actor.StopWalking();
                Idle();
                Discoveries.Add(State.Ending);
                Speak(person, npc.Action.Line + (person == Max ? " 여기 사람 있어요!" : ""), 10);
                Ending?.Invoke();
                return;
            }
            foreach (var npc in guests)
                if (npc.Until == Now && !Travelling(npc)) Complete(npc);

            if (Now >= State.CocktailAt && !State.Asleep && this[Jamie].Free)
            {
                State.CocktailAt += 60;
                Pulse(Jamie, "J10");
                Begin(Jamie, "J11");
            }
            CheckPhone();
            Photo();
            Match();
            Music();
            Reactions();
            foreach (var person in SearchOrder)
            {
                var npc = this[person];
                if (npc.Until == Now && Travelling(npc)) Arrive(npc);
            }
            if (CanRecover && !CanBlockStairs && !ClosetGuarded) Cross();
            FollowRoutes();
            Idle();
            Hints();
            Clues |= State.Forks;
        }

        static bool Opening(PartyNpc npc) => npc.ActionId is "J54" or "M23" or "S63" or "N43";
        bool Travelling(PartyNpc npc) => npc.ActionId is "J50" or "J53" or "M20" or "M22" or
            "N40" or "N42" or "S60" || (npc.ActionId == "S62" && State.ListenUntil == 0);

        void Move(PartyNpc npc, Place place, int minutes = 1)
        {
            npc.StopWalking();
            map.Route(npc, place);
            npc.Travel(TimeInMinutes, Now + minutes);
        }

        void Begin(Guest who, string id, int? duration = null, Place? place = null, string line = null)
        {
            var npc = this[who];
            var row = PartyActions.Get(id);
            npc.Select(row);
            int length = duration ?? row.Minutes;
            npc.Until = length > 0 ? Now + length : 0;
            int travel = id switch
            {
                "J53" or "M22" or "S62" or "N42" or "M20" => length,
                "D50" => 3, "D70" => 2, _ => 1
            };
            Move(npc, place ?? row.Place, travel);
            ActionStarted?.Invoke(npc, id);
            if (!row.Idle) Log(who, id + " " + row.Title);
            if (Opening(npc) || id is "S62" or "N41") return;
            Speak(who, line ?? row.Line, id is "S31" or "D70" or "J50" or "S60" or "N40" ? 3 : 1);
        }

        // Instant reactions never replace the active action, deadline or path.
        void Pulse(Guest who, string id, string line = null, int priority = 1)
        {
            var row = PartyActions.Get(id);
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
            if (id == "J52") State.Wet = false;
            if (id is "D40" or "N30" or "J40" or "J41" or "J52" or "M13")
            {
                if (this[Jess].ActionId == "S31" && State.Invited.Contains(npc.identity))
                {
                    State.Ready.Add(npc.identity);
                    npc.Until = 0;
                    return;
                }
            }
            if (id == "S31") return; // Photo() owns the 1..8 minute window.
            npc.ClearAction();
            switch (id)
            {
                case "J11": Begin(Jamie, "J12"); break;
                case "J12": Begin(Jamie, "J13"); break;
                case "J13": case "J14":
                    int before = State.Drunkenness;
                    State.Drunkenness += id == "J13" && State.StrongPunch ? 2 : 1;
                    if (id == "J13") State.StrongPunch = false;
                    if (State.Drunkenness >= 4)
                    {
                        State.Forks |= ForkId.F01;
                        State.Invited.Remove(Jamie);
                        Begin(Jamie, "J70");
                        Notice("제이미가 잠들었다. 맥스, 제스, 노아는 계속 수색할 수 있다.");
                    }
                    else if (before >= 2) Begin(Jamie, "J30");
                    else if (State.Drunkenness == 3) Begin(Jamie, "J71");
                    break;
                case "J30":
                    State.Stained = State.Wet = true;
                    Begin(Jamie, "J71");
                    break;
                case "J41": Begin(Jamie, "J42"); break;
                case "J42": case "N12": Hoodie(HoodieOwner.Sofa); break;
                case "J51": Begin(Jamie, "J52"); break;
                case "D30": Begin(Dylan, "D31"); break;
                case "S10": State.SpeakerOff = false; break;
                case "S20": State.NeonAt = -1; break;
                case "S32": FinishPhoto(); break;
                case "S61": State.JessRetryAt = Now + 10; break;
                case "S62": ReturnJess(false); break;
                case "N41":
                    State.HasBlanket = true;
                    State.BlanketRetryAt = Now + 30;
                    Speak(Noah, PartyActions.Get("N41").Line);
                    break;
                case "M02": Begin(Max, "M03"); break;
                case "M11":
                    if (State.Ball == BallState.Lost) Begin(Max, "M20");
                    else
                    {
                        RestoreBall();
                        Speak(Max, "휴, 마지막 공이야. 밖에 나가면 끝인데.");
                    }
                    break;
            }
        }

        void FollowRoutes()
        {
            foreach (var npc in guests)
            {
                int left = npc.Until - Now;
                if (npc.ActionId == "J41" && left == 3) Move(npc, Place.Neon, 3);
                if (left != 1) continue;
                switch (npc.ActionId)
                {
                    case "J52": Move(npc, Place.Neon); break;
                    case "D31": case "D50": case "D70": Move(npc, Place.Guard); break;
                    case "M11" when State.Ball == BallState.Bouncing: Move(npc, Place.TableSide); break;
                }
            }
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
                    Jess => !State.Round && elapsed % 16 >= 13 ? "S02" : "S01",
                    Noah => !State.Wind && !State.HasBlanket && elapsed % 16 >= 13 ? "N02" : "N01",
                    Max => elapsed == 5 && State.NextPlayer == 0 || npc.ActionId == "M31" && Now < State.RoundAt
                        ? "M31" : "M30",
                    _ => elapsed > 18 && !State.Stained && (elapsed - 19) % 26 < 12 &&
                        npc.ActionId is "J61" or "J60" ? "J60" : "J61"
                };
                if (npc.ActionId != id)
                {
                    npc.Select(PartyActions.Get(id));
                    npc.NeedsSeat = true;
                    ActionStarted?.Invoke(npc, id);
                }
                if (State.Ended || occupied || !npc.NeedsSeat) continue;
                npc.NeedsSeat = false;
                Move(npc, npc.Action.Place);
                occupied = npc.Moving;
            }
        }
    }
}
