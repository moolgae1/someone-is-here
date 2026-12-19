using System;
using UnityEngine;
using static HouseParty.Guest;
using static HouseParty.PartyState;

namespace HouseParty
{
    [DisallowMultipleComponent]
    public sealed class PartySimulationManager : MonoBehaviour
    {
        [SerializeField] PartyNpc[] guests = new PartyNpc[5];
        [SerializeField] PartyMap map = new();
        [Min(.1f)] public float secondsPerMinute = 4f;
        [Min(4f)] public float unitsPerMinute = 16f;
        [SerializeField] string clock, lastDialogue;
        public PartyMap Map => map;
        public PartyState State { get; private set; }
        public PartyNpc this[Guest id] => guests[(int)id];
        public event Action<PartyNpc, string> ActionStarted;
        public event Action<PartyNpc, string> Dialogue;
        public event Action<PartyNpc> StairEntered;
        public event Action Ending;
        public bool Paused { get; set; }

        // Resolve producers first when several actors are free on the same tick.
        static readonly Guest[] DecisionOrder = { Max, Jess, Dylan, Noah, Jamie };
        double remainder;
        int guardEnds;
        Vector3[] initialPositions;
        Vector3 ballOrigin;

        void OnEnable()
        {
            // A script reload preserves the scene transforms but drops the queues and timers.
            // Reset them together instead of continuing with a partly restored action.
            if (State != null) return;
            if (initialPositions == null || initialPositions.Length != guests.Length)
            {
                initialPositions = Array.ConvertAll(guests, g => g.transform.position);
                ballOrigin = map.PingPongBall.position;
            }
            map.Initialize(guests);
            Paused = false;
            Restart();
        }

        public void Restart()
        {
            State = new PartyState();
            guardEnds = 0;
            remainder = 0;
            lastDialogue = "";
            map.PingPongBall.position = ballOrigin;
            map.Hoodie.gameObject.SetActive(true);
            map.Phone.gameObject.SetActive(true);
            for (int i = 0; i < guests.Length; i++)
            {
                guests[i].transform.position = initialPositions[i];
                guests[i].ResetActor();
            }
            Decide();
        }

        void Update()
        {
            if (Paused || State.Ended) return;
            remainder += Time.deltaTime * Minute / Mathf.Max(.1f, secondsPerMinute);
            int ticks = (int)remainder;
            remainder -= ticks;
            AdvanceTicks(ticks);
        }

        // Frame updates and manual stepping share the same fixed simulation clock.
        public void Advance(int seconds) => AdvanceTicks(seconds * Second);

        void AdvanceTicks(int ticks)
        {
            for (int i = 0; i < ticks && !State.Ended; i++)
            {
                State.Now++;
                foreach (var npc in guests)
                    if (npc.Moving) npc.Walk(unitsPerMinute / Minute);

                bool near = false;
                foreach (var npc in guests)
                    if (npc.identity != Dylan && map.NearStairs(npc)) near = true;
                State.NearStairs = near;

                foreach (var id in DecisionOrder)
                {
                    var npc = this[id];
                    if (npc.Performing && State.Now >= npc.Until) Finish(npc);
                    if (State.Ended) break;
                }
                if (State.Ended) { clock = State.Clock; break; }
                foreach (var id in DecisionOrder)
                {
                    var npc = this[id];
                    if (npc.Action != null && !npc.Moving && npc.Until == 0) Arrive(npc);
                }
                Decide();
            }
        }

        void Decide()
        {
            foreach (var id in DecisionOrder)
            {
                var npc = this[id];
                // Zero-duration lines can immediately expose another valid action.
                while (npc.Action == null) Begin(npc, PartyActions.Choose(this, id));
            }
            if (State.Now % Second == 0) clock = State.Clock;
        }

        public bool SameRoom(Guest a, Guest b)
        {
            var first = this[a];
            var second = this[b];
            if (first.Floor != second.Floor) return false;
            if (first.Floor == 1) return map.Outside(first) == map.Outside(second);
            return (first.Position.x < map.Passage.x) == (second.Position.x < map.Passage.x);
        }

        void Begin(PartyNpc npc, PartyAction row)
        {
            npc.Select(row);
            if (row.Pulse.HasValue) State.Consume(row.Pulse.Value, npc.identity);
            switch (row.Id)
            {
                case "J01": State.Greeted = true; break;
                case "J10": State.CocktailAt += 60 * Minute; break;
                case "J41": State.HoodieReserved = true; npc.ViaSofa = true; break;
                case "N10": State.HoodieReserved = true; break;
                case "D50": guardEnds = State.Now + row.Minutes * Minute; break;
                case "D61": State.AlibiAt = State.Now + 10 * Minute; break;
                case "N11": State.ShiverAt = State.Now + 5 * Minute; break;
                case "S50": State.HintGiven = true; break;
                case "M12": State.CheckedOrder = State.PendingOrder; break;
                case "M01": State.RoundAt += 20 * Minute; break;
            }
            ActionStarted?.Invoke(npc, row.Id);
            if (row.Minutes == PartyActions.Sequence || row.Id == "M01")
            {
                Begin(npc, PartyActions.Get(row.Next));
                return;
            }
            if (row.Id == "J50") Speak(npc, row.Line);
            map.Route(npc, row.Place);
            if (!npc.Moving) Arrive(npc);
        }

        void Arrive(PartyNpc npc)
        {
            if (npc.Returning) { npc.ClearAction(); return; }
            if (npc.ViaSofa)
            {
                npc.ViaSofa = false;
                ChangeHoodie(HoodieOwner.Jamie);
                map.Route(npc, Place.Neon);
                if (npc.Moving) return;
            }
            var row = npc.Action;
            string line = row.Line;
            switch (row.Id)
            {
                case "J50":
                    StairEntered?.Invoke(npc);
                    if (!Block("D01", "D10")) Begin(npc, PartyActions.Get("J53"));
                    return;
                case "J53":
                    if (Block("D50", "D51")) return;
                    break;
                case "D30":
                    State.PhonePresent = false;
                    map.Phone.gameObject.SetActive(false);
                    break;
                case "S31": State.Raise(Signal.Photo); break;
                case "M02":
                    State.Round = true;
                    State.Called = State.Order[State.NextPlayer];
                    State.NextPlayer = (State.NextPlayer + 1) % State.Order.Length;
                    State.Raise(Signal.PongCall);
                    line = line.Replace("○○", new[] { "제이미", "딜런", "제스", "노아" }[(int)State.Called]);
                    break;
                case "M10":
                    State.Raise(Signal.Toast);
                    foreach (var other in guests)
                        if (!SameRoom(Max, other.identity)) State.Consume(Signal.Toast, other.identity);
                    break;
            }
            if (line != null) Speak(npc, line);
            npc.Until = row.Id == "D50" ? guardEnds : State.Now + Mathf.Max(0, row.Minutes) * Minute;
            if (npc.Until <= State.Now) Finish(npc);
        }

        bool Block(string guard, string child)
        {
            var dylan = this[Dylan];
            // A guard interval can expire on exactly the tick of entry.
            while (dylan.Action == null) Begin(dylan, PartyActions.Choose(this, Dylan));
            if (dylan.ActionId != guard || !dylan.Performing || dylan.Floor != this[Jamie].Floor ||
                (dylan.Position - this[Jamie].Position).sqrMagnitude > 2.25f) return false;
            Begin(dylan, PartyActions.Get(child));
            Begin(this[Jamie], PartyActions.Get("J51"));
            return true;
        }

        void Speak(PartyNpc npc, string line)
        {
            npc.LastLine = line;
            lastDialogue = $"{State.Clock}  {npc.identity}  {line}";
            Dialogue?.Invoke(npc, line);
        }

        void ChangeHoodie(HoodieOwner owner)
        {
            State.HoodieReserved = false;
            State.Hoodie = owner;
            map.Hoodie.gameObject.SetActive(owner == HoodieOwner.Sofa);
        }

        void Finish(PartyNpc npc)
        {
            var row = npc.Action;
            switch (row.Id)
            {
                case "J13":
                case "J14":
                    State.Spill |= State.Drunkenness >= 2;
                    State.Drunkenness += row.Id == "J13" && State.StrongPunch ? 2 : 1;
                    if (row.Id == "J13") State.StrongPunch = false;
                    break;
                case "J30": State.Wet = true; State.Spill = false; break;
                case "J42": case "N12": ChangeHoodie(HoodieOwner.Sofa); break;
                case "J52": State.RetryAt = State.Now + 10 * Minute; break;
                case "J54":
                    State.Ended = true;
                    Ending?.Invoke();
                    return;
                case "D51":
                    if (State.Now < guardEnds)
                    {
                        npc.Select(PartyActions.Get("D50"));
                        npc.Until = guardEnds;
                        return;
                    }
                    break;
                case "S10": State.Set(Signal.SpeakerOff, false); break;
                case "S20": State.Set(Signal.NeonOn, false); break;
                case "S32":
                    State.PhotoAt = State.Now + 10 * Minute;
                    State.Set(Signal.NeonOn, false);
                    break;
                case "N10": ChangeHoodie(HoodieOwner.Noah); break;
                case "N20":
                    npc.Returning = true;
                    npc.Until = 0;
                    map.Route(npc, Place.Sofa);
                    if (npc.Moving) return;
                    break;
                case "M03": State.Round = false; break;
                case "M11":
                    State.RoundAt += 2 * Minute;
                    State.Set(Signal.BallDropped, false);
                    map.PingPongBall.position = ballOrigin;
                    break;
                case "M12":
                    State.Order = State.CheckedOrder;
                    State.NextPlayer = 0;
                    break;
            }
            npc.ClearAction();
            if (row.Next != null) Begin(npc, PartyActions.Get(row.Next));
        }

        // Public ghost interaction hooks. Positions passed to DropBall are on the first floor.
        public void SetColdWind(bool on) => State.Set(Signal.ColdWind, on);
        public void SetNeon(bool on) => State.Set(Signal.NeonOn, on);
        public void SetSpeakerOff(bool off) => State.Set(Signal.SpeakerOff, off);
        public void SetRecordPlaying(bool on) => State.Set(Signal.RecordPlaying, on);
        public void SkipSong() => State.Raise(Signal.FastSong);
        public void BuzzPhone() { if (State.PhonePresent) State.Raise(Signal.PhoneBuzz); }
        public void StrengthenPunch() => State.StrongPunch = true;

        public void DropBall(Vector2 position)
        {
            if (State.Active(Signal.BallDropped)) return;
            if (!map.OnGround(position)) throw new ArgumentOutOfRangeException(nameof(position), "Choose an open spot on Floor1.");
            map.PingPongBall.position = new Vector3(position.x, position.y, ballOrigin.z);
            State.Set(Signal.BallDropped, true);
        }

        public void ChangeBoard(params Guest[] order)
        {
            if (order == null || order.Length == 0 || Array.Exists(order, g => g < Jamie || g >= Max))
                throw new ArgumentException("Choose at least one of Jamie, Dylan, Jess or Noah.", nameof(order));
            State.PendingOrder = (Guest[])order.Clone();
            State.Raise(Signal.BoardChanged);
        }
    }
}
