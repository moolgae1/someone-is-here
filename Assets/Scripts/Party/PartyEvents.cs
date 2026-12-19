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
            State.BuzzUntil = 0;
            State.PhoneUsed = true;
            State.Invited.Remove(Dylan);
            map.Phone.gameObject.SetActive(false);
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
                if (State.Ball != BallState.Lost) State.Invited.Add(Max);
                if (this[Noah].RootId != "N40") State.Invited.Add(Noah);
            }

            // Fix the roster at S31. A guest finishing another commitment can still join.
            if (State.Invited.Contains(Dylan) && this[Dylan].Free) Begin(Dylan, "D40", place: Place.PhotoEdge);
            if (State.Invited.Contains(Noah) && this[Noah].Free)
            {
                if (CanTakeHoodie()) TakeHoodie();
                else Begin(Noah, "N30");
            }
            if (State.Invited.Contains(Max) && this[Max].Free) Begin(Max, "M13");
            if (State.Invited.Contains(Jamie) && this[Jamie].Free)
            {
                if (!State.Stained)
                {
                    State.Forks |= ForkId.F06;
                    Begin(Jamie, "J40");
                }
                else if (State.Hoodie == HoodieOwner.Sofa)
                {
                    State.Forks |= ForkId.F07;
                    Hoodie(HoodieOwner.Jamie);
                    Begin(Jamie, "J41");
                }
                else Begin(Jamie, "J50");
            }
            int age = Now - State.PhotoStart;
            if (age >= 8 || age >= 1 && State.Invited.IsSubsetOf(State.Ready)) Begin(Jess, "S32");
        }

        void FinishPhoto()
        {
            State.PhotoAt = Now + 10;
            State.NeonAt = State.PhotoStart = -1;
            foreach (var who in State.Ready)
            {
                var npc = this[who];
                if (npc.ActionId == "J41") Begin(Jamie, "J42");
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
                if (npc.InPong) npc.ClearAction();
        }

        void Match()
        {
            if (Now < State.RoundAt || State.Round || State.Ball != BallState.Table) return;
            if (!State.Active(Signal.Photo) && !this[Max].Free) return;
            int index = State.NextPlayer;
            State.NextPlayer = (index + 2) % State.Order.Length;
            State.RoundAt += 20;
            if (State.Active(Signal.Photo)) return;
            State.First = State.Order[index];
            State.SecondPlayer = State.Order[index + 1];
            State.Round = true;
            State.RoundEnd = Now + 8;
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
            if (who != Max) Begin(who, who switch
            {
                Jamie => "J20", Noah => "N20", Dylan => "D20", _ => "S40"
            });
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
                        Begin(Dylan, "D50");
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
            if (!State.Toasted && this[Max].Free)
            {
                State.Toasted = true;
                State.ToastUntil = Now + 1;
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

        void Hoodie(HoodieOwner owner)
        {
            State.Hoodie = owner;
            map.Hoodie.gameObject.SetActive(owner == HoodieOwner.Sofa);
        }

        bool CanTakeHoodie() => State.Wind && !State.HasBlanket && State.Hoodie == HoodieOwner.Sofa;
        void TakeHoodie()
        {
            Hoodie(HoodieOwner.Noah);
            Begin(Noah, "N10");
        }

        void Reactions()
        {
            var noah = this[Noah];
            if (!State.Wind && Now - State.WarmSince >= 5)
            {
                State.HasBlanket = false;
                if (noah.Free && State.Hoodie == HoodieOwner.Noah) Begin(Noah, "N12");
            }
            if (noah.Free && State.Wind && !State.HasBlanket)
            {
                if (!State.Shivered && State.ColdMinutes >= 8 && noah.ActionId is "N01" or "N02")
                {
                    State.Shivered = true;
                    Speak(Noah, "으… 아직 추워. 담요 없나?");
                }
                if (State.ColdMinutes >= 10 && Now >= State.BlanketRetryAt) Begin(Noah, "N40");
                else if (CanTakeHoodie()) TakeHoodie();
                else if (State.Hoodie == HoodieOwner.Jamie && Now >= State.ComplainAt)
                {
                    State.ComplainAt = Now + 5;
                    Pulse(Noah, "N11");
                }
            }
            if (this[Max].Free && State.Ball != BallState.Table) Begin(Max, "M11");
        }

        void Hints()
        {
            if (Now == Midnight - 10 && !State.Active(Signal.Photo))
            {
                Pulse(Jess, "S50", State.PhotoAt > Now ? $"다음 사진까지 {State.PhotoAt - Now}분 남았어!" : null);
                return;
            }
            if (State.Wind || lastLineAt == Now) return;
            if (State.Visited && !State.Announced && Now >= Start + 13 && Now < PhotoTime && this[Jess].Free)
            {
                State.Announced = true;
                Pulse(Jess, "S03");
            }
            else if (!State.Reminded && Now >= Start + 24 && this[Max].Free && State.Ball == BallState.Table)
            {
                State.Reminded = true;
                Pulse(Max, "M32");
            }
        }

        void Cross()
        {
            State.Crossing = true;
            Begin(Max, "M20", 1, Place.Stairs, "조용히 공만 꺼내 올게!");
        }

        void Arrive(PartyNpc npc)
        {
            var who = npc.identity;
            if (npc.ActionId == "M20" && !State.Crossing)
            {
                if (CanBlockStairs) Block(Max, false);
                else if (ClosetGuarded) Begin(Max, "M21");
                else Cross();
                return;
            }
            if (npc.ActionId is "J50" or "M20" or "S60" or "N40")
            {
                StairEntered?.Invoke(npc);
                if (CanBlockStairs) { Block(who, false); return; }
                if (this[Dylan].ActionId is "D30" or "D31") State.PhoneHelped = true;
                Begin(who, who switch { Jamie => "J53", Max => "M22", Jess => "S62", _ => "N42" });
                return;
            }
            if (ClosetGuarded) { Block(who, true); return; }
            if (who == Jess)
            {
                State.ListenUntil = npc.Until = Now + 3;
                Speak(Jess, npc.Action.Line, 5);
            }
            else Begin(who, who switch { Jamie => "J54", Max => "M23", _ => "N43" });
        }

        void Block(Guest who, bool upstairs)
        {
            if (upstairs) Pulse(Dylan, "D51", priority: 5);
            else Pulse(Dylan, "D10", who switch
            {
                Jamie => "옷은 내가 갖다줄게.", Max => null, Noah => "", _ => "위에 애 자고 있어. 깨우지 말자."
            }, 5);
            switch (who)
            {
                case Jamie:
                    State.Forks |= ForkId.F03;
                    Begin(Jamie, "J51");
                    break;
                case Max:
                    State.Crossing = false;
                    Begin(Max, "M21");
                    break;
                case Jess: ReturnJess(true); break;
                case Noah:
                    State.Forks |= ForkId.F10;
                    if (!upstairs)
                    {
                        State.Invited.Remove(Dylan);
                        Begin(Dylan, "D70");
                    }
                    Begin(Noah, "N41", upstairs ? 1 : 3, upstairs ? Place.Hallway : Place.Here);
                    break;
            }
        }

        void ReturnJess(bool blocked)
        {
            State.Forks |= ForkId.F09;
            State.ListenUntil = 0;
            Begin(Jess, "S61", line: blocked ? null : "이상하네. 분명 여기서 들렸는데.");
        }
    }
}
