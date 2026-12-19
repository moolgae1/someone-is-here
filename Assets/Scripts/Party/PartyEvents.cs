using System;
using static HouseParty.Guest;
using static HouseParty.PartyState;

namespace HouseParty
{
    public sealed partial class PartySimulationManager
    {
        void CheckPhone()
        {
            if (!State.Active(Signal.PhoneBuzz) || !CanBlockStairs || this[Dylan].ActionId == "D02") return;
            State.PhoneUsed = true;
            State.Invited.Remove(Dylan);
            Begin(Dylan, "D30");
        }

        void Photo()
        {
            var jess = this[Jess];
            if (State.NeonAt < 0 || jess.ActionId == "S32") return;
            if (State.NeonAt < PhotoTime)
            {
                if (jess.Free) Begin(Jess, "S20");
                return;
            }
            if (jess.ActionId != "S31")
            {
                if (!jess.Free && jess.ActionId != "S40") return;
                EndRound();
                State.PhotoStart = Now;
                Pulse(Jess, "S30");
                Begin(Jess, "S31");
                if (CanBlockStairs) State.Invited.Add(Dylan);
                if (!State.Asleep && this[Jamie].RootId != "J50") State.Invited.Add(Jamie);
                if (State.Ball == BallState.Table && this[Max].Free) State.Invited.Add(Max);
                if (this[Noah].Free || this[Noah].ActionId == "N10") State.Invited.Add(Noah);
            }

            // Fix the roster at S31. A guest finishing another commitment can still join.
            if (State.Invited.Contains(Dylan) && this[Dylan].Free) Begin(Dylan, "D40");
            if (State.Invited.Contains(Noah) && this[Noah].Free)
            {
                ReactToWeather();
                if (this[Noah].Free) Begin(Noah, "N30");
            }
            if (State.Invited.Contains(Max) && this[Max].Free) Begin(Max, "M13");
            if (State.Invited.Contains(Jamie) && this[Jamie].Free)
            {
                if (!State.Stained)
                {
                    State.Forks |= ForkId.F06;
                    Begin(Jamie, "J40");
                }
                else if (State.Hoodie == HoodieState.Sofa)
                {
                    State.Forks |= ForkId.F07;
                    Hoodie(HoodieState.Jamie);
                    Begin(Jamie, "J41");
                }
                else Begin(Jamie, "J50");
            }
            int age = Now - State.PhotoStart;
            if (age >= jess.Action.Minutes || age >= jess.Action.OtherMinutes && State.Invited.IsSubsetOf(State.Ready)) Begin(Jess, "S32");
        }

        void FinishPhoto()
        {
            State.PhotoAt = Now + Rules.PhotoCooldown;
            State.NeonAt = State.PhotoStart = -1;
            foreach (var who in State.Ready)
            {
                var npc = this[who];
                if (npc.ActionId == "J41") Begin(Jamie, npc.Action.NextId);
                else if (npc.ActionId is "J40" or "J52" or "D40" or "M13" or "N30") npc.ClearAction();
            }
            State.Invited.Clear();
            State.Ready.Clear();
        }

        void EndRound()
        {
            if (!State.Round) return;
            State.Round = false;
            State.Players.Clear();
            foreach (var npc in guests)
            {
                if (!npc.InPong) continue;
                npc.ClearAction();
                if (npc.identity == Noah)
                {
                    ReturnToSofa();
                    Begin(Noah, "N01");
                }
            }
        }

        void Match()
        {
            if (Now < State.RoundAt || State.Round || State.Ball != BallState.Table) return;
            if (!State.Active(Signal.Photo) && !this[Max].Free) return;
            int index = State.NextPlayer;
            State.NextPlayer = (index + 2) % State.Order.Length;
            State.RoundAt = Now + Rules.RoundInterval;
            if (State.Active(Signal.Photo)) return;
            State.First = State.Order[index];
            State.SecondPlayer = State.Order[index + 1];
            State.Round = true;
            State.RoundEnd = Now + PartyActions.Get("M01").Minutes;
            Pulse(Max, "M01");
            string call = State.Practice ? PartyActions.Get("M02").Line :
                $"{NameOf(State.First)}, {NameOf(State.SecondPlayer)}! 너희 차례야!";
            Begin(Max, "M02", line: call);
            Invite(State.First);
            Invite(State.SecondPlayer);
        }

        void Invite(PongPlayer player)
        {
            if (player == PongPlayer.Me) return;
            var who = (Guest)player;
            if (who != Max && !this[who].Free) return;
            State.Players.Add(player);
            if (who != Max) Begin(who, PartyActions.Data.Actors[(int)who].MatchAction);
        }

        void Music()
        {
            var jess = this[Jess];
            if (!State.Active(Signal.UpstairsMusic)) State.HeardMusic = State.Searched = false;
            else
            {
                if (!State.HeardMusic)
                {
                    State.HeardMusic = true;
                    // A sound during the retry window cannot be banked for later.
                    State.Searched = Now < State.JessRetryAt;
                    if (CanBlockStairs)
                    {
                        State.Invited.Remove(Dylan);
                        State.Forks |= ForkId.F05;
                        Begin(Dylan, Rules.ClosetGuard);
                    }
                }
                if (!State.Searched && Now >= State.JessRetryAt && (jess.Free || jess.ActionId == "S10"))
                {
                    State.Searched = true;
                    Begin(Jess, "S60");
                }
            }
            if (State.SpeakerOff && jess.Free) Begin(Jess, "S10");
            if (!State.Active(Signal.FastSong)) return;
            if (!State.Toasted && this[Max].Free && State.Ball == BallState.Table)
            {
                State.Toasted = true;
                State.ToastUntil = Now + PartyActions.Get("M10").Minutes;
                Begin(Max, "M10");
                if (this[Jamie].Free && SameRoom(Jamie, Max)) Begin(Jamie, "J14");
            }
            if (!State.Danced && jess.Free)
            {
                State.Danced = true;
                Begin(Jess, "S11");
            }
        }

        public bool SameRoom(Guest a, Guest b)
        {
            var first = this[a];
            var second = this[b];
            if (first.Floor != second.Floor) return false;
            return first.Floor == 1 ? map.Outside(first) == map.Outside(second) :
                (first.Position.x < map.Passage.x) == (second.Position.x < map.Passage.x);
        }

        void Hoodie(HoodieState owner)
        {
            State.Hoodie = owner;
            map.Hoodie.gameObject.SetActive(owner == HoodieState.Sofa);
        }

        // Count only intervals spent by the sofa. A photo pauses exposure without a return trip.
        bool NearSofa => this[Noah].Free || this[Noah].ActionId is "N10" or "N11" or "N12"
            or "N13" or "N14" or "N15" or "N19" or "N30";
        bool Exposed => State.Wind && NearSofa && this[Noah].ActionId is not ("N15" or "N30");

        void ReturnToSofa()
        {
            if (State.WindowOpen)
            {
                State.Forks |= ForkId.F15;
                Pulse(Noah, "N16");
                CloseWindow();
            }
            if (State.Blanket == BlanketState.Worn && !State.Wind) State.WarmSince = Now;
        }

        void HangHoodie()
        {
            if (State.HangerInUse)
            {
                Hoodie(HoodieState.Held);
                Begin(Noah, "N14");
                return;
            }
            Pulse(Noah, "N14");
            Hoodie(HoodieState.Hanger);
        }

        void CoverJamie()
        {
            if (!State.OnSofa || State.Hoodie is not (HoodieState.Hanger or HoodieState.Noah or HoodieState.Held)) return;
            if (this[Noah].ActionId == "N14") this[Noah].ClearAction();
            Hoodie(HoodieState.Cover);
            Pulse(Noah, "N44", State.HasBlanket ? "" : null, 3);
        }

        void ReactToWeather()
        {
            var n = this[Noah];
            if (!NearSofa || n.ActionId == "N15") return;
            if (State.CheckWindow && n.Free)
            {
                State.CheckWindow = false;
                State.Forks |= ForkId.F13;
                Begin(Noah, "N15");
                return;
            }
            if (State.MistookWind || n.ActionId == "N19") CoverJamie();
            if (!n.Free) return;
            if (State.OnSofa && State.Hoodie == HoodieState.Sofa)
            {
                Hoodie(HoodieState.Held);
                Begin(Noah, "N13");
                return;
            }
            if (!State.Wind)
            {
                if (State.WindowOpen || Now - State.WarmSince < Rules.WarmAfter) return;
                if (State.Blanket == BlanketState.Worn || State.Hoodie == HoodieState.Cover)
                {
                    Pulse(Noah, "N46");
                    if (State.Blanket == BlanketState.Worn) State.Blanket = BlanketState.Folded;
                    if (State.Hoodie == HoodieState.Cover) HangHoodie();
                }
                if (State.Hoodie == HoodieState.Noah) Begin(Noah, "N12", line: "");
                return;
            }
            if (State.ColdMinutes >= Rules.ColdAfter)
            {
                bool search = State.MistookWind && State.WindowOpen && !State.HasBlanket;
                if (!State.WindowOpen) State.Forks |= ForkId.F14;
                Pulse(Noah, "N18", priority: 4);
                TurnFan(false);
                if (search) Begin(Noah, "N19");
                return;
            }
            if (!State.OnSofa && State.Hoodie == HoodieState.Sofa)
            {
                Hoodie(HoodieState.Noah);
                Begin(Noah, "N10");
            }
            else if (State.Blanket == BlanketState.Folded)
            {
                State.Forks |= ForkId.F17;
                State.Blanket = BlanketState.Worn;
                Pulse(Noah, "N45");
            }
            else if (!State.Shivered && !State.HasBlanket && State.Hoodie != HoodieState.Noah)
            {
                State.Shivered = true;
                Pulse(Noah, "N11");
            }
        }

        void Reactions()
        {
            ReactToWeather();
            if (this[Max].Free && State.Ball is BallState.Falling or BallState.Rolling or BallState.UnderFridge)
                Begin(Max, "M11", place: State.Ball == BallState.Falling ? Place.Here : Place.Fridge,
                    line: State.Ball == BallState.UnderFridge ? null : "");
        }

        void Hints()
        {
            if (Now == Rules.LastHintAt && !State.Active(Signal.Photo))
            {
                Pulse(Jess, "S50", State.PhotoAt > Now ? $"다음 사진까지 {State.PhotoAt - Now}분 남았어!" : null);
                return;
            }
            if (State.Wind || lastLineAt == Now) return;
            if (State.Visited && !State.Announced && Now >= Rules.AnnounceAt && Now < PhotoTime && this[Jess].Free)
            {
                State.Announced = true;
                Pulse(Jess, "S03");
            }
            else if (!State.Reminded && Now >= Rules.RemindAt && this[Max].Free && !State.Rolled)
            {
                State.Reminded = true;
                Pulse(Max, "M32");
            }
            else if (!State.HeatHint && !State.WindowOpen && this[Jamie].Free && Now > Rules.KitchenAfter &&
                     (Now - Start + Loop * 7) % 29 == 0)
            {
                State.HeatHint = true;
                Pulse(Jamie, "J65");
            }
        }

        void Arrive(PartyNpc npc)
        {
            var who = npc.identity;
            var route = PartyActions.Data.Route(who);
            if (npc.ActionId == route.Approach)
            {
                StairEntered?.Invoke(npc);
                if (CanBlockStairs) { Block(who, false); return; }
                if (this[Dylan].RootId == "D30") State.PhoneHelped = true;
                Begin(who, route.Upstairs);
                return;
            }
            if (ClosetGuarded) { Block(who, true); return; }
            if (who == Jess)
            {
                State.ListenUntil = npc.Until = Now + npc.Action.OtherMinutes;
                Speak(Jess, npc.Action.Line, 5);
            }
            else Begin(who, route.Open);
        }

        void Block(Guest who, bool upstairs)
        {
            if (upstairs) Pulse(Dylan, "D51", who == Max ? null : PartyActions.Get("D51").AlternateLine, 5);
            else Pulse(Dylan, "D10", who switch
            {
                Jamie => PartyActions.Get("D10").AlternateLine, Max => null, Noah => "", _ => PartyActions.Get("D61").Line
            }, 5);
            string blocked = PartyActions.Data.Route(who).Blocked;
            switch (who)
            {
                case Jamie:
                    State.Forks |= ForkId.F03;
                    Begin(Jamie, blocked);
                    break;
                case Max:
                    State.Forks |= ForkId.F12;
                    if (upstairs)
                    {
                        Pulse(Dylan, "D72");
                        State.SpareHanger = true;
                    }
                    else
                    {
                        State.Invited.Remove(Dylan);
                        Begin(Dylan, "D71", line: "");
                    }
                    var handoff = PartyActions.Get(blocked);
                    Begin(Max, blocked, upstairs ? handoff.OtherMinutes : handoff.Minutes,
                        upstairs ? Place.Fridge : Place.Here);
                    break;
                case Jess: ReturnJess(true); break;
                case Noah:
                    State.ReceivedUpstairs = upstairs;
                    if (!upstairs)
                    {
                        State.Invited.Remove(Dylan);
                        Begin(Dylan, "D70");
                    }
                    var wait = PartyActions.Get(blocked);
                    Begin(Noah, blocked, upstairs ? wait.OtherMinutes : wait.Minutes, upstairs ? Place.Hallway : Place.Here);
                    break;
            }
        }

        void ReturnJess(bool blocked)
        {
            State.Forks |= ForkId.F09;
            State.ListenUntil = 0;
            var back = PartyActions.Get(PartyActions.Data.Route(Jess).Blocked);
            Begin(Jess, back.Id, line: blocked ? null : back.AlternateLine);
        }
    }
}
