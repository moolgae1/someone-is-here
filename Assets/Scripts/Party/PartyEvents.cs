using System;
using static HouseParty.Guest;
using static HouseParty.PartyState;

namespace HouseParty
{
    // Links between guests. The ghost only tips the first domino (PartyObjects.cs);
    // every state below is changed by a guest reacting to another guest.
    public sealed partial class PartySimulationManager
    {
        bool DylanAtStairs => CanBlockStairs && this[Dylan].ActionId != "D70";

        // ---------------------------------------------------------------- Dylan's gaps
        void CheckPhone()
        {
            if (!State.Active(Signal.PhoneBuzz) || !DylanAtStairs || this[Dylan].ActionId == "D02") return;
            State.PhoneUsed = true;
            State.Invited.Remove(Dylan);
            Begin(Dylan, "D30");
        }

        // L16: the first stagger sends Dylan for water. Jamie sits with him and cannot use the gap.
        void Stagger()
        {
            Begin(Jamie, "J71");
            if (State.Watered || !DylanAtStairs || this[Dylan].ActionId == "D02") return;
            State.Watered = true;
            State.Invited.Remove(Dylan);
            Begin(Dylan, "D21");
        }

        void AfterStain()
        {
            if (!State.Stained || State.Hoodie != HoodieState.Sofa) return;
            State.Forks |= ForkId.F01;
            Hoodie(HoodieState.Jamie);
            Begin(Jamie, "J41");
        }

        // ---------------------------------------------------------------- Photo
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
                EndRound(false);
                State.PhotoStart = Now;
                Pulse(Jess, "S30");
                Begin(Jess, "S31");
                if (DylanAtStairs) State.Invited.Add(Dylan);
                if (!State.Asleep && this[Jamie].RootId != "J50") State.Invited.Add(Jamie);
                if (State.Ball == BallState.Table && this[Max].Free) State.Invited.Add(Max);
                if (NearSofa) State.Invited.Add(Noah);
            }

            // Fix the roster at S31. A guest finishing another commitment can still join.
            if (State.Invited.Contains(Dylan) && this[Dylan].Free) Begin(Dylan, "D40");
            if (State.Invited.Contains(Noah) && this[Noah].Free) Begin(Noah, "N30");
            if (State.Invited.Contains(Max) && this[Max].Free) Begin(Max, "M13");
            if (State.Invited.Contains(Jamie) && this[Jamie].Free)
            {
                if (State.Stained && State.Hoodie != HoodieState.Jamie && !State.Received(Jamie))
                    Begin(Jamie, "J50");
                else
                {
                    State.Forks |= ForkId.F16;
                    Begin(Jamie, "J40");
                }
            }
            int age = Now - State.PhotoStart;
            if (age >= jess.Action.Minutes || age >= jess.Action.OtherMinutes && State.Invited.IsSubsetOf(State.Ready)) Begin(Jess, "S32");
        }

        void FinishPhoto()
        {
            State.PhotoAt = Now + Rules.PhotoCooldown;
            Sfx("neon_off", 1);
            State.NeonAt = State.PhotoStart = -1;
            foreach (var who in State.Ready)
            {
                var npc = this[who];
                if (npc.ActionId is "J40" or "D40" or "M13" or "N30") npc.ClearAction();
            }
            State.Invited.Clear();
            State.Ready.Clear();
        }

        // ---------------------------------------------------------------- Beer pong
        void EndRound(bool finished)
        {
            if (!State.Round) return;
            // L02: a full match that Max played warms him up.
            bool maxPlayed = finished && State.Players.Contains(PongPlayer.Max);
            State.Round = false;
            State.Players.Clear();
            foreach (var npc in guests)
            {
                if (!npc.InPong) continue;
                npc.ClearAction();
                if (npc.identity == Noah) Begin(Noah, "N01");
            }
            if (State.Headphones == HeadphoneState.Table)
            {
                State.Headphones = HeadphoneState.Worn;
                Log(Noah, "N23 " + PartyActions.Get("N23").Title);
            }
            if (maxPlayed) AddHeat();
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
            // Dylan is always asked and always begs off, so his partner plays alone.
            bool dylanUp = State.First == PongPlayer.Dylan || State.SecondPlayer == PongPlayer.Dylan;
            string call = dylanUp ? PartyActions.Get("M02").AlternateLine
                : State.Practice ? PartyActions.Get("M02").Line
                : $"{NameOf(State.First)}, {NameOf(State.SecondPlayer)}! 너희 차례야!";
            Begin(Max, "M02", line: call);
            Invite(State.First);
            Invite(State.SecondPlayer);
        }

        void Invite(PongPlayer player)
        {
            if (player == PongPlayer.Me) return;
            var who = (Guest)player;
            if (who == Dylan)
            {
                // He will not leave the stairs for a game.
                if (DylanAtStairs) Pulse(Dylan, "D20");
                return;
            }
            if (who != Max && !this[who].Free) return;
            State.Players.Add(player);
            if (who != Max) Begin(who, PartyActions.Data.Actors[(int)who].MatchAction);
        }

        // ---------------------------------------------------------------- Music
        void Music()
        {
            var jess = this[Jess];
            // L18: Jess silences the room once Jamie is asleep on the sofa.
            if (State.Shush && !State.SpeakerOff && jess.Free && jess.Floor == 1) Begin(Jess, "S13");
            if (!State.Active(Signal.UpstairsMusic)) State.HeardMusic = State.Searched = false;
            else
            {
                if (!State.HeardMusic)
                {
                    State.HeardMusic = true;
                    // A sound during the retry window cannot be banked for later.
                    State.Searched = Now < State.JessRetryAt;
                    if (DylanAtStairs && this[Dylan].ActionId != "D02")
                    {
                        State.Invited.Remove(Dylan);
                        State.Forks |= ForkId.F12;
                        Begin(Dylan, Rules.ClosetGuard);
                    }
                }
                if (!State.Searched && Now >= State.JessRetryAt && jess.Free && jess.Floor == 1)
                {
                    State.Searched = true;
                    Begin(Jess, "S60");
                }
            }
            if (!State.Active(Signal.FastSong)) return;
            // L03: the hall toast reaches Jamie only while she is in the hall.
            if (!State.Toasted && this[Max].Free && State.Ball == BallState.Table)
            {
                State.Toasted = true;
                Toast("M10", Zone.Hall);
                AddHeat(2); // L26: he dances through the toast
            }
            // L04: Jess dances, then turns the fan on.
            if (!State.Danced && jess.Free)
            {
                State.Danced = true;
                Begin(Jess, "S11");
            }
        }

        void Toast(string id, Zone zone)
        {
            State.ToastUntil = Now + PartyActions.Get(id).Minutes;
            Begin(Max, id);
            if (State.Asleep) return;
            if (this[Jamie].Free && ZoneOf(Jamie) == zone) Begin(Jamie, "J14");
            else State.Forks |= ForkId.F05;
        }

        public Zone ZoneOf(Guest guest)
        {
            var npc = this[guest];
            if (npc.Floor != 1) return Zone.Upstairs;
            if (map.Outside(npc)) return Zone.Outside;
            if (npc.Position.y < map.BeerPongTable.position.y + 1.2f) return Zone.Hall;
            return npc.Position.x > map.NeonSwitch.position.x ? Zone.Kitchen : Zone.Living;
        }

        void Hoodie(HoodieState owner)
        {
            State.Hoodie = owner;
            map.Hoodie.gameObject.SetActive(owner == HoodieState.Sofa);
        }

        // ---------------------------------------------------------------- Max's heat
        void AddHeat(int amount = 1)
        {
            State.Heat = Math.Min(Rules.HeatMax, State.Heat + amount);
            if (State.WindowOpen && State.CoolAt <= Now) State.CoolAt = Now + Rules.CoolMinutes;
        }

        void Cool()
        {
            if (!State.WindowOpen || State.Heat == 0 || Now < State.CoolAt) return;
            State.Heat--;
            State.CoolAt = Now + Rules.CoolMinutes;
        }

        void HeatReactions()
        {
            var max = this[Max];
            if (!max.Free || max.Floor != 1 || State.Ball != BallState.Table || State.Active(Signal.Photo)) return;
            int heat = State.Heat;
            if (heat >= 2 && !State.HeatSaid)
            {
                State.HeatSaid = true;
                Pulse(Max, "M44");
            }
            if (heat >= Rules.HeatMax && !State.WindowOpen && State.NoahClosedWindow && !State.Received(Max))
            {
                Begin(Max, PartyActions.Data.Route(Max).Approach); // L08
                return;
            }
            if (heat >= Rules.HeatWindow && !State.WindowOpen && !State.NoahClosedWindow)
            {
                Begin(Max, "M40"); // L07
                return;
            }
            if (heat >= Rules.HeatToast && !State.ColdToast)
            {
                State.ColdToast = true;
                Toast("M43", Zone.Kitchen); // L06
                return;
            }
            if (heat >= Rules.HeatWindow && State.NoahClosedWindow && !State.Endured)
            {
                State.Endured = true;
                Pulse(Max, "M42");
            }
        }

        // ---------------------------------------------------------------- Noah's cold
        // Count only minutes spent by the sofa. Matches, photos and errands pause it.
        bool NearSofa => this[Noah].Floor == 1 &&
            (this[Noah].Free || this[Noah].ActionId is "N10" or "N15" or "N19");

        void Chill()
        {
            if (State.HasBlanket || !NearSofa || State.Draughts == 0) return;
            if (State.Draughts > 1) State.Forks |= ForkId.F03;
            State.ColdPoints += State.Draughts * (State.Hoodie == HoodieState.Noah ? 1 : 2);
        }

        void ColdReactions()
        {
            var noah = this[Noah];
            if (noah.ActionId == "N19") Listen();
            if (!noah.Free || noah.Floor != 1 || State.HasBlanket || State.Active(Signal.Photo)) return;
            int cold = State.Cold;
            if (cold >= 1 && State.ColdSeen < 1)
            {
                State.ColdSeen = 1;
                if (State.Hoodie == HoodieState.Sofa)
                {
                    State.Forks |= ForkId.F01;
                    Hoodie(HoodieState.Noah);
                    Begin(Noah, "N10"); // L10
                }
                else Pulse(Noah, "N11");
                return;
            }
            if (cold >= 2 && State.ColdSeen < 2)
            {
                State.ColdSeen = 2;
                State.WindStage = 0;
                NextDraught(); // L11
                return;
            }
            if (cold < Rules.ColdMax || Now < State.ColdRetryAt) return;
            State.ColdRetryAt = Now + Rules.ColdRetry;
            if (State.ColdSeen < 3)
            {
                State.ColdSeen = 3;
                Ask();
                return;
            }
            // Later rounds try the draughts again before complaining.
            State.WindStage = 0;
            NextDraught();
        }

        void Ask()
        {
            State.Told = State.Heard = false;
            Begin(Noah, "N19"); // L12
            Listen();
        }

        // Jess answers once during N19 if she is downstairs and not in a match or a search.
        void Listen()
        {
            var jess = this[Jess];
            if (State.Told || jess.Floor != 1 || jess.InPong || jess.RootId == "S60" || map.Outside(jess)) return;
            State.Told = true;
            Pulse(Jess, "S51", priority: 3);
            if (State.CanHear)
            {
                State.Heard = true;
                Pulse(Noah, "N24", priority: 3);
            }
            else
            {
                State.Forks |= ForkId.F14;
                Pulse(Noah, "N25", priority: 3);
            }
        }

        // N15 visits the window, then the fan. A hot guest keeps their draught.
        void NextDraught()
        {
            var row = PartyActions.Get("N15");
            if (State.WindStage == 0)
            {
                State.WindStage = 1;
                if (State.WindowOpen) { Begin(Noah, "N15", place: Place.Window); return; }
            }
            if (State.WindStage == 1)
            {
                State.WindStage = 2;
                if (State.Wind) { Begin(Noah, "N15", place: Place.Fan, line: row.AlternateLine); return; }
            }
            State.WindStage = 0;
            if (State.Draughts == 0)
            {
                State.ColdPoints = 0;
                State.ColdSeen = 0;
            }
            else if (State.ColdSeen >= 3 && State.Cold >= Rules.ColdMax) Ask();
        }

        void FinishDraught()
        {
            var refusal = PartyActions.Get("N16");
            if (State.WindStage == 1 && State.WindowOpen)
            {
                State.Forks |= ForkId.F02;
                if (State.MaxGuardsWindow && this[Max].Floor == 1)
                {
                    Log(Noah, "N16 " + refusal.Title);
                    Speak(Max, refusal.Line, 3);
                }
                else
                {
                    State.WindowOpen = false;
                    State.NoahClosedWindow = true;
                    Sfx("window_close", 1);
                }
            }
            else if (State.WindStage == 2 && State.Wind)
            {
                if (State.JessGuardsFan && this[Jess].Floor == 1)
                {
                    Log(Noah, "N16 " + refusal.Title);
                    Speak(Jess, refusal.AlternateLine, 3);
                }
                else State.Wind = false;
            }
            NextDraught();
        }

        void Reactions()
        {
            if (this[Max].Free && State.Ball is BallState.Falling or BallState.Rolling or BallState.UnderFridge)
                Begin(Max, "M11", place: State.Ball == BallState.Falling ? Place.Here : Place.Fridge,
                    line: State.Ball == BallState.UnderFridge ? null : "");
            HeatReactions();
            ColdReactions();
            TvReactions();
            CupReactions();
        }

        // Noah watches from the sofa. He fixes a scrambled picture, and switches the set off
        // once Jamie is asleep beside him.
        void TvReactions()
        {
            var noah = this[Noah];
            bool seated = noah.Free && noah.Floor == 1 && !State.Active(Signal.Photo);
            if (State.TvOffPending && State.TvOn)
            {
                if (!seated) return;
                State.TvOffPending = false;
                Begin(Noah, "N27");
                return;
            }
            if (State.TvStatic && seated) Begin(Noah, "N26");
        }

        // Someone mops up the spilt cup once the match is over: Jamie if she is free, otherwise Max.
        void CupReactions()
        {
            if (!State.CupSpilt || State.Round || State.Active(Signal.Photo)) return;
            if (this[Jamie].ActionId == "J73" || this[Max].ActionId == "M45") return;
            if (this[Jamie].Free && !State.Asleep && this[Jamie].Floor == 1) Begin(Jamie, "J73");
            else if (this[Max].Free && this[Max].Floor == 1 && State.Ball == BallState.Table) Begin(Max, "M45");
        }

        void Hints()
        {
            if (Now == Rules.LastHintAt && !State.Active(Signal.Photo))
            {
                Pulse(Jess, "S50", State.PhotoAt > Now ? $"다음 사진까지 {State.PhotoAt - Now}분 남았어!" : null);
                return;
            }
            if (lastLineAt == Now) return;
            if (State.Visited && !State.Announced && Now >= Rules.AnnounceAt && Now < PhotoTime && this[Jess].Free)
            {
                State.Announced = true;
                Pulse(Jess, "S03");
            }
            else if (!State.HeatHint && !State.WindowOpen && State.Heat == 0 && this[Jamie].Free &&
                     Now >= Rules.HintAfter && !State.Asleep)
            {
                State.HeatHint = true;
                Pulse(Jamie, "J65");
            }
        }

        // ---------------------------------------------------------------- Stairs and closet
        void Arrive(PartyNpc npc)
        {
            var who = npc.identity;
            var route = PartyActions.Data.Route(who);
            if (npc.ActionId == route.Approach)
            {
                StairEntered?.Invoke(npc);
                if (CanBlockStairs) { Block(who, false); return; }
                if (this[Dylan].RootId == "D30") State.PhoneHelped = true;
                Sfx("stairs_up", 1, .6f);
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

        // L22: Dylan fetches what a blocked guest wanted. He stays on the only way up,
        // so anyone who follows during the errand is stopped as well.
        void Block(Guest who, bool upstairs)
        {
            State.Forks |= upstairs ? ForkId.F11 : ForkId.F10;
            if (upstairs) Pulse(Dylan, "D51", who == Jess ? null : "", 5);
            else Pulse(Dylan, "D10", who == Jess ? PartyActions.Get("D61").Line : null, 5);
            if (who == Jess) { ReturnJess(true); return; }
            var wait = PartyActions.Get(PartyActions.Data.Route(who).Blocked);
            if (upstairs)
            {
                Pulse(Dylan, "D72", priority: 5);
                Begin(who, wait.Id, wait.OtherMinutes, Place.Here);
                return;
            }
            State.Errands.Add(who);
            if (this[Dylan].ActionId != "D70")
            {
                State.Invited.Remove(Dylan);
                Begin(Dylan, "D70");
            }
            Begin(who, wait.Id, Math.Max(1, this[Dylan].Until - Now), Place.Here);
        }

        void Receive(Guest who)
        {
            State.Served.Add(who);
            State.Errands.Remove(who);
            State.Invited.Remove(who);
            switch (who)
            {
                case Max: State.Heat = 0; break;
                case Noah:
                    State.Blanket = BlanketState.Worn;
                    State.ColdPoints = 0;
                    break;
            }
        }

        void ReturnJess(bool blocked)
        {
            if (!blocked) State.Forks |= ForkId.F15;
            State.ListenUntil = 0;
            var back = PartyActions.Get(PartyActions.Data.Route(Jess).Blocked);
            Begin(Jess, back.Id, line: blocked ? null : back.AlternateLine);
        }
    }
}
